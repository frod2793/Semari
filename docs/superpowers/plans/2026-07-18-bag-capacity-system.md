# Bag Capacity System Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 손에 든 아이템을 최대 용량 1000의 가방에 서버 권위로 투입하고, 즉시 현금을 지급하며, 사용률에 따라 이동속도와 숫자 없는 HUD 게이지를 갱신한다.

**Architecture:** `ItemData`는 정수형 개당 용량과 가격을 제공하고, `PlayerInventory`는 `UsedBagCapacity`, `Wallet`, `BagItems`를 하나의 서버 트랜잭션으로 변경한다. `PlayerInteractionController`는 Raycast 대신 실제 held `NetworkId`만 대상으로 삼고, HUD는 기존 `BagPanel/BagWeightText` 직렬화 참조를 런타임 게이지로 재사용해 사용자 수정이 있는 `GameScene.unity`를 변경하지 않는다.

**Tech Stack:** Unity 6.0, C#, Photon Fusion 2, VContainer, uGUI/TMP, Unity Test Framework, Unity MCP

## Global Constraints

- 기본 최대 가방 용량은 정확히 1000이다.
- 아이템 가방 차지 용량은 1 이상의 정수이고 가격은 0 이상의 정수다.
- 가방 투입 대상은 현재 손에 잡고 있는 아이템뿐이다.
- 용량 초과 또는 검증 실패 시 아이템, 가방, 용량, 현금을 모두 변경하지 않는다.
- 투입 성공 시 현금을 즉시 지급하고 스테이지 종료 때 중복 지급하지 않는다.
- 이동속도는 0%에서 ×1.0, 100%에서 ×0.6인 선형식이다.
- HUD는 숫자를 표시하지 않고 80% 이상에서 붉은색으로 전환한다.
- `Assets/_Game/Scenes/GameScene.unity`의 기존 사용자 변경은 수정하거나 스테이징하지 않는다.
- 사용자의 기존 미커밋 파일을 보존하고, 모든 구현과 검증이 끝난 뒤 의도한 파일만 한 번 커밋한다.

## File Map

- Modify `Assets/_Game/Scripts/04_Items/ItemData.cs`: 정수형 아이템 가방 용량 데이터.
- Modify `Assets/_Game/Scripts/00_Systems/InGameHUDLogic.cs`: 용량 사용률, 이동속도, 80% 경고 순수 정책.
- Modify `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`: 네트워크 용량 상태, 원자적 투입, 즉시 현금, 종료 초기화.
- Modify `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`: held-only 가방 입력과 손 상태 해제.
- Modify `Assets/_Game/Scripts/04_Items/ItemPickup.cs`: 월드 Raycast 가방 RPC 제거 또는 내부 호환 경로 정리.
- Modify `Assets/_Game/Scripts/01_Managers/GameManager.cs`: 종료 정산을 가방 초기화로 교체.
- Modify `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`: 문자열 대신 가방 표시 상태 전달.
- Modify `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`: 기존 BagPanel을 숫자 없는 fill 게이지로 표시.
- Modify `Assets/_Game/Scripts/03_Player/SimpleNetworkPlayerController.cs`: 새 용량 속도 프로퍼티 사용.
- Modify `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`: 새 정책 타입 DI 등록.
- Modify `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`: 속도 및 경고 경계 테스트.
- Create `Assets/_Game/Tests/EditMode/UI/BagCapacityHUDTests.cs`: 숫자 제거, fill, 경고 외형 테스트.
- Modify `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`: 서버 트랜잭션과 종료 초기화 테스트.
- Modify `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`: 필드/API 및 씬 불변 계약.
- Modify `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`: 외부 Host/Client 가방 동기화 시나리오.

---

### Task 1: Pure capacity and HUD policy

**Files:**
- Modify: `Assets/_Game/Scripts/00_Systems/InGameHUDLogic.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`

**Interfaces:**
- Produces: `IBagCapacityPolicy.CalculateUsageRatio(int usedCapacity, int maxCapacity)`, `CalculateSpeedMultiplier(int usedCapacity, int maxCapacity)`, `IsWarning(int usedCapacity, int maxCapacity)`.
- Produces: `LinearBagCapacityPolicy` with warning threshold `0.8f`, full speed `1.0f`, minimum speed `0.6f`.

- [ ] **Step 1: Write failing policy tests**

Add tests that assert exact representative values and clamps:

```csharp
[TestCase(0, 1000, 1.00f)]
[TestCase(250, 1000, 0.90f)]
[TestCase(500, 1000, 0.80f)]
[TestCase(800, 1000, 0.68f)]
[TestCase(1000, 1000, 0.60f)]
public void BagCapacity_SpeedIsLinear(int used, int max, float expected)
{
    IBagCapacityPolicy policy = new LinearBagCapacityPolicy();
    Assert.AreEqual(expected, policy.CalculateSpeedMultiplier(used, max), 0.0001f);
}

[TestCase(799, false)]
[TestCase(800, true)]
[TestCase(1000, true)]
public void BagCapacity_WarningStartsAtEightyPercent(int used, bool expected)
{
    IBagCapacityPolicy policy = new LinearBagCapacityPolicy();
    Assert.AreEqual(expected, policy.IsWarning(used, 1000));
}

[TestCase(-1, 1000, 0f)]
[TestCase(1200, 1000, 1f)]
[TestCase(10, 0, 1f)]
public void BagCapacity_UsageIsClamped(int used, int max, float expected)
{
    IBagCapacityPolicy policy = new LinearBagCapacityPolicy();
    Assert.AreEqual(expected, policy.CalculateUsageRatio(used, max), 0.0001f);
}
```

- [ ] **Step 2: Run EditMode tests and verify RED**

Run `GW_Devpirot.EditMode.Tests` through Unity MCP. Expected: compile/test failure because `IBagCapacityPolicy` and `LinearBagCapacityPolicy` do not exist.

- [ ] **Step 3: Implement the pure policy**

Add the new capacity contract alongside the old weight contract temporarily so this independently testable task does not break the existing `PlayerInventory` before Task 2:

```csharp
public interface IBagCapacityPolicy
{
    float CalculateUsageRatio(int usedCapacity, int maxCapacity);
    float CalculateSpeedMultiplier(int usedCapacity, int maxCapacity);
    bool IsWarning(int usedCapacity, int maxCapacity);
}

public sealed class LinearBagCapacityPolicy : IBagCapacityPolicy
{
    private const float k_MinSpeedMultiplier = 0.6f;
    private const float k_WarningThreshold = 0.8f;

    public float CalculateUsageRatio(int usedCapacity, int maxCapacity)
    {
        if (maxCapacity <= 0) return 1f;
        return UnityEngine.Mathf.Clamp01((float)usedCapacity / maxCapacity);
    }

    public float CalculateSpeedMultiplier(int usedCapacity, int maxCapacity)
    {
        return UnityEngine.Mathf.Lerp(1f, k_MinSpeedMultiplier, CalculateUsageRatio(usedCapacity, maxCapacity));
    }

    public bool IsWarning(int usedCapacity, int maxCapacity)
    {
        return CalculateUsageRatio(usedCapacity, maxCapacity) >= k_WarningThreshold;
    }
}
```

- [ ] **Step 4: Update DI and direct policy consumers enough to compile**

Register `LinearBagCapacityPolicy` as `IBagCapacityPolicy` alongside the existing weight registration in `GameLifetimeScope`. Do not change `PlayerInventory` or remove the old policy in this task.

- [ ] **Step 5: Run EditMode tests and verify GREEN**

Expected: all EditMode tests pass with the new policy boundary tests.

---

### Task 2: Item and inventory capacity transaction

**Files:**
- Modify: `Assets/_Game/Scripts/04_Items/ItemData.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/03_Player/SimpleNetworkPlayerController.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Produces: `ItemData.BagCapacityCost : int`.
- Produces: `PlayerInventory.UsedBagCapacity : int`, `MaxBagCapacity : int`, `BagUsageRatio : float`, `BagSpeedMultiplier : float`.
- Produces: `bool Internal_TryStoreInBag(int itemId, int amount)`.
- Produces: `void ClearBagForStageEnd()`.

- [ ] **Step 1: Add failing server transaction tests**

Extend the Fusion PlayMode fixture with cases equivalent to:

```csharp
[UnityTest]
public IEnumerator StoreInBag_SuccessUpdatesItemsCapacityAndWalletAtomically()
{
    // Arrange state authority inventory and ItemData: ID=7001, capacity=125, price=300.
    // Act: Internal_TryStoreInBag(7001, 2).
    // Assert: true, UsedBagCapacity=250, Wallet increased by 600, BagItems contains amount 2.
}

[UnityTest]
public IEnumerator StoreInBag_OverCapacityChangesNothing()
{
    // Arrange UsedBagCapacity=900 and item capacity=101.
    // Snapshot BagItems and Wallet.
    // Assert false and every snapshot value unchanged.
}

[UnityTest]
public IEnumerator ClearBagForStageEnd_PreservesWallet()
{
    // Arrange non-empty BagItems, UsedBagCapacity=400, Wallet=900.
    // Act: ClearBagForStageEnd().
    // Assert all BagItems empty, UsedBagCapacity=0, Wallet=900.
}
```

Use reflection helpers already present in `InventoryLogicPrecisionTest` to set private `ItemData` fields in isolated tests. Add exact cases for zero/negative capacity, zero/negative amount, missing database item, full `BagItems`, and lack of State Authority.

- [ ] **Step 2: Run the inventory PlayMode fixture and verify RED**

Run `GW_Devpirot.Tests.InventoryLogicPrecisionTest`. Expected: missing `BagCapacityCost`, `UsedBagCapacity`, `Internal_TryStoreInBag`, and `ClearBagForStageEnd`.

- [ ] **Step 3: Migrate ItemData**

Replace the float weight field with a serialized integer while preserving the old serialized name:

```csharp
[FormerlySerializedAs("m_carryWeight")]
[SerializeField, Min(1), Tooltip("가방에 보관했을 때 차지하는 개당 용량입니다.")]
private int m_bagCapacityCost = 1;

public int BagCapacityCost => Mathf.Max(1, m_bagCapacityCost);
```

Keep `SellPrice` as the immediate per-item payout and change its tooltip accordingly.

- [ ] **Step 4: Implement network capacity state and atomic preflight**

In `PlayerInventory`:

```csharp
private const int k_DefaultMaxBagCapacity = 1000;
[SerializeField, Min(1)] private int m_maxBagCapacity = k_DefaultMaxBagCapacity;
[Networked, OnChangedRender(nameof(OnBagStateChanged))]
public int UsedBagCapacity { get; set; }

public int MaxBagCapacity => Mathf.Max(1, m_maxBagCapacity);
public float BagUsageRatio => BagCapacityPolicy?.CalculateUsageRatio(UsedBagCapacity, MaxBagCapacity) ?? 0f;
public float BagSpeedMultiplier => BagCapacityPolicy?.CalculateSpeedMultiplier(UsedBagCapacity, MaxBagCapacity) ?? 1f;
[Inject] public IBagCapacityPolicy BagCapacityPolicy { get; set; }
```

`Internal_TryStoreInBag` must first resolve the item, compute checked `capacityDelta` and `walletDelta` using `long`, verify both fit `int`, verify available `BagItems` stack/slot, and verify capacity. Only after every check passes may it write `BagItems`, `UsedBagCapacity`, and `Wallet`. Do not partially store quantities.

- [ ] **Step 5: Replace settlement with stage clear**

Implement `ClearBagForStageEnd()` to clear all `BagItems` and set `UsedBagCapacity = 0` without changing `Wallet`. Replace the old delayed price summation. Keep a temporary `SettleBag()` compatibility wrapper that only calls `ClearBagForStageEnd()` so `GameManager` continues to compile until Task 4; the wrapper must not award money.

- [ ] **Step 6: Update movement consumer**

Change `SimpleNetworkPlayerController` to multiply by `m_inventory.BagSpeedMultiplier`. Remove the old weight registration and update all test container builders to register `IBagCapacityPolicy`. Remove remaining production references to `CarryWeight`, `BagWeight`, `ICarryWeightPolicy`, and `LinearCarryWeightPolicy`; the temporary `SettleBag()` compatibility wrapper is the only allowed old settlement reference until Task 4.

- [ ] **Step 7: Run the inventory fixture and relevant EditMode tests**

Expected: all new atomicity/reset cases and existing inventory cases pass.

---

### Task 3: Held-item-only interaction

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Consumes: `PlayerInventory.Internal_TryStoreInBag(int itemId, int amount)`.
- Produces: private `bool TryStoreHeldItemInBag()` used only by server input processing.

- [ ] **Step 1: Add failing held-object tests**

Cover these observable cases in the existing Fusion fixture or a focused PlayMode test:

```text
StoreInBag with invalid m_heldObjectId -> no inventory changes.
StoreInBag while looking at an unheld ItemPickup -> no inventory changes and world item remains.
StoreInBag with a held NetworkObject containing ItemPickup -> transaction succeeds, object despawns, held ID clears.
Over-capacity held item -> object remains spawned and held ID remains valid.
Repeated stateful input -> the same object pays only once.
```

- [ ] **Step 2: Run the focused PlayMode tests and verify RED**

Expected: current implementation rejects held objects and accepts Raycast world objects, contradicting the tests.

- [ ] **Step 3: Replace HandleStoreInBag target resolution**

Use only `m_heldObjectId`:

```csharp
private void HandleStoreInBag(NetworkInputData data)
{
    if (!HasStateAuthority || !m_interactionCooldown.ExpiredOrNotRunning(Runner) || !m_heldObjectId.IsValid)
        return;

    if (TryStoreHeldItemInBag())
    {
        RPC_PlayInteractAnimation();
        m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
    }
}
```

`TryStoreHeldItemInBag` must `Runner.TryFindObject`, verify the object corresponds to `m_heldObject`, find `ItemPickup` on the held hierarchy, call the inventory transaction, clear both held references only on success, and then despawn the exact held `NetworkObject`.

- [ ] **Step 4: Remove direct world-item bagging path**

Remove or make unreachable `ItemPickup.RPC_StoreInBag(PlayerRef)` so arbitrary visible world items cannot bypass held ownership validation. Update `GetInteractText()` to stop advertising direct `[B]` bagging on unheld objects.

- [ ] **Step 5: Run held-item and inventory tests**

Expected: held-only success/failure and all prior interaction tests pass.

---

### Task 4: Immediate stage lifecycle behavior

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

**Interfaces:**
- Consumes: `PlayerInventory.ClearBagForStageEnd()`.

- [ ] **Step 1: Add failing lifecycle contract tests**

Assert that `GameManager` calls the clear operation for every active player's inventory and no production code calls `SettleBag`. Assert wallet is already updated immediately after storage and remains unchanged after stage clear.

- [ ] **Step 2: Run tests and verify RED**

Expected: `GameManager.SettlePlayerBags` still invokes settlement.

- [ ] **Step 3: Rename and replace the lifecycle method**

Rename `SettlePlayerBags` to `ClearPlayerBagsForStageEnd`, call `inventory.ClearBagForStageEnd()`, and update comments/logs to say reset rather than settlement. Preserve the existing state transition timing.

- [ ] **Step 4: Run lifecycle and asset contract tests**

Expected: no duplicate payout and no old settlement API remains.

---

### Task 5: Numeric-free bag HUD

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- Create: `Assets/_Game/Tests/EditMode/UI/BagCapacityHUDTests.cs`
- Create: `Assets/_Game/Tests/EditMode/UI/BagCapacityHUDTests.cs.meta`

**Interfaces:**
- Produces: `BagCapacityViewState { float FillAmount; bool IsWarning; }`.
- Produces: `event Action<BagCapacityViewState> OnBagChanged`.
- Consumes the existing serialized `m_bagWeightText` only as the legacy BagPanel fill-area anchor; it must display an empty string.

- [ ] **Step 1: Add failing ViewModel state tests**

Assert state generation at 0, 799, 800, and 1000 capacity. The event payload must contain only normalized fill and warning; no formatted capacity or `kg` string.

- [ ] **Step 2: Add failing View tests**

Instantiate a BagPanel with an Image, BagIcon Image, and legacy TMP child. Bind the private fields and invoke the update handler. Assert:

```text
legacy TMP text is empty;
fill Image exists once and is reused;
fillAmount equals the ViewState value;
fill and panel/icon colors are default below 80%;
fill and panel/icon colors are red at/above 80%;
repeating the same state does not add another Image or change hierarchy count.
```

- [ ] **Step 3: Run EditMode tests and verify RED**

Expected: current event is `Action<string>` and View writes `"0.0 kg"`.

- [ ] **Step 4: Implement allocation-free HUD state**

Add:

```csharp
public struct BagCapacityViewState
{
    public float FillAmount;
    public bool IsWarning;
}
```

Cache the last used capacity and maximum capacity. Emit only when either changes. Use `BagCapacityPolicy` or inventory properties; do not format strings.

- [ ] **Step 5: Reuse the existing GameScene BagPanel without editing the scene**

In `InGameHUDView` initialization, set `m_bagWeightText.text = string.Empty`, get or add one non-raycast `Image` on that same GameObject, set `type = Image.Type.Filled`, `fillMethod = Image.FillMethod.Horizontal`, and cache the parent BagPanel Image and sibling BagIcon Image. Store their original colors once. `HandleBagChanged` writes only changed `fillAmount`/colors. Use a serialized default warning color of opaque red with a safe code default so the existing scene needs no new serialization.

- [ ] **Step 6: Run HUD tests and inspect actual GameScene**

Expected: tests pass; in Play Mode the lower-left BagPanel always shows a fill bar, never capacity text, and turns red at 80%. Confirm `git diff -- Assets/_Game/Scenes/GameScene.unity` is unchanged from its pre-task user diff.

---

### Task 6: External Host/Client synchronization scenario

**Files:**
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`
- Modify related multiplayer automation test/config files only if required by the existing coordinator contract.

**Interfaces:**
- Consumes: held pickup interaction, `UsedBagCapacity`, `Wallet`, `BagSpeedMultiplier`.

- [ ] **Step 1: Extend the automation scenario assertions**

Add a bounded scenario that:

```text
spawns a baggable item with known capacity and price;
has one player pick it up;
invokes StoreInBag input;
waits conditionally for despawn;
asserts both peers observe identical capacity and wallet;
asserts held state is cleared;
sets capacity near 80% and validates warning state input;
attempts an over-capacity held item and asserts it remains held/spawned;
compares movement displacement or speed multiplier on both peers.
```

- [ ] **Step 2: Run the existing automated multiplayer test locally**

Expected: coordinator reaches a success terminal state without timeout or console errors.

- [ ] **Step 3: Run the external client test**

Launch Host and external Client through the established multiplayer harness. Verify in-game pickup, held-only storage, immediate money, capacity, despawn, failed over-capacity retention, speed synchronization, and 80% HUD independently on both windows.

---

### Task 7: Full verification and final commit

**Files:**
- Verify every file listed in the File Map.
- Do not stage `Assets/_Game/Scenes/GameScene.unity` or any pre-existing user-owned modifications.

- [ ] **Step 1: Run fresh compilation and console checks**

Wait until Unity editor state reports no compilation or domain reload. Read errors and warnings; resolve only issues caused by this feature.

- [ ] **Step 2: Run the full EditMode assembly**

Expected: every test passes, including capacity math and HUD tests.

- [ ] **Step 3: Run relevant/full PlayMode tests**

Expected: inventory, interaction, lifecycle, and feature asset contract tests all pass with zero failures.

- [ ] **Step 4: Re-run actual GameScene and external multiplayer checks**

Capture authoritative values for: 6 hotbar slots unaffected, bag fill at 0/80/100%, held-only storage success, over-capacity failure, immediate wallet increase, stage reset, and Host/Client agreement.

- [ ] **Step 5: Audit the diff against the design spec**

Run scoped searches proving no production reference remains to `BagWeight`, `CarryWeight`, `ICarryWeightPolicy`, `LinearCarryWeightPolicy`, or `SettleBag`. Confirm the only new UI behavior uses the existing BagPanel and that GameScene user changes are untouched.

- [ ] **Step 6: Stage only intended files and commit once**

Use explicit `git add -- <paths>` for the feature files and both spec/plan documents. Run `git diff --cached --check` and inspect `git diff --cached --name-only`. Commit with:

```text
feat: 가방 용량 및 즉시 현금화 시스템 구현
```

- [ ] **Step 7: Push only when explicitly requested**

Do not include unrelated working-tree changes. Verify the remote branch commit after push.
