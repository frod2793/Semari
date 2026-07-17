# External Multiplayer Interaction Synchronization Tests Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Extend the real two-process Fusion smoke test through physical prop pose replication, per-player inventory pickup, and per-player attached emoji pose replication.

**Architecture:** Keep `MultiplayerTestAgent` as the process lifecycle owner and add a focused interaction coordinator for GameScene state. The Host performs authoritative setup and mutations, while both processes observe replicated Fusion state and synchronize test phases through atomically written JSON marker files. Pure pose and observation contracts remain testable in EditMode.

**Tech Stack:** Unity 6000.3, C#, Photon Fusion, VContainer, UniTask, Unity Test Framework, Windows Development Player.

## Global Constraints

- Position error must be no greater than `0.10` metres.
- Rotation error must be no greater than `2.0` degrees.
- Each interaction barrier must complete within `2.0` seconds.
- Host and Client each require a prop, pickup, and attached emoji case.
- Normal Editor play and non-test builds must retain existing behavior.
- No test-only RPC is added to production player controllers.
- Do not modify or stage unrelated dirty worktree files.
- Create one final commit only after every verification passes.

---

### Task 1: Pure observation and tolerance contract

**Files:**
- Create: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs`
- Create: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs`

**Interfaces:**
- Produces: `MultiplayerInteractionObservationDTO`, `MultiplayerInteractionPose`, and `MultiplayerInteractionVerifier.IsPoseWithinTolerance(...)`.
- Consumes: `UnityEngine.Vector3`, `UnityEngine.Quaternion`, and the existing run-directory file convention.

- [ ] **Step 1: Write failing tolerance tests**

Add tests that assert `0.10m` and `2.0°` are accepted, values just outside are rejected, and the returned position/rotation errors match Unity calculations.

- [ ] **Step 2: Run the focused EditMode fixture and verify RED**

Run `GW_Devpirot.Tests.MultiplayerInteractionObservationTests` through Unity MCP. Expected failure: the observation/verifier types do not exist.

- [ ] **Step 3: Implement the minimal pose verifier**

Implement constants and a method equivalent to:

```csharp
public static bool IsPoseWithinTolerance(
    Vector3 expectedPosition,
    Quaternion expectedRotation,
    Vector3 observedPosition,
    Quaternion observedRotation,
    out float positionError,
    out float rotationError)
{
    positionError = Vector3.Distance(expectedPosition, observedPosition);
    rotationError = Quaternion.Angle(expectedRotation, observedRotation);
    return positionError <= 0.10f && rotationError <= 2.0f;
}
```

- [ ] **Step 4: Write failing observation persistence tests**

Cover JSON round-trip fields for step, actor, network object ID, presence, position, rotation, interaction state, item ID/count, and error. Verify publication leaves the final file and no `.tmp` file.

- [ ] **Step 5: Implement atomic observation persistence**

Serialize with `JsonUtility`, write `<path>.tmp`, remove an existing destination if necessary, then move the temporary file to the destination. Implement `TryRead` so malformed or absent files return `false` with a diagnostic string.

- [ ] **Step 6: Run the focused fixture and verify GREEN**

Expected: every `MultiplayerInteractionObservationTests` test passes with no unexpected console errors.

### Task 2: Extend final result evidence

**Files:**
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestResultDTO.cs`
- Modify: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs`

**Interfaces:**
- Produces result fields `InteractionChecksPassed`, `InteractionChecksTotal`, `InteractionFailureStep`, `InteractionFailureObject`, `PositionError`, and `RotationError`.
- Consumes the coordinator summary from Task 3.

- [ ] **Step 1: Add a failing result JSON contract test**

Construct a result with `12/12` interaction checks and pose error values, then require the stable camel-case JSON fields.

- [ ] **Step 2: Run the result fixture and verify RED**

Expected failure: the new properties are unavailable or absent from JSON.

- [ ] **Step 3: Add properties and stable serialization**

Append the six fields before `elapsedSeconds`, using invariant-culture floats and existing JSON escaping helpers.

- [ ] **Step 4: Run the result fixture and verify GREEN**

Expected: original contract tests and the new interaction contract pass.

### Task 3: Runtime interaction scenario coordinator

**Files:**
- Create: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestAgent.cs`
- Test: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs`

**Interfaces:**
- Produces: `UniTask<MultiplayerInteractionTestSummary> RunAsync(NetworkRunner runner, MultiplayerTestScenarioDTO scenario, CancellationToken token)`.
- Consumes: spawned player objects, `InteractableProp`, `ItemPickup`, `PlayerInventory`, `EmojiProjectile`, production prefabs from `ItemDatabase`, and Task 1 observation files.

- [ ] **Step 1: Add failing deterministic assignment tests**

Verify ascending `PlayerRef.RawEncoded` assigns the first case to Host and second to Client independent of discovery order.

- [ ] **Step 2: Implement deterministic assignment and focused discovery helpers**

Filter objects by the current runner and require valid spawned network objects. Fail explicitly if two usable players, grabbable props, pickup prefabs, or emoji prefabs cannot be found.

- [ ] **Step 3: Implement prop held/drop phases**

For each actor case, Host calls `InteractableProp.OnPickedUp`, zeroes rigidbody velocities, assigns a deterministic held pose, waits for both observations, calls `OnDropped(Vector3.zero)`, stabilizes the released pose, and waits for both observations. Each peer resolves the same `NetworkId` and validates `IsPicked`, position, and rotation.

- [ ] **Step 4: Implement pickup phases**

Host spawns a production world-item prefab with a nonzero item ID, records the target inventory count, calls `ItemPickup.RPC_Collect(targetPlayerRef)`, then requires both processes to observe the network object absent and the target `PlayerInventory` count incremented.

- [ ] **Step 5: Implement emoji attachment phases**

Host spawns the production emoji projectile with each player's input authority, initializes its item ID, and applies the same state produced by a valid collision: deterministic world pose, local snap pose, normal, and attached state. If existing visibility prevents applying the production attachment API, extract a state-authority-only `AttachToSurface(...)` method from `OnCollisionEnter` and cover that method with a failing test before changing production code. Both peers validate attached state and pose.

- [ ] **Step 6: Integrate coordinator into the existing agent**

Invoke the coordinator after the current game-scene and spawned-player barriers and before ready markers. Copy its check totals and failure evidence into `MultiplayerTestResultDTO`. Preserve existing behavior when `-multiplayerTest` is absent.

- [ ] **Step 7: Compile and fix all diagnostics**

Wait for Unity compilation, then require zero new compiler errors. Do not suppress unexpected runtime errors.

### Task 4: Automated verification and runtime repair loop

**Files:**
- Modify only files proven necessary by failing tests or external runtime evidence.
- Update: `Assets/docs/03_SetupGuides/Multiplayer_Test_Automation_Guide.md`

**Interfaces:**
- Consumes all earlier tasks.
- Produces retained evidence under `Temp/MultiplayerTests/Runs/<run-id>/`.

- [ ] **Step 1: Run focused EditMode fixtures**

Run the observation, scenario/result, network physics, inventory, and emoji lifecycle fixtures. Expected: zero failures.

- [ ] **Step 2: Run the complete relevant EditMode network suite**

Repeat the previously established multiplayer/network classes and require zero regressions.

- [ ] **Step 3: Build a clean Windows Development Player**

Output `Temp/MultiplayerTests/Build/DevPirot-MultiplayerTest.exe` and require a successful Unity build report.

- [ ] **Step 4: Run real Host and Client processes with Photon access**

Launch both hidden with one session name and distinct result/log paths. Keep the parent command alive until both JSON files exist or the timeout expires.

- [ ] **Step 5: Diagnose and repair failures using evidence**

For each failure, first add or refine a failing test when the behavior is locally reproducible, then make the smallest aligned implementation change, rerun focused tests, rebuild, and repeat the external two-process scenario. Continue until both roles pass all connection, scene, spawn, prop, pickup, and emoji checks.

- [ ] **Step 6: Document Windows execution and new evidence fields**

Update the guide with the Windows build path, interaction checks, tolerances, output fields, and failure triage sequence.

### Task 5: Completion audit and one final commit

**Files:**
- Stage only the design, plan, implementation, tests, and guide changed for this feature.

- [ ] **Step 1: Re-run final verification from fresh artifacts**

Require EditMode tests green, Windows build successful, both external JSON files successful, all interaction checks equal total checks, player counts `2`, spawned counts `2`, scene index `1`, no errors, and no remaining player processes.

- [ ] **Step 2: Audit the diff and unrelated worktree state**

Confirm no user-owned font, scene, render pipeline, imported package, or unrelated asset changes are staged.

- [ ] **Step 3: Create the single final commit**

Stage exact feature paths and commit with `test: 외부 멀티플레이 상호작용 동기화 검증` only after Step 1 and Step 2 pass.
