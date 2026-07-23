# 아이템 획득 규칙 정합화 설계

## 1. 문서 상태

- 상태: 사용자 승인 기반 설계 명세, 구현 계획 작성 전
- 기준 규칙: `docs/GameRules.md`
- 대상 프로젝트: `GW_Devpirot`
- 대상 런타임: Unity 6000.3.19f1, Fusion, VContainer
- 구현 원칙: 서버 권한, 이모지 핫바와 전리품 가방 분리, 공용 스테이지 재화

이 문서는 갱신된 게임 규칙과 현재 아이템 획득 구현 사이의 모순을 제거하기 위한 설계다. 타 에이전트는 이 문서를 기준으로 별도의 구현 계획을 작성한 뒤 작업하며, 여기에 정의되지 않은 인벤토리 확장이나 아이템 교체 기능을 추가하지 않는다.

## 2. 확정된 규칙

### 2.1 이모지 카드

1. 이모지 카드는 플레이어가 일정 거리 안으로 접근하면 자동 획득한다.
2. 이모지 카드는 수동 상호작용, 손으로 들기, 가방 저장, 금액 환전 대상이 아니다.
3. 획득한 이모지 카드는 화면 하단의 6칸 핫바에만 저장한다.
4. 핫바 한 칸에는 한 종류만 저장하며 한 종류의 최대 수량은 9장이다.
5. 기본 지급은 `! 위험`, `→ 방향`, `✓ 확인` 3종을 각각 5장으로 한다.
6. 새로운 종류는 빈 슬롯에 획득 순서대로 저장한다.
7. 이모지 카드는 버리거나 판매하지 않고 투척 사용만 허용한다.
8. 획득 직후 현재 선택 슬롯을 변경하거나 손 장착 모델을 표시하지 않는다.
9. 플레이어에게 획득 거부 선택지를 제공하지 않는다.

### 2.2 핫바 한도 보장 정책

선택된 정책은 런타임 자동 교체나 숨은 저장소가 아니라 **스테이지 콘텐츠 사전 제한**이다.

1. 한 스테이지에서 기본 지급과 정적 필드 배치를 합친 이모지 종류는 최대 6종이다.
2. 기본 지급 종류는 플레이어 한 명이 모든 정적 카드를 획득하더라도 9장을 넘지 않도록 종류별 필드 배치를 최대 4장으로 제한한다.
3. 기본 지급에 없는 신규 종류는 종류별 정적 필드 배치를 최대 9장으로 제한한다.
4. 위 계산은 멀티플레이어 중 한 명이 해당 스테이지의 정적 카드를 모두 획득하는 최악의 경우를 기준으로 한다.
5. 투척 뒤 회수되는 카드는 사용으로 감소한 수량을 되돌리는 흐름이므로 정적 배치 한도 계산에서 제외한다.
6. 잘못된 스테이지 구성은 에디터 검증과 라운드 시작 전 검증에서 차단한다.
7. 런타임 핫바 추가 실패는 정상 게임 규칙이 아니라 데이터 또는 권한 불변식 위반으로 기록하고 월드 카드를 보존한다.

### 2.3 전리품과 가방

1. 일반 전리품은 자동 획득하거나 핫바에 저장하지 않는다.
2. 일반 전리품은 잡기 키로 한 개만 손에 들 수 있다.
3. 들고 있는 전리품은 내려놓거나 던질 수 있다.
4. 가방 키를 유지하면 손에 든 전리품 또는 바라보는 전리품을 가방에 저장할 수 있다.
5. 가방 키를 저장 완료 전에 놓으면 진행을 취소하고 아이템 상태를 유지한다.
6. 가방에 저장된 전리품은 필드에서 제거되고 해당 스테이지에서 다시 꺼낼 수 없다.
7. 플레이어별 가방 용량, 가방 내용, 무게 기반 감속은 기존처럼 개별 상태로 유지한다.
8. 이모지 카드와 `CanStoreInBag == false`인 진행용 아이템은 가방 저장을 거부한다.

### 2.4 공용 스테이지 재화

1. 재화는 플레이어별 지갑이 아니라 라운드 전체가 공유하는 스테이지 재화다.
2. 라운드 시작값은 0이다.
3. 어느 플레이어가 전리품을 가방에 넣어도 공용 재화에 아이템 가격이 한 번만 더해진다.
4. 모든 플레이어의 HUD는 동일한 공용 재화를 표시한다.
5. 가방 저장 실패, 취소, 중복 요청에는 재화를 지급하지 않는다.
6. 스테이지 재화는 로컬 플레이어 세션 지갑으로 저장하지 않는다.

## 3. 현재 구현과의 모순

| 번호 | 현재 상태 | 규칙과의 충돌 |
| ---: | --- | --- |
| 1 | `PlayerInteractionController.TryCollectNearbyEmojiCards`가 근접 자동 획득을 수행한다. | 자동 획득 자체는 일치한다. |
| 2 | `HandleInteract`가 이모지에 E 상호작용을 허용한다. | 자동 획득 전용 규칙과 충돌한다. |
| 3 | `ItemPickup.GetInteractText`가 이모지에도 손에 들기 문구를 반환한다. | 이모지는 손으로 들 수 없다는 규칙과 충돌한다. |
| 4 | `InventoryLogicPrecisionTest.Test_09_08`이 E 획득을 정상 동작으로 검증한다. | 갱신된 규칙과 반대인 회귀 계약이다. |
| 5 | 모든 이모지 에셋의 `m_maxStack`이 99다. | 슬롯당 최대 9장 규칙과 충돌한다. |
| 6 | 시작 로드아웃 에셋과 지급 경로는 존재하지만 지급 실패 반환값을 무시하고 성공 처리하며, 잘못된 로드아웃도 경고 후 라운드를 계속한다. | 획득 거부 불가와 콘텐츠 사전 차단 규칙을 보장하지 못한다. |
| 7 | `PlayerInventory.DropCurrentItem`이 선택된 이모지를 월드에 드롭할 수 있다. | 이모지는 투척 사용만 가능하다는 규칙과 충돌한다. |
| 8 | `HandleStoreInBag`이 손에 든 아이템만 처리한다. | 바라보는 전리품도 저장 가능하다는 규칙이 누락됐다. |
| 9 | 가방 입력을 누른 틱에 즉시 저장한다. | 유지 진행과 해제 취소 규칙이 누락됐다. |
| 10 | `PlayerInventory.Wallet`이 플레이어별 네트워크 상태다. | 공용 스테이지 재화 규칙과 충돌한다. |
| 11 | HUD와 `SessionContextService`가 로컬 지갑을 사용한다. | 모든 플레이어가 같은 스테이지 재화를 봐야 한다는 규칙과 충돌한다. |

## 4. 구현 분할

독립적으로 검증할 수 있도록 두 단계로 나눈다.

### 단계 A: 이모지 자동 획득과 핫바 계약

- 기본 지급 데이터와 라운드 시작 지급
- 이모지 자동 획득 전용 경로
- 수동 획득 및 손에 들기 안내 제거
- 6종/9장 제한
- 정적 스테이지 배치 검증
- 이모지 버리기 차단

단계 A 완료 시 전리품과 공용 재화 변경 없이 이모지 규칙만 독립적으로 검증할 수 있어야 한다.

### 단계 B: 전리품 가방과 공용 재화 계약

- 손에 든 대상과 바라보는 대상의 가방 저장
- 1.5초 유지 진행과 입력 해제 취소
- 플레이어별 `Wallet` 제거
- 서버 권한 공용 스테이지 재화 도입
- HUD와 자동화 관측 갱신

단계 B 완료 시 전리품 저장 한 번이 개인 가방과 공용 재화를 원자적으로 한 번만 변경해야 한다.

## 5. 단계 A 설계

### 5.1 기본 지급 데이터

기존 `EmojiStartingLoadoutData`와 `EmojiStartingLoadout.asset`을 재사용한다. 데이터에는 정확히 세 개의 `EmojiCardData` 참조와 카드별 지급 수량이 이미 저장되어 있으며 `GameScene`의 `GameManager.m_startingEmojiLoadout`에도 연결되어 있다.

기본 에셋의 확정 매핑은 다음과 같다.

| 의미 | 에셋 | 아이템 ID | 수량 |
| --- | --- | ---: | ---: |
| `! 위험` | `Emoji_00_Exclamation.asset` | 200 | 5 |
| `→ 방향` | `Emoji_12_Right.asset` | 212 | 5 |
| `✓ 확인` | `Emoji_04_Good.asset` | 204 | 5 |

서버는 라운드 시작 참가자 전원의 `PlayerInventory`가 준비된 후, 기존 단서 배포와 별도의 단 한 번 실행되는 지급 게이트를 통해 세 종류를 지급한다. 구현 시 다음 기존 결함을 보완한다.

1. `StartGame`은 로드아웃 누락 또는 `ValidateLoadout` 실패 시 `Playing`으로 진입하지 않는다.
2. 모든 초기 참가자의 핫바에 세 종류를 전부 넣을 수 있는지 먼저 검사한다.
3. 전체 참가자의 사전 검사가 통과한 뒤에만 실제 지급한다.
4. `Internal_TryAddItem` 반환값이 하나라도 실패하면 성공 로그와 `m_hasGrantedStartingLoadout = true`를 기록하지 않는다.
5. 재시뮬레이션이나 참가자 준비 재검사로 중복 지급하지 않는다.

### 5.2 핫바 규칙

기존 `HotbarItemPolicy`를 확장해 다음 값을 단일 출처로 제공한다.

- `SlotCount = 6`
- `MaxStackPerType = 9`
- `CanStore(ItemData)`는 `EmojiCardData`만 허용
- `CanDrop(ItemData)`는 이모지에 대해 `false`
- `ShouldShowEquippedModel(ItemData)`는 이모지에 대해 `false`

`PlayerInventory.HandSlotCount`와 UI의 슬롯 수는 이 정책의 6을 사용한다. 에셋의 `MaxStack`도 9로 맞추되, 핫바 추가 로직은 잘못 설정된 에셋이 있어도 정책 상한 9를 넘기지 않도록 `min(itemData.MaxStack, 9)`를 사용한다.

### 5.3 자동 획득 전용 경로

수동 `IInteractable.Interact`와 자동 수집 명령을 분리한다.

1. `PlayerInteractionController`의 서버 근접 스캔이 `EmojiCardData`인 `ItemPickup`을 찾는다.
2. 자동 수집 전용 메서드가 플레이어, 아이템 데이터, 수량, 회수 횟수를 검증한다.
3. `PlayerInventory.Internal_TryAddItem`이 전체 수량을 원자적으로 저장한다.
4. 저장 성공 후에만 월드 `NetworkObject`를 Despawn한다.
5. 저장 실패 시 오브젝트를 보존하고 불변식 위반 원인을 한 번만 진단한다.

`HandleInteract`, 조준 대상 탐지, 상호작용 안내는 이모지 카드를 제외한다. 따라서 이모지가 근처에 있어도 E 안내, 손에 들기 애니메이션, held-object 상태가 발생하지 않는다.

### 5.4 획득 순서와 선택 상태

- 동일 종류가 있으면 해당 슬롯에 수량을 더한다.
- 신규 종류는 인덱스가 가장 낮은 빈 슬롯에 넣어 획득 순서를 유지한다.
- 기존처럼 현재 선택 슬롯을 기준으로 빈 슬롯 탐색을 회전시키지 않는다.
- 획득 전후 `SelectedSlotIndex`는 유지한다.
- 사용 시에만 선택 슬롯의 수량을 감소시킨다.

`Internal_SelectFirstItemSlot`은 호출되지 않고 정책에도 반하므로 제거한다. 다른 코드나 직렬화 자산이 참조하지 않는지 검색한 뒤 삭제한다.

### 5.5 정적 콘텐츠 검증

Editor 전용 `EmojiStageCapacityValidator`를 추가한다. 검증 입력은 시작 지급 데이터와 씬의 정적 `ItemPickup`이다.

검증 규칙:

1. 시작 지급 항목은 서로 다른 `EmojiCardData` 정확히 3종이어야 한다.
2. 각 시작 지급 수량은 5이고 각 에셋 ID는 유효해야 한다.
3. 정적 필드 이모지와 시작 지급을 합친 종류 수는 6 이하여야 한다.
4. 시작 지급 종류의 정적 필드 수량 합계는 종류별 4 이하여야 한다.
5. 신규 종류의 정적 필드 수량 합계는 종류별 9 이하여야 한다.
6. `ItemPickup.Amount`가 1 미만이면 오류다.
7. 일반 전리품과 동적 투사체 프리팹은 이 계산에서 제외한다.

GameScene 계약 테스트가 위 검증기를 실행한다. 런타임 라운드 시작 전에도 같은 순수 검증 규칙으로 로드아웃을 확인하고 실패 시 라운드를 시작하지 않으며 명확한 오류를 남긴다.

## 6. 단계 B 설계

### 6.1 가방 저장 상태 머신

가방 저장은 `Idle → Holding → Committed` 또는 `Cancelled` 상태로 처리한다.

1. 가방 입력이 처음 눌리면 대상 우선순위를 결정한다.
   - 손에 든 유효한 전리품
   - 손에 든 대상이 없으면 현재 조준 중이며 상호작용 범위와 시야 검증을 통과한 전리품
2. 대상이 `EmojiCardData`이거나 `CanStoreInBag == false`이면 시작하지 않는다.
3. 유효한 대상이면 대상 `NetworkId`와 1.5초 `TickTimer`를 서버 상태로 저장한다.
4. 입력을 유지하는 동안 대상 동일성, 거리, 시야, 소유 상태를 매 틱 확인한다.
5. 1.5초 이전에 키를 놓거나 대상이 무효화되면 취소한다.
6. 타이머가 끝나면 서버가 저장 트랜잭션을 한 번만 커밋한다.
7. 성공 시 필드 오브젝트를 Despawn하고 held 상태를 해제한다.
8. 실패 또는 취소 시 필드 오브젝트, held 상태, 가방, 재화를 모두 유지한다.

진행 시간은 `PlayerInteractionController`의 `[SerializeField, Min(0.1f)] m_bagStoreHoldDurationSeconds = 1.5f`로 노출한다. 입력 키는 현재 Input Action 매핑을 유지하며 추후 Inspector/Input Actions에서 임의 변경할 수 있다.

### 6.2 진행 UI

`InteractionViewModel`은 다음 표시 상태를 제공한다.

- 대상 아이템명
- 진행률 0~1
- 진행 중 여부
- 취소 또는 완료에 따른 숨김

`InteractionUI`는 ViewModel 상태만 표시하고 도메인 또는 네트워크 상태를 직접 변경하지 않는다. held 상태 때문에 일반 조준 안내가 숨겨져도 가방 진행 UI는 표시될 수 있어야 한다.

### 6.3 공용 스테이지 재화 소유권

`GameManager`가 다음 네트워크 상태를 소유한다.

- `[Networked, OnChangedRender] int StageCurrency`
- 라운드 시작 시 서버가 0으로 초기화
- 서버만 증가 가능
- 음수와 `int` 범위 초과를 거부

`PlayerInventory`의 `Wallet`, `WalletChangedEvent`, `OnWalletChanged`, `SessionContext.SetLocalWallet` 연동은 제거한다. `PlayerSessionDTO.Wallet`은 더 이상 게임 규칙의 재화 원본이 아니므로 제거하고 관련 테스트를 공용 재화 계약으로 교체한다.

### 6.4 원자적 저장 트랜잭션

가방 저장과 공용 재화 지급은 서버의 한 커밋 경로에서 처리한다.

1. `PlayerInventory`가 현재 가방 상태로 저장 계획을 생성한다.
2. 계획에는 대상 슬롯, 저장 후 수량, 저장 후 사용 용량, 공용 재화 증가량이 포함된다.
3. `GameManager`가 현재 `StageCurrency`에 증가량을 더할 수 있는지 검증한다.
4. 두 검증이 모두 성공한 경우에만 가방 상태와 `StageCurrency`를 연속 커밋한다.
5. 이미 Despawn됐거나 다른 플레이어가 선점한 `NetworkId`는 실패한다.
6. 동일 요청 재처리와 네트워크 재시뮬레이션은 같은 오브젝트를 두 번 환전할 수 없다.

저장 계획 계산은 Unity 엔진과 Fusion에 의존하지 않는 Pure C# 정책으로 분리한다. 실제 `NetworkArray`와 `Networked` 값 변경은 서버 권한 어댑터가 담당한다.

### 6.5 HUD

`InGameHUDViewModel`은 로컬 `PlayerInventory.Wallet` 대신 `GameManager.StageCurrency`를 관찰한다. 모든 클라이언트는 `$` + 정수 형식으로 동일한 값을 표시한다. 플레이어별 가방 용량 HUD는 기존처럼 로컬 `PlayerInventory`를 사용한다.

## 7. 파일 책임

### 7.1 새 파일

| 파일 | 책임 |
| --- | --- |
| `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs` | 종류/수량 한도 순수 계산 |
| `Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs` | 가방 저장 결과와 재화 증가량 값 객체 |
| `Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs` | 가방 용량, 수량, 가격, 오버플로 순수 계산 |
| `Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs` | 로드아웃 및 씬 정적 배치 검사 |
| `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs` | 6종/9장/정적 배치 정책 테스트 |
| `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs` | 저장 계획과 오버플로 테스트 |
| `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs` | 에셋과 GameScene 계약 테스트 |

### 7.2 수정 파일

| 파일 | 변경 책임 |
| --- | --- |
| `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs` | 6칸, 9장, 이모지 저장/드롭/장착 정책 |
| `Assets/_Game/Scripts/03_Player/PlayerInventory.cs` | 결정적 슬롯 추가, 이모지 드롭 차단, 가방 계획/커밋, 개인 Wallet 제거 |
| `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs` | 자동 획득 전용화, 가방 유지 상태 머신, 바라보는 전리품 저장 |
| `Assets/_Game/Scripts/04_Items/ItemPickup.cs` | 자동 수집과 수동 잡기 계약 분리 |
| `Assets/_Game/Scripts/04_Items/ItemData.cs` | 환전 가격 설명을 공용 스테이지 재화 기준으로 수정 |
| `Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs` | 기존 3종/5장 로드아웃 검증을 핫바 정책과 연결 |
| `Assets/_Game/Data/Items/EmojiStartingLoadout.asset` | 기존 위험/방향/확인 카드 각 5장 설정 유지 및 검증 |
| `Assets/_Game/Scripts/01_Managers/GameManager.cs` | 시작 이모지 지급, 공용 재화, 가방 트랜잭션 조정 |
| `Assets/_Game/Scripts/00_Systems/PlayerSessionDTO.cs` | 개인 Wallet 제거 |
| `Assets/_Game/Scripts/00_Systems/SessionContextService.cs` | 로컬 Wallet 저장 경로 제거 |
| `Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs` | 가방 진행 표시 상태 |
| `Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs` | 진행 표시 바인딩 |
| `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs` | 공용 스테이지 재화 구독 |
| `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs` | 개인 Wallet 관측을 공용 StageCurrency로 교체 |
| `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs` | Host/Client 공용 재화와 유지 입력 시나리오 |
| `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs` | 6칸, 9장, 이모지 드롭 금지 정책 테스트 |
| `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs` | 기존 에셋 매핑과 fail-closed 검증 보강 |
| `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs` | 수동 이모지 획득 제거, 자동 획득/가방/재화 회귀 테스트 |
| `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs` | 공용 재화 관측 계약 |
| `Assets/_Game/Tests/EditMode/SessionContextServiceTest.cs` | 개인 Wallet 테스트 제거 |
| `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs` | 라운드 재화 초기화와 시작 카드 중복 방지 |
| `Assets/_Game/Data/Items/EmojiCards/*.asset` | `m_maxStack`을 9로 통일 |
| `Assets/_Game/Prefabs/Player.prefab` | 6칸 인벤토리 크기, 자동 획득 반경, 가방 유지 1.5초 설정 직렬화 확인 |
| `Assets/_Game/Prefabs/Players/Player_Cat.prefab` | 동일 플레이어 설정 반영 |
| `Assets/_Game/Prefabs/Players/Player_Dog.prefab` | 동일 플레이어 설정 반영 |
| `Assets/_Game/Scenes/GameScene.unity` | GameManager 시작 로드아웃 참조 및 정적 이모지 검증 |

## 8. 네트워크 권한과 경합

1. 근접 탐지는 서버 권한의 플레이어 상호작용 컨트롤러에서 실행한다.
2. 핫바, 가방, 공용 재화 변경은 서버만 수행한다.
3. 두 플레이어가 같은 이모지 또는 전리품에 동시에 접근하면 유효한 `NetworkObject`를 먼저 커밋한 요청만 성공한다.
4. Despawn 전 성공 상태를 확정하고, 실패한 요청은 어떤 네트워크 상태도 변경하지 않는다.
5. 획득이나 저장 성공 직후 같은 틱에 들어온 후속 요청은 대상 `NetworkId` 유효성 검사에서 거부한다.
6. 클라이언트 UI는 요청 성공을 예측해 재화나 수량을 먼저 변경하지 않는다.

## 9. 오류 처리

- 시작 로드아웃 누락, 중복, 잘못된 타입: 라운드 시작 차단 및 오류 로그
- 정적 배치 한도 초과: Editor 테스트 실패 및 라운드 시작 차단
- 핫바 용량 불변식 위반: 카드 보존, 중복 없는 경고, 재화/가방 변경 없음
- 가방 입력 중 대상 소실 또는 거리 이탈: 진행 취소, 상태 유지
- 가방 용량 초과: 진행 취소, 상태 유지, 재화 지급 없음
- 공용 재화 정수 오버플로: 전체 트랜잭션 거부
- 이모지 가방 저장 요청: 즉시 거부, 재화 지급 없음
- 일반 전리품 핫바 추가 요청: 즉시 거부

## 10. 테스트 계약

### 10.1 EditMode

1. 핫바는 이모지만 허용하고 이모지 드롭을 금지한다.
2. 이모지 상한은 에셋 값과 무관하게 9다.
3. 시작 지급 3종과 정적 필드 3종은 허용한다.
4. 7번째 종류, 기본 종류 5번째 정적 카드, 신규 종류 10번째 정적 카드는 거부한다.
5. 가방 저장 계획은 용량, 가격, 수량, 정수 오버플로를 원자적으로 검증한다.
6. 이모지와 진행용 아이템은 저장 계획을 만들지 않는다.
7. 공용 재화 포맷은 `$` + 정수다.

### 10.2 PlayMode 단일 Runner

1. 플레이어가 반경 1.5m 안으로 이동하면 입력 없이 이모지가 핫바에 들어간다.
2. E 상호작용으로는 이모지가 획득되거나 held 상태가 되지 않는다.
3. 자동 획득 뒤 선택 슬롯이 유지되고 손 모델이 표시되지 않는다.
4. G 버리기 입력으로 이모지 수량과 월드 오브젝트가 변하지 않는다.
5. 라운드 시작 시 3종이 5장씩 정확히 한 번 지급된다.
6. 손에 든 전리품과 바라보는 전리품 모두 1.5초 유지 후 저장된다.
7. 1.5초 이전 해제, 거리 이탈, 대상 변경은 저장과 재화 지급을 취소한다.
8. 성공한 저장만 아이템을 제거하고 가방 용량과 공용 재화를 증가시킨다.

### 10.3 Host/Client

1. Host가 전리품을 저장하면 Host와 Client HUD의 공용 재화가 같은 값으로 갱신된다.
2. Client가 전리품을 저장해도 동일한 공용 재화가 한 번만 증가한다.
3. 같은 전리품에 대한 동시 요청은 한 번만 성공한다.
4. 각 플레이어의 가방 용량과 감속은 서로 독립적이다.
5. 이모지 자동 획득은 Host와 Client 캐릭터 모두에서 동작하며 상대의 핫바를 변경하지 않는다.

## 11. 완료 조건

1. `docs/GameRules.md`의 이모지, 전리품, 가방, 공용 재화 규칙이 모두 테스트에 연결된다.
2. 수동 이모지 획득 경로와 이를 기대하는 테스트가 남아 있지 않다.
3. 플레이어별 Wallet을 게임 재화 원본으로 사용하는 런타임 경로가 남아 있지 않다.
4. 모든 이모지 에셋과 핫바 런타임 상한이 9로 일치한다.
5. GameScene 정적 배치가 선택된 사전 제한 정책을 통과한다.
6. 관련 EditMode와 PlayMode 테스트가 통과한다.
7. Unity 스크립트 컴파일 오류가 없다.
8. `.agents` 하네스 검사가 오류 없이 완료된다.
9. 별도 요청이 없으므로 Standalone/Mobile Player Build는 실행하지 않는다.

## 12. 비범위

- 핫바 슬롯 7개 이상 확장
- 숨은 이모지 보관함 또는 초과 수량 큐
- 용량 초과 시 자동 카드 교체나 자동 사용
- 전리품을 핫바에 저장하는 기능
- 이모지를 가방에 넣거나 금액으로 환전하는 기능
- 개인별 재화 또는 기여도 정산
- 전체 Player Build와 기기 설치
