using System.Collections;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Systems;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: NetworkManager와 SessionContextService 간의 DI 통합 및 닉네임 동기화를 검증하는 PlayMode 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkManagerNicknameSyncTest
    {
        private NetworkRunner m_runner;
        private NetworkManager m_networkManager;
        private SessionContextService m_sessionService;
        private IObjectResolver m_container;
        private GameObject m_env;

        [UnitySetUp]
        public IEnumerator SetUp() => UniTask.ToCoroutine(async () =>
        {
            m_env = new GameObject("TestEnv");
            
            // 1. DI 설정
            var builder = new ContainerBuilder();
            m_sessionService = new SessionContextService();
            
            var nmGo = new GameObject("NetworkManager");
            nmGo.transform.SetParent(m_env.transform);
            m_networkManager = nmGo.AddComponent<NetworkManager>();
            
            builder.RegisterInstance(m_sessionService);
            builder.RegisterComponent(m_networkManager);
            
            m_container = builder.Build();
            
            // 2. 의존성 주입 (Construct 호출 유도)
            m_container.Inject(m_networkManager);

            // 3. NetworkRunner 시작
            m_runner = m_env.AddComponent<NetworkRunner>();
            await m_runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single
            });
        });

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            if (m_runner != null) await m_runner.Shutdown();
            if (m_env != null) Object.DestroyImmediate(m_env);
            
            // 잔여 인스턴스 정리
            var managers = Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var nm in managers) Object.DestroyImmediate(nm.gameObject);
        });

        /// <summary>
        /// [시나리오]: NetworkManager.LocalNickname을 설정하면 SessionContextService에 동기화되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_001_NetworkManager_Writes_To_SessionService() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            string testName = "SyncUser_001";

            // [Act]
            m_networkManager.LocalNickname = testName;

            // [Assert]
            NUnit.Framework.Assert.AreEqual(testName, m_sessionService.LocalSession.Nickname, "NetworkManager에서 설정한 닉네임이 세션 서비스에 반영되어야 합니다.");
            await UniTask.CompletedTask;
        });

        /// <summary>
        /// [시나리오]: SessionContextService에서 닉네임을 설정하면 NetworkManager.LocalNickname이 이를 반영하는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_002_NetworkManager_Reads_From_SessionService() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            string testName = "SyncUser_002";

            // [Act]
            m_sessionService.SetLocalNickname(testName);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(testName, m_networkManager.LocalNickname, "세션 서비스에서 설정한 닉네임이 NetworkManager를 통해 조회되어야 합니다.");
            await UniTask.CompletedTask;
        });
    }
}
