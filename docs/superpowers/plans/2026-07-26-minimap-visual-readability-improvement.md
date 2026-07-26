# Minimap Visual Readability Improvement Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 플레이어 중심 회전 미니맵을 유지하면서 확대율, 지도 단면도, 마커 아이콘과 단일 출구 배치를 제품 화면에서 식별 가능한 수준으로 개선한다.

**Architecture:** 기존 `MinimapProjection`과 월드 상태 원본은 유지한다. `MinimapMapBaker`가 단순화된 투명 단면도와 확대율 `3`을 생성하고, `GameScene`은 프로젝트 소유 마커 Sprite와 `origin/dev`의 단일 `RoundObjectives/EscapeZone`을 사용한다.

**Tech Stack:** Unity 6000.3.19f1, C#, uGUI, Unity Test Framework, VContainer, Fusion

---

## 실행 및 안전 경계

- 실행 루트: `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/minimap-system-improvement-plan`
- 브랜치: `codex/minimap-system-improvement-plan`
- 기준 설계: `docs/superpowers/specs/2026-07-26-minimap-visual-readability-improvement-design.md`
- 제품 파일은 구현 서브에이전트만 수정한다.
- Unity 씬은 MCP로만 수정한다. YAML 직접 편집은 금지한다.
- 현재 `GameScene.unity`에 다른 작업의 미커밋 변경이 존재하므로 Task 3은 해당 변경의 소유권이 해소되기 전까지 실행하지 않는다.
- 기존 dirty 파일과 다른 작업의 씬 변경은 stage, 삭제, 원복하지 않는다.
- 허용 검증:
  - 변경 스크립트 Unity 컴파일과 Console error
  - 명시된 대상 EditMode 및 PlayMode 테스트
  - 1920×1080 Game View 캡처
  - `git diff --check`
- 전체 스위트, 멀티프로세스 플레이, Player Build, 외부 CI는 실행하지 않는다.

## 파일 구조

- Modify: `Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs`
  - 기본 확대율과 단순 단면도 캡처 정책
- Modify: `Assets/_Game/Tests/EditMode/MinimapMapBakerExclusionTests.cs`
  - 캡처 제외 및 단순화 계약
- Modify: `Assets/_Game/Tests/EditMode/MinimapBakeOutputTransactionTests.cs`
  - 확대율 `3`과 실패 원복 계약
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`
  - 확대율, Sprite 연결, 단일 EscapeZone 계약
- Regenerate: `Assets/_Game/Art_2D/Minimap/GameSceneMinimap.png`
  - 단순 투명 단면도
- Modify: `Assets/_Game/Data/Minimap/GameSceneMinimapDefinition.asset`
  - 기본 확대율 `3`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapLocalPlayer.png`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapLocalPlayer.png.meta`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapRemotePlayer.png`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapRemotePlayer.png.meta`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapExit.png`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapExit.png.meta`
- Modify through Unity MCP: `Assets/_Game/Scenes/GameScene.unity`
  - 마커 Sprite 연결과 중복 엘리베이터 EscapeZone 제거

### Task 1: 확대율 및 베이크 계약

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/MinimapBakeOutputTransactionTests.cs`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`
- Modify: `Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs`

- [ ] **Step 1: 확대율 RED 계약 작성**

`MinimapBakeOutputTransactionTests`와 `GameSceneMinimapBake_HasValidImageAndDefinitionAssets`의 기대 확대율을 `3.0f`로 변경한다.

```csharp
Assert.That(definition.DefaultZoom, Is.EqualTo(3.0f).Within(0.001f));
```

- [ ] **Step 2: 대상 테스트 RED 확인**

Run:

```text
GW_Devpirot.Tests.MinimapBakeOutputTransactionTests
GW_Devpirot.Tests.FeatureAssetContractPlayModeTests.GameSceneMinimapBake_HasValidImageAndDefinitionAssets
```

Expected: 현재 확대율 `10` 때문에 실패.

- [ ] **Step 3: 베이커 확대율 최소 변경**

```csharp
private const float k_DefaultZoom = 3.0f;
```

- [ ] **Step 4: 확대율 대상 테스트 GREEN 확인**

Expected: 대상 테스트 PASS, Console compile error 0.

- [ ] **Step 5: 작업 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs \
  Assets/_Game/Tests/EditMode/MinimapBakeOutputTransactionTests.cs \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git diff --cached --check
git commit -m "미니맵 기본 확대율 조정"
```

### Task 2: 단순 단면도와 마커 자산

**Files:**
- Modify: `Assets/_Game/Scripts/99_Editor/MinimapMapBaker.cs`
- Modify: `Assets/_Game/Tests/EditMode/MinimapMapBakerExclusionTests.cs`
- Regenerate: `Assets/_Game/Art_2D/Minimap/GameSceneMinimap.png`
- Modify: `Assets/_Game/Data/Minimap/GameSceneMinimapDefinition.asset`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapLocalPlayer.png`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapRemotePlayer.png`
- Create: `Assets/_Game/Art_2D/Minimap/MinimapExit.png`
- Create: matching Unity `.meta` files

- [ ] **Step 1: 단순화 RED 계약 작성**

`MinimapMapBakerExclusionTests`에 베이커가 임시 캡처 복제본에 단색 재질 정책을 적용하고 원본 Renderer 재질을 변경하지 않는 계약을 추가한다. 테스트는 베이크 전후 원본 `sharedMaterials`가 동일하고 출력 PNG의 알파 사용 및 비투명 픽셀 존재를 검증한다.

- [ ] **Step 2: 대상 테스트 RED 확인**

Expected: 단색 캡처 정책이 없어 계약 실패.

- [ ] **Step 3: 임시 복제본 단순화 구현**

캡처 복제본에서 `MinimapBakeExclude` 하위 Renderer를 제거하고, 남은 Renderer에 미니맵 전용 임시 단색 재질을 적용한다. 바닥은 밝은 회색, 경계는 청록 계열 대비를 사용하며 임시 재질은 `finally`에서 파괴한다. 원본 씬의 활성 상태, 레이어, Renderer, Material은 수정하지 않는다.

- [ ] **Step 4: 지도와 아이콘 자산 생성**

Unity 베이커 메뉴로 `GameSceneMinimap.png`와 정의 에셋을 재생성한다. 32×32 RGBA 아이콘을 생성한다.

- 로컬: 위쪽을 향하는 노란 화살표
- 원격: 흰 원형
- 출구: 녹색 출구 문양

Unity가 생성한 실제 `.meta` GUID를 사용한다.

- [ ] **Step 5: 대상 테스트 GREEN과 출력 시각 확인**

Expected: 베이크 테스트 PASS, 출력 1024×1024 RGBA, 확대율 `3`, 완전 투명 이미지 아님.

- [ ] **Step 6: 작업 단위 커밋**

관련 베이커, 테스트, PNG, 정의 에셋, 아이콘과 `.meta`만 명시적으로 stage하고 커밋한다.

```bash
git commit -m "미니맵 단면도와 마커 자산 개선"
```

### Task 3: GameScene 단일 출구와 아이콘 배선

**Files:**
- Modify through Unity MCP: `Assets/_Game/Scenes/GameScene.unity`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

- [ ] **Step 1: 씬 dirty 소유권 게이트 확인**

```bash
git status --short -- Assets/_Game/Scenes/GameScene.unity
git diff -- Assets/_Game/Scenes/GameScene.unity
```

Expected: 다른 작업의 미커밋 씬 변경이 없거나, 해당 변경이 별도 커밋으로 정리되어 미니맵 변경만 분리 가능. 그렇지 않으면 중단하고 보고한다.

- [ ] **Step 2: Sprite 및 단일 출구 RED 계약 작성**

대상 PlayMode 계약에 다음을 추가한다.

```csharp
Assert.That(definition.DefaultZoom, Is.EqualTo(3.0f).Within(0.001f));
StringAssert.DoesNotContain("m_localPlayerMarker: {fileID: 0}", sceneYaml);
Assert.AreEqual(1, CountOccurrences(sceneYaml, escapeZoneScriptGuid));
```

추가로 LocalPlayerMarker, PlayerMarker_0~7, ExitMarker의 `Image.m_Sprite`가 0이 아닌지 직렬화 계약으로 확인한다.

- [ ] **Step 3: Unity MCP로 씬 수정**

- `RoundObjectives/EscapeZone`을 유지한다.
- 엘리베이터 하위의 중복 `EscapeZone`을 제거한다.
- LocalPlayerMarker에 화살표 Sprite를 연결한다.
- PlayerMarker_0~7에 원형 Sprite를 연결한다.
- ExitMarker에 녹색 출구 Sprite를 연결한다.
- 씬을 저장한다.

- [ ] **Step 4: 대상 PlayMode 계약 GREEN 확인**

Run:

```text
GW_Devpirot.Tests.FeatureAssetContractPlayModeTests.GameSceneMinimapBake_HasValidImageAndDefinitionAssets
GW_Devpirot.Tests.FeatureAssetContractPlayModeTests.GameSceneMinimap_HasPlayerCenteredRotatingWiring
GW_Devpirot.Tests.FeatureAssetContractPlayModeTests.GameSceneMinimap_HasSingleEscapeZoneAndWorldStateSourceRegistration
```

Expected: 3개 PASS, Console compile error 0.

- [ ] **Step 5: 씬 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git diff --cached --check
git commit -m "미니맵 출구와 마커 배치 정리"
```

### Task 4: 최종 타깃 검증과 화면 확인

**Files:**
- Verify only

- [ ] **Step 1: Unity 인스턴스 재확인**

`mcpforunity://custom-tools` → `instances` → exact `Name@hash` 고정 → `project/info` → `editor/state`에서 worktree exact match와 `ready_for_tools=true`를 확인한다.

- [ ] **Step 2: 대상 EditMode 테스트**

```text
GW_Devpirot.Tests.MinimapBakeOutputTransactionTests
GW_Devpirot.Tests.MinimapMapBakerExclusionTests
GW_Devpirot.Tests.MinimapProjectionTests
GW_Devpirot.Tests.InGameHUDViewTests
```

- [ ] **Step 3: 대상 PlayMode 테스트**

Task 3의 세 계약을 실행하고 실제 실행 수와 실패 수를 기록한다.

- [ ] **Step 4: Game View 시각 검증**

1920×1080에서 다음을 캡처한다.

- 일반 복도
- 벽과 방 경계
- 로컬 화살표와 원격 원형
- 탈출 단계의 녹색 출구

확인 기준: 게임 월드와 지도 구조가 혼동되지 않고, 주변 통행 구조가 식별되며, 지도와 마커가 같은 방향으로 회전한다.

- [ ] **Step 5: Git 범위 검증**

```bash
git diff --check
git status --short
git diff --name-only 7f5f2cf8..HEAD
```

허용 파일 외 변경과 기존 dirty 파일을 명확히 분리해 보고한다.
