using UnityEngine;
using UnityEngine.TestTools;
using NUnit.Framework;
using System.Collections;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.UI;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;
using System.Reflection;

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

        [UnitySetUp]
        public IEnumerator SetUp() => UniTask.ToCoroutine(async () =>
        {
            Debug.Log("[테스트] SetUp 시작...");

            // 1. 기존 전역 객체 정리 (테스트 간 간섭 방지)
            var oldManagers = GameObject.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
            foreach (var m in oldManagers) GameObject.DestroyImmediate(m.gameObject);

            // 2. NetworkManager 생성 및 설정
            var managerGo = new GameObject("NetworkManager_Test");
            m_networkManager = managerGo.AddComponent<NetworkManager>();
            
            // ItemDatabase 필드 주입
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Prefabs/ItemDatabase.asset");
            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", BindingFlags.NonPublic | BindingFlags.Instance);
            if (dbField != null) dbField.SetValue(m_networkManager, db);

            // 3. NetworkRunner 생성 및 시작
            var runnerGo = new GameObject("NetworkRunner_Test");
            m_runner = runnerGo.AddComponent<NetworkRunner>();
            m_runner.ProvideInput = true;
            
            // NetworkManager에 Runner 등록
            var runnerField = typeof(NetworkManager).GetField("m_runner", BindingFlags.NonPublic | BindingFlags.Instance);
            if (runnerField != null) runnerField.SetValue(m_networkManager, m_runner);

            var startArgs = new StartGameArgs 
            { 
                GameMode = GameMode.Single, 
                Scene = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex) 
            };
            await m_runner.StartGame(startArgs);
            Debug.Log("[테스트] NetworkRunner 시작 완료.");

            // 4. UI 프리팹 인스턴스화
            var uiPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/InventoryUI.prefab");
            m_uiInstance = Object.Instantiate(uiPrefab);
            m_inventoryUI = m_uiInstance.GetComponent<InventoryUI>();

            // 5. UI 의존성 주입 (리플렉션)
            var slotPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Slot Prefab.prefab");
            
            void SetPrivateField(object target, string name, object value)
            {
                var field = target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(target, value);
                    Debug.Log($"[테스트] 필드 주입: {name}");
                }
            }

            SetPrivateField(m_inventoryUI, "m_networkManagerInjected", m_networkManager);
            SetPrivateField(m_inventoryUI, "m_slotPrefab", slotPrefab);
            
            var slotParent = m_uiInstance.transform.Find("MainPanel/SlotParent");
            SetPrivateField(m_inventoryUI, "m_slotParent", slotParent != null ? slotParent : m_uiInstance.transform);
            
            var mainPanel = m_uiInstance.transform.Find("MainPanel");
            SetPrivateField(m_inventoryUI, "m_mainPanel", mainPanel != null ? mainPanel.gameObject : m_uiInstance);

            Debug.Log("[테스트] SetUp 완료.");
        });

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            if (m_runner != null)
            {
                await m_runner.Shutdown();
            }
            if (m_uiInstance != null) Object.DestroyImmediate(m_uiInstance);
            
            var managers = GameObject.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
            foreach (var m in managers) Object.DestroyImmediate(m.gameObject);
            
            Debug.Log("[테스트] TearDown 완료.");
        });

        [UnityTest]
        public IEnumerator Test_InventoryUI_Automatic_Binding() => UniTask.ToCoroutine(async () =>
        {
            // 1. 플레이어 스폰
            var playerPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/PlayerPrefab.prefab");
            var player = m_runner.Spawn(playerPrefab, Vector3.zero, Quaternion.identity, m_runner.LocalPlayer);
            
            // Input Authority 설정 확인
            NUnit.Framework.Assert.IsNotNull(player, "플레이어 스폰 실패");
            Debug.Log($"[테스트] 플레이어 스폰 성공: {player.name}");

            // 2. UI 초기화 대기 (비동기 루틴 완료 시간 확보)
            Debug.Log("[테스트] UI 초기화 대기 중 (2초)...");
            await UniTask.Delay(2000); 

            // 3. 내부 상태 검증 (리플렉션 사용)
            var viewModelField = typeof(InventoryUI).GetField("m_viewModel", BindingFlags.NonPublic | BindingFlags.Instance);
            var viewModel = viewModelField?.GetValue(m_inventoryUI);

            NUnit.Framework.Assert.IsNotNull(viewModel, "InventoryUI가 플레이어 인벤토리를 바인딩하지 못했습니다. (ViewModel is null)");
            
            Debug.Log("[테스트] 검증 성공: ViewModel 바인딩 확인됨.");
        });
    }
}
