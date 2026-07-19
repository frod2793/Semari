# 인게임 핫바 슬롯 리소스 적용 설계

## 목표

인게임 핫바 6개 슬롯에 제공된 UI 리소스를 적용하고, 선택 슬롯 변경 시 외곽 형태가 즉시 전환되도록 한다.

## 시각 규칙

- 기본 슬롯 배경은 `Assets/_Game/Art_2D/1x/Asset 19-8.png`를 사용한다.
- 선택 슬롯 배경은 `Assets/_Game/Art_2D/1x/Asset 15-8.png`를 사용한다.
- 두 리소스는 겹치지 않고 하나의 슬롯 배경 `Image.sprite`를 상태에 따라 교체한다.
- 원본 색상이 유지되도록 슬롯 배경 색상은 흰색으로 고정한다.
- 아이템 아이콘과 수량 텍스트는 기존 계층과 표시 로직을 유지한다.

## 구현 구조

`InventorySlotUI`에 기본/선택 Sprite 직렬화 필드를 추가한다. `SetSelected(bool)`은 선택 여부에 따라 `m_Selectable.sprite`를 교체하고 색상 틴트를 적용하지 않는다. `Slot Prefab`은 두 Sprite를 직접 참조하여 런타임 리소스 검색이나 경로 문자열에 의존하지 않는다.

## 상태 흐름

`InventoryUI.OnSelectionChanged`가 기존과 동일하게 각 슬롯의 `SetSelected`를 호출한다. 선택 슬롯만 `Asset 15-8`, 나머지는 `Asset 19-8`로 표시된다. 빈 슬롯을 초기화할 때도 선택 상태는 이후 `OnSelectionChanged`에서 복원된다.

## 오류 처리

Sprite 참조가 누락된 경우 현재 Sprite를 임의로 지우지 않는다. 에디터/테스트에서 프리팹 직렬화 참조를 검증하여 누락을 조기에 발견한다.

## 검증 기준

- `Slot Prefab`이 두 Sprite GUID를 모두 참조한다.
- 기본 상태에서 배경 Sprite가 `Asset 19-8`이다.
- 선택 상태에서 배경 Sprite가 `Asset 15-8`이다.
- 선택 해제 시 다시 `Asset 19-8`로 복원된다.
- 기존 아이템 아이콘, 수량, 클릭 및 선택 인덱스 동작이 유지된다.
- Unity 컴파일 오류가 없고 관련 EditMode 테스트가 통과한다.
- 인게임 GameScene에서 6개 핫바 슬롯과 선택 슬롯 외형을 화면으로 확인한다.
