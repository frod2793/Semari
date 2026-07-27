# Round Rules Economy Alignment Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 9종 열쇠 라운드 추첨, 4인 단서, 무작위 시작 시간, 초기 이모지 3×5, 개인 재화와 HUD/결과 표시를 Confluence 계약에 맞춘다.

**Architecture:** 서버 권위 라운드 생성은 Pure C# 규칙과 `GameManager` 네트워크 어댑터로 분리한다. 재화의 단일 원본은 각 `PlayerInventory`이며 UI와 결과 DTO는 그 값을 읽는다.

**Tech Stack:** Unity 6000.3.19f1, C#, Photon Fusion, VContainer, NUnit, UniTask

## Global Constraints

- Branch: `codex/round-rules-economy-alignment`
- Codex task: `round_rules_economy`
- Base includes the committed Confluence documentation baseline and `codex/object-lab-contract-alignment`.
- Do not modify `Assets/_Game/Scenes/GameScene.unity`.
- Do not add the excluded 22-emoji expansion.
- Preserve unrelated dirty changes and third-party assets.
- Unity tests, runtime validation, Player Build, and external CI run only when the user explicitly requests them; otherwise report `not_run`.

---

### Task 1: 9종 정답·함정과 시계 Pure C# 규칙

**Files:**
- Modify: `Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs`
- Modify: `Assets/_Game/Scripts/04_Items/Lab/LabItemData.cs`
- Modify: `Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs`

**Interfaces:**
- Consumes: `LabKeyIdentity`, `Func<int, int, int>`
- Produces: `RoundKeySelection DrawDistinct(IReadOnlyList<LabKeyIdentity> candidates, Func<int,int,int> range)`, `int DrawStartMinuteOfDay(Func<int,int,int> range)`, `const int TrapPenaltyMinutes = 15`

- [ ] **Step 1: Add failing tests for the complete nine-key set**

Add NUnit cases that pass card/floppy/small-key × blue/red/yellow, force every valid draw index, and assert both selected identities belong to the set and differ.

- [ ] **Step 2: Run the focused tests and record the expected red state**

Run: Unity Test Runner EditMode filter `GW_Devpirot.Tests.RoundObjectiveLogicTests,GW_Devpirot.Tests.Items.LabKeyRulesTests`

Expected: FAIL because the current rule draws colors only and trap penalty is 30 minutes.

- [ ] **Step 3: Implement the minimum rule types**

Replace the color-only selection with an immutable `RoundKeySelection` containing `Correct` and `Trap`. Draw the correct index first, then map the second draw over the remaining eight values. Add `RoundClockRules.DrawStartMinuteOfDay` returning `range(0, 24) * 60`, and set the trap deadline to elapsed time plus 15 minutes.

- [ ] **Step 4: Run focused tests**

Run: same EditMode filter.

Expected: PASS for nine-key uniqueness, hourly start range, 15-minute trap penalty, and existing vault deadline rules.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/00_Systems/RoundObjectiveLogic.cs Assets/_Game/Scripts/04_Items Assets/_Game/Tests/EditMode/RoundObjectiveLogicTests.cs Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs
git commit -m "feat: 9종 라운드 열쇠 규칙 정합화"
```

### Task 2: 서버 라운드 초기화와 4인 단서

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/RoundClueDistributor.cs`
- Modify: `Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs`
- Modify: `Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs`
- Modify: `Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs`

**Interfaces:**
- Consumes: `RoundKeySelection`, server participant snapshot
- Produces: networked correct/trap `LabKeyIdentity`, networked `StartMinuteOfDay`, `Distribute(IReadOnlyList<int>, LabKeyIdentity, LabKeyIdentity, int)`

- [ ] **Step 1: Add four-player clue tests**

Assert the first four stable participant IDs receive exactly one clue each: correct kind, correct color, complete trap identity, and arrest time. Assert `RoundClueFormatter` emits 24-hour `HH:mm`.

- [ ] **Step 2: Run the focused tests**

Run: EditMode filter `GW_Devpirot.Tests.RoundClueDistributorTests`.

Expected: FAIL because the current distributor does not implement the four distinct Confluence clues.

- [ ] **Step 3: Update DTO, distributor, and manager initialization**

Store kind/color separately only in presentation DTOs; keep the authoritative identity whole. Remove test-mode value selection from production initialization, generate the hourly start once on state authority, and never read network properties before `Spawned()`.

- [ ] **Step 4: Run focused EditMode tests**

Expected: PASS for 1–4 participant distributions, stable assignment, identity formatting, and clock formatting.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Scripts/00_Systems/RoundClueDistributor.cs Assets/_Game/Scripts/Data/RoundObjectiveDTO.cs Assets/_Game/Scripts/06_UI/InGame/RoundClueFormatter.cs Assets/_Game/Tests/EditMode/RoundClueDistributorTests.cs Assets/_Game/Tests/Tests/GameManagerRoundIntegrationPlayModeTests.cs
git commit -m "feat: 4인 라운드 단서와 무작위 시각 적용"
```

### Task 3: 초기 이모지 3종 각 5장 실제 지급

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Data/Items/EmojiStartingLoadout.asset`
- Modify: `Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs`

**Interfaces:**
- Consumes: `EmojiStartingLoadoutData`
- Produces: state-authority-only `Internal_TryGrantStartingLoadout(EmojiStartingLoadoutData loadout) : bool` and replicated one-time grant state

- [ ] **Step 1: Add failing grant tests**

Assert danger, direction, and check cards each receive amount 5, occupy three distinct slots, and a second grant call leaves all amounts unchanged.

- [ ] **Step 2: Run the focused tests**

Expected: FAIL because the configured loadout is not committed into the replicated inventory lifecycle.

- [ ] **Step 3: Implement atomic one-time grant**

Validate all three entries and capacity before modifying any slot. Apply all three amounts on state authority and set the replicated grant marker only after success.

- [ ] **Step 4: Run focused tests**

Expected: PASS for valid grant, duplicate call, missing card, duplicate type, and insufficient capacity.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Data/Items/EmojiStartingLoadout.asset Assets/_Game/Tests/EditMode/Items/EmojiStartingLoadoutTests.cs Assets/_Game/Tests/EditMode/EmojiStageCapacityRulesTests.cs
git commit -m "feat: 시작 이모지 3종 5장 지급"
```

### Task 4: 개인 스테이지 재화와 UI/결과

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs`
- Create: `Assets/_Game/Scripts/Data/RoundResultDTO.cs`
- Create: `Assets/_Game/Scripts/Data/RoundResultDTO.cs.meta`
- Modify: `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`

**Interfaces:**
- Consumes: successful `BagStoragePlan`
- Produces: `[Networked] int StageCurrency` on `PlayerInventory`, per-player result currency

- [ ] **Step 1: Add failing two-player currency tests**

Create two independent inventory states, commit storage on player A, and assert A changes while B remains zero. Assert HUD currency format is `$` plus truncated integer and result DTO retains each participant value.

- [ ] **Step 2: Run focused EditMode tests**

Expected: FAIL while currency remains manager-shared or UI reads the shared source.

- [ ] **Step 3: Move the authoritative value**

Make `PlayerInventory.StageCurrency` the only mutable source. Pass it into `Internal_TryCreateBagStoragePlan`, commit the plan atomically with bag capacity, remove production writes to shared `GameManager.StageCurrency`, and bind HUD/result through the local/participant inventory lookup.

- [ ] **Step 4: Run focused tests and compile**

Run: EditMode filters `BagStorageRulesTests,InGameHUDLogicTests`; then clear Console and trigger script compilation in the dedicated worktree Editor.

Expected: focused tests PASS when authorized; Console contains zero C# compile errors. If tests are not authorized, record them as `not_run`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/03_Player/PlayerInventory.cs Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs Assets/_Game/Scripts/Data/RoundResultDTO.cs Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs
git commit -m "feat: 스테이지 재화를 플레이어별로 분리"
```

### Task 5: Branch review gate

**Files:**
- Review: all files changed in Tasks 1–4

**Interfaces:**
- Consumes: object-lab identity contract
- Produces: a branch ready for ordered integration

- [ ] **Step 1: Confirm scope**

Run: `git diff --name-only "$(git merge-base dev HEAD)"...HEAD`

Expected: no `GameScene.unity`, no 22-emoji assets, and no third-party paths.

- [ ] **Step 2: Static review**

Confirm no network property is read before `Spawned()`, no shared currency write remains, all network mutations require state authority, and all event subscriptions are paired.

- [ ] **Step 3: Commit review fixes separately**

Stage only the exact files named in the material findings, then run:

```bash
git commit -m "fix: 라운드 정합성 리뷰 지적 반영"
```

Skip this commit when review finds no material issue.
