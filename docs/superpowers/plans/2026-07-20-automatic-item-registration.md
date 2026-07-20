# 아이템 자동 등록 및 씬 검증 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 모든 `ItemData`를 중앙 데이터베이스에 자동 동기화하고, 씬에 배치된 획득 가능 `ItemPickup`의 데이터·아이콘·DB 등록 누락을 저장 전에 검출한다.

**Architecture:** Editor 전용 순수 동기화/검증 서비스를 만들고, 에셋 후처리기와 씬 저장 콜백은 해당 서비스에만 위임한다. 기존 런타임 `ItemDatabase.GetItem()` 경로는 유지하며, Inspector는 같은 검증 결과를 표시하는 얇은 UI로 제한한다.

**Tech Stack:** Unity 6.3 LTS, C#, UnityEditor `AssetDatabase`, `AssetPostprocessor`, `EditorSceneManager`, NUnit EditMode/PlayMode 테스트

---

## 파일 구조

- Create: `Assets/_Game/Scripts/Editor/Items/ItemDatabaseEditorSynchronizer.cs` — 검색 결과 검증, 결정적 정렬, DB 쓰기
- Create: `Assets/_Game/Scripts/Editor/Items/ItemAssetPostprocessor.cs` — 에셋 변경 및 프로젝트 로드 자동 동기화 진입점
- Create: `Assets/_Game/Scripts/Editor/Items/SceneItemPickupValidator.cs` — 열린 씬의 `ItemPickup` 계약 검사 및 저장 콜백
- Move: `Assets/_Game/Scripts/99_Editor/ItemPickupEditor.cs` → `Assets/_Game/Scripts/Editor/Items/ItemPickupEditor.cs` — Editor 어셈블리로 편입 후 DB 상태, 에셋 경로, 진단 및 복구 버튼 표시
- Modify: `Assets/_Game/Tests/EditMode/GW_Devpirot.EditMode.Tests.asmdef` — Editor 어셈블리 참조 추가
- Create: `Assets/_Game/Tests/EditMode/Items/ItemDatabaseEditorSynchronizerTests.cs` — 동기화 정책 단위 테스트
- Create: `Assets/_Game/Tests/EditMode/Items/SceneItemPickupValidatorTests.cs` — 씬 검사 정책 단위 테스트
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs` — 실제 `GameScene`과 아이템 DB 계약 검사
- Modify: `Assets/_Game/Data/Items/ItemDatabase.asset` — 최초 자동 동기화 결과 반영
- Modify only if validator identifies a real defect: `Assets/_Game/Scenes/GameScene.unity` — `ItemPickup` 데이터 참조 누락만 교정

### Task 1: 데이터베이스 동기화 핵심 서비스

**Files:**
- Create: `Assets/_Game/Scripts/Editor/Items/ItemDatabaseEditorSynchronizer.cs`
- Create: `Assets/_Game/Tests/EditMode/Items/ItemDatabaseEditorSynchronizerTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/GW_Devpirot.EditMode.Tests.asmdef`

- [ ] **Step 1: Editor 어셈블리를 테스트 어셈블리에 참조 추가**

`GW_Devpirot.EditMode.Tests.asmdef`의 `references`에 Editor 어셈블리 GUID를 추가한다.

```json
"GUID:94c4e0c3b1a5a4af2b90bb38a9c6ac9d"
```

- [ ] **Step 2: 동기화 정책의 실패 테스트 작성**

`ItemDatabaseEditorSynchronizerTests.cs`에 임시 `ItemData`와 DB를 생성하고 다음 세 동작을 검증한다.

```csharp
[Test]
public void BuildSynchronizedList_RemovesNullAndSortsByIdThenPath()
{
    ItemData high = CreateItem("High", 20);
    ItemData low = CreateItem("Low", 10);
    try
    {
        ItemDatabaseSyncResult result = ItemDatabaseEditorSynchronizer.BuildSynchronizedList(
            new[] { high, null, low },
            item => item == high ? "Assets/Z.asset" : "Assets/A.asset");

        Assert.IsTrue(result.IsValid);
        CollectionAssert.AreEqual(new[] { low, high }, result.Items);
    }
    finally
    {
        Object.DestroyImmediate(high);
        Object.DestroyImmediate(low);
    }
}

[Test]
public void BuildSynchronizedList_WithDuplicateId_ReturnsConflictWithoutItems()
{
    ItemData first = CreateItem("First", 7);
    ItemData second = CreateItem("Second", 7);
    try
    {
        ItemDatabaseSyncResult result = ItemDatabaseEditorSynchronizer.BuildSynchronizedList(
            new[] { first, second }, AssetDatabase.GetAssetPath);

        Assert.IsFalse(result.IsValid);
        Assert.IsEmpty(result.Items);
        Assert.That(result.Error, Does.Contain("ID 7"));
        Assert.That(result.Error, Does.Contain("First"));
        Assert.That(result.Error, Does.Contain("Second"));
    }
    finally
    {
        Object.DestroyImmediate(first);
        Object.DestroyImmediate(second);
    }
}
```

테스트 헬퍼 `CreateItem`은 `SerializedObject`로 `m_id`와 `m_itemName`을 지정한다.

- [ ] **Step 3: RED 확인**

Unity Test Runner에서 다음 필터를 EditMode로 실행한다.

```text
GW_Devpirot.Tests.ItemDatabaseEditorSynchronizerTests
```

Expected: `ItemDatabaseEditorSynchronizer` 형식이 없어 컴파일 또는 테스트 실패.

- [ ] **Step 4: 최소 동기화 서비스 구현**

`ItemDatabaseEditorSynchronizer.cs`에 다음 공개 계약을 구현한다.

```csharp
namespace GW_Devpirot.Editor.Items
{
    public sealed class ItemDatabaseSyncResult
    {
        public bool IsValid { get; }
        public IReadOnlyList<ItemData> Items { get; }
        public string Error { get; }

        public ItemDatabaseSyncResult(bool isValid, IReadOnlyList<ItemData> items, string error)
        {
            IsValid = isValid;
            Items = items;
            Error = error;
        }
    }

    public static class ItemDatabaseEditorSynchronizer
    {
        public const string DataRoot = "Assets/_Game/Data";
        public const string DatabasePath = "Assets/_Game/Data/Items/ItemDatabase.asset";

        public static ItemDatabaseSyncResult BuildSynchronizedList(
            IEnumerable<ItemData> source,
            System.Func<ItemData, string> pathResolver)
        {
            List<ItemData> items = source.Where(item => item != null).Distinct().ToList();
            IGrouping<int, ItemData> duplicate = items.GroupBy(item => item.ID)
                .FirstOrDefault(group => group.Count() > 1);
            if (duplicate != null)
            {
                string paths = string.Join(", ", duplicate.Select(item =>
                    $"{item.name} ({pathResolver(item)})"));
                return new ItemDatabaseSyncResult(false, System.Array.Empty<ItemData>(),
                    $"중복 아이템 ID {duplicate.Key}: {paths}");
            }

            items.Sort((left, right) =>
            {
                int idCompare = left.ID.CompareTo(right.ID);
                return idCompare != 0
                    ? idCompare
                    : string.CompareOrdinal(pathResolver(left), pathResolver(right));
            });
            return new ItemDatabaseSyncResult(true, items, string.Empty);
        }

        public static ItemDatabaseSyncResult SynchronizeProjectDatabase()
        {
            string[] guids = AssetDatabase.FindAssets("t:ItemData", new[] { DataRoot });
            List<ItemData> items = guids.Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ItemData>)
                .Where(item => item != null)
                .ToList();
            ItemDatabaseSyncResult result = BuildSynchronizedList(items, AssetDatabase.GetAssetPath);
            if (!result.IsValid)
            {
                Debug.LogError($"[아이템DB] {result.Error}");
                return result;
            }

            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
            if (database == null)
            {
                return new ItemDatabaseSyncResult(false, System.Array.Empty<ItemData>(),
                    $"ItemDatabase를 찾을 수 없습니다: {DatabasePath}");
            }

            SerializedObject serializedDatabase = new SerializedObject(database);
            SerializedProperty list = serializedDatabase.FindProperty("m_allItemData");
            bool changed = list.arraySize != result.Items.Count;
            if (!changed)
            {
                for (int index = 0; index < list.arraySize; index++)
                {
                    if (list.GetArrayElementAtIndex(index).objectReferenceValue != result.Items[index])
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
            {
                list.arraySize = result.Items.Count;
                for (int index = 0; index < result.Items.Count; index++)
                {
                    list.GetArrayElementAtIndex(index).objectReferenceValue = result.Items[index];
                }
                serializedDatabase.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }
            return result;
        }

        public static IReadOnlyList<ItemData> ReadDatabaseItems(ItemDatabase database)
        {
            if (database == null)
            {
                return System.Array.Empty<ItemData>();
            }

            SerializedObject serializedDatabase = new SerializedObject(database);
            SerializedProperty list = serializedDatabase.FindProperty("m_allItemData");
            List<ItemData> items = new List<ItemData>(list.arraySize);
            for (int index = 0; index < list.arraySize; index++)
            {
                ItemData item = list.GetArrayElementAtIndex(index).objectReferenceValue as ItemData;
                if (item != null)
                {
                    items.Add(item);
                }
            }
            return items;
        }
    }
}
```

`ReadDatabaseItems`가 직렬화된 순서를 유지하고 null을 제외하는 테스트도 같은 픽스처에 추가한다.

- [ ] **Step 5: GREEN 확인**

동일 EditMode 픽스처를 다시 실행한다.

Expected: 전체 PASS, 중복 ID 테스트에서 DB 쓰기가 발생하지 않음.

- [ ] **Step 6: Task 1 커밋**

```bash
git add Assets/_Game/Scripts/Editor/Items/ItemDatabaseEditorSynchronizer.cs Assets/_Game/Tests/EditMode/Items/ItemDatabaseEditorSynchronizerTests.cs Assets/_Game/Tests/EditMode/GW_Devpirot.EditMode.Tests.asmdef
git commit -m "기능: 아이템 데이터베이스 동기화 서비스 추가"
```

### Task 2: 에셋 변경 자동 실행과 재진입 방지

**Files:**
- Create: `Assets/_Game/Scripts/Editor/Items/ItemAssetPostprocessor.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/ItemDatabaseEditorSynchronizerTests.cs`

- [ ] **Step 1: 변경 경로 판별 실패 테스트 작성**

```csharp
[TestCase("Assets/_Game/Data/Misc/Cube.asset", true)]
[TestCase("Assets/_Game/Data/Items/EmojiCards/Emoji_04_Good.asset", true)]
[TestCase("Assets/_Game/Scenes/GameScene.unity", false)]
[TestCase("Assets/ThirdParty/Sample.asset", false)]
public void IsItemDataPath_ReturnsExpectedValue(string path, bool expected)
{
    Assert.AreEqual(expected, ItemAssetPostprocessor.IsDataPath(path));
}
```

- [ ] **Step 2: RED 확인**

Expected: `ItemAssetPostprocessor` 형식 누락으로 실패.

- [ ] **Step 3: 자동 실행 진입점 구현**

```csharp
[InitializeOnLoad]
public sealed class ItemAssetPostprocessor : AssetPostprocessor
{
    private static bool s_isScheduled;
    private static bool s_isSynchronizing;

    static ItemAssetPostprocessor()
    {
        ScheduleSynchronization();
    }

    public static bool IsDataPath(string path)
    {
        return !string.IsNullOrEmpty(path)
            && path.StartsWith(ItemDatabaseEditorSynchronizer.DataRoot + "/",
                System.StringComparison.Ordinal)
            && path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase);
    }

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (s_isSynchronizing)
        {
            return;
        }

        if (importedAssets.Concat(deletedAssets).Concat(movedAssets).Concat(movedFromAssetPaths)
            .Any(IsDataPath))
        {
            ScheduleSynchronization();
        }
    }

    [MenuItem("GW_Devpirot/Items/Synchronize Item Database")]
    public static void ScheduleSynchronization()
    {
        if (s_isScheduled)
        {
            return;
        }

        s_isScheduled = true;
        EditorApplication.delayCall += ExecuteSynchronization;
    }

    private static void ExecuteSynchronization()
    {
        s_isScheduled = false;
        if (s_isSynchronizing)
        {
            return;
        }

        try
        {
            s_isSynchronizing = true;
            ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase();
        }
        finally
        {
            s_isSynchronizing = false;
        }
    }
}
```

- [ ] **Step 4: GREEN 및 실제 에셋 동기화 확인**

테스트 실행 후 메뉴 `GW_Devpirot/Items/Synchronize Item Database`를 한 번 실행한다.

Expected: `ItemDatabase.asset`이 모든 `Assets/_Game/Data` 아이템을 ID 순으로 정확히 한 번 포함하고, 두 번째 실행에는 diff가 없음.

- [ ] **Step 5: Task 2 커밋**

```bash
git add Assets/_Game/Scripts/Editor/Items/ItemAssetPostprocessor.cs Assets/_Game/Tests/EditMode/Items/ItemDatabaseEditorSynchronizerTests.cs Assets/_Game/Data/Items/ItemDatabase.asset
git commit -m "기능: 아이템 데이터베이스 자동 동기화 추가"
```

### Task 3: 씬 `ItemPickup` 저장 전 검증

**Files:**
- Create: `Assets/_Game/Scripts/Editor/Items/SceneItemPickupValidator.cs`
- Create: `Assets/_Game/Tests/EditMode/Items/SceneItemPickupValidatorTests.cs`

- [ ] **Step 1: 씬 검사 실패 테스트 작성**

```csharp
[Test]
public void ValidatePickup_MissingData_ReturnsDataError()
{
    GameObject target = new GameObject("MissingDataPickup");
    try
    {
        ItemPickup pickup = target.AddComponent<ItemPickup>();
        ItemPickupValidationResult result = SceneItemPickupValidator.ValidatePickup(
            pickup, System.Array.Empty<ItemData>());
        Assert.IsFalse(result.IsValid);
        Assert.AreEqual(ItemPickupValidationError.MissingItemData, result.Error);
    }
    finally
    {
        Object.DestroyImmediate(target);
    }
}

[Test]
public void ValidatePickup_MissingIcon_ReturnsIconError()
{
    GameObject target = new GameObject("MissingIconPickup");
    ItemData data = CreateItem("NoIcon", 31);
    try
    {
        ItemPickup pickup = target.AddComponent<ItemPickup>();
        SetPickupData(pickup, data);
        ItemPickupValidationResult result = SceneItemPickupValidator.ValidatePickup(pickup, new[] { data });
        Assert.AreEqual(ItemPickupValidationError.MissingIcon, result.Error);
    }
    finally
    {
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(data);
    }
}
```

추가 테스트로 DB 미등록과 정상 상태를 각각 검증한다. `InteractableProp`만 있는 오브젝트는 `ValidateScene` 결과에 포함되지 않아야 한다.

- [ ] **Step 2: RED 확인**

Expected: 검사 형식 누락으로 실패.

- [ ] **Step 3: 검사 결과와 저장 콜백 구현**

```csharp
public enum ItemPickupValidationError
{
    None,
    MissingItemData,
    MissingIcon,
    MissingDatabaseEntry,
    ConflictingDatabaseEntry
}

public readonly struct ItemPickupValidationResult
{
    public ItemPickup Pickup { get; }
    public ItemPickupValidationError Error { get; }
    public bool IsValid => Error == ItemPickupValidationError.None;

    public ItemPickupValidationResult(ItemPickup pickup, ItemPickupValidationError error)
    {
        Pickup = pickup;
        Error = error;
    }
}

[InitializeOnLoad]
public static class SceneItemPickupValidator
{
    static SceneItemPickupValidator()
    {
        EditorSceneManager.sceneSaving -= OnSceneSaving;
        EditorSceneManager.sceneSaving += OnSceneSaving;
    }

    public static ItemPickupValidationResult ValidatePickup(
        ItemPickup pickup,
        IReadOnlyList<ItemData> databaseItems)
    {
        SerializedObject serializedPickup = new SerializedObject(pickup);
        ItemData data = serializedPickup.FindProperty("m_itemData").objectReferenceValue as ItemData;
        if (data == null)
        {
            return new ItemPickupValidationResult(pickup, ItemPickupValidationError.MissingItemData);
        }
        if (data.Icon == null)
        {
            return new ItemPickupValidationResult(pickup, ItemPickupValidationError.MissingIcon);
        }

        ItemData sameReference = databaseItems.FirstOrDefault(item => item == data);
        if (sameReference != null)
        {
            return new ItemPickupValidationResult(pickup, ItemPickupValidationError.None);
        }

        bool conflictingId = databaseItems.Any(item => item != null && item.ID == data.ID);
        return new ItemPickupValidationResult(pickup, conflictingId
            ? ItemPickupValidationError.ConflictingDatabaseEntry
            : ItemPickupValidationError.MissingDatabaseEntry);
    }
}
```

`OnSceneSaving(Scene scene, string path)`는 `scene.GetRootGameObjects()`에서 `GetComponentsInChildren<ItemPickup>(true)`만 수집한다. 별도 `BuildHierarchyPath(Transform)` 헬퍼가 부모를 순회해 계층 경로를 만들고, 각 오류에 씬 경로와 계층 경로를 포함해 `Debug.LogError(message, pickup)`를 호출한다. 저장은 막지 않는다.

- [ ] **Step 4: GREEN 확인**

Expected: `SceneItemPickupValidatorTests` 전체 PASS. `InteractableProp` 및 환경 `Box`는 결과에 포함되지 않음.

- [ ] **Step 5: Task 3 커밋**

```bash
git add Assets/_Game/Scripts/Editor/Items/SceneItemPickupValidator.cs Assets/_Game/Tests/EditMode/Items/SceneItemPickupValidatorTests.cs
git commit -m "기능: 씬 획득 아이템 저장 검증 추가"
```

### Task 4: `ItemPickup` Inspector 진단 개선

**Files:**
- Move: `Assets/_Game/Scripts/99_Editor/ItemPickupEditor.cs` → `Assets/_Game/Scripts/Editor/Items/ItemPickupEditor.cs`
- Test: `Assets/_Game/Tests/EditMode/Items/SceneItemPickupValidatorTests.cs`

기존 파일과 `.meta`를 함께 이동해 GUID를 보존하고 `GW_Devpirot.Editor` 어셈블리에 편입한다. 메인 어셈블리와 Editor 어셈블리의 순환 참조는 만들지 않는다.

- [ ] **Step 1: 기존 Inspector 정렬 회귀 테스트 추가**

`ItemPickupEditor`가 사용하는 목록 구축을 공개 정적 메서드로 분리하고 ID/경로 순서와 빈 목록 안전성을 테스트한다.

```csharp
[Test]
public void LoadSelectableItems_SortsByIdThenPath()
{
    IReadOnlyList<ItemData> items = ItemPickupEditor.LoadSelectableItems();
    CollectionAssert.IsOrdered(items.Select(item => item.ID));
    Assert.IsTrue(items.All(item => AssetDatabase.GetAssetPath(item)
        .StartsWith(ItemDatabaseEditorSynchronizer.DataRoot)));
}
```

- [ ] **Step 2: Inspector 상태 표시 구현**

기존 드롭다운과 수량 필드는 유지하면서 다음 블록을 추가한다.

```csharp
ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
    ItemDatabaseEditorSynchronizer.DatabasePath);
IReadOnlyList<ItemData> databaseItems = ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database);
ItemPickupValidationResult validation = SceneItemPickupValidator.ValidatePickup(m_target, databaseItems);

if (!validation.IsValid)
{
    EditorGUILayout.HelpBox(GetValidationMessage(validation.Error), MessageType.Error);
}

if (selectedData != null)
{
    EditorGUILayout.ObjectField("아이템 에셋", selectedData, typeof(ItemData), false);
    EditorGUILayout.LabelField("에셋 경로", AssetDatabase.GetAssetPath(selectedData));
    using (new EditorGUILayout.HorizontalScope())
    {
        if (GUILayout.Button("ItemData 선택"))
        {
            Selection.activeObject = selectedData;
            EditorGUIUtility.PingObject(selectedData);
        }
        if (GUILayout.Button("DB 즉시 동기화"))
        {
            ItemAssetPostprocessor.ScheduleSynchronization();
        }
    }
}
```

목록은 `Assets/_Game/Data`만 검색하고 ID, 경로 순으로 정렬한다. 항목이 없으면 빈 Popup 대신 `HelpBox`를 표시한다.

- [ ] **Step 3: 대상 테스트와 Unity 컴파일 확인**

Expected: EditMode 관련 픽스처 PASS, Console C# 오류 0건, `ItemPickup` Inspector에서 아이콘과 DB 상태가 표시됨.

- [ ] **Step 4: Task 4 커밋**

```bash
git add Assets/_Game/Scripts/99_Editor/ItemPickupEditor.cs Assets/_Game/Scripts/99_Editor/ItemPickupEditor.cs.meta Assets/_Game/Scripts/Editor/Items/ItemPickupEditor.cs Assets/_Game/Scripts/Editor/Items/ItemPickupEditor.cs.meta Assets/_Game/Tests/EditMode/Items/SceneItemPickupValidatorTests.cs
git commit -m "기능: 아이템 픽업 인스펙터 진단 개선"
```

### Task 5: `GameScene` 전수 적용과 에셋 계약

**Files:**
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`
- Modify if required: `Assets/_Game/Scenes/GameScene.unity`
- Verify: `Assets/_Game/Data/Misc/Cube.asset`
- Verify: `Assets/_Game/Data/Items/ItemDatabase.asset`
- Verify: `Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png`

- [ ] **Step 1: 실제 씬 계약 실패 테스트 작성**

```csharp
[Test]
public void GameScene_AllItemPickupsHaveIconAndDatabaseEntry()
{
    Scene scene = EditorSceneManager.OpenScene(
        "Assets/_Game/Scenes/GameScene.unity", OpenSceneMode.Additive);
    try
    {
        ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
            "Assets/_Game/Data/Items/ItemDatabase.asset");
        IReadOnlyList<ItemData> databaseItems = ReadDatabaseItems(database);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (ItemPickup pickup in root.GetComponentsInChildren<ItemPickup>(true))
            {
                ItemData data = ReadPickupData(pickup);
                Assert.IsNotNull(data, $"{pickup.name} ItemData 누락");
                Assert.IsNotNull(data.Icon, $"{data.name} Icon 누락");
                Assert.Contains(data, databaseItems.ToList(), $"{data.name} DB 미등록");
            }
        }
    }
    finally
    {
        EditorSceneManager.CloseScene(scene, true);
    }
}
```

`Cube(ID 1)`가 `wooden-crate-temp.png` Sprite를 참조하고 DB에 한 번만 포함되는 테스트도 같은 픽스처에 추가한다.

테스트 파일의 Editor 조건부 using에 `UnityEditor.SceneManagement`를, 공통 using에 `UnityEngine.SceneManagement`를 추가한다. 이 픽스처는 Editor에서 실행되는 기존 PlayMode 테스트 어셈블리 내부 헬퍼로 DB 목록과 `m_itemData`를 읽으며, `GW_Devpirot.Editor` 어셈블리에 새 의존성을 추가하지 않는다.

- [ ] **Step 2: RED 또는 현재 상태 확인**

Expected: 씬 참조나 DB 누락이 있으면 해당 오브젝트/에셋 이름으로 FAIL. 이미 올바르면 테스트가 즉시 PASS하며 불필요한 씬 수정은 하지 않는다.

- [ ] **Step 3: 실제 누락만 수정**

검사 결과가 실패한 `ItemPickup`만 Inspector에서 올바른 기존 `ItemData`로 연결한다. 이모지 카드는 기존 종류를 유지하고, `Cube(ID 1)`은 `wooden-crate-temp.png`를 유지한다. `Box`, `crate_*_destructible`, 배럴은 수정하지 않는다.

- [ ] **Step 4: 대상 테스트 실행**

PlayMode 필터:

```text
GW_Devpirot.Tests.FeatureAssetContractPlayModeTests
```

EditMode 필터:

```text
GW_Devpirot.Tests.ItemDatabaseEditorSynchronizerTests
GW_Devpirot.Tests.SceneItemPickupValidatorTests
```

Expected: 모든 대상 테스트 PASS.

- [ ] **Step 5: Editor 수동 검수**

1. `GameScene`을 열고 Console을 비운다.
2. 씬을 저장해 `ItemPickup` 검증 오류가 0건인지 확인한다.
3. PlayMode에서 각 배치 `ItemPickup`을 획득한다.
4. 이모지 카드에는 해당 이모지 썸네일, Cube에는 임시 상자 썸네일이 핫바에 표시되는지 확인한다.
5. 파괴 전용 크레이트가 핫바 아이템처럼 처리되지 않는지 확인한다.

- [ ] **Step 6: 최종 정적 및 하네스 검증**

```bash
git diff --check -- Assets/_Game/Scripts/Editor/Items Assets/_Game/Scripts/99_Editor/ItemPickupEditor.cs Assets/_Game/Tests/EditMode Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs Assets/_Game/Data/Items/ItemDatabase.asset Assets/_Game/Data/Misc/Cube.asset Assets/_Game/Art_2D/ItemIcons
bash .agents/scripts/lint/check-harness.sh --project-root . --format machine
```

Expected: 관련 파일 `diff --check`와 하네스가 exit code 0. 전체 작업 트리의 기존 `GameScene.unity` 공백 경고와 하네스 기존 경고는 별도 기록하고 이번 변경에서 새 오류를 만들지 않는다.

- [ ] **Step 7: Task 5 커밋**

```bash
git add Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs Assets/_Game/Data/Items/ItemDatabase.asset Assets/_Game/Data/Misc/Cube.asset Assets/_Game/Art_2D/ItemIcons.meta Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png.meta
git diff --cached --name-status
git commit -m "기능: 씬 획득 아이템 썸네일 계약 적용"
```

`GameScene.unity`는 실제 검사 결과에 따른 수정이 있을 때만 패치한 부분을 대화형으로 별도 스테이징한다. 커밋 전에 사용자 소유의 다른 씬 변경과 기존 스테이징 항목이 섞이지 않았는지 `git diff --cached`로 확인한다.

## 최종 완료 기준

- 모든 `Assets/_Game/Data` 아이템이 `ItemDatabase.asset`에 정확히 한 번 등록됨
- 새 아이템 생성·이동·삭제 후 자동 동기화됨
- 중복 ID에서 기존 DB를 보존하고 충돌 경로가 오류로 출력됨
- `GameScene`의 모든 `ItemPickup`이 데이터·아이콘·DB 계약을 만족함
- 비획득 환경 상자와 파괴 전용 Props는 변경되지 않음
- EditMode, 에셋 계약, Unity 컴파일, 하네스 검증 결과가 직접 확인됨
- 전체 플레이어 빌드는 실행하지 않음
