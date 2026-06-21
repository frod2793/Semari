using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 방 비밀번호 생성, 조인 검증 및 4인 제한 규칙을 검증하는 PlayMode 자동화 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkRoomLockAndJoinTest
    {
        private NetworkRunner m_runner;
        private NetworkManager m_networkManager;
        private SessionContextService m_sessionService;
        private LobbyViewModel m_viewModel;
        private LobbyUIModel m_model;
        private LoadingPanelViewModel m_loadingViewModel;
        private RoomWaitingPanelViewModel m_roomWaitingViewModel;
        private IObjectResolver m_container;
        private GameObject m_env;

        [UnitySetUp]
        public IEnumerator SetUp() => UniTask.ToCoroutine(async () =>
        {
            Debug.Log("[NetworkRoomLockAndJoinTest] SetUp 시작 - 테스트 환경 구성 중...");
            m_env = new GameObject("TestEnv_LockAndJoin");

            // 1. DI 빌더 설정
            var builder = new ContainerBuilder();
            m_sessionService = new SessionContextService();
            m_model = new LobbyUIModel();

            // 임시 가상 로딩 및 대기 뷰모델 생성
            m_loadingViewModel = new LoadingPanelViewModel(); // [Fix]: 인자 없는 기본 생성자 호출
            m_roomWaitingViewModel = new RoomWaitingPanelViewModel(null, m_sessionService);

            var nmGo = new GameObject("NetworkManager");
            nmGo.transform.SetParent(m_env.transform);
            m_networkManager = nmGo.AddComponent<NetworkManager>();
            m_networkManager.IsTestMode = true; // 테스트 시 씬 전환 차단

            builder.RegisterInstance(m_sessionService);
            builder.RegisterComponent(m_networkManager);

            m_container = builder.Build();
            m_container.Inject(m_networkManager);

            // 2. 메인 뷰모델 구성
            m_viewModel = new LobbyViewModel(m_model, m_networkManager, m_loadingViewModel, m_roomWaitingViewModel);

            // 3. NetworkRunner 가동
            m_runner = m_env.AddComponent<NetworkRunner>();
            var sceneManager = m_env.AddComponent<NetworkSceneManagerDefault>();

            await m_runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single,
                SceneManager = sceneManager
            });
        });

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            Debug.Log("[NetworkRoomLockAndJoinTest] TearDown 시작 - 리소스 정리 중...");
            
            if (m_viewModel != null)
            {
                m_viewModel.Dispose();
            }

            if (m_runner != null)
            {
                await m_runner.Shutdown();
            }

            if (m_env != null)
            {
                Object.DestroyImmediate(m_env);
            }

            var managers = Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < managers.Length; i++)
            {
                Object.DestroyImmediate(managers[i].gameObject);
            }
        });

        /// <summary>
        /// [시나리오]: 비밀번호가 탑재된 방을 생성했을 때 Session Properties에 기록되고 정원이 4명으로 제한되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-21
        /// </summary>
        [UnityTest]
        public IEnumerator Test_01_CreateRoom_WithPassword_Enforces_PlayerCount_Four() => UniTask.ToCoroutine(async () =>
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

            // [Arrange]
            string roomName = "SecretRoom_001";
            string password = "SecretPassword123";

            // [Act]
            m_viewModel.CreateRoom(roomName, password);
            await UniTask.Delay(System.TimeSpan.FromSeconds(1.5f)); // 세션 초기화 대기

            // [Assert]
            var session = m_networkManager.Runner.SessionInfo;
            NUnit.Framework.Assert.IsNotNull(session, "세션 생성이 정상적으로 완료되어야 합니다.");
            NUnit.Framework.Assert.AreEqual(4, session.MaxPlayers, "방 정원은 기본 4인 한도로 구성되어야 합니다.");

            bool hasPasswordProp = session.Properties.TryGetValue("Password", out var storedPwd);
            NUnit.Framework.Assert.IsTrue(hasPasswordProp, "세션 속성에 Password 키가 등록되어야 합니다.");
            NUnit.Framework.Assert.AreEqual(password, storedPwd.ToString(), "등록된 비밀번호 데이터가 세션 속성 값과 일치해야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 잘못된 비밀번호를 입력하고 조인 시도 시 진입이 강제 거부되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-21
        /// </summary>
        [UnityTest]
        public IEnumerator Test_02_JoinSession_WithWrongPassword_Fails() => UniTask.ToCoroutine(async () =>
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

            // [Arrange]
            string roomName = "SecretRoom_002";
            string correctPassword = "CorrectPassword";
            string wrongPassword = "WrongPassword";

            m_viewModel.CreateRoom(roomName, correctPassword);
            await UniTask.Delay(System.TimeSpan.FromSeconds(1.0f));

            var session = m_networkManager.Runner.SessionInfo;
            NUnit.Framework.Assert.IsNotNull(session, "세션 데이터 조회에 실패했습니다.");

            // [Act]
            m_viewModel.JoinSession(session, wrongPassword);
            await UniTask.DelayFrame(5);

            // [Assert]
            // 비밀번호 불일치 시 패널이 RoomWaiting으로 진행하지 않고 Main(혹은 Title)로 유지되거나 돌려보내져야 함
            NUnit.Framework.Assert.AreNotEqual(LobbyPanelType.RoomWaiting, m_viewModel.CurrentPanel, "잘못된 비밀번호 입력 시 대기방 패널로 진입해서는 안 됩니다.");
        });

        /// <summary>
        /// [시나리오]: 올바른 비밀번호를 입력하고 조인 시도 시 정상적으로 통과하여 4인 대기방에 안착하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-21
        /// </summary>
        [UnityTest]
        public IEnumerator Test_03_JoinSession_WithCorrectPassword_Succeeds() => UniTask.ToCoroutine(async () =>
        {
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

            // [Arrange]
            string roomName = "SecretRoom_003";
            string correctPassword = "PerfectPassword";

            m_viewModel.CreateRoom(roomName, correctPassword);
            await UniTask.Delay(System.TimeSpan.FromSeconds(1.0f));

            var session = m_networkManager.Runner.SessionInfo;
            NUnit.Framework.Assert.IsNotNull(session, "세션 데이터 조회에 실패했습니다.");

            // [Act]
            m_viewModel.JoinSession(session, correctPassword);
            await UniTask.Delay(System.TimeSpan.FromSeconds(0.5f)); // 동기화 완료 대기

            // [Assert]
            NUnit.Framework.Assert.AreEqual(LobbyPanelType.RoomWaiting, m_viewModel.CurrentPanel, "올바른 비밀번호 입력 시 성공적으로 대기실 패널에 도달해야 합니다.");
        });
    }
}
