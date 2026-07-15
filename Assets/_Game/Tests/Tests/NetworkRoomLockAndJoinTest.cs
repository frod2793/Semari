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
            m_model.IsTestMode = true;

            // 임시 가상 로딩 및 대기 뷰모델 생성
            m_loadingViewModel = new LoadingPanelViewModel(); // [Fix]: 인자 없는 기본 생성자 호출
            m_roomWaitingViewModel = new RoomWaitingPanelViewModel(null, m_sessionService);

            var nmGo = new GameObject("NetworkManager");
            nmGo.transform.SetParent(m_env.transform);
            m_networkManager = nmGo.AddComponent<NetworkManager>();
            m_networkManager.IsTestMode = true; // 테스트 시 씬 전환 차단

            builder.RegisterInstance(m_sessionService);
            builder.Register<NetworkConnectionStateModel>(Lifetime.Singleton);
            builder.Register<RoomAccessValidator>(Lifetime.Singleton).As<IRoomAccessValidator>();
            builder.RegisterComponent(m_networkManager);

            m_container = builder.Build();
            m_container.Inject(m_networkManager);

            // 2. 메인 뷰모델 구성
            m_viewModel = new LobbyViewModel(
                m_model,
                m_networkManager,
                m_loadingViewModel,
                m_roomWaitingViewModel,
                new QuickJoinPolicy());

            // 3. NetworkRunner는 실제 NetworkManager 경로로만 생성하여 중복 Runner 상태를 방지합니다.
            await UniTask.Yield();
        });

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            Debug.Log("[NetworkRoomLockAndJoinTest] TearDown 시작 - 리소스 정리 중...");
            
            if (m_viewModel != null)
            {
                m_viewModel.Dispose();
            }

            if (m_networkManager != null && m_networkManager.Runner != null)
            {
                NetworkRunner runner = m_networkManager.Runner;
                await runner.Shutdown();

                if (runner != null)
                {
                    Object.DestroyImmediate(runner.gameObject);
                }
            }

            if (m_env != null)
            {
                Object.DestroyImmediate(m_env);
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
            // [Arrange]
            string roomName = "SecretRoom_001";
            string password = "SecretPassword123";

            // [Act]
            m_viewModel.CreateRoom(roomName, password);
            await WaitForRoomReadyAsync(); // 세션 초기화 대기

            // [Assert]
            var session = m_networkManager.Runner.SessionInfo;
            NUnit.Framework.Assert.IsNotNull(session, "세션 생성이 정상적으로 완료되어야 합니다.");
            NUnit.Framework.Assert.AreEqual(4, session.MaxPlayers, "방 정원은 기본 4인 한도로 구성되어야 합니다.");

            bool hasPasswordProp = session.Properties.ContainsKey("Password");
            NUnit.Framework.Assert.IsFalse(hasPasswordProp, "비밀번호 원문은 공개 세션 속성에 저장되면 안 됩니다.");

            bool hasLockedProp = session.Properties.TryGetValue(RoomSessionPropertyKeys.IsLocked, out SessionProperty lockedProperty);
            NUnit.Framework.Assert.IsTrue(hasLockedProp, "잠금방 여부는 IsLocked 공개 속성으로 제공되어야 합니다.");
            NUnit.Framework.Assert.AreEqual(1, (int)lockedProperty, "비밀번호가 설정된 방은 잠금방으로 표시되어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 잘못된 비밀번호를 입력하고 조인 시도 시 진입이 강제 거부되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-21
        /// </summary>
        [Test]
        public void Test_02_JoinSession_WithWrongPassword_Fails()
        {
            // [Arrange]
            string correctPassword = "CorrectPassword";
            string wrongPassword = "WrongPassword";

            // [Act]
            RoomAccessValidator validator = new RoomAccessValidator();
            string passwordHash = validator.CreatePasswordHash(correctPassword);
            bool result = validator.Validate(validator.CreateConnectionToken(wrongPassword), passwordHash);

            // [Assert]
            // 비밀번호 불일치 시 판정 단계에서 접속을 거부해야 함
            NUnit.Framework.Assert.IsFalse(result, "잘못된 비밀번호 연결 토큰은 호스트가 거부해야 합니다.");
        }

        /// <summary>
        /// [시나리오]: 올바른 비밀번호를 입력하고 조인 시도 시 정상적으로 통과하여 4인 대기방에 안착하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-21
        /// </summary>
        [Test]
        public void Test_03_JoinSession_WithCorrectPassword_Succeeds()
        {
            // [Arrange]
            string correctPassword = "PerfectPassword";

            // [Act]
            RoomAccessValidator validator = new RoomAccessValidator();
            string passwordHash = validator.CreatePasswordHash(correctPassword);
            bool result = validator.Validate(validator.CreateConnectionToken(correctPassword), passwordHash);

            // [Assert]
            NUnit.Framework.Assert.IsTrue(result, "올바른 비밀번호 연결 토큰은 호스트 검증을 통과해야 합니다.");
        }

        /// <summary>
        /// [기능]: 실제 NetworkManager가 4인 세션 정보를 수신할 때까지 제한 시간 내에서 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 고정 지연으로 인한 비결정적 네트워크 테스트 실패를 제거했습니다.
        /// </summary>
        private async UniTask WaitForRoomReadyAsync()
        {
            float timeoutAt = Time.realtimeSinceStartup + 10.0f;

            while (Time.realtimeSinceStartup < timeoutAt)
            {
                NetworkRunner runner = m_networkManager.Runner;
                if (runner != null
                    && runner.IsRunning
                    && runner.SessionInfo != null
                    && runner.SessionInfo.MaxPlayers == 4)
                {
                    return;
                }

                await UniTask.Yield();
            }

            NUnit.Framework.Assert.Fail("10초 안에 4인 네트워크 세션이 준비되지 않았습니다.");
        }
    }
}
