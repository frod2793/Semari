# Object Lab Contract Alignment Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 오브젝트 물리·파손·드롭 필드와 연구소 14개 논리 행/21개 실제 에셋을 Confluence 카탈로그에 맞춘다.

**Architecture:** manifest가 카탈로그의 단일 생성 원본이며 Editor builder가 데이터·프리팹을 재현 가능하게 만든다. 런타임 `InteractableProp`은 검증된 필드만 소비하고 boolean 1회 파손을 서버 권위로 처리한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Photon Fusion, Unity Editor API, NUnit

## Global Constraints

- Branch: `codex/object-lab-contract-alignment`
- Codex task: `object_lab_alignment`
- Base includes committed Confluence documentation baseline.
- Never modify `Assets/_Game/Scenes/GameScene.unity`.
- Do not modify third-party source assets.
- Do not add the excluded 22-emoji expansion.
- Desk light and vault reward prefabs/data are prepared here; scene placement happens only in integration.
- Tests/runtime/build execute only with explicit current authorization; otherwise record `not_run`.

---

### Task 1: 14행과 21개 엔트리 manifest 계약

**Files:**
- Modify: `Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetManifest.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/LabItemAssetContractTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs`

**Interfaces:**
- Produces: each `Entry` has logical row ID, variant ID, gravity ratio, collision, grabbable, breakable, drops JSON, value, weight, availability
- Consumes: Confluence catalog rows 1–14

- [ ] **Step 1: Add a complete mapping assertion**

Assert 14 distinct logical row IDs expand to 21 entries: notebook 2, nine keys, suspicious crate, crate, radio, pistol, robot head, frying pan, desk light, radar, graphics card, DDR5 RAM. Assert key identity uniqueness and non-storable status.

- [ ] **Step 2: Run focused tests**

Expected: FAIL where manifest fields or exact mapping are missing.

- [ ] **Step 3: Update manifest entries**

Copy exact catalog values. Use explicit variant IDs rather than deriving identity from display names. Mark graphics card and DDR5 RAM `AfterVaultOpened`.

- [ ] **Step 4: Run focused tests**

Expected: PASS for 14↔21 reconciliation and all field values.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetManifest.cs Assets/_Game/Tests/EditMode/Items/LabItemAssetContractTests.cs Assets/_Game/Tests/EditMode/Items/LabKeyRulesTests.cs
git commit -m "feat: 연구소 14행 21에셋 계약 정합화"
```

### Task 2: boolean 파손과 drop JSON 검증

**Files:**
- Modify: `Assets/_Game/Scripts/08_Props/InteractableProp.cs`
- Create: `Assets/_Game/Scripts/08_Props/PropDropRules.cs`
- Create: `Assets/_Game/Scripts/08_Props/PropDropRules.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/Props/PropDropRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/Props/PropDropRulesTests.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/Props/InteractablePropRulesTests.cs`
- Create: `Assets/_Game/Tests/EditMode/Props/InteractablePropRulesTests.cs.meta`

**Interfaces:**
- Produces: `bool TryParse(string json, out IReadOnlyList<DropEntry> entries)`, `bool ShouldBreak(bool isBreakable, bool isAlreadyBroken, bool hasValidBreakEvent)`
- Consumes: `item`, `probability`, `quantity`

- [ ] **Step 1: Add failing parser and break tests**

Cover null/empty/malformed JSON, probability below 0 or above 1, non-positive item/quantity, valid multiple entries, non-breakable object, and duplicate damage after first break.

- [ ] **Step 2: Run focused tests**

Expected: FAIL because current JSON parsing can partially accept invalid data and current break behavior accumulates health.

- [ ] **Step 3: Implement Pure C# rules and adapt `InteractableProp`**

Reject the entire table if any entry is invalid. Make the first valid destruction event transition a breakable prop once; preserve serialized legacy health only for compatibility and do not use it as the decision source.

- [ ] **Step 4: Run focused tests**

Expected: PASS for validation and one-shot break behavior.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/08_Props/InteractableProp.cs Assets/_Game/Scripts/08_Props/PropDropRules.cs* Assets/_Game/Tests/EditMode/Props
git commit -m "feat: 오브젝트 파손과 드롭 계약 정합화"
```

### Task 3: 물리 필드와 생성기 반영

**Files:**
- Modify: `Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetBuilder.cs`
- Modify: `Assets/_Game/Scripts/04_Items/Lab/LabItemData.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/LabItemAssetBuilderTests.cs`
- Modify: `Assets/_Game/Tests/EditMode/Items/LabItemDataTests.cs`

**Interfaces:**
- Consumes: complete manifest `Entry`
- Produces: reproducible `LabItemData` and prefab serialization for gravity/collision/grab/break/drop/name/description/reward

- [ ] **Step 1: Add failing generated-asset contract tests**

For representative collision-off key, breakable crate, gravity 0.7 crate, gravity 1.3 robot head, and vault reward, assert generated data and prefab `InteractableProp` fields exactly match manifest.

- [ ] **Step 2: Run focused tests**

Expected: FAIL for fields not currently serialized by builder.

- [ ] **Step 3: Extend builder with existing-field serialization**

Set only project-owned components. Preserve GUIDs by updating assets in place. Ensure `m_useCollision`, `m_isGrabbable`, `m_isBreakable`, `m_gravityRatio`, drop JSON, and localization keys are assigned.

- [ ] **Step 4: Run focused tests**

Expected: PASS and builder second run produces no serialized diff.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/Editor/Items/Lab/LabItemAssetBuilder.cs Assets/_Game/Scripts/04_Items Assets/_Game/Tests/EditMode/Items/LabItemAssetBuilderTests.cs Assets/_Game/Tests/EditMode/Items/LabItemDataTests.cs
git commit -m "feat: 연구소 오브젝트 필드 생성 정합화"
```

### Task 4: 전등·금고 보상 에셋 재생성

**Files:**
- Modify: `Assets/_Game/Data/Items/Lab/LabDeskLight.asset`
- Modify: `Assets/_Game/Data/Items/Lab/LabGraphicsCard.asset`
- Modify: `Assets/_Game/Data/Items/Lab/LabDDR5Ram.asset`
- Modify: `Assets/_Game/Prefabs/Items/Lab/LabDeskLight.prefab`
- Modify: `Assets/_Game/Prefabs/Items/Lab/LabGraphicsCard.prefab`
- Modify: `Assets/_Game/Prefabs/Items/Lab/LabDDR5Ram.prefab`
- Modify: `Assets/_Game/Data/Items/ItemDatabase.asset`

**Interfaces:**
- Consumes: `LabItemAssetBuilder.Build`
- Produces: desk light and vault reward assets available to integration

- [ ] **Step 1: Verify targets before mutation**

Use AssetDatabase and prefab inspection to confirm exact current paths and GUIDs. Abort rather than creating duplicate paths.

- [ ] **Step 2: Run the builder once in the dedicated Editor**

Expected: builder reports 21 valid entries, updates existing assets, and synchronizes ItemDatabase.

- [ ] **Step 3: Run asset contract tests when authorized**

Expected: 21 data/prefab pairs, DeskLight present, graphics/RAM marked vault rewards, and no duplicate Item IDs.

- [ ] **Step 4: Prove scene exclusion**

Run: `git diff --exit-code -- Assets/_Game/Scenes/GameScene.unity`

Expected: exit 0 and no output.

- [ ] **Step 5: Commit explicit generated assets**

```bash
git add Assets/_Game/Data/Items/Lab Assets/_Game/Prefabs/Items/Lab Assets/_Game/Data/Items/ItemDatabase.asset
git commit -m "chore: 연구소 전등과 금고 보상 에셋 갱신"
```

### Task 5: Branch review gate

**Files:**
- Review: Tasks 1–4 changes

**Interfaces:**
- Produces: stable object contract for interaction and round branches

- [ ] **Step 1: Static review**

Confirm no third-party asset changed, no scene changed, invalid JSON fails closed, boolean break is idempotent, and builder is rerunnable.

- [ ] **Step 2: Compile boundary**

Trigger compilation only in the exact dedicated worktree Editor. Expected: zero C# compile errors; tests remain `not_run` unless authorized.

- [ ] **Step 3: Commit material fixes only**

Stage only the exact files named in the material findings, then run:

```bash
git commit -m "fix: 연구소 오브젝트 리뷰 지적 반영"
```
