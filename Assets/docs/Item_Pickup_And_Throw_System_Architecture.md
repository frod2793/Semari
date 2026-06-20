# 아이템 획득 및 투척 시스템 아키텍처 문서

본 문서는 플레이어 하이어라키 분할 리팩토링 이후 발생한 아이템 투척/획득 시스템의 구조 분석, 클래스 간 관계, 물리 및 네트워크 데이터 흐름을 기록하고 향후 유지보수를 돕기 위해 작성되었습니다.

---

## 1. 클래스 다이어그램 (Class Diagram)

아래 다이어그램은 아이템 수집 및 카드 투척에 관여하는 핵심 C# 데이터 객체 및 유니티 컴포넌트 간의 결합 관계를 보여줍니다.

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

## 2. 시퀀스 및 로직 흐름 (Sequence & Logic Flow)

### A. 아이템 습득 흐름 (Pickup Flow)
월드에 배치되거나 투척 후 부착된 카드를 플레이어가 상호작용(E키)하여 습득하는 시퀀스입니다.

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

### B. 데칼 카드 투척 흐름 (Throw Flow)
인벤토리에 있는 이모지 카드를 선택하여 마우스 우클릭으로 투사체를 던지는 시퀀스입니다.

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

---

## 3. 리팩토링 직후 오작동 원인 분석

1. **아이템 습득 실패 (해결 완료)**:
   * `ItemPickup`이 플레이어 루트 오브젝트에서 `TryGetComponent`로 인벤토리를 직접 찾으려다 실패했습니다. 프리팹 분할로 인해 `PlayerInventory`가 자식 계층으로 이동했기 때문입니다.
   * `GetComponentInChildren`으로 수정하여 해결 완료되었습니다.

2. **투사체 발사 직후 멈춤 및 비행 불가**:
   * 플레이어 프리팹 분할로 인해 `Interaction`, `Inventory` 등 자식 오브젝트가 생성되었습니다. 이 자식 오브젝트들의 태그는 `"Untagged"`입니다.
   * `EmojiProjectile`이 생성되자마자 스폰 위치 오프셋 상에서 이 자식 오브젝트들과 물리적 충돌이 발생합니다.
   * 기존 로직은 `c.gameObject.CompareTag("Player")`만 제외 처리했으므로 자식 오브젝트(Untagged)는 외부 장애물로 인식해 1프레임만에 `IsStuck` 상태로 전환되는 오작동이 유발되었습니다.
   * 이를 위해 충돌 판단 메서드(`IsValidCollision`) 내에서 충돌체의 `transform.root`를 추적해 플레이어 계층에 속하는지 광범위하게 검사해야 합니다.

3. **의존성 복구 및 안전 조치**:
   * 네트워크 레이턴시나 스폰 타이밍 렉으로 인해 물리 발사 시 힘(`ThrowForce`)이 0으로 누락될 수 있으므로, `Spawned()`에서 안전 폴백(Fallback) 값을 설정해야 물리적 비행이 완벽히 안정화됩니다.
