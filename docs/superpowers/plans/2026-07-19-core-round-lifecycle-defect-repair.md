# 코어 라운드 수명주기 결함 수정 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 현재 타이머 기반 라운드가 모든 플레이어 준비 후 시작되고, 종료 시 가방을 한 번 정리한 뒤 같은 세션의 로비 대기 상태로 안정적으로 복귀하도록 수정한다.

**Architecture:** `NetworkSceneTransitionPolicy`와 `MissionDistributionReadiness`에 순수 판정을 분리하고, `NetworkManager`가 씬 전환 게이트의 획득·완료·실패 해제를 단독 소유한다. `GameManager`는 로비 전환 요청이 수락된 뒤에만 중복 방지 플래그를 확정하며, `MissionManager`는 활성 플레이어 전원의 네트워크 오브젝트와 핸들러가 준비된 뒤에만 미션을 생성한다.

**Tech Stack:** Unity 6000.3.19f1, C#, Fusion 2, VContainer, UniTask, NUnit, Unity Test Framework, macOS zsh

## Global Constraints

- 신규 개인 단서, 금고, 열쇠, 체포, 탈출 및 라운드 결과 enum은 추가하지 않는다.
- 기존 `GameState.Waiting/Playing/Ending`, 180초 라운드, 5초 Ending, 지갑 보존 정책을 유지한다.
- 서버 권위만 네트워크 상태를 변경한다.
- 기존 `LoadGameScene(int)` 호출 위치는 모두 컴파일되도록 반환값 추가만 허용하고 임의의 호환 API를 만들지 않는다.
- 로비 복귀 중에는 빠른 참가가 열리지 않도록 `RoomPhase.LoadingGame`을 유지하고, 로비 로드 완료 후 `Waiting`으로 전환한다.
- 로비 완료 상태는 `RoomPhase.Waiting`, `PlayerRoomState.ProfileReady`, `NetworkConnectionState.RoomWaiting`이다.
- 씬 전환 게이트는 정상 완료, 동기 실패, Runner 종료에서 반드시 해제한다.
- 미션은 활성 플레이어 전원의 유효한 PlayerObject와 `PlayerMissionHandler`가 준비된 뒤 정확히 한 번 생성한다.
- 폰트, PNG, `GameScene.unity` UI 배치, Photon 및 DecalCollider 메타를 수정하지 않는다.
- 새 클래스와 메서드는 `xml_documentation_policy=all_methods`, `private_field_prefix=m_`, 한글 로그 규칙을 따른다.
- 각 Task는 RED → GREEN → 관련 회귀 테스트 → 한국어 커밋 순서로 끝낸다.

---

## 파일 구조

새 파일:

- `Assets/_Game/Scripts/02_Network/NetworkSceneTransitionPolicy.cs`: 목적지 씬별 완료 상태를 계산하는 순수 정책
- `Assets/_Game/Scripts/02_Network/NetworkSceneTransitionPolicy.cs.meta`
- `Assets/_Game/Scripts/00_Systems/MissionDistributionReadiness.cs`: 활성 ID와 준비된 핸들러 ID의 완전 일치 판정
- `Assets/_Game/Scripts/00_Systems/MissionDistributionReadiness.cs.meta`
- `Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs`
- `Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs.meta`

수정 파일:

- `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
- `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- `Assets/_Game/Scripts/00_Systems/MissionManager.cs`
- `Assets/_Game/Tests/EditMode/NetworkManagerLifecycleTests.cs`
- `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

---

### Task 1: 씬 목적지 완료 상태 순수 정책

**Files:**
- Create: `Assets/_Game/Scripts/02_Network/NetworkSceneTransitionPolicy.cs`
- Create: `Assets/_Game/Scripts/02_Network/NetworkSceneTransitionPolicy.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs`
- Create: `Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs.meta`

**Interfaces:**
- Produces: `NetworkSceneCompletionState`
- Produces: `NetworkSceneTransitionPolicy.TryResolveCompletion(int activeSceneIndex, int lobbySceneIndex, int gameSceneIndex, out NetworkSceneCompletionState state)`

- [ ] **Step 1: 목적지별 완료 상태 RED 테스트 작성**

```csharp
[TestCase(1, RoomPhase.InGame, PlayerRoomState.SceneLoaded, NetworkConnectionState.InGame)]
[TestCase(0, RoomPhase.Waiting, PlayerRoomState.ProfileReady, NetworkConnectionState.RoomWaiting)]
public void TryResolveCompletion_KnownScene_ReturnsExpectedState(
    int activeSceneIndex,
    RoomPhase expectedRoomPhase,
    PlayerRoomState expectedPlayerState,
    NetworkConnectionState expectedConnectionState)
{
    bool resolved = NetworkSceneTransitionPolicy.TryResolveCompletion(
        activeSceneIndex,
        lobbySceneIndex: 0,
        gameSceneIndex: 1,
        out NetworkSceneCompletionState state);

    Assert.IsTrue(resolved);
    Assert.AreEqual(expectedRoomPhase, state.RoomPhase);
    Assert.AreEqual(expectedPlayerState, state.PlayerRoomState);
    Assert.AreEqual(expectedConnectionState, state.ConnectionState);
}

[Test]
public void TryResolveCompletion_UnknownScene_Rejects()
{
    Assert.IsFalse(NetworkSceneTransitionPolicy.TryResolveCompletion(7, 0, 1, out _));
}

[Test]
public void TryResolveCompletion_DuplicateConfiguredIndices_Rejects()
{
    Assert.IsFalse(NetworkSceneTransitionPolicy.TryResolveCompletion(1, 1, 1, out _));
}
```

- [ ] **Step 2: EditMode RED 실행**

Run:

```bash
dotnet build GW_Devpirot.EditMode.Tests.csproj --no-restore -v:minimal
```

Unity Test Runner filter: `GW_Devpirot.Tests.CoreRoundLifecyclePolicyTests`

Expected: 신규 타입이 없어 컴파일 또는 테스트 실패.

- [ ] **Step 3: 최소 완료 상태 정책 구현**

```csharp
namespace GW_Devpirot.Network
{
    public readonly struct NetworkSceneCompletionState
    {
        public NetworkSceneCompletionState(
            RoomPhase roomPhase,
            PlayerRoomState playerRoomState,
            NetworkConnectionState connectionState)
        {
            RoomPhase = roomPhase;
            PlayerRoomState = playerRoomState;
            ConnectionState = connectionState;
        }

        public RoomPhase RoomPhase { get; }
        public PlayerRoomState PlayerRoomState { get; }
        public NetworkConnectionState ConnectionState { get; }
    }

    public static class NetworkSceneTransitionPolicy
    {
        public static bool TryResolveCompletion(
            int activeSceneIndex,
            int lobbySceneIndex,
            int gameSceneIndex,
            out NetworkSceneCompletionState state)
        {
            state = default;
            if (lobbySceneIndex == gameSceneIndex)
            {
                return false;
            }

            if (activeSceneIndex == gameSceneIndex)
            {
                state = new NetworkSceneCompletionState(
                    RoomPhase.InGame,
                    PlayerRoomState.SceneLoaded,
                    NetworkConnectionState.InGame);
                return true;
            }

            if (activeSceneIndex == lobbySceneIndex)
            {
                state = new NetworkSceneCompletionState(
                    RoomPhase.Waiting,
                    PlayerRoomState.ProfileReady,
                    NetworkConnectionState.RoomWaiting);
                return true;
            }

            return false;
        }
    }
}
```

모든 public 타입·생성자·프로퍼티·메서드에는 프로젝트 형식의 한국어 XML 문서를 추가한다.

- [ ] **Step 4: GREEN 실행**

Run: 앞의 빌드와 `CoreRoundLifecyclePolicyTests` 필터.

Expected: 빌드 오류 0, 테스트 전부 PASS.

- [ ] **Step 5: 커밋**

```bash
git add -- Assets/_Game/Scripts/02_Network/NetworkSceneTransitionPolicy.cs Assets/_Game/Scripts/02_Network/NetworkSceneTransitionPolicy.cs.meta Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs.meta
git commit -m '씬 전환 완료 상태 정책 추가'
```

---

### Task 2: NetworkManager 씬 전환 게이트 수명주기

**Files:**
- Modify: `Assets/_Game/Scripts/02_Network/NetworkManager.cs:467-493`
- Modify: `Assets/_Game/Scripts/02_Network/NetworkManager.cs:909-930`
- Modify: `Assets/_Game/Tests/EditMode/NetworkManagerLifecycleTests.cs`

**Interfaces:**
- Consumes: Task 1 `NetworkSceneTransitionPolicy.TryResolveCompletion`
- Changes: `LoadGameScene(int sceneIndex)` returns `NetworkOperationResult`
- Produces: private `ReleaseSceneTransitionGate()`
- Produces: private `CompleteSceneTransition(int activeSceneIndex)`

- [ ] **Step 1: 게이트와 목적지 검증 RED 테스트 추가**

`NetworkManagerLifecycleTests`에 다음 계약을 추가한다.

```csharp
[Test]
public void LoadGameScene_HasOperationResultContract()
{
    MethodInfo method = typeof(NetworkManager).GetMethod(
        "LoadGameScene",
        BindingFlags.Instance | BindingFlags.Public);

    Assert.IsNotNull(method);
    Assert.AreEqual(typeof(NetworkOperationResult), method.ReturnType);
}

[TestCase(1, RoomPhase.InGame, PlayerRoomState.SceneLoaded, NetworkConnectionState.InGame)]
[TestCase(0, RoomPhase.Waiting, PlayerRoomState.ProfileReady, NetworkConnectionState.RoomWaiting)]
public void CompleteSceneTransition_KnownDestination_ReleasesGateAndReturnsExpectedState(
    int sceneIndex,
    RoomPhase roomPhase,
    PlayerRoomState playerState,
    NetworkConnectionState connectionState)
{
    SetPrivateField(m_networkManager, "m_gameStartOperationState", 1);

    NetworkSceneCompletionState state = InvokeCompleteSceneTransition(sceneIndex);

    Assert.AreEqual(roomPhase, state.RoomPhase);
    Assert.AreEqual(playerState, state.PlayerRoomState);
    Assert.AreEqual(connectionState, state.ConnectionState);
    Assert.AreEqual(0, GetPrivateField<int>(m_networkManager, "m_gameStartOperationState"));
}

[Test]
public void CompleteSceneTransition_WhenCompletionHandlerThrows_StillReleasesGate()
{
    SetPrivateField(m_networkManager, "m_gameStartOperationState", 1);
    m_networkManager.OnSceneLoadDoneEvent += _ => throw new System.InvalidOperationException("test");

    Assert.Throws<System.InvalidOperationException>(() => InvokeSceneLoadDoneForConfiguredScene(1));
    Assert.AreEqual(0, GetPrivateField<int>(m_networkManager, "m_gameStartOperationState"));
}
```

테스트 헬퍼는 기존 `BindingFlags` 패턴을 사용하며 실제 제품 API에 테스트 전용 public 멤버를 추가하지 않는다.

- [ ] **Step 2: RED 실행**

Run: `NetworkManagerLifecycleTests` EditMode 필터.

Expected: 반환 타입과 완료/게이트 메서드가 없어 실패.

- [ ] **Step 3: LoadGameScene을 결과 반환 계약으로 변경**

```csharp
public NetworkOperationResult LoadGameScene(int sceneIndex)
{
    if (m_runner == null || !m_runner.IsRunning || !m_runner.IsServer)
    {
        Debug.LogError("[NetworkManager] 씬 로드 실패: 서버가 아니거나 Runner가 유효하지 않습니다.");
        return NetworkOperationResult.Rejected("서버 권한의 실행 중인 Runner가 필요합니다.");
    }

    if (sceneIndex != m_gameSceneIndex && sceneIndex != m_lobbySceneIndex)
    {
        Debug.LogError($"[NetworkManager] 지원하지 않는 네트워크 씬 인덱스입니다: {sceneIndex}");
        return NetworkOperationResult.Rejected("지원하지 않는 네트워크 씬입니다.");
    }

    if (Interlocked.CompareExchange(ref m_gameStartOperationState, 1, 0) != 0)
    {
        Debug.LogWarning("[NetworkManager] 이미 네트워크 씬 전환이 진행 중이므로 중복 요청을 무시합니다.");
        return NetworkOperationResult.Rejected("네트워크 씬 전환이 이미 진행 중입니다.");
    }

    try
    {
        UpdateRoomPhase(RoomPhase.LoadingGame);
        ChangePlayerRoomStates(PlayerRoomState.SceneLoading);
        ChangeConnectionState(NetworkConnectionState.LoadingGame);
        m_runner.LoadScene(SceneRef.FromIndex(sceneIndex));
        return NetworkOperationResult.Success("네트워크 씬 전환을 시작했습니다.");
    }
    catch (Exception exception)
    {
        ReleaseSceneTransitionGate();
        Debug.LogError($"[NetworkManager] 씬 로드 요청 중 예외가 발생했습니다: {exception.Message}");
        return NetworkOperationResult.Failed(exception.Message);
    }
}
```

- [ ] **Step 4: 완료 처리와 공통 게이트 해제 구현**

```csharp
private void ReleaseSceneTransitionGate()
{
    Interlocked.Exchange(ref m_gameStartOperationState, 0);
}

private bool CompleteSceneTransition(int activeSceneIndex)
{
    if (!NetworkSceneTransitionPolicy.TryResolveCompletion(
            activeSceneIndex,
            m_lobbySceneIndex,
            m_gameSceneIndex,
            out NetworkSceneCompletionState state))
    {
        return false;
    }

    UpdateRoomPhase(state.RoomPhase);
    ChangePlayerRoomStates(state.PlayerRoomState);
    ChangeConnectionState(state.ConnectionState);
    return true;
}

public void OnSceneLoadDone(NetworkRunner runner)
{
    Scene activeScene = SceneManager.GetActiveScene();
    string sceneName = string.IsNullOrEmpty(activeScene.name) ? "Unknown" : activeScene.name;

    try
    {
        if (!CompleteSceneTransition(activeScene.buildIndex))
        {
            Debug.LogWarning($"[NetworkManager] 관리 대상이 아닌 씬 로드 완료를 상태 전이에서 제외합니다: {activeScene.buildIndex}");
        }

        Debug.Log($"[NetworkManager] 씬 로드 완료: {sceneName}");
        OnSceneLoadDoneEvent?.Invoke(runner);
    }
    finally
    {
        ReleaseSceneTransitionGate();
    }
}
```

`OnShutdown`의 현재 Runner 경로와 `ClearSessionState`에서도 `ReleaseSceneTransitionGate()`를 호출하여 중도 종료가 다음 세션을 차단하지 않게 한다.

- [ ] **Step 5: 기존 호출부 컴파일 수정**

반환값이 필요 없는 다음 호출은 그대로 호출문으로 유지할 수 있는지 C# 컴파일로 확인한다.

- `RoomWaitingPanelViewModel.RequestStartGame`
- `MultiplayerTestAgent`

필요하면 `_ = m_networkManager.LoadGameScene(...)`로 의도적 반환값 무시를 표시한다. `GameManager`는 Task 3에서 결과를 소비한다.

- [ ] **Step 6: GREEN 및 회귀 실행**

Run:

```bash
dotnet build Assembly-CSharp-Editor.csproj --no-restore -v:minimal
dotnet build GW_Devpirot.EditMode.Tests.csproj --no-restore -v:minimal
```

Unity filters: `NetworkManagerLifecycleTests|NetworkPolicyTests|MultiplayerTestScenarioTests`.

Expected: 모두 PASS, 게이트 테스트 PASS, 오류 0.

- [ ] **Step 7: 커밋**

```bash
git add -- Assets/_Game/Scripts/02_Network/NetworkManager.cs Assets/_Game/Scripts/06_UI/Lobby/RoomWaitingPanelViewModel.cs Assets/_Game/Scripts/99_Automation/Multiplayer/MultiplayerTestAgent.cs Assets/_Game/Tests/EditMode/NetworkManagerLifecycleTests.cs
git commit -m '네트워크 씬 전환 게이트 수명주기 수정'
```

변경되지 않은 호출부 파일은 add 목록에서 제외한다.

---

### Task 3: GameManager 로비 복귀 요청 수락 보장

**Files:**
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs:145-147`
- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs:277-339`
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`

**Interfaces:**
- Consumes: Task 2 `NetworkManager.LoadGameScene(int) -> NetworkOperationResult`
- Changes: `m_hasRequestedLobbyReturn` is set only after accepted transition
- Produces: internal pure helper `LobbyReturnRequestState.TryAccept(NetworkOperationResult result)`

- [ ] **Step 1: 복귀 요청 결과 RED 테스트 작성**

`GameManager.cs`의 Unity 비의존 영역에 작은 순수 상태 타입을 두고 다음을 검증한다.

```csharp
[Test]
public void LobbyReturnRequestState_RejectedRequest_AllowsRetry()
{
    var state = new LobbyReturnRequestState();

    Assert.IsFalse(state.TryAccept(NetworkOperationResult.Rejected("busy")));
    Assert.IsFalse(state.HasRequested);
    Assert.IsTrue(state.TryAccept(NetworkOperationResult.Success("started")));
    Assert.IsTrue(state.HasRequested);
}

[Test]
public void LobbyReturnRequestState_AcceptedRequest_IsIdempotent()
{
    var state = new LobbyReturnRequestState();

    Assert.IsTrue(state.TryAccept(NetworkOperationResult.Success("started")));
    Assert.IsFalse(state.TryAccept(NetworkOperationResult.Success("duplicate")));
}
```

- [ ] **Step 2: RED 실행**

Unity filter: `InventoryLogicPrecisionTest.Test_08_14*`.

Expected: `LobbyReturnRequestState`가 없어 실패.

- [ ] **Step 3: 최소 요청 상태와 ReturnToLobby 수정**

```csharp
public struct LobbyReturnRequestState
{
    public bool HasRequested { get; private set; }

    public bool TryAccept(NetworkOperationResult result)
    {
        if (HasRequested || !result.IsSuccess)
        {
            return false;
        }

        HasRequested = true;
        return true;
    }

    public void Reset()
    {
        HasRequested = false;
    }
}
```

`GameManager`의 bool 필드를 이 상태로 교체한다.

```csharp
private LobbyReturnRequestState m_lobbyReturnRequestState;

private void ReturnToLobby()
{
    if (!Runner.IsServer || NetworkManagerInjected == null || m_lobbyReturnRequestState.HasRequested)
    {
        return;
    }

    NetworkOperationResult result = NetworkManagerInjected.LoadGameScene(
        NetworkManagerInjected.LobbySceneIndex);

    if (m_lobbyReturnRequestState.TryAccept(result))
    {
        StateTimer = TickTimer.None;
    }
}
```

`StartGame()`에서는 `m_lobbyReturnRequestState.Reset()`을 호출한다. 거부 결과는 다음 서버 틱에 재시도되며 반복 로그는 `NetworkManager`의 기존 게이트 경고 정책으로 제한한다.

- [ ] **Step 4: GREEN 및 기존 종료 테스트 실행**

Unity filters: `InventoryLogicPrecisionTest|NetworkManagerLifecycleTests`.

Expected: 기존 가방 정리·지갑 보존·단일 Ending 테스트와 신규 재시도 테스트 PASS.

- [ ] **Step 5: 커밋**

```bash
git add -- Assets/_Game/Scripts/01_Managers/GameManager.cs Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs
git commit -m '라운드 종료 로비 복귀 요청 보장'
```

---

### Task 4: 활성 플레이어 전원 준비 장벽

**Files:**
- Create: `Assets/_Game/Scripts/00_Systems/MissionDistributionReadiness.cs`
- Create: `Assets/_Game/Scripts/00_Systems/MissionDistributionReadiness.cs.meta`
- Modify: `Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs`

**Interfaces:**
- Produces: `MissionDistributionReadiness.AreAllPlayersReady(IReadOnlyCollection<int> activePlayerIds, IReadOnlyCollection<int> readyHandlerIds)`

- [ ] **Step 1: 준비 집합 RED 테스트 작성**

```csharp
[TestCase(new int[0], new int[0], false)]
[TestCase(new[] { 1, 2 }, new[] { 1 }, false)]
[TestCase(new[] { 1, 2 }, new[] { 1, 2 }, true)]
[TestCase(new[] { 2, 1, 1 }, new[] { 1, 2 }, true)]
[TestCase(new[] { 1, 2 }, new[] { 1, 2, 3 }, false)]
public void AreAllPlayersReady_ReturnsExpected(
    int[] activePlayerIds,
    int[] readyHandlerIds,
    bool expected)
{
    Assert.AreEqual(
        expected,
        MissionDistributionReadiness.AreAllPlayersReady(activePlayerIds, readyHandlerIds));
}
```

NUnit 버전에서 배열 `TestCase`가 지원되지 않으면 각 사례를 독립 `[Test]`로 작성한다.

- [ ] **Step 2: RED 실행**

Unity filter: `CoreRoundLifecyclePolicyTests`.

Expected: 신규 정책 타입이 없어 실패.

- [ ] **Step 3: 순수 집합 정책 구현**

```csharp
public static bool AreAllPlayersReady(
    IReadOnlyCollection<int> activePlayerIds,
    IReadOnlyCollection<int> readyHandlerIds)
{
    if (activePlayerIds == null || readyHandlerIds == null)
    {
        return false;
    }

    var active = new HashSet<int>(activePlayerIds);
    var ready = new HashSet<int>(readyHandlerIds);
    return active.Count > 0 && active.SetEquals(ready);
}
```

타입과 메서드에 프로젝트 형식의 한국어 XML 문서를 추가한다.

- [ ] **Step 4: GREEN 실행**

Run: EditMode 테스트 프로젝트 빌드와 `CoreRoundLifecyclePolicyTests`.

Expected: 모든 집합 경계 PASS.

- [ ] **Step 5: 커밋**

```bash
git add -- Assets/_Game/Scripts/00_Systems/MissionDistributionReadiness.cs Assets/_Game/Scripts/00_Systems/MissionDistributionReadiness.cs.meta Assets/_Game/Tests/EditMode/CoreRoundLifecyclePolicyTests.cs
git commit -m '미션 분배 플레이어 준비 정책 추가'
```

---

### Task 5: MissionManager 준비 장벽 통합

**Files:**
- Modify: `Assets/_Game/Scripts/00_Systems/MissionManager.cs:24-66`
- Modify: `Assets/_Game/Scripts/00_Systems/MissionManager.cs:69-134`
- Modify: `Assets/_Game/Scripts/00_Systems/MissionManager.cs:229-253`
- Modify: `Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs`

**Interfaces:**
- Consumes: Task 4 `MissionDistributionReadiness.AreAllPlayersReady`
- Produces: private `TryGetReadyPlayerHandlers(List<PlayerMissionHandler> handlers)`
- Produces: private `TryGenerateAndDistributeMissions() -> bool`
- Preserves: public `func_GenerateAndDistributeMissions() -> void` for `MissionDebugUIView` compatibility

- [ ] **Step 1: 자산 계약 RED 테스트 추가**

`FeatureAssetContractPlayModeTests`에 실제 Player prefab의 모든 활성 플레이어가 가져야 하는 컴포넌트 계약을 유지하고, `MissionManager.func_GenerateAndDistributeMissions`가 성공 여부를 반환하는지 검사한다.

```csharp
[Test]
public void MissionManager_PreservesDebugCallbackAndAddsInternalSuccessContract()
{
    MethodInfo callback = typeof(MissionManager).GetMethod(
        "func_GenerateAndDistributeMissions",
        BindingFlags.Instance | BindingFlags.Public);
    MethodInfo internalMethod = typeof(MissionManager).GetMethod(
        "TryGenerateAndDistributeMissions",
        BindingFlags.Instance | BindingFlags.NonPublic);

    Assert.IsNotNull(callback);
    Assert.AreEqual(typeof(void), callback.ReturnType);
    Assert.IsNotNull(internalMethod);
    Assert.AreEqual(typeof(bool), internalMethod.ReturnType);
}
```

- [ ] **Step 2: RED 실행**

Unity filter: `FeatureAssetContractPlayModeTests`.

Expected: 내부 성공 계약 메서드가 없어 실패.

- [ ] **Step 3: 준비된 핸들러 수집을 원자적으로 변경**

```csharp
private bool TryGetReadyPlayerHandlers(List<PlayerMissionHandler> handlers)
{
    handlers.Clear();
    var activeIds = new List<int>();
    var readyIds = new List<int>();

    foreach (PlayerRef playerRef in Runner.ActivePlayers)
    {
        int rawId = playerRef.RawEncoded;
        activeIds.Add(rawId);

        NetworkObject playerObject = Runner.GetPlayerObject(playerRef);
        if (playerObject == null || !playerObject.IsValid)
        {
            continue;
        }

        PlayerMissionHandler handler = playerObject.GetComponentInChildren<PlayerMissionHandler>();
        if (handler == null || handler.Object == null || !handler.Object.IsValid)
        {
            continue;
        }

        handlers.Add(handler);
        readyIds.Add(rawId);
    }

    return MissionDistributionReadiness.AreAllPlayersReady(activeIds, readyIds);
}
```

리스트는 `MissionManager` 필드로 한 번 생성해 틱마다 새로 할당하지 않는다.

- [ ] **Step 4: 성공한 분배 뒤에만 완료 플래그 기록**

```csharp
public override void FixedUpdateNetwork()
{
    if (!Object.HasStateAuthority ||
        m_hasGeneratedCurrentMission ||
        GameManagerInjected == null ||
        GameManagerInjected.CurrentState != GameState.Playing)
    {
        return;
    }

    if (TryGetReadyPlayerHandlers(m_readyHandlers))
    {
        TryGenerateAndDistributeMissions();
    }
}

public void func_GenerateAndDistributeMissions()
{
    TryGenerateAndDistributeMissions();
}

private bool TryGenerateAndDistributeMissions()
{
    if (!Object.HasStateAuthority || !TryGetReadyPlayerHandlers(m_readyHandlers))
    {
        return false;
    }

    m_activeMissionPieces.Clear();
    m_isMissionCompleted = false;
    List<int> playerIds = m_readyHandlers.ConvertAll(
        handler => handler.Object.InputAuthority.RawEncoded);
    Dictionary<int, List<MissionComponentDTO>> distribution =
        MissionGenerator.GenerateAndDistribute(m_readyHandlers.Count, playerIds);
    if (distribution == null)
    {
        return false;
    }

    foreach (List<MissionComponentDTO> pieces in distribution.Values)
    {
        foreach (MissionComponentDTO piece in pieces)
        {
            if (!m_activeMissionPieces.Contains(piece))
            {
                m_activeMissionPieces.Add(piece);
            }
        }
    }

    m_progressLogic.Configure(m_activeMissionPieces);
    foreach (PlayerMissionHandler handler in m_readyHandlers)
    {
        handler.ClearConditions();
        handler.RPC_ClearConditions();
        int playerId = handler.Object.InputAuthority.RawEncoded;
        foreach (MissionComponentDTO piece in distribution[playerId])
        {
            handler.RPC_ReceiveCondition(piece);
        }
    }

    m_missionStartSimulationTime = Runner.SimulationTime;
    m_hasGeneratedCurrentMission = true;
    return true;
}
```

`MissionDebugUIView`가 호출하는 public void 콜백은 그대로 유지한다. 씬·프리팹 직렬화 파일은 변경하지 않는다.

- [ ] **Step 5: GREEN 및 회귀 실행**

Unity filters: `CoreRoundLifecyclePolicyTests|MissionGeneratorTests|MissionProgressLogicTests|FeatureAssetContractPlayModeTests`.

Expected: 부분 준비 거부, 전원 준비 성공, 기존 미션 생성 로직 PASS.

- [ ] **Step 6: 커밋**

```bash
git add -- Assets/_Game/Scripts/00_Systems/MissionManager.cs Assets/_Game/Tests/Tests/FeatureAssetContractPlayModeTests.cs
git commit -m '미션 분배 전원 준비 장벽 적용'
```

---

### Task 6: 코어 라운드 수명주기 통합 검증

**Files:**
- Modify: `Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs`
- Modify: `Assets/_Game/Tests/EditMode/NetworkManagerLifecycleTests.cs`

**Interfaces:**
- Consumes: Tasks 1-5의 씬 전환, Ending, 준비 장벽 계약
- Produces: timer expiry → Ending → accepted lobby transition regression evidence

- [ ] **Step 1: 라운드 종료 연결 테스트 작성**

실제 Fusion Single runner에서 짧은 타이머 값을 주입한 `GameManager`를 스폰하고 다음을 검증한다.

```text
StartGame
→ CurrentState == Playing
→ StateTimer 만료
→ CurrentState == Ending
→ BagItems/UsedBagCapacity == 0
→ Wallet 유지
→ Ending timer 만료
→ NetworkManager.LoadGameScene(LobbySceneIndex) 요청 1회 수락
```

씬 로드 자체는 테스트 환경을 불안정하게 만들지 않도록 `NetworkSceneTransitionPolicy`, 요청 상태, 실제 Single runner의 권위와 타이머를 결합해 검증한다. 제품 코드에 테스트 전용 분기는 추가하지 않는다.

- [ ] **Step 2: 씬 왕복 게이트 테스트 작성**

`NetworkManagerLifecycleTests`에서 다음 순서를 검증한다.

```text
gate = 1
→ GameScene 완료 처리
→ gate = 0
→ 다음 LobbyScene 요청을 획득 가능
→ LobbyScene 완료 처리
→ gate = 0
```

로비 완료 상태가 `Waiting/ProfileReady/RoomWaiting`인지 함께 검사한다.

- [ ] **Step 3: 대상 테스트 실행**

Unity fixtures:

- `CoreRoundLifecyclePolicyTests`
- `NetworkManagerLifecycleTests`
- `MissionGeneratorTests`
- `MissionProgressLogicTests`
- `InventoryLogicPrecisionTest`
- `FeatureAssetContractPlayModeTests`
- `MultiplayerTestScenarioTests`

Expected: 모두 PASS.

- [ ] **Step 4: 컴파일과 하네스 검증**

```bash
dotnet build Assembly-CSharp-Editor.csproj --no-restore -v:minimal
dotnet build GW_Devpirot.EditMode.Tests.csproj --no-restore -v:minimal
bash .agents/scripts/lint/check-harness.sh --project-root .
git diff --check
```

Expected: 빌드 오류 0, 하네스 오류 0, whitespace 오류 0. 기존 경고는 변경 파일에서 새로 증가하지 않아야 한다.

- [ ] **Step 5: 기존 2프로세스 씬 전환 스모크 실행**

Unity Editor 메뉴 `GW_Devpirot > Tests > Multiplayer > Build And Run 2-Player Smoke`를 실행한다. 신규 라운드 phase는 추가하지 않는다.

Expected:

- Host/Client가 GameScene에 진입한다.
- 기존 자동화 단계가 모두 성공한다.
- JSON은 `ProtocolVersion=1`, parse 성공, `.tmp-*` 0개다.

현재 10단계 자동화는 스테이지 종료 가방 정리까지 검증하고 로비 복귀는 관찰하지 않는다. 이번 단계에서는 protocol과 phase를 변경하지 않으며, 로비 복귀 증거는 PlayMode 통합 테스트로 남긴다.

- [ ] **Step 6: 제외 자산과 변경 범위 검증**

```bash
git diff --name-only HEAD -- Assets/_Game | rg 'Fonts|\.png$|GameScene\.unity|Assets/Photon|DecalCollider'
```

Expected: 출력 0건. 이미 존재하던 사용자 변경은 기준 커밋과 현재 작업 범위를 분리해 보고하며 수정하거나 스테이징하지 않는다.

- [ ] **Step 7: 최종 커밋**

통합 테스트 보강 파일에 미커밋 변경이 있을 때만 수행한다.

```bash
git add -- Assets/_Game/Tests/Tests/InventoryLogicPrecisionTest.cs Assets/_Game/Tests/EditMode/NetworkManagerLifecycleTests.cs
git commit -m '코어 라운드 수명주기 회귀 검증 보강'
```

변경되지 않은 파일은 add 목록에서 제외한다.

---

## Final Review Gate

- 설계서 `docs/superpowers/specs/2026-07-19-core-round-lifecycle-defect-repair-design.md`의 1~9절을 각 Task와 대조한다.
- 씬 전환 게이트가 정상 완료, 동기 실패, Runner 종료에서 모두 해제되는지 확인한다.
- 로비 복귀 완료 상태가 `Waiting/ProfileReady/RoomWaiting`인지 확인한다.
- `GameManager`가 거부된 로비 요청을 완료로 기록하지 않는지 확인한다.
- 부분 스폰 상태에서 미션이 확정되지 않고 전원 준비 후 한 번만 생성되는지 확인한다.
- 가방 정리가 한 번 실행되고 지갑이 유지되는지 확인한다.
- 관련 EditMode, PlayMode, 두 프로젝트 빌드, 하네스, `git diff --check` 결과를 현재 HEAD에서 다시 확인한다.
- 폰트, PNG, `GameScene.unity`, Photon 및 DecalCollider 메타가 작업 커밋에 포함되지 않았는지 staged diff로 확인한다.
- Critical/Important 리뷰 지적을 수정하고 같은 검증을 재실행한 뒤 후속 목표 기반 코어 라운드 루프 구현으로 넘어간다.
