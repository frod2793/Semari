# GameScene Fixed Map Item Placement Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:subagent-driven-development` to implement this plan task-by-task. The implementation worker is Antigravity Gemini 3.6 Flash. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Place exactly 43 existing Lab item prefabs at fixed positions in `GameScene`, matching the approved zone allocation.

**Architecture:** Modify only the serialized scene. Reuse the existing Lab prefabs and their existing `NetworkObject`, `ItemPickup`, and `LabItemData` configuration. Do not add a runtime spawner, placement script, item data, or gameplay logic.

**Tech Stack:** Unity 6000.3.19f1, Fusion scene objects, Unity MCP, existing Lab item prefabs.

---

## Worker rule packet

### User requirement

- Use a dedicated Git worktree.
- Use fixed placement rather than randomized placement.
- Floor placement is acceptable; tables and shelves may also be used.
- Each major zone receives two black and two blue laptops.
- Implementation is performed by Antigravity Gemini 3.6 Flash.

### Project rules

- Read `.agents/AGENTS.md` first and follow every linked active rule selected by `.agents/config/project-profile.conf`.
- Apply `karpathy-guidelines`: minimum change, no adjacent cleanup, no speculative abstractions.
- Work only in the physical root `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/fixed-map-item-placement`.
- Work only on branch `codex/fixed-map-item-placement`.
- Preserve all unrelated user changes.
- Do not edit `Assets/Plugins`, `Assets/ThirdParty`, packages, project settings, prefabs, item data, code, tests, or other scenes.

### Allowed implementation file

- Modify: `Assets/_Game/Scenes/GameScene.unity`

If any other implementation file appears necessary, stop and report the exact file and reason. Do not expand scope.

### Verification permission

- Allowed: Unity import/serialization completion and Console compile-error check in the dedicated Editor.
- Not allowed unless separately requested: EditMode tests, PlayMode tests, multiplayer tests, runtime gameplay validation, Player Build, external CI.
- Record all unrequested checks as `not_run`.

### Mandatory Unity identity gate

Before modifying the scene:

1. Confirm the execution root is a linked worktree and its physical root is exactly `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/fixed-map-item-placement`.
2. Confirm `ProjectSettings/ProjectVersion.txt` specifies Unity `6000.3.19f1`.
3. Use a dedicated Unity Editor opened with that physical `projectPath`.
4. Read `mcpforunity://custom-tools`.
5. Read `mcpforunity://instances`.
6. Select the exact `Name@hash` whose `projectRoot` exactly matches the physical worktree.
7. Call `set_active_instance` with the exact `Name@hash`.
8. Read `mcpforunity://project/info` and `mcpforunity://editor/state`.
9. Proceed only when `ready_for_tools=true`, the Editor is not compiling, and `GameScene` can be loaded.

The endpoint and port remain unchanged unless a real bind or parallel-port conflict is observed. If changed, report the old value, temporary value, reason, and restoration result.

## Exact prefab allocation

| Hierarchy group | Prefab | Count |
|---|---|---:|
| `FixedItemPlacements/LeftPurple` | `Assets/_Game/Prefabs/Items/Lab/LabLaptopBlack.prefab` | 2 |
| `FixedItemPlacements/LeftPurple` | `Assets/_Game/Prefabs/Items/Lab/LabLaptopBlue.prefab` | 2 |
| `FixedItemPlacements/LeftPurple` | `Assets/_Game/Prefabs/Items/Lab/LabCrate.prefab` | 2 |
| `FixedItemPlacements/LeftPurple` | `Assets/_Game/Prefabs/Items/Lab/LabSuspiciousCrate.prefab` | 2 |
| `FixedItemPlacements/LeftPurple` | `Assets/_Game/Prefabs/Items/Lab/LabRobotHead.prefab` | 2 |
| `FixedItemPlacements/LeftPurple` | `Assets/_Game/Prefabs/Items/Lab/LabFryingPan.prefab` | 3 |
| `FixedItemPlacements/TopRed` | `Assets/_Game/Prefabs/Items/Lab/LabLaptopBlack.prefab` | 2 |
| `FixedItemPlacements/TopRed` | `Assets/_Game/Prefabs/Items/Lab/LabLaptopBlue.prefab` | 2 |
| `FixedItemPlacements/TopRed` | `Assets/_Game/Prefabs/Items/Lab/LabSuspiciousCrate.prefab` | 2 |
| `FixedItemPlacements/TopRed` | `Assets/_Game/Prefabs/Items/Lab/LabCrate.prefab` | 2 |
| `FixedItemPlacements/TopRed` | `Assets/_Game/Prefabs/Items/Lab/LabRadio.prefab` | 4 |
| `FixedItemPlacements/VaultInterior` | `Assets/_Game/Prefabs/Items/Lab/LabGraphicsCard.prefab` | 2 |
| `FixedItemPlacements/VaultInterior` | `Assets/_Game/Prefabs/Items/Lab/LabDDR5Ram.prefab` | 2 |
| `FixedItemPlacements/CenterGreen` | `Assets/_Game/Prefabs/Items/Lab/LabLaptopBlack.prefab` | 2 |
| `FixedItemPlacements/CenterGreen` | `Assets/_Game/Prefabs/Items/Lab/LabLaptopBlue.prefab` | 2 |
| `FixedItemPlacements/CenterGreen` | `Assets/_Game/Prefabs/Items/Lab/LabSuspiciousCrate.prefab` | 2 |
| `FixedItemPlacements/CenterGreen` | `Assets/_Game/Prefabs/Items/Lab/LabCrate.prefab` | 2 |
| `FixedItemPlacements/CenterGreen` | `Assets/_Game/Prefabs/Items/Lab/LabRadar.prefab` | 3 |
| `FixedItemPlacements/CenterGreen` | `Assets/_Game/Prefabs/Items/Lab/LabPistol.prefab` | 2 |
| `FixedItemPlacements/BottomSmall` | `Assets/_Game/Prefabs/Items/Lab/LabRobotHead.prefab` | 1 |

## Task 1: Establish the dedicated Unity scene context

**Files:**

- Read: `.agents/AGENTS.md`
- Read: `.agents/config/project-profile.conf`
- Read: `ProjectSettings/ProjectVersion.txt`
- Read: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Complete the mandatory Unity identity gate**

Record the exact `Name@hash`, exact physical `projectRoot`, Unity version, active scene, and `ready_for_tools` value.

- [ ] **Step 2: Load `GameScene` without entering Play Mode**

Use Unity MCP scene management. Do not use direct YAML editing.

- [ ] **Step 3: Inspect the existing hierarchy and item objects**

Query the hierarchy with paging. Search for existing `ItemPickup` and item-placement parents. If a suitable existing parent exists, reuse it. Otherwise create only:

```text
FixedItemPlacements
├── LeftPurple
├── TopRed
├── VaultInterior
├── CenterGreen
└── BottomSmall
```

- [ ] **Step 4: Inspect the map from above**

Use a Scene View or temporary top-down MCP screenshot to map the four annotated zones to real scene geometry. Do not save temporary cameras or helper objects.

## Task 2: Place the left purple zone

**Files:**

- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Instantiate the 13 required prefabs**

Instantiate under `FixedItemPlacements/LeftPurple`:

```text
LabLaptopBlack x2
LabLaptopBlue x2
LabCrate x2
LabSuspiciousCrate x2
LabRobotHead x2
LabFryingPan x3
```

- [ ] **Step 2: Position the objects**

Distribute objects across the left purple zone. Keep door arcs, corridor openings, wall colliders, and the connecting passage clear. Floor placement is valid. Use varied Y rotations where appropriate, but do not change prefab scale.

- [ ] **Step 3: Count before continuing**

Confirm the parent has exactly 13 direct item children and the type counts match the list.

## Task 3: Place the top red zone and vault interior

**Files:**

- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Instantiate the 12 top-zone prefabs**

Instantiate under `FixedItemPlacements/TopRed`:

```text
LabLaptopBlack x2
LabLaptopBlue x2
LabSuspiciousCrate x2
LabCrate x2
LabRadio x4
```

- [ ] **Step 2: Position the top-zone objects**

Distribute the 12 objects inside the top red zone but outside the vault interior. Keep the vault approach, doors, and connecting corridor clear.

- [ ] **Step 3: Instantiate the four vault rewards**

Instantiate under `FixedItemPlacements/VaultInterior`:

```text
LabGraphicsCard x2
LabDDR5Ram x2
```

- [ ] **Step 4: Position the vault rewards**

Place all four objects far enough inside the closed vault that they cannot be targeted or collected from outside. Do not alter `VaultController`, colliders, item availability, or prefab data.

- [ ] **Step 5: Count before continuing**

Confirm `TopRed` has exactly 12 direct item children and `VaultInterior` has exactly 4.

## Task 4: Place the center green and bottom small zones

**Files:**

- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Instantiate the 13 center-zone prefabs**

Instantiate under `FixedItemPlacements/CenterGreen`:

```text
LabLaptopBlack x2
LabLaptopBlue x2
LabSuspiciousCrate x2
LabCrate x2
LabRadar x3
LabPistol x2
```

- [ ] **Step 2: Position the center-zone objects**

Distribute objects across the center green zone. Keep the top, side, and bottom corridor entrances clear. Floor placement is valid.

- [ ] **Step 3: Instantiate and position the bottom-zone item**

Instantiate one `LabRobotHead` under `FixedItemPlacements/BottomSmall`, inside the lower small purple room and away from its doorway.

- [ ] **Step 4: Count before continuing**

Confirm `CenterGreen` has exactly 13 direct item children and `BottomSmall` has exactly 1.

## Task 5: Save, check, and report

**Files:**

- Modify: `Assets/_Game/Scenes/GameScene.unity`

- [ ] **Step 1: Perform the final hierarchy count**

The required direct-child totals are:

```text
LeftPurple: 13
TopRed: 12
VaultInterior: 4
CenterGreen: 13
BottomSmall: 1
Total: 43
```

- [ ] **Step 2: Check prefab and placement invariants**

Confirm:

```text
LabLaptopBlack: 6
LabLaptopBlue: 6
LabCrate: 6
LabSuspiciousCrate: 6
LabRobotHead: 3
LabFryingPan: 3
LabRadio: 4
LabGraphicsCard: 2
LabDDR5Ram: 2
LabRadar: 3
LabPistol: 2
Total: 43
```

Confirm no item has modified prefab scale, no obvious collider overlap exists, and the four vault rewards remain inaccessible from outside the closed vault.

- [ ] **Step 3: Save the scene**

Save only `Assets/_Game/Scenes/GameScene.unity`. Do not save unrelated open scenes or assets.

- [ ] **Step 4: Wait for Unity to become ready**

Read `mcpforunity://editor/state` until compilation and asset update are idle.

- [ ] **Step 5: Check Console compile errors**

Read only current Console errors. Report the result without claiming PlayMode, gameplay, multiplayer, build, or visual runtime verification.

- [ ] **Step 6: Submit the implementation report**

Use this format:

```text
Changed files:
- Assets/_Game/Scenes/GameScene.unity

Placement:
- LeftPurple: 13
- TopRed: 12
- VaultInterior: 4
- CenterGreen: 13
- BottomSmall: 1
- Total: 43

Unity identity:
- physical projectRoot:
- Name@hash:
- ready_for_tools:
- endpoint/port: not_changed or exact change/restoration record

Compile/Console:
- result:

not_run:
- EditMode
- PlayMode
- multiplayer
- runtime gameplay
- Player Build
- external CI

Remaining risks:
- Runtime pickup reachability and multiplayer synchronization are not proven without separately approved runtime validation.
```

Do not commit the scene. Return control to the main agent for independent static review first.
