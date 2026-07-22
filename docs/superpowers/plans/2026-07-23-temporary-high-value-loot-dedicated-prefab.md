# Temporary High-Value Loot Dedicated Prefab Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기존 `HighValueLoot_1~3` 배치 위치를 유지하면서 `world_card.prefab`을 복제한 임시 고가치 전리품 전용 Fusion 프리팹으로 교체한다.

**Architecture:** 기존 가방 저장 및 소지금 정산 런타임은 그대로 재사용하고, 고가치 전리품의 `ItemData`, 전용 프리팹과 씬 인스턴스의 직렬화 계약만 분리한다. Unity Editor API로 프리팹을 생성·교체하며 기존 씬의 사용자 변경과 세 배치물의 Transform·이름을 보존한다. SortKey는 전용 프리팹 GUID로 변경된 `GlobalObjectId`를 기반으로 Fusion이 재산출한 값을 수용하고 저장·재베이크 안정성을 검증한다.

**Tech Stack:** Unity 6000.3.19f1, Photon Fusion 2.x, VContainer, Unity `PrefabUtility`/`AssetDatabase`, NUnit EditMode Tests

---

## 고정 계약

| 항목 | 값 |
|---|---|
| 원본 프리팹 | `Assets/_Game/Prefabs/world_card.prefab` |
| 전용 프리팹 | `Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab` |
| ItemData | `Assets/_Game/Data/Items/Temporary/TemporaryHighValueLoot.asset` |
| ID | `1001` |
| 표시 이름 | `임시 고가치 전리품` |
| 최대 스택 | `1` |
| 가방 저장 | `true` |
| 가방 용량 비용 | `100` |
| 판매가 | `1000` |
| 아이콘 | `Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png` |
| 장착 프리팹 | `null` |
| 배치 대상 | `HighValueLoot_1`, `HighValueLoot_2`, `HighValueLoot_3` |

### Task 1: 현재 변경과 배치 기준값 고정

**Files:**
- Inspect: `Assets/_Game/Scenes/GameScene.unity`
- Inspect: `Assets/_Game/Data/Items/Temporary/TemporaryHighValueLoot.asset`
- Inspect: `Assets/_Game/Data/Items/ItemDatabase.asset`
- Inspect: `Assets/_Game/Scripts/04_Items/EmojiCardWorldVisuals.cs`

- [ ] **Step 1: 사용자 변경 상태 기록**

Run:

```bash
git status --short
git diff -- Assets/_Game/Scenes/GameScene.unity
```

Expected: 현재 사용자 변경 목록과 씬 기준 diff를 작업 로그 또는 `/private/tmp/gw-high-value-prefab-before.diff`에 보존한다. checkout, reset, 전체 씬 교체를 실행하지 않는다.

- [ ] **Step 2: 세 배치물 기준값 추출**

Unity Editor에서 `GameScene.unity`를 읽고 `HighValueLoot_1~3` 각각의 다음 값을 기록한다.

```text
name
parent hierarchy path
localPosition
localRotation
localScale
activeSelf
NetworkObject.SortKey (교체 전 진단값이며 복원 대상이 아님)
source prefab GUID
```

Expected: 각 이름별 정확히 한 개가 존재하고 현재 source prefab GUID가 `world_card.prefab` GUID다. 누락·중복이면 중단한다.

전용 프리팹 교체 뒤 Fusion이 `GlobalObjectId` 기반으로 산출할 승인 SortKey는 다음과 같다.

```text
HighValueLoot_1 = 2741890477
HighValueLoot_2 = 2560278373
HighValueLoot_3 = 423021402
```

세 값은 모두 0이 아니고 서로 고유해야 하며, 씬 저장과 Fusion 재베이크 후에도 동일해야 한다.

- [ ] **Step 3: ID 충돌 확인**

Unity Editor API로 다음 조건을 검사한다.

```csharp
string[] guids = AssetDatabase.FindAssets(
    "t:ItemData",
    new[] { "Assets/_Game/Data" });
ItemData[] conflicts = guids
    .Select(AssetDatabase.GUIDToAssetPath)
    .Select(AssetDatabase.LoadAssetAtPath<ItemData>)
    .Where(item => item != null && item.ID == 1001)
    .ToArray();
Assert.LessOrEqual(conflicts.Length, 1);
```

Expected: ID `1001`은 기존 `TemporaryHighValueLoot.asset`만 사용하거나 아직 비어 있다. 다른 에셋과 충돌하면 중단한다.

### Task 2: 전용 프리팹 계약 테스트 작성

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/Items/TemporaryHighValueLootContractTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/TemporaryHighValueLootContractTests.cs.meta` only if Unity regenerates it

- [ ] **Step 1: 전용 프리팹 계약 상수와 테스트 추가**

기존 테스트의 `WorldPrefabPath`를 다음 경로로 변경한다.

```csharp
private const string SourcePrefabPath =
    "Assets/_Game/Prefabs/world_card.prefab";
private const string WorldPrefabPath =
    "Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab";
```

다음 테스트를 추가한다.

```csharp
[Test]
public void TemporaryHighValueLootPrefab_HasDedicatedNetworkPickupContract()
{
    GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath);
    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefabPath);

    Assert.IsNotNull(source);
    Assert.IsNotNull(prefab, $"전용 프리팹이 없습니다: {WorldPrefabPath}");
    Assert.AreNotEqual(
        AssetDatabase.AssetPathToGUID(SourcePrefabPath),
        AssetDatabase.AssetPathToGUID(WorldPrefabPath));
    Assert.IsNotNull(prefab.GetComponent<Fusion.NetworkObject>());
    Assert.IsNotNull(prefab.GetComponent<Fusion.Addons.Physics.NetworkRigidbody3D>());
    Assert.IsNotNull(prefab.GetComponent<Rigidbody>());
    Assert.IsNotNull(prefab.GetComponent<Collider>());

    ItemPickup pickup = prefab.GetComponent<ItemPickup>();
    Assert.IsNotNull(pickup);
    Assert.AreSame(
        AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath),
        pickup.ItemData);
    CollectionAssert.Contains(
        AssetDatabase.GetLabels(prefab),
        "FusionPrefab");
}
```

필수 using을 추가한다.

```csharp
using Fusion;
using Fusion.Addons.Physics;
```

- [ ] **Step 2: ItemData 역참조 계약 변경**

`TemporaryHighValueLoot_HasExpectedEconomyAndAssetReferences()`가 `WorldPrefabPath`의 전용 프리팹을 기대하도록 유지한다. `EquipPrefab`은 계속 `null`이어야 한다.

- [ ] **Step 3: 씬 계약을 프리팹 인스턴스 기준으로 변경**

기존 `m_itemData` GUID 3회 검사 대신 전용 프리팹 GUID가 `m_SourcePrefab`으로 정확히 세 번 존재하는지 검사한다.

```csharp
string prefabGuid = AssetDatabase.AssetPathToGUID(WorldPrefabPath);
string sourceReference =
    $"m_SourcePrefab: {{fileID: 100100000, guid: {prefabGuid}, type: 3}}";
Assert.AreEqual(
    3,
    Regex.Matches(sceneYaml, Regex.Escape(sourceReference)).Count);
```

또한 원본 `world_card.prefab` GUID를 source로 사용하면서 이름이 `HighValueLoot_1~3`인 기존 배치가 남지 않았는지 세 PrefabInstance 블록 단위로 검사한다.

- [ ] **Step 4: RED 확인**

Run in Unity EditMode:

```text
GW_Devpirot.Tests.TemporaryHighValueLootContractTests
```

Expected: 전용 프리팹이 아직 없거나 씬이 원본 프리팹을 참조하므로 관련 테스트가 실패하고 컴파일 오류는 없다.

### Task 3: 일반 ItemData 아이콘 표시 계약 유지

**Files:**
- Modify only if current change is incomplete: `Assets/_Game/Scripts/04_Items/EmojiCardWorldVisuals.cs`
- Test: `Assets/_Game/Tests/EditMode/Items/TemporaryHighValueLootContractTests.cs`

- [ ] **Step 1: 현재 구현을 검토**

`UpdateVisuals()`가 `m_pickup.ItemData`의 `Icon`을 모든 `ItemData`에 적용하고, `CardMeshMaterial` 적용만 `EmojiCardData` 분기 안에서 실행되는지 확인한다.

Expected implementation shape:

```csharp
ItemData itemData = m_pickup.ItemData;
if (itemData == null || m_targetRenderer == null)
{
    return;
}

Sprite icon = itemData.Icon;
if (icon == null)
{
    return;
}

if (itemData is EmojiCardData emojiData
    && emojiData.CardMeshMaterial != null
    && m_targetRenderer.sharedMaterial != emojiData.CardMeshMaterial)
{
    m_targetRenderer.sharedMaterial = emojiData.CardMeshMaterial;
}
```

- [ ] **Step 2: 불필요한 코드 변경 방지**

현재 코드가 위 계약을 이미 충족하면 추가 구현을 하지 않는다. 클래스 이름 변경이나 공용 시각 컴포넌트 리팩터링은 임시 기능 범위에서 제외한다.

### Task 4: Unity API로 전용 프리팹 생성

**Files:**
- Create: `Assets/_Game/Prefabs/Items.meta`
- Create: `Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab`
- Create: `Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab.meta`
- Modify: `Assets/_Game/Data/Items/Temporary/TemporaryHighValueLoot.asset`

- [ ] **Step 1: 에셋과 원본 로드 검증**

Unity MCP 또는 일회성 Editor 실행 코드에서 다음을 확인한다.

```csharp
GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath);
ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath);
Assert.IsNotNull(source);
Assert.IsNotNull(item);
Assert.IsNull(AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefabPath));
```

전용 프리팹 경로가 이미 존재하면 덮어쓰지 말고 현재 내용을 검사한 뒤 중단 또는 사용자에게 보고한다.

- [ ] **Step 2: 프리팹 복제 및 기본 데이터 설정**

Unity Editor API로 원본을 임시 인스턴스화하고 전용 프리팹으로 저장한다.

```csharp
Directory.CreateDirectory("Assets/_Game/Prefabs/Items");
GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
Assert.IsNotNull(instance);
try
{
    instance.name = "TemporaryHighValueLoot";
    ItemPickup pickup = instance.GetComponent<ItemPickup>();
    Assert.IsNotNull(pickup);

    SerializedObject serializedPickup = new SerializedObject(pickup);
    serializedPickup.FindProperty("m_itemData").objectReferenceValue = item;
    serializedPickup.ApplyModifiedPropertiesWithoutUndo();

    GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, WorldPrefabPath);
    Assert.IsNotNull(saved);
}
finally
{
    Object.DestroyImmediate(instance);
}
```

`.prefab`과 `.meta` YAML을 손으로 작성하지 않는다.

- [ ] **Step 3: Fusion 라벨 설정 및 재수집**

```csharp
GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefabPath);
AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
AssetDatabase.SaveAssets();
AssetDatabase.Refresh();
```

Fusion prefab table이 자동 수집되는 프로젝트 설정을 사용하므로 신규 프리팹의 `NetworkObject`와 `FusionPrefab` 라벨을 확인한다. Unity Console의 Fusion prefab duplicate/missing 오류가 있으면 씬 교체로 진행하지 않는다.

- [ ] **Step 4: ItemData의 월드 프리팹 역참조 변경**

```csharp
SerializedObject serializedItem = new SerializedObject(item);
serializedItem.FindProperty("m_worldItemPrefab").objectReferenceValue = prefab;
serializedItem.FindProperty("m_equipPrefab").objectReferenceValue = null;
serializedItem.ApplyModifiedPropertiesWithoutUndo();
EditorUtility.SetDirty(item);
AssetDatabase.SaveAssets();
```

- [ ] **Step 5: 전용 프리팹 테스트 부분 통과 확인**

Run:

```text
GW_Devpirot.Tests.TemporaryHighValueLootContractTests.TemporaryHighValueLoot_HasExpectedEconomyAndAssetReferences
GW_Devpirot.Tests.TemporaryHighValueLootContractTests.TemporaryHighValueLootPrefab_HasDedicatedNetworkPickupContract
```

Expected: 두 테스트가 통과하고 씬 인스턴스 검사는 아직 실패한다.

### Task 5: 기존 세 배치물을 전용 프리팹으로 교체

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: 활성 씬과 대상 검증**

Unity MCP에서 활성 씬 경로가 정확히 다음인지 확인한다.

```text
Assets/_Game/Scenes/GameScene.unity
```

다르면 자동 저장·전환하지 않고 중단한다. `HighValueLoot_1~3`이 각각 한 개이며 `ItemPickup`과 `NetworkObject`를 하나씩 갖는지 확인한다.

- [ ] **Step 2: 교체 전 상태 스냅샷 생성**

각 대상마다 다음 구조를 메모리에 보관한다.

```csharp
private readonly struct PlacementSnapshot
{
    public readonly string Name;
    public readonly Transform Parent;
    public readonly int SiblingIndex;
    public readonly Vector3 LocalPosition;
    public readonly Quaternion LocalRotation;
    public readonly Vector3 LocalScale;
    public readonly bool ActiveSelf;
}
```

교체 전 SortKey는 진단 로그에만 남긴다. 전용 프리팹은 GUID가 달라 `GlobalObjectId`가 변경되며 Fusion이 SortKey를 재산출하므로 스냅샷 복원 대상에 포함하지 않는다.

- [ ] **Step 3: 전용 프리팹 인스턴스로 교체**

각 기존 인스턴스에 대해 전용 프리팹을 같은 부모 아래 생성하고 스냅샷을 복원한다.

```csharp
GameObject replacement = PrefabUtility.InstantiatePrefab(
    dedicatedPrefab,
    activeScene) as GameObject;
Assert.IsNotNull(replacement);

replacement.transform.SetParent(snapshot.Parent, false);
replacement.transform.SetSiblingIndex(snapshot.SiblingIndex);
replacement.transform.localPosition = snapshot.LocalPosition;
replacement.transform.localRotation = snapshot.LocalRotation;
replacement.transform.localScale = snapshot.LocalScale;
replacement.name = snapshot.Name;
replacement.SetActive(snapshot.ActiveSelf);
```

세 교체 인스턴스가 모두 유효한 경우에만 `Undo.DestroyObjectImmediate` 또는 동등한 Editor 안전 경로로 기존 인스턴스를 제거한다. 하나라도 실패하면 새 인스턴스를 제거하고 씬을 저장하지 않는다. 과거 SortKey를 직접 대입하지 않고 Fusion 베이크가 새 `GlobalObjectId`에 맞는 값을 생성하도록 한다.

- [ ] **Step 4: 저장 전 불변조건 검사**

다음을 모두 확인한다.

```text
HighValueLoot_1~3 각각 정확히 1개
전용 프리팹 원본 연결 3개
ItemPickup.m_itemData == TemporaryHighValueLoot.asset
Transform == 교체 전 스냅샷
NetworkObject.SortKey == 인스턴스별 Fusion 재베이크 승인값
SortKey 3개 모두 nonzero 및 상호 고유
원본 world_card 프리팹 연결인 HighValueLoot 없음
```

인스턴스별 승인값은 `HighValueLoot_1=2741890477`, `HighValueLoot_2=2560278373`, `HighValueLoot_3=423021402`다. 모두 통과한 경우에만 `EditorSceneManager.MarkSceneDirty`와 `EditorSceneManager.SaveScene`을 호출한다. 저장 후 Fusion 재베이크와 씬 재로드를 수행한 뒤 동일 값, nonzero, 상호 고유 조건을 다시 확인한다.

- [ ] **Step 5: 배럴과 사용자 변경 보존 검사**

Run:

```bash
git diff -- Assets/_Game/Scenes/GameScene.unity
rg -n "m_Name: barrel_0[12]_destructible|value: barrel_0[12]_destructible" Assets/_Game/Scenes/GameScene.unity
```

Expected: 배럴과 기존 사용자 변경을 이번 작업에서 추가로 수정하지 않았으며, 기능 신규 변경은 세 프리팹 교체에 한정된다.

### Task 6: 검증과 인계

**Files:**
- Verify: `Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab`
- Verify: `Assets/_Game/Data/Items/Temporary/TemporaryHighValueLoot.asset`
- Verify: `Assets/_Game/Data/Items/ItemDatabase.asset`
- Verify: `Assets/_Game/Scenes/GameScene.unity`
- Verify: `Assets/_Game/Tests/EditMode/Items/TemporaryHighValueLootContractTests.cs`

- [ ] **Step 1: 대상 EditMode 테스트 실행**

Run:

```text
GW_Devpirot.Tests.TemporaryHighValueLootContractTests
GW_Devpirot.Tests.ItemDatabaseEditorSynchronizerTests
GW_Devpirot.Tests.SceneItemPickupValidatorTests
```

Expected: Test Runner XML의 `<test-run result="Passed" failed="0">`를 확인한다. Unity 프로세스 종료 코드만으로 통과를 판단하지 않는다.

- [ ] **Step 2: Fusion 재베이크 저장 안정성 검증**

Unity Editor에서 다음 순서로 검증한다.

```text
1. GameScene의 Fusion Bake 실행
2. GameScene 저장
3. 다른 씬으로 전환한 뒤 GameScene 재로드
4. TemporaryHighValueLootContractTests 재실행
5. HighValueLoot_1~3의 SortKey 승인값/nonzero/상호 고유 조건 재확인
```

계약 테스트는 실행 시점의 저장된 씬 YAML만 읽으므로, 단일 테스트 통과를 재베이크 안정성 증거로 간주하지 않는다. 위 Bake → Save → Reload → 동일 테스트 재실행 전후가 모두 통과해야 안정성이 검증된다.

- [ ] **Step 3: Unity 컴파일과 Console 확인**

Unity 스크립트 컴파일 완료 후 Console의 신규 `Error`가 0건인지 확인한다. Fusion prefab 등록 관련 오류와 missing script/reference 오류가 없어야 한다.

- [ ] **Step 4: 하네스 검사**

Run:

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
```

Expected: 오류 0건. 기존 경고와 신규 경고를 구분해 기록한다.

- [ ] **Step 5: 변경 범위 검토**

Run:

```bash
git status --short
git diff --check -- Assets/_Game/Scripts/04_Items/EmojiCardWorldVisuals.cs Assets/_Game/Tests/EditMode/Items/TemporaryHighValueLootContractTests.cs
git diff --stat
```

Expected: 사용자 소유 `.DS_Store`, 솔루션, 씬의 기존 변경과 이번 기능 파일을 구분한다. 전체 작업 트리를 일괄 정리하거나 스테이징하지 않는다.

- [ ] **Step 6: 검증 경계 보고**

다음을 별도로 보고한다.

```text
대상 EditMode 테스트 결과
Unity 컴파일 및 Console 결과
하네스 오류/경고 수
전용 프리팹 GUID와 FusionPrefab 라벨
씬 전용 프리팹 인스턴스 수
Transform 보존 및 Fusion 재베이크 SortKey 승인값/nonzero/고유성/재저장 안정성 결과
미실행: 실제 2인 호스트·클라이언트 획득, Player Build, 시각 확인
```

사용자가 커밋을 요청하지 않았다면 커밋하지 않는다. 커밋 요청 시에도 `GameScene.unity`은 기존 사용자 변경이 있으므로 기능 hunk만 별도 패치로 스테이징한다.
