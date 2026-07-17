# External Multiplayer Interaction Synchronization Test Design

## Goal

Extend the existing two-process multiplayer smoke test so a Windows Development Build verifies physical prop handling, inventory pickup, and attached emoji synchronization after both players enter the game scene.

## Scope

The scenario covers all of the following for both the Host player and the Client player:

- Pick up a grabbable `InteractableProp`, move it to a deterministic pose, observe the same pose in the peer process, drop it, and observe the released pose.
- Collect an `ItemPickup`, verify that the world `NetworkObject` disappears for both processes, and verify that the intended player's `PlayerInventory` receives the item.
- Create and attach an `EmojiProjectile` to a deterministic surface pose, then verify its attached state, world position, and world rotation in both processes.

Keyboard, camera, and raycast aiming are outside this test's scope. The test validates authoritative game APIs and replicated runtime state rather than UI input wiring.

## Acceptance Criteria

- Host and Client connect to one Fusion session and each observe two player objects.
- Each synchronized position differs by no more than `0.10` metres between processes.
- Each synchronized rotation differs by no more than `2.0` degrees between processes.
- Each interaction state reaches the peer within `2.0` seconds.
- Host and Client each have their own prop, pickup, and emoji case.
- A collected item is absent from the world in both processes and present in the target player's inventory.
- An attached emoji reports the attached state and matching position and rotation in both processes.
- Both result JSON files contain a successful final step only when every interaction check passes.
- Failures record the role, step, network object identity, expected pose, observed pose, and measured error.
- Normal Editor play and non-test builds retain their current behavior.

## Architecture

The existing `MultiplayerTestAgent` remains the per-process entry point. The Host owns deterministic scenario setup and authoritative mutations. Both processes observe replicated objects and exchange per-step observations through files in the existing run directory. File barriers are test orchestration only; the game state being asserted always comes from each process's Fusion runner.

Interaction-specific orchestration is extracted from the already-large agent into a focused helper. Pure DTO and pose-comparison logic remains independent of Unity scene mutation so it can be covered by fast EditMode tests.

No test-only RPC is added to production player controllers. This avoids exposing automation commands in normal network gameplay and keeps the test focused on synchronization rather than input routing.

## Components

### Interaction scenario coordinator

A Development Build-only coordinator performs these responsibilities:

1. Find two spawned player objects and stable test candidates in `GameScene`.
2. Assign one case to Host and one to Client by `PlayerRef` ordering.
3. Execute authoritative prop, pickup, and emoji operations on the Host process.
4. Publish compact expected-step data to the shared run directory.
5. Read the local Fusion state on each process and publish observations.
6. Apply the tolerance rules and return a structured pass or failure result to `MultiplayerTestAgent`.

### Observation DTO

Each step observation contains:

- Step name and acting player role.
- Stable network object identity and object type.
- Presence or absence state.
- Position and rotation.
- Picked/dropped, inventory, or emoji-attached state as applicable.
- Inventory item ID and count for pickup steps.
- Timestamp and error details.

JSON writes use a temporary file followed by an atomic rename so the peer never reads a partially written observation.

### Result DTO extension

The existing result retains its current connection, player-count, spawn-count, and scene fields. It gains interaction check counts and the last interaction failure details. Existing readers remain compatible because Unity JSON consumers ignore additional fields.

## Scenario Data Flow

After the existing game-scene and player-spawn barriers pass:

1. Host selects or spawns deterministic networked candidates from registered production prefabs.
2. Both processes confirm the candidates exist locally.
3. Host executes the Host-assigned prop pickup, held pose, and drop pose. Both processes publish observations after each state.
4. Host repeats the prop flow for the Client-assigned case while attributing it to the Client player.
5. Host collects one pickup into the Host inventory and one into the Client inventory. Both processes verify despawn and replicated inventory state.
6. Host creates one emoji owned by each player and applies deterministic attachment state to the test surface. Both processes verify attachment and pose.
7. Each process writes its completion marker only after all local observations pass.
8. The existing peer-ready barrier completes, final JSON is written, runners shut down, and both processes exit.

## Candidate Selection and Determinism

- Prefer existing registered prefabs and scene objects that already carry `NetworkObject`, `NetworkRigidbody3D`, and the relevant gameplay component.
- Do not depend on human-readable scene object names when a component and network identity can identify the object.
- Use fixed test poses separated from players and other physics objects.
- Zero velocities before held and attached pose assertions.
- Record the selected item ID and prefab identity in observations.
- If no valid production candidate exists, fail with an explicit setup error rather than silently skipping the check.

## Error Handling

Every barrier uses the shared two-second interaction timeout while the overall scenario remains bounded by the existing process timeout. A failure stops later interaction steps but still writes a result JSON and performs Fusion shutdown. Missing objects, missing inventory components, invalid prefabs, despawn failures, attachment failures, pose tolerance failures, and malformed peer observation files receive distinct step messages.

## Testing Strategy

### EditMode

Write failing tests first for:

- Position tolerance at and outside `0.10` metres.
- Rotation tolerance at and outside `2.0` degrees.
- Observation JSON round-trip and atomic file publication contract.
- Extended result JSON fields.
- Deterministic role-to-case assignment.

### External two-process smoke

Build a Windows Development Player and run Host and Client with the existing `-multiplayerTest` command-line contract. The final check requires both JSON results to report success, all interaction checks to pass, player and spawned-player counts to equal two, and scene index to equal the game scene index. Host and Client logs are retained for diagnosis.

## Non-Goals

- Visual screenshot comparison.
- Keyboard/controller input, camera aiming, or interaction prompt validation.
- Network impairment simulation.
- More than two simultaneous players.
- Refactoring unrelated gameplay or UI systems.

## Commit Policy

Per user request, no intermediate commits are created. The design, plan, implementation, tests, and documentation will be committed together only after all requested work and verification are complete.
