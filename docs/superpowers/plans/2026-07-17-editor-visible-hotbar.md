# 에디터 표시 핫바 구현 계획

1. `InventorySlotUIResourceTests`에 기본/선택 전환 모두 원본 비율과 Sprite 네이티브 크기를 유지해야 한다는 실패 테스트를 추가한다.
2. 에디터 미리보기 테스트를 추가해 슬롯 6개, 첫 슬롯 선택, 저장 방지 플래그, 중복 방지를 검증한다.
3. `InventorySlotUI.SetSelected`와 `Slot Prefab`의 배경 Image에 `preserveAspect`와 `SetNativeSize()`를 적용한다.
4. `InventoryUI`에 Edit Mode 전용 미리보기 생성·정리 생명주기를 추가하고 런타임 생성 로직과 분리한다.
5. 관련 테스트를 먼저 통과시킨 뒤 전체 EditMode 테스트와 Unity 콘솔을 확인한다.
6. GameScene이 변경되지 않았는지 확인하고 의도한 파일만 최종 커밋한다.
