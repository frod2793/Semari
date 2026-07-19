# Non-Title Button Interaction Color Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Preserve the navy normal artwork and display an exact `#EE486A` box on hover, press, and selection for every non-title button in `TitleScene`.

**Architecture:** `ButtonHoverEffect` remains the single interaction-state controller. Each in-scope button uses its original graphic as a Unity UI `Mask` around a sprite-less white, non-raycast overlay `Image`, producing the requested final color without multiplying pink by the navy source artwork.

**Tech Stack:** Unity 6000.3.19f1, uGUI, TextMeshPro, DOTween, Unity Test Framework EditMode tests

## Global Constraints

- Keep the existing `#1E1C4C` artwork visible in the normal state.
- Use exact interaction color `#EE486A` (`Color32(238, 72, 106, 255)`).
- Exclude the main Play, Settings, and Exit title buttons.
- Do not change unrelated gameplay or settings-scene buttons.
- Preserve existing layout, text, scale animation, and transition timing.
- Do not commit intermediate steps; commit only after all implementation and verification are complete.

---

### Task 1: Lock the interaction-state contract with EditMode tests

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/TitleButtonHoverEffectTests.cs`
- Test: `Assets/_Game/Tests/EditMode/TitleButtonHoverEffectTests.cs`

**Interfaces:**
- Consumes: `GW_Devpirot.UI.ButtonHoverEffect`, `IPointerEnterHandler`, `IPointerExitHandler`, `ISelectHandler`, `IDeselectHandler`
- Produces: regression coverage for transparent normal overlay and exact pink interactive overlay

- [ ] **Step 1: Add failing tests for the white-overlay contract**

Create a white `Image` overlay, assign it to `ButtonHoverEffect.m_background` through `SerializedObject`, invoke `Awake`, then assert normal alpha is zero. Invoke `OnPointerEnter` with zero duration and assert `overlay.color == new Color32(238, 72, 106, 255)`. Invoke `OnPointerExit` and assert alpha returns to zero. Add the equivalent selection/deselection assertion.

- [ ] **Step 2: Run the focused EditMode test and verify RED**

Run:

Use Unity MCP `run_tests(mode="EditMode", test_names=["GW_Devpirot.Tests.TitleButtonHoverEffectTests"])`, then poll its job with `get_test_job`.

Expected: at least one new test fails because the current test fixture or component does not yet enforce the white-overlay interaction contract.

- [ ] **Step 3: Make the smallest component adjustment required by the tests**

Modify `ButtonHoverEffect` only if the RED result shows state behavior is missing. Keep `m_hoverBackgroundColor` at:

```csharp
new Color32(238, 72, 106, 255)
```

Keep normal overlay alpha at zero and interactive overlay alpha at 255. Do not add a shader or sprite-swapping state machine.

- [ ] **Step 4: Re-run the focused test and verify GREEN**

Run the same focused test command. Expected: all `TitleButtonHoverEffectTests` pass with no compilation errors.

### Task 2: Add scene-configuration regression coverage

**Files:**
- Modify: `Assets/_Game/Tests/Tests/TitleSceneStabilityTest.cs`
- Test: `Assets/_Game/Tests/Tests/TitleSceneStabilityTest.cs`

**Interfaces:**
- Consumes: serialized `Assets/_Game/Scenes/TitleScene.unity` content and the `ButtonHoverEffect` component GUID
- Produces: coverage that in-scope buttons have valid overlay references and the three main title buttons remain excluded

- [ ] **Step 1: Add a failing scene contract test**

Load `TitleScene` in EditMode, identify the main Play, Settings, and Exit buttons through the existing title presenter references, and assert they are excluded. Enumerate the remaining active lobby buttons and assert each configured `ButtonHoverEffect` has a non-null background `Image`, the image has a white base color before runtime alpha initialization, and `raycastTarget` is false.

- [ ] **Step 2: Run the focused scene test and verify RED**

Run:

Use Unity MCP `run_tests(mode="EditMode", test_names=["GW_Devpirot.Tests.TitleSceneStabilityTest"])`, then poll its job with `get_test_job`.

Expected: FAIL listing non-title buttons whose effect overlay is missing, uses the navy source image, or blocks raycasts.

### Task 3: Configure white overlays for all in-scope TitleScene buttons

**Files:**
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
- Modify only if Task 1 requires it: `Assets/_Game/Scripts/06_UI/Common/ButtonHoverEffect.cs`

**Interfaces:**
- Consumes: existing button box sprite geometry and `ButtonHoverEffect.m_background`
- Produces: one transparent-at-rest white overlay per in-scope non-title button

- [ ] **Step 1: Inventory the exact in-scope buttons in the loaded scene**

Use the title/lobby presenter serialized references plus the hierarchy to enumerate matching, host, room-list, create-room, submit, cancel, join, ready, and related waiting-room controls. Record the three title buttons separately as exclusions.

- [ ] **Step 2: Add or retarget each interaction overlay**

For each in-scope button, create or reuse a child `Image` matching the box bounds. Leave its sprite empty so it renders white before tinting, set alpha to zero, disable raycast targeting, place it above the navy background and below the label, and assign it to `ButtonHoverEffect.m_background`. Add a Unity UI `Mask` to the original button graphic so the original alpha clips the overlay to the hand-drawn silhouette.

- [ ] **Step 3: Remove competing built-in tint behavior**

Set each in-scope `Button.transition` to `None`, or set highlighted/pressed/selected colors to white where transition must remain for an existing dependency. Ensure no pressed state uses the previous yellow color.

- [ ] **Step 4: Run focused EditMode tests and verify GREEN**

Run both focused commands from Tasks 1 and 2. Expected: all focused tests pass.

### Task 4: Full verification and final commit

**Files:**
- Verify: `Assets/_Game/Scenes/TitleScene.unity`
- Verify: `Assets/_Game/Scripts/06_UI/Common/ButtonHoverEffect.cs`
- Verify: `Assets/_Game/Tests/EditMode/TitleButtonHoverEffectTests.cs`
- Verify: `Assets/_Game/Tests/Tests/TitleSceneStabilityTest.cs`

**Interfaces:**
- Consumes: completed scene and interaction behavior
- Produces: verified visual behavior with no unrelated files committed

- [ ] **Step 1: Run the complete EditMode suite**

Use Unity MCP `run_tests(mode="EditMode")`, then poll its job with `get_test_job`.

Expected: exit code 0 with all EditMode tests passing.

- [ ] **Step 2: Check Unity compilation and console**

Wait until Unity is not compiling, then confirm the console contains no new errors caused by this change.

- [ ] **Step 3: Perform visual interaction verification**

Open `TitleScene`, enter Play Mode, and inspect matching, host, room-list, create/cancel, join, and waiting-room buttons. Expected: normal boxes remain navy; hover, press, and selection show exact pink without a dark multiplied tint; Play, Settings, and Exit retain their existing presentation.

- [ ] **Step 4: Review the final diff**

Run `git diff --check` and inspect `git diff` for only the design, plan, tests, component if needed, and `TitleScene`. Preserve all pre-existing unrelated working-tree changes.

- [ ] **Step 5: Commit once after user confirmation**

Stage only the files belonging to this feature and create one final commit. Do not stage the pre-existing `GameScene`, third-party moves, or unrelated image files.
