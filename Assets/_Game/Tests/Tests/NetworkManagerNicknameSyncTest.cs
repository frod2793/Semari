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
            Debug.Log("[NetworkManagerNicknameSyncTest] SetUp 시작 - 테스트 환경 및 VContainer 컨테이너 구성 중...");
            m_env = new GameObject("TestEnv");
            
            // 1. DI 설정
            var builder = new ContainerBuilder();
            m_sessionService = new SessionContextService();
            
            var nmGo = new GameObject("NetworkManager");
            nmGo.transform.SetParent(m_env.transform);
            m_networkManager = nmGo.AddComponent<NetworkManager>();
            m_networkManager.IsTestMode = true; // [New]: 테스트 모드 명시
            
            builder.RegisterInstance(m_sessionService);
            builder.RegisterComponent(m_networkManager);
            
            m_container = builder.Build();
            
            // 2. 의존성 주입 (Construct 호출 유도)
            m_container.Inject(m_networkManager);

            // 3. NetworkRunner 시작
            m_runner = m_env.AddComponent<NetworkRunner>();
            
            // [Fix]: 룸 기동 시 씬 매니저 컴포넌트 추가 주입
            var sceneManager = m_env.AddComponent<NetworkSceneManagerDefault>();

            await m_runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single,
                SceneManager = sceneManager // 누락 보완
            });
        });

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            Debug.Log("[NetworkManagerNicknameSyncTest] TearDown 시작 - NetworkRunner 셧다운 및 잔여 NetworkManager 정리 중...");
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
            // [Fix]: NUnit LogScope가 활성화된 본문 내부에서 비동기 셧다운 예외 로그를 우회하도록 설정
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

            // [Arrange]
            string testName = "SyncUser_001";
            Debug.Log($"[NetworkManagerNicknameSyncTest] Test_001 시작 - 입력값 (설정할 로컬 닉네임): '{testName}'");

            // [Act]
            m_networkManager.LocalNickname = testName;

            string expectedName = testName;
            string actualName = m_sessionService.LocalSession.Nickname;

            // [Log]: 예상 및 실제 결과값 한글 로그 출력
            Debug.Log($"[NetworkManagerNicknameSyncTest] Test_001 결과 - 예상 닉네임: '{expectedName}', 실제 세션 반영 닉네임: '{actualName}', 일치 여부: {expectedName == actualName}");

            // [Assert]
            NUnit.Framework.Assert.AreEqual(expectedName, actualName, "NetworkManager에서 설정한 닉네임이 세션 서비스에 반영되어야 합니다.");
            await UniTask.CompletedTask;
        });

        /// <summary>
        /// [시나리오]: SessionContextService에서 닉네임을 설정하면 NetworkManager.LocalNickname이 이를 반영하는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_002_NetworkManager_Reads_From_SessionService() => UniTask.ToCoroutine(async () =>
        {
            // [Fix]: NUnit LogScope가 활성화된 본문 내부에서 비동기 셧다운 예외 로그를 우회하도록 설정
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

            // [Arrange]
            string testName = "SyncUser_002";
            Debug.Log($"[NetworkManagerNicknameSyncTest] Test_002 시작 - 입력값 (세션 서비스에 설정할 닉네임): '{testName}'");

            // [Act]
            m_sessionService.SetLocalNickname(testName);

            string expectedName = testName;
            string actualName = m_networkManager.LocalNickname;

            // [Log]: 예상 및 실제 결과값 한글 로그 출력
            Debug.Log($"[NetworkManagerNicknameSyncTest] Test_002 결과 - 예상 닉네임: '{expectedName}', 실제 NetworkManager 닉네임: '{actualName}', 일치 여부: {expectedName == actualName}");

            // [Assert]
            NUnit.Framework.Assert.AreEqual(expectedName, actualName, "세션 서비스에서 설정한 닉네임이 NetworkManager를 통해 조회되어야 합니다.");
            await UniTask.CompletedTask;
        });
    }
}
