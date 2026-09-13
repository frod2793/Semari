using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Fusion;
using Fusion.Sockets;
using GW_Devpirot.Network;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;
using LogType = UnityEngine.LogType;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: NetworkManager의 Runner 작업 직렬화, 종료 콜백 필터링, 실패 사유 변환을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkManagerLifecycleTests
    {
        #region 내부 필드 (Private Fields)

        private GameObject m_managerObject;
        private NetworkManager m_networkManager;

        #endregion

        #region 플레이어 동기화 구성 검증 (Player Synchronization Configuration)

        /// <summary>
        /// [기능]: 플레이어 입력의 직전 버튼 상태가 Fusion 재시뮬레이션에 포함되는 네트워크 프로퍼티인지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 롤백 재실행 시 원샷 행동이 중복되거나 누락되는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void SimpleController_PreviousButtons_IsNetworkedProperty()
        {
            PropertyInfo property = typeof(GW_Devpirot.Player.SimpleNetworkPlayerController).GetProperty(
                "PreviousButtons",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(property);
            Assert.IsNotNull(property.GetCustomAttribute<NetworkedAttribute>());
        }

        /// <summary>
        /// [기능]: 플레이어 프리팹이 루트에 단 하나의 NetworkTransform만 보유하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 모델 자식과 루트가 동시에 위치를 동기화하여 발생하는 회전 및 위치 오차를 방지합니다.
        /// </summary>
        [Test]
        public void PlayerPrefab_HasSingleRootNetworkTransform()
        {
            GameObject playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Game/Prefabs/Player.prefab");

            Assert.IsNotNull(playerPrefab);
            MonoBehaviour[] behaviours = playerPrefab.GetComponentsInChildren<MonoBehaviour>(true);
            int networkTransformCount = 0;

            for (int index = 0; index < behaviours.Length; index++)
            {
                MonoBehaviour behaviour = behaviours[index];
                if (behaviour == null || behaviour.GetType().FullName != "Fusion.NetworkTransform")
                {
                    continue;
                }

                networkTransformCount++;
                Assert.AreSame(playerPrefab.transform, behaviour.transform);
            }

            Assert.AreEqual(1, networkTransformCount);
        }

        #endregion

        #region 테스트 생명주기 (Test Lifecycle)

        /// <summary>
        /// [기능]: 각 테스트에서 사용할 NetworkManager를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner 생명주기 회귀 테스트의 공통 환경을 구성했습니다.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            m_managerObject = new GameObject("NetworkManagerLifecycleTests_Manager");
            m_networkManager = m_managerObject.AddComponent<NetworkManager>();
            m_networkManager.IsTestMode = true;
        }

        /// <summary>
        /// [기능]: 테스트에서 생성한 Unity 오브젝트를 즉시 정리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 간 NetworkRunner와 NetworkManager 상태 오염을 방지했습니다.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            NetworkRunner[] runners = Object.FindObjectsByType<NetworkRunner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int index = 0; index < runners.Length; index++)
            {
                if (runners[index] != null)
                {
                    Object.DestroyImmediate(runners[index].gameObject);
                }
            }

            if (m_managerObject != null)
            {
                Object.DestroyImmediate(m_managerObject);
            }
        }

        #endregion

        #region Runner 작업 검증 (Runner Operation Validation)

        /// <summary>
        /// [기능]: 게임 시작 작업이 진행 중이면 두 번째 게임 시작 요청이 Runner를 생성하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빠른 중복 클릭으로 인한 Runner 중복 생성을 방지하는 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void StartGameAsync_WhenGameStartIsInProgress_DoesNotCreateRunner()
        {
            FieldInfo stateField = typeof(NetworkManager).GetField("m_gameStartOperationState", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(stateField);
            stateField.SetValue(m_networkManager, 1);

            try
            {
                LogAssert.Expect(LogType.Warning, "[NetworkManager] 게임 시작 작업이 이미 진행 중이므로 중복 요청을 무시합니다.");
                var operation = m_networkManager.StartGameAsync(GameMode.Host, "DuplicateOperationTest");
                operation.GetAwaiter().GetResult();

                Assert.IsNull(m_networkManager.Runner);
            }
            finally
            {
                stateField.SetValue(m_networkManager, 0);
            }
        }

        /// <summary>
        /// [기능]: 이전 Runner에서 늦게 도착한 종료 콜백이 현재 세션 이벤트를 발생시키지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 교체된 Runner의 지연 콜백이 현재 상태를 초기화하는 회귀를 방지했습니다.
        /// </summary>
        [Test]
        public void OnShutdown_FromStaleRunner_DoesNotRaiseShutdownEvent()
        {
            GameObject currentRunnerObject = new GameObject("CurrentRunner");
            NetworkRunner currentRunner = currentRunnerObject.AddComponent<NetworkRunner>();
            GameObject staleRunnerObject = new GameObject("StaleRunner");
            NetworkRunner staleRunner = staleRunnerObject.AddComponent<NetworkRunner>();

            FieldInfo runnerField = typeof(NetworkManager).GetField("m_runner", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(runnerField);
            runnerField.SetValue(m_networkManager, currentRunner);

            bool wasShutdownRaised = false;
            m_networkManager.OnShutdownEvent += _ => wasShutdownRaised = true;

            m_networkManager.OnShutdown(staleRunner, ShutdownReason.Error);

            Assert.IsFalse(wasShutdownRaised);
            Assert.AreSame(currentRunner, m_networkManager.Runner);
        }

        /// <summary>
        /// [기능]: Runner 재생성 메서드가 생명주기 취소 토큰을 필수로 받는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 오브젝트 파괴 후 지연 작업이 계속되는 회귀를 방지했습니다.
        /// </summary>
        [Test]
        public void InitializeRunnerAsync_RequiresCancellationToken()
        {
            MethodInfo initializeMethod = typeof(NetworkManager).GetMethod("InitializeRunnerAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(initializeMethod);

            ParameterInfo[] parameters = initializeMethod.GetParameters();
            Assert.AreEqual(1, parameters.Length);
            Assert.AreEqual(typeof(CancellationToken), parameters[0].ParameterType);
        }

        /// <summary>
        /// [기능]: 씬 전환 요청이 수락 여부를 네트워크 작업 결과로 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 전환 요청의 명시적 결과 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void LoadGameScene_HasOperationResultContract()
        {
            MethodInfo method = typeof(NetworkManager).GetMethod(
                "LoadGameScene",
                BindingFlags.Instance | BindingFlags.Public);

            Assert.IsNotNull(method);
            Assert.AreEqual(typeof(NetworkOperationResult), method.ReturnType);
        }

        /// <summary>
        /// [기능]: 유효한 Runner가 없으면 씬 전환 요청을 거절하고 게이트를 획득하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner 및 서버 권한 검증 실패 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void LoadGameScene_WithoutValidRunner_ReturnsRejectedWithoutAcquiringGate()
        {
            LogAssert.Expect(LogType.Error, "[NetworkManager] 씬 로드 실패: 서버가 아니거나 Runner가 유효하지 않습니다.");
            NetworkOperationResult result = m_networkManager.LoadGameScene(m_networkManager.GameSceneIndex);

            Assert.AreEqual(NetworkOperationStatus.Rejected, result.Status);
            Assert.AreEqual(0, GetPrivateField<int>("m_gameStartOperationState"));
        }

        /// <summary>
        /// [기능]: 지원하지 않는 씬 인덱스가 게이트 획득 전에 거절되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잘못된 목적지가 씬 전환 게이트를 점유하는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void IsSupportedNetworkScene_WithUnsupportedSceneIndex_ReturnsFalseWithoutAcquiringGate()
        {
            bool isSupported = (bool)InvokePrivateMethod("IsSupportedNetworkScene", 999);

            Assert.IsFalse(isSupported);
            Assert.AreEqual(0, GetPrivateField<int>("m_gameStartOperationState"));
        }

        /// <summary>
        /// [기능]: 이미 획득된 씬 전환 게이트가 중복 요청을 거절하고 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 요청이 기존 전환의 게이트를 해제하는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void TryAcquireSceneTransitionGate_WhenTransitionGateIsAcquired_ReturnsFalseAndKeepsGate()
        {
            SetPrivateField("m_sceneTransitionOperationState", 1);

            bool acquired = (bool)InvokePrivateMethod("TryAcquireSceneTransitionGate");

            Assert.IsFalse(acquired);
            Assert.AreEqual(1, GetPrivateField<int>("m_sceneTransitionOperationState"));
        }

        /// <summary>
        /// [기능]: 알려진 씬 전환 완료 상태가 연결 상태 모델에 적용되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 게임 및 로비 완료 정책 소비 계약을 추가했습니다.
        /// </summary>
        [TestCase(1, RoomPhase.InGame, PlayerRoomState.SceneLoaded, NetworkConnectionState.InGame)]
        [TestCase(0, RoomPhase.Waiting, PlayerRoomState.ProfileReady, NetworkConnectionState.RoomWaiting)]
        public void CompleteSceneTransition_KnownDestination_AppliesConnectionState(
            int sceneIndex,
            RoomPhase expectedRoomPhase,
            PlayerRoomState expectedPlayerState,
            NetworkConnectionState expectedState)
        {
            m_networkManager.ConnectionState = new NetworkConnectionStateModel();

            MethodInfo applyMethod = typeof(NetworkManager).GetMethod(
                "ApplySceneCompletionState",
                BindingFlags.Static | BindingFlags.NonPublic,
                null,
                new[]
                {
                    typeof(NetworkSceneCompletionState),
                    typeof(System.Action<RoomPhase>),
                    typeof(System.Action<PlayerRoomState>),
                    typeof(System.Action<NetworkConnectionState>)
                },
                null);
            Assert.IsNotNull(applyMethod);

            RoomPhase capturedRoomPhase = default;
            PlayerRoomState capturedPlayerState = default;
            NetworkConnectionState capturedConnectionState = default;
            NetworkSceneCompletionState state = new NetworkSceneCompletionState(
                expectedRoomPhase,
                expectedPlayerState,
                expectedState);
            applyMethod.Invoke(null, new object[]
            {
                state,
                new System.Action<RoomPhase>(value => capturedRoomPhase = value),
                new System.Action<PlayerRoomState>(value => capturedPlayerState = value),
                new System.Action<NetworkConnectionState>(value => capturedConnectionState = value)
            });

            Assert.AreEqual(expectedRoomPhase, capturedRoomPhase);
            Assert.AreEqual(expectedPlayerState, capturedPlayerState);
            Assert.AreEqual(expectedState, capturedConnectionState);

            bool completed = InvokeCompleteSceneTransition(sceneIndex);

            Assert.IsTrue(completed);
            Assert.AreEqual(expectedState, m_networkManager.ConnectionState.CurrentState);
        }

        /// <summary>
        /// [기능]: 관리 대상이 아닌 씬은 완료 상태로 처리하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 알 수 없는 씬 인덱스 거절 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void CompleteSceneTransition_UnknownDestination_ReturnsFalseWithoutChangingState()
        {
            m_networkManager.ConnectionState = new NetworkConnectionStateModel();

            bool completed = InvokeCompleteSceneTransition(999);

            Assert.IsFalse(completed);
            Assert.AreEqual(NetworkConnectionState.Idle, m_networkManager.ConnectionState.CurrentState);
        }

        /// <summary>
        /// [기능]: 씬 로드 완료 이벤트 구독자가 예외를 던져도 씬 전환 게이트가 해제되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이벤트 예외 시 게이트 영구 잠금 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void OnSceneLoadDone_WhenCompletionEventThrows_ReleasesGate()
        {
            GameObject runnerObject = new GameObject("CurrentSceneLoadRunner");
            NetworkRunner runner = runnerObject.AddComponent<NetworkRunner>();
            SetPrivateField("m_runner", runner);
            SetPrivateField("m_sceneTransitionOperationState", 1);
            m_networkManager.OnSceneLoadDoneEvent += _ => throw new System.InvalidOperationException("test");

            Assert.Throws<System.InvalidOperationException>(() => m_networkManager.OnSceneLoadDone(runner));
            Assert.AreEqual(0, GetPrivateField<int>("m_sceneTransitionOperationState"));
        }

        /// <summary>
        /// [기능]: 이전 Runner의 씬 로드 완료 콜백이 현재 상태, 이벤트 및 게이트를 변경하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 지연된 씬 콜백이 현재 전환을 완료 처리하는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void OnSceneLoadDone_FromStaleRunner_DoesNotChangeCurrentTransition()
        {
            GameObject currentRunnerObject = new GameObject("CurrentSceneRunner");
            NetworkRunner currentRunner = currentRunnerObject.AddComponent<NetworkRunner>();
            GameObject staleRunnerObject = new GameObject("StaleSceneRunner");
            NetworkRunner staleRunner = staleRunnerObject.AddComponent<NetworkRunner>();
            SetPrivateField("m_runner", currentRunner);
            SetPrivateField("m_sceneTransitionOperationState", 1);
            m_networkManager.ConnectionState = new NetworkConnectionStateModel();
            bool wasEventRaised = false;
            m_networkManager.OnSceneLoadDoneEvent += _ => wasEventRaised = true;
            LogAssert.Expect(LogType.Log, "[NetworkManager] 이전 Runner의 씬 로드 완료 콜백을 무시합니다.");

            m_networkManager.OnSceneLoadDone(staleRunner);

            Assert.IsFalse(wasEventRaised);
            Assert.AreEqual(NetworkConnectionState.Idle, m_networkManager.ConnectionState.CurrentState);
            Assert.AreEqual(1, GetPrivateField<int>("m_sceneTransitionOperationState"));
        }

        /// <summary>
        /// [기능]: 세션 상태 정리가 진행 중인 씬 전환 게이트도 해제하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 세션 정리 뒤 다음 씬 전환이 차단되는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void ClearSessionState_ReleasesSceneTransitionGate()
        {
            SetPrivateField("m_sceneTransitionOperationState", 1);

            InvokePrivateMethod("ClearSessionState");

            Assert.AreEqual(0, GetPrivateField<int>("m_sceneTransitionOperationState"));
        }

        /// <summary>
        /// [기능]: 현재 Runner의 종료 콜백이 복구 분기 전에 씬 전환 게이트를 해제하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner 종료 중 게이트가 남는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void OnShutdown_FromCurrentReplacingRunner_ReleasesSceneTransitionGate()
        {
            GameObject runnerObject = new GameObject("CurrentReplacingRunner");
            NetworkRunner runner = runnerObject.AddComponent<NetworkRunner>();
            SetPrivateField("m_runner", runner);
            SetPrivateField("m_isReplacingRunner", true);
            SetPrivateField("m_sceneTransitionOperationState", 1);

            m_networkManager.OnShutdown(runner, ShutdownReason.Ok);

            Assert.AreEqual(0, GetPrivateField<int>("m_sceneTransitionOperationState"));
        }

        /// <summary>
        /// [기능]: 게임 및 로비 씬 완료 콜백이 게이트를 해제하여 다음 완료 주기에 재획득 가능한지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 로드 요청과 분리하여 완료 콜백의 상태 적용, 게이트 해제 및 재획득 책임만 검증합니다.
        /// </summary>
        [Test]
        public void OnSceneLoadDone_GameThenLobby_ReleasesAndReacquiresCompletionGate()
        {
            m_networkManager.ConnectionState = new NetworkConnectionStateModel();
            GameObject runnerObject = new GameObject("RoundTripSceneRunner");
            NetworkRunner runner = runnerObject.AddComponent<NetworkRunner>();
            SetPrivateField("m_runner", runner);
            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene gameScene = default;
            Scene lobbyScene = default;

            try
            {
                gameScene = EditorSceneManager.OpenScene(
                    "Assets/_Game/Scenes/GameScene.unity",
                    OpenSceneMode.Additive);
                lobbyScene = EditorSceneManager.OpenScene(
                    "Assets/_Game/Scenes/TitleScene.unity",
                    OpenSceneMode.Additive);

                Assert.IsTrue(SceneManager.SetActiveScene(gameScene));
                AssertCompletionStateCaptured(
                    m_networkManager.GameSceneIndex,
                    RoomPhase.InGame,
                    PlayerRoomState.SceneLoaded,
                    NetworkConnectionState.InGame);
                SetPrivateField("m_sceneTransitionOperationState", 1);
                m_networkManager.OnSceneLoadDone(runner);

                Assert.AreEqual(NetworkConnectionState.InGame, m_networkManager.ConnectionState.CurrentState);
                Assert.AreEqual(0, GetPrivateField<int>("m_sceneTransitionOperationState"));
                Assert.IsTrue((bool)InvokePrivateMethod("TryAcquireSceneTransitionGate"));

                Assert.IsTrue(SceneManager.SetActiveScene(lobbyScene));
                AssertCompletionStateCaptured(
                    m_networkManager.LobbySceneIndex,
                    RoomPhase.Waiting,
                    PlayerRoomState.ProfileReady,
                    NetworkConnectionState.RoomWaiting);
                m_networkManager.OnSceneLoadDone(runner);

                Assert.AreEqual(NetworkConnectionState.RoomWaiting, m_networkManager.ConnectionState.CurrentState);
                Assert.AreEqual(0, GetPrivateField<int>("m_sceneTransitionOperationState"));
            }
            finally
            {
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }

                if (lobbyScene.IsValid() && lobbyScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(lobbyScene, true);
                }

                if (gameScene.IsValid() && gameScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }

        /// <summary>
        /// [기능]: 완료 콜백이 소비하는 정책의 방, 플레이어 및 연결 상태를 적용 경계에서 캡처합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 로드 요청 검증과 분리하여 완료 목적지 상태 세 값의 전달만 관찰합니다.
        /// </summary>
        private void AssertCompletionStateCaptured(
            int sceneIndex,
            RoomPhase expectedRoomPhase,
            PlayerRoomState expectedPlayerState,
            NetworkConnectionState expectedConnectionState)
        {
            Assert.IsTrue(NetworkSceneTransitionPolicy.TryResolveCompletion(
                sceneIndex,
                m_networkManager.LobbySceneIndex,
                m_networkManager.GameSceneIndex,
                out NetworkSceneCompletionState state));

            RoomPhase capturedRoomPhase = default;
            PlayerRoomState capturedPlayerState = default;
            NetworkConnectionState capturedConnectionState = default;
            MethodInfo applyMethod = typeof(NetworkManager).GetMethod(
                "ApplySceneCompletionState",
                BindingFlags.Static | BindingFlags.NonPublic,
                null,
                new[]
                {
                    typeof(NetworkSceneCompletionState),
                    typeof(System.Action<RoomPhase>),
                    typeof(System.Action<PlayerRoomState>),
                    typeof(System.Action<NetworkConnectionState>)
                },
                null);
            Assert.IsNotNull(applyMethod);
            applyMethod.Invoke(null, new object[]
            {
                state,
                new System.Action<RoomPhase>(value => capturedRoomPhase = value),
                new System.Action<PlayerRoomState>(value => capturedPlayerState = value),
                new System.Action<NetworkConnectionState>(value => capturedConnectionState = value)
            });

            Assert.AreEqual(expectedRoomPhase, capturedRoomPhase);
            Assert.AreEqual(expectedPlayerState, capturedPlayerState);
            Assert.AreEqual(expectedConnectionState, capturedConnectionState);
        }

        /// <summary>
        /// [기능]: private 씬 완료 메서드를 호출하고 bool 결과를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 전용 public API 없이 완료 정책 소비를 검증합니다.
        /// </summary>
        private bool InvokeCompleteSceneTransition(int sceneIndex)
        {
            return (bool)InvokePrivateMethod("CompleteSceneTransition", sceneIndex);
        }

        /// <summary>
        /// [기능]: 지정한 private 메서드를 reflection으로 호출합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 수명주기 내부 계약 테스트의 중복 reflection 코드를 통합했습니다.
        /// </summary>
        private object InvokePrivateMethod(string methodName, params object[] arguments)
        {
            MethodInfo method = GetPrivateMethod(methodName);
            return method.Invoke(m_networkManager, arguments);
        }

        /// <summary>
        /// [기능]: NetworkManager의 지정한 private 메서드를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: reflection 메서드 조회와 존재 검증을 통합했습니다.
        /// </summary>
        private MethodInfo GetPrivateMethod(string methodName)
        {
            MethodInfo method = typeof(NetworkManager).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            return method;
        }

        /// <summary>
        /// [기능]: NetworkManager의 private 필드 값을 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 게이트 및 Runner 수명주기 상태 구성을 지원합니다.
        /// </summary>
        private void SetPrivateField(string fieldName, object value)
        {
            FieldInfo field = typeof(NetworkManager).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(m_networkManager, value);
        }

        /// <summary>
        /// [기능]: NetworkManager의 private 필드 값을 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 게이트 수명주기 결과를 관찰합니다.
        /// </summary>
        private T GetPrivateField<T>(string fieldName)
        {
            FieldInfo field = typeof(NetworkManager).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return (T)field.GetValue(m_networkManager);
        }

        #endregion

        #region 실패 사유 검증 (Failure Reason Validation)

        /// <summary>
        /// [기능]: Fusion 종료 사유가 로비 UI용 연결 실패 사유로 정확히 분류되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정원 초과, 시간 초과, 일반 거절의 분류 회귀 테스트를 추가했습니다.
        /// </summary>
        [TestCase(ShutdownReason.GameIsFull, NetConnectFailedReason.ServerFull)]
        [TestCase(ShutdownReason.MaxCcuReached, NetConnectFailedReason.ServerFull)]
        [TestCase(ShutdownReason.ConnectionTimeout, NetConnectFailedReason.Timeout)]
        [TestCase(ShutdownReason.OperationTimeout, NetConnectFailedReason.Timeout)]
        [TestCase(ShutdownReason.PhotonCloudTimeout, NetConnectFailedReason.Timeout)]
        [TestCase(ShutdownReason.ConnectionRefused, NetConnectFailedReason.ServerRefused)]
        public void MapShutdownReasonToConnectFailure_ReturnsExpectedReason(ShutdownReason shutdownReason, NetConnectFailedReason expectedReason)
        {
            MethodInfo mapMethod = typeof(NetworkManager).GetMethod("MapShutdownReasonToConnectFailure", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(mapMethod);

            object result = mapMethod.Invoke(null, new object[] { shutdownReason });

            Assert.AreEqual(expectedReason, result);
        }

        #endregion

        #region 신규 참가 승인 경계 검증 (Join Acceptance Boundary Validation)

        [Test]
        public void RoomAccessValidator_WhenPasswordIsEmpty_ReturnsNullConnectionToken()
        {
            IRoomAccessValidator validator = new RoomAccessValidator();

            byte[] token = validator.CreateConnectionToken(string.Empty);

            Assert.IsNull(token);
        }

        [Test]
        public void NetworkManager_WhenStartingRoomWithoutSceneTransition_DoesNotReportSceneTransition()
        {
            SetPrivateField("m_gameStartOperationState", 1);

            PropertyInfo property = typeof(NetworkManager).GetProperty(
                "IsSceneTransitionInProgress",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(property);
            Assert.IsFalse((bool)property.GetValue(m_networkManager));
        }

        [Test]
        public void NetworkManager_WhenGameStartIsInProgress_DefersShutdownRecovery()
        {
            MethodInfo method = typeof(NetworkManager).GetMethod(
                "ShouldDeferShutdownRecovery",
                BindingFlags.Static | BindingFlags.NonPublic);

            Assert.IsNotNull(method);
            Assert.IsTrue((bool)method.Invoke(null, new object[] { true }));
            Assert.IsFalse((bool)method.Invoke(null, new object[] { false }));
        }

        /// <summary>
        /// [기능]: 대기 상태에서 전환 게이트가 없고 비밀번호가 일치하면 연결 요청이 승인되는지 검증합니다.
        /// </summary>
        [Test]
        public void RoomSessionPolicy_WhenWaitingAndNoGate_WithValidPassword_AllowsConnection()
        {
            IRoomAccessValidator validator = new RoomAccessValidator();
            string passwordHash = validator.CreatePasswordHash("Secret123");
            byte[] validToken = validator.CreateConnectionToken("Secret123");

            bool result = RoomSessionPolicy.CanAcceptConnectRequest(
                isCurrentRunner: true,
                isServer: true,
                isSceneTransitionInProgress: false,
                authoritativeRoomPhase: RoomPhase.Waiting,
                token: validToken,
                expectedPasswordHash: passwordHash,
                validator: validator);

            Assert.IsTrue(result);
        }

        /// <summary>
        /// [기능]: 대기 상태여도 비밀번호가 불일치하면 연결 요청이 거부되는지 검증합니다.
        /// </summary>
        [Test]
        public void RoomSessionPolicy_WhenWaiting_WithWrongPassword_RefusesConnection()
        {
            IRoomAccessValidator validator = new RoomAccessValidator();
            string passwordHash = validator.CreatePasswordHash("Secret123");
            byte[] wrongToken = validator.CreateConnectionToken("WrongPassword");

            bool result = RoomSessionPolicy.CanAcceptConnectRequest(
                isCurrentRunner: true,
                isServer: true,
                isSceneTransitionInProgress: false,
                authoritativeRoomPhase: RoomPhase.Waiting,
                token: wrongToken,
                expectedPasswordHash: passwordHash,
                validator: validator);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 씬 전환 게이트가 점유되어 있으면 올바른 비밀번호라도 연결 요청이 거부되는지 검증합니다.
        /// </summary>
        [Test]
        public void RoomSessionPolicy_WhenSceneTransitionGateAcquired_RefusesConnection()
        {
            IRoomAccessValidator validator = new RoomAccessValidator();
            string passwordHash = validator.CreatePasswordHash("Secret123");
            byte[] validToken = validator.CreateConnectionToken("Secret123");

            bool result = RoomSessionPolicy.CanAcceptConnectRequest(
                isCurrentRunner: true,
                isServer: true,
                isSceneTransitionInProgress: true,
                authoritativeRoomPhase: RoomPhase.Waiting,
                token: validToken,
                expectedPasswordHash: passwordHash,
                validator: validator);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: LoadingGame 또는 InGame 진행 상태일 때 연결 요청이 즉시 거부되는지 검증합니다.
        /// </summary>
        [TestCase(RoomPhase.LoadingGame)]
        [TestCase(RoomPhase.InGame)]
        public void RoomSessionPolicy_WhenNotWaitingPhase_RefusesConnection(RoomPhase phase)
        {
            IRoomAccessValidator validator = new RoomAccessValidator();
            string passwordHash = validator.CreatePasswordHash("Secret123");
            byte[] validToken = validator.CreateConnectionToken("Secret123");

            bool result = RoomSessionPolicy.CanAcceptConnectRequest(
                isCurrentRunner: true,
                isServer: true,
                isSceneTransitionInProgress: false,
                authoritativeRoomPhase: phase,
                token: validToken,
                expectedPasswordHash: passwordHash,
                validator: validator);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 오래된(stale) Runner이거나 서버 권한이 없으면 연결 요청이 거부되는지 검증합니다.
        /// </summary>
        [Test]
        public void RoomSessionPolicy_WhenRunnerIsStaleOrNotServer_RefusesConnection()
        {
            IRoomAccessValidator validator = new RoomAccessValidator();

            // Stale runner (isCurrentRunner = false)
            Assert.IsFalse(RoomSessionPolicy.CanAcceptConnection(
                isCurrentRunner: false,
                isServer: true,
                isSceneTransitionInProgress: false,
                authoritativeRoomPhase: RoomPhase.Waiting));

            // Not server (isServer = false)
            Assert.IsFalse(RoomSessionPolicy.CanAcceptConnection(
                isCurrentRunner: true,
                isServer: false,
                isSceneTransitionInProgress: false,
                authoritativeRoomPhase: RoomPhase.Waiting));
        }

        /// <summary>
        /// [기능]: UpdateRoomPhase가 권위 진행 상태를 갱신하고, ClearSessionState가 대기 상태로 재설정하여 복귀 후 재허용되는지 검증합니다.
        /// </summary>
        [Test]
        public void NetworkManager_UpdateRoomPhase_UpdatesAuthoritativePhaseAndClearSessionResets()
        {
            InvokePrivateMethod("UpdateRoomPhase", RoomPhase.LoadingGame);
            Assert.AreEqual(RoomPhase.LoadingGame, GetPrivateField<RoomPhase>("m_authoritativeRoomPhase"));

            InvokePrivateMethod("UpdateRoomPhase", RoomPhase.InGame);
            Assert.AreEqual(RoomPhase.InGame, GetPrivateField<RoomPhase>("m_authoritativeRoomPhase"));

            InvokePrivateMethod("ClearSessionState");
            Assert.AreEqual(RoomPhase.Waiting, GetPrivateField<RoomPhase>("m_authoritativeRoomPhase"));
        }

        /// <summary>
        /// [기능]: NetworkManager의 CanAcceptConnectRequest가 stale Runner를 거절하는지 검증합니다.
        /// </summary>
        [Test]
        public void NetworkManager_CanAcceptConnectRequest_RejectsStaleRunner()
        {
            GameObject staleRunnerObject = new GameObject("StaleRunnerForConnect");
            NetworkRunner staleRunner = staleRunnerObject.AddComponent<NetworkRunner>();

            try
            {
                bool result = (bool)InvokePrivateMethod("CanAcceptConnectRequest", staleRunner, (byte[])null);
                Assert.IsFalse(result, "현재 등록된 Runner와 다른 stale Runner의 요청은 거절되어야 합니다.");
            }
            finally
            {
                Object.DestroyImmediate(staleRunnerObject);
            }
        }

        /// <summary>
        /// [기능]: NetworkManager에 CanAcceptConnectRequest 승인 메서드가 정의되어 있고 private으로 보호되는지 검증합니다.
        /// </summary>
        [Test]
        public void NetworkManager_HasCanAcceptConnectRequestPrivateMethod()
        {
            MethodInfo method = typeof(NetworkManager).GetMethod(
                "CanAcceptConnectRequest",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.IsNotNull(method, "OnConnectRequest 승인 로직을 전담하는 CanAcceptConnectRequest 메서드가 존재해야 합니다.");
            Assert.AreEqual(typeof(bool), method.ReturnType);
        }

        #endregion

        #region 씬 전환 동기 실패 복원 검증 (Scene Transition Failure Recovery Validation)

        /// <summary>
        /// [기능]: Runner가 유효할 때 동기 씬 로드 실패 복원이 이전 RoomPhase, 세션 IsOpen, 연결 상태를 복원하는지 검증합니다.
        /// </summary>
        [Test]
        public void TryRestoreSceneTransitionFailure_WhenRunnerValid_RestoresPreviousStates()
        {
            MethodInfo method = typeof(NetworkManager).GetMethod(
                "TryRestoreSceneTransitionFailure",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(method);

            RoomPhase restoredRoomPhase = RoomPhase.LoadingGame;
            NetworkConnectionState restoredConnectionState = NetworkConnectionState.LoadingGame;
            bool restoredIsOpen = false;

            bool result = (bool)method.Invoke(null, new object[]
            {
                true, // isCurrentRunnerValid
                RoomPhase.Waiting, // previousRoomPhase
                true, // previousIsOpen
                NetworkConnectionState.RoomWaiting, // previousConnectionState
                null, // playerSnapshots
                new Action<RoomPhase>(phase => restoredRoomPhase = phase),
                new Action<NetworkConnectionState>(state => restoredConnectionState = state),
                new Action<bool>(open => restoredIsOpen = open)
            });

            Assert.IsTrue(result);
            Assert.AreEqual(RoomPhase.Waiting, restoredRoomPhase);
            Assert.AreEqual(NetworkConnectionState.RoomWaiting, restoredConnectionState);
            Assert.IsTrue(restoredIsOpen);
        }

        /// <summary>
        /// [기능]: Runner가 유효하지 않을 때 동기 씬 로드 실패 복원이 실패(false)를 반환하고 복원 액션을 실행하지 않는지 검증합니다.
        /// </summary>
        [Test]
        public void TryRestoreSceneTransitionFailure_WhenRunnerInvalid_ReturnsFalseWithoutOpeningSession()
        {
            MethodInfo method = typeof(NetworkManager).GetMethod(
                "TryRestoreSceneTransitionFailure",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(method);

            bool wasSessionOpened = false;

            bool result = (bool)method.Invoke(null, new object[]
            {
                false, // isCurrentRunnerValid
                RoomPhase.Waiting,
                true,
                NetworkConnectionState.RoomWaiting,
                null,
                new Action<RoomPhase>(_ => { }),
                new Action<NetworkConnectionState>(_ => { }),
                new Action<bool>(open => wasSessionOpened = open)
            });

            Assert.IsFalse(result);
            Assert.IsFalse(wasSessionOpened);
        }

        /// <summary>
        /// [기능]: 씬 전환 게이트 획득 후 해제 시 다시 게이트를 정상 재획득할 수 있는지 검증합니다.
        /// </summary>
        [Test]
        public void SceneTransitionGate_WhenReleased_CanBeReacquired()
        {
            MethodInfo tryAcquire = typeof(NetworkManager).GetMethod("TryAcquireSceneTransitionGate", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo release = typeof(NetworkManager).GetMethod("ReleaseSceneTransitionGate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(tryAcquire);
            Assert.IsNotNull(release);

            // 첫 획득 성공
            bool firstAcquire = (bool)tryAcquire.Invoke(m_networkManager, null);
            Assert.IsTrue(firstAcquire);

            // 중복 획득 불가
            bool duplicateAcquire = (bool)tryAcquire.Invoke(m_networkManager, null);
            Assert.IsFalse(duplicateAcquire);

            // 해제
            release.Invoke(m_networkManager, null);

            // 재획득 성공
            bool reacquire = (bool)tryAcquire.Invoke(m_networkManager, null);
            Assert.IsTrue(reacquire);

            release.Invoke(m_networkManager, null);
        }

        /// <summary>
        /// [기능]: null이거나 despawn된 stale 플레이어는 복원 시 안전하게 무시되는지 검증합니다.
        /// </summary>
        [Test]
        public void TryRestoreSceneTransitionFailure_ExcludesStaleOrNullPlayers()
        {
            MethodInfo method = typeof(NetworkManager).GetMethod(
                "TryRestoreSceneTransitionFailure",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(method);

            var snapshots = new List<KeyValuePair<NetworkPlayerInfo, PlayerRoomState>>
            {
                new KeyValuePair<NetworkPlayerInfo, PlayerRoomState>(null, PlayerRoomState.Ready)
            };

            bool result = (bool)method.Invoke(null, new object[]
            {
                true,
                RoomPhase.Waiting,
                true,
                NetworkConnectionState.RoomWaiting,
                snapshots,
                new Action<RoomPhase>(_ => { }),
                new Action<NetworkConnectionState>(_ => { }),
                new Action<bool>(_ => { })
            });

            Assert.IsTrue(result, "null/stale 플레이어 스냅샷이 있어도 예외 없이 안전하게 완료되어야 합니다.");
        }

        #endregion
    }
}
