# 아이템 획득 구현 검수 결함 수정 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 현재 아이템 획득 구현의 컴파일 오류와 검수 결함을 제거하여 이모지 자동 획득, 1.5초 전리품 저장, 공용 스테이지 재화가 승인된 설계대로 원자적이고 검증 가능한 상태가 되게 한다.

**Architecture:** 이모지 핫바와 전리품 가방 경로를 분리한다. 수량·슬롯·가격 계산은 Unity 비의존 값 객체와 순수 정책이 담당하고, `PlayerInventory`는 사전 계획과 조건부 커밋, `GameManager`는 서버 권한 공용 재화와 월드 오브젝트 제거, `PlayerInteractionController`는 입력 유지와 대상 고정만 담당한다. UI는 `InteractionViewModel` 이벤트를 `InteractionUI`가 표시하는 MVVM 방향을 유지한다.

**Tech Stack:** Unity 6000.3.19f1, C# 9, Photon Fusion, VContainer, UniTask, NUnit, Unity Test Framework, TextMeshPro, Unity UI

---

## 기준 문서와 작업 경계

- 규칙: `docs/GameRules.md`
- 승인 설계: `docs/superpowers/specs/2026-07-23-item-acquisition-rules-reconciliation-design.md`
- 최초 구현 계획: `docs/superpowers/plans/2026-07-23-item-acquisition-rules-reconciliation.md`
- 검수 기준 커밋: `fe0dc5919df9c50c9fd92c6be3a1fbaff707d383`
- 현재 작업 트리의 아이템 획득 구현은 미커밋 상태다. `git reset`, `git checkout --`, `git clean`, 임의 stash를 사용하지 않는다.
- `.DS_Store`, `.ua/`, `Demo_TemporaryUIAndMockups`, `GW_Devpirot.slnx`는 이 수정 범위에서 제외한다.
- 씬·프리팹 변경은 Unity Editor 또는 Unity MCP로만 저장하고 YAML을 직접 대량 편집하지 않는다.
- Unity MCP 사용 전 `mcpforunity://instances`와 `mcpforunity://project/info`의 `projectRoot`를 확인하고 `GW_Devpirot@...` 인스턴스로 고정한다.
- 전체 Player Build는 실행하지 않는다.
- 현재 미커밋 구현과 수정 작업이 같은 파일에 겹치므로 태스크별 커밋을 강제하지 않는다. 커밋 요청을 받았을 때만 최종 의도 파일 allowlist를 스테이징하고 `git diff --cached`를 검토한다.

## 파일 구조

### 순수 정책 파일

- `Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs`: Unity 객체를 참조하지 않는 가방 슬롯·커밋 계획 값 객체
- `Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs`: 슬롯, 무게, 부피, 가격, 정수 오버플로 사전 계산
- `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`: 시작 지급과 정적 배치를 ID·수량으로 검증

### 런타임 어댑터 파일

- `Assets/_Game/Scripts/01_Managers/GameManager.cs`: 라운드 시작 게이트, 공용 재화, 단일 가방 트랜잭션
- `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`: 핫바와 가방의 사전 검사·조건부 커밋
- `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`: 1.5초 입력 유지와 동일 대상 검증
- `Assets/_Game/Scripts/04_Items/ItemData.cs`: 전리품 데이터와 공용 재화 설명
- `Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs`: 시작 지급 데이터 검증

### UI·직렬화 파일

- `Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs`
- `Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs`
- `Assets/_Game/Scenes/GameScene.unity`
- `Assets/_Game/Prefabs/Player.prefab`
- `Assets/_Game/Prefabs/Players/Player_Cat.prefab`
- `Assets/_Game/Prefabs/Players/Player_Dog.prefab`

### 테스트 파일

- `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs`
- `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`
- `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs`
- `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`
- `Assets/_Game/Tests/EditMode/UI/InteractionViewModelTests.cs`
- `Assets/_Game/Tests/EditMode/UI/InteractionUISceneContractTests.cs`
- `Assets/_Game/Tests/EditMode/PlayerCharacterPrefabContractTests.cs`
- `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

---

### Task 1: 컴파일 차단과 레거시 Wallet 테스트 계약 제거

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

- [ ] **Step 1: IReadOnlyList 컴파일 오류 수정**

`EmojiStageCapacityRulesTests.cs`에 `using System.Linq;`를 추가하고 네 곳의 `Errors.Exists(...)`를 다음 형식으로 교체한다.

```csharp
Assert.IsTrue(result.Errors.Any(error => error.Contains("종류 수")));
Assert.IsTrue(result.Errors.Any(error => error.Contains("시작 로드아웃 이모지 타입")));
Assert.IsTrue(result.Errors.Any(error => error.Contains("신규 이모지 타입")));
Assert.IsTrue(result.Errors.Any(error => error.Contains("1 미만")));
```

- [ ] **Step 2: LogType 모호성 수정**

`InventoryLogicPrecisionTest.cs`의 자동 획득 실패 로그 단언을 명시적인 Unity 타입으로 변경한다.

```csharp
LogAssert.Expect(
    UnityEngine.LogType.Warning,
    new System.Text.RegularExpressions.Regex(".*이모지 카드 자동 수집 불변성 위반.*"));
```

- [ ] **Step 3: 삭제된 Wallet API를 참조하는 레거시 테스트 분리**

`InventoryLogicPrecisionTest.cs`에서 다음 테스트들은 `PlayerInventory.Internal_TryStoreInBag`과 개인 `Wallet`을 정상 계약으로 고정하므로 삭제한다.

```text
Test_08_01_StoreInBag_CommitsCapacityWalletAndStackAtomically
Test_08_01A_StoreInBag_RejectsNonStorableItemWithoutMutation
Test_08_01B_StoreInBag_RejectsEmojiCardWithoutMutation
Test_08_02_StoreInBag_RejectsCapacityOverflowWithoutMutation
Test_08_03_StoreInBag_RejectsFullBagWithoutMutation
Test_08_04_StoreInBag_RejectsInvalidInputsAndMissingItemWithoutMutation
Test_08_05_StoreInBag_RejectsIntegerOverflowWithoutMutation
Test_08_06_BagMutations_RejectWithoutStateAuthority
Test_08_10_StoreInBag_RejectsFinalWalletOverflowWithoutMutation
Test_08_11_StoreInBag_AllowsZeroPriceItem
Test_09_01_StoreInBag_RejectsUnheldWorldItem
Test_09_02_StoreInBag_StoresHeldItemOnceAndClearsHeldState
Test_09_03_StoreInBag_OverCapacityKeepsHeldItem
Test_09_03A_StoreInBag_NonStorableItemKeepsHeldItem
Test_09_04_StoreInBag_RepeatedRequestDoesNotCreditTwice
Test_09_05_UnheldItemPromptDoesNotAdvertiseBagAndDirectRpcIsAbsent
Test_09_06_InteractThenStoreInBag_UsesActualHeldPath
```

위 계약은 Task 2의 `BagStorageRulesTests`와 `GameManagerRoundIntegrationPlayModeTests`에서 공용 재화 기준으로 다시 작성한다. 다음 보조 메서드도 더 이상 호출되지 않으면 삭제한다.

```text
AssertBagUnchanged
InvokeTryStoreHeldItemInBag
Wallet 값을 출력하는 진단 문자열 조각
```

`Test_08_07_ClearBagForStageEnd_ClearsBagAndCapacityButPreservesWallet`, `Test_08_08_StageEndBagClearer_ClearsActivePlayerAndIsIdempotent`, `Test_08_12_05_CoreRoundLifecycle_ExpiresClearsBagAndAcceptsLobbyRetry`는 가방/라운드 회귀를 유지하되 이름에서 `PreservesWallet`을 제거하고 Wallet 설정·단언만 삭제한다.

- [ ] **Step 4: 레거시 API 참조가 0건인지 확인**

```bash
rg -n '\bWallet\b|WalletChangedEvent|SetLocalWallet|Internal_TryStoreInBag' Assets/_Game/Tests
```

Expected: 테스트의 `PlayerInventory.Wallet`, `SetLocalWallet`, `Internal_TryStoreInBag` 참조 0건. 런타임 `Internal_TryStoreInBag` 선언은 Task 2에서 새 진입점 연결과 함께 삭제한다. UI 이벤트 이름 `InGameHUDViewModel.OnWalletChanged`는 직렬화·바인딩 호환을 위해 유지한다.

- [ ] **Step 5: Unity 컴파일 확인**

Unity MCP로 강제 Refresh와 스크립트 컴파일을 요청하고 완료 후 Console Error를 읽는다.

```text
Expected: Task 1에서 다룬 CS1061, CS0104, Wallet/Internal_TryStoreInBag 관련 CS1061이 0건
```

아직 Task 2용 새 API 부재로 발생하는 테스트 실패는 허용하지만 컴파일 오류는 허용하지 않는다.

---

### Task 2: 가방 저장 계획과 공용 재화 트랜잭션을 실제 원자 구조로 교체

**Files:**
- Rewrite: `Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs`
- Rewrite: `Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemData.cs`
- Rewrite tests: `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs`
- Modify tests: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

- [ ] **Step 1: 실패하는 순수 정책 테스트 작성**

`BagStorageRulesTests`를 `ScriptableObject` 없이 실행되는 테스트로 교체하고 다음 계약을 각각 검증한다.

```csharp
[Test]
public void TryCreate_EmptySlot_CreatesCompletePlan()
{
    var slots = new BagSlotState[20];

    bool success = BagStorageRules.TryCreate(
        slots, 0f, 100f, 0f, 100f, 0,
        itemId: 1001, amount: 2, unitWeight: 10f, unitVolume: 5f, unitPrice: 300,
        out BagStoragePlan plan);

    Assert.IsTrue(success);
    Assert.AreEqual(0, plan.TargetIndex);
    Assert.AreEqual(2, plan.After.Amount);
    Assert.AreEqual(20f, plan.FinalWeight);
    Assert.AreEqual(10f, plan.FinalVolume);
    Assert.AreEqual(600, plan.FinalStageCurrency);
}

[Test]
public void TryCreate_FullBagWithoutMatchingStack_ReturnsFalse()
{
    var slots = new BagSlotState[20];
    for (int index = 0; index < slots.Length; index++)
    {
        slots[index] = new BagSlotState(2000 + index, 1);
    }

    Assert.IsFalse(BagStorageRules.TryCreate(
        slots, 20f, 100f, 20f, 100f, 0,
        1001, 1, 1f, 1f, 100, out _));
}

[Test]
public void TryCreate_CurrencyOverflow_ReturnsFalse()
{
    Assert.IsFalse(BagStorageRules.TryCreate(
        new BagSlotState[20], 0f, 100f, 0f, 100f, int.MaxValue - 50,
        1001, 1, 1f, 1f, 100, out _));
}
```

수량 0/음수, ItemID 0, 무게 초과, 부피 초과, 기존 동일 ItemID 스택, 아이템 수량 `int` 오버플로도 독립 테스트로 추가한다.

- [ ] **Step 2: Unity 비의존 값 객체 구현**

`BagStoragePlan.cs`는 `GW_Devpirot.Items`와 `UnityEngine`을 import하지 않는다.

```csharp
namespace GW_Devpirot.Player
{
    public readonly struct BagSlotState
    {
        public BagSlotState(int itemId, int amount)
        {
            ItemId = itemId;
            Amount = amount;
        }

        public int ItemId { get; }
        public int Amount { get; }
        public bool IsEmpty => ItemId <= 0 || Amount <= 0;
    }

    public readonly struct BagStoragePlan
    {
        public BagStoragePlan(
            int targetIndex,
            BagSlotState before,
            BagSlotState after,
            float previousWeight,
            float finalWeight,
            float previousVolume,
            float finalVolume,
            int previousStageCurrency,
            int finalStageCurrency)
        {
            TargetIndex = targetIndex;
            Before = before;
            After = after;
            PreviousWeight = previousWeight;
            FinalWeight = finalWeight;
            PreviousVolume = previousVolume;
            FinalVolume = finalVolume;
            PreviousStageCurrency = previousStageCurrency;
            FinalStageCurrency = finalStageCurrency;
        }

        public int TargetIndex { get; }
        public BagSlotState Before { get; }
        public BagSlotState After { get; }
        public float PreviousWeight { get; }
        public float FinalWeight { get; }
        public float PreviousVolume { get; }
        public float FinalVolume { get; }
        public int PreviousStageCurrency { get; }
        public int FinalStageCurrency { get; }
    }
}
```

- [ ] **Step 3: 순수 `TryCreate` 구현**

`BagStorageRules.TryCreate`는 다음 순서로만 성공 계획을 만든다.

```csharp
public static bool TryCreate(
    IReadOnlyList<BagSlotState> slots,
    float currentWeight,
    float maxWeight,
    float currentVolume,
    float maxVolume,
    int currentStageCurrency,
    int itemId,
    int amount,
    float unitWeight,
    float unitVolume,
    int unitPrice,
    out BagStoragePlan plan)
```

1. `slots != null`, `itemId > 0`, `amount > 0`, 단위 무게·부피·가격이 0 이상인지 검사한다.
2. `double`로 최종 무게·부피를 계산하고 각 최대값 및 `float.MaxValue`를 넘으면 false다.
3. `long`으로 최종 수량과 재화를 계산하고 `int.MaxValue`를 넘으면 false다.
4. 동일 ItemID 슬롯을 우선하고 없으면 가장 낮은 빈 슬롯을 선택한다.
5. 대상 슬롯이 없으면 false다.
6. 성공한 경우에만 `plan`을 할당한다.

- [ ] **Step 4: PlayerInventory 사전 계획과 조건부 커밋 구현**

```csharp
public bool Internal_TryCreateBagStoragePlan(
    ItemData itemData,
    int amount,
    int currentStageCurrency,
    out BagStoragePlan plan)
{
    plan = default;
    if (!HasStateAuthority || itemData == null || itemData is EmojiCardData || !itemData.CanStoreInBag)
    {
        return false;
    }

    var slots = new BagSlotState[BagItems.Length];
    for (int index = 0; index < BagItems.Length; index++)
    {
        InventoryItem item = BagItems[index];
        slots[index] = new BagSlotState(item.ItemID, item.Amount);
    }

    return BagStorageRules.TryCreate(
        slots,
        CurrentBagWeight,
        MaxBagWeight,
        CurrentBagVolume,
        MaxBagVolume,
        currentStageCurrency,
        itemData.ID,
        amount,
        itemData.Weight,
        itemData.Volume,
        itemData.SellPrice,
        out plan);
}
```

커밋은 사전 상태가 그대로일 때만 성공한다.

```csharp
public bool Internal_TryCommitBagStorage(BagStoragePlan plan)
{
    if (!HasStateAuthority || plan.TargetIndex < 0 || plan.TargetIndex >= BagItems.Length)
    {
        return false;
    }

    InventoryItem current = BagItems[plan.TargetIndex];
    if (current.ItemID != plan.Before.ItemId
        || current.Amount != plan.Before.Amount
        || !Mathf.Approximately(CurrentBagWeight, plan.PreviousWeight)
        || !Mathf.Approximately(CurrentBagVolume, plan.PreviousVolume))
    {
        return false;
    }

    BagItems.Set(plan.TargetIndex, new InventoryItem
    {
        ItemID = plan.After.ItemId,
        Amount = plan.After.Amount
    });
    CurrentBagWeight = plan.FinalWeight;
    CurrentBagVolume = plan.FinalVolume;
    UsedBagCapacity = Mathf.CeilToInt(plan.FinalVolume);
    return true;
}
```

기존 `CommitBagStoragePlan`과 `Internal_TryStoreInBag`은 삭제한다.

- [ ] **Step 5: GameManager 단일 서버 트랜잭션 구현**

기존 `TryCommitBagStorage(PlayerInventory, ItemPickup, ItemData, int)`를 다음 단일 진입점으로 교체한다.

```csharp
public bool TryStoreLoot(PlayerInventory inventory, ItemPickup pickup, NetworkId heldObjectId)
{
    if (Runner == null || !Runner.IsServer || inventory == null || pickup == null
        || pickup.Object == null || !pickup.Object.IsValid)
    {
        return false;
    }

    bool isHeldByRequester = heldObjectId.IsValid && heldObjectId == pickup.Object.Id;
    if (pickup.IsPicked && !isHeldByRequester)
    {
        return false;
    }

    ItemData itemData = pickup.ItemData;
    if (itemData == null || itemData is EmojiCardData || !itemData.CanStoreInBag)
    {
        return false;
    }

    NetworkObject pickupObject = pickup.Object;
    if (!inventory.Internal_TryCreateBagStoragePlan(
            itemData, pickup.Amount, StageCurrency, out BagStoragePlan plan))
    {
        return false;
    }

    if (!pickupObject.IsValid || StageCurrency != plan.PreviousStageCurrency
        || !inventory.Internal_TryCommitBagStorage(plan))
    {
        return false;
    }

    StageCurrency = plan.FinalStageCurrency;
    Runner.Despawn(pickupObject);
    return true;
}
```

가방 커밋 뒤에는 실패 가능한 작업이 없어야 한다. `StageCurrency` 할당과 `Runner.Despawn`은 같은 서버 틱에서 수행한다.

- [ ] **Step 6: Controller가 단일 진입점만 호출하도록 변경**

`PlayerInteractionController`에 VContainer 주입을 추가한다.

```csharp
[Inject] public GameManager GameManagerInjected { get; set; }
```

`TryStoreHeldItemInBag`은 `GameManagerInjected.TryStoreLoot(m_inventory, pickup, m_heldObjectId)`을 호출하고, `TryStoreAimedItemInBag`은 세 번째 인수로 `default`를 전달한다. 성공한 held 경로만 `m_heldObjectId`와 `m_heldObject`를 초기화한다. Controller와 Inventory에서 직접 `Runner.Despawn`하거나 공용 재화를 찾기 위해 `FindFirstObjectByType<GameManager>()`를 호출하지 않는다.

- [ ] **Step 7: Tooltip과 테스트 계약 갱신**

`ItemData.m_sellPrice` Tooltip을 다음으로 변경한다.

```csharp
[SerializeField, Min(0), Tooltip("가방 저장 성공 시 공용 스테이지 재화에 더해지는 개당 가격입니다.")]
private int m_sellPrice = 10;
```

`GameManagerRoundIntegrationPlayModeTests`에 실제 `GameScene` 전리품 하나를 사용한 성공, 동일 오브젝트 재요청, 가방 20칸 포화, 재화 오버플로 테스트를 추가한다. 각 실패 테스트는 `StageCurrency`, 가방 스냅샷, `pickup.Object.IsValid`이 모두 불변인지 단언한다.

- [ ] **Step 8: 대상 테스트 실행**

```text
EditMode filter: GW_Devpirot.Tests.EditMode.BagStorageRulesTests
PlayMode filter: GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: all PASS
```

---

### Task 3: 1.5초 유지 타이머를 동일 NetworkId에 결속

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify tests: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Create tests: `Assets/_Game/Tests/EditMode/UI/InteractionViewModelTests.cs`

- [ ] **Step 1: 실패하는 대상 전환·취소 테스트 추가**

`InventoryLogicPrecisionTest`에 다음 계약을 추가한다.

```text
B 입력 1.49초 유지 → 가방/재화/월드 오브젝트 불변
B 입력 1.0초 후 해제 → 타이머 초기화, held 상태와 월드 오브젝트 보존
A를 1.4초 조준 후 B로 전환 → B는 즉시 저장되지 않고 새 1.5초가 필요
A가 시야 또는 상호작용 범위를 벗어남 → 타이머 초기화
같은 A를 1.5초 유지 → 정확히 한 번 저장
EmojiCardData 또는 CanStoreInBag=false → 홀드 시작 안 함
```

테스트 시간 비교는 `Runner.DeltaTime` 누적을 사용하고 `WaitForSeconds` 실시간 오차에 의존하지 않는다.

- [ ] **Step 2: 서버 pending 상태 추가**

```csharp
[Networked] private NetworkId m_pendingBagTargetId { get; set; }
[Networked] private TickTimer m_pendingBagStoreTimer { get; set; }
[Networked] private NetworkBool m_pendingBagTargetWasHeld { get; set; }
```

기존 `m_serverBagStoreHoldTimer` 부동소수 누적 필드는 삭제한다.

- [ ] **Step 3: 시작·유지·취소 메서드 구현**

```csharp
private void ResetPendingBagStore()
{
    m_pendingBagTargetId = default;
    m_pendingBagStoreTimer = TickTimer.None;
    m_pendingBagTargetWasHeld = false;
}

private bool TryBeginPendingBagStore(NetworkInputData input)
{
    if (!TryGetBagStoreTargetServer(input, out ItemPickup pickup, out ItemData data, out bool wasHeld)
        || pickup == null || pickup.Object == null || !pickup.Object.IsValid
        || data is EmojiCardData || !data.CanStoreInBag)
    {
        ResetPendingBagStore();
        return false;
    }

    m_pendingBagTargetId = pickup.Object.Id;
    m_pendingBagTargetWasHeld = wasHeld;
    m_pendingBagStoreTimer = TickTimer.CreateFromSeconds(Runner, m_bagStoreHoldDurationSeconds);
    return true;
}
```

유지 중에는 현재 판정된 대상 ID와 `m_pendingBagTargetId`가 같은지, held/aimed 종류가 같은지, 오브젝트가 유효한지 재검사한다. 하나라도 다르면 이전 시간을 이어받지 않고 `ResetPendingBagStore()` 후 현재 대상을 새로 시작한다. held 대상은 자신의 `m_heldObjectId`와 일치해야 하며, aimed 대상은 `pickup.IsPicked == false`여야 한다.

- [ ] **Step 4: 입력 해제와 완료 처리**

`FixedUpdateNetwork`에서 `StoreInBag`이 false이거나 입력 자체를 받지 못하면 `ResetPendingBagStore()`를 호출한다. 타이머 만료 시 저장할 대상을 `Runner.TryFindObject(m_pendingBagTargetId, out NetworkObject target)`로 다시 해석한다. held 시작이었다면 세 번째 인수로 pending ID를, aimed 시작이었다면 `default`를 전달하여 `GameManagerInjected.TryStoreLoot`를 한 번 호출한다. 성공·실패와 관계없이 해당 유지 시도는 초기화하고, 성공 시에만 상호작용 애니메이션과 쿨다운을 시작한다.

- [ ] **Step 5: 로컬 UI 상태가 서버 규칙과 같은 대상 전환을 따르게 변경**

로컬 `ProcessBagStoreHoldLocal`도 대상 `NetworkId`가 바뀌면 진행도를 0으로 초기화한다. 1.5초 도달만으로 `Committed`를 표시하지 않고, 진행도는 1까지 보여준 뒤 서버 Despawn 또는 held ID 해제를 관찰했을 때 숨긴다. 저장 실패로 오브젝트가 남으면 진행도를 0으로 되돌린다.

- [ ] **Step 6: ViewModel 단위 테스트 추가**

```csharp
[Test]
public void UpdateBagStoreHold_ClampsProgressAndPublishesState()
{
    var viewModel = new InteractionViewModel();
    float observedProgress = -1f;
    bool observedHolding = false;
    viewModel.OnBagStoreHoldProgressChanged += value => observedProgress = value;
    viewModel.OnBagStoreHoldingStateChanged += value => observedHolding = value;

    viewModel.UpdateBagStoreHold(true, 1.5f, "고가치 전리품");

    Assert.IsTrue(observedHolding);
    Assert.AreEqual(1f, observedProgress);
    Assert.AreEqual("고가치 전리품", viewModel.BagStoreTargetItemName);
}
```

`BagStoreHoldProgress` setter에서 `Mathf.Clamp01(value)`를 저장한다.

- [ ] **Step 7: 테스트 실행**

```text
EditMode filter: GW_Devpirot.Tests.InteractionViewModelTests
PlayMode filter: GW_Devpirot.Tests.InventoryLogicPrecisionTest
Expected: 1.49초, 해제 취소, 대상 전환, 완료 시나리오 PASS
```

---

### Task 4: 시작 지급과 스테이지 배치를 라운드 시작 전 fail-closed로 변경

**Files:**
- Rewrite: `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`
- Modify: `Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs`
- Modify: `Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify tests: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- Modify tests: `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`
- Modify tests: `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs`
- Modify tests: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

- [ ] **Step 1: 용량 정책 입력을 Unity 객체에서 분리**

`EmojiStageCapacityRules.cs`의 `ItemPickupDataInfo`가 `ItemData`를 보유하지 않게 교체한다.

```csharp
public readonly struct EmojiStageCapacityEntry
{
    public EmojiStageCapacityEntry(int itemId, int startingAmount, int staticWorldAmount)
    {
        ItemId = itemId;
        StartingAmount = startingAmount;
        StaticWorldAmount = staticWorldAmount;
    }

    public int ItemId { get; }
    public int StartingAmount { get; }
    public int StaticWorldAmount { get; }
}
```

정책은 항목별 `StartingAmount + StaticWorldAmount <= 9`, 총 양수 ItemID 최대 6종, 음수 수량·중복 ItemID 거부를 검사한다. `GW_Devpirot.Items`와 `UnityEngine` using을 제거한다.

- [ ] **Step 2: 순수 정책 테스트 갱신**

```csharp
[TestCase(5, 4, true)]
[TestCase(5, 5, false)]
[TestCase(0, 9, true)]
[TestCase(0, 10, false)]
public void Validate_PerTypeWorstCaseLimit(int starting, int world, bool expected)
{
    var entries = new[] { new EmojiStageCapacityEntry(200, starting, world) };
    Assert.AreEqual(expected, EmojiStageCapacityRules.Validate(entries, out _));
}
```

7종 거부, 중복 ItemID 거부, 음수 거부 테스트를 추가한다.

- [ ] **Step 3: Editor와 Runtime이 같은 entry builder를 사용하도록 구성**

Editor 검증기는 로드아웃 3종과 씬의 정적 `ItemPickup`을 ID별 dictionary에 합산한 뒤 `EmojiStageCapacityEntry[]`를 만든다. Runtime `GameManager`도 현재 로드된 `GameScene`의 `ItemPickup`을 `FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)`로 모아 같은 entry 배열을 만든다. 동적 투사체 프리팹은 씬 인스턴스가 아니므로 포함되지 않는다.

- [ ] **Step 4: StartGame 선행 게이트 구현**

```csharp
private bool ValidateItemAcquisitionConfiguration(out string error)
{
    if (m_startingEmojiLoadout == null
        || !m_startingEmojiLoadout.ValidateLoadout(out error))
    {
        return false;
    }

    IReadOnlyList<EmojiStageCapacityEntry> entries = BuildRuntimeEmojiCapacityEntries();
    return EmojiStageCapacityRules.Validate(entries, out error);
}
```

`StartGame`은 `CurrentState`, `StageCurrency`, 타이머를 변경하기 전에 호출한다.

```csharp
if (!ValidateItemAcquisitionConfiguration(out string itemError))
{
    Debug.LogError($"[GameManager] 아이템 획득 설정 오류로 라운드를 시작할 수 없습니다: {itemError}");
    return;
}
```

- [ ] **Step 5: 모든 플레이어 시작 지급 사전 검사 구현**

`PlayerInventory.Internal_CanGrantStartingLoadout`은 현재 핫바를 6칸 배열로 복사하고 시작 3종을 Task 5의 동일 추가 규칙으로 시뮬레이션한다. 네트워크 상태는 변경하지 않는다.

`TryGrantStartingEmojiLoadout`은 모든 초기 플레이어의 사전 검사가 성공한 뒤에만 실제 지급 루프를 실행한다. 각 `Internal_TryAddItem` 반환값을 검사하고 하나라도 false면 `m_hasGrantedStartingLoadout`과 성공 로그를 기록하지 않는다. 누락·잘못된 로드아웃을 지급 완료로 처리하는 현재 분기는 삭제한다.

- [ ] **Step 6: fail-closed PlayMode 테스트 작성**

`GameManagerRoundIntegrationPlayModeTests`에 다음을 추가한다.

```text
정상 GameScene → Playing 진입, ID 200/212/204 각각 5장
잘못된 로드아웃 → StartGame 전후 CurrentState 동일
정적 배치 초과 → StartGame 전후 CurrentState 동일
TryGrantStartingEmojiLoadout 반복 틱 → 각 ID 수량 여전히 5
한 플레이어 핫바 사전 검사 실패 → 누구에게도 지급하지 않음
```

- [ ] **Step 7: 테스트 실행**

```text
EditMode filters:
- GW_Devpirot.Tests.EmojiStageCapacityRulesTests
- GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
- GW_Devpirot.Tests.EmojiStartingLoadoutTests
PlayMode filter:
- GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: all PASS
```

---

### Task 5: 핫바 획득 순서와 6칸·9장 단일 정책 복구

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify tests: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`
- Modify tests: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

- [ ] **Step 1: 정책 테스트 보강**

```csharp
[Test]
public void ResolveMaxStack_EmojiConfiguredAboveNine_ReturnsNine()
{
    EmojiCardData card = ScriptableObject.CreateInstance<EmojiCardData>();
    try
    {
        Assert.AreEqual(9, HotbarItemPolicy.ResolveMaxStack(card));
    }
    finally
    {
        Object.DestroyImmediate(card);
    }
}
```

PlayMode에는 `SelectedSlotIndex = 4`이고 0번·2번 슬롯이 비어 있을 때 신규 이모지가 0번에 들어가며 선택 인덱스는 4로 유지되는 테스트를 추가한다.

- [ ] **Step 2: 최대 스택 계산을 정책으로 단일화**

```csharp
public static int ResolveMaxStack(ItemData itemData)
{
    return CanStore(itemData)
        ? Mathf.Min(Mathf.Max(1, itemData.MaxStack), MaxStackPerType)
        : 0;
}
```

`PlayerInventory.ResolveMaxStack(int)` 중복 메서드는 삭제하고 `Internal_TryAddItem`이 `HotbarItemPolicy.ResolveMaxStack(itemData)`만 사용하게 한다.

- [ ] **Step 3: 가장 낮은 빈 슬롯 우선으로 변경**

현재 `SelectedSlotIndex` 기반 `startIndex` 회전 코드를 삭제하고 다음으로 교체한다.

```csharp
for (int targetIndex = 0; targetIndex < HandSlotCount && remainingAmount > 0; targetIndex++)
{
    if (!Items[targetIndex].IsEmpty)
    {
        continue;
    }

    int addAmount = Mathf.Min(remainingAmount, maxStack);
    Items.Set(targetIndex, new InventoryItem
    {
        ItemID = itemId,
        Amount = addAmount,
        RecoveryCount = recoveryCount
    });
    remainingAmount -= addAmount;
}
```

- [ ] **Step 4: 테스트 실행**

```text
EditMode filter: GW_Devpirot.Tests.HotbarItemPolicyTests
PlayMode filter: GW_Devpirot.Tests.InventoryLogicPrecisionTest.Test_09_08
Expected: all PASS
```

---

### Task 6: 진행 바와 플레이어 프리팹 Inspector 직렬화 완료

**Files:**
- Simplify: `Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Modify: `Assets/_Game/Prefabs/Player.prefab`
- Modify: `Assets/_Game/Prefabs/Players/Player_Cat.prefab`
- Modify: `Assets/_Game/Prefabs/Players/Player_Dog.prefab`
- Modify tests: `Assets/_Game/Tests/EditMode/PlayerCharacterPrefabContractTests.cs`
- Create tests: `Assets/_Game/Tests/EditMode/UI/InteractionUISceneContractTests.cs`

- [ ] **Step 1: InteractionUI 직렬화 계약을 하나로 단순화**

현재 `Slider`, `Image`, container를 동시에 탐색하는 폴백을 제거하고 다음 필수 참조만 둔다.

```csharp
[Header("가방 보관 진행 UI")]
[SerializeField] private Image m_holdProgressFill;
[SerializeField] private TMP_Text m_holdTargetText;
```

`Initialize`에서 둘 중 하나라도 null이면 GameObject 이름을 포함한 `Debug.LogError`를 남긴다. `UpdateHoldProgress`는 `m_holdProgressFill.fillAmount = Mathf.Clamp01(progress)`만 수행하고, `OnBagStoreHoldingStateChangedHandler`는 fill과 target text의 GameObject 활성 상태를 함께 변경한다.

- [ ] **Step 2: GameScene에 진행 UI 생성·연결**

Unity Editor에서 `InteractionPanel_text` 아래에 다음 두 오브젝트를 만든다.

```text
BagStoreProgressFill: Image, Type=Filled, Fill Method=Horizontal, Fill Origin=Left, Fill Amount=0, Raycast Target=false
BagStoreTargetText: TMP_Text, 초기 문자열 비움, Raycast Target=false
```

`InteractionUI.m_holdProgressFill`과 `m_holdTargetText`에 연결한다. 기존 상호작용 TMP 텍스트와 CanvasGroup 위치는 변경하지 않는다.

- [ ] **Step 3: 세 플레이어 프리팹 값을 명시 저장**

```text
PlayerInventory.m_inventorySize = 6
PlayerInteractionController.m_emojiAutoPickupRadius = 1.5
PlayerInteractionController.m_bagStoreHoldDurationSeconds = 1.5
```

적용 대상:

```text
Assets/_Game/Prefabs/Player.prefab
Assets/_Game/Prefabs/Players/Player_Cat.prefab
Assets/_Game/Prefabs/Players/Player_Dog.prefab
```

- [ ] **Step 4: 직렬화 계약 테스트 작성**

`PlayerCharacterPrefabContractTests`에서 세 프리팹을 `SerializedObject`로 열고 다음을 단언한다.

```csharp
Assert.AreEqual(6, inventoryObject.FindProperty("m_inventorySize").intValue, prefabPath);
Assert.AreEqual(1.5f, interactionObject.FindProperty("m_emojiAutoPickupRadius").floatValue, 0.001f, prefabPath);
Assert.AreEqual(1.5f, interactionObject.FindProperty("m_bagStoreHoldDurationSeconds").floatValue, 0.001f, prefabPath);
```

`InteractionUISceneContractTests.cs`에 다음 계약을 추가한다.

```csharp
[Test]
public void GameScene_InteractionUI_HasBagStoreProgressReferences()
{
    Scene scene = EditorSceneManager.OpenScene(
        "Assets/_Game/Scenes/GameScene.unity",
        OpenSceneMode.Single);
    InteractionUI interactionUI = scene.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<InteractionUI>(true))
        .Single();
    var serialized = new SerializedObject(interactionUI);

    Assert.IsNotNull(serialized.FindProperty("m_holdProgressFill").objectReferenceValue);
    Assert.IsNotNull(serialized.FindProperty("m_holdTargetText").objectReferenceValue);
}
```

테스트 파일에 `System.Linq`, `GW_Devpirot.UI`, `UnityEditor`, `UnityEditor.SceneManagement`, `UnityEngine.SceneManagement` using을 추가한다.

- [ ] **Step 5: Scene/Prefab 변경량 확인**

```bash
git diff --numstat -- Assets/_Game/Scenes/GameScene.unity Assets/_Game/Prefabs/Player.prefab Assets/_Game/Prefabs/Players/Player_Cat.prefab Assets/_Game/Prefabs/Players/Player_Dog.prefab
```

Expected: Unity 재직렬화로 설명할 수 있는 변경만 존재하고 unrelated GameObject·컴포넌트 삭제는 0건이다.

---

### Task 7: 최종 회귀 검증과 전달

**Files:**
- Verify only: all files listed above

- [ ] **Step 1: 정적 잔여 참조 검사**

```bash
rg -n '\bWallet\b|SetLocalWallet|Internal_TryStoreInBag|FindFirstObjectByType<GameManager>|m_serverBagStoreHoldTimer' Assets/_Game/Scripts Assets/_Game/Tests
```

Expected: 호환 UI 이벤트 이름 이외 런타임 개인 Wallet 참조 0건, 레거시 저장 진입점 0건, GameManager 런타임 검색 0건, 부동소수 서버 홀드 타이머 0건.

- [ ] **Step 2: Unity 컴파일과 Console 확인**

`mcpforunity://instances`에서 GW_Devpirot를 고정하고 강제 Refresh를 요청한다. `editor/state.compilation.is_compiling == false`가 된 후 Console Error를 조회한다.

```text
Expected: compile errors 0
```

- [ ] **Step 3: 관련 EditMode 테스트 실행**

```text
- GW_Devpirot.Tests.EditMode.BagStorageRulesTests
- GW_Devpirot.Tests.EmojiStageCapacityRulesTests
- GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
- GW_Devpirot.Tests.EmojiStartingLoadoutTests
- GW_Devpirot.Tests.HotbarItemPolicyTests
- GW_Devpirot.Tests.InteractionViewModelTests
- GW_Devpirot.Tests.InteractionUISceneContractTests
- GW_Devpirot.Tests.PlayerCharacterPrefabContractTests
Expected: all PASS, 실제 pass/fail/skip 수 기록
```

- [ ] **Step 4: 관련 PlayMode 테스트 실행**

```text
- GW_Devpirot.Tests.InventoryLogicPrecisionTest
- GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: all PASS, 실제 pass/fail/skip 수 기록
```

- [ ] **Step 5: Host/Client 자동화 실행**

별도 Host와 Client Runner에서 다음을 검증한다.

```text
Host 전리품 저장 → 양쪽 HUD StageCurrency 동일
Client 전리품 저장 → 양쪽 HUD StageCurrency 동일
같은 전리품 동시 요청 → 한 번만 가방/재화 반영
1.5초 전에 입력 해제 → 양쪽 상태 불변
유지 중 대상 교체 → 새 대상 1.5초 재시작
Host/Client 이모지 근접 → 접근한 플레이어 핫바만 증가
```

단일 PlayMode Runner 결과를 별도 프로세스 Host/Client 검증으로 보고하지 않는다.

- [ ] **Step 6: 하네스와 diff 검사**

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
git diff --check
git status --short
```

Expected: 하네스 오류 0건. 기존 경고 수와 이번 변경에서 새로 발생한 경고를 분리한다. `GW_Devpirot.slnx` CRLF와 `.DS_Store`는 커밋 범위에서 제외한다.

- [ ] **Step 7: 완료 보고**

다음을 분리해 보고한다.

1. 수정한 컴파일 오류와 런타임 결함
2. 원자 트랜잭션의 최종 호출 경로
3. 시작 지급·스테이지 배치 fail-closed 결과
4. Inspector에 연결한 두 UI 참조와 세 프리팹 값
5. EditMode/PlayMode 실제 통과 수
6. Unity Console Error 수
7. 별도 Host/Client 검증 여부
8. 실행하지 않은 Player Build와 수동 시각 검증
9. 남아 있는 기존 사용자 작업 트리 변경

---

## 완료 조건

- Unity Console 컴파일 오류 0건
- 개인 `PlayerInventory.Wallet`과 레거시 `Internal_TryStoreInBag` 런타임 참조 0건
- 전리품 한 개 저장 시 가방·공용 재화·Despawn이 모두 성공하거나 모두 불변
- 1.5초 유지가 동일 `NetworkId`에 결속되고 해제·시야 이탈·대상 변경 시 초기화
- 잘못된 시작 로드아웃 또는 스테이지 이모지 배치에서 `Playing` 진입 차단
- 새 이모지 종류가 가장 낮은 빈 슬롯에 들어가고 선택 슬롯은 유지
- 세 플레이어 프리팹이 Inspector상 6칸, 1.5m, 1.5초로 저장
- GameScene 진행 바와 대상 텍스트 참조가 직렬화됨
- 관련 EditMode/PlayMode 전부 통과
- Host/Client가 동일 공용 재화를 관측하고 동시 요청을 한 번만 반영
