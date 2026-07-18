# Code Logic Review Improvements Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace legacy multiplayer automation JSON paths with one versioned, safely published protocol and strengthen scenario and editor-hotbar logic tests.

**Architecture:** A shared protocol module owns the current version, strict validation, serialization, and replace-safe publication. Immutable phase descriptors define the ten-step interaction contract while the coordinator keeps Unity setup/execution. Editor previews become event-driven and selection stops changing slot layout size.

**Tech Stack:** Unity 6000.3.19f1, C#, Fusion 2, UniTask, Unity `JsonUtility`, NUnit, PowerShell.

## Global Constraints

- Preserve bag capacity, immediate wallet credit, held-only storage, movement speed, and HUD warning behavior.
- Keep the intentional `GameScene.unity` hotbar position unchanged.
- Do not modify font, PNG, Photon meta, DecalCollider meta, or unrelated save/settings JSON assets.
- Support exactly one automation JSON protocol version; delete compatibility readers, optional legacy fields, converters, and fallback names.
- Reject missing or unsupported versions with a clear error.
- Failed publication must preserve the completed destination and remove temporary artifacts.
- Use TDD and commit each independently testable task.

---

### Task 1: Versioned replace-safe JSON publication

**Files:**
- Create: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerAutomationProtocol.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs:9-98`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs:307-378`
- Test: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs`

**Interfaces:**
- Produces: `MultiplayerAutomationProtocol.CurrentVersion`.
- Produces: `MultiplayerAutomationJsonFile.Write<T>(string, T, IAtomicFileSystem)` and `TryRead<T>(...)`.
- Produces: injectable `IAtomicFileSystem` plus `PhysicalAtomicFileSystem`.
- Replaces: `MultiplayerInteractionObservationDTO.WriteAtomic` with `Write`; adds mandatory `ProtocolVersion`.

- [ ] **Step 1: Write failing publication and version tests**

Add tests for initial write, replacement, unsupported/missing version, and injected replace failure:

```csharp
[Test]
public void Write_ReplacesCompletedObservationWithoutArtifacts()
{
    string path = Path.Combine(m_tempDirectory, "observation.json");
    CreateObservation("old").Write(path);
    CreateObservation("new").Write(path);
    Assert.That(MultiplayerInteractionObservationDTO.TryRead(path, out var value, out var error), Is.True, error);
    Assert.That(value.Step, Is.EqualTo("new"));
    Assert.That(value.ProtocolVersion, Is.EqualTo(MultiplayerAutomationProtocol.CurrentVersion));
    Assert.That(Directory.GetFiles(m_tempDirectory, "*.tmp-*"), Is.Empty);
}

[Test]
public void TryRead_RejectsLegacyAndUnsupportedVersions()
{
    string path = Path.Combine(m_tempDirectory, "legacy.json");
    File.WriteAllText(path, "{\"Step\":\"legacy\"}");
    Assert.That(MultiplayerInteractionObservationDTO.TryRead(path, out _, out string missing), Is.False);
    StringAssert.Contains("ProtocolVersion", missing);
    File.WriteAllText(path, "{\"ProtocolVersion\":999,\"Step\":\"future\"}");
    Assert.That(MultiplayerInteractionObservationDTO.TryRead(path, out _, out string future), Is.False);
    StringAssert.Contains("Unsupported", future);
}

[Test]
public void Write_WhenReplaceFails_PreservesOldFile()
{
    string path = Path.Combine(m_tempDirectory, "observation.json");
    CreateObservation("old").Write(path);
    Assert.Throws<IOException>(() => MultiplayerAutomationJsonFile.Write(path, CreateObservation("new"), new ReplaceFailingFileSystem()));
    Assert.That(MultiplayerInteractionObservationDTO.TryRead(path, out var value, out _), Is.True);
    Assert.That(value.Step, Is.EqualTo("old"));
}
```

- [ ] **Step 2: Run the focused test and verify RED**

```powershell
& 'E:\Unity_workSpace\Install\6000.3.19f1\Editor\Unity.exe' -batchmode -projectPath 'E:\Unity_workSpace\Projects\GW_Devpirot' -runTests -testPlatform EditMode -testFilter 'GW_Devpirot.Tests.MultiplayerInteractionObservationTests' -testResults 'Temp/TestResults/protocol-red.xml' -logFile 'Temp/TestResults/protocol-red.log' -quit
```

Expected: FAIL because the protocol and new APIs do not exist.

- [ ] **Step 3: Implement the minimal shared protocol**

```csharp
public static class MultiplayerAutomationProtocol
{
    public const int CurrentVersion = 1;
}

public interface IAtomicFileSystem
{
    bool Exists(string path);
    void WriteAllText(string path, string contents);
    void Move(string source, string destination);
    void Replace(string source, string destination);
    void Delete(string path);
}

public static void Write<T>(string path, T value, IAtomicFileSystem fileSystem = null)
{
    fileSystem ??= PhysicalAtomicFileSystem.Instance;
    string destination = Path.GetFullPath(path);
    string directory = Path.GetDirectoryName(destination);
    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
    string temporary = destination + ".tmp-" + Guid.NewGuid().ToString("N");
    try
    {
        fileSystem.WriteAllText(temporary, JsonUtility.ToJson(value, true));
        if (fileSystem.Exists(destination)) fileSystem.Replace(temporary, destination);
        else fileSystem.Move(temporary, destination);
    }
    finally
    {
        if (fileSystem.Exists(temporary)) fileSystem.Delete(temporary);
    }
}
```

Use UTF-8 without BOM. `PhysicalAtomicFileSystem.Replace` must call `File.Replace`. If and only if the platform throws `PlatformNotSupportedException`, use a uniquely named same-directory backup, move the destination to backup, move the completed temporary file to destination, restore backup on failure, and delete backup after success. Never use an unrecoverable delete-then-move path. Add tests for fallback success and fallback restoration. Add `ProtocolVersion = CurrentVersion` and validate version before `Step` in `TryRead`.

- [ ] **Step 4: Replace every `.WriteAtomic(...)` call with `.Write(...)` and prove the old API is absent**

```powershell
rg -n "WriteAtomic|File\.Delete\(path\)" Assets/_Game/Scripts/99_Automation/Multiplayer Assets/_Game/Tests/EditMode/Multiplayer
```

Expected: no matches.

- [ ] **Step 5: Run the focused tests and `dotnet build GW_Devpirot.sln --no-restore -v:minimal`**

Expected: tests PASS and build reports 0 errors.

- [ ] **Step 6: Commit**

```powershell
git add -- Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerAutomationProtocol.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerAutomationProtocol.cs.meta Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionObservationDTO.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerInteractionObservationTests.cs
git commit -m "fix: 자동화 JSON 원자적 게시 구현"
```

---

### Task 2: Replace the hand-built result JSON format

**Files:**
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestResultDTO.cs:12-190`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestAgent.cs:445-489`
- Modify: `Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs:220-245`
- Test: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs:180-225`

**Interfaces:**
- Produces: `MultiplayerTestResultDTO.ProtocolVersion`, `Write`, and `TryRead`.
- Removes: `WriteJson`, `ToJson`, `AppendString`, `AppendInteger`, `AppendFloat`, `AppendBoolean`, `AppendLineEnding`, and `Escape`.
- Consumes: Task 1 shared protocol.

- [ ] **Step 1: Write failing current-version round-trip and legacy-rejection tests**

```csharp
[Test]
public void Result_WriteThenRead_RoundTripsCurrentProtocol()
{
    string path = Path.Combine(m_tempDirectory, "result.json");
    var expected = new MultiplayerTestResultDTO { IsSuccess = true, Role = "Host", InteractionChecksPassed = 10, InteractionChecksTotal = 10 };
    expected.Write(path);
    Assert.That(MultiplayerTestResultDTO.TryRead(path, out var actual, out var error), Is.True, error);
    Assert.That(actual.ProtocolVersion, Is.EqualTo(MultiplayerAutomationProtocol.CurrentVersion));
    Assert.That(actual.InteractionChecksPassed, Is.EqualTo(10));
}

[Test]
public void Result_TryRead_RejectsUnversionedLegacyJson()
{
    string path = Path.Combine(m_tempDirectory, "legacy-result.json");
    File.WriteAllText(path, "{\"isSuccess\":true,\"role\":\"Host\"}");
    Assert.That(MultiplayerTestResultDTO.TryRead(path, out _, out string error), Is.False);
    StringAssert.Contains("ProtocolVersion", error);
}
```

- [ ] **Step 2: Run `MultiplayerTestScenarioTests` and verify RED**

Expected: FAIL because strict result APIs do not exist.

- [ ] **Step 3: Convert the DTO to `[Serializable]` public fields and shared serialization**

```csharp
public int ProtocolVersion = MultiplayerAutomationProtocol.CurrentVersion;
public void Write(string path) => MultiplayerAutomationJsonFile.Write(path, this);
public static bool TryRead(string path, out MultiplayerTestResultDTO result, out string error) =>
    MultiplayerAutomationJsonFile.TryRead(path, Validate, out result, out error);
```

`Validate` must reject every version except `CurrentVersion`. Delete the manual builder and old wrapper methods completely.

- [ ] **Step 4: Switch all producers and consumers together**

Replace `WriteJson` in `MultiplayerTestAgent`. Replace `File.ReadAllText` inspection in `MultiplayerTestOrchestrator` with typed `TryRead` and checks of `IsSuccess`, `InteractionChecksPassed`, and `InteractionChecksTotal`.

- [ ] **Step 5: Prove legacy result code is gone**

```powershell
rg -n "WriteJson|ToJson\(|AppendString|AppendInteger|AppendFloat|AppendBoolean" Assets/_Game/Scripts Assets/_Game/Tests Assets/docs
```

Expected: no matches.

- [ ] **Step 6: Run focused tests/build and commit**

```powershell
git add -- Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestResultDTO.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestAgent.cs Assets/_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs
git commit -m "refactor: 멀티플레이 결과 JSON 프로토콜 교체"
```

---

### Task 3: Typed ten-phase interaction contract

**Files:**
- Create: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs`
- Modify: `Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs:31-301`
- Test: `Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs:100-180`

**Interfaces:**
- Produces: `MultiplayerInteractionPhase`, `MultiplayerInteractionActor`, `MultiplayerInteractionAction`, `MultiplayerInteractionScenario.Phases`.
- Descriptors contain data only; coordinator retains runtime Unity references and execution.

- [ ] **Step 1: Delete source-string assertions and write failing typed contract tests**

```csharp
[Test]
public void InteractionScenario_DefinesUniqueOrderedTenPhases()
{
    var phases = MultiplayerInteractionScenario.Phases;
    Assert.That(phases.Count, Is.EqualTo(10));
    Assert.That(phases.Select(x => x.Step).Distinct().Count(), Is.EqualTo(10));
    CollectionAssert.AreEqual(
        new[] { StoreInBag, Interact, StoreInBag, Observe, Interact, StoreInBag, Observe, Observe, EndStage, Observe },
        phases.Select(x => x.Action).ToArray());
}
```

Use fully qualified enum values in the actual test.

- [ ] **Step 2: Run scenario tests and verify RED**

Expected: FAIL because descriptors do not exist.

- [ ] **Step 3: Implement immutable descriptors**

```csharp
public enum MultiplayerInteractionActor { Host, Client }
public enum MultiplayerInteractionAction { Observe, Interact, StoreInBag, EndStage }
public readonly struct MultiplayerInteractionPhase
{
    public string Step { get; }
    public MultiplayerInteractionActor Actor { get; }
    public MultiplayerInteractionAction Action { get; }
    public MultiplayerInteractionPhase(string step, MultiplayerInteractionActor actor, MultiplayerInteractionAction action)
    {
        if (string.IsNullOrWhiteSpace(step)) throw new ArgumentException("Step is required.", nameof(step));
        Step = step; Actor = actor; Action = action;
    }
}
```

Define the exact existing ten step names and actors in their current order.

- [ ] **Step 4: Make the coordinator consume descriptors**

At each phase, retrieve `Phases[phase]` and derive `Step`, actor string, and input action centrally. Remove duplicated step/actor/action literals while keeping dynamic IDs, poses, capacities, and wallets in the coordinator. Guard `Phases.Count == k_ExpectedChecks` before execution.

- [ ] **Step 5: Run scenario/observation tests and build; expect PASS and 0 errors**

- [ ] **Step 6: Commit**

```powershell
git add -- Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionScenario.cs.meta Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs Assets/_Game/Tests/EditMode/Multiplayer/MultiplayerTestScenarioTests.cs
git commit -m "test: 멀티플레이 상호작용 단계 계약 구조화"
```

---

### Task 4: Event-driven editor previews and fixed slot dimensions

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InventoryUI.cs:43-116`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InventorySlotUI.cs:143-168`
- Test: `Assets/_Game/Tests/EditMode/UI/InventoryUIEditorPreviewTests.cs`
- Test: `Assets/_Game/Tests/EditMode/UI/InventorySlotUIResourceTests.cs`

**Interfaces:**
- Preserves: six-slot preview, hide flags, script reload, validation, and play-mode cleanup.
- Removes: `k_EditorPreviewCheckInterval`, `s_nextEditorPreviewCheckTime`, `EnsureAllEditorPreviews`, and `EditorApplication.update` subscription.
- Changes: `SetSelected` preserves authored `RectTransform.sizeDelta`.

- [ ] **Step 1: Write failing no-polling and fixed-size tests**

```csharp
[Test]
public void InventoryUI_HasNoPeriodicGlobalPreviewPolling()
{
    Assert.That(typeof(InventoryUI).GetMethod("EnsureAllEditorPreviews", BindingFlags.Static | BindingFlags.NonPublic), Is.Null);
    Assert.That(typeof(InventoryUI).GetField("s_nextEditorPreviewCheckTime", BindingFlags.Static | BindingFlags.NonPublic), Is.Null);
}

[Test]
public void SetSelected_WithDifferentSpriteSizes_PreservesAuthoredSize()
{
    Vector2 authored = new Vector2(96f, 96f);
    background.rectTransform.sizeDelta = authored;
    slot.SetSelected(false);
    slot.SetSelected(true);
    Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(authored));
}
```

Create 2×2 default and 8×4 selected sprites in the test.

- [ ] **Step 2: Run both UI fixtures and verify RED**

Expected: polling members exist and `SetNativeSize` changes dimensions.

- [ ] **Step 3: Remove polling and retain explicit events**

Delete the update subscription and polling method. Retain `OnEnable`, `OnValidate`, delayed refresh, script reload, and play-mode hooks. Subscribe defensively to `EditorApplication.hierarchyChanged` and debounce through existing delayed refresh.

- [ ] **Step 4: Remove `m_Selectable.SetNativeSize()` from `SetSelected` without adding another resize path**

The authored prefab/layout owns slot dimensions.

- [ ] **Step 5: Run both UI fixtures/build and commit**

```powershell
git add -- Assets/_Game/Scripts/06_UI/InGame/InventoryUI.cs Assets/_Game/Scripts/06_UI/InGame/InventorySlotUI.cs Assets/_Game/Tests/EditMode/UI/InventoryUIEditorPreviewTests.cs Assets/_Game/Tests/EditMode/UI/InventorySlotUIResourceTests.cs
git commit -m "refactor: 핫바 미리보기와 슬롯 크기 안정화"
```

---

### Task 5: Legacy cleanup, documentation, and end-to-end verification

**Files:**
- Modify: `Assets/docs/03_SetupGuides/Multiplayer_Test_Automation_Guide.md`
- Delete: only automation DTOs/helpers/fixtures proven unused after Tasks 1-4.

**Interfaces:**
- Current protocol is the only producer/consumer contract.
- `MultiplayerTestScenarioDTO` remains because it parses command-line arguments, not JSON.

- [ ] **Step 1: Inventory and classify remaining legacy references**

```powershell
rg -n "WriteAtomic|WriteJson|ToJson\(|AppendString|AppendInteger|AppendFloat|AppendBoolean|legacy|Legacy|interactionChecksPassed\"" Assets/_Game/Scripts/99_Automation Assets/_Game/Scripts/Editor/MultiplayerTests Assets/_Game/Tests Assets/docs/03_SetupGuides
rg -n "MultiplayerInteractionObservationDTO|MultiplayerTestResultDTO|MultiplayerTestScenarioDTO" Assets Scripts docs
```

Delete only unused compatibility code after confirming no production, test, external script, or documentation consumer remains.

- [ ] **Step 2: Update the guide**

Document `ProtocolVersion = 1`, strict rejection, atomic publication, current artifact names, and the ten phase names. Remove obsolete examples, compatibility wording, and the outdated `8/8` success condition; require `10/10` for both processes.

- [ ] **Step 3: Run the complete relevant EditMode suite**

```powershell
& 'E:\Unity_workSpace\Install\6000.3.19f1\Editor\Unity.exe' -batchmode -projectPath 'E:\Unity_workSpace\Projects\GW_Devpirot' -runTests -testPlatform EditMode -testFilter 'GW_Devpirot.Tests.MultiplayerInteractionObservationTests|GW_Devpirot.Tests.MultiplayerTestScenarioTests|GW_Devpirot.Tests.InventoryUIEditorPreviewTests|GW_Devpirot.Tests.InventorySlotUIResourceTests' -testResults 'Temp/TestResults/code-logic-improvements.xml' -logFile 'Temp/TestResults/code-logic-improvements.log' -quit
```

Expected: all selected tests PASS.

- [ ] **Step 4: Run build and bag regression fixture**

```powershell
dotnet build GW_Devpirot.sln --no-restore -v:minimal
& 'E:\Unity_workSpace\Install\6000.3.19f1\Editor\Unity.exe' -batchmode -projectPath 'E:\Unity_workSpace\Projects\GW_Devpirot' -runTests -testPlatform PlayMode -testFilter 'GW_Devpirot.Tests.InventoryLogicPrecisionTest' -testResults 'Temp/TestResults/bag-regression.xml' -logFile 'Temp/TestResults/bag-regression.log' -quit
```

Expected: build has 0 errors and fixture passes.

- [ ] **Step 5: Build and run the existing two-process smoke test**

Expected: Host and Client result files parse as protocol 1, both report `10/10`, every phase artifact parses, and no `.tmp-*`/`.bak-*` remains.

- [ ] **Step 6: Verify legacy removal and excluded assets**

```powershell
git diff --name-only 9916b65b..HEAD
git diff --check 9916b65b..HEAD
rg -n "WriteAtomic|WriteJson|AppendString|AppendInteger|AppendFloat|AppendBoolean" Assets/_Game/Scripts Assets/_Game/Tests Assets/docs
```

Expected: no new changes to excluded assets and no removed API references.

- [ ] **Step 7: Commit documentation and proven cleanup**

```powershell
git add -- Assets/docs/03_SetupGuides/Multiplayer_Test_Automation_Guide.md
git commit -m "docs: 현재 멀티플레이 자동화 프로토콜 문서화"
```

Add exact deleted paths only if Step 1 proves they are unused.

---

## Final Review Gate

- Request read-only review of `9916b65b..HEAD` against `docs/superpowers/specs/2026-07-18-code-logic-review-improvements-design.md`.
- Fix every Critical and Important finding.
- Re-run Task 5 Steps 3-6 after fixes.
- Declare completion only with fresh test, build, external multiplayer, legacy-reference, and excluded-asset evidence.
