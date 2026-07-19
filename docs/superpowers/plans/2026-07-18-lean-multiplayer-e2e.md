# Lean Multiplayer E2E Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace self-testing external multiplayer phases with ten production-path bag, held-pose, emoji-collision, HUD, and stage-end checks.

**Architecture:** The Host remains the scenario coordinator and writes one command plus dual observations per phase. Held pickup expectations come from the owning actor's serialized hold point. Emoji attachment is caused by an actual Rigidbody collision with a temporary static wall; public replicated `IsTargetLocalSnapped` and the authoritative impact pose are used for cross-peer verification.

**Tech Stack:** Unity 6.3, Photon Fusion, UniTask, NUnit, Windows64 Development Build.

## Global Constraints

- Exactly ten external phases.
- Exercise production `E`, `B`, physics collision, replication, HUD, and stage-end paths.
- Do not edit or save GameScene, Player prefab, font assets, or security policy.
- Remove direct reflection writes to EmojiProjectile state and all obsolete helper code.
- Do not commit or stage.

---

### Task 1: Contract tests for the lean scenario

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs`
- Test: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs`

**Interfaces:**
- Consumes: coordinator source file.
- Produces: source contract requiring ten phases, real emoji collision setup, hold-point lookup, and absence of fabricated emoji reflection helpers.

- [ ] Add a test that reads `MultiplayerInteractionTestCoordinator.cs` and asserts `k_ExpectedChecks = 10`, `GetHoldPoint`, `CreateEmojiCollisionTarget`, `IsTargetLocalSnapped`, and absence of `ApplyAttachedEmojiPose`, `s_isEmojiStuckProperty`, and `s_setEmojiStuckStateMethod`.
- [ ] Run the focused EditMode test and confirm RED against the 17-phase fabricated implementation.

### Task 2: Implement ten production-path phases

**Files:**
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`

**Interfaces:**
- Consumes: `PlayerInteractionController.m_holdPoint`, `EmojiProjectile.IsTargetLocalSnapped`, Fusion spawn and physics APIs.
- Produces: `GetHoldPoint(PlayerRef)`, `CreateEmojiCollisionTarget(Vector3)`, and ten external barriers.

- [ ] Delete prop held/drop phases and duplicate-B external phase.
- [ ] Set Host and Client `E` expectations to `CheckPose=true` with the corresponding actor hold-point world position/rotation.
- [ ] Create a temporary Default-layer static BoxCollider wall, spawn each EmojiProjectile behind it, initialize it with forward force, and wait until `IsTargetLocalSnapped` is replicated on state authority.
- [ ] Use the authoritative collision pose as the expected cross-peer pose and require `IsTargetLocalSnapped` in observations.
- [ ] Destroy temporary walls after each emoji phase.
- [ ] Delete EmojiProjectile private-state reflection fields and helper methods.
- [ ] Run the focused EditMode contract and confirm GREEN.

### Task 3: Full verification and one external run

**Files:**
- Modify: `.superpowers/sdd/task-6-report.md`

**Interfaces:**
- Consumes: final coordinator and test results.
- Produces: final build/run evidence.

- [ ] Run full EditMode and PlayMode suites; require zero failures.
- [ ] Produce one clean Windows64 Development Build.
- [ ] Run exactly one external Host/Client smoke and require both results `10/10`, ten empty-error verdicts, and zero leftover processes.
- [ ] Append the final build job, test job IDs, run directory, hashes, and phase list to the task report.
- [ ] Run `git diff --check` and confirm no obsolete reflection/diagnostic helpers remain.
