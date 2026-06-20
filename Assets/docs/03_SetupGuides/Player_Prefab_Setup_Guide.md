# 플레이어 프리팹 및 에디터 상호작용 셋업 가이드 (Player & Editor Interaction Setup Guide)

본 문서는 리팩토링된 상호작용 및 발차기 시스템이 프로젝트 내에서 정상적으로 기동할 수 있도록 유니티 에디터 상에서의 플레이어 프리팹 구성, 물리 사물(Props) 셋업, 그리고 애니메이션 및 입력 데이터 매핑에 관한 지침을 총망라하여 가이드합니다.

---

## 1. 플레이어 프리팹 컴포넌트 구성 (Player Component Setup)

플레이어(Player) 프리팹의 루트 오브젝트 및 자식 계층에 다음 핵심 컴포넌트가 규칙에 맞게 배치되어 있어야 합니다.

### 1.1. 필수 컴포넌트 구조
* **Player (루트)**:
  * `NetworkObject`: Photon Fusion 네트워크 라이프사이클 동기화.
  * `NetworkTransform`: 실시간 물리 이동/회전 보간 동기화.
  * `CharacterController`: 월드 내 이동 충돌 물리 연산.
  * `SimpleNetworkPlayerController`: 이동 방향 결정 및 애니메이션 RPC 관리.
  * `NetworkCharacterBridge`: 카메라 정적 제어, IK 처리 및 비주얼 중개.
* **Input (자식 서브시스템)**:
  * `PlayerInputHandler`: 로컬 디바이스 입력 캡처 및 네트워크 매핑.
* **Inventory (자식 서브시스템)**:
  * `PlayerInventory`: 이모지 카드 목록 동기화 배열 관리.
  * `PlayerEquipment`: 장착 장비 및 이모지 카드 인게임 비주얼 제어.
* **Interaction (자식 서브시스템)**:
  * `PlayerInteractionController`: 시선 레이캐스트 기반 정밀 탐지 및 투척 연산 전담.
* **Missions (자식 서브시스템)**:
  * `PlayerMissionHandler`: 서버 발행 개인 미션 데이터 수집 및 UI 전달.

> [!IMPORTANT]
> **구식 컴포넌트 제거**  
> 플레이어 프리팹 내에 `PlayerInteraction` 또는 `PlayerEmojiController` 등 구 버전의 상호작용 컴포넌트가 남아있다면 **반드시 제거**해야 합니다. 중복 부착 시 RPC 이중 기동 및 NullReferenceException 등의 심각한 런타임 오류가 발생합니다.

---

## 2. 플레이어 컴포넌트 상세 인스펙터 설정

### 2.1. `PlayerInteractionController` 설정
1. **Interaction Range**: 기본값 `3.0`. 상호작용 감지 범위를 조정합니다.
2. **Interaction Layer**: 상호작용할 사물들이 배치될 물리 레이어 마스크(기본: `6번 Interaction`)를 선택합니다.
3. **Hold Point**: 자식 오브젝트 중 물건을 들어 올렸을 때 고정 배치시킬 기준 `Transform`을 할당합니다. (보통 캐릭터 손 위치의 빈 오브젝트)
4. **Throw Force**: 물건을 던질 때 가해지는 전방 힘 (기본값 `25.0`).
5. **Throw Upward Force**: 물건을 던질 때의 상향 보정 힘 (기본값 `2.0`).
6. **Emoji Spawn Offset**: 이모지 카드가 던져질 때의 초기 생성 위치 오프셋 (기본값 `(0, 1.5, 0.5)`).

### 2.2. `SimpleNetworkPlayerController` 설정
* **Kick Layer**: 발차기로 밀어내거나 물리 충격을 가해 파괴할 대상의 레이어 마스크를 선택합니다. (`Interaction Layer`와 동일하거나 `Props` 레이어를 포함하도록 권장합니다.)

---

## 3. 상호작용 오브젝트 및 프롭 설정 (Object & Prop Setup)

### 3.1. 사전 구성된 네트워크 사물 활용
에디터 내에 사전 셋업 완료된 아래 프리팹을 즉시 배치해 테스트할 수 있습니다.
* `Assets/_Game/Prefabs/Props/NetworkCrate.prefab` (상자)
* `Assets/_Game/Prefabs/Props/NetworkBarrel.prefab` (드럼통)

### 3.2. 신규 사물 설정 요건
에셋이나 새로운 메쉬를 사용하여 상호작용 물리 프롭을 직접 만들 경우 다음 요건을 준수하십시오.

1. **필수 컴포넌트 구성**:
   * **`NetworkObject`**: 네트워크 스폰 및 권한 통제 필수.
   * **`NetworkTransform`**: 위치 및 회전값 동기화.
   * **`Rigidbody`**: 물리 역학 연산 (Is Kinematic: Off 권장).
   * **`Collider`**: 상호작용 및 발차기 충돌 범위 설정.
   * **`InteractableProp`**: 물리 상태 전환 및 파괴/드롭 로직 컴포넌트.
2. **`InteractableProp` 속성 셋업**:
   * **Max Health**: 사물의 내구도 수치.
   * **Destroy Effect Prefab**: 파괴 완료 시 스폰될 파편(Debris) 프리팹 할당.
   * **중력 계수 (Gravity Ratio)**: `0~100` (기본 1.0). 유니티 물리 중력을 끄고 이 값에 비례하여 커스텀 중력이 적용됩니다.
   * **충돌 사용 (Collision)**: 체크 시 단단한 장애물로 동작하며, 해제 시 `isTrigger` 모드로 통과 가능하게 동작합니다.
   * **잡기 가능 (Grabable)**: 체크 시 `E` 키로 들어 올려 들고 다닐 수 있습니다.
   * **파괴 가능 (Breakable)**: 체크 시 발차기나 데미지 공격에 의해 내구도가 깎이며, 파괴 완료 시 아이템 드롭을 트리거합니다.
   * **드롭 높이 보정 (Drop Spawn Height)**: 아이템이 생성될 팝업 높이 오프셋 (기본 1.0).
   * **드롭 테이블 키 (Drop Table Key)**: `Resources/Data/Props/` 하위에 위치한 JSON 드롭 데이터의 파일 이름을 기입합니다 (예: `Prop_Box_Wood`).
   * **Info Settings (이름/설명 로컬라이징 키)**: UI 안내창에 표시될 오브젝트 이름(`Object Name Key`) 및 설명(`Object Desc Key`) 로컬라이징 번역 키를 기입합니다.
3. **사물 물리 레이어 설정**:
   * 오브젝트의 레이어를 플레이어의 `Interaction Layer` 에 포함된 레이어(예: `Props`, `Interaction`)로 설정해야 올바르게 탐지됩니다.

### 3.3. 파편 (Debris) 프리팹 구성 요건
사물이 파괴되었을 때 생성될 파편 잔재물 프리팹은 다음 조건을 충족하도록 구성해야 합니다.
1. **자식 오브젝트 (Mesh Pieces)**:
   * 개별 파편 조각들에 **Rigidbody**가 있어야 폭발력(`AddExplosionForce`)이 가해져 사방으로 날아갑니다.
   * 바닥에 안정적으로 안착하기 위해 **Collider**를 포함시켜야 합니다.
2. **루트 오브젝트 (Root)**:
   * **TimedDestroy** 컴포넌트를 부착하여, 3~5초 뒤 파편들이 자동으로 씬에서 지워지게 설정함으로써 런타임 메모리 과부하를 방지합니다.
3. **파편 전용 레이어**:
   * 파편 조각들이 플레이어의 조준 레이캐스트나 물리 충돌 이동을 방해하지 않도록 **`Ignore Raycast`** 또는 **`Debris`** 전용 레이어를 적용해야 합니다.

---

## 4. 애니메이션 및 입력 시스템 설정

### 4.1. 애니메이터 파라미터 (Animator Parameters)
상호작용 연출 및 공격 동작이 정상 갱신되려면 `Animator Controller` 상에 다음 파라미터가 정확하게 설계되어야 합니다.
* **PickUp (Trigger)**: 물건을 집어올리거나 장치를 가동할 때 트리거됩니다.
* **Throw (Trigger)**: 물체 및 이모지 카드를 던질 때 트리거됩니다.
* **Kick (Trigger)**: 플레이어 발차기 공격 모션을 갱신할 때 사용됩니다.

### 4.2. 입력 액션 맵핑 (Input Actions Setup)
`Assets/_Game/Input/DevPirot.inputactions` 프로파일 상에 바인딩된 기본 단축키 현황입니다.
* **Interact**: `E` 키 (물건 집기, 상호작용 사용)
* **Throw**: `Mouse Right` (선택된 이모지 카드 및 든 물체 전방 투척)
* **Kick**: `F` 키 (발차기 공격 실행)

---

## 5. 트러블슈팅 및 체크리스트 (Troubleshooting)

* **물건이 집히지 않는 경우**:
  * 사물의 물리 레이어가 플레이어의 `Interaction Layer` 마스크 범위에 들어가 있는지 확인하십시오.
  * 사물의 콜라이더 컴포넌트가 활성화되어 있는지 점검하십시오.
* **발차기를 가해도 사물이 미동도 하지 않는 경우**:
  * 사물의 Rigidbody 설정 중 `Is Kinematic` 속성이 켜져(True) 있는지 확인하십시오. (집혀있는 들기 상태가 아닐 때는 Kinematic이 꺼져 있어야 물리 충격을 수용합니다.)
* **네트워크 동기화 오류 (Client/Proxy 불일치)**:
  * 씬에 직접 배치한 오브젝트의 경우, 씬 기동 후 VContainer 의존성 주입이 안정적으로 완료되도록 프리팹에 `NetworkObject`가 있는지와 `Spawned` 시점의 로그를 교차 진단하십시오.
