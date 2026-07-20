# Emoji Auto Pickup And Hotbar Policy Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Restrict the hand hotbar to emoji cards and collect nearby emoji cards automatically within 1.5 metres.

**Architecture:** A pure item-type policy guards every hotbar insertion. The state-authoritative player interaction controller periodically scans a bounded non-alloc physics buffer and routes only nearby emoji pickups through the existing authoritative collection method.

**Tech Stack:** Unity 6000.3, C#, Fusion 2, NUnit, Unity Test Framework

---

### Task 1: Emoji-only hotbar policy

**Files:**
- Create: `Assets/_Game/Scripts/03_Player/Logic/HotbarItemPolicy.cs`
- Create: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInventory.cs`

- [ ] Add failing policy tests proving `EmojiCardData` is accepted and ordinary `ItemData` is rejected.
- [ ] Run `HotbarItemPolicyTests` and confirm the missing policy failure.
- [ ] Implement `HotbarItemPolicy.CanStore(ItemData)` with an `EmojiCardData` type check.
- [ ] Guard `Internal_TryAddItem` after resolving the item from `ItemDatabase`.
- [ ] Run the policy tests and confirm they pass.

### Task 2: Server-side 1.5m emoji collection

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

- [ ] Add a failing contract test for a 1.5m auto-pickup radius and emoji-only target filtering.
- [ ] Add a serialized 1.5m radius, a bounded overlap buffer, and a server-only periodic scan.
- [ ] Resolve the authoritative player reference and call the existing `ItemPickup.Interact` only for valid emoji pickups.
- [ ] Preserve full-hotbar failure by leaving unsuccessful pickups spawned.
- [ ] Run the targeted test when validation is resumed.

### Task 3: Deferred regression verification

**Files:**
- Test: `Assets/_Game/Tests/EditMode/HotbarItemPolicyTests.cs`
- Test: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

- [ ] Run targeted EditMode tests.
- [ ] Run the targeted Fusion PlayMode inventory test.
- [ ] Confirm Unity compilation and inspect console errors.
- [ ] Run the project harness and record pre-existing warnings separately.
