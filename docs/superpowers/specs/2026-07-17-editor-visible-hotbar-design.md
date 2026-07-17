# 에디터 표시 핫바 설계

## 목표

GameScene을 Play Mode로 실행하지 않아도 핫바 슬롯 6개가 최종 외형으로 보이게 한다. 첫 슬롯은 선택 상태, 나머지 5개는 기본 상태이며 두 배경 Sprite 모두 원본 종횡비를 유지한다.

## 안전한 에디터 미리보기

- `InventoryUI`는 Edit Mode에서 `m_slotParent` 아래에 `Slot Prefab` 기반 미리보기 6개를 생성한다.
- 미리보기 오브젝트 이름은 `Hotbar Slot 1 (Preview)`부터 `Hotbar Slot 6 (Preview)`까지 사용한다.
- 미리보기에는 `HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild`를 적용해 Hierarchy와 Scene/Game View에는 보이되 씬 YAML과 빌드에는 저장하지 않는다.
- 첫 슬롯은 선택 Sprite, 나머지 5개는 기본 Sprite를 표시하며 아이콘과 수량 텍스트는 숨긴다.
- Edit Mode 재활성화나 직렬화 변경 시 기존 미리보기를 정리한 뒤 정확히 6개만 유지한다.
- Play Mode 진입 직전(`ExitingEditMode`)에 미리보기를 제거한다. 일반적인 에디터 비활성화나 테스트 실행 때는 미리보기를 유지한다. 런타임은 기존 `EnsureSlotCount(6)` 로직으로 실제 슬롯 6개를 생성하므로 12개로 중복되지 않는다.
- `m_slotParent` 또는 `m_slotPrefab`이 없으면 조용히 반환해 기존 안전 동작을 유지한다.

## 원본 비율

- 슬롯 배경 `Image.preserveAspect`를 항상 활성화한다.
- 기본 `Asset 19-8`과 선택 `Asset 15-8` 모두 원본 종횡비를 유지한다.
- 상태가 바뀔 때 `Image.SetNativeSize()`를 호출한다. 기본 Sprite는 149×149, 선택 Sprite는 149×192 RectTransform을 사용해 귀 돌출부 때문에 선택 슬롯 본체가 작아지지 않게 한다.

## 검증 기준

- Edit Mode에서 미리보기 자식이 정확히 6개이며 첫 슬롯만 선택 상태다.
- 모든 미리보기는 저장 방지 플래그를 가지며 아이콘과 수량이 숨겨져 있다.
- 기본/선택 전환 후 모두 `Image.preserveAspect == true`다.
- 기본/선택 전환 후 RectTransform 크기가 각각 Sprite의 네이티브 크기와 일치한다.
- `Slot Prefab` 자체에도 `m_PreserveAspect: 1`이 저장되어 있다.
- Play Mode에서는 미리보기와 실제 슬롯이 중복되지 않는다.
- 관련 EditMode 테스트와 전체 EditMode 테스트가 통과한다.
- 사용자 수정이 있는 `GameScene.unity`는 저장하거나 변경하지 않는다.
