# Minimap World State Source Repair Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 인게임 미니맵의 플레이어와 탈출 마커가 상태용 `NetworkPlayerInfo` 오브젝트나 고정 UI 좌표 대신 실제 Fusion PlayerObject와 `EscapeZone` 월드 위치를 따라가게 한다.

**Architecture:** `FusionMinimapWorldStateSource`가 Fusion 및 씬 오브젝트 조회를 전담하고, `InGameHUDViewModel`은 `IMinimapWorldStateSource`의 순수 값 버퍼만 소비한다. `InGameHUDView`는 기존 `MinimapProjection` 하나로 플레이어, 이모지 및 탈출구를 같은 로컬 플레이어 중심 좌표계에 투영한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Fusion, VContainer, uGUI/TMP, NUnit, Unity Test Framework

---

## 승인 및 실행 경계

- 실행 루트: `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/minimap-system-improvement-plan`
- 브랜치: `codex/minimap-system-improvement-plan`
- 기준 설계: `docs/superpowers/specs/2026-07-26-minimap-world-state-source-repair-design.md`
- 구현 전 필수 게이트:
  1. `ProjectSettings/ProjectVersion.txt`의 `6000.3.19f1` 확인
  2. 해당 물리 worktree 경로 전용 Unity Editor 실행
  3. `mcpforunity://custom-tools`
  4. `mcpforunity://instances`
  5. exact `projectRoot`의 `Name@hash`를 `set_active_instance`로 고정
  6. `project/info`, `editor/state`, `ready_for_tools=true` 확인
- 포트는 충돌 증거가 있을 때만 변경하며 정상 endpoint에서는 `not_changed`로 기록한다.
- 제품 파일 수정은 구현 서브 에이전트만 수행한다. 메인 에이전트는 전달 패킷 구성과 독립 정적 리뷰를 담당한다.
- 이 계획 승인 시 허용할 검증:
  - 변경 스크립트 Unity 컴파일 및 Console error 확인
  - 아래 명시된 대상 EditMode 테스트
  - 아래 명시된 대상 PlayMode 테스트
  - `git diff --check`
- 하네스 전체 검사, 전체 테스트 스위트, 실제 2프로세스 멀티플레이, 시각 검수, Player Build 및 외부 CI는 `not_run`이다.

## 파일 구조

- 생성 `Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs`
  - 엔진 객체를 노출하지 않는 플레이어 상태 값과 미니맵 원본 조회 인터페이스
- 생성 `Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs.meta`
- 생성 `Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs`
  - `NetworkPlayerInfo.InputAuthority → Runner.GetPlayerObject()` 변환과 `EscapeZone` 위치 조회
- 생성 `Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs.meta`
- 수정 `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
  - `EscapeZone`과 미니맵 상태 원본 DI 등록
- 수정 `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`
  - 탈출 마커 월드 상태 DTO 추가
- 수정 `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
  - 실제 캐릭터 버퍼 소비와 탈출 마커 상태 전달
- 수정 `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
  - 탈출 마커를 기존 투영 정책으로 배치
- 생성 `Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs`
  - 프로덕션 어댑터의 금지 원본 및 실제 PlayerObject 조회 계약
- 생성 `Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs.meta`
- 수정 `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`
  - 가짜 원본 기반 ViewModel 버퍼·로컬 프레임·탈출구 전달 계약
- 수정 `Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs`
  - 탈출 마커 투영·숨김 계약
- 수정 `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`
  - `GameScene`의 단일 EscapeZone 및 DI 배선 계약

`Assets/_Game/Scenes/GameScene.unity`는 변경하지 않는다. 구현 중 씬 직렬화 변경이 불가피하다는 증거가 나오면 작업을 멈추고 계획을 갱신해 별도 승인을 받는다.

### Task 1: 미니맵 월드 상태 원본 계약

**Files:**
- Create: `Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs`
- Create: `Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs`
- Create: `Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs.meta`

- [ ] **Step 1: 계약 타입 RED 테스트 작성**

`MinimapWorldStateSourceTests.cs`에 다음 타입 및 값 보존 테스트를 작성한다.

```csharp
using GW_Devpirot.Minimap;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    public sealed class MinimapWorldStateSourceTests
    {
        [Test]
        public void PlayerState_PreservesActualCharacterPoseAndAuthority()
        {
            var state = new MinimapWorldPlayerState(
                12.5f,
                -8.25f,
                135.0f,
                true,
                true);

            Assert.AreEqual(12.5f, state.WorldX);
            Assert.AreEqual(-8.25f, state.WorldZ);
            Assert.AreEqual(135.0f, state.HeadingDegrees);
            Assert.IsTrue(state.IsLocalPlayer);
            Assert.IsTrue(state.IsActive);
        }

        [Test]
        public void SourceContract_UsesCallerOwnedBufferAndExitWorldCoordinates()
        {
            Assert.IsNotNull(typeof(IMinimapWorldStateSource).GetMethod(
                nameof(IMinimapWorldStateSource.CapturePlayers)));
            Assert.IsNotNull(typeof(IMinimapWorldStateSource).GetMethod(
                nameof(IMinimapWorldStateSource.TryGetExitWorldPosition)));
        }
    }
}
```

- [ ] **Step 2: 테스트를 실행해 RED 확인**

Unity Test Runner에서 다음 fixture만 실행한다.

```text
GW_Devpirot.Tests.MinimapWorldStateSourceTests
```

Expected: `IMinimapWorldStateSource`와 `MinimapWorldPlayerState`가 없어 컴파일 실패.

- [ ] **Step 3: 순수 값과 인터페이스 최소 구현**

`IMinimapWorldStateSource.cs`를 다음 계약으로 생성한다.

```csharp
namespace GW_Devpirot.Minimap
{
    public readonly struct MinimapWorldPlayerState
    {
        public float WorldX { get; }
        public float WorldZ { get; }
        public float HeadingDegrees { get; }
        public bool IsLocalPlayer { get; }
        public bool IsActive { get; }

        public MinimapWorldPlayerState(
            float worldX,
            float worldZ,
            float headingDegrees,
            bool isLocalPlayer,
            bool isActive)
        {
            WorldX = worldX;
            WorldZ = worldZ;
            HeadingDegrees = headingDegrees;
            IsLocalPlayer = isLocalPlayer;
            IsActive = isActive;
        }
    }

    public interface IMinimapWorldStateSource
    {
        int CapturePlayers(
            MinimapWorldPlayerState[] destination,
            out MinimapWorldPlayerState localPlayer);
        bool TryGetExitWorldPosition(out float worldX, out float worldZ);
    }
}
```

Unity가 생성한 실제 `.meta` GUID를 사용한다. GUID를 수동 복사하거나 재사용하지 않는다.

- [ ] **Step 4: 대상 테스트 GREEN 확인**

Expected: `MinimapWorldStateSourceTests` 2개 PASS, Console compile error 0.

- [ ] **Step 5: 작업 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs \
  Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs.meta \
  Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs \
  Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs.meta
git diff --cached --check
git commit -m "미니맵 월드 상태 원본 계약 추가"
```

### Task 2: Fusion 실제 PlayerObject 어댑터

**Files:**
- Create: `Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs`
- Create: `Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs.meta`
- Modify: `Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs`

- [ ] **Step 1: 잘못된 Transform 사용을 차단하는 RED 계약 작성**

테스트에 소스 계약 검사를 추가한다. `FusionMinimapWorldStateSource.cs`가 존재한 뒤 `NetworkPlayerInfo` Transform을 좌표 원본으로 사용하는 회귀를 차단한다.

```csharp
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
#endif

[Test]
public void FusionSource_ResolvesRunnerPlayerObjectInsteadOfPlayerInfoTransform()
{
#if UNITY_EDITOR
    const string sourcePath =
        "Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs";
    string source = File.ReadAllText(sourcePath);

    StringAssert.Contains("GetPlayerObject", source);
    StringAssert.DoesNotContain("playerInfo.transform.position", source);
    StringAssert.DoesNotContain("playerInfo.transform.eulerAngles", source);
#else
    Assert.Fail("이 계약은 Unity Editor에서 실행해야 합니다.");
#endif
}
```

이 테스트는 런타임 동작 테스트를 대체하지 않으며, 현재 결함 표현식의 재도입만 차단한다.

- [ ] **Step 2: 대상 테스트 RED 확인**

Expected: 구현 파일이 없어 `FileNotFoundException` 또는 계약 실패.

- [ ] **Step 3: 프로덕션 어댑터 구현**

`FusionMinimapWorldStateSource.cs`를 다음 책임으로 구현한다.

```csharp
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Props;
using UnityEngine;

namespace GW_Devpirot.Minimap
{
    public sealed class FusionMinimapWorldStateSource : IMinimapWorldStateSource
    {
        private readonly NetworkManager m_networkManager;
        private readonly EscapeZone m_escapeZone;

        public FusionMinimapWorldStateSource(
            NetworkManager networkManager,
            EscapeZone escapeZone)
        {
            m_networkManager = networkManager;
            m_escapeZone = escapeZone;
        }

        public int CapturePlayers(
            MinimapWorldPlayerState[] destination,
            out MinimapWorldPlayerState localPlayer)
        {
            localPlayer = default;
            if (destination == null || destination.Length == 0)
            {
                return 0;
            }

            NetworkRunner runner = m_networkManager != null
                ? m_networkManager.Runner
                : null;
            if (runner == null || !runner.IsRunning)
            {
                return 0;
            }

            int count = 0;
            for (int index = 0;
                 index < NetworkPlayerInfo.SpawnedInstances.Count;
                 index++)
            {
                NetworkPlayerInfo playerInfo =
                    NetworkPlayerInfo.SpawnedInstances[index];
                if (playerInfo == null || playerInfo.Object == null)
                {
                    continue;
                }

                PlayerRef player = playerInfo.Object.InputAuthority;
                NetworkObject playerObject = runner.GetPlayerObject(player);
                if (playerObject == null || !playerObject.IsValid)
                {
                    continue;
                }

                Transform characterTransform = playerObject.transform;
                bool isLocalPlayer = player == runner.LocalPlayer;
                Vector3 position = characterTransform.position;
                var state = new MinimapWorldPlayerState(
                    position.x,
                    position.z,
                    characterTransform.eulerAngles.y,
                    isLocalPlayer,
                    true);
                if (isLocalPlayer)
                {
                    localPlayer = state;
                }

                if (count < destination.Length)
                {
                    destination[count] = state;
                    count++;
                }
            }

            return count;
        }

        public bool TryGetExitWorldPosition(
            out float worldX,
            out float worldZ)
        {
            worldX = 0.0f;
            worldZ = 0.0f;
            if (m_escapeZone == null)
            {
                return false;
            }

            Vector3 position = m_escapeZone.transform.position;
            worldX = position.x;
            worldZ = position.z;
            return IsFinite(worldX) && IsFinite(worldZ);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
```

코드 작성 중 실제 Fusion API에서 `NetworkObject.IsValid` 접근이 현재 버전과 다르면 프로젝트의 기존 사용례를 우선하고 Unity reflection/docs로 확인한다. `GetPlayerObject(PlayerRef)` 경계는 변경하지 않는다.

- [ ] **Step 4: 컴파일과 대상 테스트 GREEN 확인**

Expected: Unity Console compile error 0, `MinimapWorldStateSourceTests` 3개 PASS.

- [ ] **Step 5: 작업 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs \
  Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs.meta \
  Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs
git diff --cached --check
git commit -m "미니맵 실제 캐릭터 상태 원본 추가"
```

### Task 3: VContainer 조립과 씬 계약

**Files:**
- Modify: `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

- [ ] **Step 1: DI 및 단일 EscapeZone RED 계약 작성**

`FeatureAssetContractPlayModeTests`에 다음 검사를 추가한다.

```csharp
[Test]
public void GameSceneMinimap_HasSingleEscapeZoneAndWorldStateSourceRegistration()
{
#if UNITY_EDITOR
    const string scenePath = "Assets/_Game/Scenes/GameScene.unity";
    Scene scene = EditorSceneManager.OpenScene(
        scenePath,
        OpenSceneMode.Single);
    EscapeZone[] exits = scene.GetRootGameObjects()
        .SelectMany(root =>
            root.GetComponentsInChildren<EscapeZone>(true))
        .ToArray();
    Assert.That(exits, Has.Length.EqualTo(1));

    const string scopePath =
        "Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs";
    string scopeSource = File.ReadAllText(scopePath);
    StringAssert.Contains(
        "RegisterComponentInHierarchy<EscapeZone>()",
        scopeSource);
    StringAssert.Contains(
        "FusionMinimapWorldStateSource",
        scopeSource);
    StringAssert.Contains(
        "IMinimapWorldStateSource",
        scopeSource);
#else
    Assert.Fail("이 계약은 Unity Editor에서 실행해야 합니다.");
#endif
}
```

기존 fixture의 `System.Linq`, `System.IO`, `UnityEditor.SceneManagement`, `GW_Devpirot.Props` using을 재사용하고 중복 using은 추가하지 않는다.

- [ ] **Step 2: 대상 테스트 RED 확인**

Expected: EscapeZone 단일성은 PASS, DI 등록 문자열은 FAIL.

- [ ] **Step 3: GameLifetimeScope 등록 추가**

`Configure`의 씬 컴포넌트와 UI 로직 등록 구간에 다음을 추가한다.

```csharp
builder.RegisterComponentInHierarchy<EscapeZone>().AsSelf();
builder.Register<FusionMinimapWorldStateSource>(Lifetime.Scoped)
    .As<IMinimapWorldStateSource>();
```

`using GW_Devpirot.Minimap;`을 추가한다. 기존 `GW_Devpirot.Props` using을 재사용한다. 씬을 검색하거나 직렬화 필드를 추가하지 않는다.

- [ ] **Step 4: 컴파일과 대상 계약 GREEN 확인**

Expected: Unity Console compile error 0, 새 자산 계약 PASS.

- [ ] **Step 5: 작업 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git diff --cached --check
git commit -m "미니맵 월드 상태 원본 조립"
```

### Task 4: ViewModel 실제 상태 전달

**Files:**
- Modify: `Assets/_Game/Scripts/Data/InGameHUDDTO.cs`
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs`
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs`

- [ ] **Step 1: 가짜 상태 원본과 RED 테스트 작성**

`InGameHUDLogicTests` 내부에 다음 가짜를 둔다.

```csharp
private sealed class FakeMinimapWorldStateSource
    : IMinimapWorldStateSource
{
    public MinimapWorldPlayerState[] Players =
        System.Array.Empty<MinimapWorldPlayerState>();
    public bool HasExit;
    public float ExitX;
    public float ExitZ;

    public int CapturePlayers(
        MinimapWorldPlayerState[] destination,
        out MinimapWorldPlayerState localPlayer)
    {
        localPlayer = default;
        int count = Mathf.Min(Players.Length, destination.Length);
        System.Array.Copy(Players, destination, count);
        for (int index = 0; index < Players.Length; index++)
        {
            if (Players[index].IsLocalPlayer)
            {
                localPlayer = Players[index];
                break;
            }
        }

        return count;
    }

    public bool TryGetExitWorldPosition(
        out float worldX,
        out float worldZ)
    {
        worldX = ExitX;
        worldZ = ExitZ;
        return HasExit;
    }
}
```

ViewModel 내부 변환 메서드를 직접 검증할 수 있도록 `UpdateMinimap`은 private 상태를 유지하되 reflection으로 호출한다. 다음 계약을 추가한다.

```csharp
[Test]
public void MinimapUpdate_UsesActualCharacterStatesAndExitWorldPosition()
{
    var source = new FakeMinimapWorldStateSource
    {
        Players = new[]
        {
            new MinimapWorldPlayerState(
                14.0f, -9.0f, 90.0f, true, true),
            new MinimapWorldPlayerState(
                -3.0f, 6.0f, 180.0f, false, true)
        },
        HasExit = true,
        ExitX = 22.0f,
        ExitZ = -11.0f
    };

    MinimapMarkerDTO[] received = null;
    int receivedCount = -1;
    MinimapFrameDTO frame = default;
    MinimapExitMarkerDTO exit = default;
    InGameHUDViewModel viewModel = CreateViewModel(source);
    viewModel.OnMinimapFrameChanged +=
        (markers, count, receivedFrame) =>
        {
            received = markers;
            receivedCount = count;
            frame = receivedFrame;
        };
    viewModel.OnExitMarkerChanged += value => exit = value;

    InvokePrivate(viewModel, "UpdateMinimap");

    Assert.AreEqual(2, receivedCount);
    Assert.AreEqual(14.0f, received[0].WorldX);
    Assert.AreEqual(-9.0f, received[0].WorldZ);
    Assert.IsTrue(frame.HasLocalPlayer);
    Assert.AreEqual(90.0f, frame.LocalHeadingDegrees);
    Assert.IsTrue(exit.HasWorldPosition);
    Assert.AreEqual(22.0f, exit.WorldX);
    Assert.AreEqual(-11.0f, exit.WorldZ);
}
```

로컬 상태가 버퍼 한도 뒤에 있어도 프레임이 유지되는 계약을 추가한다.

```csharp
[Test]
public void MinimapUpdate_LocalPlayerBeyondMarkerCapacity_StillUpdatesFrame()
{
    var players = new MinimapWorldPlayerState[9];
    for (int index = 0; index < 8; index++)
    {
        players[index] = new MinimapWorldPlayerState(
            index,
            index,
            0.0f,
            false,
            true);
    }

    players[8] = new MinimapWorldPlayerState(
        33.0f,
        -17.0f,
        270.0f,
        true,
        true);
    var source = new FakeMinimapWorldStateSource
    {
        Players = players
    };
    InGameHUDViewModel viewModel = CreateViewModel(source);
    MinimapFrameDTO frame = default;
    viewModel.OnMinimapFrameChanged +=
        (_, _, receivedFrame) => frame = receivedFrame;

    InvokePrivate(viewModel, "UpdateMinimap");

    Assert.IsTrue(frame.HasLocalPlayer);
    Assert.AreEqual(33.0f, frame.LocalWorldX);
    Assert.AreEqual(-17.0f, frame.LocalWorldZ);
    Assert.AreEqual(270.0f, frame.LocalHeadingDegrees);
}
```

기존 테스트 생성 헬퍼가 ViewModel 생성자를 직접 사용한다면 새 인터페이스 인자를 추가한다. 테스트가 reflection helper를 이미 제공하면 그 helper 이름을 유지한다.

- [ ] **Step 2: 대상 테스트 RED 확인**

Expected: 생성자 인자, `MinimapExitMarkerDTO`, `OnExitMarkerChanged`가 없어 컴파일 실패.

- [ ] **Step 3: 탈출 마커 DTO 추가**

`InGameHUDDTO.cs`에 추가한다.

```csharp
public struct MinimapExitMarkerDTO
{
    public bool IsVisible;
    public bool HasWorldPosition;
    public float WorldX;
    public float WorldZ;
}
```

- [ ] **Step 4: ViewModel의 원본과 이벤트 변경**

`InGameHUDViewModel`에 다음을 반영한다.

```csharp
private readonly IMinimapWorldStateSource m_minimapWorldStateSource;
private readonly MinimapWorldPlayerState[] m_worldPlayerBuffer =
    new MinimapWorldPlayerState[k_MaxMinimapMarkers];

public event Action<MinimapExitMarkerDTO> OnExitMarkerChanged;
```

생성자 마지막 인자로 `IMinimapWorldStateSource minimapWorldStateSource`를 받고 필드에 저장한다. 기존 `OnExitMarkerVisibilityChanged`는 제거하고 구독 지점을 새 이벤트로 전환한다.

`UpdateObjectivePhase`는 `IsVisible` 상태를 캐시하고 `UpdateMinimap`이 좌표와 결합해 발행할 수 있게 한다.

```csharp
private bool m_isExitMarkerVisible;

private void UpdateObjectivePhase()
{
    if (m_gameManager == null ||
        m_gameManager.Object == null ||
        !m_gameManager.Object.IsValid)
    {
        return;
    }

    RoundObjectivePhase phase = m_gameManager.ObjectivePhase;
    if (m_lastObjectivePhase == phase)
    {
        return;
    }

    m_lastObjectivePhase = phase;
    m_isExitMarkerVisible =
        RoundClueFormatter.ShouldShowExitMarker(phase);
    m_lastClockMinutes = -1;
}
```

`UpdateMinimap`은 다음 순서로 교체한다.

```csharp
private void UpdateMinimap()
{
    MinimapWorldPlayerState localPlayer = default;
    int capturedCount = m_minimapWorldStateSource != null
        ? m_minimapWorldStateSource.CapturePlayers(
            m_worldPlayerBuffer,
            out localPlayer)
        : 0;
    int markerCount = Mathf.Clamp(
        capturedCount,
        0,
        k_MaxMinimapMarkers);
    MinimapFrameDTO frame = default;

    for (int index = 0; index < markerCount; index++)
    {
        MinimapWorldPlayerState player =
            m_worldPlayerBuffer[index];
        m_markerBuffer[index] = new MinimapMarkerDTO
        {
            WorldX = player.WorldX,
            WorldZ = player.WorldZ,
            IsLocalPlayer = player.IsLocalPlayer,
            IsActive = player.IsActive
        };
    }

    if (localPlayer.IsLocalPlayer && localPlayer.IsActive)
    {
        frame.LocalWorldX = localPlayer.WorldX;
        frame.LocalWorldZ = localPlayer.WorldZ;
        frame.LocalHeadingDegrees = localPlayer.HeadingDegrees;
        frame.HasLocalPlayer = true;
    }

    OnMinimapFrameChanged?.Invoke(
        m_markerBuffer,
        markerCount,
        frame);

    bool hasExit = m_minimapWorldStateSource != null
        && m_minimapWorldStateSource.TryGetExitWorldPosition(
            out float exitX,
            out float exitZ);
    OnExitMarkerChanged?.Invoke(new MinimapExitMarkerDTO
    {
        IsVisible = m_isExitMarkerVisible,
        HasWorldPosition = hasExit,
        WorldX = exitX,
        WorldZ = exitZ
    });
}
```

C# definite-assignment 오류가 발생하지 않도록 `exitX`와 `exitZ`를 호출 전 `0.0f`로 선언하고 `TryGetExitWorldPosition`에 전달하는 형태로 작성한다.

- [ ] **Step 5: 컴파일과 ViewModel 테스트 GREEN 확인**

Expected: Unity Console compile error 0, 기존 `InGameHUDLogicTests`와 새 계약 PASS.

- [ ] **Step 6: 작업 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/Data/InGameHUDDTO.cs \
  Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs \
  Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs
git diff --cached --check
git commit -m "미니맵 실제 월드 상태 전달"
```

### Task 5: 탈출 마커 실제 위치 투영

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs`
- Modify: `Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs`

- [ ] **Step 1: 탈출 마커 RED 테스트 작성**

테스트 Setup에서 `m_exitMarker`에 사용할 `RectTransform`을 만들고 View에 연결한다.

```csharp
private RectTransform m_exitMarker;

m_exitMarker = CreateRect(
    "Exit",
    m_viewport,
    new Vector2(18.0f, 18.0f));
SetField(m_view, "m_exitMarker", m_exitMarker.gameObject);
```

다음 테스트를 추가한다.

```csharp
[Test]
public void ExitMarker_ProjectsWorldPositionUsingLastLocalFrame()
{
    Invoke(
        "HandleMinimapFrameChanged",
        System.Array.Empty<MinimapMarkerDTO>(),
        0,
        new MinimapFrameDTO
        {
            HasLocalPlayer = true,
            LocalWorldX = 10.0f,
            LocalWorldZ = 0.0f,
            LocalHeadingDegrees = 90.0f
        });

    Invoke(
        "HandleExitMarkerChanged",
        new MinimapExitMarkerDTO
        {
            IsVisible = true,
            HasWorldPosition = true,
            WorldX = 10.0f,
            WorldZ = 25.0f
        });

    Assert.IsTrue(m_exitMarker.gameObject.activeSelf);
    Assert.That(
        m_exitMarker.anchoredPosition.x,
        Is.EqualTo(-50.0f).Within(0.01f));
    Assert.That(
        m_exitMarker.anchoredPosition.y,
        Is.EqualTo(0.0f).Within(0.01f));
}

[Test]
public void ExitMarker_MissingLocalFrameOrWorldPosition_StaysHidden()
{
    Invoke(
        "HandleExitMarkerChanged",
        new MinimapExitMarkerDTO
        {
            IsVisible = true,
            HasWorldPosition = false
        });

    Assert.IsFalse(m_exitMarker.gameObject.activeSelf);
}
```

예상 X 좌표 `-50`은 기존 정책 공식에 따른다. 상대 위치 `(0, 25)`, 로컬 Yaw `90`, 월드 크기 `(100, 100)`, 뷰포트 `(200, 200)`, 확대 `1`에서 양의 2D 회전 결과가 `(-25, 0)`이고 화면 좌표가 `(-50, 0)`이다. 구현은 별도 공식을 추가하지 않고 기존 `MinimapProjection.Project`를 호출한다.

- [ ] **Step 2: 대상 테스트 RED 확인**

Expected: `HandleExitMarkerChanged`가 없어 reflection assertion FAIL.

- [ ] **Step 3: View 이벤트 바인딩 교체**

`BindEvents`와 `UnbindEvents`에서 다음처럼 교체한다.

```csharp
m_viewModel.OnExitMarkerChanged += HandleExitMarkerChanged;
```

```csharp
m_viewModel.OnExitMarkerChanged -= HandleExitMarkerChanged;
```

기존 `HandleExitMarkerVisibilityChanged`를 삭제한다.

- [ ] **Step 4: 탈출 마커 상태와 투영 구현**

필드를 추가한다.

```csharp
private MinimapExitMarkerDTO m_lastExitMarker;
```

이벤트 처리와 공통 갱신 메서드를 추가한다.

```csharp
private void HandleExitMarkerChanged(
    MinimapExitMarkerDTO marker)
{
    m_lastExitMarker = marker;
    UpdateExitMarker();
}

private void UpdateExitMarker()
{
    if (m_exitMarker == null)
    {
        return;
    }

    if (!m_lastExitMarker.IsVisible
        || !m_lastExitMarker.HasWorldPosition
        || !m_hasMinimapFrame
        || m_minimapDefinition == null
        || !m_minimapDefinition.IsValid
        || m_minimapViewport == null)
    {
        m_exitMarker.SetActive(false);
        return;
    }

    MinimapProjectionResult projection =
        MinimapProjection.Project(
            new Vector2(
                m_lastExitMarker.WorldX,
                m_lastExitMarker.WorldZ),
            new Vector2(
                m_lastMinimapFrame.LocalWorldX,
                m_lastMinimapFrame.LocalWorldZ),
            m_lastMinimapFrame.LocalHeadingDegrees,
            m_minimapDefinition.NorthRotation,
            m_minimapDefinition.WorldBounds,
            m_minimapDefinition.DefaultZoom,
            m_minimapViewport.rect.size);

    RectTransform markerRect =
        m_exitMarker.transform as RectTransform;
    if (markerRect == null)
    {
        m_exitMarker.SetActive(false);
        return;
    }

    markerRect.anchoredPosition = projection.AnchoredPosition;
    m_exitMarker.SetActive(projection.IsVisible);
}
```

`HandleMinimapFrameChanged`의 정상 프레임 마지막에서 `UpdateExitMarker()`를 호출해 플레이어 이동·회전 때 위치를 갱신한다. `HideMinimapMarkers()`에도 `m_exitMarker.SetActive(false)`를 추가한다.

- [ ] **Step 5: 컴파일과 View 테스트 GREEN 확인**

Expected: Unity Console compile error 0, 기존 및 신규 `InGameHUDViewTests` PASS.

- [ ] **Step 6: 작업 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs \
  Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs
git diff --cached --check
git commit -m "미니맵 탈출구 실제 위치 투영"
```

### Task 6: 대상 회귀 검증과 독립 리뷰

**Files:**
- Modify only when a defect is proven in Tasks 1-5 files.

- [ ] **Step 1: MCP identity 재확인**

구현 시작 때 고정한 worktree 전용 `Name@hash`, exact `projectRoot`, `ready_for_tools=true`를 다시 확인한다. 연결이 바뀌었으면 이후 결과를 증거로 사용하지 말고 전체 identity 게이트를 다시 수행한다.

- [ ] **Step 2: Unity 컴파일 및 Console 확인**

에디터 컴파일이 끝날 때까지 `editor/state.isCompiling=false`를 확인하고 다음 범위로 Console을 읽는다.

```text
types: error
include_stacktrace: true
```

Expected: 변경으로 발생한 compile error 0.

- [ ] **Step 3: 대상 EditMode 테스트 실행**

```text
GW_Devpirot.Tests.MinimapWorldStateSourceTests
GW_Devpirot.Tests.InGameHUDLogicTests
GW_Devpirot.Tests.InGameHUDViewTests
GW_Devpirot.Tests.MinimapProjectionTests
```

Expected: 대상 fixture 전체 PASS. 결과 XML 또는 Unity Test Runner 완료 상태를 보존한다.

- [ ] **Step 4: 대상 PlayMode 자산 계약 실행**

```text
GW_Devpirot.Tests.FeatureAssetContractPlayModeTests.GameSceneMinimap_HasSingleEscapeZoneAndWorldStateSourceRegistration
GW_Devpirot.Tests.FeatureAssetContractPlayModeTests.GameSceneMinimap_HasPlayerCenteredRotatingWiring
```

Expected: 두 계약 PASS.

- [ ] **Step 5: 변경 범위와 whitespace 확인**

```bash
git status --short
git diff --check
git diff --name-only e2ed334..HEAD
```

Expected: 설계·계획 문서와 이 계획의 정확한 미니맵 파일만 포함. `GameScene.unity`, 사용자 `.DS_Store`, `.slnx`, 서드파티 및 외부 자산 변경 0건.

- [ ] **Step 6: 메인 에이전트 독립 정적 리뷰**

다음을 코드와 테스트에서 직접 확인한다.

- `NetworkPlayerInfo.transform`이 좌표 원본으로 남지 않음
- `Runner.GetPlayerObject(PlayerRef)` 결과의 null/valid 검사
- 로컬 플레이어 판정이 `Runner.LocalPlayer` 기준
- `EscapeZone`이 씬 계층에서 한 번만 등록됨
- ViewModel이 Fusion 또는 `Transform`을 직접 소비하지 않음
- 탈출구가 기존 `MinimapProjection`만 사용
- 이벤트 구독/해제가 대칭
- `GameScene.unity`에 변경이 없음

중요 지적은 같은 구현 서브 에이전트가 수정하고 Step 2~5의 영향받는 검증을 다시 실행한다.

- [ ] **Step 7: 검증 수정이 있을 때만 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/00_Systems/IMinimapWorldStateSource.cs \
  Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs \
  Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs \
  Assets/_Game/Scripts/Data/InGameHUDDTO.cs \
  Assets/_Game/Scripts/06_UI/InGame/InGameHUDViewModel.cs \
  Assets/_Game/Scripts/06_UI/InGame/InGameHUDView.cs \
  Assets/_Game/Tests/EditMode/MinimapWorldStateSourceTests.cs \
  Assets/_Game/Tests/EditMode/InGameHUDLogicTests.cs \
  Assets/_Game/Tests/EditMode/InGameHUDViewTests.cs \
  Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git diff --cached --check
git commit -m "미니맵 월드 상태 원본 회귀 보완"
```

수정이 없으면 새 커밋을 만들지 않는다.

## 완료 보고 형식

구현 서브 에이전트는 다음을 보고한다.

```text
변경 파일:
- 정확한 경로

구현:
- 실제 PlayerObject 조회 경로
- EscapeZone 좌표 전달 경로
- 탈출 마커 투영 경로

Unity identity:
- execution root type
- physical project root
- Unity version
- endpoint/port change reason
- Name@hash
- ready_for_tools

검증:
- compile/Console
- 대상 EditMode 결과
- 대상 PlayMode 결과
- git diff --check

not_run:
- 하네스 전체 검사
- 전체 테스트
- 실제 2프로세스 멀티플레이
- 시각 검수
- Player Build
- 외부 CI

남은 위험:
- 실제 네트워크 지연 시 PlayerInfo와 PlayerObject 생성 순서
- 실제 2인 이상 화면에서의 마커 동기화
```
