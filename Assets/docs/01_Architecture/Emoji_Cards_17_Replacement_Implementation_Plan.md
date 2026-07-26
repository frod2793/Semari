# Emoji Cards 17 Replacement Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `emoji_cards_17_assets`의 PNG 17개를 정식 Sprite와 새 `EmojiCardData` 17종으로 등록하고, 기존 14종의 모든 소비자 참조를 새 데이터로 안전하게 교체한다.

**Architecture:** 런타임 C#은 변경하지 않고 Unity `6000.3.19f1` Editor의 직렬화 경로만 사용한다. 먼저 실패하는 EditMode 계약으로 importer·데이터·데이터베이스·로드아웃·프리팹·씬·기존 GUID 제거 조건을 고정한 뒤, 새 데이터를 생성하고 모든 소비자를 전환한 후 마지막에 기존 데이터를 삭제한다. 최신 `origin/dev`에서 분리한 복구 워크트리를 사용하며 씬의 의미 변경은 승인된 13개 이름과 `m_itemData`에 한정한다.

**Tech Stack:** Unity 6000.3.19f1, Unity Editor/MCP, C#, NUnit EditMode Test Framework, `AssetDatabase`, `TextureImporter`, `SerializedObject`, `EditorSceneManager`, Git worktree

---

## 실행 전 고정 조건

- 구현 기준 설계는 `Assets/docs/01_Architecture/Emoji_Cards_17_Replacement_Design.md`이다.
- 최종 제품 변경 허용 범위는 다음뿐이다.
  - `Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta` 17개
  - `Assets/_Game/Data/Items/EmojiCards`의 기존 14개 `.asset/.meta` 삭제
  - 같은 폴더의 새 17개 `.asset/.meta` 생성
  - `Assets/_Game/Data/Items/EmojiStartingLoadout.asset`
  - `Assets/_Game/Data/Items/ItemDatabase.asset`
  - `Assets/_Game/Prefabs/world_card.prefab`
  - `Assets/_Game/Scenes/GameScene.unity`
  - `Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs`와 `.meta`
  - `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs`
  - `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`
- 런타임 C#, 다른 씬·프리팹, 조명, 미니맵, UI, `Packages`, `ProjectSettings`, 서드파티와 관련 없는 dirty 파일은 수정하지 않는다.
- `.asset`, `.prefab`, `.unity`, `.meta`를 텍스트 편집기로 직접 수정하지 않는다. PNG importer, 데이터 생성·삭제, 참조 변경과 씬 저장은 대상 Unity Editor에서 수행한다.
- 기존 PNG 17개의 GUID는 importer 변경 전후 동일해야 한다.
- 기존 14개 카드의 GUID는 삭제 직전까지 보존한다. 참조 감사 결과가 0이 아니면 삭제하지 않는다.
- 구현 완료를 선언하기 전 focused EditMode, 정확한 워크트리의 컴파일과 Console, `git diff --check`, 씬 의미 diff를 새로 확인한다.

## 파일 책임

| 파일 | 책임 |
|---|---|
| `Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs` | 17 PNG importer, 새 데이터 표, 공용 참조·밸런스, DB, 프리팹, 씬 13개 매핑, 기존 GUID 0개를 검증 |
| `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs` | 시작 카드 `Good(207)`, `Check(202)`, `Right(214)`와 수량 5를 검증 |
| `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs` | GameScene과 시작 로드아웃 합집합이 정확히 8종이며 용량 정책을 통과하는지 검증 |
| `Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta` | Sprite/Single/입력 알파/Alpha Transparency/ReadWrite off/Mipmap off importer 상태 |
| `Assets/_Game/Data/Items/EmojiCards/Emoji_200_Bad.asset` ~ `Emoji_216_Watch.asset` | ID·이름·Sprite·공용 참조·밸런스를 보유하는 새 카드 데이터 |
| `Assets/_Game/Data/Items/ItemDatabase.asset` | 비이모지 데이터는 보존하고 새 이모지 17종을 ID 순으로 등록 |
| `Assets/_Game/Data/Items/EmojiStartingLoadout.asset` | `Good`, `Check`, `Right`를 각 5장 지급 |
| `Assets/_Game/Prefabs/world_card.prefab` | 기본 `ItemPickup.m_itemData`를 새 `Bad(200)`로 지정 |
| `Assets/_Game/Scenes/GameScene.unity` | 기존 13개 픽업의 Transform·부모·SortKey·수량을 유지하며 승인된 이름·카드만 교체 |

### Task 1: 최신 `origin/dev` 기반 복구 워크트리와 Unity MCP 게이트 확정

**Files:**
- Preserve: 현재 설계 워크트리 전체
- Create by Git only: 별도 구현 워크트리와 `codex/emoji-cards-17-replacement-implementation` 브랜치

- [ ] **Step 1: 현재 상태와 원격 drift를 기록한다**

Run:

```bash
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot fetch origin
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement status --short --branch
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement rev-list --left-right --count HEAD...origin/dev
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement diff --name-status origin/dev...HEAD
```

Expected: 설계 문서 커밋만 branch-ahead로 식별되고, 기존 dirty 파일은 이름과 상태가 기록된다. `origin/dev`가 앞섰다면 그 커밋 수를 이후 복구 기준으로 사용한다.

- [ ] **Step 2: 설계 브랜치의 복구 참조를 만들고 최신 `origin/dev`에서 새 구현 워크트리를 만든다**

Run:

```bash
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot branch codex/backup-emoji-cards-17-design codex/emoji-cards-17-replacement
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot worktree add -b codex/emoji-cards-17-replacement-implementation /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement-implementation origin/dev
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement-implementation cherry-pick 15129c65 codex/emoji-cards-17-replacement
```

Expected: 새 구현 브랜치는 최신 `origin/dev`를 부모로 가지며 설계 문서와 이 구현 계획 문서 커밋만 추가된다. 기존 브랜치에 강제 rebase, reset, force-push를 수행하지 않는다. 두 문서 중 하나가 최신 `origin/dev`에 이미 포함되었다면 해당 커밋은 cherry-pick 대상에서 제외하고 빈 커밋을 만들지 않는다.

- [ ] **Step 3: 전용 Unity 6000.3.19f1 Editor를 물리 경로로 실행한다**

Run:

```bash
sed -n '1,20p' /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement-implementation/ProjectSettings/ProjectVersion.txt
```

Expected: `m_EditorVersion: 6000.3.19f1`. 이 버전의 Editor를 물리 경로 `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement-implementation`로 연다. 다른 checkout의 Editor를 증거로 사용하지 않는다.

- [ ] **Step 4: Unity MCP 인스턴스를 정확히 고정한다**

MCP 순서:

1. `mcpforunity://custom-tools`
2. `mcpforunity://instances`
3. 여러 인스턴스가 있으면 대상의 정확한 `Name@hash`로 `set_active_instance`
4. `mcpforunity://project/info`
5. `mcpforunity://editor/state`

Expected:

```text
projectRoot=/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/emoji-cards-17-replacement-implementation
unityVersion=6000.3.19f1
ready_for_tools=true
```

세 값 중 하나라도 다르면 구현을 시작하지 않는다. 정상 endpoint는 유지하고 실제 bind/port 충돌이 있을 때만 대상 Editor의 loopback port를 분리하며, 임시 변경값은 종료 전 원복한다.

- [ ] **Step 5: 구현 전 기준 파일과 dirty 상태를 저장한다**

Run:

```bash
git status --short > /tmp/emoji-cards-17-baseline-status.txt
git diff -- Assets/_Game/Scenes/GameScene.unity > /tmp/emoji-cards-17-baseline-scene.diff
find Assets/_Game/Art_2D/emoji_cards_17_assets -maxdepth 1 -name '*.png' -print | sort
```

Expected: PNG가 정확히 17개이고 구현 워크트리는 설계 문서 외 제품 변경이 없다. 예상하지 않은 dirty 파일은 보존 목록에 추가하며 수정·stage하지 않는다.

### Task 2: 교체 계약 테스트를 RED로 고정

**Files:**
- Create: `Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs`
- Create: `Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs.meta`
- Modify: `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`

- [ ] **Step 1: 새 통합 계약 fixture의 카드 표와 importer 테스트를 작성한다**

`EmojiCards17ReplacementContractTests`에 다음 불변 표를 둔다.

```csharp
private const string CardRoot = "Assets/_Game/Data/Items/EmojiCards";
private const string PngRoot = "Assets/_Game/Art_2D/emoji_cards_17_assets";
private const string DatabasePath = "Assets/_Game/Data/Items/ItemDatabase.asset";
private const string WorldCardPath = "Assets/_Game/Prefabs/world_card.prefab";
private const string GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

private static readonly CardContract[] Contracts =
{
    new(200, "Bad", "bad.png", 8, 45, 225),
    new(201, "Bell", "bell.png", 4, 60, 300),
    new(202, "Check", "check.png", 7, 85, 425),
    new(203, "ColorBlue", "color-blue.png", 10, 1, 10),
    new(204, "ColorRed", "color-red.png", 10, 1, 10),
    new(205, "ColorYellow", "color-yellow.png", 10, 1, 10),
    new(206, "Downward", "downward.png", 7, 70, 350),
    new(207, "Good", "good.png", 8, 40, 200),
    new(208, "Hmm", "hmm.png", 6, 50, 250),
    new(209, "Num1", "num_1.png", 10, 1, 10),
    new(210, "Num2", "num_2.png", 10, 1, 10),
    new(211, "Num3", "num_3.png", 10, 1, 10),
    new(212, "Num4", "num_4.png", 10, 1, 10),
    new(213, "Police", "police.png", 10, 1, 10),
    new(214, "Right", "right.png", 7, 80, 400),
    new(215, "Upward", "upward.png", 7, 65, 325),
    new(216, "Watch", "watch.png", 4, 55, 275),
};
```

테스트 이름과 검증 내용:

```csharp
[Test] public void SourcePngImporters_MatchSpriteContract()
// AssetDatabase.FindAssets("t:Texture2D", new[] { PngRoot })가 17개인지 확인.
// 각 TextureImporter에서 textureType == Sprite, spriteImportMode == Single,
// alphaSource == FromInput, alphaIsTransparency == true,
// isReadable == false, mipmapEnabled == false인지 확인.

[Test] public void EmojiCardAssets_MatchApprovedSeventeenCardContract()
// 각 Emoji_<ID>_<Name>.asset을 로드하고 ID/ItemName/MaxStack(9),
// Weight/BagCapacityCost/SellPrice/MaxRecoveryCount(5)를 표와 비교.
// Icon과 DecalSprite가 동일 객체이며 AssetDatabase.GetAssetPath가 해당 PNG인지 확인.
// WorldPrefab, EquipPrefab, ProjectilePrefab, CardMeshMaterial, DecalPrefab가 모두 non-null이고
// 17개 카드 사이에서 동일한 공용 객체인지 확인.

[Test] public void ItemDatabase_ContainsExactlyNewSeventeenEmojiCardsInIdOrder()
// ItemDatabaseEditorSynchronizer.ReadDatabaseItems() 중 EmojiCardData만 추출하고
// ID가 Enumerable.Range(200, 17)과 일치하며 비이모지 ItemData의 기존 참조가 유지되는지 확인.

[Test] public void WorldCardPrefab_DefaultsToNewBadCard()
// PrefabUtility.LoadPrefabContents(WorldCardPath), ItemPickup의 SerializedObject
// m_itemData가 Emoji_200_Bad.asset인지 확인하고 finally에서 UnloadPrefabContents.
```

- [ ] **Step 2: 씬 매핑과 전체 `SceneManagerSetup` 복원 테스트를 작성한다**

같은 fixture에 다음 표를 둔다.

```csharp
private static readonly ScenePickupContract[] SceneContracts =
{
    new("EmojiCard_Bell_01", 201),
    new("EmojiCard_Bell_02", 201),
    new("EmojiCard_Bell_03", 201),
    new("EmojiCard_Num1_01", 209),
    new("EmojiCard_Num2_01", 210),
    new("EmojiCard_Num3_01", 211),
    new("EmojiCard_Right_01", 214),
    new("EmojiCard_Right_02", 214),
    new("EmojiCard_Right_03", 214),
    new("EmojiCard_Check_01", 202),
    new("EmojiCard_Check_02", 202),
    new("EmojiCard_Check_03", 202),
    new("EmojiCard_Hmm_01", 208),
};
```

테스트는 전체 setup을 반드시 복원한다.

```csharp
[Test]
public void GameScene_ContainsExactThirteenApprovedEmojiPickupMappings()
{
    SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
    try
    {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        ItemPickup[] pickups = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<ItemPickup>(true))
            .Where(pickup => pickup.ItemData is EmojiCardData)
            .ToArray();

        Assert.AreEqual(13, pickups.Length);
        CollectionAssert.AreEquivalent(
            SceneContracts.Select(value => $"{value.Name}:{value.Id}"),
            pickups.Select(value => $"{value.gameObject.name}:{value.ItemData.ID}"));
    }
    finally
    {
        EditorSceneManager.RestoreSceneManagerSetup(setup);
    }
}
```

이 테스트에 각 인스턴스의 기존 `Transform` local position/rotation/scale, 부모 경로, `SortKey`를 구현 전 캡처한 승인 스냅샷 상수로 비교하는 assertion을 추가한다. 이름과 `m_itemData` 외 직렬화 값이 바뀌면 실패해야 한다.

- [ ] **Step 3: 기존 GUID 잔존 검사를 작성한다**

```csharp
[Test]
public void ProjectOwnedConsumers_ContainNoLegacyEmojiCardGuidReferences()
// 구현 전 14개 .asset.meta에서 추출해 테스트 상수로 고정한 legacy GUID 배열을 사용.
// Assets/_Game 아래의 .asset/.prefab/.unity 텍스트 파일을 검사하되,
// 삭제 대상 자체와 테스트 소스의 GUID 상수는 제외.
// 각 GUID의 소비자 참조가 0개인지 보고한다.
```

GUID 문자열은 구현 시작 시 실제 14개 `.meta`에서 읽은 값만 사용한다. 임의 GUID를 만들지 않는다. 검사 대상은 프로젝트 소유 직렬화 소비자로 제한하고 `Library`, `Logs`, 서드파티는 포함하지 않는다.

- [ ] **Step 4: 시작 로드아웃 테스트를 새 계약으로 변경한다**

`EmojiStartingLoadoutTests.EmojiStartingLoadoutAsset_ExistsAndIsValid`의 ID assertion을 다음과 같이 바꾼다.

```csharp
Assert.AreEqual(207, loadout.Card1.ID);
Assert.AreEqual("Good", loadout.Card1.ItemName);
Assert.AreEqual(202, loadout.Card2.ID);
Assert.AreEqual("Check", loadout.Card2.ItemName);
Assert.AreEqual(214, loadout.Card3.ID);
Assert.AreEqual("Right", loadout.Card3.ItemName);
Assert.AreEqual(5, loadout.Card1Count);
Assert.AreEqual(5, loadout.Card2Count);
Assert.AreEqual(5, loadout.Card3Count);
```

- [ ] **Step 5: 용량 테스트에 정확한 8종 계약을 추가한다**

`EmojiStageCapacityValidatorTests`에 다음 테스트를 추가한다.

```csharp
[Test]
public void GameScene_StartingAndStaticEmojiUnion_ContainsExactlyEightKinds()
// EditorSceneManager.GetSceneManagerSetup()/RestoreSceneManagerSetup()으로 전체 setup 보존.
// EmojiStartingLoadoutData의 3개 ID와 GameScene ItemPickup의 EmojiCardData ID를 HashSet<int>에 합침.
// CollectionAssert.AreEquivalent(new[] { 201, 202, 207, 208, 209, 210, 211, 214 }, ids).
// EmojiStageCapacityValidator.ValidateScene(scene, loadout).IsValid == true 확인.
```

- [ ] **Step 6: focused fixture를 실행해 올바른 RED를 확인한다**

MCP `execute_tests`에서 EditMode와 다음 fixture를 실행한다.

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests
GW_Devpirot.Tests.EmojiStartingLoadoutTests
GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
```

Expected: 컴파일은 성공하고 신규 교체 계약은 기존 importer, 누락된 `Emoji_200_Bad.asset` 형식, 기존 로드아웃 ID, 기존 씬 이름 때문에 FAIL한다. 구문 오류나 fixture 미발견은 올바른 RED가 아니므로 테스트를 수정하고 다시 실행한다.

- [ ] **Step 7: 테스트 계약만 allowlist로 커밋한다**

Run:

```bash
git add -- Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs Assets/_Game/Tests/EditMode/Items/EmojiCards17ReplacementContractTests.cs.meta Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs
git diff --cached --check
git diff --cached --name-only
git commit -m "테스트: 이모지 카드 17종 교체 계약 추가"
```

Expected: 출력 파일이 위 4개 경로와 신규 `.meta`뿐이고 RED 실행 증거가 기록된다.

### Task 3: 17 PNG importer를 Sprite 계약으로 전환

**Files:**
- Modify: `Assets/_Game/Art_2D/emoji_cards_17_assets/bad.png.meta`
- Modify: 같은 폴더의 `bell.png`, `check.png`, `color-blue.png`, `color-red.png`, `color-yellow.png`, `downward.png`, `good.png`, `hmm.png`, `num_1.png`, `num_2.png`, `num_3.png`, `num_4.png`, `police.png`, `right.png`, `upward.png`, `watch.png`에 대응하는 `.meta`

- [ ] **Step 1: 변경 전 PNG GUID를 기록한다**

Run:

```bash
for file in Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta; do
  printf '%s ' "$file"
  sed -n 's/^guid: //p' "$file"
done | sort > /tmp/emoji-cards-17-png-guids-before.txt
```

Expected: 서로 다른 17개 GUID가 한 줄씩 기록된다.

- [ ] **Step 2: Unity Editor의 Texture Import Settings에서 17개를 일괄 변경한다**

대상 17개 Texture를 Project 창에서 선택하고 Inspector에서 다음 값만 Apply한다.

```text
Texture Type = Sprite (2D and UI)
Sprite Mode = Single
Alpha Source = Input Texture Alpha
Alpha Is Transparency = On
Read/Write = Off
Generate Mip Maps = Off
```

Expected: 원본 PNG 바이트는 바뀌지 않고 `.png.meta` 17개만 importer 변경으로 dirty가 된다. Unity MCP `manage_asset`/커스텀 importer 도구가 `mcpforunity://custom-tools`에 실제 노출되어 동일 설정을 지원하면 그 도구를 사용해도 되지만, 지원되지 않는 인자를 추측하지 않는다.

- [ ] **Step 3: importer focused test와 GUID 보존을 확인한다**

MCP `execute_tests`:

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests.SourcePngImporters_MatchSpriteContract
```

Run:

```bash
for file in Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta; do
  printf '%s ' "$file"
  sed -n 's/^guid: //p' "$file"
done | sort > /tmp/emoji-cards-17-png-guids-after.txt
diff -u /tmp/emoji-cards-17-png-guids-before.txt /tmp/emoji-cards-17-png-guids-after.txt
```

Expected: test PASS, `diff` 출력 없음.

- [ ] **Step 4: importer 변경만 커밋한다**

Run:

```bash
git add -- Assets/_Game/Art_2D/emoji_cards_17_assets/*.png.meta
git diff --cached --check
git diff --cached --name-only
git commit -m "설정: 이모지 카드 17종 Sprite 임포터 적용"
```

Expected: 정확히 17개 `.png.meta`만 커밋된다.

### Task 4: 새 `EmojiCardData` 17종 생성

**Files:**
- Create: `Assets/_Game/Data/Items/EmojiCards/Emoji_200_Bad.asset` ~ `Emoji_216_Watch.asset`
- Create: 위 17개에 대응하는 `.asset.meta`

- [ ] **Step 1: 기존 9종의 공용 참조와 밸런스를 Unity Inspector에서 기록한다**

기존 `Bad`, `Bell`, `Confirm`, `Downward`, `Good`, `Hmm`, `Right`, `Upward`, `Watch`를 열어 `m_worldItemPrefab`, `m_equipPrefab`, `m_projectilePrefab`, `m_cardMeshMaterial`, `m_decalPrefab`, `m_weight`, `m_bagCapacityCost`, `m_sellPrice`를 확인한다.

Expected: 설계 표의 9개 승계 값과 일치하며 공용 오브젝트 참조가 모두 같은지 확인된다. 불일치하면 임의로 선택하지 않고 설계와 실제 상태 차이를 보고하고 구현을 중단한다.

- [ ] **Step 2: Unity Editor에서 17개 ScriptableObject를 생성하고 표대로 입력한다**

Project 창의 `Create > GW_Devpirot > Emoji Card Data`를 사용해 다음 파일을 만든다.

```text
Emoji_200_Bad.asset              Emoji_209_Num1.asset
Emoji_201_Bell.asset             Emoji_210_Num2.asset
Emoji_202_Check.asset            Emoji_211_Num3.asset
Emoji_203_ColorBlue.asset        Emoji_212_Num4.asset
Emoji_204_ColorRed.asset         Emoji_213_Police.asset
Emoji_205_ColorYellow.asset      Emoji_214_Right.asset
Emoji_206_Downward.asset         Emoji_215_Upward.asset
Emoji_207_Good.asset             Emoji_216_Watch.asset
Emoji_208_Hmm.asset
```

각 자산에 Task 2의 `Contracts` 표대로 `m_id`, `m_itemName`, `m_weight`, `m_bagCapacityCost`, `m_sellPrice`를 입력한다. 공통값은 `m_maxStack=9`, `m_maxRecoveryCount=5`, `m_canStoreInBag=false`로 두고, `m_icon`과 `m_decalSprite`에는 같은 행의 PNG Sprite를 할당한다. `m_worldItemPrefab`과 `m_equipPrefab`은 기존 공용 `world_card`, 나머지 세 공용 참조도 기존 카드와 동일하게 할당한다.

Expected: Unity가 각 `.asset`과 `.meta`를 한 쌍으로 생성하며 기존 `Emoji_00_*`~`Emoji_13_*`는 아직 남아 있다.

- [ ] **Step 3: 17개 데이터 계약 테스트를 GREEN으로 만든다**

MCP `execute_tests`:

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests.EmojiCardAssets_MatchApprovedSeventeenCardContract
```

Expected: PASS. 실패 시 테스트를 완화하지 않고 잘못된 자산 필드만 Unity Inspector에서 고친다.

- [ ] **Step 4: 신규 `.asset/.meta` 쌍만 커밋한다**

Run:

```bash
git status --short Assets/_Game/Data/Items/EmojiCards
git add -- Assets/_Game/Data/Items/EmojiCards/Emoji_2*.asset Assets/_Game/Data/Items/EmojiCards/Emoji_2*.asset.meta
git diff --cached --check
git diff --cached --name-only
git commit -m "데이터: 이모지 카드 17종 등록"
```

Expected: 신규 17개 `.asset`과 17개 `.meta`만 커밋되고 기존 14종 삭제는 포함되지 않는다.

### Task 5: 데이터베이스·로드아웃·공용 프리팹 소비자 전환

**Files:**
- Modify: `Assets/_Game/Data/Items/ItemDatabase.asset`
- Modify: `Assets/_Game/Data/Items/EmojiStartingLoadout.asset`
- Modify: `Assets/_Game/Prefabs/world_card.prefab`

- [ ] **Step 1: Unity Editor에서 `ItemDatabase.asset`을 전환한다**

`m_allItemData`에서 기존 이모지 14종만 제거하고 새 17종을 ID `200~216` 순으로 추가한다. 이모지가 아닌 `ItemData`의 참조와 상대 순서는 유지한다. 프로젝트의 `ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase()`를 실행할 경우 최종 목록이 같은 계약을 만족하는지 Inspector에서 다시 확인한다.

Expected: 신규 17종이 한 번씩 존재하고 ID 중복이 없으며 비이모지 데이터는 사라지지 않는다.

- [ ] **Step 2: Unity Editor에서 시작 로드아웃을 전환한다**

```text
m_card1 = Emoji_207_Good,  m_card1Count = 5
m_card2 = Emoji_202_Check, m_card2Count = 5
m_card3 = Emoji_214_Right, m_card3Count = 5
```

Expected: `EmojiStartingLoadoutData.ValidateLoadout(out error)`가 true인 세 distinct ID이다.

- [ ] **Step 3: Prefab Mode에서 `world_card.prefab` 기본값만 전환한다**

루트/자식의 `ItemPickup`에서 `m_itemData = Emoji_200_Bad`로 바꾸고 저장한다.

Expected: 프리팹 구조, Transform, 컴포넌트 순서와 다른 직렬화 필드는 바뀌지 않는다.

- [ ] **Step 4: 소비자 focused 테스트를 실행한다**

MCP `execute_tests`:

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests.ItemDatabase_ContainsExactlyNewSeventeenEmojiCardsInIdOrder
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests.WorldCardPrefab_DefaultsToNewBadCard
GW_Devpirot.Tests.EmojiStartingLoadoutTests
```

Expected: 전부 PASS.

- [ ] **Step 5: 세 소비자만 allowlist 커밋한다**

Run:

```bash
git add -- Assets/_Game/Data/Items/ItemDatabase.asset Assets/_Game/Data/Items/EmojiStartingLoadout.asset Assets/_Game/Prefabs/world_card.prefab
git diff --cached --check
git diff --cached --name-only
git commit -m "설정: 이모지 카드 데이터 소비자 전환"
```

Expected: 정확히 세 파일만 커밋된다.

### Task 6: `GameScene` 13개 정적 픽업을 승인 매핑으로 전환

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: 대상 씬을 열기 전에 기준 의미 정보를 캡처한다**

Unity Editor에서 `GameScene`의 기존 13개 이모지 `ItemPickup` 각각에 대해 오브젝트 이름, hierarchy 경로, local position/rotation/scale, `SortKey`, 프리팹 source를 기록한다. Task 2의 씬 테스트 snapshot 상수가 이 기록과 일치해야 한다.

Expected: 기존 수량은 13이며 `Exclamation×3`, `Question×3`, `Left×3`, `Confirm×3`, `Hmm×1`이다. 다르면 설계 기준이 stale하므로 씬을 저장하지 않는다.

- [ ] **Step 2: Unity Editor에서 이름과 `m_itemData`만 변경한다**

정확한 매핑:

```text
EmojiCard_Exclamation_01 -> EmojiCard_Bell_01  / Bell(201)
EmojiCard_Exclamation_02 -> EmojiCard_Bell_02  / Bell(201)
EmojiCard_Exclamation_03 -> EmojiCard_Bell_03  / Bell(201)
EmojiCard_Question_01    -> EmojiCard_Num1_01  / Num1(209)
EmojiCard_Question_02    -> EmojiCard_Num2_01  / Num2(210)
EmojiCard_Question_03    -> EmojiCard_Num3_01  / Num3(211)
EmojiCard_Left_01        -> EmojiCard_Right_01 / Right(214)
EmojiCard_Left_02        -> EmojiCard_Right_02 / Right(214)
EmojiCard_Left_03        -> EmojiCard_Right_03 / Right(214)
EmojiCard_Confirm_01     -> EmojiCard_Check_01 / Check(202)
EmojiCard_Confirm_02     -> EmojiCard_Check_02 / Check(202)
EmojiCard_Confirm_03     -> EmojiCard_Check_03 / Check(202)
world_card (2)           -> EmojiCard_Hmm_01   / Hmm(208)
```

Expected: Transform, 부모, 수량, SortKey와 prefab source는 그대로이고 이름과 `ItemPickup.m_itemData`만 바뀐다.

- [ ] **Step 3: 씬 focused 계약과 8종 용량을 실행한다**

MCP `execute_tests`:

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests.GameScene_ContainsExactThirteenApprovedEmojiPickupMappings
GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
```

Expected: 13개 매핑 PASS, 활성 ID 합집합이 정확히 `{201,202,207,208,209,210,211,214}`로 8종이며 `EmojiStageCapacityValidator` PASS.

- [ ] **Step 4: 씬 의미 diff guard를 수행한다**

Run:

```bash
git diff --stat -- Assets/_Game/Scenes/GameScene.unity
git diff -- Assets/_Game/Scenes/GameScene.unity
git diff --check -- Assets/_Game/Scenes/GameScene.unity
```

Expected: 승인된 13개 이름과 `m_itemData` override만 의미 변경이다. `Transform`, hierarchy, SortKey, 수량, 미니맵, UI, 조명, `HighValueLoot`, 다른 prefab instance 또는 대규모 fileID/reserialization 변경은 0개이다. 대규모 재직렬화가 발생하면 씬 변경만 폐기하고 최신 `origin/dev` 씬을 복구 워크트리에 다시 가져온 뒤 Unity Editor에서 이 Task만 재적용한다.

- [ ] **Step 5: 씬만 커밋한다**

Run:

```bash
git add -- Assets/_Game/Scenes/GameScene.unity
git diff --cached --check
git diff --cached --name-only
git commit -m "설정: 게임 씬 이모지 카드 13개 교체"
```

Expected: `GameScene.unity` 한 파일만 커밋된다.

### Task 7: 기존 14종 GUID 참조 제거 확인 후 데이터 삭제

**Files:**
- Delete: `Assets/_Game/Data/Items/EmojiCards/Emoji_00_Exclamation.asset` 및 `.meta`
- Delete: `Emoji_01_Question`, `Emoji_02_ExcQue`, `Emoji_03_QueExc`, `Emoji_04_Good`, `Emoji_05_Bad`, `Emoji_06_Hmm`, `Emoji_07_Watch`, `Emoji_08_Bell`, `Emoji_09_Upward`, `Emoji_10_Downward`, `Emoji_11_Left`, `Emoji_12_Right`, `Emoji_13_Confirm`의 `.asset/.meta`

- [ ] **Step 1: 삭제 전 기존 GUID 참조 감사를 실행한다**

Run:

```bash
for file in Assets/_Game/Data/Items/EmojiCards/Emoji_0*.asset.meta Assets/_Game/Data/Items/EmojiCards/Emoji_1*.asset.meta; do
  guid=$(sed -n 's/^guid: //p' "$file")
  printf '%s %s\n' "$guid" "$file"
  rg -l --glob '*.asset' --glob '*.prefab' --glob '*.unity' "$guid" Assets/_Game || true
done
```

Expected: 각 GUID 다음에 삭제 대상 카드 자신의 경로 외 소비자 파일이 출력되지 않는다. 하나라도 `ItemDatabase`, 로드아웃, 프리팹, 씬 또는 다른 프로젝트 소유 소비자에서 발견되면 삭제를 중단하고 해당 참조를 새 카드로 전환한다.

- [ ] **Step 2: Unity Editor Project 창에서 기존 14종을 삭제한다**

`Emoji_00_Exclamation`부터 `Emoji_13_Confirm`까지 선택해 Delete한다. Finder나 `rm`을 사용하지 않는다.

Expected: Unity가 14개의 `.asset`과 대응 `.meta`를 함께 삭제하고 새 `Emoji_200_*`~`Emoji_216_*`는 유지한다.

- [ ] **Step 3: 전체 교체 fixture를 GREEN으로 확인한다**

MCP `execute_tests`:

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests
GW_Devpirot.Tests.EmojiStartingLoadoutTests
GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
```

Expected: importer/data/db/loadout/prefab/scene/capacity/legacy GUID/scene setup restore 계약이 모두 PASS.

- [ ] **Step 4: 삭제만 allowlist 커밋한다**

Run:

```bash
git add -u -- Assets/_Game/Data/Items/EmojiCards
git diff --cached --check
git diff --cached --name-status
git commit -m "정리: 기존 이모지 카드 14종 제거"
```

Expected: 기존 14개 `.asset`과 14개 `.meta` 삭제만 커밋된다. 신규 파일이나 다른 dirty 파일이 섞이지 않는다.

### Task 8: 정확한 Unity 검증과 최종 diff 감사

**Files:**
- Verify only: 구현 허용 파일 전체

- [ ] **Step 1: exact MCP identity와 import/compile 완료를 다시 확인한다**

MCP 순서:

1. `mcpforunity://instances`
2. 정확한 구현 `Name@hash`로 `set_active_instance`
3. `mcpforunity://project/info`
4. `mcpforunity://editor/state`

Expected: exact physical `projectRoot`, Unity `6000.3.19f1`, `ready_for_tools=true`, `isCompiling=false`.

- [ ] **Step 2: focused EditMode를 새로 실행하고 결과 증거를 읽는다**

MCP `execute_tests`에서 다음 세 fixture를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.EmojiCards17ReplacementContractTests
GW_Devpirot.Tests.EmojiStartingLoadoutTests
GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
```

Expected: 실패 0, 모든 선택 테스트 PASS. 결과 XML을 사용할 경우 `<test-run failed="0">`를 확인하고 로그에서 `Test run completed`를 확인한다. Editor 종료 코드만으로 성공을 주장하지 않는다.

- [ ] **Step 3: Console을 정리한 뒤 재컴파일 결과를 확인한다**

MCP로 Console을 clear하고 `refresh`/재임포트를 실행한 뒤 `editor/state`에서 compile 종료를 기다리고 `read_console`의 Error를 조회한다.

Expected: 현재 구현 워크트리에서 새로 발생한 compile error와 Console Error가 0개이다.

- [ ] **Step 4: 파일 범위와 직렬화 쌍을 감사한다**

Run:

```bash
git status --short
git diff origin/dev...HEAD --name-status
git diff origin/dev...HEAD --check
find Assets/_Game/Data/Items/EmojiCards -maxdepth 1 \( -name 'Emoji_2*.asset' -o -name 'Emoji_2*.asset.meta' \) | sort
git diff origin/dev...HEAD --stat -- Assets/_Game/Scenes/GameScene.unity
```

Expected:

- 새 데이터는 `.asset` 17개와 `.meta` 17개가 정확히 쌍을 이룬다.
- 기존 14종의 `.asset/.meta`는 없다.
- PNG 17개는 `.meta`만 변경되고 PNG 원본은 변경되지 않는다.
- 허용 목록 밖의 변경이 0개다.
- 기존 baseline dirty 파일은 내용과 상태가 그대로다.
- `git diff --check`가 출력 없이 종료 코드 0이다.

- [ ] **Step 5: 씬을 독립적으로 의미 검수한다**

`origin/dev` 대비 `GameScene.unity` diff와 Unity hierarchy를 함께 확인한다.

Expected: 이름 13개와 해당 `m_itemData`만 바뀌었고 Transform·부모·SortKey·수량·미니맵·UI·조명·기타 오브젝트 변경은 없다. 씬 파일의 대규모 재직렬화가 없어야 한다.

- [ ] **Step 6: 독립 정적 리뷰를 수행한다**

리뷰어는 설계 1~12절을 체크리스트로 대조하고 다음을 보고한다.

```text
요구사항 누락:
허용 범위 밖 변경:
직렬화/GUID 위험:
씬 의미 변경:
테스트 격리(SceneManagerSetup):
검증 증거:
남은 not_run:
```

Expected: P1/P2 지적이 0개일 때만 PR 준비로 진행한다. 지적이 있으면 같은 구현 작업자가 최소 수정하고 Task 8 전체를 다시 실행한다.

- [ ] **Step 7: PR preflight를 수행한다**

Run:

```bash
git log --oneline --decorate origin/dev..HEAD
git diff --name-status origin/dev...HEAD
git diff --check origin/dev...HEAD
git status --short --branch
```

Expected: 의도한 소규모 커밋들만 있고 미커밋 제품 변경이 없으며 관련 없는 dirty 파일은 stage되지 않았다. PR 본문에는 17종 표, 시작 로드아웃, 씬 13개/활성 8종, focused 테스트 수와 Console 결과, 씬 의미 diff, 아래 `not_run`을 명시한다.

## 검증 경계

이번 구현 계획에서 승인된 검증은 다음이다.

- focused EditMode:
  - `GW_Devpirot.Tests.EmojiCards17ReplacementContractTests`
  - `GW_Devpirot.Tests.EmojiStartingLoadoutTests`
  - `GW_Devpirot.Tests.EmojiStageCapacityValidatorTests`
- exact Unity `6000.3.19f1` MCP 워크트리의 import/compile 완료 확인
- 같은 Editor의 Console Error 0 확인
- `git diff --check`
- 파일 allowlist, GUID, `.asset/.meta` 쌍과 GameScene 의미 diff 정적 검수

다음은 별도 요청 전까지 `not_run`이다.

- PlayMode
- 전체 EditMode
- 멀티프로세스 네트워크
- 실제 시각 비교
- Player Build
- 외부 CI

focused EditMode와 Console 결과는 위 `not_run` 항목을 대체하지 않는다.

## 완료 기준

- PNG 17개의 기존 GUID가 보존되고 importer 계약이 전부 맞는다.
- 새 `EmojiCardData`가 정확히 17개, ID `200~216` 연속이며 표의 이름·Sprite·공용 참조·밸런스와 일치한다.
- `ItemDatabase`는 새 이모지 17종만 포함하고 비이모지 항목을 보존한다.
- 시작 로드아웃은 `Good(207)`, `Check(202)`, `Right(214)` 각 5장이다.
- `world_card.prefab` 기본 데이터는 새 `Bad(200)`이다.
- GameScene의 13개 픽업은 승인된 이름·카드 매핑이며 기존 Transform·부모·SortKey·수량을 유지한다.
- 시작 로드아웃과 씬 정적 배치의 합집합은 정확히 8종이고 용량 검증을 통과한다.
- 프로젝트 소유 소비자에서 기존 14개 카드 GUID 참조가 0개이며 기존 `.asset/.meta`가 삭제된다.
- focused EditMode 실패 0, 대상 Editor 컴파일 오류 0, Console Error 0, `git diff --check` 통과 증거가 있다.
- 허용 목록 밖 변경과 관련 없는 dirty 파일 stage가 0개다.
