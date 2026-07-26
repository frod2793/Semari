# 이모지 스테이지 수용량 수정 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 8종 이모지로 구성된 현재 게임 씬은 허용하면서 다른 로드 씬의 `ItemPickup`이 게임 시작 검증에 섞이지 않도록 수정한다.

**Architecture:** 순수 도메인 규칙의 최대 종류 수만 8로 올리고 나머지 수량 규칙과 검증 순서는 보존한다. `GameManager`의 전역 오브젝트 검색을 현재 컴포넌트가 속한 유효하고 로드된 `Scene`의 루트 순회로 교체하며, 씬 수집 책임은 비공개 정적 메서드로 분리해 EditMode에서 독립적으로 계약을 검증한다.

**Tech Stack:** Unity 6000.3.19f1, C#, NUnit, Unity Test Framework EditMode, Fusion `NetworkBehaviour`

---

## 파일 구조와 책임

- 수정: `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`
  - 허용 가능한 활성 이모지 종류 수의 단일 도메인 상수를 8로 변경한다.
- 수정: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
  - `GameManager.gameObject.scene`의 유효성 및 로드 상태를 검사한다.
  - 해당 씬의 루트 아래에 있는 활성·비활성 `ItemPickup`만 수집한다.
  - 기존 시작 로드아웃과 `EmojiCardData` 합산 및 실패 처리 흐름은 유지한다.
- 수정: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
  - 활성 8종 허용과 9종 거부의 순수 도메인 계약을 고정한다.
- 생성: `Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs`
  - 동일 씬 활성·비활성 픽업 포함, 다른 Additive 씬 픽업 제외, 유효하지 않은 씬 거부를 검증한다.
- 생성: `Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs.meta`
  - 신규 Unity 테스트 스크립트의 메타데이터다.

씬, 프리팹, `EmojiStartingLoadout.asset`, asmdef, 서드파티 파일은 변경하지 않는다.

## 실행 전 필수 게이트

- [ ] **Step 1: 작업 루트와 대상 브랜치를 확인한다**

Run:

```bash
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot rev-parse --show-toplevel
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot branch --show-current
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot status --short
```

Expected: 루트는 `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot`, 브랜치는 `codex/emoji-stage-capacity-fix`다. 기존 `.DS_Store`, `GW_Devpirot.slnx` 등 관련 없는 변경은 그대로 보존하고 이후 어떤 커밋에도 포함하지 않는다.

- [ ] **Step 2: Unity 전용 Editor와 MCP 대상을 고정한다**

`ProjectSettings/ProjectVersion.txt`의 `6000.3.19f1` Editor를 위 물리 경로로 열고, 프로젝트 하네스의 순서대로 `mcpforunity://custom-tools`, `mcpforunity://instances`, `set_active_instance`, `project/info`, `editor/state`를 확인한다.

Expected: exact `projectRoot`가 `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot`이고 대상 `Name@hash`가 고정되며 `ready_for_tools=true`다. 하나라도 충족하지 않으면 구현과 테스트를 시작하지 않는다.

### Task 1: 8종 허용 도메인 계약

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- Modify: `Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs`

- [ ] **Step 1: 활성 8종 허용 및 9종 거부 테스트를 작성한다**

기존 `Validate_ExceedsMaxEmojiTypes_ReturnsFalseWithError`를 다음 두 테스트로 교체한다.

```csharp
[Test]
public void Validate_EightActiveEmojiTypes_ReturnsTrue()
{
    var entries = new List<EmojiStageCapacityEntry>
    {
        new EmojiStageCapacityEntry(101, 5, 0),
        new EmojiStageCapacityEntry(102, 5, 0),
        new EmojiStageCapacityEntry(103, 5, 0),
        new EmojiStageCapacityEntry(104, 0, 1),
        new EmojiStageCapacityEntry(105, 0, 1),
        new EmojiStageCapacityEntry(106, 0, 1),
        new EmojiStageCapacityEntry(107, 0, 1),
        new EmojiStageCapacityEntry(108, 0, 1),
    };

    bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);

    Assert.IsTrue(isValid, error);
    Assert.IsEmpty(error);
}

[Test]
public void Validate_NineActiveEmojiTypes_ReturnsFalseWithError()
{
    var entries = new List<EmojiStageCapacityEntry>
    {
        new EmojiStageCapacityEntry(101, 5, 0),
        new EmojiStageCapacityEntry(102, 5, 0),
        new EmojiStageCapacityEntry(103, 5, 0),
        new EmojiStageCapacityEntry(104, 0, 1),
        new EmojiStageCapacityEntry(105, 0, 1),
        new EmojiStageCapacityEntry(106, 0, 1),
        new EmojiStageCapacityEntry(107, 0, 1),
        new EmojiStageCapacityEntry(108, 0, 1),
        new EmojiStageCapacityEntry(109, 0, 1),
    };

    bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);

    Assert.IsFalse(isValid);
    StringAssert.Contains("총 이모지 종류 수(9종)", error);
    StringAssert.Contains("최대 허용 수량(8종)", error);
}
```

- [ ] **Step 2: 대상 EditMode 테스트를 실행해 RED를 확인한다**

대상 MCP Test Runner에서 `EditMode`, test filter
`GW_Devpirot.Tests.EmojiStageCapacityRulesTests`를 실행한다.

동일 필터의 Unity Test Framework 명령 표현은 다음과 같다. MCP 바인딩을 대신하는 우회로 사용하지 말고, 대상 Editor가 위 게이트를 통과한 상태에서만 사용한다.

```bash
/Applications/Unity/Hub/Editor/6000.3.19f1/Unity.app/Contents/MacOS/Unity \
  -batchmode \
  -projectPath /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot \
  -runTests \
  -testPlatform EditMode \
  -testFilter GW_Devpirot.Tests.EmojiStageCapacityRulesTests \
  -testResults /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Temp/EmojiStageCapacityRulesTests-red.xml \
  -logFile /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Logs/EmojiStageCapacityRulesTests-red.log
```

Expected: `Validate_EightActiveEmojiTypes_ReturnsTrue`가 기존 `MaxEmojiTypes = 6` 때문에 FAIL하며, 9종 오류 메시지의 최대치 기대값 8도 FAIL한다. 결과 XML이 생성되고 테스트 실행 완료 기록이 있어야 RED 증거로 인정한다.

- [ ] **Step 3: 최대 활성 이모지 종류를 8로 변경한다**

`EmojiStageCapacityRules`의 상수 한 줄만 변경한다.

```csharp
public const int MaxEmojiTypes = 8;
```

`MaxStaticPlacementStartingType = 4`, `MaxStaticPlacementNewType = 9`,
`RequiredStartingTypeCount = 3`, `RequiredStartingAmountPerType = 5`와 `Validate()`의 검증 순서는 변경하지 않는다.

- [ ] **Step 4: 대상 EditMode 테스트를 다시 실행해 GREEN을 확인한다**

Run: Step 2와 같은 필터를 MCP Test Runner에서 실행한다. 명령 실행 시 결과 경로만 `Temp/EmojiStageCapacityRulesTests-green.xml`, 로그 경로만 `Logs/EmojiStageCapacityRulesTests-green.log`로 변경한다.

Expected: `GW_Devpirot.Tests.EmojiStageCapacityRulesTests` 전체 PASS. 기존 배치 상한, 중복 ID, 음수 수량, 시작 로드아웃 종류 수 테스트도 계속 PASS한다.

- [ ] **Step 5: 첫 번째 논리 단위를 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs \
  Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs
git diff --cached --check
git commit -m "수정: 이모지 8종 스테이지 허용"
```

Expected: 정확히 위 두 파일만 커밋되고 관련 없는 dirty 파일은 남아 있다.

### Task 2: 현재 게임 씬 한정 수집 계약

**Files:**
- Create: `Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs`
- Create: `Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs.meta`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`

- [ ] **Step 1: 씬 범위 수집 테스트 픽스처를 작성한다**

`GameManagerItemPickupSceneScopeTests.cs`를 생성한다. 테스트는 공개 런타임 API를 추가하지 않도록 `GameManager`의 비공개 정적 `CollectSceneItemPickups`를 리플렉션으로 호출한다.

```csharp
using System.Reflection;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameManager의 정적 ItemPickup 수집 범위를 현재 게임 씬으로 제한하는 계약 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class GameManagerItemPickupSceneScopeTests
    {
        private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        [Test]
        public void CollectSceneItemPickups_IncludesActiveAndInactivePickupsInTargetScene()
        {
            Scene scene = SceneManager.CreateScene("EmojiCapacity_Target");
            GameObject root = new GameObject("TargetRoot");
            SceneManager.MoveGameObjectToScene(root, scene);
            ItemPickup activePickup = new GameObject("ActivePickup").AddComponent<ItemPickup>();
            activePickup.transform.SetParent(root.transform);
            ItemPickup inactivePickup = new GameObject("InactivePickup").AddComponent<ItemPickup>();
            inactivePickup.transform.SetParent(root.transform);
            inactivePickup.gameObject.SetActive(false);

            try
            {
                ItemPickup[] result = InvokeCollectSceneItemPickups(scene, out string error);

                Assert.IsEmpty(error);
                CollectionAssert.AreEquivalent(
                    new[] { activePickup, inactivePickup },
                    result);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CollectSceneItemPickups_ExcludesPickupFromAnotherLoadedScene()
        {
            Scene targetScene = SceneManager.CreateScene("EmojiCapacity_TargetOnly");
            Scene otherScene = SceneManager.CreateScene("EmojiCapacity_Other");
            GameObject targetRoot = new GameObject("TargetRoot");
            GameObject otherRoot = new GameObject("OtherRoot");
            SceneManager.MoveGameObjectToScene(targetRoot, targetScene);
            SceneManager.MoveGameObjectToScene(otherRoot, otherScene);
            ItemPickup targetPickup = targetRoot.AddComponent<ItemPickup>();
            ItemPickup otherPickup = otherRoot.AddComponent<ItemPickup>();

            try
            {
                ItemPickup[] result = InvokeCollectSceneItemPickups(targetScene, out string error);

                Assert.IsEmpty(error);
                CollectionAssert.AreEquivalent(new[] { targetPickup }, result);
                CollectionAssert.DoesNotContain(result, otherPickup);
            }
            finally
            {
                Object.DestroyImmediate(targetRoot);
                Object.DestroyImmediate(otherRoot);
            }
        }

        [Test]
        public void CollectSceneItemPickups_InvalidScene_ReturnsError()
        {
            ItemPickup[] result = InvokeCollectSceneItemPickups(default, out string error);

            Assert.IsEmpty(result);
            StringAssert.Contains("검증 대상 씬", error);
        }

        private static ItemPickup[] InvokeCollectSceneItemPickups(Scene scene, out string error)
        {
            MethodInfo method = typeof(GameManager).GetMethod(
                "CollectSceneItemPickups",
                StaticPrivate);
            Assert.IsNotNull(method, "GameManager.CollectSceneItemPickups가 존재해야 합니다.");

            object[] arguments = { scene, string.Empty };
            var result = (ItemPickup[])method.Invoke(null, arguments);
            error = (string)arguments[1];
            return result;
        }
    }
}
```

신규 테스트 스크립트의 `.meta`는 다음 내용으로 추가한다.

```yaml
fileFormatVersion: 2
guid: dede812643d44f68a0846450c1a93c76
```

- [ ] **Step 2: 씬 범위 테스트를 실행해 RED를 확인한다**

대상 MCP Test Runner에서 `EditMode`, test filter
`GW_Devpirot.Tests.GameManagerItemPickupSceneScopeTests`를 실행한다.

Unity Test Framework 명령 표현:

```bash
/Applications/Unity/Hub/Editor/6000.3.19f1/Unity.app/Contents/MacOS/Unity \
  -batchmode \
  -projectPath /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot \
  -runTests \
  -testPlatform EditMode \
  -testFilter GW_Devpirot.Tests.GameManagerItemPickupSceneScopeTests \
  -testResults /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Temp/GameManagerItemPickupSceneScopeTests-red.xml \
  -logFile /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Logs/GameManagerItemPickupSceneScopeTests-red.log
```

Expected: `GameManager.CollectSceneItemPickups`가 아직 없어 세 테스트 모두
`GameManager.CollectSceneItemPickups가 존재해야 합니다.`로 FAIL한다. 결과 XML과 테스트 실행 완료 기록을 함께 확인한다.

- [ ] **Step 3: 현재 씬만 순회하는 최소 수집 메서드를 구현한다**

`GameManager.cs`에 `using UnityEngine.SceneManagement;`가 없다면 추가하고, 클래스의 내부 로직 영역에 다음 메서드를 추가한다.

```csharp
/// <summary>
/// [기능]: 지정한 로드 씬의 계층에서 활성·비활성 ItemPickup을 수집합니다.
/// [작성자]: 윤승종
/// </summary>
/// <param name="scene">수집할 게임 씬</param>
/// <param name="error">씬을 수집할 수 없을 때의 오류</param>
/// <returns>해당 씬 계층의 ItemPickup 배열</returns>
private static ItemPickup[] CollectSceneItemPickups(Scene scene, out string error)
{
    if (!scene.IsValid() || !scene.isLoaded)
    {
        error = "검증 대상 씬이 유효하지 않거나 로드되지 않았습니다.";
        return System.Array.Empty<ItemPickup>();
    }

    List<ItemPickup> pickups = new List<ItemPickup>();
    GameObject[] roots = scene.GetRootGameObjects();
    for (int i = 0; i < roots.Length; i++)
    {
        pickups.AddRange(roots[i].GetComponentsInChildren<ItemPickup>(true));
    }

    error = string.Empty;
    return pickups.ToArray();
}
```

이 메서드에는 `Object.FindObjectsByType`를 사용하지 않는다.

- [ ] **Step 4: 런타임 검증이 GameManager의 씬 수집 결과만 사용하도록 연결한다**

`ValidateItemAcquisitionConfiguration()`의 전역 검색 한 줄을 다음 흐름으로 교체한다.

```csharp
ItemPickup[] staticPickups = CollectSceneItemPickups(gameObject.scene, out string sceneError);
if (!string.IsNullOrEmpty(sceneError))
{
    error = sceneError;
    return false;
}

for (int i = 0; i < staticPickups.Length; i++)
{
    ItemPickup pickup = staticPickups[i];
    if (pickup == null)
    {
        continue;
    }

    ItemData itemData = pickup.ItemData;
    if (itemData == null &&
        pickup.ItemID > 0 &&
        NetworkManagerInjected != null &&
        NetworkManagerInjected.ItemDatabase != null)
    {
        itemData = NetworkManagerInjected.ItemDatabase.GetItem(pickup.ItemID);
    }

    if (itemData is EmojiCardData emojiCard)
    {
        int id = emojiCard.ID;
        int currentStarting = dict.TryGetValue(id, out var pair) ? pair.starting : 0;
        int currentStatic = dict.TryGetValue(id, out pair) ? pair.staticWorld : 0;
        dict[id] = (currentStarting, currentStatic + pickup.Amount);
    }
}
```

그 뒤의 `EmojiStageCapacityEntry` 생성과 `EmojiStageCapacityRules.Validate()` 호출은 변경하지 않는다. 유효하지 않은 씬은 빈 배치로 통과시키지 않고 즉시 실패시킨다.

- [ ] **Step 5: 씬 범위 테스트를 다시 실행해 GREEN을 확인한다**

Run: Step 2와 같은 필터를 MCP Test Runner에서 실행한다. 명령 실행 시 결과 경로만 `Temp/GameManagerItemPickupSceneScopeTests-green.xml`, 로그 경로만 `Logs/GameManagerItemPickupSceneScopeTests-green.log`로 변경한다.

Expected: 세 테스트 모두 PASS. 같은 씬의 비활성 픽업은 포함되고, 별도로 로드된 다른 씬의 픽업은 결과에 존재하지 않으며, 기본 `Scene`은 명시적 오류를 반환한다.

- [ ] **Step 6: 두 번째 논리 단위를 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/01_Managers/GameManager.cs \
  Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs \
  Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs.meta
git diff --cached --check
git commit -m "수정: 이모지 배치 검증을 현재 씬으로 한정"
```

Expected: 정확히 위 세 파일만 커밋되고 관련 없는 dirty 파일은 남아 있다.

### Task 3: 기존 GameScene 계약과 컴파일 회귀 확인

**Files:**
- Test: `Assets/_Game/Tests/EditMode/Items/EmojiStageCapacityValidatorTests.cs`
- Test: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`
- Test: `Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs`

- [ ] **Step 1: 세 관련 EditMode 픽스처를 함께 실행한다**

대상 MCP Test Runner에서 `EditMode`로 다음 세 픽스처를 실행한다.

```text
GW_Devpirot.Tests.EmojiStageCapacityRulesTests
GW_Devpirot.Tests.GameManagerItemPickupSceneScopeTests
GW_Devpirot.Tests.EmojiStageCapacityValidatorTests
```

Unity Test Framework 명령 표현:

```bash
/Applications/Unity/Hub/Editor/6000.3.19f1/Unity.app/Contents/MacOS/Unity \
  -batchmode \
  -projectPath /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot \
  -runTests \
  -testPlatform EditMode \
  -testFilter 'GW_Devpirot.Tests.(EmojiStageCapacityRulesTests|GameManagerItemPickupSceneScopeTests|EmojiStageCapacityValidatorTests)' \
  -testResults /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Temp/EmojiStageCapacityFix-EditMode.xml \
  -logFile /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/Logs/EmojiStageCapacityFix-EditMode.log
```

Expected: 세 픽스처 전체 PASS. `GameScene_StaticItemPickups_ComplyWithEmojiStageCapacityRules`가 갱신된 8종 제한으로 통과하고, 결과 XML에 failure가 없으며 테스트 실행 완료 로그가 존재한다.

- [ ] **Step 2: 대상 Unity Editor에서 컴파일을 확인한다**

대상 exact-match MCP의 스크립트 리컴파일 진입점을 실행하고 `editor/state`의 컴파일 완료를 기다린 뒤 Console Error를 조회한다.

Expected: 변경된 `GW_Devpirot.Main`과 `GW_Devpirot.EditMode.Tests` 어셈블리에 컴파일 오류가 0건이다. 다른 checkout이나 다른 Editor의 Console은 증거로 사용하지 않는다.

- [ ] **Step 3: 변경 범위와 포맷을 최종 확인한다**

```bash
git status --short
git diff --check
git diff --stat HEAD~2..HEAD
git diff HEAD~2..HEAD -- \
  Assets/_Game/Scripts/03_Player/Logic/EmojiStageCapacityRules.cs \
  Assets/_Game/Scripts/01_Managers/GameManager.cs \
  Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs \
  Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs \
  Assets/_Game/Tests/EditMode/GameManagerItemPickupSceneScopeTests.cs.meta
```

Expected: 구현 변경은 위 다섯 파일에 한정되고 trailing whitespace가 없다. 시작 로드아웃 수량 규칙, 종류별 정적 배치 상한, 씬·프리팹·에셋은 변경되지 않았다.

- [ ] **Step 4: 검증 경계를 완료 보고에 기록한다**

보고에는 변경 파일, 두 구현 커밋, Unity 컴파일 결과, 세 EditMode 픽스처 결과와 XML 경로를 포함한다. PlayMode, Fusion 멀티플레이 런타임, 시각 검증, Player Build, 외부 CI는 별도 요청이 없으므로 `not_run`으로 기록하고 통과로 표현하지 않는다.

## 자체 검토 결과

- 설계의 8종 허용은 Task 1의 RED/GREEN과 상수 최소 변경으로 연결했다.
- 9종 거부, 기존 3종×5개, 시작 종류 4개 상한, 신규 종류 9개 상한은 기존 픽스처 회귀 실행에 포함했다.
- 같은 씬의 활성·비활성 픽업 포함, 다른 로드 씬 제외, 유효하지 않은 씬 오류는 Task 2에서 각각 독립 테스트로 고정했다.
- `EmojiStageCapacityValidator` 재설계, 시작 로드아웃·씬 배치 변경, 공개 런타임 API 추가는 계획에 포함하지 않았다.
- 구현 단계, 타입, 메서드명, 필터, 명령, RED/GREEN 예상 결과와 커밋 allowlist를 서로 일치시켰다.
