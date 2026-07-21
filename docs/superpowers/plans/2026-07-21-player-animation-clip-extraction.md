# Player Animation Clip Extraction Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `PlayerAnimator.controller`가 실제 참조하는 FBX 내 애니메이션 클립만 독립 `.anim` 파일로 추출한다.

**Architecture:** Editor 전용 추출기가 Animator Controller의 Layer, 하위 StateMachine, BlendTree를 재귀 순회해 고유 FBX 클립을 수집한다. 생성 단계는 모든 대상과 출력 경로를 먼저 검증한 뒤 복제본을 일괄 생성하며, 실패 시 이번 실행에서 만든 에셋만 롤백한다. 기존 Controller와 Prefab 참조는 변경하지 않는다.

**Tech Stack:** Unity 6000.3.19f1, UnityEditor.Animations, AssetDatabase, NUnit EditMode Tests

---

### Task 1: 참조 클립 수집 계약 작성

**Files:**
- Create: `Assets/_Game/Tests/EditMode/PlayerAnimationClipExtractorTests.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerAnimationClipExtractorTests.cs.meta`
- Create: `Assets/_Game/Scripts/Editor/PlayerAnimationClipExtractor.cs`
- Create: `Assets/_Game/Scripts/Editor/PlayerAnimationClipExtractor.cs.meta`

- [ ] **Step 1: 실패하는 재귀 수집 테스트 작성**

테스트에서 임시 `AnimatorController`, 직접 연결 클립, 중첩 `BlendTree`, 중복 참조 클립을 만든다. `PlayerAnimationClipExtractor.CollectReferencedClips(controller)`의 결과가 참조된 고유 클립만 포함하고 같은 인스턴스를 한 번만 반환하는지 검증한다. `TearDown`에서 `Assets/__PlayerAnimationClipExtractorTests` 폴더를 삭제한다.

```csharp
[Test]
public void CollectReferencedClips_TraversesNestedBlendTreesAndDeduplicates()
{
    AnimationClip idle = CreateClip("Idle");
    AnimationClip run = CreateClip("Run");
    BlendTree nested = CreateBlendTree(run);
    BlendTree root = CreateBlendTree(idle, nested, run);
    AnimatorController controller = CreateController(root, idle);

    IReadOnlyList<AnimationClip> result =
        PlayerAnimationClipExtractor.CollectReferencedClips(controller);

    CollectionAssert.AreEquivalent(new[] { idle, run }, result);
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Unity EditMode에서 `GW_Devpirot.Tests.PlayerAnimationClipExtractorTests`를 실행한다.

Expected: `PlayerAnimationClipExtractor`가 아직 구현되지 않아 컴파일 실패 또는 테스트 실패.

- [ ] **Step 3: 최소 재귀 수집 구현**

`PlayerAnimationClipExtractor`에 다음 API를 구현한다.

```csharp
internal static IReadOnlyList<AnimationClip> CollectReferencedClips(
    AnimatorController controller)
```

각 Layer의 루트 StateMachine부터 `states`와 `stateMachines`를 순회한다. `AnimationClip`은 `HashSet<AnimationClip>`에 추가하고, `BlendTree.children[].motion`은 재귀 순회한다. null Motion은 오류 목록에 추가하지 않고 건너뛰되, Controller 자체가 null이면 `ArgumentNullException`을 던진다.

- [ ] **Step 4: 수집 테스트 통과 확인**

동일 EditMode 테스트를 다시 실행한다.

Expected: 1 test passed, 0 failed.

### Task 2: 안전한 출력 경로와 원자적 추출 구현

**Files:**
- Modify: `Assets/_Game/Scripts/Editor/PlayerAnimationClipExtractor.cs`
- Modify: `Assets/_Game/Tests/EditMode/PlayerAnimationClipExtractorTests.cs`

- [ ] **Step 1: 파일명과 FBX 필터 실패 테스트 작성**

다음 계약을 테스트한다.

```csharp
[Test]
public void BuildExtractionPlan_IncludesOnlyFbxSubAssetsAndCreatesUniqueNames()
{
    // 같은 이름의 두 FBX 서브에셋과 독립 .anim을 입력한다.
    // 결과에는 FBX 두 개만 존재해야 한다.
    // 출력명은 중복되지 않고 모두 .anim 확장자여야 한다.
}
```

테스트용 FBX 생성은 하지 않는다. 프로젝트의 실제 Controller에서 수집한 클립 중 `AssetDatabase.GetAssetPath(clip)`이 `.fbx`로 끝나는 클립을 fixture로 사용하고, 이름 결정 함수에는 동일한 가상 원본 경로 두 개를 직접 전달한다.

- [ ] **Step 2: 새 테스트 실패 확인**

Unity EditMode에서 테스트 클래스를 실행한다.

Expected: `BuildExtractionPlan` 또는 이름 결정 API가 없어 실패.

- [ ] **Step 3: 추출 계획과 생성 로직 구현**

다음 상수를 사용한다.

```csharp
private const string ControllerPath =
    "Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller";
private const string OutputFolder =
    "Assets/_Game/Art_2D/Animations/Player/Extracted";
```

`AssetDatabase.GetAssetPath(clip)`이 `.fbx`인 클립만 대상으로 삼는다. 파일명에서 `/ \\ : * ? \" < > |`를 `_`로 치환한다. 동일 이름이 충돌하면 `<FBX파일명>_<클립명>.anim`, 추가 충돌은 `_2`, `_3` 순으로 정한다. 출력 폴더가 이미 존재하거나 생성 예정 경로 중 하나가 이미 존재하면 아무 파일도 만들지 않고 실패한다.

각 클립은 아래 순서로 생성한다.

```csharp
AnimationClip clone = Object.Instantiate(source);
clone.name = source.name;
AssetDatabase.CreateAsset(clone, destinationPath);
```

예외가 발생하면 이번 실행에서 기록한 생성 경로만 `AssetDatabase.DeleteAsset`으로 역순 삭제하고 예외를 다시 던진다. 성공 시 `AssetDatabase.SaveAssets()`와 `AssetDatabase.Refresh()`를 호출한다.

- [ ] **Step 4: 메뉴 진입점 추가**

다음 메뉴를 추가한다.

```csharp
[MenuItem("Tools/GW/Extract Used Player Animation Clips")]
private static void ExtractUsedPlayerAnimationClips()
```

성공 로그에는 Controller 경로, 출력 폴더, 생성 개수를 포함한다. 실패 로그에는 예외 전체를 남기고 다시 던져 자동화 호출이 실패를 감지하게 한다.

- [ ] **Step 5: 전체 추출기 테스트 통과 확인**

Unity EditMode에서 `GW_Devpirot.Tests.PlayerAnimationClipExtractorTests`를 실행한다.

Expected: 모든 테스트 passed, 0 failed.

### Task 3: 실제 사용 클립 추출 및 결과 검증

**Files:**
- Create: `Assets/_Game/Art_2D/Animations/Player/Extracted/*.anim`
- Create: `Assets/_Game/Art_2D/Animations/Player/Extracted/*.anim.meta`

- [ ] **Step 1: 추출 전 변경 범위 기록**

`git status --short`와 다음 대상의 해시를 기록한다.

```bash
git hash-object Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller
git hash-object Assets/_Game/Prefabs/Players/Player_Cat.prefab
git hash-object Assets/_Game/Prefabs/Players/Player_Dog.prefab
```

- [ ] **Step 2: Unity 메뉴 실행**

Unity MCP의 `execute_menu_item`으로 다음 메뉴를 실행한다.

```text
Tools/GW/Extract Used Player Animation Clips
```

Expected: Console에 추출 성공 로그와 생성 개수가 출력되고 `Extracted` 폴더에 동일 개수의 `.anim` 파일이 생성됨.

- [ ] **Step 3: 원본과 추출본 동등성 검사**

Editor 검사 코드에서 원본-출력 쌍마다 다음을 비교한다.

```csharp
Assert.AreEqual(source.length, extracted.length);
Assert.AreEqual(source.frameRate, extracted.frameRate);
Assert.AreEqual(
    AnimationUtility.GetCurveBindings(source).Length,
    AnimationUtility.GetCurveBindings(extracted).Length);
Assert.AreEqual(
    AnimationUtility.GetObjectReferenceCurveBindings(source).Length,
    AnimationUtility.GetObjectReferenceCurveBindings(extracted).Length);
```

또한 `AnimationUtility.GetAnimationClipSettings`의 `loopTime`, `loopBlend`, `loopBlendOrientation`, `loopBlendPositionY`, `loopBlendPositionXZ`가 동일한지 확인한다.

- [ ] **Step 4: 기존 참조 무변경 확인**

Task 3 Step 1의 세 파일 해시가 그대로인지 확인하고, `git diff --name-only`에 Controller와 두 플레이어 Prefab이 새로 나타나지 않았는지 확인한다.

- [ ] **Step 5: Unity Console 확인**

컴파일 완료를 기다린 뒤 Unity Console의 신규 error를 확인한다.

Expected: 추출 작업으로 발생한 컴파일 및 에셋 임포트 오류 0건.

### Task 4: 일회성 도구 제거 및 산출물 커밋

**Files:**
- Delete: `Assets/_Game/Scripts/Editor/PlayerAnimationClipExtractor.cs`
- Delete: `Assets/_Game/Scripts/Editor/PlayerAnimationClipExtractor.cs.meta`
- Delete: `Assets/_Game/Tests/EditMode/PlayerAnimationClipExtractorTests.cs`
- Delete: `Assets/_Game/Tests/EditMode/PlayerAnimationClipExtractorTests.cs.meta`
- Keep: `Assets/_Game/Art_2D/Animations/Player/Extracted/`

- [ ] **Step 1: 일회성 소스와 테스트 제거**

추출 성공과 동등성 검증 이후 추출기 및 전용 테스트 파일만 삭제한다. 기존 파일은 삭제하지 않는다.

- [ ] **Step 2: Unity 재임포트 및 Console 확인**

AssetDatabase refresh 후 컴파일 완료를 기다린다.

Expected: 신규 error 0건.

- [ ] **Step 3: 최종 범위 검사**

`git status --short`에서 이번 작업의 새 파일이 설계/계획 문서와 `Extracted` 폴더로 제한되는지 확인한다. 기존 사용자 변경은 별도로 남아 있어야 한다. `git diff --check`를 실행한다.

- [ ] **Step 4: 추출 산출물 커밋**

추출된 `.anim`, `.meta`, 폴더 메타와 이 계획 문서만 명시적으로 스테이징한다.

```bash
git add docs/superpowers/plans/2026-07-21-player-animation-clip-extraction.md
git add Assets/_Game/Art_2D/Animations/Player/Extracted.meta
git add Assets/_Game/Art_2D/Animations/Player/Extracted
git commit -m "에셋: 플레이어 사용 애니메이션 클립 추출"
```
