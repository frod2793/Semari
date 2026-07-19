# Non-Title Button Interaction Color Design

## Goal

Keep the existing `#1E1C4C` artwork visible in the normal state and make the final visible box color exactly `#EE486A` while a non-title button is hovered, pressed, or selected.

## Scope

- Apply to interactive buttons in `TitleScene`, including matching, host, room-list, room creation, cancellation, submission, joining, and related lobby/waiting-room controls.
- Exclude the three main title buttons: Play, Settings, and Exit.
- Preserve the current normal-state artwork, layout, text, scale animation, and transition duration unless a small reference adjustment is required for the overlay.
- Do not change unrelated gameplay or settings-scene buttons.

## Chosen Approach

Use a separate white overlay image for the interaction color. The existing navy artwork remains unchanged underneath and also supplies the silhouette through a Unity UI `Mask`. During an interaction state, `ButtonHoverEffect` fades the sprite-less white overlay to `#EE486A`; outside an interaction state, the overlay alpha is zero.

This avoids Unity UI's multiplicative tint problem. Tinting pixels already colored `#1E1C4C` cannot produce the brighter red channel required by `#EE486A`, while tinting a white mask produces the requested color directly.

## State Behavior

- Normal: original `#1E1C4C` artwork remains visible; overlay alpha is zero.
- Pointer hover: overlay transitions to opaque `#EE486A`.
- Pointer press/click: the visible box remains `#EE486A`, with no yellow pressed state.
- Keyboard/gamepad selection: overlay remains `#EE486A` while selected.
- Pointer exit or deselection: overlay fades back to zero alpha and reveals the original artwork.
- Disabled: existing disabled appearance remains unchanged.

## Components and Assets

- Reuse `ButtonHoverEffect` as the shared interaction-state controller.
- Give each in-scope button a sprite-less white overlay `Image` stretched to the original box bounds.
- Use the original button graphic as a `Mask` so its alpha preserves the hand-drawn silhouette without multiplying its navy RGB into the interaction color.
- Ensure the overlay does not block raycasts.
- Configure the button's built-in `ColorBlock` so highlighted, pressed, and selected states do not introduce a competing yellow or multiplicative tint.
- Keep the main title buttons on their current presentation path and do not attach or retarget this overlay behavior to them.

## Verification

Automated EditMode coverage will verify:

- the configured interaction color is `#EE486A`;
- the normal state restores a transparent overlay;
- hover and selection produce an opaque `#EE486A` overlay;
- in-scope `TitleScene` buttons use the shared effect and a valid overlay reference;
- Play, Settings, and Exit remain excluded.

After automated tests, open `TitleScene` and visually verify at least matching, host, room-list, create/cancel, and join controls in normal, hover, and click states. Confirm that the final displayed interaction color is pink rather than a navy-pink multiplied result.

## Non-Goals

- Redesigning button sprites or typography.
- Changing the title-button hover presentation.
- Introducing a custom shader or separate pink sprite set.
- Refactoring unrelated lobby navigation or networking code.
