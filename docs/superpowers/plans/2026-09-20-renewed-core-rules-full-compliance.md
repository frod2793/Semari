# 리뉴얼 기본 규칙 전체 준수 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 리뉴얼 기본 규칙의 입력, HUD, 미니맵, 시작 스폰, 협동 운반 요구사항을 데모 빌드에서 모두 충족한다.

**Architecture:** 기존 Fusion 서버 권한과 VContainer 구성을 유지하고 입력·획득·표시·운반 판정을 작은 순수 정책으로 분리한다. 네트워크 컴포넌트는 정책 결과를 복제하고 HUD는 복제된 상태만 표현한다. EditMode 계약 테스트로 먼저 고정하고 PlayMode와 2인 자동화로 통합 검증한다.

**Tech Stack:** Unity, C#, Photon Fusion, VContainer, UniTask, Unity Input System, NUnit, Unity Test Framework

**Spec:** `docs/superpowers/specs/2026-09-20-renewed-core-rules-full-compliance-design.md`

## Global Constraints

- 기준 문서는 `E:\Downlads\기본+규칙+(리뉴얼) (1).doc`이다.
- 데모 범위만 구현하며 범용 운반·퀘스트 프레임워크로 확장하지 않는다.
- 입력, 획득, 운반, 저장 판정은 Fusion 서버 권한에서 수행한다.
- 숫자키 1~6은 선택과 즉시 발사를 함께 수행하고 휠 선택 및 좌클릭 발사를 유지한다.
- 핫바의 6종·종류별 9장 제한을 유지한다.
- 기존 미커밋 에셋·씬·ProjectSettings 변경을 덮어쓰거나 커밋하지 않는다.
- 커밋 메시지는 한글로 작성한다.
- 구현자 터미널은 `term_3419c500-e441-4b28-9999-f596c1991973`이다.

## Review Focus

- 숫자키와 좌클릭이 같은 프레임에 들어와도 카드가 두 장 소모되지 않아야 한다. Task 1에서 검사한다.
- 6종 또는 9장 제한 실패 시 픽업은 제거되지 않고 로컬 사용자에게만 안내되어야 한다. Task 2에서 검사한다.
- 부착 이모지가 폭발·회수·Despawn되면 모든 미니맵에서 제거되어야 한다. Task 5에서 검사한다.
- 협동 운반 중 이탈·거리 이탈·중복 참여에도 물체와 참여 상태가 안전하게 정리되어야 한다. Task 7에서 검사한다.
- 시작 지점이 부족하거나 잘못되어도 플레이어가 겹치거나 원점에 생성되지 않아야 한다. Task 6에서 검사한다.

---

## Task 1: 숫자키 즉시 발사 입력 계약

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/EmojiFireInputPolicy.cs`
- Modify: `Assets/_Game/Scripts/02_Network/NetworkInputData.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Test: `Assets/_Game/Tests/EditMode/EmojiFireInputPolicyTests.cs`

**Interfaces:**
- Produces: `EmojiFireInputDecision EmojiFireInputPolicy.Evaluate(int requestedSlot, bool throwPressed, bool inputBlocked, int currentSlot, int slotCount)`
- Produces: `NetworkInputData.ImmediateFireSlot`; 0은 없음, 1~6은 선택 후 발사
- Consumes: `MyButtons.Throw`, `HotbarSlot`, `SelectedSlotIndex`

- [ ] **Step 1: Write the failing policy tests**

```csharp
[TestCase(3, false, false, 0, 6, 2, true)]
[TestCase(0, true, false, 4, 6, 4, true)]
[TestCase(3, true, false, 0, 6, 2, true)]
[TestCase(7, false, false, 1, 6, 1, false)]
[TestCase(2, false, true, 0, 6, 0, false)]
public void Evaluate_ResolvesSingleFire(
    int requested, bool throwPressed, bool blocked, int current,
    int count, int expectedIndex, bool shouldFire)
{
    EmojiFireInputDecision result = EmojiFireInputPolicy.Evaluate(
        requested, throwPressed, blocked, current, count);
    Assert.That(result.SlotIndex, Is.EqualTo(expectedIndex));
    Assert.That(result.ShouldFire, Is.EqualTo(shouldFire));
}
```

- [ ] **Step 2: Run and confirm failure**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "EmojiFireInputPolicyTests" --timeout 300 --format json`

Expected: FAIL because the policy is missing.

- [ ] **Step 3: Implement the pure decision**

```csharp
public readonly struct EmojiFireInputDecision
{
    public int SlotIndex { get; }
    public bool ShouldFire { get; }
    public EmojiFireInputDecision(int slotIndex, bool shouldFire)
        => (SlotIndex, ShouldFire) = (slotIndex, shouldFire);
}

public static EmojiFireInputDecision Evaluate(
    int requested, bool throwPressed, bool blocked, int current, int count)
{
    if (blocked) return new EmojiFireInputDecision(current, false);
    bool direct = requested >= 1 && requested <= count;
    return new EmojiFireInputDecision(direct ? requested - 1 : current,
        direct || throwPressed);
}
```

`PlayerInputHandler`는 숫자키 press edge를 `ImmediateFireSlot`에 기록한다. `PlayerInteractionController`는 이를 우선 적용한 뒤 기존 투사체 생성 메서드를 정확히 한 번 호출한다. 휠은 선택만 바꾼다.

- [ ] **Step 4: Add binding and one-card consumption assertions**

입력 에셋에서 숫자키 1~6, 좌클릭 `Throw`, 휠 바인딩을 검사한다. 직접 발사와 보조 발사가 동일한 서버 메서드를 사용하고 한 프레임 중복 입력이 한 장만 소비하는 계약을 추가한다.

- [ ] **Step 5: Run focused tests**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "EmojiFireInputPolicyTests|HotbarItemPolicyTests|InventoryLogicPrecisionTest" --timeout 300 --format json`

Expected: PASS.

- [ ] **Step 6: Commit**

```powershell
git add -- Assets/_Game/Scripts/02_Network/NetworkInputData.cs Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/03_Player/Logic/EmojiFireInputPolicy.cs Assets/_Game/Tests/EditMode/EmojiFireInputPolicyTests.cs
git commit -m "수정: 숫자키 이모지 즉시 발사 지원"
```

## Task 2: 이모지 획득 실패 사유와 토스트

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Test: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`
- Test: `Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs`

**Interfaces:**
- Produces: `HotbarAddResult TryAddDetailed(Span<InventoryItem>, int, int, int, int)`
- Produces: `event Action<string> InGameHUDViewModel.OnToastRequested`
- Preserves: 기존 `TryAdd`는 성공 여부만 반환하는 호환 래퍼

- [ ] **Step 1: Add failing result tests**

```csharp
[Test]
public void TryAddDetailed_SixTypes_ReturnsTypeSlotsFullWithoutMutation()
{
    var slots = Enumerable.Range(200, 6)
        .Select(id => new InventoryItem { ItemID = id, Amount = 1 }).ToArray();
    InventoryItem[] before = (InventoryItem[])slots.Clone();
    Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 1, 0, 9),
        Is.EqualTo(HotbarAddResult.TypeSlotsFull));
    CollectionAssert.AreEqual(before, slots);
}

[Test]
public void TryAddDetailed_NineCards_ReturnsStackFullWithoutMutation()
{
    var slots = new InventoryItem[6];
    Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 9, 0, 9),
        Is.EqualTo(HotbarAddResult.Success));
    InventoryItem before = slots[0];
    Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 1, 0, 9),
        Is.EqualTo(HotbarAddResult.StackFull));
    Assert.That(slots[0], Is.EqualTo(before));
}

[Test]
public void TryAddDetailed_ZeroAmount_ReturnsInvalidRequest()
{
    var slots = new InventoryItem[6];
    Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 0, 0, 9),
        Is.EqualTo(HotbarAddResult.InvalidRequest));
    CollectionAssert.AreEqual(new InventoryItem[6], slots);
}
```

각 테스트는 실패 전후 슬롯 배열이 동일함을 검사한다.

- [ ] **Step 2: Run and confirm failure**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "HotbarItemPolicyTests" --timeout 300 --format json`

- [ ] **Step 3: Implement the detailed result**

```csharp
public enum HotbarAddResult { Success, InvalidRequest, TypeSlotsFull, StackFull }

public static bool TryAdd(Span<InventoryItem> slots, int itemId, int amount,
    int recoveryCount, int maxStack)
    => TryAddDetailed(slots, itemId, amount, recoveryCount, maxStack)
       == HotbarAddResult.Success;
```

자동 획득 서버 경로는 실패 시 Despawn하지 않고 입력 권한 플레이어에게 결과 RPC를 보낸다.

- [ ] **Step 4: Bind local-only messages**

```csharp
TypeSlotsFull => "새 이모지 슬롯이 가득 찼습니다.",
StackFull => "이모지 카드는 종류별로 9장까지 보유할 수 있습니다.",
_ => string.Empty
```

HUD는 단일 토스트를 갱신하여 중복 인스턴스를 쌓지 않는다.

- [ ] **Step 5: Test rejected pickup persistence and commit**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "HotbarItemPolicyTests|InGameHUDViewTests|InventoryUISyncTest" --timeout 300 --format json`

```powershell
git add -- Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs Assets/_Game/Scenes/GameScene.unity Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs
git commit -m "기능: 이모지 획득 실패 안내 추가"
```

## Task 3: 슬롯 쿨다운과 크로스헤어 상태

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/CrosshairStatePolicy.cs`
- Modify: `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InventoryViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InventorySlotUI.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- Modify: `Assets/_Game/Resources/UI/InventorySlot.prefab`
- Test: `Assets/_Game/Tests/EditMode/CrosshairStatePolicyTests.cs`
- Test: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`

**Interfaces:**
- Produces: `CrosshairState Resolve(bool hasTarget, bool canInteract, bool canGrab, bool canBagStore, bool blocked)`
- Produces: `HotbarCooldownDTO { int SlotIndex; float RemainingRatio; }`

- [ ] **Step 1: Write failing state tests**

```csharp
[TestCase(false,false,false,false,false,CrosshairState.Default)]
[TestCase(true,true,false,false,false,CrosshairState.Interactable)]
[TestCase(true,false,true,false,false,CrosshairState.Grabbable)]
[TestCase(true,false,false,true,false,CrosshairState.BagStorable)]
[TestCase(true,true,true,true,true,CrosshairState.Blocked)]
public void Resolve_ReturnsExpectedState(
    bool hasTarget, bool canInteract, bool canGrab, bool canBagStore,
    bool blocked, CrosshairState expected)
{
    Assert.That(CrosshairStatePolicy.Resolve(
        hasTarget, canInteract, canGrab, canBagStore, blocked), Is.EqualTo(expected));
}
```

쿨다운은 0, 절반, 완료, 음수, duration 0을 검사한다.

- [ ] **Step 2: Run and confirm failure**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "CrosshairStatePolicyTests|InGameHUDLogicTests" --timeout 300 --format json`

- [ ] **Step 3: Implement one-source crosshair state**

기존 상호작용 raycast 결과만 사용하여 상태를 계산하고 이벤트로 HUD에 전달한다. HUD는 별도 물리 탐지를 하지 않는다. 입력 차단 또는 대상 상실 시 `Default`를 방출한다.

- [ ] **Step 4: Add cooldown overlay**

`InventorySlot.prefab`에 `CooldownOverlay` 이미지를 추가한다. `SetCooldown(float)`은 0~1로 clamp하고 0일 때 숨긴다. 성공한 발사만 쿨다운을 시작한다.

- [ ] **Step 5: Test and commit**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "CrosshairStatePolicyTests|InGameHUDLogicTests|InventorySlotUIResourceTests|InteractionViewModelTests" --timeout 300 --format json`

```powershell
git add -- Assets/_Game/Scripts/03_Player/Logic/CrosshairStatePolicy.cs Assets/_Game/Scripts/Data/InGameHUDDTO.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs Assets/_Game/Scripts/06_UI/InGame/InventoryViewModel.cs Assets/_Game/Scripts/06_UI/InGame/InventorySlotUI.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs Assets/_Game/Resources/UI/InventorySlot.prefab Assets/_Game/Tests/EditMode/CrosshairStatePolicyTests.cs Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs
git commit -m "기능: 슬롯 쿨다운과 크로스헤어 상태 표시"
```

## Task 4: 가방 총 무게와 감속 HUD

**Files:**
- Modify: `Assets/_Game/Scripts/00_Systems/InGameHUDLogic.cs`
- Modify: `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/BagCapacityIndicatorView.cs`
- Modify: `Assets/_Game/Resources/UI/BagCapacityIndicator.prefab`
- Test: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`
- Test: `Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs`

**Interfaces:**
- Produces: `BagHudState.Create(IBagCapacityPolicy, int used, int max, float weight, float maxWeight)`
- Produces: `WeightText`, `SpeedText`, `SpeedMultiplier`, `IsSlowed`, `FillAmount`, `IsWarning`

- [ ] **Step 1: Add failing format tests**

```csharp
[Test]
public void BagHudState_FormatsWeightAndSlowdown()
{
    BagHudState state = BagHudState.Create(policy, 800, 1000, 125f, 1000f);
    Assert.That(state.WeightText, Is.EqualTo("무게 125 / 1000"));
    Assert.That(state.SpeedText, Is.EqualTo("이동 속도 80%"));
    Assert.That(state.IsSlowed, Is.True);
}
```

0, 소수점 버림, 가득 참, 잘못된 최대값, 감속 없음도 검사한다.

- [ ] **Step 2: Run and confirm failure**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "InGameHUDLogicTests" --timeout 300 --format json`

- [ ] **Step 3: Implement DTO and weight-aware event deduplication**

무게만 바뀌어도 `OnBagChanged`를 방출한다. 감속이 없으면 속도 텍스트를 숨기고 감속 중에는 경고색을 적용한다.

- [ ] **Step 4: Update resource prefab and test serialized references**

`WeightText`와 `SpeedText` TMP 자식을 추가하고 리소스 로드 테스트로 참조를 고정한다.

- [ ] **Step 5: Test and commit**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "InGameHUDLogicTests|InGameHUDViewTests|BagStorageRulesTests" --timeout 300 --format json`

```powershell
git add -- Assets/_Game/Scripts/00_Systems/InGameHUDLogic.cs Assets/_Game/Scripts/Data/InGameHUDDTO.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs Assets/_Game/Scripts/06_UI/InGame/BagCapacityIndicatorView.cs Assets/_Game/Resources/UI/BagCapacityIndicator.prefab Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs
git commit -m "기능: 가방 무게와 감속 상태 표시"
```

## Task 5: 부착 이모지 미니맵 생명주기

**Files:**
- Create: `Assets/_Game/Scripts/00_Systems/MinimapEmojiStatePolicy.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs`
- Modify: `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`
- Modify: `Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Test: `Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs`
- Test: `Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs`

**Interfaces:**
- Produces: `MinimapWorldEmojiState { NetworkId ObjectId; int ItemId; float WorldX; float WorldZ; bool IsAttached; }`
- Produces: `int CaptureAttachedEmojis(MinimapWorldEmojiState[] destination)`
- Produces: `int MinimapEmojiStatePolicy.SelectAttached(IReadOnlyList<MinimapWorldEmojiState> source, MinimapWorldEmojiState[] destination)`
- Produces: `NetworkId[] MinimapEmojiStatePolicy.FindRemoved(IReadOnlyList<NetworkId> previous, IReadOnlyList<NetworkId> current)`
- Removes: 단일 5초 임시 이모지 마커 경로

- [ ] **Step 1: Write failing ordering and removal tests**

```csharp
[Test]
public void SelectAttachedEmojis_ReturnsOnlyAttachedValidObjectsInStableIdOrder()
{
    var states = new[] {
        new MinimapWorldEmojiState(new NetworkId(9), 217, 3f, 4f, true),
        new MinimapWorldEmojiState(new NetworkId(2), 202, 1f, 2f, true),
        new MinimapWorldEmojiState(new NetworkId(5), 214, 2f, 3f, false)
    };
    var output = new MinimapWorldEmojiState[2];
    int count = MinimapEmojiStatePolicy.SelectAttached(states, output);
    Assert.That(count, Is.EqualTo(2));
    Assert.That(output[0].ObjectId, Is.EqualTo(new NetworkId(2)));
    Assert.That(output[1].ObjectId, Is.EqualTo(new NetworkId(9)));
}

[Test]
public void ReconcileMarkerIds_RemovesMissingObject()
{
    NetworkId[] previous = { new NetworkId(2), new NetworkId(9) };
    NetworkId[] current = { new NetworkId(9) };
    CollectionAssert.AreEqual(new[] { new NetworkId(2) },
        MinimapEmojiStatePolicy.FindRemoved(previous, current));
}
```

0 길이 버퍼, 상한 초과, 중복 ID, 아이콘 누락도 검사한다.

- [ ] **Step 2: Run and confirm failure**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "MinimapWorldStateSourceTests|InGameHUDLogicTests" --timeout 300 --format json`

- [ ] **Step 3: Implement attached-object capture without per-frame allocation**

활성 `EmojiProjectile` 중 부착 완료·유효 객체만 안정적인 NetworkId 순서로 버퍼에 기록한다.

- [ ] **Step 4: Replace transient marker with a pooled marker set**

플레이어 마커와 별도 풀을 사용하고 카드 아이콘, ID 텍스트 폴백, 미사용 마커 비활성화를 구현한다.

- [ ] **Step 5: Add PlayMode lifecycle test**

Spawn/attach/despawn 및 폭발/회수에서 소스 개수가 `0 -> 1 -> 0`인지 검사한다.

- [ ] **Step 6: Test and commit**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "MinimapWorldStateSourceTests|MinimapProjectionTests|InGameHUDLogicTests|EmojiProjectileReplicatedPresentationTests" --timeout 300 --format json`

```powershell
git add -- Assets/_Game/Scripts/00_Systems/MinimapEmojiStatePolicy.cs Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs Assets/_Game/Scripts/Data/InGameHUDDTO.cs Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs Assets/_Game/Scenes/GameScene.unity Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs Assets/_Game/Tests/Tests/RoundObjectivePlayModeTests.cs
git commit -m "기능: 부착 이모지 미니맵 추적"
```

## Task 6: 출구 앞 전용 시작 스폰

**Files:**
- Create: `Assets/_Game/Scripts/02_Network/StartSpawnPointRules.cs`
- Create: `Assets/_Game/Scripts/02_Network/StartSpawnPointSet.cs`
- Modify: `Assets/_Game/Scripts/02_Network/PlayerSpawner.cs`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Test: `Assets/_Game/Tests/EditMode/StartSpawnPointRulesTests.cs`
- Test: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

**Interfaces:**
- Produces: `bool StartSpawnPointSet.TryResolve(int playerIndex, Bounds fallbackBounds, out Pose pose)`
- Produces: `int StartSpawnPointRules.ResolveIndex(int playerIndex, int pointCount)`
- Produces: `bool StartSpawnPointRules.ValidateLayout(IReadOnlyList<Vector3> points, Vector3 exit, float maxExitDistance, float minSpacing, out string error)`
- Serialized: `Transform[] m_points`, `Transform m_exitAnchor`, `float m_maxExitDistance`, `float m_minPointSpacing`

- [ ] **Step 1: Write failing selection and scene tests**

```csharp
[Test]
public void ResolveIndex_UsesDedicatedPointBeforeFallback()
{
    Assert.That(StartSpawnPointRules.ResolveIndex(1, pointCount: 4), Is.EqualTo(1));
    Assert.That(StartSpawnPointRules.ResolveIndex(4, pointCount: 4), Is.EqualTo(-1));
}

[Test]
public void ValidateLayout_RejectsFarOrOverlappingPoints()
{
    Vector3 exit = Vector3.zero;
    Assert.That(StartSpawnPointRules.ValidateLayout(
        new[] { Vector3.right, Vector3.right * 1.1f }, exit,
        maxExitDistance: 10f, minSpacing: 1f, out string error), Is.False);
    StringAssert.Contains("간격", error);
}
```

지점 부족·null 지점에서는 원점이 아닌 기존 스폰 영역의 유한 좌표를 요구한다.

- [ ] **Step 2: Run and confirm failure**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "StartSpawnPointRulesTests" --timeout 300 --format json`

- [ ] **Step 3: Implement dedicated-first/fallback-second selection**

서버의 기존 결정적 spawn index를 사용한다. 마지막 지점을 재사용하지 않는다.

- [ ] **Step 4: Place four points beside EscapeZone**

출구 거리, 플레이어 캡슐 간격, 바닥 충돌 조건을 만족하게 배치하고 씬 값으로 직렬화한다.

- [ ] **Step 5: Test and commit**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "StartSpawnPointRulesTests|GameManagerRoundIntegrationPlayModeTests" --timeout 300 --format json`

```powershell
git add -- Assets/_Game/Scripts/02_Network/StartSpawnPointRules.cs Assets/_Game/Scripts/02_Network/StartSpawnPointSet.cs Assets/_Game/Scripts/02_Network/PlayerSpawner.cs Assets/_Game/Scenes/GameScene.unity Assets/_Game/Tests/EditMode/StartSpawnPointRulesTests.cs Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs
git commit -m "기능: 출구 앞 전용 시작 스폰 추가"
```

## Task 7: 2인 협동 운반

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/CooperativeCarryRules.cs`
- Create: `Assets/_Game/Scripts/04_Items/CooperativeCarryState.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemData.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: 데모 씬에서 선택한 대표 중량물 데이터 에셋과 프리팹
- Test: `Assets/_Game/Tests/EditMode/CooperativeCarryRulesTests.cs`
- Test: `Assets/_Game/Tests/Tests/CooperativeCarryPlayModeTests.cs`

**Interfaces:**
- Produces: `ItemData.RequiredCarrierCount`, 1~4 clamp, 기본 1
- Produces: `CarrySnapshot.Empty(int requiredCarrierCount)` and `CarrySnapshot.From(int requiredCarrierCount, params int[] playerIds)`
- Produces: `CarryTransition CooperativeCarryRules.Join(CarrySnapshot state, int playerId)`
- Produces: `CarryTransition CooperativeCarryRules.Leave(CarrySnapshot state, int playerId)`
- Produces: `CarryTransition CooperativeCarryRules.Prune(CarrySnapshot state, Predicate<int> remainsValid)`
- Produces: 서버 권한 `CooperativeCarryState`와 최대 4개의 고유 `PlayerRef`

- [ ] **Step 1: Write failing transition tests**

```csharp
[Test]
public void SecondUniqueCarrier_ActivatesTwoPersonCarry()
{
    CarrySnapshot state = CarrySnapshot.Empty(requiredCarrierCount: 2);
    state = CooperativeCarryRules.Join(state, playerId: 1).State;
    CarryTransition result = CooperativeCarryRules.Join(state, playerId: 2);
    Assert.That(result.State.CarrierCount, Is.EqualTo(2));
    Assert.That(result.State.IsCarryActive, Is.True);
}

[Test]
public void DuplicateCarrier_DoesNotIncreaseCount()
{
    CarrySnapshot state = CooperativeCarryRules.Join(
        CarrySnapshot.Empty(2), playerId: 1).State;
    CarryTransition result = CooperativeCarryRules.Join(state, playerId: 1);
    Assert.That(result.Accepted, Is.False);
    Assert.That(result.State.CarrierCount, Is.EqualTo(1));
}

[Test]
public void ReleaseOrDisconnect_StopsCarryAndRemovesCarrier()
{
    CarrySnapshot active = CarrySnapshot.From(2, 1, 2);
    CarryTransition result = CooperativeCarryRules.Leave(active, playerId: 2);
    Assert.That(result.State.CarrierCount, Is.EqualTo(1));
    Assert.That(result.State.IsCarryActive, Is.False);
}

[Test]
public void Prune_RemovesOutOfRangeCarrierBeforeMovement()
{
    CarrySnapshot active = CarrySnapshot.From(2, 1, 2);
    CarryTransition result = CooperativeCarryRules.Prune(active,
        playerId => playerId == 1);
    Assert.That(result.State.CarrierIds, Is.EqualTo(new[] { 1 }));
    Assert.That(result.State.IsCarryActive, Is.False);
}
```

라운드 종료, 이미 다른 물체 운반 중, 기본값 1 호환, 협동 운반 중 가방 저장 거부도 검사한다.

- [ ] **Step 2: Run and confirm failure**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "CooperativeCarryRulesTests" --timeout 300 --format json`

- [ ] **Step 3: Implement the server-owned carrier set**

중복 제거, 비활성/거리 이탈 정리, `CurrentCarrierCount`, `RequiredCarrierCount`, `IsCarryActive` 복제를 구현한다.

- [ ] **Step 4: Integrate movement and safe quorum loss**

기본값 1은 기존 홀드 경로를 유지한다. 2인 이상은 정족수 전까지 고정하고 충족 시 참여자 anchor 평균으로 이동한다. 정족수를 잃으면 속도를 제거하고 마지막 유효 위치에 놓는다.

- [ ] **Step 5: Add prompt and one demo heavy item**

`운반 인원 N/M`을 기존 상호작용 안내에 표시한다. 대표 아이템 한 종류에만 2를 설정하고 기존 아이템은 모두 1을 유지한다.

- [ ] **Step 6: Run EditMode and PlayMode tests**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --filter "CooperativeCarryRulesTests|PlayerInteractionStateLogicTests|BagStorageRulesTests" --timeout 300 --format json`

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode play --filter "CooperativeCarryPlayModeTests" --timeout 600 --format json`

- [ ] **Step 7: Commit exact files only**

선택한 중량물 에셋과 프리팹 경로를 커밋 본문에 기록하며 `git add -A`는 사용하지 않는다.

```powershell
git add -- Assets/_Game/Scripts/03_Player/Logic/CooperativeCarryRules.cs Assets/_Game/Scripts/04_Items/CooperativeCarryState.cs Assets/_Game/Scripts/04_Items/ItemData.cs Assets/_Game/Scripts/04_Items/ItemPickup.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Tests/EditMode/CooperativeCarryRulesTests.cs Assets/_Game/Tests/Tests/CooperativeCarryPlayModeTests.cs
git commit -m "기능: 2인 협동 운반 지원"
```

## Task 8: 통합 자동화와 준수 문서

**Files:**
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs`
- Modify: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs`
- Modify: `README.md`
- Create: `docs/renewed-core-rules-compliance.md`

**Interfaces:**
- Produces: 출구 근접 시작, 숫자키 한 장 소모, 양쪽 부착 마커, 협동 정족수/상실, 저장자 전용 재화·무게 체크포인트
- Consumes: Tasks 1~7의 모든 계약

- [ ] **Step 1: Add failing aggregate observation test**

```csharp
[Test]
public void FullComplianceObservation_RequiresEveryCheckpoint()
{
    var observation = new MultiplayerInteractionObservationDTO();
    Assert.That(observation.IsRenewedRulesCompliant, Is.False);
}
```

모든 필드를 true로 채웠을 때만 집계가 true인지 검사한다.

- [ ] **Step 2: Extend the 2-client scenario**

두 플레이어 출구 근처 시작 → 참가자 숫자키 발사 → 양쪽 미니맵 마커 → 공동 운반 → 참가자 이탈 시 정지 → 참가자 전리품 저장과 개인 재화/무게 → 금고 개방 → 전원 출구 복귀 순서로 실행한다.

- [ ] **Step 3: Run the Windows multiplayer automation**

기존 `MultiplayerTestOrchestrator`를 사용한다. 양쪽 프로세스 결과 JSON과 coordinator observation JSON이 모두 성공해야 한다. 빌드 출력은 커밋하지 않는다.

- [ ] **Step 4: Run complete verification**

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode editor --timeout 600 --format json`

Expected: 기존 608개와 신규 테스트가 모두 PASS하고 failed/skipped/inconclusive가 0이다.

Run: `unity command run_tests --project-path "E:\Unity_workSpace\Projects\GW_Devpirot" --mode play --timeout 900 --format json`

Expected: 모든 PlayMode 테스트 PASS.

- [ ] **Step 5: Update documentation**

`docs/renewed-core-rules-compliance.md`에 기획 항목별 구현 파일, 자동 테스트, 최종 결과를 기록한다. README에는 숫자키 즉시 발사, 협동 운반, HUD 표시와 준수 문서 링크를 추가한다.

- [ ] **Step 6: Check diff and commit**

```powershell
git diff --check
git status --short
git add -- Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs README.md docs/renewed-core-rules-compliance.md
git commit -m "테스트: 리뉴얼 기본 규칙 통합 검증 추가"
```

- [ ] **Step 7: Final handoff**

모든 커밋 해시, EditMode/PlayMode 총계, 2인 자동화 결과 경로, 남은 수동 시각 검증, 변경하지 않은 기존 dirty 파일을 보고한다. Push는 사용자 요청 또는 확인 후 수행한다.
