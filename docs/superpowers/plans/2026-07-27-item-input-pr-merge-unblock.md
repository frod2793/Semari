# 아이템 입력 PR 병합 차단 해소 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 아이템 집기·수납·투척 변경의 PlayMode 검증을 유효하게 통과시키고, 관련 변경만 원격 PR로 게시하여 `dev`에 병합한다.

**Architecture:** 제품 코드는 현재 컴파일 및 정적 리뷰를 통과했으므로 기능 로직을 다시 설계하지 않는다. 병합을 막는 직접 원인은 Unity Test Framework 1.6.0의 `EditModePcHelper`가 `UniTask.ToCoroutine`이 반환하는 IEnumerator에서 C# iterator 상태 필드를 찾지 못하는 것이므로, `InventoryLogicPrecisionTest`의 비동기 테스트 진입점을 C# native iterator 어댑터로 감싼다. 검증과 Git 게시를 분리하고, 모든 Git 단계는 명시적인 파일 allowlist만 사용한다.

**Tech Stack:** Unity 6000.3.19f1, Unity Test Framework 1.6.0, UniTask, Fusion 2, VContainer, Unity MCP, Git, GitHub CLI

## Global Constraints

- 작업 루트는 linked worktree `/private/tmp/gw-gameplay-regression-fixes`이고 브랜치는 `agent/item-input-regression-fix`이다.
- Unity MCP는 `gw-gameplay-regression-fixes@3ef3074f6414e99f`, `projectRoot=/private/tmp/gw-gameplay-regression-fixes`, `ready_for_tools=true`를 매 검증 묶음 전에 다시 확인한다.
- 구현은 서브 에이전트가 수행하고, 메인 에이전트는 각 Task 뒤 정적 리뷰한다.
- 제품 동작 계약은 변경하지 않는다: 이모지만 자동 수집, 가치 아이템은 B 입력 없이는 수납 금지, 미소지 B 1.5초 유지, 소지 B 즉시 수납, 성공 뒤 B release 필요, 소지 E 투척, 소지 중 마우스 투척 금지, 카메라 pitch/yaw 정면 투척.
- `Packages/manifest.json`, `Packages/packages-lock.json`, asmdef, 씬, 프리팹, ThirdParty 파일은 변경하지 않는다.
- Player Build는 실행하지 않는다.
- `.vscode`, DOTween 예제, vendor `.unitypackage.meta`, `InitTestScene*.unity`, `.slnx`는 커밋하지 않는다.

---

## File Structure

- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
  - Unity Test Framework가 추적할 수 있는 native iterator 어댑터를 제공하고 이 fixture의 48개 `UniTask.ToCoroutine` 진입점을 감싼다.
- Modify only if a verified product defect appears: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
  - 현재 계약 구현을 유지한다. 테스트 assertion이 실제 제품 결함을 증명한 경우에만 별도 RED 증거 후 최소 수정한다.
- Existing feature files included in the final commit:
  - `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
  - `Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs`
  - `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
  - `Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs`
  - `Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs.meta`
  - `Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs`
  - `Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs.meta`
  - `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
  - `docs/superpowers/plans/2026-07-27-item-input-runtime-reliability.md`
  - `docs/superpowers/plans/2026-07-27-item-input-pr-merge-unblock.md`

---

### Task 1: UnityTest IEnumerator 호환 어댑터로 공통 픽스처 실패 제거

**Files:**
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs:44-114`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`의 48개 `=> UniTask.ToCoroutine(async () => ...)` 진입점

**Interfaces:**
- Consumes: `Cysharp.Threading.Tasks.UniTask`, `System.Func<UniTask>`
- Produces: `private static IEnumerator RunUnityTestAsync(System.Func<UniTask> asyncAction)`

- [ ] **Step 1: 현재 실패를 RED 증거로 고정**

Unity MCP에서 정확한 인스턴스를 고정한 후 다음을 실행한다.

```text
run_tests(
  mode="PlayMode",
  test_names="GW_Devpirot.Tests.InventoryLogicPrecisionTest",
  include_failed_tests=true,
  init_timeout=120000
)
```

Expected: 58 tests가 기능 assertion 이전에 `EditModePcHelper.SetEnumeratorPC`의 `NullReferenceException`으로 실패한다. 결과 XML의 stack trace에 `GetPCFieldInfo(enumerator).SetValue`가 포함되어야 한다.

- [ ] **Step 2: native iterator 어댑터를 추가**

`InventoryLogicPrecisionTest` 내부에 다음 메서드를 추가한다.

```csharp
/// <summary>
/// [기능]: UniTask coroutine을 Unity Test Framework가 상태를 추적할 수 있는 C# iterator로 감쌉니다.
/// [작성자]: 윤승종
/// [수정 날짜]: 2026-07-27
/// [마지막 수정 작성자]: 윤승종
/// [수정 내용]: Unity Test Framework 1.6.0의 IEnumerator PC 추적 호환성을 보장합니다.
/// </summary>
private static IEnumerator RunUnityTestAsync(System.Func<UniTask> asyncAction)
{
    IEnumerator coroutine = UniTask.ToCoroutine(asyncAction);
    while (coroutine.MoveNext())
    {
        yield return coroutine.Current;
    }
}
```

- [ ] **Step 3: SetUp과 TearDown을 native iterator로 전환**

두 진입점의 바깥 IEnumerator가 C# iterator가 되도록 다음 형태로 변경한다.

```csharp
[UnitySetUp]
public IEnumerator SetUp()
{
    yield return RunUnityTestAsync(async () =>
    {
        // 기존 SetUp 본문을 그대로 유지
    });
}

[UnityTearDown]
public IEnumerator TearDown()
{
    yield return RunUnityTestAsync(async () =>
    {
        // 기존 TearDown 본문을 그대로 유지
    });
}
```

- [ ] **Step 4: 46개 UnityTest 진입점을 동일한 native iterator 형태로 전환**

각 테스트의 assertion과 async 본문은 바꾸지 않고 바깥 진입점만 다음 형태로 변경한다.

```csharp
[UnityTest]
public IEnumerator Test_09_07B_HeldItem_StoreInBagPressed_StoresImmediately()
{
    yield return RunUnityTestAsync(async () =>
    {
        // 기존 테스트 본문을 그대로 유지
    });
}
```

완료 조건:

```bash
rg -n "=> UniTask\\.ToCoroutine" Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
```

Expected: 출력 없음.

- [ ] **Step 5: 소스 정적 검사**

```bash
git diff --check -- Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
rg -n "RunUnityTestAsync|\\[UnitySetUp\\]|\\[UnityTearDown\\]" Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
```

Expected: `git diff --check` 출력 없음. 어댑터 1개와 SetUp/TearDown 진입점이 검색된다.

- [ ] **Step 6: Unity 강제 컴파일**

정확한 MCP 인스턴스에서 `refresh_unity(mode="force", scope="scripts", compile="request", wait_for_ready=true)`를 실행하고 `editor/state`가 `ready_for_tools=true`가 된 뒤 Error Console을 읽는다.

Expected: compile 완료, Console Error 0.

- [ ] **Step 7: Task 1 커밋**

```bash
git add Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git diff --cached --check
git commit -m "테스트: UniTask PlayMode 실행 호환성 복구"
```

Expected: 테스트 파일 1개만 포함된 커밋.

---

### Task 2: 아이템 입력 기능 검증 게이트 통과

**Files:**
- Test: `Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs`
- Test: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Review: `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
- Review: `Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs`
- Review: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Review: `Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs`

**Interfaces:**
- Consumes: `BagStoreInputGate.Evaluate(bool releaseRequired, bool isPressed, bool wasPressed)`
- Produces: 유효한 EditMode 2/2 및 PlayMode 58/58 결과

- [ ] **Step 1: B release 게이트 EditMode 테스트 실행**

```text
run_tests(
  mode="EditMode",
  test_names="GW_Devpirot.Tests.BagStoreInputGateTests",
  include_details=true,
  include_failed_tests=true,
  init_timeout=30000
)
```

Expected: total=2, passed=2, failed=0. `total=0` 결과는 통과로 인정하지 않는다.

- [ ] **Step 2: InventoryLogicPrecisionTest 전체 fixture 실행**

```text
run_tests(
  mode="PlayMode",
  test_names="GW_Devpirot.Tests.InventoryLogicPrecisionTest",
  include_details=true,
  include_failed_tests=true,
  init_timeout=120000
)
```

Expected: total=58, passed=58, failed=0.

- [ ] **Step 3: 기능 assertion 실패를 분류**

`SetUp/TearDown`이 통과한 뒤 특정 기능 assertion만 실패하면 다음 기준으로 처리한다.

```text
제품 코드 결함:
- 보기만 해도 수납됨
- release 없이 다음 아이템 수납됨
- 소지 B가 수납하지 않음
- 소지 E가 투척하지 않음
- 마우스 Throw가 소지 아이템을 투척함
- 최종 속도가 카메라 pitch/yaw 정면과 불일치

테스트 전제 결함:
- Spawn 전 Networked property 접근
- Runner가 다른 GameManager 사용
- 조준 대상이 범위/LOS 밖
- 테스트 선택자가 total=0을 반환
```

제품 코드 결함이면 해당 assertion 하나를 RED로 보존하고 같은 구현 에이전트가 최소 수정한다. 테스트 전제 결함이면 제품 코드를 바꾸지 않고 fixture만 수정한다.

- [ ] **Step 4: 수정 발생 시 재검증**

수정한 assertion 하나를 먼저 실행하고, 통과 후 `InventoryLogicPrecisionTest` 전체 58개를 다시 실행한다.

Expected: 개별 total=1/passed=1, 전체 total=58/passed=58.

- [ ] **Step 5: 최종 컴파일과 Console 확인**

정확한 워크트리 Editor에서 강제 스크립트 컴파일 후 Error Console을 확인한다.

Expected: Console Error 0.

- [ ] **Step 6: 독립 최종 코드 리뷰**

메인 에이전트가 다음 계약을 정적으로 다시 검토한다.

```text
1. 자동 수집 분기는 EmojiCardData만 허용한다.
2. 미소지 B는 1.5초 타이머 만료 전에 TryStoreLoot를 호출하지 않는다.
3. 소지 B는 press edge에서만 즉시 TryStoreLoot를 호출한다.
4. 성공 뒤 release tick을 소비하고 다음 press를 허용한다.
5. 소지 중 Interact(E)만 HandleThrow를 호출한다.
6. 소지 중 Throw(마우스)는 HandleThrow를 호출하지 않는다.
7. OnDropped force는 Quaternion.Euler(Pitch, Yaw, 0) * Vector3.forward와 동일 방향이다.
```

Expected: Critical 0, Important 0.

---

### Task 3: 기능 변경만 선택 커밋

**Files:**
- Stage only: Global Constraints의 final commit allowlist
- Exclude: `.vscode/settings.json`
- Exclude: `Assets/Occlusionn/**`
- Exclude: `Assets/Photon/**/*.unitypackage.meta`
- Exclude: `Assets/ThirdParty/**`
- Exclude: `Assets/InitTestScene*.unity*`
- Exclude: `gw-gameplay-regression-fixes.slnx`

**Interfaces:**
- Consumes: Task 2의 compile Error 0, EditMode 2/2, PlayMode 58/58, 최종 리뷰 승인
- Produces: `agent/item-input-regression-fix`의 기능 커밋

- [ ] **Step 1: 명시적 allowlist만 stage**

```bash
git add \
  Assets/_Game/Scripts/02_Network/NetworkManager.cs \
  Assets/_Game/Scripts/03_Player/PlayerInputHandler.cs \
  Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs \
  Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs \
  Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs.meta \
  Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs \
  Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs.meta \
  Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs \
  docs/superpowers/plans/2026-07-27-item-input-runtime-reliability.md \
  docs/superpowers/plans/2026-07-27-item-input-pr-merge-unblock.md
```

- [ ] **Step 2: staged 범위 검증**

```bash
git diff --cached --name-status
git diff --cached --stat
git diff --cached --check
```

Expected: allowlist 외 경로가 없고 whitespace 오류가 없다.

- [ ] **Step 3: 기능 커밋**

Task 1 커밋에 이미 포함된 파일은 중복 변경이 없음을 확인한 뒤 남은 staged 변경을 커밋한다.

```bash
git commit -m "수정: 가치 아이템 수납 및 투척 입력 안정화"
```

Expected: 제품 코드, 관련 테스트, 계획 문서만 포함된다.

---

### Task 4: 원격 PR 생성 및 dev 병합

**Files:**
- No source modification

**Interfaces:**
- Consumes: 검증 완료된 `agent/item-input-regression-fix` 커밋
- Produces: 원격 PR과 `origin/dev` 병합 결과

- [ ] **Step 1: GitHub 인증과 원격 확인**

```bash
gh --version
gh auth status
git remote -v
git fetch origin dev
```

Expected: `gh` 인증 성공, 대상 저장소가 `frod2793/GW_Devpirot`, `origin/dev` 갱신 성공.

- [ ] **Step 2: 최신 dev 재기반 충돌 확인**

```bash
git merge-base --is-ancestor origin/dev HEAD
```

Expected: 종료 코드 0. 종료 코드 1이면 `origin/dev`를 feature branch에 일반 merge하고 충돌을 해결한 뒤 Task 2 검증을 전부 다시 실행한다. rebase와 force-push는 사용하지 않는다.

- [ ] **Step 3: feature branch push**

```bash
git push -u origin agent/item-input-regression-fix
```

Expected: 원격 tracking branch 생성 또는 fast-forward 갱신.

- [ ] **Step 4: ready PR 생성**

PR 제목:

```text
가치 아이템 수납 및 카메라 정면 투척 안정화
```

PR 본문:

```markdown
## 변경 내용
- 가치 아이템 B 수납 입력을 press/release 상태로 분리
- 소지 중 B 즉시 수납 및 미소지 B 1.5초 유지 수납 보장
- 소지 중 E 투척과 마우스 투척 차단 분리
- 카메라 pitch/yaw 정면 투척 보장
- 자동 수집을 이모지 아이템으로 제한
- Unity Test Framework와 UniTask PlayMode 실행 호환성 복구

## 검증
- Unity 6000.3.19f1 스크립트 컴파일, Console Error 0
- BagStoreInputGateTests: 2/2 통과
- InventoryLogicPrecisionTest: 58/58 통과
- 최종 정적 리뷰: Critical 0, Important 0

## 제외
- Player Build 미실행
- 무관한 Unity 생성 파일과 ThirdParty 변경 미포함
```

```bash
gh pr create \
  --repo frod2793/GW_Devpirot \
  --base dev \
  --head agent/item-input-regression-fix \
  --title "가치 아이템 수납 및 카메라 정면 투척 안정화" \
  --body-file /tmp/gw-item-input-pr.md
```

Expected: PR URL 반환.

- [ ] **Step 5: PR 상태 확인 후 merge**

```bash
gh pr checks --repo frod2793/GW_Devpirot <PR_NUMBER>
gh pr merge --repo frod2793/GW_Devpirot <PR_NUMBER> --merge --delete-branch
```

Expected: 필수 check가 모두 성공하고 PR이 `MERGED` 상태가 된다. check 실패 또는 pending이면 병합하지 않는다.

- [ ] **Step 6: 원격 dev 포함 관계 검증**

```bash
git fetch origin dev
git merge-base --is-ancestor <FEATURE_COMMIT> origin/dev
gh pr view --repo frod2793/GW_Devpirot <PR_NUMBER> --json state,mergedAt,mergeCommit,url
```

Expected: ancestor 검사 종료 코드 0, `state=MERGED`, `mergedAt`과 `mergeCommit` 존재.

- [ ] **Step 7: 워크트리 보존**

`/private/tmp/gw-gameplay-regression-fixes`는 harness 소유 경로이므로 자동 제거하지 않는다. 무관한 dirty 파일이 남아 있음을 최종 보고하고 branch/worktree 정리는 별도 사용자 요청으로 처리한다.

---

## Self-Review

- Spec coverage: 테스트 인프라 복구, 제품 계약 검증, 선택 커밋, PR, `dev` 병합, 원격 포함 관계 확인을 모두 Task에 연결했다.
- Placeholder scan: 구현 코드, 실행 명령, 예상 결과와 실패 시 분기가 모두 구체적으로 기재되어 있다.
- Type consistency: `RunUnityTestAsync(System.Func<UniTask>)`를 SetUp, TearDown, UnityTest에서 동일하게 사용한다.
- Scope control: 패키지 업그레이드와 asmdef 변경 없이 현재 Test Framework 1.6.0 호환만 복구한다.
