# 플레이어 프리팹 세팅 가이드 (상호작용 시스템)

리팩토링을 통해 상호작용 로직이 `PlayerInteractionController`로 단일화되었습니다. 플레이어 프리팹의 정상 동작을 위해 다음 설정을 확인하십시오.

## 1. 컴포넌트 구성 (Component Setup)

플레이어(Player) 프리팹의 루트 오브젝트에 다음 컴포넌트가 올바르게 배치되어야 합니다.

- **PlayerInteractionController (필수)**: 신규 상호작용 핵심 컨트롤러.
- **SimpleNetworkPlayerController**: 이동 및 애니메이션 RPC 관리.
- **PlayerInputHandler**: 입력 데이터 수집.
- **NetworkObject**: Fusion 네트워크 동기화.

> [!IMPORTANT]
> **PlayerInteraction (구식)** 컴포넌트가 여전히 남아있다면 반드시 제거하십시오. 중복 로직으로 인해 상호작용이 두 번 실행될 수 있습니다.

---

## 2. PlayerInteractionController 상세 설정

에디터 인스펙터에서 다음 필드를 할당하십시오.

1. **Interaction Range**: 기본값 `3.0`. 필요에 따라 조정 가능합니다.
2. **Interaction Layer**: 상호작용할 사물들이 속한 레이어(예: `Props`)를 선택합니다.
3. **Hold Point**: 플레이어의 자식 오브젝트 중 물건을 들었을 때 위치할 `Transform`을 할당합니다. (보통 캐릭터의 오른손 또는 앞쪽 빈 오브젝트)
4. **Throw Force**: 물건을 던질 때의 힘 (기본값 `15`).
5. **Default Card**: (테스트용) 인벤토리가 비어있을 때 기본으로 투척할 이모지 카드 데이터입니다.

---

## 3. 애니메이션 연동 (Animation Integration)

상호작용 시 애니메이션이 재생되려면 다음 파라미터가 `Animator Controller`에 정의되어 있어야 합니다.

- **PickUp (Trigger)**: 물건을 집거나 레버와 상호작용할 때 트리거됩니다.
- **Throw (Trigger)**: 물건이나 이모지 카드를 던질 때 트리거됩니다.

---

## 4. 입력 액션 확인 (Input Actions)

`DevPirot.inputactions`에서 다음 맵핑을 확인하십시오.

- `Interact` 버튼: `E` (기본)
- `Throw` 버튼: `Mouse Left` (기본)

---

## 5. 최종 체크리스트
- [ ] `PlayerInteraction` 구식 컴포넌트가 제거되었는가?
- [ ] `Hold Point`에 적절한 Transform이 할당되었는가?
- [ ] `Interaction Layer`가 사물의 레이어와 일치하는가?
- [ ] `SimpleNetworkPlayerController`가 동일 오브젝트에 부착되어 있는가? (애니메이션 RPC 호출용)
