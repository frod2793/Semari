# 아이템 및 데칼 시스템 종합 명세서 (Item & Decal System Comprehensive Spec)

본 문서는 `GW_Devpirot` 프로젝트의 아이템 스폰 메커니즘, 플레이어 상호작용 탐지 시스템, 그리고 데칼(이모지 투사체) 투척 및 엣지 정렬의 수학적 아키텍처를 하나로 통합하여 정의한 종합 기술 명세서입니다.

---

## 1. 시스템 클래스 다이어그램 (System Class Diagram)

아이템 수집, 상호작용 탐지, 카드 투척 및 데칼 부착에 관여하는 핵심 C# 데이터 객체 및 유니티 컴포넌트 간의 결합 관계는 다음과 같습니다.

```mermaid
classDiagram
    class PlayerInteractionController {
        -PlayerInventory m_inventory
        -Camera m_mainCamera
        -IPickable m_heldObject
        -NetworkId m_heldObjectId
        -float m_throwForce
        -float m_throwUpwardForce
        -Vector3 m_emojiSpawnOffset
        +FixedUpdateNetwork() void
        -HandleInteract(NetworkInputData) void
        -HandleThrow(NetworkInputData) void
        -TryThrowEmojiCard(NetworkInputData) void
        -SpawnEmojiProjectile(NetworkInputData, EmojiCardData, int) void
    }

    class PlayerInventory {
        +NetworkArray~InventoryItem~ Items
        +int SelectedSlotIndex
        +FixedUpdateNetwork() void
        +Internal_AddItem(int, int, int) void
        +RPC_TryAddItem(int, int, int) void
        +RPC_ConsumeItem(int, int) void
    }

    class EmojiProjectile {
        -Rigidbody m_rb
        -bool m_isDecalGenerated
        +int CardItemID
        +float ThrowForce
        +float UpwardForce
        +Vector3 InitialForward
        +NetworkBool IsStuck
        +Initialize(int, Vector3, int, float, float) void
        +Spawned() void
        +FixedUpdateNetwork() void
        -OnCollisionEnter(Collision) void
        -IsValidCollision(Collision) bool
        -SetStuckState(bool) void
    }

    class ItemPickup {
        +int ItemID
        +int RecoveryCount
        +ItemData ItemData
        +Interact(NetworkRunner, PlayerRef) void
        +CanInteract() bool
        +RPC_Collect(PlayerRef) void
    }

    class NetworkManager {
        +ItemDatabase ItemDatabase
    }

    class ItemDatabase {
        -List~ItemData~ m_allItemData
        +GetItem(int) ItemData
    }

    PlayerInteractionController --> PlayerInventory : "1. 소유 카드 조회 및 소모"
    PlayerInteractionController --> NetworkManager : "2. 데이터베이스 참조"
    PlayerInteractionController --> EmojiProjectile : "3. Runner.Spawn()으로 투척"
    EmojiProjectile --> NetworkManager : "4. 카드 비주얼 및 텍스처 조회"
    EmojiProjectile --> ItemPickup : "5. 자식 컴포넌트로 내포 (Stuck 시 활성화)"
    ItemPickup --> PlayerInventory : "6. RPC_Collect를 통한 아이템 재획득 및 복구 추가"
```

---

## 2. 아이템 스폰 시스템 (Item Spawning System)

### 2.1. 상호작용 프롭 (`InteractableProp.cs`)
상자나 통과 같은 파괴 및 상호작용 가능한 월드 프롭에서 아이템이 생성되는 메커니즘입니다.

* **드롭 데이터 로드**: `Resources/Data/Props/` 경로의 JSON 파일을 통해 사전에 정의된 드롭 테이블을 로드합니다.
* **확률 기반 스폰**:
  * 각 아이템 엔트리마다 정의된 `probability` 값을 기반으로 0~1 무작위 수식을 적용하여 스폰 여부를 결정합니다.
  * 아이템이 스폰될 때 `quantity` 만큼 루프를 돌며 네트워크 객체(`Runner.Spawn`)를 월드에 생성합니다.
* **네트워크 동기화**:
  * Photon Fusion의 `Runner.Spawn`을 사용하여 전체 클라이언트 세션에서 동일한 아이템 인스턴스를 공유합니다.
  * `OnBeforeSpawned` 콜백을 활용하여 초기화 시점에 아이템 ID 등을 안정적으로 대입합니다.
* **물리 연출 피드백 (Pop-up)**:
  * 스폰 직후 `Rigidbody.AddForce`를 사용하여 위쪽 방향으로 튀어 오르는 충격력(Impulse)을 가합니다.
  * 이를 통해 아이템이 지형에 묻히거나 무중력처럼 보이는 현상을 방지하고, 시각적 타격 및 피드백을 강화합니다.

---

## 3. 상호작용 탐지 시스템 (Interaction & Detection)

### 3.1. SphereCast & Raycast 이중 정밀 검증
바닥이나 벽면, 장애물 구석 구석에 밀착되어 있는 사물에 대한 탐지 실패 문제를 극복하기 위해 설계된 2단계 물리 쿼리 알고리즘입니다.

1. **SphereCast (1단계: 광범위 탐색)**:
   * 렌즈 중심축을 기반으로 반지름(0.2m)을 가진 구체 캐스팅(`SphereCast`)을 발사해 상호작용 오브젝트를 빠르게 검출합니다.
   * *한계*: 아이템이 바닥이나 벽에 밀착된 경우 구체의 부피 탓에 바닥/벽 콜라이더에 먼저 가려져 탐지가 캔슬될 수 있습니다.
2. **Raycast (2단계: 정밀 가시성 검증)**:
   * SphereCast가 장애물에 막힌 경우, 즉시 타겟 지점으로 굵기가 0인 정밀 `Raycast`를 추가 발사합니다.
   * 장애물 콜라이더를 뚫고 실제 상호작용 대상(`IInteractable`)에 레이가 도달했는지를 분석하여 가시성을 최종 보정합니다.

```csharp
// SphereCast가 장애물에 막혔을 경우, 실제 타겟 포인트로 정밀 Ray를 발사하여 재검증
if (Runner.GetPhysicsScene().Raycast(origin, precisionDir, out var precisionHit, precisionDist, combinedMask))
{
    // 장애물을 뚫고 실제 상호작용 객체에 도달했는지 확인
    if (precisionHit.collider.GetComponentInParent<IInteractable>() != null) 
    { 
        return true; 
    }
}
```

### 3.2. 레이어 분리 최적화
물리 탐지 쿼리의 노이즈를 최소화하기 위해 `Default`, `Environment`, `Map` 레이어를 `obstacleMask`로 묶고, 상호작용 사물이 속한 `Interaction` 레이어와 독립적으로 비교 연산합니다.

### 3.3. UI 연동 및 MVVM 바인딩
* 모든 상호작용 가능 오브젝트는 `IInteractable` 인터페이스를 구현하여 행동 텍스트(`GetInteractText()`) 및 작동 가부를 통제합니다.
* 플레이어가 씬에 접속하면 DI 컨테이너를 통해 `InteractionViewModel` 인스턴스를 공유하고, 탐지 결과에 따른 텍스트 상태 변경 사항을 단방향 리액티브 흐름으로 `InteractionUI`에 바인딩합니다.

---

## 4. 데칼 및 투사체 시스템 (Decal & Projectile System)

### 4.1. 이모지 카드 습득 및 투척 시퀀스 (Sequence Flow)

#### A. 아이템 습득 흐름 (Pickup Flow)
```mermaid
sequenceDiagram
    autonumber
    actor Player as 플레이어 입력 (E)
    participant PIC as PlayerInteractionController
    participant IP as ItemPickup
    participant PI as PlayerInventory

    Player ->> PIC: Interaction 버튼 입력
    PIC ->> IP: Interact(Runner, InputAuthority) 호출
    IP ->> IP: RPC_Collect(sourcePlayer) [서버 권한 실행]
    IP ->> IP: Runner.GetPlayerObject(sourcePlayer) 탐색
    Note over IP, PI: GetComponentInChildren을 사용하여<br/>자식 구조로 분리된 인벤토리 탐색
    IP ->> PI: RPC_TryAddItem(ItemID, Amount, nextRecoveryCount)
    PI ->> PI: Internal_AddItem() 수행 및 빈 슬롯 삽입
    IP ->> IP: Runner.Despawn(Object) [오브젝트 월드 제거]
```

#### B. 데칼 카드 투척 흐름 (Throw Flow)
```mermaid
sequenceDiagram
    autonumber
    actor Player as 플레이어 입력 (우클릭)
    participant PIC as PlayerInteractionController
    participant PI as PlayerInventory
    participant NM as NetworkManager
    participant EP as EmojiProjectile

    Player ->> PIC: Throw 버튼 입력
    PIC ->> PI: SelectedSlotIndex 및 Items[index] 카드 확인
    PIC ->> NM: ItemDatabase.GetItem(ID) 데이터 조회
    PIC ->> EP: Runner.Spawn(ProjectilePrefab) 호출
    EP ->> EP: onBeforeSpawned() 에서 Initialize() 수행
    Note over PIC, EP: ThrowForce, UpwardForce,<br/>CardItemID 설정 동기화
    EP ->> EP: Spawned() [물리 발사 Force 적용 및 비행]
    EP -->> EP: OnCollisionEnter(Collision) 충돌 감지
    Note over EP: c.transform.root.CompareTag("Player") 검사로<br/>플레이어 자식 충돌체(Untagged) 무시
    EP ->> EP: SetStuckState(true) [속도 Zero, Kinematic 활성화]
    EP ->> EP: DecalCollider.RebuildSafe() [벽면 텍스처 투영]
    PIC ->> PI: RPC_ConsumeItem(index, 1) 소모 처리
```

### 4.2. 모서리 정렬 알고리즘 (Decal Edge Alignment)
데칼 투사체가 평면이 아닌 90도 꺾인 모서리(Corner) 및 엣지에 부착될 때, 한쪽 면으로만 치우치거나 투영 각도 한계로 잘려 나가는(Clipping) 결함을 해결하기 위한 수학적 기하 변환 연산입니다.

1. **BoxCollider 로컬 변환 (Edge Snap)**:
   * 충돌 대상이 `BoxCollider`인 경우, 레이캐스트 샘플링을 생략하고 충돌 월드 좌표를 해당 콜라이더의 로컬 공간으로 즉시 역변환합니다.
   * 로컬 변환 좌표의 각 축별 거리를 분석하여 가장 가까운 모서리 엣지 라인을 수학적으로 도출하고, 투사체의 피벗(중앙)을 해당 엣지 중심선에 완벽히 밀착(Snap)시킵니다.
2. **이등분선(Bisector) 회전 정렬**:
   * 두 인접 직교 평면 법선의 평균값인 이등분선 벡터(Bisector Normal)를 연산합니다.
   * 데칼의 투영 방향(Forward)을 `-bisectorNormal`로 정렬하고, 회전축을 `Quaternion.LookRotation(-bisectorNormal, transform.up)`으로 연산하여 투척 각도에 따른 상하 뒤집힘을 방지하고 양쪽 면에 정확히 5:5 비율로 데칼이 걸치게 만듭니다.
3. **투영 최적화 매개변수**:
   * 모서리 대각 투영 시의 깊이 손실을 방지하기 위해 `maxDistance = 2.5f`, `center.z = -0.3f` 오프셋을 고정 부여하여 볼륨을 확장합니다.

---

## 5. 핵심 파일 목록 (Core Files)

* **`InteractableProp.cs`**: 월드 사물의 물리 제어, 파괴 및 드롭 JSON 데이터 파싱 스폰 관리.
* **`PlayerInteractionController.cs`**: 카메라 시선 중심의 SphereCast+Raycast 이중 검출 및 투척 위치 보정.
* **`EmojiProjectile.cs`**: 투척된 카드의 물리 비행 상태 및 Stuck 시 데칼 투영 그래픽 셋업 관리.
* **`DecalColliderExtensions.cs`**: BoxCollider 기반 로컬 공간 모서리 엣지 및 이등분선 법선 도출 수학 유틸리티.
* **`EmojiCardData.cs`**: 개별 카드가 가질 고유 텍스처, 메쉬 머티리얼, 투사체 프리팹 등을 정의하는 ScriptableObject.
