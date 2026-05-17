using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using NUnit.Framework;
using GW_Devpirot.Systems;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
#if UNITY_EDITOR
using UnityEditor;
#endif
namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 인벤토리의 핵심 비즈니스 로직(우선순위, 스택, 순환 탐색)을 정밀하게 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventoryLogicPrecisionTest
    {
        private NetworkRunner m_runner;
        private PlayerInventory m_inventory;
        private GameObject m_env;

        [UnitySetUp]
        public IEnumerator SetUp() => UniTask.ToCoroutine(async () =>
        {
            m_env = new GameObject("TestEnv");
            
            // 1. Mock NetworkManager & VContainer Setup
            var nmGO = new GameObject("NetworkManager");
            nmGO.transform.SetParent(m_env.transform);
            var nm = nmGO.AddComponent<NetworkManager>();
            
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new SessionContextService()); // 세션 서비스 추가
            builder.RegisterComponent(nm);
            var container = builder.Build();
            container.Inject(nm); // 의존성 주입 (Construct 호출)

            // 2. NetworkRunner 시작 (Single 모드)
            m_runner = m_env.AddComponent<NetworkRunner>();
            var result = await m_runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single,
                SceneManager = m_env.AddComponent<NetworkSceneManagerDefault>()
            });

            if (!result.Ok)
            {
                NUnit.Framework.Assert.Fail($"Runner 시작 실패: {result.ShutdownReason}");
            }

            // 3. Player 프리팹 로드 및 스폰
            NetworkObject playerPrefab = null;
#if UNITY_EDITOR
            playerPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/Player.prefab");
#endif
            if (playerPrefab == null)
            {
                NUnit.Framework.Assert.Fail("Player 프리팹을 로드할 수 없습니다. 경로를 확인하세요: Assets/_Game/Prefabs/Player.prefab");
            }

            var obj = m_runner.Spawn(playerPrefab);
            m_inventory = obj.GetComponent<PlayerInventory>();
            
            // 의존성 주입 (NetworkManager 등)
            container.Inject(m_inventory);

            // 초기화 대기
            await UniTask.DelayFrame(1);
        });

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_runner != null) m_runner.Shutdown();
            
            // DontDestroyOnLoad로 인한 유출 방지
            var managers = Object.FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var nm in managers)
            {
                Object.DestroyImmediate(nm.gameObject);
            }

            if (m_env != null) Object.DestroyImmediate(m_env);
            yield return null;
        }

        /// <summary>
        /// [시나리오]: 인벤토리가 비어있을 때, 현재 선택된 슬롯에 아이템이 우선적으로 들어가는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_01_Priority_Slot_Assignment() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            int selectedSlot = 3;
            m_inventory.SelectedSlotIndex = selectedSlot;
            await UniTask.DelayFrame(1); // 동기화 대기

            // [Act]
            m_inventory.Internal_AddItem(200, 1);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(200, m_inventory.Items[selectedSlot].ItemID, 
                $"슬롯 {selectedSlot}에 아이템이 우선적으로 추가되어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 동일한 ID의 아이템을 추가할 때, 기존 슬롯에 수량이 합산되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_02_Stacking_Logic() => UniTask.ToCoroutine(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            int itemId = 200;
            m_inventory.Internal_AddItem(itemId, 5);
            
            // [Act]
            m_inventory.Internal_AddItem(itemId, 10);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(15, m_inventory.Items[0].Amount, 
                "동일 아이템은 새 슬롯을 차지하지 않고 기존 슬롯에 합산되어야 합니다.");
            NUnit.Framework.Assert.IsTrue(m_inventory.Items[1].IsEmpty, "두 번째 슬롯은 비어있어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 선택된 슬롯 이후에 빈자리가 없을 경우, 인덱스 0부터 다시 탐색(순환)하여 빈자리를 찾는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_03_WrapAround_Search() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            // 슬롯 1번만 비우고 나머지 0, 2~19번 슬롯을 모두 채움
            for (int i = 0; i < 20; i++)
            {
                if (i == 1) continue;
                m_inventory.Items.Set(i, new InventoryItem { ItemID = 999, Amount = 1 });
            }
            
            // 15번 슬롯 선택 (이후 16~19번은 이미 가득 찬 상태)
            m_inventory.SelectedSlotIndex = 15;
            await UniTask.DelayFrame(1);

            // [Act]
            m_inventory.Internal_AddItem(200, 1);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(200, m_inventory.Items[1].ItemID, 
                "15~19번 슬롯이 가득 찼으므로 다시 앞쪽의 1번 슬롯을 찾아야 합니다.");
        });

        /// <summary>
        /// [시나리오]: ItemID가 같더라도 RecoveryCount가 다르면 별도의 아이템 스택으로 취급되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_04_Recovery_Count_Isolation() => UniTask.ToCoroutine(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            int itemId = 200;
            m_inventory.Internal_AddItem(itemId, 1, recoveryCount: 0);
            
            // [Act]
            m_inventory.Internal_AddItem(itemId, 1, recoveryCount: 1);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(0, m_inventory.Items[0].RecoveryCount);
            NUnit.Framework.Assert.AreEqual(1, m_inventory.Items[1].RecoveryCount, 
                "RecoveryCount가 다르면 별개의 슬롯을 점유해야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 인벤토리가 완전히 가득 찼을 때, 아이템 추가가 무시되고 기존 상태가 유지되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_05_Full_Inventory_Boundary() => UniTask.ToCoroutine(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            for (int i = 0; i < 20; i++)
            {
                m_inventory.Items.Set(i, new InventoryItem { ItemID = i + 1, Amount = 1 });
            }

            // [Act]
            m_inventory.Internal_AddItem(999, 1);

            // [Assert]
            for (int i = 0; i < 20; i++)
            {
                NUnit.Framework.Assert.AreNotEqual(999, m_inventory.Items[i].ItemID, "가득 찬 인벤토리에는 새로운 아이템이 추가되어서는 안 됩니다.");
            }
        });
    }
}
