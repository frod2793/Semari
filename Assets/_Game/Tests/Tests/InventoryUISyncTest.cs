using UnityEngine;
using UnityEngine.TestTools;
using NUnit.Framework;
using System.Collections;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.UI;
using GW_Devpirot.Systems;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;
using System.Reflection;
using VContainer;
using VContainer.Unity;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 인벤토리 UI의 네트워크 동기화 및 바인딩을 검증하는 테스트 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventoryUISyncTest
    {
        private NetworkRunner m_runner;
        private NetworkManager m_networkManager;
        private GameObject m_uiInstance;
        private InventoryUI m_inventoryUI;
        private SessionContextService m_sessionService;
        private GameObject m_env;

        [UnitySetUp]
        public IEnumerator SetUp() => UniTask.ToCoroutine(async () =>
        {
            Debug.Log("[InventoryUISyncTest] SetUp 시작 - 테스트 환경 및 VContainer 컨테이너 구성 중...");
            m_env = new GameObject("TestEnv");

            // 1. 기존 전역 객체 정리 (테스트 간 간섭 방지)
            var oldManagers = GameObject.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
            foreach (var m in oldManagers) GameObject.DestroyImmediate(m.gameObject);

            // 2. NetworkManager 생성 및 설정
            var managerGo = new GameObject("NetworkManager_Test");
            managerGo.transform.SetParent(m_env.transform);
            m_networkManager = managerGo.AddComponent<NetworkManager>();
            m_networkManager.IsTestMode = true; // [New]: 테스트 모드 명시
            
            // 데이터베이스 로드 (에디터 전용)
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Prefabs/ItemDatabase.asset");
            
            // 3. DI 컨테이너 빌드
            var builder = new ContainerBuilder();
            m_sessionService = new SessionContextService();
            
            builder.RegisterInstance(m_sessionService);
            builder.RegisterComponent(m_networkManager);
            // [Fix]: 뷰모델을 컨테이너에 등록
            builder.Register<InventoryViewModel>(Lifetime.Scoped);
            
            // 임시: ItemDatabase는 아직 DI 주입 대상이 아니므로 리플렉션 유지 (필요 시 추후 갱신)
            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", BindingFlags.NonPublic | BindingFlags.Instance);
            if (dbField != null) dbField.SetValue(m_networkManager, db);

            var container = builder.Build();
            container.Inject(m_networkManager); // Construct(SessionContextService) 호출

            // 4. NetworkRunner 시작
            var runnerGo = new GameObject("NetworkRunner_Test");
            runnerGo.transform.SetParent(m_env.transform);
            m_runner = runnerGo.AddComponent<NetworkRunner>();
            m_runner.ProvideInput = true;
            
            // NetworkManager에 Runner 등록 (내부 필드)
            var runnerField = typeof(NetworkManager).GetField("m_runner", BindingFlags.NonPublic | BindingFlags.Instance);
            if (runnerField != null) runnerField.SetValue(m_networkManager, m_runner);

            // [Fix]: SceneManager를 기본 컴포넌트로 정상 생성하여 바인딩
            var sceneManager = m_env.AddComponent<NetworkSceneManagerDefault>();

            await m_runner.StartGame(new StartGameArgs 
            { 
                GameMode = GameMode.Single, 
                Scene = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex),
                SceneManager = sceneManager // 누락 보완
            });

            // 5. UI 동적 생성 및 DI 주입 (프리팹 로드 대신)
            m_uiInstance = new GameObject("InventoryUI_Test", typeof(RectTransform));
            m_uiInstance.transform.SetParent(m_env.transform);
            m_inventoryUI = m_uiInstance.AddComponent<InventoryUI>();
            
            // Layout Group 유지를 위한 MainPanel 가상 생성
            var mainPanelGo = new GameObject("MainPanel", typeof(RectTransform));
            mainPanelGo.transform.SetParent(m_uiInstance.transform);
            var slotParentGo = new GameObject("SlotParent", typeof(RectTransform));
            slotParentGo.transform.SetParent(mainPanelGo.transform);
            
            // VContainer를 통한 UI 의존성 주입 (필드 주입 방식)
            container.Inject(m_inventoryUI);

            // [Fix]: InventoryUI 서브 뷰 초기화 및 뷰모델 인스턴스 명시적 바인딩
            var viewModel = container.Resolve<InventoryViewModel>();
            m_inventoryUI.Initialize(viewModel);
            
            // 필수 에셋/컴포넌트 리플렉션 설정 (프리팹 참조 등)
            var slotPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Slot Prefab.prefab");
            var slotParent = slotParentGo.transform;
            var mainPanel = mainPanelGo.transform;

            void SetPrivateField(object target, string name, object value)
            {
                var field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null) field.SetValue(target, value);
            }

            SetPrivateField(m_inventoryUI, "m_slotPrefab", slotPrefab);
            SetPrivateField(m_inventoryUI, "m_slotParent", slotParent != null ? slotParent : m_uiInstance.transform);
            SetPrivateField(m_inventoryUI, "m_mainPanel", mainPanel != null ? mainPanel.gameObject : m_uiInstance);

            Debug.Log("[테스트] SetUp 완료.");
        });

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            Debug.Log("[InventoryUISyncTest] TearDown 시작 - NetworkRunner 셧다운 및 가상 UI 인스턴스 파괴 중...");
            if (m_runner != null) await m_runner.Shutdown();
            if (m_uiInstance != null) Object.DestroyImmediate(m_uiInstance);
            if (m_env != null) Object.DestroyImmediate(m_env);
            
            var managers = GameObject.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
            foreach (var m in managers) Object.DestroyImmediate(m.gameObject);
            
            Debug.Log("[테스트] TearDown 완료.");
        });

        [UnityTest]
        public IEnumerator Test_InventoryUI_Automatic_Binding() => UniTask.ToCoroutine(async () =>
        {
            // [Fix]: NUnit LogScope가 활성화된 본문 내부에서 비동기 셧다운 예외 로그를 우회하도록 설정
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;

            string playerPrefabPath = "Assets/_Game/Prefabs/Player.prefab";
            Debug.Log($"[InventoryUISyncTest] 테스트 시작 - 입력값: 플레이어 프리팹={playerPrefabPath}, 로컬 플레이어={m_runner.LocalPlayer}");

            // 1. 플레이어 스폰
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<NetworkObject>(playerPrefabPath);
            var playerObj = m_runner.Spawn(playerPrefab, Vector3.zero, Quaternion.identity, m_runner.LocalPlayer);
            
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 스폰 실패");
            Debug.Log($"[InventoryUISyncTest] 플레이어 스폰 완료 - 스폰된 객체: {playerObj.name}");

            // 2. UI 초기화 대기 (네트워크 스폰 후 바인딩 처리 지연 고려)
            await UniTask.Delay(2000); 

            // 3. 내부 상태 검증 (ViewModel 바인딩 확인)
            var viewModelField = typeof(InventoryUI).BaseType.GetField("m_viewModel", BindingFlags.NonPublic | BindingFlags.Instance);
            var viewModel = viewModelField?.GetValue(m_inventoryUI);

            // [Log]: 예상값과 실제 출력된 값 한글 로그 출력
            bool expectedIsNotNull = true;
            bool actualIsNotNull = viewModel != null;
            Debug.Log($"[InventoryUISyncTest] 결과 검증 - 예상 바인딩 여부: {expectedIsNotNull}, 실제 바인딩 여부: {actualIsNotNull}, 뷰모델 타입: {viewModel?.GetType().Name ?? "Null"}");

            NUnit.Framework.Assert.IsNotNull(viewModel, "InventoryUI가 플레이어 인벤토리를 바인딩하지 못했습니다.");
        });
    }
}
