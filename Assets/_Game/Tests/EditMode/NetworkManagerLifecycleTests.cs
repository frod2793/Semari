using System.Reflection;
using System.Threading;
using Fusion;
using Fusion.Sockets;
using GW_Devpirot.Network;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;
using LogType = UnityEngine.LogType;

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
    }
}
