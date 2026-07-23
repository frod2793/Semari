# 아이템 획득 규칙 정합화 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 이모지는 근접 자동 획득 후 6칸·종류별 9장 핫바에서 사용만 가능하게 하고, 전리품은 1.5초 가방 저장과 공용 스테이지 재화를 사용하는 규칙으로 정합화한다.

**Architecture:** 이모지 핫바와 전리품 가방을 서로 다른 명령 경로로 유지한다. 종류·수량·가방 계산은 Pure C# 정책에 두고, `PlayerInteractionController`는 입력과 대상 선택, `PlayerInventory`는 플레이어별 핫바·가방 상태, `GameManager`는 서버 권한의 공용 재화와 라운드 시작 지급을 소유한다.

**Tech Stack:** Unity 6000.3.19f1, C# 9, Photon Fusion, VContainer, UniTask, NUnit, Unity Test Framework, TextMeshPro

---

## 사전 조건과 작업 경계

- 기준 명세: `docs/superpowers/specs/2026-07-23-item-acquisition-rules-reconciliation-design.md`
- 기준 규칙: `docs/GameRules.md`
- 소스 루트: `Assets/_Game`
- 테스트 루트: `Assets/_Game/Tests`
- 작업 시작 시 `git status --short`를 기록하고 `.DS_Store`, `.ua/`, `Demo_TemporaryUIAndMockups` 등 기존 사용자 변경을 건드리지 않는다.
- Unity MCP 사용 전 `mcpforunity://instances`와 `projectRoot`가 이 프로젝트를 가리키는지 확인한다.
- 씬·프리팹은 Unity Editor API 또는 Unity MCP로 수정하고 YAML을 직접 대량 편집하지 않는다.
- 각 커밋은 아래 명시된 파일만 `git add`한다.
- Player Build는 실행하지 않는다.

## 파일 구조

### 새 파일

- `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`: 시작 지급과 정적 배치 한도 계산
- `Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs`: 가방 커밋 전후 상태 값 객체
- `Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs`: 가방 용량·가격·오버플로 계산
- `Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs`: 로드아웃과 씬 배치 검사
- `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`: 이모지 한도 단위 테스트
- `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs`: 가방 계획 단위 테스트
- `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`: 실제 에셋·GameScene 계약 테스트

### 핵심 수정 파일

- `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs`
- `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- `Assets/_Game/Scripts/04_Items/ItemPickup.cs`
- `Assets/_Game/Scripts/04_Items/ItemData.cs`
- `Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs`
- `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- `Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs`
- `Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs`
- `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- `Assets/_Game/Scripts/00_Systems/PlayerSessionDTO.cs`
- `Assets/_Game/Scripts/00_Systems/SessionContextService.cs`

---

### Task 1: 핫바 6칸·9장·사용 전용 정책 고정

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Data/Items/EmojiCards/*.asset`
- Test: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`

- [ ] **Step 1: 실패하는 핫바 정책 테스트 추가**

`HotbarItemPolicyTests`에 다음 테스트를 추가한다.

```csharp
[Test]
public void Constants_MatchGameRules()
{
    Assert.AreEqual(6, HotbarItemPolicy.SlotCount);
    Assert.AreEqual(9, HotbarItemPolicy.MaxStackPerType);
}

[Test]
public void ResolveMaxStack_EmojiAssetConfiguredAboveNine_ReturnsNine()
{
    EmojiCardData emojiCard = ScriptableObject.CreateInstance<EmojiCardData>();
    try
    {
        Assert.AreEqual(9, HotbarItemPolicy.ResolveMaxStack(emojiCard));
    }
    finally
    {
        Object.DestroyImmediate(emojiCard);
    }
}

[Test]
public void CanDrop_EmojiCard_ReturnsFalse()
{
    EmojiCardData emojiCard = ScriptableObject.CreateInstance<EmojiCardData>();
    try
    {
        Assert.IsFalse(HotbarItemPolicy.CanDrop(emojiCard));
    }
    finally
    {
        Object.DestroyImmediate(emojiCard);
    }
}
```

- [ ] **Step 2: EditMode 테스트가 실패하는지 확인**

Unity Test Runner 또는 Unity MCP에서 다음 필터를 실행한다.

```text
Mode: EditMode
Filter: GW_Devpirot.Tests.HotbarItemPolicyTests
Expected: SlotCount, MaxStackPerType, ResolveMaxStack 또는 CanDrop 부재로 FAIL
```

- [ ] **Step 3: 핫바 정책 구현**

`HotbarItemPolicy`를 다음 계약으로 변경한다.

```csharp
public static class HotbarItemPolicy
{
    public const int SlotCount = 6;
    public const int MaxStackPerType = 9;

    public static bool CanStore(ItemData itemData)
    {
        return itemData is EmojiCardData;
    }

    public static int ResolveMaxStack(ItemData itemData)
    {
        if (!CanStore(itemData))
        {
            return 0;
        }

        return Mathf.Min(Mathf.Max(1, itemData.MaxStack), MaxStackPerType);
    }

    public static bool CanDrop(ItemData itemData)
    {
        return itemData != null && !(itemData is EmojiCardData);
    }

    public static bool ShouldShowEquippedModel(ItemData itemData)
    {
        return itemData != null && !(itemData is EmojiCardData);
    }
}
```

필요한 `using UnityEngine;`를 추가한다.

- [ ] **Step 4: PlayerInventory가 정책 상수를 사용하도록 변경**

```csharp
public int HandSlotCount => Mathf.Min(m_inventorySize, HotbarItemPolicy.SlotCount);
```

`Internal_TryAddItem`의 `maxStack` 계산을 다음으로 교체한다.

```csharp
int maxStack = HotbarItemPolicy.ResolveMaxStack(itemData);
if (maxStack <= 0)
{
    return false;
}
```

빈 슬롯은 선택 슬롯 기준 회전이 아니라 0번부터 탐색한다.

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

`DropCurrentItem`에서 데이터 조회 직후 이모지 드롭을 차단한다.

```csharp
ItemData data = NetworkManagerInjected.ItemDatabase.GetItem(item.ItemID);
if (!HotbarItemPolicy.CanDrop(data))
{
    return;
}
```

- [ ] **Step 5: 13개 EmojiCardData 에셋의 MaxStack을 9로 변경**

Unity Inspector에서 `Assets/_Game/Data/Items/EmojiCards` 아래 13개 에셋의 `Max Stack`을 모두 9로 저장한다. 생성된 YAML을 쉘 치환으로 수정하지 않는다.

- [ ] **Step 6: 에셋 계약 테스트 추가**

```csharp
[Test]
public void AllEmojiAssets_HaveMaxStackNine()
{
    string[] guids = AssetDatabase.FindAssets("t:EmojiCardData", new[] { "Assets/_Game/Data/Items/EmojiCards" });
    Assert.AreEqual(13, guids.Length);
    foreach (string guid in guids)
    {
        EmojiCardData card = AssetDatabase.LoadAssetAtPath<EmojiCardData>(AssetDatabase.GUIDToAssetPath(guid));
        Assert.AreEqual(HotbarItemPolicy.MaxStackPerType, card.MaxStack, card.name);
    }
}
```

- [ ] **Step 7: 테스트 재실행**

```text
Mode: EditMode
Filter: GW_Devpirot.Tests.HotbarItemPolicyTests
Expected: PASS
```

- [ ] **Step 8: 선택 커밋**

```bash
git add Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Data/Items/EmojiCards Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs
git commit -m "기능: 이모지 핫바 수량과 사용 정책 고정"
```

---

### Task 2: 기존 시작 로드아웃 지급을 실패 폐쇄형으로 보강

**Files:**
- Modify: `Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Test: `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs`
- Test: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

- [ ] **Step 1: 기존 시작 로드아웃 계약을 확인**

다음 기존 매핑을 변경하지 않는다.

```text
Card1: ID 200 Emoji_00_Exclamation, amount 5
Card2: ID 212 Emoji_12_Right, amount 5
Card3: ID 204 Emoji_04_Good, amount 5
GameScene GameManager.m_startingEmojiLoadout: EmojiStartingLoadout.asset
```

- [ ] **Step 2: 실패하는 원자 지급 테스트 작성**

`GameManagerRoundIntegrationPlayModeTests.ProductionRound_UsesActualGameManagerBoundaries`에서 `WaitForPlayerObjectAsync` 직후 핫바 스냅샷을 읽어 ID 200, 212, 204가 각각 정확히 5장인지 단언한다. 5프레임을 더 진행한 두 번째 스냅샷이 첫 스냅샷과 동일하고 `SelectedSlotIndex`도 변하지 않았는지 단언하여 중복 지급을 검출한다.

같은 테스트 클래스에 다음 헬퍼를 추가한다.

```csharp
private static int GetHotbarAmount(PlayerInventory inventory, int itemId)
{
    int amount = 0;
    for (int index = 0; index < inventory.HandSlotCount; index++)
    {
        if (inventory.Items[index].ItemID == itemId)
        {
            amount += inventory.Items[index].Amount;
        }
    }

    return amount;
}
```

로드아웃 누락 또는 잘못된 데이터에서 `StartGame`이 `Playing`으로 진입하지 않는 테스트도 추가한다.

```csharp
[Test]
public void ValidateLoadout_CardAmountAboveHotbarLimit_ReturnsFalse()
{
    EmojiStartingLoadoutData loadout = CreateConfiguredLoadout(10, 5, 5);
    try
    {
        Assert.IsFalse(loadout.ValidateLoadout(out string error));
        StringAssert.Contains("9", error);
    }
    finally
    {
        Object.DestroyImmediate(loadout);
    }
}
```

- [ ] **Step 3: 테스트 실패 확인**

```text
EditMode filter: GW_Devpirot.Tests.EmojiStartingLoadoutTests
PlayMode filter: GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: 원자 지급 또는 fail-closed 계약에서 FAIL
```

- [ ] **Step 4: 로드아웃 검증을 핫바 정책과 연결**

`ValidateLoadout`에서 각 카드가 `HotbarItemPolicy.CanStore`를 통과하고 수량이 1~9인지 확인한다. 기존 “정확히 5” 규칙은 유지한다.

```csharp
EmojiCardData[] cards = { m_card1, m_card2, m_card3 };
int[] counts = { m_card1Count, m_card2Count, m_card3Count };
for (int index = 0; index < cards.Length; index++)
{
    if (!HotbarItemPolicy.CanStore(cards[index]))
    {
        errorMessage = $"시작 항목 {index + 1}은 이모지 카드여야 합니다.";
        return false;
    }

    if (counts[index] != 5 || counts[index] > HotbarItemPolicy.MaxStackPerType)
    {
        errorMessage = $"시작 이모지는 5장이어야 하며 최대 {HotbarItemPolicy.MaxStackPerType}장을 넘을 수 없습니다.";
        return false;
    }
}
```

- [ ] **Step 5: PlayerInventory에 시작 지급 배치 사전 검사 추가**

다음 메서드는 상태를 변경하지 않고 현재 핫바의 복사본에 세 지급 항목을 시뮬레이션한다.

```csharp
public bool Internal_CanGrantStartingLoadout(EmojiStartingLoadoutData loadout)
{
    if (!HasStateAuthority || loadout == null || !loadout.ValidateLoadout(out _))
    {
        return false;
    }

    InventoryItem[] simulated = new InventoryItem[HandSlotCount];
    for (int index = 0; index < HandSlotCount; index++)
    {
        simulated[index] = Items[index];
    }

    return TryAddToBuffer(simulated, loadout.Card1.ID, loadout.Card1Count, 0)
        && TryAddToBuffer(simulated, loadout.Card2.ID, loadout.Card2Count, 0)
        && TryAddToBuffer(simulated, loadout.Card3.ID, loadout.Card3Count, 0);
}
```

`TryAddToBuffer`는 Task 1의 동일 종류 우선, 낮은 빈 슬롯 우선, 최대 9장 규칙을 그대로 사용한다.

- [ ] **Step 6: GameManager 지급 게이트를 fail-closed로 변경**

`StartGame`의 첫 부분에서 로드아웃을 검증하고 실패하면 상태를 변경하지 않는다.

```csharp
if (m_startingEmojiLoadout == null || !m_startingEmojiLoadout.ValidateLoadout(out string loadoutError))
{
    Debug.LogError($"[GameManager] 시작 이모지 로드아웃 오류로 게임을 시작할 수 없습니다: {loadoutError}");
    return;
}
```

`TryGrantStartingEmojiLoadout`은 모든 `PlayerInventory.Internal_CanGrantStartingLoadout`이 true인지 먼저 확인한 후 지급한다. 하나라도 실패하면 `m_hasGrantedStartingLoadout`을 true로 만들거나 성공 로그를 남기지 않는다. 모든 `Internal_TryAddItem` 반환값을 검사한다.

- [ ] **Step 7: 관련 테스트 재실행**

```text
EditMode: GW_Devpirot.Tests.EmojiStartingLoadoutTests → PASS
PlayMode: GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests → PASS
```

- [ ] **Step 8: 선택 커밋**

```bash
git add Assets/_Game/Scripts/04_Items/EmojiStartingLoadoutData.cs Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs
git commit -m "기능: 시작 이모지 지급을 원자적으로 보강"
```

---

### Task 3: 스테이지 이모지 배치 한도 검증

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`
- Create: `Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs`
- Create: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

- [ ] **Step 1: 순수 정책 실패 테스트 작성**

```csharp
[TestCase(5, 4, true)]
[TestCase(5, 5, false)]
[TestCase(0, 9, true)]
[TestCase(0, 10, false)]
public void ValidateTypeAmount_UsesStartingAndFieldLimits(int starting, int field, bool expected)
{
    EmojiStageCapacityEntry entry = new EmojiStageCapacityEntry(200, starting, field);
    Assert.AreEqual(expected, EmojiStageCapacityRules.Validate(new[] { entry }, out _));
}

[Test]
public void Validate_SevenDistinctTypes_ReturnsFalse()
{
    EmojiStageCapacityEntry[] entries = Enumerable.Range(200, 7)
        .Select(id => new EmojiStageCapacityEntry(id, 0, 1))
        .ToArray();
    Assert.IsFalse(EmojiStageCapacityRules.Validate(entries, out string error));
    StringAssert.Contains("6", error);
}
```

- [ ] **Step 2: 실패 확인**

```text
Mode: EditMode
Filter: GW_Devpirot.Tests.EmojiStageCapacityRulesTests
Expected: 타입 부재로 FAIL
```

- [ ] **Step 3: 순수 정책 구현**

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

public static class EmojiStageCapacityRules
{
    public static bool Validate(IReadOnlyList<EmojiStageCapacityEntry> entries, out string error)
    {
        if (entries == null)
        {
            error = "이모지 배치 정보가 없습니다.";
            return false;
        }

        int distinctCount = 0;
        var seenItemIds = new HashSet<int>();
        for (int index = 0; index < entries.Count; index++)
        {
            EmojiStageCapacityEntry entry = entries[index];
            if (entry.ItemId <= 0 || entry.StartingAmount < 0 || entry.StaticWorldAmount < 0)
            {
                error = $"잘못된 이모지 배치 값입니다: ID={entry.ItemId}";
                return false;
            }

            if (!seenItemIds.Add(entry.ItemId))
            {
                error = $"중복 집계된 이모지 ID입니다: {entry.ItemId}";
                return false;
            }

            if (entry.StartingAmount + entry.StaticWorldAmount > HotbarItemPolicy.MaxStackPerType)
            {
                error = $"이모지 ID {entry.ItemId}가 최대 {HotbarItemPolicy.MaxStackPerType}장을 초과합니다.";
                return false;
            }

            if (entry.StartingAmount > 0 || entry.StaticWorldAmount > 0)
            {
                distinctCount++;
            }
        }

        if (distinctCount > HotbarItemPolicy.SlotCount)
        {
            error = $"스테이지 이모지 종류가 최대 {HotbarItemPolicy.SlotCount}종을 초과합니다.";
            return false;
        }

        error = string.Empty;
        return true;
    }
}
```

- [ ] **Step 4: Editor 검증기 구현**

`EmojiStageCapacityValidator.ValidateScene(Scene, EmojiStartingLoadoutData)`는 씬 루트의 모든 `ItemPickup`을 수집하고 `pickup.ItemData is EmojiCardData`인 정적 오브젝트만 집계한다. `pickup.Amount`를 수량에 더하고, 시작 로드아웃 3종의 수량 5와 합쳐 순수 정책을 호출한다. `Throw_Card.prefab` 같은 동적 프리팹은 씬 인스턴스가 아니므로 제외된다.

- [ ] **Step 5: 실제 에셋·GameScene 계약 테스트 작성**

```csharp
[Test]
public void GameScene_StaticEmojiPlacement_FitsWorstCaseHotbarCapacity()
{
    Scene scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/GameScene.unity", OpenSceneMode.Single);
    EmojiStartingLoadoutData loadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(
        "Assets/_Game/Data/Items/EmojiStartingLoadout.asset");

    Assert.IsTrue(
        EmojiStageCapacityValidator.ValidateScene(scene, loadout, out string error),
        error);
}
```

- [ ] **Step 6: GameScene이 실패하면 콘텐츠만 최소 조정**

검사 결과가 6종 또는 종류별 9장을 넘으면 Unity Editor에서 초과 정적 이모지 인스턴스만 비활성화하거나 제거한다. 전리품, 금고, 고가치 아이템은 변경하지 않는다. 변경 전후 오브젝트 이름과 수량을 기록한다.

- [ ] **Step 7: 게임 시작 시점에도 동일 규칙을 fail-closed로 검증**

`GameManager.ValidateLoadedSceneEmojiCapacity(out string error)`는 `FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)`로 현재 로드된 씬의 정적 `EmojiCardData` 수량을 ItemID별로 합산한다. 시작 로드아웃 3종의 수량과 합쳐 `EmojiStageCapacityRules.Validate`를 호출한다.

`StartGame`의 상태 변경 전 진입점에서 이 메서드를 호출한다. 실패하면 `CurrentState`, 타이머, 시작 지급 상태를 변경하지 않고 `Debug.LogError`를 남긴다. `GameManagerRoundIntegrationPlayModeTests`에는 실제 `GameScene` 검증 성공 단언과, 초과 임시 이모지를 생성했을 때 `StartGame` 전후 상태가 같은 실패 폐쇄 단언을 추가한다.

- [ ] **Step 8: 테스트 재실행**

```text
EditMode filters:
- GW_Devpirot.Tests.EmojiStageCapacityRulesTests
- GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
PlayMode filter:
- GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: PASS
```

- [ ] **Step 9: 선택 커밋**

```bash
git add Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs.meta Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs Assets/_Game/Scripts/Editor/Items/EmojiStageCapacityValidator.cs.meta Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs.meta Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs.meta Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs Assets/_Game/Scenes/GameScene.unity
git commit -m "검증: 스테이지 이모지 배치 한도 추가"
```

---

### Task 4: 이모지 획득을 근접 자동 경로로 단일화

**Files:**
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

- [ ] **Step 1: 기존 수동 획득 테스트를 갱신된 실패 테스트로 교체**

기존 `Test_09_08_EmojiCardInteractCollectsIntoHotbarInsteadOfHoldingWorldObject`를 다음 두 단계 계약으로 갱신한다. 현재 fixture에 이미 존재하는 `AssetDatabase.LoadAssetAtPath`, `InstallItemDatabase`, `GetInteractionController`, `InvokeGetInteractionOrigin`, `SpawnBagPickup`, `InvokeInteractionHandler`, `GetHeldObjectId`만 사용한다.

1. `HandleInteract` 호출 후 기존 동일 ID 슬롯 수량, 선택 인덱스, 월드 오브젝트 유효성은 그대로이고 held ID는 invalid다.
2. `TryCollectNearbyEmojiCards` 호출 후 동일 ID 슬롯 수량만 1 증가하고 선택 인덱스는 그대로이며, held ID는 invalid이고 월드 오브젝트는 despawn된다.

별도 `Test_09_08A_EmojiCard_AutoProximityCollection_StorageFailurePreservesWorldObject`에서는 6개 핫바 슬롯을 서로 다른 ItemID로 채운 뒤 자동 수집을 호출한다. 경고 로그 1건과 월드 오브젝트 보존을 단언한다. 새 리플렉션 헬퍼나 존재하지 않는 가상 헬퍼는 추가하지 않는다.

- [ ] **Step 2: 테스트 실패 확인**

```text
Mode: PlayMode
Filter: GW_Devpirot.Tests.InventoryLogicPrecisionTest.Test_09_08
Expected: E 상호작용이 카드를 수집하므로 FAIL
```

- [ ] **Step 3: ItemPickup 자동 수집 계약 분리**

```csharp
public bool CanAutoCollectEmoji()
{
    return Object != null
        && Object.IsValid
        && !IsPicked
        && ItemData is EmojiCardData;
}

public bool TryAutoCollectEmoji(PlayerRef sourcePlayer)
{
    if (!HasStateAuthority || !CanAutoCollectEmoji())
    {
        return false;
    }

    return TryCollectIntoHotbar(sourcePlayer);
}
```

기존 `RPC_Collect` 본문을 반환값이 있는 private `TryCollectIntoHotbar`로 이동한다. 실제 핫바 추가 또는 회수 한도 초과로 제거되는 경우에만 true를 반환하고 Despawn한다. `Interact`는 이모지일 때 아무 작업도 하지 않는다.

```csharp
public void Interact(NetworkRunner runner, PlayerRef player)
{
    if (ItemData is EmojiCardData)
    {
        return;
    }
}
```

일반 아이템은 `IPickable` 경로가 소유하므로 여기서 인벤토리 수집으로 우회하지 않는다.

- [ ] **Step 4: PlayerInteractionController에서 수동 이모지 분기 제거**

`HandleInteract`의 `shouldCollectEmojiCard` 분기를 삭제한다. `TryGetInteractionTarget`에서 발견한 대상이 `ItemPickup`이며 데이터가 `EmojiCardData`이면 상호작용 후보로 반환하지 않는다.

자동 스캔은 다음 호출만 사용한다.

```csharp
if (pickup != null && pickup.CanAutoCollectEmoji())
{
    pickup.TryAutoCollectEmoji(player);
}
```

- [ ] **Step 5: 획득 실패 로그를 불변식 진단으로 변경**

핫바 추가 실패 시 “획득 거부” UI를 띄우지 않는다. 서버 로그에는 ItemID, 수량, 플레이어, 현재 슬롯 상태를 기록하고 월드 카드를 유지한다.

- [ ] **Step 6: PlayMode 테스트 재실행**

```text
Mode: PlayMode
Filter: GW_Devpirot.Tests.InventoryLogicPrecisionTest
Expected: 이모지/핫바/장착 관련 fixture 전체 PASS
```

- [ ] **Step 7: 선택 커밋**

```bash
git add Assets/_Game/Scripts/04_Items/ItemPickup.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git commit -m "기능: 이모지 획득을 근접 자동 방식으로 단일화"
```

---

### Task 5: 가방 저장 계획을 Pure C# 정책으로 분리

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs`
- Create: `Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs`
- Create: `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`

- [ ] **Step 1: 실패하는 가방 정책 테스트 작성**

다음을 각각 독립 테스트로 작성한다.

```csharp
[Test]
public void TryCreate_EmptySlot_ReturnsPlan()
{
    BagSlotState[] slots = new BagSlotState[20];
    bool result = BagStorageRules.TryCreate(slots, 0, 1000, 1001, 1, 100, 1000, out BagStoragePlan plan);
    Assert.IsTrue(result);
    Assert.AreEqual(0, plan.TargetIndex);
    Assert.AreEqual(100, plan.FinalUsedCapacity);
    Assert.AreEqual(1000, plan.CurrencyDelta);
}

[Test]
public void TryCreate_CapacityOverflow_ReturnsFalse()
{
    Assert.IsFalse(BagStorageRules.TryCreate(new BagSlotState[20], 950, 1000, 1001, 1, 100, 1000, out _));
}

[Test]
public void TryCreate_IntegerOverflow_ReturnsFalse()
{
    Assert.IsFalse(BagStorageRules.TryCreate(new BagSlotState[20], 0, 1000, 1001, int.MaxValue, 1, int.MaxValue, out _));
}
```

- [ ] **Step 2: 실패 확인**

```text
Mode: EditMode
Filter: GW_Devpirot.Tests.BagStorageRulesTests
Expected: 타입 부재로 FAIL
```

- [ ] **Step 3: 값 객체 구현**

`BagStoragePlan.cs`에 Unity/Fusion 참조 없이 다음 타입을 작성한다.

```csharp
public readonly struct BagSlotState
{
    public BagSlotState(int itemId, int amount)
    {
        ItemId = itemId;
        Amount = amount;
    }

    public int ItemId { get; }
    public int Amount { get; }
}

public readonly struct BagStoragePlan
{
    public BagStoragePlan(int targetIndex, BagSlotState before, BagSlotState after,
        int previousUsedCapacity, int finalUsedCapacity, int currencyDelta)
    {
        TargetIndex = targetIndex;
        Before = before;
        After = after;
        PreviousUsedCapacity = previousUsedCapacity;
        FinalUsedCapacity = finalUsedCapacity;
        CurrencyDelta = currencyDelta;
    }

    public int TargetIndex { get; }
    public BagSlotState Before { get; }
    public BagSlotState After { get; }
    public int PreviousUsedCapacity { get; }
    public int FinalUsedCapacity { get; }
    public int CurrencyDelta { get; }
}
```

- [ ] **Step 4: BagStorageRules 구현**

`TryCreate`는 양수 itemId/amount, 용량 비용 1 이상, 가격 0 이상, 용량 한도, 정수 오버플로, 동일 아이템 스택 또는 첫 빈 슬롯을 검증한다. 계산에는 `long`을 사용하고 성공 시에만 `BagStoragePlan`을 반환한다.

- [ ] **Step 5: PlayerInventory 어댑터 추가**

```csharp
public bool Internal_TryCreateBagStoragePlan(ItemData itemData, int amount, out BagStoragePlan plan)
{
    plan = default;
    if (!HasStateAuthority || itemData == null || !itemData.CanStoreInBag || itemData is EmojiCardData)
    {
        return false;
    }

    BagSlotState[] slots = new BagSlotState[BagItems.Length];
    for (int index = 0; index < BagItems.Length; index++)
    {
        slots[index] = new BagSlotState(BagItems[index].ItemID, BagItems[index].Amount);
    }

    return BagStorageRules.TryCreate(slots, UsedBagCapacity, MaxBagCapacity,
        itemData.ID, amount, itemData.BagCapacityCost, itemData.SellPrice, out plan);
}

public bool Internal_TryCommitBagStorage(BagStoragePlan plan)
{
    if (!HasStateAuthority || plan.TargetIndex < 0 || plan.TargetIndex >= BagItems.Length)
    {
        return false;
    }

    InventoryItem current = BagItems[plan.TargetIndex];
    if (current.ItemID != plan.Before.ItemId
        || current.Amount != plan.Before.Amount
        || UsedBagCapacity != plan.PreviousUsedCapacity)
    {
        return false;
    }

    BagItems.Set(plan.TargetIndex, new InventoryItem
    {
        ItemID = plan.After.ItemId,
        Amount = plan.After.Amount
    });
    UsedBagCapacity = plan.FinalUsedCapacity;
    return true;
}
```

기존 `Internal_TryStoreInBag`은 Task 7까지 호환 래퍼로 남기되 새 코드에서는 호출하지 않는다.

- [ ] **Step 6: 테스트 재실행 및 커밋**

```text
EditMode: GW_Devpirot.Tests.BagStorageRulesTests → PASS
```

```bash
git add Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs Assets/_Game/Scripts/03_Player/Logic/BagStoragePlan.cs.meta Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs Assets/_Game/Scripts/03_Player/Logic/BagStorageRules.cs.meta Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs.meta Assets/_Game/Scripts/03_Player/PlayerInventory.cs
git commit -m "리팩터링: 가방 저장 계산을 순수 정책으로 분리"
```

---

### Task 6: 공용 재화 트랜잭션과 1.5초 가방 저장을 단일 체크포인트로 구현

이 체크포인트는 중간 상태에서 가방만 변경되고 재화가 누락되는 구현을 만들지 않는다. 실행 순서는 **Task 7 Step 1~4 → Task 6 Step 1~7 → Task 7 Step 5~7**이며, 마지막에 한 번만 커밋한다.

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Add tests in: `Assets/_Game/Tests/EditMode/UI/InteractionViewModelTests.cs`

- [ ] **Step 1: 실패하는 상태 머신 테스트 추가**

PlayMode에 다음 계약을 추가한다.

```text
StoreInBag held for 1.49 seconds → item valid, no bag mutation
StoreInBag released before 1.5 seconds → cancelled, item state preserved
StoreInBag held for 1.5 seconds on held loot → stored once
StoreInBag held for 1.5 seconds on aimed unheld loot → stored once
target leaves range or line of sight → cancelled
emoji or CanStoreInBag=false → hold never starts
```

기존 즉시 저장 테스트는 1.5초 유지 입력을 사용하도록 바꾼다.

- [ ] **Step 2: InteractionViewModel 실패 테스트 작성**

```csharp
[Test]
public void ShowProgress_UpdatesTextVisibilityAndProgress()
{
    InteractionViewModel viewModel = new InteractionViewModel();
    float observed = -1f;
    viewModel.OnProgressChanged += value => observed = value;

    viewModel.ShowProgress("전리품 가방에 넣기", 0.5f);

    Assert.IsTrue(viewModel.IsVisible);
    Assert.AreEqual("전리품 가방에 넣기", viewModel.InteractionText);
    Assert.AreEqual(0.5f, observed);
}
```

- [ ] **Step 3: 테스트 실패 확인**

```text
EditMode: GW_Devpirot.Tests.InteractionViewModelTests → FAIL
PlayMode: InventoryLogicPrecisionTest bag-hold cases → FAIL
```

- [ ] **Step 4: 네트워크 상태 추가**

`PlayerInteractionController`에 다음 필드를 추가한다.

```csharp
[SerializeField, Min(0.1f)] private float m_bagStoreHoldDurationSeconds = 1.5f;
[Networked] private NetworkId m_pendingBagTargetId { get; set; }
[Networked] private TickTimer m_bagStoreTimer { get; set; }
```

`FixedUpdateNetwork`에서 `m_prevButtons`를 갱신하기 전에 현재 `StoreInBag` pressed/held/released 상태를 처리한다.

```csharp
NetworkButtons previousButtons = m_prevButtons;
bool bagHeld = input.Buttons.IsSet(MyButtons.StoreInBag);
bool bagWasHeld = previousButtons.IsSet(MyButtons.StoreInBag);

if (bagHeld && !bagWasHeld)
{
    BeginBagStore(input);
}
else if (bagHeld)
{
    ContinueBagStore(input);
}
else if (bagWasHeld)
{
    CancelBagStore();
}

m_prevButtons = input.Buttons;
```

- [ ] **Step 5: 대상 우선순위 구현**

`BeginBagStore`는 held `NetworkId`를 우선한다. held가 없으면 기존 서버 시점 SphereCast를 사용해 바라보는 `ItemPickup`을 찾는다. 대상이 이모지거나 가방 저장 불가이면 시작하지 않는다.

`ContinueBagStore`는 매 틱 동일 `NetworkId`, 범위, 시야, 아이템 유효성을 재검증한다. 타이머 만료 시 Task 7 Step 4에서 먼저 구현한 `GameManager.TryStoreLoot(m_inventory, pickup)`만 호출한다. 개인 `Wallet` 또는 별도 임시 저장 진입점은 만들지 않는다.

- [ ] **Step 6: ViewModel 진행 상태 구현**

```csharp
public event Action<float> OnProgressChanged;
public float Progress { get; private set; }

public void ShowProgress(string text, float progress)
{
    InteractionText = text;
    Progress = UnityEngine.Mathf.Clamp01(progress);
    OnProgressChanged?.Invoke(Progress);
    IsVisible = true;
}

public void HideProgress()
{
    Progress = 0f;
    OnProgressChanged?.Invoke(Progress);
    Hide();
}
```

- [ ] **Step 7: InteractionUI 진행 바 바인딩 구현**

`UnityEngine.UI.Image m_progressFill` 직렬화 필드를 추가하고 `OnProgressChanged`를 구독한다.

```csharp
private void UpdateProgress(float progress)
{
    if (m_progressFill != null)
    {
        m_progressFill.fillAmount = Mathf.Clamp01(progress);
        m_progressFill.gameObject.SetActive(progress > 0f);
    }
}
```

구독과 해제를 `BindEvents`/`UnbindEvents`에 대칭으로 넣는다.

- [ ] **Step 8: Task 7 Step 5~7로 계속 진행**

이 시점에는 커밋하지 않는다. Task 7의 공용 재화 연결과 개인 Wallet 쓰기 제거까지 마친 뒤 관련 테스트를 함께 실행한다.

---

### Task 7: Task 6 공용 스테이지 재화와 원자적 저장 트랜잭션

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemData.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

- [ ] **Step 1: 실패하는 공용 재화 테스트 작성**

`GameManagerRoundIntegrationPlayModeTests`의 실제 `GameScene`/서버 `GameManager` fixture에 다음 단언을 추가한다.

1. 게임 시작 직후 `StageCurrency == 0`이다.
2. 씬의 `TemporaryHighValueLoot` 중 유효한 `ItemPickup` 하나를 찾고 로컬 플레이어 `PlayerInventory`와 함께 `TryStoreLoot`를 호출하면 `SellPrice * Amount`만큼 공용 재화가 증가하고 가방 용량이 증가한다.
3. 같은 `ItemPickup` 참조로 재호출하면 false이고 공용 재화와 가방 스냅샷이 변하지 않는다.
4. `StageCurrency = int.MaxValue`로 설정한 뒤 다른 전리품 저장을 시도하면 false이며 전리품, 가방, 재화가 모두 보존된다.
5. `StartGame`을 새 라운드 초기화 경계에서 다시 호출하면 `StageCurrency == 0`이다.

전리품 검색은 `Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)` 결과에서 `ItemData.CanStoreInBag && !(ItemData is EmojiCardData)` 조건으로 선택한다. 결과가 없으면 테스트를 건너뛰지 말고 `Assert.Fail`로 씬 계약 위반을 보고한다.

- [ ] **Step 2: 테스트 실패 확인**

```text
PlayMode filters:
- GW_Devpirot.Tests.InventoryLogicPrecisionTest
- GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: StageCurrency/TryStoreLoot 부재로 FAIL
```

- [ ] **Step 3: GameManager에 공용 재화 상태 추가**

```csharp
[Networked, OnChangedRender(nameof(OnStageCurrencyChanged))]
public int StageCurrency { get; set; }

public event Action<int> StageCurrencyChanged;

public void OnStageCurrencyChanged()
{
    StageCurrencyChanged?.Invoke(StageCurrency);
}
```

`StartGame`에서 서버가 `StageCurrency = 0`으로 초기화한다.

- [ ] **Step 4: 서버 원자 트랜잭션 구현**

```csharp
public bool TryStoreLoot(PlayerInventory inventory, ItemPickup pickup)
{
    if (!Runner.IsServer || inventory == null || pickup == null
        || pickup.Object == null || !pickup.Object.IsValid)
    {
        return false;
    }

    ItemData itemData = pickup.ItemData;
    if (itemData == null || itemData is EmojiCardData || !itemData.CanStoreInBag)
    {
        return false;
    }

    if (!inventory.Internal_TryCreateBagStoragePlan(itemData, pickup.Amount, out BagStoragePlan plan))
    {
        return false;
    }

    long finalCurrency = (long)StageCurrency + plan.CurrencyDelta;
    if (finalCurrency < 0L || finalCurrency > int.MaxValue)
    {
        return false;
    }

    NetworkObject pickupObject = pickup.Object;
    if (!inventory.Internal_TryCommitBagStorage(plan))
    {
        return false;
    }

    StageCurrency = (int)finalCurrency;
    Runner.Despawn(pickupObject);
    return true;
}
```

Fusion 서버 틱은 순차 실행되므로 커밋 직전 `BagStoragePlan.Before`와 `NetworkObject.IsValid` 재검증이 동시 요청을 차단한다.

- [ ] **Step 5: PlayerInteractionController를 공용 진입점에 연결**

`[Inject] public GameManager GameManagerInjected { get; set; }`를 추가한다. 1.5초 완료 시 `GameManagerInjected.TryStoreLoot(m_inventory, pickup)`을 호출하고 성공한 경우에만 held ID와 UI 진행 상태를 해제한다.

- [ ] **Step 6: 개인 Wallet 쓰기 제거**

`PlayerInventory.Internal_TryStoreInBag`의 Wallet 계산과 변경을 제거하고, 새 트랜잭션 외 호출을 모두 없앤 뒤 메서드를 삭제한다. `Wallet`, `WalletChangedEvent`, `OnWalletChanged`는 Task 8에서 소비자와 함께 제거하므로 이 Task에서는 `[Obsolete]` 호환 상태로 두어도 되지만 새 코드가 참조해서는 안 된다.

`ItemData.m_sellPrice` Tooltip은 “가방 저장 성공 시 공용 스테이지 재화에 더해지는 개당 가격”으로 수정한다.

- [ ] **Step 7: 테스트 재실행 및 커밋**

```text
PlayMode:
- GW_Devpirot.Tests.InventoryLogicPrecisionTest
- GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: PASS
```

```bash
git add Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/04_Items/ItemData.cs Assets/_Game/Scripts/06_UI/InGame/InteractionViewModel.cs Assets/_Game/Scripts/06_UI/InGame/InteractionUI.cs Assets/_Game/Tests/EditMode/UI/InteractionViewModelTests.cs Assets/_Game/Tests/EditMode/UI/InteractionViewModelTests.cs.meta Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs
git commit -m "기능: 전리품 유지 저장과 공용 재화 전환"
```

---

### Task 8: HUD·세션·멀티플레이 관측을 공용 재화로 이관

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/PlayerSessionDTO.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/SessionContextService.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`
- Modify: `Assets/_Game/Tests/EditMode/SessionContextServiceTest.cs`
- Modify: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs`

- [ ] **Step 1: 실패하는 HUD와 관측 테스트 작성**

```csharp
[Test]
public void SharedCurrencyFormat_UsesDollarAndInteger()
{
    Assert.AreEqual("$1250", InGameHUDViewModel.FormatStageCurrency(1250));
}
```

멀티플레이 관측 DTO 테스트는 `Wallet` 대신 `StageCurrency` 불일치를 보고하도록 변경한다.

- [ ] **Step 2: InGameHUDViewModel 소비자 변경**

`m_inventory.Wallet` 폴링을 삭제하고 기존 생성자에서 받은 `GameManager`의 `StageCurrency`를 사용한다.

```csharp
public static string FormatStageCurrency(int currency)
{
    return $"${currency}";
}

private void UpdateStageCurrencyState()
{
    if (m_gameManager == null || m_gameManager.StageCurrency == m_lastStageCurrency)
    {
        return;
    }

    m_lastStageCurrency = m_gameManager.StageCurrency;
    OnWalletChanged?.Invoke(FormatStageCurrency(m_lastStageCurrency));
}
```

기존 View 이벤트 이름 `OnWalletChanged`는 View 호환을 위해 유지할 수 있지만 내부 필드와 주석은 StageCurrency로 바꾼다.

- [ ] **Step 3: 개인 Wallet 모델 제거**

다음을 삭제한다.

```text
PlayerInventory.Wallet
PlayerInventory.WalletChangedEvent
PlayerInventory.OnWalletChanged
PlayerSessionDTO.Wallet
SessionContextService.SetLocalWallet
```

`StageEndBagClearer`의 Wallet 보존 주석도 공용 재화는 `GameManager`가 소유한다는 설명으로 교체한다.

- [ ] **Step 4: 자동화 DTO와 coordinator 변경**

`MultiplayerInteractionObservationDTO.Wallet`을 `StageCurrency`로 이름 변경한다. 관측은 로컬 `PlayerInventory`가 아니라 authoritative `GameManager.StageCurrency`에서 읽는다. Host와 Client 예상값은 같은 값이어야 한다.

- [ ] **Step 5: 전체 참조 제거 확인**

```bash
rg -n '\bWallet\b|SetLocalWallet|LocalSession\.Wallet' Assets/_Game/Scripts Assets/_Game/Tests
```

Expected: 레거시 마이그레이션 설명을 제외하고 런타임/테스트 참조 0건.

- [ ] **Step 6: 테스트 실행**

```text
EditMode:
- GW_Devpirot.Tests.SessionContextServiceTest
- GW_Devpirot.Tests.MultiplayerInteractionObservationTests
PlayMode:
- GW_Devpirot.Tests.InventoryLogicPrecisionTest
Expected: PASS
```

- [ ] **Step 7: 선택 커밋**

```bash
git add Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Scripts/00_Systems/PlayerSessionDTO.cs Assets/_Game/Scripts/00_Systems/SessionContextService.cs Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs Assets/_Game/Tests/EditMode/SessionContextServiceTest.cs Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs
git commit -m "리팩터링: HUD와 관측을 공용 재화 기준으로 이관"
```

---

### Task 9: 프리팹·GameScene 직렬화와 최종 검증

**Files:**
- Modify: `Assets/_Game/Prefabs/Player.prefab`
- Modify: `Assets/_Game/Prefabs/Players/Player_Cat.prefab`
- Modify: `Assets/_Game/Prefabs/Players/Player_Dog.prefab`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Modify: `Assets/_Game/Tests/EditMode/PlayerCharacterPrefabContractTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/PlayerSpawnerCharacterPrefabTests.cs`

- [ ] **Step 1: Unity MCP 대상 확인**

```text
Resource: mcpforunity://instances
Required projectRoot: /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot
```

다른 프로젝트가 활성 인스턴스면 정확한 `Name@hash`로 `set_active_instance`한 뒤 진행한다.

- [ ] **Step 2: 컴파일 후 직렬화 필드 반영**

Unity Editor에서 세 플레이어 프리팹의 다음 값을 저장한다.

```text
PlayerInventory.m_inventorySize = 6
PlayerInteractionController.m_emojiAutoPickupRadius = 1.5
PlayerInteractionController.m_bagStoreHoldDurationSeconds = 1.5
```

기존 `m_holdPoint`, 레이어, 카메라, 애니메이션 참조는 변경하지 않는다.

- [ ] **Step 3: InteractionPanel_text에 진행 바 추가**

`GameScene/InteractionPanel_text` 하위에 `BagProgressFill` Image를 생성한다.

```text
Image.type = Filled
Image.fillMethod = Horizontal
Image.fillOrigin = Left
Image.fillAmount = 0
raycastTarget = false
```

`InteractionUI.m_progressFill`에 해당 Image를 연결한다. 기존 TMP 텍스트 위치와 CanvasGroup은 유지한다.

- [ ] **Step 4: GameManager 직렬화 확인**

```text
GameObject: [-GameManager-]
m_startingEmojiLoadout: Assets/_Game/Data/Items/EmojiStartingLoadout.asset
```

`StageCurrency`는 Fusion `[Networked]` 상태이므로 씬 YAML 직렬화 값으로 검사하지 않는다. 서버 `StartGame` 직후 0인지는 PlayMode 테스트로만 검증한다.

- [ ] **Step 5: 프리팹 계약 테스트 추가 또는 갱신**

세 프리팹 모두 `m_inventorySize == 6`, 자동 획득 반경 1.5, 가방 유지 시간 1.5인지 `SerializedObject`로 검증한다. Cat/Dog 프리팹에 필드가 빠진 경우 기본값에 의존하지 말고 저장된 직렬화 값을 요구한다.

- [ ] **Step 6: Unity 컴파일과 Console 확인**

Unity MCP로 AssetDatabase refresh를 실행하고 컴파일 종료까지 기다린 뒤 Console의 Error만 조회한다.

```text
Expected: compile errors 0
```

- [ ] **Step 7: 관련 EditMode 전체 실행**

```text
Filters:
- GW_Devpirot.Tests.HotbarItemPolicyTests
- GW_Devpirot.Tests.EmojiStartingLoadoutTests
- GW_Devpirot.Tests.EmojiStageCapacityRulesTests
- GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
- GW_Devpirot.Tests.BagStorageRulesTests
- GW_Devpirot.Tests.InteractionViewModelTests
- GW_Devpirot.Tests.MultiplayerInteractionObservationTests
- GW_Devpirot.Tests.PlayerCharacterPrefabContractTests
- GW_Devpirot.Tests.PlayerSpawnerCharacterPrefabTests
Expected: all PASS
```

- [ ] **Step 8: 관련 PlayMode 실행**

```text
Filters:
- GW_Devpirot.Tests.InventoryLogicPrecisionTest
- GW_Devpirot.Tests.GameManagerRoundIntegrationPlayModeTests
Expected: all PASS
```

- [ ] **Step 9: Host/Client 자동화 시나리오 실행**

다음을 실제 두 Runner에서 확인한다.

```text
Host loot store → both HUD StageCurrency equal
Client loot store → both HUD StageCurrency equal
same loot simultaneous request → one credit
emoji proximity on Host and Client → only approaching player's hotbar changes
bag hold release before 1.5 sec → no mutation
```

단일 PlayMode fixture는 별도 프로세스 멀티플레이 증거로 보고하지 않는다.

- [ ] **Step 10: 하네스 실행**

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
```

Expected: errors 0. 경고가 있으면 이번 변경과 관련된 항목을 분리해 기록한다.

- [ ] **Step 11: 최종 선택 커밋**

```bash
git add Assets/_Game/Prefabs/Player.prefab Assets/_Game/Prefabs/Players/Player_Cat.prefab Assets/_Game/Prefabs/Players/Player_Dog.prefab Assets/_Game/Scenes/GameScene.unity Assets/_Game/Tests/EditMode/PlayerCharacterPrefabContractTests.cs Assets/_Game/Tests/EditMode/PlayerSpawnerCharacterPrefabTests.cs
git commit -m "기능: 아이템 획득 규칙 직렬화와 검증 완료"
```

- [ ] **Step 12: 실제 커밋 범위 확인**

```bash
git status --short
git log --oneline -9
git show --name-status HEAD
```

기존 사용자 변경이 커밋에 섞이지 않았는지 확인한다.

---

## 구현 완료 보고 형식

타 에이전트는 완료 시 다음을 구분해 보고한다.

1. 구현된 규칙
2. 수정한 런타임·에셋·씬 파일
3. Inspector에 새로 연결한 필드
4. 실행한 EditMode/PlayMode 테스트와 실제 통과 수
5. Unity 컴파일 및 Console Error 수
6. 별도 Host/Client 검증 여부
7. 실행하지 않은 Player Build와 수동 시각 검증
8. 남은 기존 작업 트리 변경
