# Emoji Cards 17 Replacement Improvement Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 현재 부분 구현에서 발견된 P1 순서·삭제·GUID 감사·경로·씬 검증 문제를 수정하고, 이미 정상 생성된 17종 데이터와 importer 변경을 보존한 채 모든 소비자 전환과 기존 14종 제거를 안전하게 완결한다.

**Architecture:** 일회성 Unity Editor 도구는 새 카드 생성 이후의 작업을 `모든 소비자 전환 → 저장 → 실제 legacy GUID 참조 0 감사 → 기존 에셋 삭제` 순서로 실행한다. 계약 테스트는 삭제 후에도 유지되는 실제 GUID 상수와 프로젝트 루트 기준 절대 경로를 사용하며, GameScene의 모든 `EmojiCardData` 픽업을 먼저 13개로 확정한 후 exact set을 비교한다. Unity 직렬화 변경은 exact-match Unity `6000.3.19f1` MCP Editor에서만 수행하고 일회성 도구는 최종 결과에서 제거한다.

**Tech Stack:** Unity 6000.3.19f1, Unity Editor/MCP, C#, NUnit EditMode Test Framework, `AssetDatabase`, `SerializedObject`, `EditorSceneManager`, Git

---

## 현재 기준과 승인 경계

- 작업 루트: `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement-implementation`
- 기준 설계: `Assets/docs/01_Architecture/Emoji_Cards_17_Replacement_Design.md`
- 기존 계획: `Assets/docs/01_Architecture/Emoji_Cards_17_Replacement_Implementation_Plan.md`
- 현재 보존 대상:
  - `Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta` 17개의 importer 변경
  - `Assets/_Game/Data/Items/EmojiCards/Emoji_200_Bad.asset`부터 `Emoji_216_Watch.asset`까지 새 데이터와 `.meta` 34개
  - 작성 중인 이모지 계약 테스트 변경
- 현재 미완료 대상:
  - `ItemDatabase.asset`
  - `EmojiStartingLoadout.asset`
  - `world_card.prefab`
  - `GameScene.unity`
  - 기존 `Emoji_00_*`부터 `Emoji_13_*`까지 14종 삭제
- 관련 없는 dirty 파일인 `.DS_Store`, `.vscode/settings.json`, 삭제된 unitypackage `.meta`, `.slnx` 등은 수정·복구·stage하지 않는다.
- 이번 문서 작성은 구현 승인이 아니다. 사용자가 이 개선 계획을 명시적으로 승인하기 전에는 코드·테스트·에셋·프리팹·씬을 추가로 수정하거나 Unity 테스트를 실행하지 않는다.
- 현재 검증 상태:
  - EditMode 테스트: `not_run`
  - PlayMode: `not_run`
  - 전체 EditMode: `not_run`
  - 컴파일/Console: `not_run`
  - 멀티프로세스 네트워크, 시각 검수, Player Build, 외부 CI: `not_run`

## P1 해결 불변식

1. `ItemDatabase`, 시작 로드아웃, 공용 프리팹, GameScene을 포함한 모든 소비자가 먼저 새 카드로 전환되어야 한다.
2. 전환한 직렬화 파일을 저장한 후 실제 기존 GUID 14개가 프로젝트 소유 소비자에서 0개인지 검사한다.
3. 감사 결과가 0일 때만 기존 14개 `.asset`을 `AssetDatabase.DeleteAsset(assetPath)`로 삭제한다.
4. `.asset` 삭제가 대응 `.meta`도 처리하므로 `.meta`에 별도 `AssetDatabase.DeleteAsset`을 호출하지 않는다.
5. 감사 테스트는 삭제 후 `AssetDatabase.AssetPathToGUID`에 의존하지 않고 실제 GUID 상수를 사용한다.
6. GameScene 테스트는 승인 이름으로 먼저 필터링하지 않는다. 모든 `ItemPickup` 중 `ItemData is EmojiCardData`인 항목을 수집해 총 13개와 exact name/ID set을 검증한다.
7. 일회성 도구에서 `EditorApplication.Exit`을 제거하고, 전환 완료 후 도구 `.cs/.meta` 자체를 최종 변경에서 제거한다.

### Task 1: 사용자 승인과 exact Unity MCP 게이트

**Files:**
- Verify only: `ProjectSettings/ProjectVersion.txt`
- Preserve: 현재 dirty 파일 전체

- [ ] **Step 1: 사용자에게 개선 계획 전체 승인을 받는다**

Expected: “이 계획대로 구현”에 대한 명시적 승인이 있다. 승인 전에는 다음 Task로 진행하지 않는다.

- [ ] **Step 2: 승인 직후 현재 부분 구현 기준선을 기록한다**

Run:

```bash
git status --short > /tmp/emoji-cards-17-improvement-baseline-status.txt
git diff -- Assets/_Game/Art_2D/emoji_cards_17_assets > /tmp/emoji-cards-17-importer-before.diff
find Assets/_Game/Data/Items/EmojiCards -maxdepth 1 \( -name 'Emoji_2*.asset' -o -name 'Emoji_2*.asset.meta' \) -print | sort > /tmp/emoji-cards-17-new-assets-before.txt
sed -n '1,20p' ProjectSettings/ProjectVersion.txt
```

Expected: Unity 버전은 `6000.3.19f1`, 새 카드 `.asset/.meta`는 각각 17개이고 importer 17개 변경이 보존되어 있다. 관련 없는 dirty 상태도 기준 파일에 기록된다.

- [ ] **Step 3: Unity MCP 인스턴스를 정확히 고정한다**

MCP 순서:

1. `mcpforunity://custom-tools`
2. `mcpforunity://instances`
3. 정확한 대상 `Name@hash`로 `set_active_instance`
4. `mcpforunity://project/info`
5. `mcpforunity://editor/state`

Expected:

```text
projectRoot=/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement-implementation
unityVersion=6000.3.19f1
ready_for_tools=true
```

하나라도 다르면 구현을 중단한다. 목록의 첫 인스턴스, 다른 checkout, batchmode 또는 port 번호만으로 대상을 추정하지 않는다.

### Task 2: 계약 테스트의 GUID·경로·씬 검증 P1 수정

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs`

- [ ] **Step 1: 실제 legacy GUID 14개를 삭제 후에도 유지되는 상수로 고정한다**

현재 `.meta`에서 확인된 다음 값만 사용한다.

```csharp
private static readonly string[] LegacyEmojiCardGuids =
{
    "cd04193a242dd493aadde6c3d185c148", // Emoji_00_Exclamation
    "19dbe892b944c442faa143ad06f38b2a", // Emoji_01_Question
    "9c9788373b0df46268cab35daf33806d", // Emoji_02_ExcQue
    "b9b55ceb420a3460986c7165122b7f65", // Emoji_03_QueExc
    "512eb4cfbf23849d5a43de886477c2c5", // Emoji_04_Good
    "b7eaea0483f494d63a229d7748734cb4", // Emoji_05_Bad
    "2826df93252704dcfa3e0218c3c3df07", // Emoji_06_Hmm
    "0105a6e203a7945408ea98e49ae94250", // Emoji_07_Watch
    "c79fc5d02e5194e8ba7cdde729e4ea4d", // Emoji_08_Bell
    "3fe36f785124c4b8380873f4aee1e830", // Emoji_09_Upward
    "5616392fff9f5444fa9baff925b0a249", // Emoji_10_Downward
    "e7d2b84c3cb644a1d88e0da2fa5f37d0", // Emoji_11_Left
    "17046006801294b83a2aeca7981f7fe5", // Emoji_12_Right
    "3a8256f8ef6249c4b2dda7c8e59ba54f", // Emoji_13_Confirm
};
```

`ProjectOwnedConsumers_ContainNoLegacyEmojiCardGuidReferences`에서 `AssetDatabase.AssetPathToGUID`로 GUID를 동적으로 만들던 코드를 제거한다. 배열 길이가 14이고 distinct count도 14인지 먼저 assert한다.

- [ ] **Step 2: `Application.dataPath` 기준 절대 경로 조합을 고친다**

잘못된 코드:

```csharp
Path.Combine(Application.dataPath, "..", path[7..])
```

교체 코드:

```csharp
private static string ToAbsoluteProjectAssetPath(string assetPath)
{
    const string assetsPrefix = "Assets/";
    Assert.That(assetPath, Does.StartWith(assetsPrefix));
    return Path.GetFullPath(
        Path.Combine(Application.dataPath, assetPath.Substring(assetsPrefix.Length)));
}
```

소비자 파일 읽기는 다음처럼 호출한다.

```csharp
string text = File.ReadAllText(ToAbsoluteProjectAssetPath(path));
```

Expected: `Assets/_Game/...`가 `<physical projectRoot>/Assets/_Game/...`로 해석되며 `<physical projectRoot>/_Game/...`로 잘못 빠지지 않는다.

- [ ] **Step 3: legacy GUID 감사 대상을 고정한다**

```csharp
string[] candidatePaths = AssetDatabase.GetAllAssetPaths()
    .Where(path => path.StartsWith("Assets/_Game/", System.StringComparison.Ordinal))
    .Where(path => path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".unity", System.StringComparison.OrdinalIgnoreCase))
    .ToArray();
```

삭제된 기존 자산 경로는 더 이상 존재하지 않으므로 동적 제외가 필요 없다. 테스트 소스는 확장자가 `.cs`라 후보에 포함되지 않는다. 각 GUID마다 참조 파일 배열이 비었는지 assert하고 발견된 전체 경로를 실패 메시지에 출력한다.

- [ ] **Step 4: 씬 테스트가 모든 이모지 픽업을 먼저 수집하도록 수정한다**

잘못된 선필터:

```csharp
SceneContracts.Any(contract => contract.SceneName == pickup.gameObject.name)
```

교체 수집:

```csharp
ItemPickup[] emojiPickups = scene.GetRootGameObjects()
    .SelectMany(root => root.GetComponentsInChildren<ItemPickup>(true))
    .Where(pickup => pickup != null && pickup.ItemData is EmojiCardData)
    .ToArray();

Assert.AreEqual(13, emojiPickups.Length,
    $"GameScene의 EmojiCardData 픽업은 정확히 13개여야 합니다: " +
    string.Join(", ", emojiPickups.Select(pickup => pickup.gameObject.name)));

string[] actual = emojiPickups
    .Select(pickup => $"{pickup.gameObject.name}:{((EmojiCardData)pickup.ItemData).ID}")
    .OrderBy(value => value, System.StringComparer.Ordinal)
    .ToArray();
string[] expected = SceneContracts
    .Select(contract => $"{contract.SceneName}:{contract.Id}")
    .OrderBy(value => value, System.StringComparer.Ordinal)
    .ToArray();

CollectionAssert.AreEqual(expected, actual);
```

`EditorSceneManager.GetSceneManagerSetup()`과 `RestoreSceneManagerSetup(setup)`의 `try/finally`는 유지한다. 이 구조는 승인되지 않은 이름의 추가 이모지 픽업도 총수 또는 exact set 불일치로 탐지한다.

- [ ] **Step 5: 테스트 수정은 승인된 구현 단계에서만 확인한다**

계획상 실행 명세:

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests
```

Expected after all consumer work: legacy GUID 0, 씬 총 13개와 exact set PASS. 현재 사용자 요청은 계획 작성이므로 이 테스트는 지금 실행하지 않으며 `not_run`으로 기록한다.

### Task 3: 일회성 BatchTools의 전환 순서와 종료 동작 수정

**Files:**
- Modify temporarily: `Assets/_Game/Scripts/Editor/Items/EmojiCards17ReplacementBatchTools.cs`
- Delete after use: `Assets/_Game/Scripts/Editor/Items/EmojiCards17ReplacementBatchTools.cs`
- Delete after use: `Assets/_Game/Scripts/Editor/Items/EmojiCards17ReplacementBatchTools.cs.meta`

- [ ] **Step 1: `EditorApplication.Exit` 호출을 모두 제거한다**

`ApplyReplacement()`의 성공 경로 `EditorApplication.Exit(0)`과 예외 경로 `EditorApplication.Exit(1)`을 삭제한다. 예외는 로그 후 다시 throw하고 Editor/MCP 세션은 살아 있어야 한다.

```csharp
public static void ApplyReplacement()
{
    try
    {
        // 승인된 순서의 작업
    }
    catch (Exception exception)
    {
        Debug.LogError($"Emoji Cards 17 replacement failed: {exception}");
        throw;
    }
}
```

- [ ] **Step 2: `UpdateDatabase`가 legacy 파일 존재 중에도 새 17종만 등록하도록 바꾼다**

`ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase()`는 삭제 전 legacy 에셋까지 다시 수집할 수 있으므로 이 단계에서 사용하지 않는다. `UpdateDatabase(IReadOnlyDictionary<int, EmojiCardData> cards)`는 현재 DB 목록의 비이모지 항목을 상대 순서대로 보존하고, 모든 기존 `EmojiCardData`를 제거한 뒤 `cards[200]`부터 `cards[216]`을 추가해 `m_allItemData`에 기록한다.

```csharp
private static void UpdateDatabase(IReadOnlyDictionary<int, EmojiCardData> cards)
{
    ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
    if (database == null)
    {
        throw new Exception($"ItemDatabase missing: {DatabasePath}");
    }

    List<ItemData> items = ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database)
        .Where(item => item != null && !(item is EmojiCardData))
        .ToList();
    items.AddRange(Enumerable.Range(200, 17).Select(id => cards[id]));

    var serializedDatabase = new SerializedObject(database);
    SerializedProperty allItems = serializedDatabase.FindProperty("m_allItemData");
    allItems.arraySize = items.Count;
    for (int index = 0; index < items.Count; index++)
    {
        allItems.GetArrayElementAtIndex(index).objectReferenceValue = items[index];
    }

    serializedDatabase.ApplyModifiedProperties();
    EditorUtility.SetDirty(database);
    AssetDatabase.SaveAssetIfDirty(database);
}
```

- [ ] **Step 3: 전체 작업 순서를 소비자 우선으로 고친다**

`ApplyReplacement()`의 핵심 순서를 정확히 다음으로 바꾼다.

```csharp
UpdateTextureImportSettings();
IReadOnlyDictionary<string, EmojiCardData> legacyMap = BuildLegacyReferenceMap();
var shared = ResolveSharedEmojiReferences(legacyMap.Values.ToArray());
IReadOnlyDictionary<int, EmojiCardData> cards = CreateOrUpdateNewCards(shared);

UpdateDatabase(cards);
UpdateStartingLoadout(cards[207], cards[202], cards[214]);
UpdateWorldCardPrefab(cards[200]);
UpdateSceneMappings(cards, SceneRenameAndRebind);

AssetDatabase.SaveAssets();
AssetDatabase.Refresh();
ValidateLegacyNoReferences(legacyMap);
DeleteLegacyAssets();
AssetDatabase.SaveAssets();
AssetDatabase.Refresh();
```

중요: `UpdateDatabase`가 `ValidateLegacyNoReferences`보다 앞이고 `DeleteLegacyAssets`는 감사 뒤이다. 현재의 `DeleteLegacyAssets → UpdateDatabase` 순서를 남기지 않는다.

- [ ] **Step 4: legacy 감사가 실제 직렬화 소비자를 검사하도록 유지한다**

`ValidateLegacyNoReferences`는 `legacyMap`의 실제 14개 GUID를 소비자 변경 저장 후 조회한다. 검사 대상은 `Assets/_Game`의 `.asset`, `.prefab`, `.unity`이며 기존 카드 자신과 테스트 소스만 제외한다. 참조 하나라도 발견되면 예외를 던져 삭제를 막는다.

Expected: DB, 로드아웃, `world_card`, GameScene 중 하나라도 legacy를 가리키면 `DeleteLegacyAssets`에 도달하지 않는다.

- [ ] **Step 5: `.asset`만 Unity API로 삭제한다**

```csharp
private static void DeleteLegacyAssets()
{
    foreach (string key in LegacyAssetNames)
    {
        string assetPath = $"{LegacyRoot}/{key}.asset";
        if (!AssetDatabase.DeleteAsset(assetPath))
        {
            throw new Exception($"Failed to delete legacy asset: {assetPath}");
        }
    }
}
```

`legacyMap` 인자는 필요 없으므로 제거한다. `.asset.meta` 경로에 대한 두 번째 삭제 루프는 완전히 제거한다. `AssetDatabase.DeleteAsset(assetPath)`가 `.asset`과 연결된 `.meta`를 함께 처리하게 둔다.

- [ ] **Step 6: 도구는 한 번 실행한 뒤 최종 변경에서 제거한다**

exact MCP로 메뉴 `GW_Devpirot/Automation/Apply Emoji Cards 17 Replacement`를 한 번만 실행한다. 성공 후 다음을 확인하고 Unity Editor Project 창 또는 `AssetDatabase.DeleteAsset`로 도구 `.cs`를 삭제한다.

```text
Assets/_Game/Scripts/Editor/Items/EmojiCards17ReplacementBatchTools.cs
Assets/_Game/Scripts/Editor/Items/EmojiCards17ReplacementBatchTools.cs.meta
```

Expected: 최종 Git diff에는 BatchTools가 존재하지 않는다. 도구 제거 후 동일 exact MCP Editor가 재컴파일을 끝낼 때까지 기다린다.

### Task 4: 모든 소비자 전환과 기존 14종 제거

**Files:**
- Preserve: `Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta` 17개
- Preserve: `Assets/_Game/Data/Items/EmojiCards/Emoji_200_Bad.asset` ~ `Emoji_216_Watch.asset`와 `.meta`
- Modify: `Assets/_Game/Data/Items/ItemDatabase.asset`
- Modify: `Assets/_Game/Data/Items/EmojiStartingLoadout.asset`
- Modify: `Assets/_Game/Prefabs/world_card.prefab`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Delete: 기존 `Emoji_00_*` ~ `Emoji_13_*` `.asset/.meta`

- [ ] **Step 1: 현재 새 데이터와 importer 변경이 보존됐는지 재확인한다**

Run:

```bash
find Assets/_Game/Data/Items/EmojiCards -maxdepth 1 \( -name 'Emoji_2*.asset' -o -name 'Emoji_2*.asset.meta' \) -print | sort
git diff --name-only -- Assets/_Game/Art_2D/emoji_cards_17_assets
```

Expected: 새 `.asset` 17개와 `.meta` 17개, PNG `.meta` 17개 변경이 그대로 있다. 재생성하거나 GUID를 바꾸지 않는다.

- [ ] **Step 2: 수정한 일회성 도구를 exact MCP Editor에서 한 번 실행한다**

Expected:

- DB의 이모지 항목은 ID `200~216` 새 17종뿐이다.
- 로드아웃은 `Good(207)`, `Check(202)`, `Right(214)` 각 5장이다.
- `world_card.prefab` 기본 `m_itemData`는 새 `Bad(200)`이다.
- GameScene 13개는 설계의 이름/ID 매핑으로 바뀐다.
- 저장된 모든 소비자의 legacy GUID 감사가 0이다.
- 감사 후 기존 14개 `.asset/.meta`가 삭제된다.
- Editor 프로세스는 종료되지 않는다.

- [ ] **Step 3: GameScene 의미 diff를 검사한다**

Run:

```bash
git diff --stat -- Assets/_Game/Scenes/GameScene.unity
git diff --check -- Assets/_Game/Scenes/GameScene.unity
git diff -- Assets/_Game/Scenes/GameScene.unity
```

Expected: 승인된 13개 이름과 `m_itemData`만 의미상 바뀐다. Transform, 부모, SortKey, 수량, 미니맵, UI, 조명, 다른 프리팹 instance 또는 대규모 reserialization 변경은 0이다. 위반하면 GameScene 변경만 원복하고 최신 기준 씬에서 exact MCP Editor로 매핑을 재적용한다.

- [ ] **Step 4: 일회성 도구를 제거하고 재컴파일 대기한다**

Expected: BatchTools `.cs/.meta`가 모두 없어지고 최종 제품 변경에 포함되지 않는다. 도구 삭제로 인한 컴파일 오류가 없어야 한다.

### Task 5: 승인된 구현 단계의 검증과 allowlist 준비

**Files:**
- Verify: 이모지 교체 허용 파일만

- [ ] **Step 1: focused EditMode 실행 명세**

사용자가 구현과 검증을 승인한 단계에서만 exact MCP `execute_tests`로 실행한다.

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests
GW_Devpirot.Tests.EmojiStartingLoadoutTests
GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
```

Expected: importer, 17 데이터, DB, 로드아웃, 프리팹, GameScene 전체 이모지 픽업 13개/exact set, 활성 8종, legacy GUID 0가 전부 PASS한다. 결과 XML의 실패 0과 `Test run completed`를 확인한다.

- [ ] **Step 2: exact MCP compile/Console 명세**

`mcpforunity://instances` → exact `Name@hash` → `project/info` → `editor/state`를 다시 확인하고 Console clear, refresh, compile 종료 후 `read_console` Error를 읽는다.

Expected: 대상 physical projectRoot, Unity `6000.3.19f1`, `ready_for_tools=true`, `isCompiling=false`, Console Error 0.

- [ ] **Step 3: legacy 삭제와 파일 쌍을 확인한다**

Run:

```bash
find Assets/_Game/Data/Items/EmojiCards -maxdepth 1 -name 'Emoji_*.asset' -print | sort
find Assets/_Game/Data/Items/EmojiCards -maxdepth 1 -name 'Emoji_*.asset.meta' -print | sort
rg -l 'cd04193a242dd493aadde6c3d185c148|19dbe892b944c442faa143ad06f38b2a|9c9788373b0df46268cab35daf33806d|b9b55ceb420a3460986c7165122b7f65|512eb4cfbf23849d5a43de886477c2c5|b7eaea0483f494d63a229d7748734cb4|2826df93252704dcfa3e0218c3c3df07|0105a6e203a7945408ea98e49ae94250|c79fc5d02e5194e8ba7cdde729e4ea4d|3fe36f785124c4b8380873f4aee1e830|5616392fff9f5444fa9baff925b0a249|e7d2b84c3cb644a1d88e0da2fa5f37d0|17046006801294b83a2aeca7981f7fe5|3a8256f8ef6249c4b2dda7c8e59ba54f' Assets/_Game --glob '*.asset' --glob '*.prefab' --glob '*.unity' || true
```

Expected: 새 `.asset/.meta`가 각각 17개이고 기존 14종 파일은 0개다. 마지막 `rg`는 출력이 없다.

- [ ] **Step 4: 관련 없는 dirty 보존과 최종 범위를 검사한다**

Run:

```bash
git status --short
git diff --check
git diff --name-status
```

Expected: baseline의 관련 없는 dirty 파일은 그대로다. 허용 제품 변경은 PNG importer 17개, 새 데이터 34개, 기존 데이터 28개 삭제, DB, 로드아웃, `world_card`, GameScene, 관련 테스트뿐이다. BatchTools `.cs/.meta`는 최종 diff에 없다.

- [ ] **Step 5: 명시적 allowlist만 stage한다**

Run:

```bash
git add -- Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta
git add -- Assets/_Game/Data/Items/EmojiCards
git add -- Assets/_Game/Data/Items/ItemDatabase.asset
git add -- Assets/_Game/Data/Items/EmojiStartingLoadout.asset
git add -- Assets/_Game/Prefabs/world_card.prefab
git add -- Assets/_Game/Scenes/GameScene.unity
git add -- Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs
git add -- Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs.meta
git add -- Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs
git add -- Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs
git diff --cached --check
git diff --cached --name-status
```

Expected: 관련 없는 dirty와 일회성 BatchTools가 stage되지 않는다. 커밋과 PR은 별도 사용자 지시가 있을 때만 수행한다.

## 검증 경계

현재 요청은 개선 계획 작성뿐이므로 이 문서의 Unity 테스트, MCP 컴파일/Console, 런타임 검증은 모두 `not_run`이다. 이번 계획 작성 단계에서 허용된 검사는 이 Markdown과 `.meta`의 `git diff --check`와 금지된 미완성 표현 검색뿐이다.

향후 사용자가 구현과 검증을 승인하면 Task 5의 focused EditMode, exact MCP compile/Console, GUID/파일 쌍, 씬 의미 diff, allowlist 검사를 실행한다. PlayMode, 전체 EditMode, 멀티프로세스 네트워크, 시각 검수, Player Build와 외부 CI는 별도 승인 전까지 계속 `not_run`이다.

## 완료 기준

- P1 순서가 `DB 포함 모든 소비자 전환 → 저장 → legacy GUID 감사 0 → 기존 에셋 삭제`로 고정된다.
- `.meta` 별도 삭제 루프와 모든 `EditorApplication.Exit` 호출이 제거된다.
- 계약 테스트가 실제 legacy GUID 14개 상수와 올바른 `Application.dataPath` 기반 경로를 사용한다.
- 씬 테스트가 모든 `EmojiCardData` 픽업 13개와 exact name/ID set을 검증한다.
- 현재 생성된 새 데이터 17종과 importer 17개 변경의 GUID와 내용이 보존된다.
- DB, 로드아웃, 공용 프리팹, GameScene이 새 데이터로 전환되고 기존 14종은 감사 후 삭제된다.
- 일회성 BatchTools는 최종 diff에서 제거된다.
- 관련 없는 dirty 파일은 변경·복구·stage되지 않는다.
- 승인된 향후 검증에서 focused EditMode 실패 0, exact MCP 컴파일 오류 0, Console Error 0, `git diff --check` 통과를 확인한다.
