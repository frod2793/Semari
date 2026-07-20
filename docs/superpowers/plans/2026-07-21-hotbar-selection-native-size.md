# Hotbar Selection Native Size Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Render the selected hotbar frame at its 149×192 native size without changing the 149×149 slot layout.

**Architecture:** Keep the root image as the stable default-slot background. Add a non-raycast child selection overlay whose RectTransform uses the selected sprite native size and remains behind icon content.

**Tech Stack:** Unity UI, C#, NUnit EditMode tests

---

### Task 1: Selection overlay contract

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/UI/InventorySlotUIResourceTests.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InventorySlotUI.cs`

- [ ] Change the existing different-sprite-size test to require an unchanged root size and a native-sized child overlay.
- [ ] Run the targeted EditMode test and confirm it fails before implementation.
- [ ] Add lazy overlay creation, native sizing, background ordering, and selected-state visibility.
- [ ] Run the targeted test and related inventory UI tests.
