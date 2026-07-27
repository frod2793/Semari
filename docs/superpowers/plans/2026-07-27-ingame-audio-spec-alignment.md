# Ingame Audio Spec Alignment Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Confluence 첨부 음원과 인게임/메인 재생 조건을 프로젝트 오디오 서비스와 설정 볼륨에 연결한다.

**Architecture:** `GameAudioCatalog`는 직렬화된 클립 데이터만 보유하고 `GameAudioService`는 의미 기반 재생 API와 볼륨 계산을 담당한다. 게임플레이 호출부는 성공 이벤트만 서비스에 전달한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Unity AudioSource, ScriptableObject, VContainer, NUnit

## Global Constraints

- Branch: `codex/ingame-audio-spec-alignment`
- Codex task: `ingame_audio_alignment`
- Base includes docs, object, and interaction branches.
- Only use verified Confluence attachments; never synthesize replacements.
- Stage BGM remains an empty catalog slot because the source says `가챠 돌리는 중`.
- Do not modify `Assets/_Game/Scenes/GameScene.unity`.
- Do not add the excluded 22-emoji expansion.
- Audio listening, runtime tests, build, and external CI require explicit current authorization.

---

### Task 1: 첨부 음원 반입과 catalog

**Files:**
- Create: `Assets/_Game/Audio/SFX/걷기.wav`
- Create: `Assets/_Game/Audio/SFX/아이템 잡기.wav`
- Create: `Assets/_Game/Audio/SFX/아이템 가방에 넣기.wav`
- Create: `Assets/_Game/Audio/SFX/이모지 카드 부착 1.wav`
- Create: `Assets/_Game/Audio/SFX/이모지 카드 부착 2.wav`
- Create: `Assets/_Game/Audio/SFX/이모지 카드 부착 3.wav`
- Create: `Assets/_Game/Audio/BGM/Main Theme.wav`
- Create: `Assets/_Game/Scripts/00_Systems/Audio/GameAudioCatalog.cs`
- Create: `Assets/_Game/Data/Audio/GameAudioCatalog.asset`
- Create: matching Unity `.meta` files through Editor import
- Create: `Assets/_Game/Tests/EditMode/Audio/GameAudioCatalogTests.cs`

**Interfaces:**
- Produces: `AudioClip Footstep`, `Pickup`, `BagStore`, `IReadOnlyList<AudioClip> EmojiAttach`, `MainTheme`, nullable `StageBgm`

- [ ] **Step 1: Resolve and checksum each attachment**

Download/export only the six named Confluence attachment groups in the current request. Record source page, filename, byte count, and SHA-256 in the commit message or handoff.

- [ ] **Step 2: Import through the dedicated Unity Editor**

Expected: each clip imports as `AudioClip`; preserve original sample content. Do not normalize or transcode unless the source cannot import.

- [ ] **Step 3: Add catalog contract test**

Assert required fields are non-null, emoji attachment list has exactly three distinct clips, MainTheme is assigned, and StageBgm is null.

- [ ] **Step 4: Create and populate catalog**

Use Editor serialization; do not edit `.asset` YAML directly.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Audio Assets/_Game/Scripts/00_Systems/Audio/GameAudioCatalog.cs* Assets/_Game/Data/Audio Assets/_Game/Tests/EditMode/Audio/GameAudioCatalogTests.cs*
git commit -m "feat: Confluence 인게임 음원과 카탈로그 추가"
```

### Task 2: 오디오 서비스와 설정 볼륨

**Files:**
- Create: `Assets/_Game/Scripts/00_Systems/Audio/IGameAudioService.cs`
- Create: `Assets/_Game/Scripts/00_Systems/Audio/GameAudioService.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/GameSettingsDTO.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
- Modify: `Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs`
- Create: `Assets/_Game/Tests/EditMode/Audio/GameAudioServiceTests.cs`

**Interfaces:**
- Produces: `PlayFootstep(Vector3)`, `PlayPickup(Vector3)`, `PlayBagStore(Vector3)`, `PlayEmojiAttach(Vector3)`, `PlayMainTheme()`, `StopMainTheme()`, `ApplySettings(AudioSettingsDTO)`
- Consumes: catalog and owned BGM/SFX `AudioSource`

- [ ] **Step 1: Add failing volume and selection tests**

Assert effective BGM=`MasterVolume*BGMVolume`, SFX=`MasterVolume*SFXVolume`, emoji index stays within 0–2, missing StageBgm is a no-op, and repeated MainTheme start reuses one source.

- [ ] **Step 2: Run focused tests**

Expected: FAIL because service types do not exist.

- [ ] **Step 3: Implement service and DI registration**

Clamp settings to 0–1, update active BGM immediately, use one owned looping source, and pair settings subscriptions with `Dispose`.

- [ ] **Step 4: Run focused tests**

Expected: PASS for volume, loop idempotency, random selection, and null slot.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/00_Systems/Audio Assets/_Game/Scripts/00_Systems/GameSettingsDTO.cs Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs Assets/_Game/Tests/EditMode/Audio
git commit -m "feat: 게임 오디오 서비스와 볼륨 설정 연결"
```

### Task 3: 게임플레이 SFX 이벤트 연결

**Files:**
- Modify: `Assets/_Game/Scripts/03_Player/SimpleNetworkPlayerController.cs`
- Modify: `Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs`
- Modify: `Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs`
- Create: `Assets/_Game/Tests/EditMode/Audio/GameplayAudioTriggerTests.cs`

**Interfaces:**
- Consumes: successful local presentation events for step, grab, bag commit, attach transition
- Produces: exactly one corresponding `IGameAudioService` call per event

- [ ] **Step 1: Add failing trigger tests**

Assert airborne footstep is ignored, grounded step plays once, failed grab/storage are silent, successful grab/storage play once, and replicated emoji attach transition does not double-play.

- [ ] **Step 2: Run focused tests**

Expected: FAIL before event adapters exist.

- [ ] **Step 3: Wire semantic success events**

Invoke audio after authoritative success is observed locally. Do not play from raw button input. Use animation footstep callbacks and actual emoji collision attachment.

- [ ] **Step 4: Run focused tests**

Expected: PASS for success-only and one-shot behavior.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Game/Scripts/03_Player/SimpleNetworkPlayerController.cs Assets/_Game/Scripts/03_Player/PlayerInteractionController.cs Assets/_Game/Scripts/05_Projectiles/EmojiProjectile.cs Assets/_Game/Tests/EditMode/Audio/GameplayAudioTriggerTests.cs
git commit -m "feat: 인게임 행동 SFX 이벤트 연결"
```

### Task 4: Main/OutGame BGM 수명 연결

**Files:**
- Modify: `Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs`
- Modify: `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
- Create: `Assets/_Game/Tests/EditMode/Audio/MainThemeLifetimeTests.cs`

**Interfaces:**
- Consumes: current scene role Title/OutGame/Game
- Produces: MainTheme active exactly in Title and OutGame; StageBgm no-op while empty

- [ ] **Step 1: Add scene-role transition tests**

Cover Title→OutGame continuation without duplicate restart, OutGame→Game stop, Game→Title start, and empty StageBgm no-op.

- [ ] **Step 2: Implement lifecycle routing**

Use the existing scene transition abstraction, not direct `SceneManager` polling in Update.

- [ ] **Step 3: Compile and scope-check**

Expected: zero compile errors; `git diff --exit-code -- Assets/_Game/Scenes/GameScene.unity` exits 0.

- [ ] **Step 4: Commit**

```bash
git add Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs Assets/_Game/Scripts/02_Network/NetworkManager.cs Assets/_Game/Tests/EditMode/Audio/MainThemeLifetimeTests.cs
git commit -m "feat: 메인 테마 씬 수명 연결"
```

### Task 5: Branch review gate

**Files:**
- Review: Tasks 1–4

**Interfaces:**
- Produces: integration-ready audio branch

- [ ] **Step 1: Static review**

Confirm attachment provenance, no duplicate AudioSource, no raw-input SFX, paired subscriptions, StageBgm null behavior, and no scene diff.

- [ ] **Step 2: Record verification boundary**

Compile is required for code. Listening, visual/runtime validation, tests, build, and external CI are `not_run` unless explicitly authorized.

- [ ] **Step 3: Commit material fixes only**

Stage only the exact files named in the material findings, then run:

```bash
git commit -m "fix: 오디오 정적 리뷰 지적 반영"
```
