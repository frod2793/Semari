# 임시 고가치 전리품 전용 프리팹 설계

## 목표

`GameScene`에 이미 배치된 `HighValueLoot_1`, `HighValueLoot_2`, `HighValueLoot_3`의 위치를 유지하면서, 기존 이모지 카드 공용 프리팹과 분리된 임시 고가치 전리품 전용 네트워크 프리팹을 사용한다. 플레이어는 전리품을 손에 든 뒤 가방에 저장할 수 있고, 저장 성공 시 가방 용량을 소비하면서 소지금을 즉시 얻는다.

## 확정 범위

- 기존 세 배치물의 이름과 Transform을 유지한다. `NetworkObject.SortKey`는 전용 프리팹 GUID로 인해 달라지는 `GlobalObjectId`를 기반으로 Fusion이 재산출한 값을 수용한다.
- `world_card.prefab`을 Unity Editor API로 복제해 전용 프리팹을 만든다.
- 신규 프리팹 경로는 `Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab`이다.
- 신규 프리팹은 임시 리소스이므로 별도 3D 모델을 제작하지 않고 기존 카드 Mesh와 Renderer를 재사용한다.
- 원본 `world_card.prefab`, 배럴, 다른 씬 오브젝트는 수정하지 않는다.
- 랜덤 스폰과 전리품 테이블은 도입하지 않는다.

## 데이터 계약

| 항목 | 값 |
|---|---|
| ItemData | `Assets/_Game/Data/Items/Temporary/TemporaryHighValueLoot.asset` |
| ID | `1001` |
| 표시 이름 | `임시 고가치 전리품` |
| 최대 스택 | `1` |
| 가방 저장 | `true` |
| 가방 용량 비용 | `100` |
| 판매가 | `1000` |
| 아이콘 | `Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png` |
| 월드 프리팹 | `Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab` |
| 장착 프리팹 | `null` |

`ItemDatabase.asset`에는 이 `ItemData`가 정확히 한 번 등록되어야 한다. ID `1001` 충돌이 발견되면 다른 ID를 임의로 선택하지 않고 구현을 중단한다.

## 프리팹 구조

전용 프리팹은 `world_card.prefab`의 다음 동작 구성을 그대로 보존한다.

- `NetworkObject`
- `NetworkRigidbody3D`
- `ItemPickup`
- `NetworkObjectGravity`
- `Rigidbody`
- `BoxCollider`
- Interpolation Target의 Mesh와 Renderer
- `EmojiCardWorldVisuals`

`ItemPickup.m_itemData`는 `TemporaryHighValueLoot.asset`으로 고정한다. `EmojiCardWorldVisuals`는 이름과 달리 일반 `ItemData.Icon`도 표시할 수 있어야 하며, `EmojiCardData`일 때만 카드 전용 Material을 적용한다. 신규 프리팹에는 원본과 다른 GUID와 `FusionPrefab` 라벨이 필요하다.

원본 프리팹은 이모지 카드의 공용 월드·장착 프리팹으로 계속 사용되므로 수정하지 않는다.

## 씬 전환 방식

현재 세 오브젝트는 `world_card.prefab` 인스턴스다. 구현 시 각 인스턴스에서 다음 값을 먼저 기록한다.

- 이름
- 부모 Transform
- 로컬 위치·회전·크기
- 활성 상태
- 교체 전 `NetworkObject.SortKey`(진단용이며 복원 대상이 아님)

그 후 전용 프리팹 인스턴스로 교체하고 이름과 Transform 상태를 복원한다. Fusion은 프리팹 교체로 변경된 `GlobalObjectId`를 기반으로 각 `NetworkObject.SortKey`를 다시 산출하므로 과거 숫자를 강제로 복원하지 않는다. 저장과 재베이크 후 승인된 산출값은 `HighValueLoot_1=2741890477`, `HighValueLoot_2=2560278373`, `HighValueLoot_3=423021402`이며, 세 값은 0이 아니고 서로 고유하며 재저장·재베이크 후에도 안정적으로 유지되어야 한다. 최종 씬에는 전용 프리팹 인스턴스가 정확히 세 개 있어야 하며 이름은 `HighValueLoot_1~3`이어야 한다. 기존 `world_card.prefab` 인스턴스에 대한 `m_itemData` 오버라이드만 남기는 방식은 허용하지 않는다.

씬은 이미 사용자 미커밋 변경을 포함하므로 전체 파일 교체, checkout, reset을 금지한다. 구현 전후 diff를 비교해 이번 기능에서 새로 발생한 변경이 세 인스턴스의 프리팹 교체에 한정되는지 확인한다.

## 런타임 데이터 흐름

1. 플레이어가 `ItemPickup`을 상호작용해 손에 든다.
2. 가방 저장 입력이 `PlayerInteractionController.TryStoreHeldItemInBag()`로 전달된다.
3. 서버 권위 `PlayerInventory`가 `CanStoreInBag`, 남은 용량과 수량을 검증한다.
4. 성공하면 가방 용량 `100`을 사용하고 소지금에 `1000`을 더한다.
5. 저장 성공 후에만 손에 든 상태를 해제하고 월드 `NetworkObject`를 despawn한다.
6. 실패하면 가방, 소지금, 손에 든 상태와 월드 오브젝트를 변경하지 않는다.

기존 가방 저장 경로를 재사용하며 새로운 런타임 시스템이나 UI를 추가하지 않는다.

## 실패 처리

- ItemData 또는 프리팹이 없으면 씬을 저장하지 않는다.
- ID `1001`이 충돌하면 작업을 중단한다.
- 세 배치물 중 하나라도 누락·중복되거나 필수 컴포넌트가 없으면 씬을 저장하지 않는다.
- 활성 씬이 정확히 `Assets/_Game/Scenes/GameScene.unity`가 아니면 자동 전환·저장하지 않는다.
- 프리팹 교체 후 이름 또는 Transform이 달라지면 씬 저장 전에 원래 값으로 복원한다. SortKey는 과거 값을 복원하지 않고 Fusion 재베이크 후 승인값, nonzero, 상호 고유성과 재저장 안정성을 검사한다.
- Fusion 프리팹 등록 또는 라벨을 확인할 수 없으면 런타임 완료로 판정하지 않는다.

## 검증 계약

EditMode 계약 테스트는 다음을 확인한다.

- ItemData의 경제 값과 아이콘이 확정값과 일치한다.
- ItemData가 중앙 DB에 정확히 한 번 등록된다.
- `ItemData.WorldPrefab`이 전용 프리팹을 참조한다.
- 전용 프리팹이 원본과 다른 GUID를 갖는다.
- 전용 프리팹에 필수 네트워크·물리·픽업 컴포넌트가 존재한다.
- 전용 프리팹의 `ItemPickup.m_itemData`가 ItemData를 참조한다.
- 전용 프리팹에 `FusionPrefab` 라벨이 있다.
- `GameScene`에 전용 프리팹 인스턴스가 정확히 세 개 존재한다.
- 세 인스턴스의 이름과 Transform이 교체 전 기준값과 일치한다.
- 세 SortKey가 현재 저장된 씬 YAML에서 Fusion 재베이크 승인값(`2741890477`, `2560278373`, `423021402`)과 각각 일치하고, 0이 아니며 서로 고유하다.

계약 테스트 단독 실행은 현재 저장된 YAML만 검사하며 재베이크 안정성을 스스로 증명하지 않는다. 안정성 검증은 Unity Editor에서 Fusion Bake를 수행하고 씬을 저장한 뒤 씬을 다시 로드한 다음 동일한 EditMode 계약 테스트를 재실행하여 승인값, nonzero, 상호 고유 조건이 그대로 통과하는 것으로 증명한다.

기능 단위 완료 시 Unity 스크립트 컴파일, Console 신규 오류 0건, 대상 EditMode 테스트와 하네스 검사를 실행한다. 실제 2인 호스트·클라이언트 획득 및 Player Build는 이번 임시 배치의 필수 완료 조건에서 제외하고 미실행 경계로 보고한다.
