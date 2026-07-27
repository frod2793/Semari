# Player Interaction Spec Alignment Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 잡기 홀드, 250ms 판정, 복수 대상 발차기, 웅크리기 홀드와 B 가방 수납을 최신 Confluence 계약으로 정합화한다.

**Architecture:** 입력 edge/hold/release를 Pure C# 상태 전이로 분리하고 `PlayerInteractionController`가 Fusion 권위와 Unity 물리를 어댑트한다. 대상 선택과 힘 방향은 할당 없는 결정론적 규칙으로 검증한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Photon Fusion, Unity Input System, NUnit

## Global Constraints

- Branch: `codex/player-interaction-spec-alignment`
- Codex task: `player_interaction_alignment`
- Base includes documentation baseline and `codex/object-lab-contract-alignment`.
- Latest Confluence hold behavior takes priority over older press-to-pick/press-to-throw behavior.
- Preserve the B bag-store contract and emoji-only automatic pickup.
- Do not modify `Assets/_Game/Scenes/GameScene.unity`.
- Do not add the excluded 22-emoji expansion.
- Tests/runtime/build execute only with current user authorization; otherwise record `not_run`.

---

### Task 1: 입력 상태 전이 규칙

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/PlayerInteractionStateLogic.cs`
- Create: `Assets/_Game/Scripts/03_Player/Logic/PlayerInteractionStateLogic.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/PlayerInteractionStateLogicTests.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerInteractionStateLogicTests.cs.meta`

**Interfaces:**
- Produces: `InteractionActionState`, `InteractionStateTransition Evaluate(InteractionActionState current, InteractionInputFrame input, float deltaSeconds)`
- Consumes: grab/kick/crouch held/pressed/released flags

- [ ] **Step 1: Write failing transition tests**

Cover grab press → 250ms windup → holding, early release → idle, holding + kick/crouch → release, crouch held/released, and kick 250ms movement lock.

- [ ] **Step 2: Run the focused test**

Expected: FAIL because the state logic types do not exist.

- [ ] **Step 3: Implement the smallest state machine**

Use explicit enums and a float elapsed value. Do not add a generic FSM framework. Emit one-frame commands `AcquireNearest`, `ReleaseHeld`, and `ApplyKick`.

- [ ] **Step 4: Run focused tests**

Expected: PASS for all input sequences and no state persistence after release.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/03_Player/Logic/PlayerInteractionStateLogic.cs* Assets/_Game/Tests/EditMode/PlayerInteractionStateLogicTests.cs*
git commit -m "feat: 상호작용 홀드 상태 규칙 추가"
```

### Task 2: 가장 가까운 잡기와 물리 잠금/해제

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/05_Interfaces/IPickable.cs`
- Modify: `Assets/_Game/Scripts/08_Props/InteractableProp.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerGrabTargetRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerGrabTargetRulesTests.cs.meta`

**Interfaces:**
- Consumes: `InteractionStateTransition.AcquireNearest`
- Produces: `TrySelectNearest(Vector3 origin, IReadOnlyList<GrabCandidate>)`, idempotent `LockForGrab`/`ReleaseFromGrab`

- [ ] **Step 1: Add failing nearest-target and release tests**

Assert unordered candidates select minimum squared distance, invalid/busy candidates are skipped, only one target locks, and release restores cached rigidbody/collider state once.

- [ ] **Step 2: Run focused tests**

Expected: FAIL because current interaction ray chooses first hit and lacks the full hold lock contract.

- [ ] **Step 3: Implement selection and lock lifecycle**

Use the existing fixed buffers, de-duplicate by network object, and store pre-grab rigidbody settings. Release without throw force to a collision-safe point in the captured camera-forward direction.

- [ ] **Step 4: Run focused tests**

Expected: PASS for nearest, busy exclusion, repeated release, and physics restoration.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/05_Interfaces/IPickable.cs Assets/_Game/Scripts/08_Props/InteractableProp.cs Assets/_Game/Tests/EditMode/PlayerGrabTargetRulesTests.cs*
git commit -m "feat: 홀드 잡기와 물리 잠금 정합화"
```

### Task 3: 250ms 복수 대상 발차기와 웅크리기 홀드

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/Logic/PlayerKickLogic.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/03_Player/SimpleNetworkPlayerController.cs`
- Modify: `Assets/_Game/Scripts/02_Network/NetworkInputData.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerKickLogicTests.cs`
- Create: `Assets/_Game/Tests/EditMode/PlayerKickLogicTests.cs.meta`
- Modify: `Assets/_Game/Tests/EditMode/PlayerMovementLogicTests.cs`

**Interfaces:**
- Consumes: normalized camera forward in `NetworkInputData`, `ApplyKick`/crouch state commands
- Produces: `ExecuteKick` that returns processed target count, held crouch collision/camera pose

- [ ] **Step 1: Add failing multi-target and crouch tests**

Assert kick does nothing before 250ms, applies the same normalized forward impulse to every unique valid target, excludes self, and crouch restores height/center immediately on release.

- [ ] **Step 2: Run focused tests**

Expected: FAIL for multi-target completion and held crouch lifecycle.

- [ ] **Step 3: Implement kick and crouch adapters**

Remove single-target early return, de-duplicate colliders by root/network object, use the captured forward vector, and gate locomotion only during kick windup. Apply crouch dimensions while held without blocking movement/jump/look.

- [ ] **Step 4: Run focused tests**

Expected: PASS for kick timing/direction/multiplicity and crouch hold/release.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/03_Player/Logic/PlayerKickLogic.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/03_Player/SimpleNetworkPlayerController.cs Assets/_Game/Scripts/02_Network/NetworkInputData.cs Assets/_Game/Tests/EditMode/PlayerKickLogicTests.cs* Assets/_Game/Tests/EditMode/PlayerMovementLogicTests.cs
git commit -m "feat: 발차기와 웅크리기 입력 정합화"
```

### Task 4: B 수납 회귀 차단

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs`
- Modify: `Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs`

**Interfaces:**
- Consumes: held or aimed `ItemPickup`, B hold/release
- Produces: one storage attempt per armed B hold, successful held-reference cleanup

- [ ] **Step 1: Add regression tests**

Cover held-item B storage, aimed-item B hold storage, release cancellation, repeated storage requiring release/re-arm, look-only no-op, emoji auto-pickup only, and failed storage preserving the held target.

- [ ] **Step 2: Run focused tests**

Expected: current regressions are reproduced or new cases fail.

- [ ] **Step 3: Reconcile the gate with the new interaction state**

Keep B state independent from Grab hold. On successful held-item storage clear `m_heldObject` and network ID exactly once; on cancel/failure do not release or collect the object.

- [ ] **Step 4: Compile and scope-check**

Expected: zero compile errors in the dedicated Editor; tests PASS only when authorized. `git diff --name-only` contains no scene, input asset, or emoji data outside listed files.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/03_Player/Logic/BagStoreInputGate.cs Assets/_Game/Tests/EditMode/BagStoreInputGateTests.cs Assets/_Game/Tests/EditMode/BagStorageRulesTests.cs
git commit -m "fix: 잡기 상태의 B 수납 회귀 차단"
```

### Task 5: Branch review gate

**Files:**
- Review: all Task 1–4 changes

**Interfaces:**
- Produces: integration-ready interaction branch

- [ ] **Step 1: Review state authority and lifecycle**

Confirm input authority captures intent, state authority mutates objects, every cached physics state restores, and buffer loops do not allocate each frame.

- [ ] **Step 2: Review scope**

Expected: no `GameScene.unity`, no mouse-click throw mapping addition, no automatic pickup path for non-emoji value items, and no 22-emoji work.

- [ ] **Step 3: Commit only material review fixes**

Stage only the exact files named in the material findings, then run:

```bash
git commit -m "fix: 상호작용 정적 리뷰 지적 반영"
```
