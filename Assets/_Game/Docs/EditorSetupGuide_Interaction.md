# 상호작용 및 발차기 시스템 에디터 설정 가이드

구현된 상호작용 시스템이 정상적으로 동작하기 위해 유니티 에디터에서 필요한 설정 단계입니다.

## 1. 플레이어 설정 (Player Setup)

플레이어 프리팹(또는 씬의 플레이어 오브젝트)에 다음 설정을 적용합니다.

### PlayerInteractionController 컴포넌트
1. **컴포넌트 추가**: 플레이어의 최상단 오브젝트에 `PlayerInteractionController`를 추가합니다. (기존 `PlayerEmojiController`가 있다면 제거하세요.)
2. **Hold Point 할당**: 플레이어의 손 위치에 빈 `GameObject`를 생성하고 `Hold Point` 필드에 할당합니다. 이 위치는 물건을 집었을 때 유지될 위치와 회전값을 결정합니다.
3. **Interaction Layer 설정**: 상호작용하려는 사물들이 포함된 레이어(예: `Props`, `Interactable`)를 `Interaction Layer` 마스크로 선택합니다.
4. **Interaction Range**: 적절한 거리(기본 2.0)를 설정합니다.

### SimpleNetworkPlayerController 컴포넌트
1. **Kick Layer 설정**: 발차기로 밀어내거나 타격하려는 사물들의 레이어를 `Kick Layer` 마스크로 선택합니다. (`Interaction Layer`와 동일하게 설정하는 것을 권장합니다.)

---

## 2. 사물 설정 (Object & Prop Setup)

### 신규 네트워크 사물 프리팹 활용
이미 설정을 마친 다음 프리팹들을 즉시 사용할 수 있습니다:
- `Assets/_Game/Prefabs/Props/NetworkCrate.prefab`
- `Assets/_Game/Prefabs/Props/NetworkBarrel.prefab`

### 신규 사물 설정 체크리스트
직접 새로운 사물을 만들 경우 다음 사항을 준수하십시오:
1. **필수 컴포넌트**:
    - `NetworkObject`: 네트워크 동기화 필수.
    - `NetworkTransform`: 위치 및 회전 동기화.
    - `Rigidbody`: 물리 시뮬레이션 (Is Kinematic: Off 권장).
    - `Collider`: 충돌 영역.
    - `InteractableProp`: 상호작용 및 파괴 로직.
2. **InteractableProp 설정**:
    - `Max Health`: 사물의 내구도.
    - `Destroy Effect Prefab`: 파괴 시 생성될 **Debris(파편)** 프리팹 할당. (IndieKit의 `_debris` 프리팹 권장)
    - **중력 계수 (Gravity Ratio)**: `0~100` (기본 1.0). 유니티 기본 중력을 끄고 이 값에 비례하여 커스텀 중력이 적용됩니다.
    - **충돌 사용 (Collision)**: 체크 시 물리 충돌, 해제 시 `isTrigger`로 동작 (상호작용 가능).
    - **잡기 가능 (Grabable)**: 체크 시 `E` 키로 들어 올리기 가능.
    - **파괴 가능 (Breakable)**: 체크 시 공격에 의해 파괴 및 아이템 드롭 실행.
    - **드롭 높이 보정 (Drop Spawn Height)**: 아이템이 스폰될 높이 오프셋입니다. 바닥 아래로 꺼지는 경우 이 값을 늘리십시오 (기본 1.0).
    - **드롭 아이템 (Drops)**: `Drop Table Key` 필드에 **파일 이름** 입력 (예: `Prop_Box_Wood`). 해당 파일은 `Assets/_Game/Resources/Data/Props/` 경로에 있어야 합니다.
    - **정보 설정 (Info Settings)**:
        - **Object Name Key**: 이름 로컬라이징 키 (예: `{object_name_box}`)
        - **Object Desc Key**: 설명 로컬라이징 키 (예: `{object_desc_box}`)

### 2.2. 파편(Debris) 프리팹 구성
파워 오브젝트 파괴 시 생성될 잔재물 프리팹(예: `crate_01_debris`)은 다음 조건을 갖추어야 합니다.

1.  **자식 오브젝트 (Mesh)**:
    -   개별 파편 조각들에 **Rigidbody**가 있어야 `AddExplosionForce` 물리 효과가 적용됩니다.
    -   바닥에 떨어지는 연출을 위해 **Collider**가 포함되어야 합니다.
2.  **루트 오브젝트 (Root)**:
    -   **TimedDestroy** 스크립트 부착: 파편이 무한히 쌓이지 않도록 자동 제거 시간을 설정합니다 (추천: 3~5초).
3.  **레이어(Layer) 설정**:
    -   파편들은 플레이어의 이동이나 공격 레이캐스트를 방해하지 않도록 **`Ignore Raycast`** 또는 별도의 **`Debris`** 레이어로 설정하는 것이 좋습니다.
3. **레이어 설정**:
    - 사물의 레이어를 플레이어의 `Interaction Layer` 에 포함된 레이어(예: `Props`)로 설정하십시오.

---

## 3. 입력 시스템 확인 (Input System)

`Assets/_Game/Input/DevPirot.inputactions` 파일에서 다음 액션들이 올바르게 바인딩되어 있는지 확인합니다.

- **Interact**: 상호작용 및 물건 집기 (기본값: `E`)
- **Throw**: 물건 던지기 및 이모지 투척 (기본값: `Mouse Left`)
- **Kick**: 일반 발차기 (기본값: `F`)
- **Drop**: (선택) 들고 있는 물체 단순히 내려놓기

---

## 4. 트러블슈팅 (Troubleshooting)

- **물건이 집히지 않음**: 사물의 `Collider`가 충돌 레이어와 일치하는지, 그리고 `IPickable` 인터페이스를 구현한 `InteractableProp`이 부착되어 있는지 확인하세요.
- **발차기 시 사물이 움직이지 않음**: 사물의 `Rigidbody`에서 `Is Kinematic`이 체크되어 있는지 확인하세요. (집힌 상태가 아닐 때는 체크 해제되어 있어야 합니다.)
- **네트워크 동기화 문제**: 모든 상호작용 사물은 반드시 `NetworkObject`를 가지고 있어야 하며, 씬에 미리 배치하거나 `Runner.Spawn`으로 생성되어야 합니다.
