# Lab Value Item Prefabs Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Confluence 데이터베이스 `42827777`의 연구소 오브젝트 14행을 21개 네트워크 아이템 프리팹·데이터·아이콘으로 등록하고, 고유 키 판정과 정확한 가중 드롭 동작을 기존 게임 흐름에 연결한다.

**Architecture:** 기존 `ItemData → ItemPickup → GameManager` 흐름은 유지하고 연구소 전용 정적 계약만 `LabItemData`로 확장한다. 키 추첨과 가중 선택은 순수 규칙 클래스로 분리하고, 서버 권위 상태 변경은 `GameManager`, `VaultController`, `LabItemDestructible`에 최소한으로 둔다. 서드파티 및 DesignSource 원본은 읽기 전용으로 사용하며 결정론적 Editor Builder가 프로젝트 소유 래퍼와 파생 자산을 원자적으로 생성한다.

**Tech Stack:** Unity 6000.3.19f1, C# 9, Photon Fusion `NetworkBehaviour`/`NetworkObject`/`NetworkRigidbody3D`, VContainer, URP, Unity Test Framework, Unity Editor `AssetDatabase`/`PrefabUtility`, Unity MCP.

---

## 구현 전 고정 경계

- 실행 루트는 linked worktree `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/lab-value-item-prefabs`다.
- 구현 전에 `mcpforunity://custom-tools → mcpforunity://instances → set_active_instance → project/info → editor/state` 순서로 물리 `projectRoot` exact match, Unity `6000.3.19f1`, 해당 `Name@hash`, `ready_for_tools=true`를 확인한다. 정상 endpoint/port는 변경하지 않는다.
- `Assets/Akduman`, `Assets/HorrorPuzzleItems`, `Assets/_Game/_DesignSource/stuff`의 파일 및 `.meta`는 수정하지 않는다. 구현 전후 `git diff --`와 blob/GUID 계약으로 이를 확인한다.
- GameScene 배치, 금고 개방 후 스폰 위치·연출, 신규 VFX/SFX, Player Build, 외부 CI, 멀티프로세스 검증은 범위 밖이며 `not_run`으로 보고한다.
- 아래 테스트는 TDD 순서를 정의하지만, 프로젝트 최우선 규칙에 따라 **실행은 사용자가 현재 승인한 검증 범위에 한한다**. 승인이 없으면 테스트 파일은 작성하되 Test Runner 실행은 `not_run`; 적용 가능한 C# 변경의 대상 Editor 컴파일과 Console 오류 확인만 필수다.
- 구현 파일은 Task별 구현 서브 에이전트만 수정한다. 각 Task 뒤 메인 에이전트가 요구사항 일치와 코드 품질을 독립 리뷰하고 Important 지적은 같은 구현자가 수정한다.

## 파일 구조

**신규 런타임**

- `Assets/_Game/Scripts/04_Items/Lab/LabKeyIdentity.cs` — 9개 키와 `None`, 표시명 포매터, 순수 추첨 규칙.
- `Assets/_Game/Scripts/04_Items/Lab/LabItemAvailability.cs` — `Default`, `AfterVaultOpened`.
- `Assets/_Game/Scripts/04_Items/Lab/LabItemData.cs` — 연구소 경제·물리·파괴·키·가용성 계약.
- `Assets/_Game/Scripts/04_Items/Lab/WeightedEmojiDropTable.cs` — 양의 정수 가중치 엔트리와 복원 추출.
- `Assets/_Game/Scripts/04_Items/Lab/LabItemDestructible.cs` — 서버 권위 체력, 1회 파괴, 정확한 드롭 스폰, 지연 despawn.

**기존 런타임 수정**

- `Assets/_Game/Scripts/04_Items/ItemPickup.cs` — 놓을 때 `NetworkObjectGravity`가 있으면 `Rigidbody.useGravity=false` 유지.
- `Assets/_Game/Scripts/01_Managers/GameManager.cs` — `CorrectLabKeyIdentity` 네트워크 상태, 서버 라운드당 1회 선택, 연구소 키 금고 개방 진입점.
- `Assets/_Game/Scripts/08_Props/VaultController.cs` — 기존 `VaultKeyData` 경로와 독립된 `LabItemData.LabKeyIdentity` 판정.

**신규 Editor**

- `Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetManifest.cs` — 21개 ID·이름·값·원본 경로의 단일 결정론적 명세.
- `Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetBuilder.cs` — RAR 추출물 검증/복사, 재질·데이터·프리팹·아이콘·DB 생성과 롤백.

**신규 테스트**

- `Assets/_Game/Tests/EditMode/Items/LabItemDataTests.cs`
- `Assets/_Game/Tests/EditMode/Items/LabWeightedDropTests.cs`
- `Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs`
- `Assets/_Game/Tests/EditMode/Items/LabItemAssetBuilderTests.cs`
- `Assets/_Game/Tests/EditMode/Items/LabItemAssetContractTests.cs`
- `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs`

**생성 자산**

- `Assets/_Game/Data/Items/Lab/LabEmojiDropTable.asset` 및 21개 `Lab*.asset`.
- `Assets/_Game/Prefabs/Items/Lab/Lab*.prefab` 21개.
- `Assets/_Game/Art_2D/ItemIcons/Lab/Lab*.png` 21개.
- `Assets/_Game/Art_3D/Items/Lab/GraphicsCard/LabGraphicsCard.fbx`, `LabGraphicsCard_BaseColor.png`, `LabGraphicsCard_Detail.png`, `LabGraphicsCard.mat`.
- `Assets/_Game/Art_3D/Items/Lab/Materials/Keys/LabSmallKeyRed.mat`, `LabSmallKeyBlue.mat`, `LabSmallKeyYellow.mat`.
- 중앙 `Assets/_Game/Data/Items/ItemDatabase.asset`은 기존 `ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase()`로 갱신한다.

### Task 1: 연구소 데이터 계약과 순수 규칙

**Files:**
- Create: `Assets/_Game/Scripts/04_Items/Lab/LabKeyIdentity.cs`
- Create: `Assets/_Game/Scripts/04_Items/Lab/LabItemAvailability.cs`
- Create: `Assets/_Game/Scripts/04_Items/Lab/LabItemData.cs`
- Create: `Assets/_Game/Scripts/04_Items/Lab/WeightedEmojiDropTable.cs`
- Test: `Assets/_Game/Tests/EditMode/Items/LabItemDataTests.cs`
- Test: `Assets/_Game/Tests/EditMode/Items/LabWeightedDropTests.cs`

- [ ] **Step 1: 유효성 및 가중 선택 실패 테스트 작성**

`LabItemDataTests`에 `Validate_NegativeGravity_ReturnsError`, `Validate_DestructibleWithoutPositiveHealth_ReturnsError`, `Validate_DropCountWithoutTable_ReturnsError`, `Validate_NonStorablePositivePrice_ReturnsError`, `Validate_KeyThatIsStorableOrDestructible_ReturnsError`, `Validate_AfterVaultOpenedNonReward_ReturnsError`를 작성한다. Unity 로그만 검사하지 말고 `IReadOnlyList<string> ValidateConfiguration()` 반환값을 단언한다.

`LabWeightedDropTests`에는 다음 계약을 작성한다.

```csharp
[Test]
public void TryDraw_WeightedBoundary_ReturnsExpectedEntry()
{
    WeightedEmojiDropTable table = CreateTable((m_first, 1), (m_second, 3));
    Assert.That(table.TryDraw((min, max) => 0, out EmojiCardData first), Is.True);
    Assert.That(first, Is.SameAs(m_first));
    Assert.That(table.TryDraw((min, max) => 3, out EmojiCardData last), Is.True);
    Assert.That(last, Is.SameAs(m_second));
}

[Test]
public void DrawMany_WithReplacement_ReturnsExactRequestedCount()
{
    WeightedEmojiDropTable table = CreateTable((m_first, 1));
    IReadOnlyList<EmojiCardData> result = table.DrawMany(4, (min, max) => 0);
    Assert.That(result, Has.Count.EqualTo(4));
    Assert.That(result.All(item => item == m_first), Is.True);
}
```

- [ ] **Step 2: 승인된 경우 RED 확인**

Unity MCP Test Runner로 두 fixture만 실행한다.

```text
mode=EditMode
test_names=GW_Devpirot.Tests.Items.LabItemDataTests,GW_Devpirot.Tests.Items.LabWeightedDropTests
```

Expected: 새 타입 부재로 컴파일 실패 또는 새 테스트 실패. 미승인 시 `not_run`.

- [ ] **Step 3: 최소 데이터 타입 구현**

`LabKeyIdentity`는 `None=0`, `CardRed`부터 `SmallKeyYellow`까지 1~9를 명시하고 `LabKeyRules.All`은 이 9개만 반환한다. `LabKeyRules.Draw(Func<int,int,int>)`는 `All[range(0, All.Count)]`, `Format`은 승인된 한국어 이름을 반환한다.

`LabItemData`는 `ItemData`를 상속하고 다음 공개 읽기 전용 속성과 직렬화 필드를 정확히 둔다.

```csharp
public float GravityScale => Mathf.Max(0f, m_gravityScale);
public bool UsesCollision => m_usesCollision;
public bool IsPickable => m_isPickable;
public bool IsDestructible => m_isDestructible;
public float MaxHealth => m_maxHealth;
public WeightedEmojiDropTable DropTable => m_dropTable;
public int DropCount => m_dropCount;
public LabKeyIdentity LabKeyIdentity => m_labKeyIdentity;
public LabItemAvailability Availability => m_availability;
public IReadOnlyList<string> ValidateConfiguration();
```

`ValidateConfiguration()`은 설계 3.1의 여섯 오류를 모두 반환한다. `OnValidate()`는 반환 문자열마다 이 객체를 context로 `Debug.LogError`하고 값을 자동 교정하지 않는다.

`WeightedEmojiDropTable.Entry`는 `EmojiCardData Card`, `int Weight`를 제공한다. `TryDraw(Func<int,int,int> range, out EmojiCardData card)`는 null 카드와 0 이하 가중치를 제외한 누적합 `[0,total)`에서 한 장을 고른다. `DrawMany`는 복원 추출하며 하나라도 뽑지 못하면 지금까지의 부분 결과가 아니라 빈 배열을 반환한다.

- [ ] **Step 4: 승인된 경우 GREEN 및 컴파일 확인**

Task 1 두 EditMode fixture를 실행해 전부 PASS를 확인한다. 이후 대상 MCP Editor에서 script refresh/compile을 요청하고 `editor/state.isCompiling=false`, Console `Error` 0건을 확인한다. 테스트 미승인 시 테스트는 `not_run`으로 기록하되 컴파일은 수행한다.

- [ ] **Step 5: Task 1 커밋**

```bash
git add Assets/_Game/Scripts/04_Items/Lab Assets/_Game/Tests/EditMode/Items/LabItemDataTests.cs Assets/_Game/Tests/EditMode/Items/LabWeightedDropTests.cs
git diff --cached --check
git commit -m "연구소 아이템 데이터 계약 추가"
```

### Task 2: 정확한 드롭 파괴와 중력 공급자 보존

**Files:**
- Create: `Assets/_Game/Scripts/04_Items/Lab/LabItemDestructible.cs`
- Modify: `Assets/_Game/Scripts/04_Items/ItemPickup.cs` (`OnDropped`)
- Test: `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs`

- [ ] **Step 1: 중력과 파괴 RED 테스트 작성**

`LabItemRuntimePlayModeTests`에 `OnDropped_WithNetworkObjectGravity_KeepsBuiltInGravityDisabled`, `OnDropped_WithoutNetworkObjectGravity_EnablesBuiltInGravity`, `ApplyDamage_WithoutStateAuthority_DoesNotChangeHealth`, `ApplyDamage_LethalTwice_ProcessesDestructionOnce`, `DestroySuspiciousCrate_SpawnsExactlyFourCards`, `DestroyCrate_SpawnsExactlyTwoCards`, `DestroyNonCrate_SpawnsNoCards`를 작성한다. Fusion 서버 테스트 하네스는 기존 `RoundObjectivePlayModeTests`의 `NetworkRunner` 시작/종료 패턴을 재사용하고, 각 테스트 `finally`에서 runner를 종료한다.

- [ ] **Step 2: 승인된 경우 RED 확인**

```text
mode=PlayMode
test_names=GW_Devpirot.Tests.LabItemRuntimePlayModeTests.OnDropped_WithNetworkObjectGravity_KeepsBuiltInGravityDisabled,GW_Devpirot.Tests.LabItemRuntimePlayModeTests.ApplyDamage_LethalTwice_ProcessesDestructionOnce,GW_Devpirot.Tests.LabItemRuntimePlayModeTests.DestroySuspiciousCrate_SpawnsExactlyFourCards
```

Expected: 현재 `ItemPickup.OnDropped`가 `useGravity=true`로 되돌리고 `LabItemDestructible`이 없어 FAIL. 미승인 시 `not_run`.

- [ ] **Step 3: 중력 회귀 최소 수정**

`ItemPickup.OnDropped`의 Rigidbody 블록을 다음 의미로만 변경한다.

```csharp
m_rigidbody.isKinematic = false;
m_rigidbody.useGravity = GetComponentInParent<GW_Devpirot.Systems.NetworkObjectGravity>() == null;
m_rigidbody.AddForce(force, ForceMode.Impulse);
```

인접 상호작용·수집 코드는 변경하지 않는다.

- [ ] **Step 4: 서버 권위 파괴 구현**

`LabItemDestructible : NetworkBehaviour`는 `[RequireComponent(typeof(ItemPickup))]`, `[Networked] public float CurrentHealth`, `[Networked, OnChangedRender(nameof(ApplyDestroyedPresentation))] public NetworkBool IsDestroyed`를 둔다. `Spawned()`에서 StateAuthority만 `CurrentHealth=Data.MaxHealth`로 초기화한다.

공개 진입점은 `public bool ApplyDamage(float damage)` 하나다. `damage<=0`, 권위 없음, 이미 파괴, 파괴 불가 데이터면 false다. 최초 치명타만 `IsDestroyed=true`, 렌더러/Collider 비활성화, `DropTable.DrawMany(DropCount, UnityEngine.Random.Range)` 호출, 각 `EmojiCardData.WorldPrefab`을 `Runner.Spawn(prefab, transform.position, Quaternion.identity)`하고 `ItemPickup.SetItemID(card.ID)`를 적용한다. 선택 실패/null prefab은 한 번 오류를 남기고 추가 대체 없이 중단한다. `Runner.Despawn(Object)`은 `Runner.Tick + 1` 이후 `FixedUpdateNetwork()`에서 한 번 수행해 복제 프레젠테이션 기회를 준다.

- [ ] **Step 5: 승인된 경우 GREEN 및 컴파일 확인**

Task 2의 7개 PlayMode 테스트를 실행해 PASS를 확인하고 Console Error 0건을 확인한다. 미승인 시 `not_run`; 컴파일 오류 0건은 필수다.

- [ ] **Step 6: Task 2 커밋**

```bash
git add Assets/_Game/Scripts/04_Items/ItemPickup.cs Assets/_Game/Scripts/04_Items/Lab/LabItemDestructible.cs Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs
git diff --cached --check
git commit -m "연구소 아이템 파괴와 중력 드롭 구현"
```

### Task 3: 9개 연구소 키와 기존 금고 통합

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/08_Props/VaultController.cs`
- Test: `Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs`
- Test: `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs`

- [ ] **Step 1: 키 규칙과 금고 RED 테스트 작성**

`LabKeyRulesTests`에 `All_ContainsNineUniqueNonNoneIdentities`, `Draw_EachIndex_ReturnsMatchingIdentity`, `Format_ReturnsKoreanConcreteName`을 작성한다. PlayMode fixture에는 `CorrectLabKey_OpensVaultAndDespawnsOnlyThatKey`, `WrongLabKey_DoesNotOpenOrDespawn`, `LegacyVaultKey_StillUsesColorFlow`, `InitializeRound_SelectsOneNonNoneLabKeyOnce`를 추가한다.

- [ ] **Step 2: 승인된 경우 RED 확인**

EditMode `LabKeyRulesTests`와 위 4개 PlayMode 테스트를 각각 실행한다. Expected: `CorrectLabKeyIdentity`와 연구소 키 진입점 부재로 FAIL. 미승인 시 `not_run`.

- [ ] **Step 3: GameManager 서버 권위 상태 추가**

`GameManager`에 `[SerializeField] private LabKeyIdentity m_testCorrectLabKeyIdentity = LabKeyIdentity.CardRed;`, `[Networked] public LabKeyIdentity CorrectLabKeyIdentity { get; set; }`를 추가한다. `InitializeRoundObjective()`에서 테스트 모드는 직렬화 값을, 일반 모드는 `LabKeyRules.Draw(UnityEngine.Random.Range)`를 라운드 초기화당 한 번 할당한다.

`public bool TryOpenVault(LabKeyIdentity usedIdentity)`는 기존 `TryOpenVault(VaultKeyColor)`를 바꾸지 않고, 서버/Playing/Locked 정책을 `RoundRequestPolicy.CanMutate`로 검사하고 `usedIdentity != None && usedIdentity == CorrectLabKeyIdentity`일 때만 `ObjectivePhase=VaultOpened`로 전이한다. 중복 호출은 false다.

- [ ] **Step 4: VaultController 이중 경로 구현**

`OnTriggerEnter`에서 `ItemPickup`과 `NetworkObject`를 한 번 해석한 뒤:

1. `pickup.ItemData is LabItemData lab && lab.LabKeyIdentity != None`이면 `m_gameManager.TryOpenVault(lab.LabKeyIdentity)`만 호출한다.
2. 그렇지 않고 `VaultKeyData`이면 기존 Correct/Trap 색상 경로를 그대로 호출한다.
3. 성공한 경우에만 `OpenVisuals()`와 `Runner.Despawn(keyObject)`를 수행한다.
4. 실패하면 `m_handledKeyIds`에서 제거해 오답 키가 월드에 남고 재접촉 가능하게 한다.

연구소 키를 `VaultKeyData`로 캐스팅하거나 색상 함정 경로에 혼용하지 않는다.

- [ ] **Step 5: 승인된 경우 GREEN 및 컴파일 확인**

Task 3의 EditMode/PlayMode 테스트를 실행해 PASS, 기존 `RoundObjectivePlayModeTests`의 올바른 키·함정 키 대표 테스트를 실행해 회귀 없음, Console Error 0건을 확인한다. 승인되지 않은 fixture는 `not_run`.

- [ ] **Step 6: Task 3 커밋**

```bash
git add Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Scripts/08_Props/VaultController.cs Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs
git diff --cached --check
git commit -m "연구소 키 금고 판정 추가"
```

### Task 4: 결정론적 자산 Builder와 21개 프리팹 등록

**Files:**
- Create: `Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetManifest.cs`
- Create: `Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetBuilder.cs`
- Test: `Assets/_Game/Tests/EditMode/Items/LabItemAssetBuilderTests.cs`
- Generate: 설계 6장의 Data/Prefab/Icon/Material/GraphicsCard 경로
- Modify: `Assets/_Game/Data/Items/ItemDatabase.asset`

- [ ] **Step 1: manifest와 원자성 RED 테스트 작성**

`LabItemAssetBuilderTests`에 `Manifest_HasTwentyOneUniqueIdsAndPaths`, `Manifest_MatchesApprovedEconomyPhysicsAndIdentityTable`, `Preflight_MissingSource_ReturnsFailureWithoutWrites`, `Build_FailureRestoresExistingBytesMetaAndGuids`, `Build_Twice_PreservesGeneratedGuids`, `Build_DoesNotWriteThirdPartyOrDesignSourceRoots`를 작성한다. 임시 `Assets/__LabItemBuilderTests_<guid>` 루트에 주입 가능한 `LabItemAssetBuilder.Build(BuildPaths paths)`를 사용해 실제 프로젝트 출력과 분리한다.

- [ ] **Step 2: 승인된 경우 RED 확인**

EditMode `GW_Devpirot.Tests.Items.LabItemAssetBuilderTests` 실행. Expected: manifest/builder 부재로 FAIL. 미승인 시 `not_run`.

- [ ] **Step 3: 21개 manifest 고정**

`LabItemAssetManifest.Entries`에 ID `1101,1102,1111,1112,1113,1121,1122,1123,1131,1132,1133,1141,1142,1151..1158`을 정확히 한 번 넣는다. 각 엔트리는 `AssetName`, 한국어 `DisplayName`, `SourceAssetPath`, `SellPrice`, `BagCapacityCost`, `CanStoreInBag`, `GravityScale`, `UsesCollision`, `IsPickable`, `IsDestructible`, `MaxHealth`, `DropCount`, `LabKeyIdentity`, `Availability`을 포함한다.

원본 경로는 실제 확인된 다음 경로를 사용한다.

- 노트북: `Assets/Akduman/ToonTastic - Electronic Devices/Prefabs/Prop_Notebook_00.prefab`, `Prop_Notebook_02.prefab`
- 카드: `Assets/HorrorPuzzleItems/Card/Prefabs/Card_GateRed.prefab`, `Card_GateBlue.prefab`, `Card_GateYellow.prefab`
- 플로피: `Assets/HorrorPuzzleItems/Floppy/Prefabs/Floppy_Red.prefab`, `Floppy_Blue.prefab`, `Floppy_Yellow.prefab`
- 작은 키: `Assets/HorrorPuzzleItems/SmallKey/Prefabs/SmallKey_Rusty.prefab`
- 상자/일반품: 설계 표에 명시된 `Assets/_Game/_DesignSource/stuff` FBX/OBJ 경로
- GPU 원본: `Assets/_Game/_DesignSource/stuff/43--winrar-3.rar`

- [ ] **Step 4: GPU 추출과 재질 생성 구현**

Builder 메뉴는 `[MenuItem("GW_Devpirot/Items/Lab/Build All Lab Items")] public static void BuildAll()` 하나만 제공한다. 외부 프로세스 `unar` 또는 `7z`로 RAR을 임시 OS 폴더에 풀고 예상 FBX 1개와 PNG 2개의 존재를 검증한 뒤, 프로젝트 경로에는 정규화된 네 파일만 쓴다. `.blend`는 복사하지 않는다. 기존 출력은 byte/meta snapshot 후 교체하며 실패 시 snapshot을 복원한다.

`LabGraphicsCard.mat`은 프로젝트의 URP Lit shader를 `Shader.Find("Universal Render Pipeline/Lit")`로 확인한 뒤 Base Map에 본체 텍스처를 연결한다. 두 번째 텍스처는 실제 FBX material slot/UV를 Inspector에서 대조해 대응 슬롯 또는 상세 입력에 연결하며, 대응 불가 시 조용히 무시하지 않고 preflight 실패로 반환한다.

- [ ] **Step 5: 재질·Data·Prefab·Icon 생성 구현**

작은 키 Red/Blue/Yellow URP 재질을 생성한다. 각 `LabItemData`를 manifest에서 설정하고 `MaxStack=1`, 비저장 항목은 `BagCapacityCost=1`, `SellPrice=0`으로 고정한다. 키 9개는 고유 `LabKeyIdentity`; GPU/RAM은 `AfterVaultOpened`; 두 상자는 동일 `LabEmojiDropTable.asset`과 DropCount 4/2를 사용한다. 드롭 테이블은 DB의 `EmojiCardData` ID 200~213을 각각 weight 1로 참조한다.

각 wrapper root에 `NetworkObject`, `Rigidbody`, `NetworkRigidbody3D`, `NetworkObjectGravity`, `ItemPickup`, 단순 Collider, `FusionPrefab` 라벨을 설정한다. `Rigidbody.useGravity=false`; `m_initialGravityScale=LabItemData.GravityScale`; Collider `isTrigger=!UsesCollision`; `ItemPickup.m_itemData=data`; `data.m_worldItemPrefab=prefab`; 파괴 가능할 때만 `LabItemDestructible`을 추가한다. 루트 scale은 one, 원본은 시각 자식으로만 둔다.

아이콘은 임시 additive Scene의 정사영 Camera로 실제 wrapper Renderer bounds를 framing해 동일 해상도·패딩·투명 RGBA PNG로 렌더한다. Camera/RenderTexture/임시 Scene을 `finally`에서 해제하고 AssetImporter를 `Sprite (2D and UI)`와 alpha transparency로 설정한다. 완전 투명·완전 불투명·가장자리 불투명 픽셀이 있으면 실패시킨다.

- [ ] **Step 6: 전체 출력 검증 뒤 DB 원자 반영**

21개 data/prefab/icon 및 GPU/재질의 참조·ID·GUID·컴포넌트를 모두 검증한 뒤에만 `ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase()`를 호출한다. 오류면 새 파일 제거와 기존 byte/meta/직렬화 snapshot 복원을 수행한다. 성공 시 `AssetDatabase.SaveAssets()` 후 `AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport)`한다.

- [ ] **Step 7: 승인된 경우 Builder 테스트 GREEN**

`LabItemAssetBuilderTests`를 실행해 PASS를 확인한다. 미승인 시 `not_run`; 컴파일 확인은 필수다.

- [ ] **Step 8: exact MCP 인스턴스에서 메뉴 실행**

중요 호출 직전에 인스턴스를 다시 pin하고 `execute_menu_item`으로 `GW_Devpirot/Items/Lab/Build All Lab Items`을 실행한다. 완료까지 `editor/state.isCompiling`/`isUpdating`을 polling하고 Console Error/Exception을 읽는다. 생성 성공 로그와 Error 0건이 아니면 출력물을 완료로 간주하지 않는다.

- [ ] **Step 9: Task 4 커밋**

서드파티/DesignSource 원본이 diff에 없음을 확인하고 명시적 allowlist만 stage한다.

```bash
git add Assets/_Game/Scripts/Editor/Items/Lab Assets/_Game/Tests/EditMode/Items/LabItemAssetBuilderTests.cs Assets/_Game/Data/Items/Lab Assets/_Game/Prefabs/Items/Lab Assets/_Game/Art_2D/ItemIcons/Lab Assets/_Game/Art_3D/Items/Lab Assets/_Game/Data/Items/ItemDatabase.asset
git diff --cached --check
git commit -m "연구소 가치 아이템 자산 등록"
```

### Task 5: 정확 계약, 대표 시각 확인, 완료 경계

**Files:**
- Create: `Assets/_Game/Tests/EditMode/Items/LabItemAssetContractTests.cs`
- Modify: `Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs`

- [ ] **Step 1: 실제 자산 계약 테스트 작성**

`LabItemAssetContractTests`에 다음 이름의 테스트를 작성한다.

- `LabData_HasTwentyOneApprovedUniqueEntries`
- `LabData_MatchesEconomyPhysicsDestructionAndAvailability`
- `LabDatabase_ContainsEachLabItemExactlyOnce`
- `LabPrefabs_HaveNetworkPhysicsPickupColliderAndFusionLabel`
- `LabPrefabs_ProjectGravityCollisionDataAndReverseReferences`
- `LabKeys_HaveNineUniqueIdentitiesAndCannotStoreOrBreak`
- `LabCrates_ShareFourteenEqualWeightEmojiTableWithCountsFourAndTwo`
- `GraphicsCard_UsesNormalizedFbxTwoTexturesAndUrpMaterial`
- `LabIcons_AreTwentyOneSpritesWithTransparentPaddedPixels`
- `SourceAssets_RetainRecordedGuidsAndHaveNoProjectOwnedOverrides`

각 테스트는 manifest를 기대값으로 재사용하지 않고 승인 표의 ID와 값 배열을 테스트 안에 독립적으로 둬 manifest 오기입을 검출한다.

- [ ] **Step 2: 승인된 경우 대상 검증 실행**

승인 범위가 주어진 경우 다음 순서로 실행한다.

1. EditMode: `LabItemDataTests`, `LabWeightedDropTests`, `LabKeyRulesTests`, `LabItemAssetBuilderTests`, `LabItemAssetContractTests`.
2. PlayMode: `LabItemRuntimePlayModeTests`.
3. 기존 회귀 대표: `RoundObjectivePlayModeTests.CorrectKey_OpensVaultDisablesDoorAndDespawnsKeyOnce`, 기존 가방 저장 통합 테스트의 저장 성공/거절 사례.

각 실행은 결과 XML/도구 결과의 총계와 실패 0을 기록한다. 승인이 없으면 모두 `not_run`.

- [ ] **Step 3: 컴파일과 Console 확인**

exact MCP 인스턴스를 다시 pin하고 script refresh를 요청한다. `isCompiling=false`가 된 뒤 Console에서 `Error`/`Exception` 0건을 확인한다. Console을 지운 사실만으로 통과를 주장하지 않고 refresh 이후 새 로그를 읽는다.

- [ ] **Step 4: 대표군 Prefab Mode 시각 확인**

Unity MCP/Computer Use로 `LabLaptopBlack`, `LabCardKeyRed`, `LabFloppyBlue`, `LabSmallKeyYellow`, `LabSuspiciousCrate`, `LabRadio`, `LabGraphicsCard`, `LabDDR5Ram`을 Prefab Mode에서 연다. 각 모델의 방향·크기·재질, Collider bounds, 아이콘 framing을 확인하고 스크린샷 증거를 저장한다. 이상이 있으면 manifest의 해당 visual transform만 조정하고 Builder를 재실행한다. 이 시각 검증도 사용자 승인 없이는 `not_run`.

- [ ] **Step 5: 범위와 원본 보존 검사**

```bash
git status --short
git diff --check
git diff --name-only origin/dev...HEAD
git diff --name-only -- Assets/Akduman Assets/HorrorPuzzleItems Assets/_Game/_DesignSource/stuff
```

Expected: 마지막 명령 출력 없음. 기존 사용자 변경이 있었다면 stage/commit에서 제외된 경로를 보고한다.

- [ ] **Step 6: Task 5 커밋**

```bash
git add Assets/_Game/Tests/EditMode/Items/LabItemAssetContractTests.cs Assets/_Game/Tests/Tests/LabItemRuntimePlayModeTests.cs
git diff --cached --check
git commit -m "연구소 가치 아이템 계약 검증 추가"
```

- [ ] **Step 7: 완료 보고**

변경 파일·5개 커밋·21개 ID/프리팹/아이콘·DB 등록·GPU 추출 경로를 보고한다. 별도로 컴파일 결과, 사용자 승인으로 실제 실행한 테스트/시각 검증 결과, `not_run`인 Player Build·CI·GameScene 배치·멀티프로세스, 남은 위험(실제 씬 스폰 위치와 금고 보상 연출 미구현)을 명시한다.

## 자체 검토 결과

- 설계 1~11장의 데이터, 9개 키, 정확한 4/2 가중 드롭, 물리/중력, 21개 자산, GPU RAR, 아이콘, DB, 원자성, 원본 보존과 범위 밖 항목을 Task 1~5에 각각 연결했다.
- 계획 내 타입명은 `LabItemData`, `LabKeyIdentity`, `LabItemAvailability`, `WeightedEmojiDropTable`, `LabItemDestructible`로 통일했다.
- 기존 API는 실제 소스의 `ItemData.WorldPrefab`, `ItemPickup.ItemData`, `ItemPickup.OnDropped`, `GameManager.TryStoreLoot`, `GameManager.TryOpenVault(VaultKeyColor)`, `VaultController`, `ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase()`를 기준으로 했다.
- 테스트 실행 권한은 TDD 계획과 분리해, 사용자 승인 없이는 `not_run`이고 Unity 컴파일만 필수라는 프로젝트 규칙을 유지했다.
- 미완성 표식이나 임시 대체물, GameScene 임의 배치, 서드파티 원본 수정은 포함하지 않았다.
