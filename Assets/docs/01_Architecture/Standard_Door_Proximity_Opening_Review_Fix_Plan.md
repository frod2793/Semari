# Standard Door Proximity Opening Review Fix Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 최신 `origin/dev`를 기준으로 일반문 근접 오픈 기능만 안전하게 복구하고, 잘못된 문 설정의 틱별 오류 반복과 씬 계약 테스트의 Editor 씬 상태 누수를 제거하며, 서버 판정·복제 상태 적용·late join 경로를 집중 검증한다.

**Architecture:** 기존 `codex/standard-door-proximity` 이력은 보존하고 백업 참조를 만든 뒤, 최신 `origin/dev`에서 별도 복구 브랜치와 linked worktree를 생성한다. 순수 거리·비트마스크 정책과 유효한 테스트는 커밋 또는 patch 단위로 선별하지만, `GameManager.cs`, `DoorTweenController.cs`, `GameScene.unity`는 최신 `dev` 상태 위에서 최소 변경으로 수동 재구현한다. 서버 어댑터는 검증 시 문별 고정 중심과 유효 비트를 한 번 캐시하고, 틱 경로는 캐시와 재사용 버퍼만 사용하며, 클라이언트는 복제된 마스크를 동일 적용 함수로 처리한다.

**Tech Stack:** Unity `6000.3.19f1`, C#/.NET, Photon Fusion `NetworkBehaviour`/`Networked`/`OnChangedRender`, DOTween, NUnit EditMode tests, UnityEditor `SceneSetup[]`, Unity MCP, Git linked worktree

---

## 0. 복구 범위와 성공 기준

### 현재 확인된 위험

- 기존 기능 브랜치는 `origin/dev`보다 21개 커밋 뒤이고 6개 커밋 앞이다.
- `5fcbbee7`의 `GameScene.unity`는 780줄 추가/770줄 삭제이며, 승인된 일반문 필드 외 `HighValueLoot`, `world_card`, UI Sprite 참조와 관련된 변경이 섞여 있다.
- 최신 `origin/dev`도 `GameManager.cs`, `DoorTweenController.cs`, `GameScene.unity`를 변경했으므로 기계적 rebase 또는 충돌 파일 전체 선택은 최신 변경을 잃을 수 있다.
- `ValidateStandardDoorConfiguration()`은 중심 조회 실패를 기록하고도 전체 구성을 유효로 유지하여, `UpdateStandardDoorOpenMask()`가 매 틱 `TryGetClosedWorldCenter()`를 다시 호출하고 동일 초기화 오류를 반복할 수 있다.
- `GameSceneStandardDoorContractTests`는 `OpenSceneMode.Single` 사용 전 전체 `SceneSetup[]`을 보존하지 않아 Untitled/additive 씬 상태를 잃는다.
- 기존 테스트는 순수 마스크와 적용 함수 중심이며, 실제 서버 플레이어 위치 수집, `OnChangedRender`, `Spawned()`의 late join 즉시 적용 경로를 직접 고정하지 않는다.
- 과거 batchmode 결과 `397/397`과 `Test run completed`는 참고 자료일 뿐, 최신 복구 linked worktree의 Unity MCP 검증 증거가 아니다.

### 변경 파일 지도

- Preserve only: 기존 `codex/standard-door-proximity` 브랜치와 worktree
- Create: 별도 백업 branch 또는 tag
- Create: 최신 `origin/dev` 기반 `codex/standard-door-proximity-review-fix` 브랜치와 별도 linked worktree
- Selectively recover:
  - `Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs`
  - `Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs.meta`
  - `Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs`
  - `Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs.meta`
  - `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs`
  - `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs.meta`
- Modify manually on latest `origin/dev`:
  - `Assets/_Game/Scripts/08_Props/DoorTweenController.cs`
  - `Assets/_Game/Scripts/01_Managers/GameManager.cs`
  - `Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs`
  - `Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs`
- Modify through Unity Editor/MCP only:
  - `Assets/_Game/Scenes/GameScene.unity`
- Preserve unchanged:
  - `VaultController`, 엘리베이터, `HighValueLoot`, `world_card`, UI Sprite, minimap
  - `Assets/ThirdParty`, `Packages`, 프리팹, 렌더링 설정
  - 원본 dirty worktree의 Unity 자동 생성 및 사용자 변경

### 완료 기준

- 복구 브랜치의 merge-base가 실행 시작 시점 최신 `origin/dev`다.
- 일반문 설정 기본 거리는 `3m`이고 정확한 일반문 7개만 기존 비트 순서로 연결된다.
- null 또는 초기 중심 취득 실패 문은 해당 비트만 닫히며 다른 문 판정을 막지 않는다.
- 잘못된 문은 검증 시 한 번만 로그를 남기고 틱 경로에서 초기화나 오류 로그를 반복하지 않는다.
- 서버 어댑터는 활성 플레이어의 유효한 PlayerObject 위치만 수집하고 기존 재사용 버퍼를 사용한다.
- `Spawned()`와 `OnChangedRender`가 같은 마스크 적용 경로를 사용하여 late join 및 후속 복제 상태를 반영한다.
- 씬 계약 테스트 전후 `EditorSceneManager.GetSceneManagerSetup()` 결과가 정확히 복원된다.
- 승인된 focused EditMode 테스트와 동일 복구 worktree의 Unity 컴파일·Console 검증이 통과한다.
- PlayMode, 멀티프로세스 네트워크, 시각 확인, Player Build, 외부 CI, 전체 EditMode 397개는 별도 요청이 없으면 `not_run`이다.

## Task 1: 최신 dev 기반 안전 복구 worktree와 Unity MCP 게이트

**Files:**
- Read: 원본 checkout의 `.agents/AGENTS.md`
- Read: `ProjectSettings/ProjectVersion.txt`
- Modify: none

- [ ] **Step 1: dirty 원본과 기존 기능 이력을 기록한다**

기존 worktree에서 읽기 전용으로 실행한다.

```bash
git status --short --branch
git rev-parse HEAD
git rev-parse origin/dev
git log --left-right --count origin/dev...HEAD
git merge-base origin/dev HEAD
git worktree list --porcelain
```

Expected: 기존 브랜치 HEAD `5fcbbee7`, 기록 시점 `origin/dev` `f36c78b9`, `ahead 6, behind 21`이 확인된다. 값이 갱신되었다면 새 SHA를 계획 실행 기록에 남기고 그 최신 `origin/dev`를 기준으로 한다. 어떤 dirty 파일도 stage, restore, clean, stash 하지 않는다.

- [ ] **Step 2: 기존 이력을 삭제하지 않는 백업 참조를 만든다**

```bash
git branch codex/backup-standard-door-proximity-5fcbbee7 5fcbbee7
git show-ref --verify refs/heads/codex/backup-standard-door-proximity-5fcbbee7
```

Expected: 백업 branch가 정확히 `5fcbbee7`을 가리킨다. 동일 이름이 이미 존재하면 대상 SHA가 동일한지 확인하고 재생성하지 않는다. history rewrite, 강제 rebase, reset, 기존 브랜치 삭제는 수행하지 않는다.

- [ ] **Step 3: 최신 origin/dev에서 별도 복구 worktree를 만든다**

```bash
git fetch origin dev
git worktree add \
  /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/standard-door-proximity-review-fix \
  -b codex/standard-door-proximity-review-fix origin/dev
```

Expected:

```text
branch: codex/standard-door-proximity-review-fix
HEAD: 실행 시점 최신 origin/dev와 동일
working tree: clean
```

기존 `/standard-door-proximity` worktree와 브랜치는 복구 PR 병합 및 사후 확인 전까지 제거하지 않는다.

- [ ] **Step 4: 복구 worktree의 실행 루트와 Unity 버전을 확정한다**

```bash
pwd -P
git rev-parse --show-toplevel
git rev-parse --git-dir
git rev-parse --git-common-dir
sed -n '1,20p' ProjectSettings/ProjectVersion.txt
```

Expected:

```text
execution_root_type: linked_worktree
physical projectRoot: /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/standard-door-proximity-review-fix
Unity version: 6000.3.19f1
```

- [ ] **Step 5: 전용 Unity Editor와 MCP identity를 규정 순서로 고정한다**

Unity `6000.3.19f1` Editor를 위 물리 `projectPath`로 하나만 실행한 뒤 MCP에서 다음 순서를 지킨다.

```text
1. read mcpforunity://custom-tools
2. read mcpforunity://instances
3. projectRoot exact match 후보 하나 선택
4. set_active_instance(exact Name@hash)
5. read project/info
6. read editor/state
7. ready_for_tools == true 확인
```

Expected: exact physical `projectRoot`, 정확한 `Name@hash`, `ready_for_tools=true`. endpoint/port는 충돌 근거가 없으면 `not_changed`다. exact 후보 부재, 중복 후보, ready false이면 구현을 중단하며 다른 Editor, checkout, 첫 인스턴스, batchmode로 우회하지 않는다.

- [ ] **Step 6: 원본 dirty 변경과 복구 worktree 경계를 다시 확인한다**

```bash
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/standard-door-proximity status --short
git -C /Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/standard-door-proximity-review-fix status --short
```

Expected: 원본 dirty 목록은 그대로 보존되고 복구 worktree는 clean이다.

## Task 2: 리뷰 회귀 테스트를 먼저 RED로 고정

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs`
- Recover if absent: `Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs`
- Recover if absent: `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs`

- [ ] **Step 1: 순수 정책과 기존 테스트 파일만 선별 복구한다**

최신 `dev`에 파일이 없다면 파일별로 가져오되 `GameManager.cs`, `DoorTweenController.cs`, `GameScene.unity`가 포함된 커밋 전체는 cherry-pick하지 않는다.

```bash
git checkout 9db3bd64 -- \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs.meta \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs.meta

git checkout 987e777c -- \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs.meta
```

Expected: allowlist 여섯 파일만 변경된다. `DoorTweenController.cs`는 이 단계에서 가져오지 않는다.

- [ ] **Step 2: 문별 검증 결과를 고정하는 실패 테스트를 작성한다**

`GameManagerStandardDoorTests`에 다음 이름과 시그니처의 테스트를 추가한다.

```csharp
[Test]
public void ValidateStandardDoorEntries_InvalidCenter_LogsOnceAndCachesInvalidEntry()

[Test]
public void CollectStandardDoorNearestDistances_InvalidCachedDoor_DoesNotRetryInitializationOrLog()

[Test]
public void CollectStandardDoorNearestDistances_NullEntry_DoesNotBlockOtherValidDoor()
```

테스트 seam은 다음 형태로 고정한다.

```csharp
private static bool[] ValidateStandardDoorEntries(
    IReadOnlyList<DoorTweenController> doors,
    Vector3[] closedWorldCenters)

private static void CollectStandardDoorNearestDistances(
    IReadOnlyList<Vector3> closedWorldCenters,
    IReadOnlyList<bool> validDoors,
    IReadOnlyList<Vector3> activePlayerPositions,
    List<float?> output)
```

기대 계약:

```text
invalid center: validDoors[index] == false, 검증 호출 중 해당 문 오류 1회
tick collection: invalid entry는 null, TryGetClosedWorldCenter 재호출 없음, 새 오류 로그 없음
null/invalid 한 항목: 다른 유효 문의 제곱거리 계산 계속
output: 호출자가 준 List를 Clear 후 재사용
```

`ValidateStandardDoorEntries` 자체는 Unity 로그를 직접 쓰지 않는 순수 seam으로 두고, 실제 1회 로그는 `ValidateStandardDoorConfiguration`이 최초 결과를 소비할 때만 발생시키도록 테스트를 분리한다. 테스트 대역을 위한 새 런타임 인터페이스나 문별 컴포넌트는 추가하지 않는다.

- [ ] **Step 3: 서버 어댑터와 late join/apply 경로의 실패 테스트를 작성한다**

Fusion `NetworkRunner`를 EditMode에서 억지로 구동하지 말고, 실제 어댑터가 사용할 순수 입력 경계를 검증한다.

```csharp
[Test]
public void CollectStandardDoorNearestDistances_TwoPlayers_UsesNearestSquaredDistancePerDoor()

[Test]
public void CalculateStandardDoorOpenMaskForServer_ValidPlayers_ProducesExpectedMask()

[Test]
public void ApplyStandardDoorOpenMask_SpawnedImmediate_AppliesReplicatedStateWithoutTween()

[Test]
public void ApplyStandardDoorOpenMask_OnChangedRender_AppliesReplicatedStateWithTween()
```

고정 seam:

```csharp
private static bool TryCalculateStandardDoorOpenMaskForServer(
    IReadOnlyList<Vector3> closedWorldCenters,
    IReadOnlyList<bool> validDoors,
    IReadOnlyList<Vector3> activePlayerPositions,
    float openDistance,
    List<float?> distanceBuffer,
    out uint mask,
    out string error)
```

`Spawned()`와 `OnStandardDoorOpenMaskChanged()`는 최종적으로 아래 동일 함수에 각각 `true`, `false`를 전달해야 한다.

```csharp
private static void ApplyStandardDoorOpenMask(
    IReadOnlyList<DoorTweenController> doors,
    uint openMask,
    bool immediate)
```

테스트에서 `Spawned()` 전체 네트워크 생명주기를 호출하지 않는다. 대신 두 진입점이 전달할 `immediate` 의미를 별도 명명 테스트로 고정하고, 정적 리뷰에서 실제 호출부를 확인한다. 실제 multi-runner late join 증거는 별도 승인 없이는 `not_run`이다.

- [ ] **Step 4: SceneManagerSetup 정확 복원 실패 테스트를 작성한다**

`GameSceneStandardDoorContractTests`의 자체 상태 구조체를 제거하고 다음 API를 사용한다.

```csharp
private SceneSetup[] m_previousSceneSetup;

[SetUp]
public void SetUp()
{
    m_previousSceneSetup = EditorSceneManager.GetSceneManagerSetup();
}

[TearDown]
public void TearDown()
{
    EditorSceneManager.RestoreSceneManagerSetup(m_previousSceneSetup);
}
```

다음 테스트를 추가한다.

```csharp
[Test]
public void GameSceneContract_RestoresExactSceneManagerSetup_AfterInspection()
```

테스트는 임시 저장된 additive 씬 2개를 열고 active/loaded 상태를 기록한 뒤 `GameScene` 계약 검사 helper를 호출하고, path·isLoaded·isActive 순서가 이전 `SceneSetup[]`과 동일한지 검증한다. Untitled 씬은 직접 경로 복원이 불가능하므로 테스트 시작 시 사용자 씬이 dirty이면 `Assert.Ignore`로 숨기지 말고 검사 전에 실패시켜 저장을 요구한다. 테스트가 만든 임시 씬 asset은 `finally`에서 삭제하고 기존 사용자 scene setup은 `TearDown`에서 복원한다.

- [ ] **Step 5: exact linked-worktree MCP로 RED를 확인한다**

MCP Test Runner에서 아래 fixture만 실행한다.

```text
GW_Devpirot.Tests.GameManagerStandardDoorTests
GW_Devpirot.Tests.GameSceneStandardDoorContractTests
```

Expected:

```text
FAIL: ValidateStandardDoorEntries 또는 TryCalculateStandardDoorOpenMaskForServer seam missing
FAIL: 기존 scene setup이 additive/active 상태까지 복원되지 않음
```

컴파일 자체가 실패하면 예상 누락 시그니처와 일치하는지 확인한다. unrelated 컴파일 오류이면 구현을 중단하고 보고한다.

- [ ] **Step 6: 테스트 커밋은 allowlist로만 만든다**

```bash
git add -- \
  Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs \
  Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs.meta \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs.meta \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs.meta
git diff --cached --check
git diff --cached --name-only
git commit -m "테스트: 일반문 근접 오픈 검수 회귀 고정"
```

Expected: 명시 파일 외 staged 파일 0개.

## Task 3: 최신 dev의 GameManager와 Door에 최소 복구 구현

**Files:**
- Modify: `Assets/_Game/Scripts/08_Props/DoorTweenController.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Test: `Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs`
- Test: `Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs`

- [ ] **Step 1: DoorTweenController에 고정 닫힘 중심만 수동 재구현한다**

최신 `origin/dev` 버전의 기존 DOTween 동작을 유지하고 다음 필드와 API만 추가한다.

```csharp
private Vector3 m_closedWorldCenter;

public bool TryGetClosedWorldCenter(out Vector3 center)
{
    if (!m_isInitialized && !TryInitialize())
    {
        center = default;
        return false;
    }

    center = m_closedWorldCenter;
    return true;
}
```

기존 `TryInitialize()`가 단일문 또는 양문 참조를 검증한 직후, 이동 전 닫힘 패널 위치로 중심을 한 번 계산한다.

```csharp
m_closedWorldCenter = m_doorType == DoorType.Single
    ? m_leftDoor.position
    : (m_leftDoor.position + m_rightDoor.position) * 0.5f;
```

기존 `Open`, `Close`, `SetOpen`, duration/ease/distance 동작과 로그 문구는 필요한 초기화 연계 외 변경하지 않는다.

- [ ] **Step 2: GameManager에 직렬화·네트워크 상태와 재사용 캐시를 추가한다**

최신 `dev`의 필드 배치를 보존하며 다음 최소 상태를 추가한다.

```csharp
[Header("일반문 근접 오픈")]
[SerializeField, Min(StandardDoorProximityRules.MinimumOpenDistance)]
private float m_standardDoorOpenDistance = 3f;
[SerializeField] private DoorTweenController[] m_standardDoors;

[Networked, OnChangedRender(nameof(OnStandardDoorOpenMaskChanged))]
public uint StandardDoorOpenMask { get; set; }

private readonly List<Vector3> m_standardDoorClosedWorldCenters =
    new List<Vector3>(StandardDoorProximityRules.MaxDoorCount);
private readonly List<bool> m_standardDoorValidEntries =
    new List<bool>(StandardDoorProximityRules.MaxDoorCount);
private readonly List<Vector3> m_standardDoorActivePlayerPositions =
    new List<Vector3>(16);
private readonly List<float?> m_standardDoorNearestPlayerSquaredDistances =
    new List<float?>(StandardDoorProximityRules.MaxDoorCount);
private bool m_hasValidatedStandardDoorConfiguration;
private bool m_isStandardDoorConfigurationValid;
```

고정 용량은 초기 용량일 뿐 플레이어 최대 수 정책을 새로 만들지 않는다. 매 틱 `new`, LINQ, 문자열 조합을 추가하지 않는다.

- [ ] **Step 3: 최초 검증에서 문별 중심과 유효 상태를 캐시한다**

`ValidateStandardDoorConfiguration()`은 null 배열과 32개 초과만 전체 실패로 처리한다. 배열 안 null 또는 초기화 실패는 해당 인덱스만 invalid로 캐시하고 다른 문은 계속 사용한다.

```csharp
m_standardDoorClosedWorldCenters.Clear();
m_standardDoorValidEntries.Clear();

for (int i = 0; i < m_standardDoors.Length; i++)
{
    DoorTweenController door = m_standardDoors[i];
    if (door == null || !door.TryGetClosedWorldCenter(out Vector3 center))
    {
        m_standardDoorClosedWorldCenters.Add(default);
        m_standardDoorValidEntries.Add(false);
        Debug.LogError($"[GameManager] {i}번 일반문 설정이 유효하지 않아 근접 판정에서 제외합니다.");
        continue;
    }

    m_standardDoorClosedWorldCenters.Add(center);
    m_standardDoorValidEntries.Add(true);
}
```

`m_hasValidatedStandardDoorConfiguration` 이후에는 재검증과 동일 로그를 반복하지 않는다. Door가 런타임에 교체되는 기능은 승인 범위가 아니므로 자동 재검증 API를 추가하지 않는다.

- [ ] **Step 4: 틱 경로는 캐시와 재사용 버퍼만 사용한다**

서버 진입점에서 활성 플레이어 목록을 버퍼에 채운다.

```csharp
m_standardDoorActivePlayerPositions.Clear();
foreach (PlayerRef player in Runner.ActivePlayers)
{
    NetworkObject playerObject = Runner.GetPlayerObject(player);
    if (playerObject != null && playerObject.IsValid)
    {
        m_standardDoorActivePlayerPositions.Add(playerObject.transform.position);
    }
}
```

그 뒤 `TryCalculateStandardDoorOpenMaskForServer(...)`를 호출한다. 이 함수는 `CollectStandardDoorNearestDistances(...)`로 문별 최소 제곱거리를 output 버퍼에 채우고 `StandardDoorProximityRules.TryCalculateOpenMask(...)`에 전달한다. invalid 문은 `null`, 유효 문인데 활성 플레이어가 없으면 `null`이며 둘 다 닫힘 비트가 된다.

```csharp
if (TryCalculateStandardDoorOpenMaskForServer(
        m_standardDoorClosedWorldCenters,
        m_standardDoorValidEntries,
        m_standardDoorActivePlayerPositions,
        m_standardDoorOpenDistance,
        m_standardDoorNearestPlayerSquaredDistances,
        out uint calculatedMask,
        out string error))
{
    if (StandardDoorProximityRules.ShouldWriteNetworkMask(
            Runner.IsServer, StandardDoorOpenMask, calculatedMask))
    {
        StandardDoorOpenMask = calculatedMask;
    }
}
else
{
    Debug.LogError($"[GameManager] 일반문 비트마스크 계산 실패: {error}");
}
```

검증된 고정 배열과 양수 거리에서는 계산 실패가 반복될 수 없도록 최초 검증에서 길이·거리 계약을 막는다. 틱별 정상 경로에는 로그가 없다.

- [ ] **Step 5: Spawned와 OnChangedRender 적용 경로를 연결한다**

```csharp
public override void Spawned()
{
    // 최신 dev의 기존 Spawned 로직 유지
    ValidateStandardDoorConfiguration();
    ApplyStandardDoorOpenMask(m_standardDoors, StandardDoorOpenMask, true);
}

public void OnStandardDoorOpenMaskChanged()
{
    ApplyStandardDoorOpenMask(m_standardDoors, StandardDoorOpenMask, false);
}
```

서버의 `FixedUpdateNetwork()`에서만 `UpdateStandardDoorOpenMask()`를 호출한다. `Spawned()`의 `immediate=true`는 late join 시 현재 복제 상태를 즉시 맞추며, 이후 `OnChangedRender`는 기존 Tween으로 전환한다.

- [ ] **Step 6: focused 테스트를 GREEN으로 확인한다**

exact MCP instance에서 다음 fixture를 실행한다.

```text
GW_Devpirot.Tests.StandardDoorProximityRulesTests
GW_Devpirot.Tests.DoorTweenControllerProximityTests
GW_Devpirot.Tests.GameManagerStandardDoorTests
```

Expected: 모두 PASS, `Test run completed`, unexpected Console Error 0.

- [ ] **Step 7: 코드 커밋을 allowlist로만 만든다**

```bash
git add -- \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs \
  Assets/_Game/Scripts/08_Props/StandardDoorProximityRules.cs.meta \
  Assets/_Game/Scripts/08_Props/DoorTweenController.cs \
  Assets/_Game/Scripts/01_Managers/GameManager.cs \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs \
  Assets/_Game/Tests/EditMode/StandardDoorProximityRulesTests.cs.meta \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs \
  Assets/_Game/Tests/EditMode/DoorTweenControllerProximityTests.cs.meta \
  Assets/_Game/Tests/EditMode/GameManagerStandardDoorTests.cs
git diff --cached --check
git diff --cached --name-only
git commit -m "수정: 일반문 근접 판정 검수 지적 해결"
```

Expected: 코드·대상 테스트 외 staged 파일 0개.

## Task 4: 최신 origin/dev GameScene에 일반문 필드만 Editor로 적용

**Files:**
- Modify through Unity Editor/MCP only: `Assets/_Game/Scenes/GameScene.unity`
- Modify: `Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs`

- [ ] **Step 1: 씬 변경 전 의미 계약과 오염 방지 기준을 기록한다**

최신 `origin/dev`의 씬에서 다음 항목을 읽기 전용으로 캡처한다.

```bash
git diff --no-index \
  <(git show origin/dev:Assets/_Game/Scenes/GameScene.unity) \
  Assets/_Game/Scenes/GameScene.unity
```

셸 process substitution이 지원되지 않는 환경에서는 `git show` 결과를 repo 밖 임시 파일에 저장해 비교한다. 변경 전 기준으로 다음 키워드의 개수와 관련 객체 fileID를 기록한다.

```bash
rg -n "HighValueLoot|world_card|m_Sprite:|Minimap|mini[Mm]ap" Assets/_Game/Scenes/GameScene.unity
```

Expected: 작업 시작 전 복구 씬은 `origin/dev`와 동일하다.

- [ ] **Step 2: Unity Editor/MCP로 GameManager 두 필드만 설정한다**

대상 exact MCP instance에서 `GameScene`을 열고 `GameManager` fileID `328666925`를 확인한다. SerializedObject 또는 지원되는 Unity MCP 직렬화 도구로 다음만 설정한다.

```text
m_standardDoorOpenDistance = 3
m_standardDoors.Array.size = 7
[0] DoorTweenController fileID 64560826
[1] DoorTweenController fileID 349714532
[2] DoorTweenController fileID 387995571
[3] DoorTweenController fileID 717457138
[4] DoorTweenController fileID 786942812
[5] DoorTweenController fileID 1003791507
[6] DoorTweenController fileID 1879261905
```

각 참조가 `DoorTweenController`이고 `VaultController`가 아니며 금고/엘리베이터가 제외됐는지 확인한 뒤 Unity Editor에서 씬을 저장한다. YAML 직접 편집은 금지한다.

- [ ] **Step 3: 씬 계약 테스트를 exact setup 복원 방식으로 GREEN 처리한다**

`GameSceneStandardDoorContractTests`는 두 직렬화 계약을 유지한다.

```csharp
GameScene_GameManagerHasThreeMeterStandardDoorDistance()
GameScene_GameManagerReferencesExactlySevenExpectedStandardDoors()
```

공통 검사 helper는 `EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single)`로 대상 씬을 열되, fixture의 `SetUp/TearDown`이 `SceneSetup[]` 전체를 저장·복원한다. `Object.FindFirstObjectByType<GameManager>()`가 다른 additive 씬 객체를 잡지 않도록 열린 GameScene의 root 하위에서 GameManager를 찾는다.

- [ ] **Step 4: 씬 diff가 두 직렬화 필드만 의미적으로 변경했는지 검사한다**

```bash
git diff --stat -- Assets/_Game/Scenes/GameScene.unity
git diff --word-diff=porcelain -- Assets/_Game/Scenes/GameScene.unity
git diff -- Assets/_Game/Scenes/GameScene.unity
rg -n "HighValueLoot|world_card|m_Sprite:|Minimap|mini[Mm]ap" Assets/_Game/Scenes/GameScene.unity
```

Expected:

- 승인된 `m_standardDoorOpenDistance`와 `m_standardDoors` 블록 외 무관 serialized field 변화 0.
- `HighValueLoot`/`world_card` 객체 추가·삭제 0.
- UI `m_Sprite` 참조 null 전환 0.
- minimap 객체·컴포넌트·참조 변화 0.
- 대규모 reserialization 또는 순서 churn 0.

무관 diff가 한 줄이라도 있으면 씬 파일을 수동 복구하지 않는다. 복구 worktree의 씬 변경만 폐기하고 최신 `origin/dev` 씬을 다시 가져온 뒤 Editor 직렬화 작업을 반복한다. 원본 dirty worktree에는 어떤 명령도 적용하지 않는다.

- [ ] **Step 5: 씬 계약 focused 테스트를 실행한다**

exact MCP instance에서 실행한다.

```text
GW_Devpirot.Tests.GameSceneStandardDoorContractTests
```

Expected: 거리, 7개 참조, exact scene setup 복원 테스트 모두 PASS, `Test run completed`.

- [ ] **Step 6: 씬 커밋을 allowlist로만 만든다**

```bash
git add -- \
  Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Tests/EditMode/GameSceneStandardDoorContractTests.cs
git diff --cached --check
git diff --cached --name-only
git diff --cached --stat
git commit -m "설정: 최신 게임 씬에 일반문 근접 오픈 연결"
```

Expected: 두 파일 외 staged 파일 0개이며 씬 diff에 무관 churn이 없다.

## Task 5: 승인 범위 검증, 독립 리뷰, PR 사전 점검

**Files:**
- Modify: none unless an independent review finding requires a separately approved fix

- [ ] **Step 1: MCP identity와 컴파일 상태를 최종 재확인한다**

다음 순서를 다시 수행한다.

```text
1. read mcpforunity://custom-tools
2. read mcpforunity://instances
3. set_active_instance(exact recovery Name@hash)
4. read project/info
5. read editor/state
6. ready_for_tools == true 확인
7. Unity refresh/compile 요청
8. editor/state에서 isCompiling == false 확인
9. Console Error 조회
```

Expected: 복구 linked worktree exact match, compile 완료, 대상 변경에서 발생한 Console Error 0. 다른 Editor 결과는 증거로 사용하지 않는다.

- [ ] **Step 2: 승인된 focused EditMode 테스트만 실행한다**

```text
GW_Devpirot.Tests.StandardDoorProximityRulesTests
GW_Devpirot.Tests.DoorTweenControllerProximityTests
GW_Devpirot.Tests.GameManagerStandardDoorTests
GW_Devpirot.Tests.GameSceneStandardDoorContractTests
```

Expected: 모든 focused test PASS 및 `Test run completed`. 과거 `397/397` 결과를 이번 통과로 재사용하지 않는다. 전체 EditMode 397개, PlayMode, 멀티프로세스 네트워크, 실제 late join, 시각 확인, Player Build, 외부 CI는 현재 승인 범위 밖이므로 `not_run`으로 보고한다.

- [ ] **Step 3: 최신 origin/dev 기반과 충돌 가능성을 점검한다**

```bash
git fetch origin dev
git merge-base --is-ancestor origin/dev HEAD
git log --left-right --count origin/dev...HEAD
git diff --check origin/dev...HEAD
git diff --name-status origin/dev...HEAD
git diff --stat origin/dev...HEAD
git merge-tree "$(git merge-base HEAD origin/dev)" HEAD origin/dev
```

Expected: 실행 직전 `origin/dev`가 HEAD의 ancestor이고 behind 수가 `0`이다. 실행 중 `origin/dev`가 진전하여 behind가 생겼다면 기존 복구 worktree를 강제 rebase하지 않는다. 새 임시 integration branch/worktree를 최신 `origin/dev`에서 만들고 복구 커밋을 순서대로 cherry-pick한 뒤, `GameManager.cs`, `DoorTweenController.cs`, `GameScene.unity` 충돌은 최신 `dev` 기준으로 다시 수동 적용하고 focused 검증을 반복한다.

- [ ] **Step 4: 오염과 dirty 보존을 독립 정적 리뷰한다**

리뷰어는 다음을 파일별로 확인한다.

```text
GameManager.cs:
- 서버만 마스크 계산/쓰기
- invalid 문 캐시 후 틱별 TryGetClosedWorldCenter 재호출 없음
- null/invalid 문이 다른 문 판정을 막지 않음
- 틱별 LINQ/new/log 없음
- Spawned immediate=true, OnChangedRender immediate=false

DoorTweenController.cs:
- 닫힘 중심이 패널 이동 전 한 번만 계산됨
- 기존 DOTween 연출 및 설정 유지

GameScene.unity:
- 최신 dev 씬 기반
- 거리 3, 정확한 7개 참조 외 무관 변경 없음
- HighValueLoot/world_card/UI Sprite/minimap 변화 없음

Tests:
- SceneManagerSetup 전체 복원
- focused seam이 구현 내부를 복제하지 않고 계약을 검증
```

또한 기존 원본 dirty worktree의 `git status --short`가 Task 1 기록과 동일한지 확인한다.

- [ ] **Step 5: PR 생성 전 커밋과 allowlist를 점검한다**

```bash
git status --short
git log --oneline origin/dev..HEAD
git diff --name-only origin/dev...HEAD
git diff --check origin/dev...HEAD
```

Expected: 복구 worktree clean, 계획된 커밋 단위만 존재, 문서·정책·코드·테스트·씬 allowlist 외 파일 0개.

권장 커밋 단위:

```text
테스트: 일반문 근접 오픈 검수 회귀 고정
수정: 일반문 근접 판정 검수 지적 해결
설정: 최신 게임 씬에 일반문 근접 오픈 연결
```

- [ ] **Step 6: PR 사전 보고에 검증 경계를 명시한다**

PR 본문과 사용자 보고에 다음을 구분한다.

```text
passed:
- exact recovery linked-worktree Unity compile
- Console Error 0
- 네 focused EditMode fixture
- scene semantic diff/allowlist
- independent static review

not_run:
- full EditMode 397
- PlayMode
- multi-process Fusion
- runtime/visual door proximity
- actual late join
- Player Build
- external CI
```

복구 PR이 병합되고 `dev`에서 커밋·씬 계약·컴파일 상태가 확인되기 전에는 기존 `codex/standard-door-proximity` 브랜치, 백업 참조, 기존 worktree를 삭제하지 않는다.

## Self-review 결과

- P1 씬 오염은 최신 `origin/dev` 기반 복구 브랜치와 Unity Editor의 두 필드 재적용, 의미 diff allowlist로 차단했다.
- P1 로그 반복은 최초 문별 중심/유효성 캐시와 틱 경로의 순수 재사용 버퍼로 차단했다.
- P2 씬 상태 누수는 `GetSceneManagerSetup`/`RestoreSceneManagerSetup` 전체 복원 테스트로 고정했다.
- 서버 플레이어 수집, 마스크 계산, Spawned immediate 적용, OnChangedRender tween 적용 경계를 focused 테스트 및 정적 호출부 검토로 포함했다.
- history rewrite, 기존 dirty 변경 손상, 직접 YAML 편집, 원본 branch/worktree 조기 삭제를 모두 금지했다.
- 검증 범위는 기존 승인된 focused EditMode와 compile/Console로 제한하고 나머지를 `not_run`으로 명시했다.
- 미정 표기, 임의 확장, 새 네트워크 컴포넌트, 문별 설정 기능은 포함하지 않았다.
