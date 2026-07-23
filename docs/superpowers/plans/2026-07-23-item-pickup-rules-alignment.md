# 아이템 획득 규칙 정합화 (Item Pickup Rules Alignment) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `docs/GameRules.md`에 명시된 게임 규칙과 아이템 획득/가방/공용 재화 구현 간 모순을 제거하고 이모지 핫바(6칸/9장 제한, 자동획득전용) 및 전리품 가방(1.5초 홀드 저장, 바라보는 전리품 저장)과 공용 스테이지 재화(`StageCurrency`)를 정합화한다.

**Architecture:** 
- UI는 MVVM (`View -> ViewModel -> Model`), 데이터 처리는 Layered/Clean Architecture.
- 핫바/이모지 획득 및 가방 저장 트랜잭션은 Pure C# 도메인 규칙(`HotbarItemPolicy`, `EmojiStageCapacityRules`, `BagStorageRules`, `BagStoragePlan`)으로 검증 후 서버 권한 어댑터(`PlayerInventory`, `GameManager`, `PlayerInteractionController`)에서 원자적 커밋.
- 공용 재화는 `GameManager`의 `StageCurrency`로 일원화하고 플레이어 개별 `Wallet`은 제거.

**Tech Stack:** Unity 6000.3.19f1, Fusion 2.0, VContainer, NUnit TestRunner

---

## File Map & Responsibilities

### Phase A: Emoji Auto-Collection & Hotbar Contracts
- Create: `Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs` - 기본 이모지 3종과 수량(각 5장) 설정 ScriptableObject
- Create: `Assets/_Game/Data/Items/EmojiStartingLoadout.asset` - 위험/방향/확인 3종 에셋 참조 및 5장 수량 에셋
- Create: `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs` - 6종/9장/정적 배치 한도 Pure C# 계산기
- Create: `Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs` - Editor/씬 정적 배치 validation 및 사전 검증기
- Create: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs` - 6종 9장 정적 배치 계산 테스트
- Create: `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs` - 로드아웃 및 씬 정적 배치 검사 테스트
- Modify: `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs` - SlotCount=6, MaxStack=9, 이모지 전용, 드롭 금지, 장착 모델 미표시
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs` - HandSlotCount=6 적용, 결정적 슬롯 추가, 이모지 드롭 차단, `Internal_SelectFirstItemSlot` 제거
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs` - 자동 획득 전용 경로(근접 스캔 시 자동 획득, E 수동 상호작용 차단, 선택 슬롯 유지)
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs` - 이모지에 손에 들기 문구 표시하지 않음 및 자동 수집 전용 계약
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs` - 시작 이모지 지급 게이트 (라운드 시작 시 참가자 전원 3종 5장 지급)
- Modify: `Assets/_Game/Data/Items/EmojiCards/*.asset` - `m_maxStack` 9로 통일
- Modify: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs` - 6칸/9장/드롭 금지 정책 테스트 업데이트
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs` - E 키 수동 이모지 획득 테스트 삭제/자동 획득 회귀 테스트로 교체

### Phase B: Loot Bag Hold & Stage Currency Contracts
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs` - 가방 저장 결과와 공용 재화 증가량 계산 Value Object
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs` - 가방 용량, 수량, 가격, 오버플로 검증 Pure C# 로직
- Create: `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs` - 가방 저장 계획 및 오버플로 테스트
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs` - 1.5초 Hold 가방 저장 FSM (손에 든/바라보는 전리품, 유지/취소)
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs` & `InteractionUI.cs` - 가방 1.5초 진행률 UI 바인딩
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs` - `[Networked] StageCurrency` 정의 및 원자적 가방 저장/재화 커밋 메서드
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs` - 개인 `Wallet` 삭제, 가방 커밋 요청 어댑터
- Modify: `Assets/_Game/Scripts/00_Systems/PlayerSessionDTO.cs` & `SessionContextService.cs` - 개인 Wallet 관련 필드/메서드 제거
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs` - `GameManager.StageCurrency` 구독 및 HUD ($0) 표시
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs`, `MultiplayerInteractionTestCoordinator.cs`, `MultiplayerInteractionObservationTests.cs` - 개인 Wallet 관측을 공용 StageCurrency로 교체

---

## Tasks

### Task 1: Phase A - Emoji Starting Loadout & Asset Setup
**Files:**
- Create: `Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs`
- Create: `Assets/_Game/Data/Items/EmojiStartingLoadout.asset`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`

- [ ] **Step 1: Write `EmojiStartingLoadoutData.cs` ScriptableObject definition**
  - 필드: `EmojiCardData` 참조 3개 (`Card1`, `Card2`, `Card3`), 수량(기본 5).
  - 유효성 검사 메서드 `ValidateLoadout()` 포함: 3종의 ID가 서로 다르고 모두 non-null이며 각 5장인지 검증.

- [ ] **Step 2: Add initial emoji grant logic to `GameManager.cs`**
  - Inspector 필드: `[SerializeField] private EmojiStartingLoadoutData m_startingEmojiLoadout;`
  - 서버에서 참가자 준비 완료 시 단 1회 지급하는 `TryGrantStartingEmojiLoadout()` 구현.
  - `PlayerInventory.Internal_TryAddItem` 호출하여 3종 각각 5장씩 핫바 슬롯에 추가.

- [ ] **Step 3: Create `EmojiStartingLoadout.asset` asset**
  - `Emoji_00_Exclamation.asset`(ID 200), `Emoji_12_Right.asset`(ID 212), `Emoji_04_Good.asset`(ID 204) 각 5장 할당.

---

### Task 2: Phase A - Hotbar Policy & Inventory Stack Limits (6 slots / 9 max stack)
**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Data/Items/EmojiCards/*.asset`
- Modify: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`

- [ ] **Step 1: Write unit test in `HotbarItemPolicyTests.cs`**
  - `SlotCount`가 6인지, `MaxStackPerType`이 9인지, 이모지에 대해 `CanDrop`이 false인지 검증하는 테스트 작성.

- [ ] **Step 2: Update `HotbarItemPolicy.cs`**
  - `public const int SlotCount = 6;`
  - `public const int MaxStackPerType = 9;`
  - `public static bool CanDrop(ItemData itemData)`: `itemData != null && !(itemData is EmojiCardData)`
  - `CanStore` 및 `ShouldShowEquippedModel` 유지 및 정합화.

- [ ] **Step 3: Update `PlayerInventory.cs`**
  - `HandSlotCount` 기본값 또는 핫바 크기 기준을 `HotbarItemPolicy.SlotCount` (6)로 설정.
  - 슬롯 추가 시 Stack limit = `Mathf.Min(itemData.MaxStack, HotbarItemPolicy.MaxStackPerType)`.
  - `DropCurrentItem()`에서 `HotbarItemPolicy.CanDrop(itemData)`가 false인 경우 월드 드롭을 거부.
  - `Internal_SelectFirstItemSlot` 메서드 완전히 제거.

- [ ] **Step 4: Update all `EmojiCards/*.asset` files**
  - `m_maxStack: 99`로 되어 있던 모든 `EmojiCardData` 에셋의 `m_maxStack`을 `9`로 수정.

- [ ] **Step 5: Run HotbarItemPolicyTests**
  - EditMode 테스트 통과 확인.

---

### Task 3: Phase A - Emoji Auto-Collection Dedicated Route & Interaction Cleanup
**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

- [ ] **Step 1: Modify `ItemPickup.cs`**
  - `GetInteractText()`에서 이모지 카드인 경우 `null` 또는 empty 문자열 반환 (손에 들기 안내 제거).
  - `CanInteract()`에서 이모지 카드인 경우 수동 E 상호작용 불가능하도록 `false` 반환.

- [ ] **Step 2: Update `PlayerInteractionController.cs`**
  - 조준 스캔 (`FindBestInteractableTarget`)에서 `EmojiCardData`인 `ItemPickup`을 조준 대상으로 잡지 않음 (E 획득 방지).
  - 근접 스캔 (`TryCollectNearbyEmojiCards`)을 강화:
    - 범위 내 이모지 카드를 발견하면 플레이어 핫바 슬롯 저장을 시도.
    - 슬롯 저장이 성공하면 해당 `NetworkObject` Despawn.
    - 저장 실패 시 오브젝트를 월드에 보존하고 불변식 경고 로그 1회 출력.
    - 획득 전후 `SelectedSlotIndex` 및 장착 상태를 절대로 바꾸지 않음.

- [ ] **Step 3: Update `InventoryLogicPrecisionTest.cs`**
  - `Test_09_08` 등 이모지 수동 E 상호작용을 검증하던 기존 테스트를 이모지 자동 근접 획득 전용 테스트로 수정/교체.

---

### Task 4: Phase A - Static Stage Capacity Validation Rule & Validator
**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`
- Create: `Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs`
- Create: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`

- [ ] **Step 1: Write `EmojiStageCapacityRules.cs` Pure C# logic & EditMode test**
  - 규칙 1: 시작 지급 3종 + 정적 배치 합쳐 최대 6종.
  - 규칙 2: 시작 지급 종류의 정적 배치 수량 합계는 종류별 최대 4장.
  - 규칙 3: 신규 종류의 정적 배치 수량 합계는 종류별 최대 9장.
  - `EmojiStageCapacityRulesTests`에서 정상 케이스, 7번째 종류 거부, 5번째 시작 카드 거부, 10번째 신규 카드 거부 테스트 작성 및 통과.

- [ ] **Step 2: Write `EmojiStageCapacityValidator.cs` Editor Validator**
  - `GameScene` 내의 정적 `ItemPickup` 들과 `EmojiStartingLoadoutData`를 수집하여 `EmojiStageCapacityRules` 검증 실행.
  - 검증 실패 시 Error 배열 및 사유 반환.

- [ ] **Step 3: Add Scene Contract Test in `EmojiStageCapacityValidatorTests.cs`**
  - `GameScene.unity` 배치가 사전 제한 정책을 준수하는지 통합 검증하는 테스트 작성.

---

### Task 5: Phase A - Verification & Checkpoint
- [ ] **Step 1: Run all EditMode & PlayMode tests for Phase A**
  - `HotbarItemPolicyTests`, `EmojiStageCapacityRulesTests`, `EmojiStageCapacityValidatorTests`, `InventoryLogicPrecisionTest` 실행 및 통과 확인.
- [ ] **Step 2: Commit Phase A changes**

---

### Task 6: Phase B - Bag Storage Rules & Pure C# Plan
**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs`
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs`
- Create: `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs`

- [ ] **Step 1: Write `BagStoragePlan.cs` struct & `BagStorageRules.cs`**
  - `BagStoragePlan`: `Success`, `TargetItemData`, `ItemAmount`, `AddedWeight`, `AddedVolume`, `CurrencyDelta`, `FailureReason` 포함.
  - `BagStorageRules.CalculatePlan(...)`:
    - `itemData is EmojiCardData` 또는 `!itemData.CanStoreInBag` 이면 실패 반환 (`CannotStoreInBag`).
    - 가방 남은 용량/무게 초과 시 실패 반환 (`BagFull`).
    - 아이템 SellPrice * 수량 계산하여 CurrencyDelta 산출. 정수 오버플로 검증 (`checked`).

- [ ] **Step 2: Write `BagStorageRulesTests.cs`**
  - 일반 전리품 저장 성공 케이스, 용량 초과 실패 케이스, 이모지/진행용 아이템 거부 케이스, 오버플로 거부 케이스 검증.

---

### Task 7: Task B2 - 1.5s Hold Input State Machine for Bag Storage & UI Binding
**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs`

- [ ] **Step 1: Update `PlayerInteractionController.cs` Hold FSM**
  - `[SerializeField, Min(0.1f)] private float m_bagStoreHoldDurationSeconds = 1.5f;`
  - 가방 키(Hold Bag) 입력 시 대상 선정:
    1. 현재 손에 든 전리품 (`HeldItem`)
    2. 손에 든 것이 없으면 바라보는 조준 대상 (`CurrentTarget` 중 `ItemPickup`)
  - 이모지나 `CanStoreInBag == false`인 항목이면 Hold 시작 안함.
  - Hold 유지 동안 매 틱 대상 거리, 시야, 동일성 검증.
  - 키를 떼거나 대상 이탈 시 상태 취소.
  - 1.5초 도달 시 서버 커밋 RPC/트랜잭션 호출.

- [ ] **Step 2: Update `InteractionViewModel.cs` & `InteractionUI.cs`**
  - 가방 홀드 진행률 (0.0~1.0f) 및 진행 아이템 이름 표시 바인딩 추가.
  - held 상태(손에 아이템 든 상태)에서도 가방 Hold 진행 UI가 정해진 순서로 렌더링되도록 UI 호환성 보장.

---

### Task 8: Task B3 & B4 - Server Shared Stage Currency (`StageCurrency`) & Atomic Bag Transaction
**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/PlayerSessionDTO.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/SessionContextService.cs`

- [ ] **Step 1: Update `GameManager.cs`**
  - `[Networked, OnChangedRender(nameof(OnStageCurrencyChanged))] public int StageCurrency { get; set; }`
  - `public event Action<int> OnStageCurrencyChangedEvent;`
  - 라운드 시작 시 `StageCurrency = 0;`
  - `RPC_CommitBagStorage(PlayerInventory inventory, ItemPickup pickup, ...)` 구현:
    - 서버에서 `BagStorageRules.CalculatePlan` 검증 후 성공하면 `StageCurrency += plan.CurrencyDelta`, `inventory.CommitBagStorage(plan)`, `Runner.Despawn(pickup.Object)`를 1개 커밋 경로에서 원자적 처리.

- [ ] **Step 2: Update `PlayerInventory.cs`**
  - 기존 `[Networked] public int Wallet { get; set; }` 및 `WalletChangedEvent`, `OnWalletChanged`, `SessionContext.SetLocalWallet` 연동 전면 삭제.
  - 가방 상태만 전용 저장 및 감속 계산 유지.

- [ ] **Step 3: Clean up `PlayerSessionDTO.cs` & `SessionContextService.cs`**
  - `PlayerSessionDTO.Wallet` 필드 삭제 및 `SetLocalWallet` 메서드 삭제.

---

### Task 9: Task B5 - InGame HUD ($ Currency), Multiplayer Coordinator & Test Adaptation
**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`
- Modify: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/SessionContextServiceTest.cs`
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

- [ ] **Step 1: Update `InGameHUDViewModel.cs`**
  - `PlayerInventory.Wallet` 구독을 `GameManager.StageCurrency` 구독으로 변경.
  - HUD 재화 텍스트 format: `$"${m_gameManager.StageCurrency}"`.

- [ ] **Step 2: Update Multiplayer Automation & Observation**
  - `MultiplayerInteractionObservationDTO`에서 `Wallet` 대신 `StageCurrency`로 교체.
  - `MultiplayerInteractionTestCoordinator` 시나리오에서 가방 저장 시 공용 재화(`StageCurrency`)가 Host/Client 모두에서 동일하게 갱신되는지 검증하도록 수정.

- [ ] **Step 3: Fix breakages in tests**
  - `SessionContextServiceTest.cs`에서 `Wallet` 테스트 항목 삭제.
  - `GameManagerRoundIntegrationPlayModeTests.cs`에 공용 재화 0 시작 및 시작 이모지 지급 검증 추가.

---

### Task 10: Final Verification & Harness Check
**Files:**
- None (Execution & Linting)

- [ ] **Step 1: Run all EditMode & PlayMode tests**
  - NUnit test runner 또는 test scripts로 전체 테스트 실행.

- [ ] **Step 2: Run Harness Check script**
  - Run `.agents/scripts/lint/check-harness.sh --project-root .` (or `.ps1`) to ensure zero harness linting errors.

- [ ] **Step 3: Final Report & Handoff**
