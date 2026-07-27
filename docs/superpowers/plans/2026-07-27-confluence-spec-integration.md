# Confluence Spec Integration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 네 정합성 브랜치를 순서대로 통합하고 GameScene 단일 수정으로 test mode, desk light, round/audio 직렬화를 완성한다.

**Architecture:** 기능 브랜치는 코드·데이터 계약만 제공하고 통합 브랜치가 충돌 해결과 씬 composition을 소유한다. Unity 씬 변경은 exact-match 전용 Editor/MCP에서 한 번 저장한다.

**Tech Stack:** Git worktree, Unity 6000.3.19f1, Unity MCP, C#, Photon Fusion, VContainer, NUnit

## Global Constraints

- Branch: `codex/confluence-spec-integration`
- Merge order: docs baseline → object → interaction → audio → round → integration.
- Only this branch may modify `Assets/_Game/Scenes/GameScene.unity`.
- GameScene changes are limited to test mode false, desk light placement, serialized round/audio wiring.
- Do not add the excluded 22-emoji expansion.
- Preserve unrelated changes; stage explicit allowlists.
- Unity Editor/MCP gate requires exact physical `projectRoot`, exact `Name@hash`, and `ready_for_tools=true`.
- Tests/runtime/build run only with explicit current authorization; compile errors must still be checked for code changes.

---

### Task 1: 통합 워크트리와 병합 전 게이트

**Files:**
- Inspect: `.agents/AGENTS.md`
- Inspect: `.agents/config/project-profile.conf`
- Inspect: `ProjectSettings/ProjectVersion.txt`

**Interfaces:**
- Consumes: committed docs baseline and four reviewed feature branch heads
- Produces: clean `codex/confluence-spec-integration` worktree

- [ ] **Step 1: Record immutable inputs**

Record SHA for `dev`, docs baseline, object, interaction, audio, and round branches. Confirm every feature branch reports zero `GameScene.unity` diff.

- [ ] **Step 2: Create the integration worktree from updated dev**

Use `.worktrees/confluence-spec-integration`; do not reuse any active feature Editor or dirty checkout.

- [ ] **Step 3: Verify clean status**

Run: `git status --short --branch`

Expected: integration branch and no untracked/modified files.

- [ ] **Step 4: Commit**

No commit; this task is a read-only gate.

### Task 2: 지정 순서 병합과 충돌 해결

**Files:**
- Potential conflict: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Potential conflict: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Potential conflict: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Potential conflict: `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
- Potential conflict: `Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs`
- Potential conflict: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`

**Interfaces:**
- Consumes: feature branch public contracts
- Produces: combined code/data tree without scene changes

- [ ] **Step 1: Merge object branch**

Expected: 14↔21 manifest, object fields, desk light/reward assets present.

- [ ] **Step 2: Merge interaction branch**

Resolve only against the object `IPickable`/`InteractableProp` contract. Preserve hold state and B gate.

- [ ] **Step 3: Merge audio branch**

Preserve interaction success events and audio service calls; do not revert object/interaction code.

- [ ] **Step 4: Merge round branch**

Preserve individual currency, 9-key identities, and audio calls in shared files.

- [ ] **Step 5: Search for conflict artifacts**

Run: `rg -n '^(<<<<<<<|=======|>>>>>>>)' Assets/_Game`

Expected: no output.

- [ ] **Step 6: Commit conflict resolutions**

Stage only the exact files with manually resolved conflicts, then run:

```bash
git commit -m "merge: Confluence 정합성 브랜치 통합"
```

If Git creates clean merge commits and no manual resolution exists, do not create an extra empty commit.

### Task 3: 전용 Unity Editor/MCP 준비

**Files:**
- Inspect: `ProjectSettings/ProjectVersion.txt`
- Inspect: `.agents/docs/onboarding/unity-worktree-mcp.md`

**Interfaces:**
- Produces: one exact-match ready Editor/MCP instance for the integration worktree

- [ ] **Step 1: Launch Unity 6000.3.19f1 against the physical integration path**

Do not open the main checkout or another worktree.

- [ ] **Step 2: Verify MCP routing**

Read `mcpforunity://custom-tools`, list `mcpforunity://instances`, set the exact `Name@hash`, then verify project info and editor state.

Expected: physical `projectRoot` exact match and `ready_for_tools=true`.

- [ ] **Step 3: Compile before scene mutation**

Clear Console, wait for domain reload, and inspect errors.

Expected: zero C# compile errors. If not, stop scene work and return fixes to the owning feature branch.

- [ ] **Step 4: Commit**

No commit; this task is an environment gate.

### Task 4: GameScene 단일 composition 수정

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

**Interfaces:**
- Consumes: `LabDeskLight.prefab`, `GameAudioCatalog.asset`, round config/data objects
- Produces: test mode false, desk light placement, valid round/audio serialized references

- [ ] **Step 1: Inspect current hierarchy and serialized components through MCP**

Identify the existing GameManager, laboratory desk anchor, composition root, and audio sources. Record exact object paths before mutation.

- [ ] **Step 2: Disable production test mode**

Set the existing GameManager/NetworkManager test-mode field to false without creating duplicate managers.

- [ ] **Step 3: Place the desk light prefab**

Instantiate the existing `LabDeskLight.prefab` as a prefab instance at the selected laboratory desk. Do not unpack it.

- [ ] **Step 4: Wire round and audio references**

Assign the existing round data/loadout and `GameAudioCatalog.asset` plus owned AudioSources to the established composition components. Do not introduce scene-local business state.

- [ ] **Step 5: Save once and inspect the diff**

Expected: one `GameScene.unity` diff limited to the three approved composition changes; no unrelated hierarchy/property churn.

- [ ] **Step 6: Commit**

```bash
git add Assets/_Game/Scenes/GameScene.unity
git commit -m "feat: GameScene 정합성 구성 연결"
```

### Task 5: 통합 정적 리뷰와 승인된 검증

**Files:**
- Review: full merge diff from updated dev
- Test: existing focused tests listed in the four feature plans

**Interfaces:**
- Produces: reviewed integration branch and explicit verification boundary

- [ ] **Step 1: Recompile exact integration Editor**

Expected: zero C# compile errors and no missing-script/import errors.

- [ ] **Step 2: Run only authorized tests**

When authorized, run focused EditMode suites for object, interaction, audio, round, bag, HUD, plus relevant PlayMode round/lab suites.

Expected: result XML exists, test run reports completion, and failures are zero. Otherwise mark every unrun suite `not_run`.

- [ ] **Step 3: Review cross-feature invariants**

Confirm nine keys match catalog IDs; held/aimed B storage updates only owner currency; audio fires from success events; no pre-Spawned network reads; StageBgm remains empty; scene has one desk light and no duplicate manager/audio service.

- [ ] **Step 4: Confirm exclusion**

Run: `git diff --name-only "$(git merge-base dev HEAD)"...HEAD | rg 'EmojiCards|22'`

Expected: no files added for the excluded 22-emoji expansion.

- [ ] **Step 5: Commit material review fixes**

Stage only the exact files named in the material findings, then run:

```bash
git commit -m "fix: Confluence 정합성 통합 리뷰 반영"
```

Skip if no material fixes exist.

### Task 6: Handoff and merge readiness

**Files:**
- Inspect: `git status`, commit log, changed-file list

**Interfaces:**
- Produces: exact SHA list, verification report, remaining runtime risks

- [ ] **Step 1: Confirm clean branch**

Run: `git status --short --branch`

Expected: clean integration branch.

- [ ] **Step 2: Report evidence**

List commits, changed files, compile result, authorized test results, `not_run` runtime/listening/build/CI items, and the single GameScene commit.

- [ ] **Step 3: Request merge approval**

Do not push, open a PR, or merge until the user explicitly authorizes that external Git operation.
