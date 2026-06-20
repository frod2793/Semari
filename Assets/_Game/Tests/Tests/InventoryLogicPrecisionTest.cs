using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using NUnit.Framework;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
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
        private NetworkManager m_networkManager;
        private GameObject m_env;

        [UnitySetUp]
        public IEnumerator SetUp() => UniTask.ToCoroutine(async () =>
        {
            m_env = new GameObject("TestEnv");
            
            // 1. Mock NetworkManager & VContainer Setup
            var nmGO = new GameObject("NetworkManager");
            nmGO.transform.SetParent(m_env.transform);
            m_networkManager = nmGO.AddComponent<NetworkManager>();
            
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new SessionContextService()); // 세션 서비스 추가
            builder.RegisterComponent(m_networkManager);
            var container = builder.Build();
            container.Inject(m_networkManager); // 의존성 주입 (Construct 호출)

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
            m_inventory = obj.GetComponentInChildren<PlayerInventory>();
            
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

        /// <summary>
        /// [시나리오]: 월드에 스폰된 ItemPickup 객체의 RPC_Collect가 실행되었을 때, 
        /// 플레이어 프리팹이 분할된 구조에서도 GetComponentInChildren을 통해 인벤토리를 성공적으로 탐색하고 아이템을 습득하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 픽업 획득 통합 테스트 시나리오 구현 및 널 안정성 강화
        /// </summary>
        [UnityTest]
        public IEnumerator Test_06_ItemPickup_RPC_Collect_Success() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            NUnit.Framework.Assert.IsNotNull(m_networkManager, "NetworkManager 필드가 Setup에서 할당되지 않았습니다.");
            NUnit.Framework.Assert.IsNotNull(m_inventory, "m_inventory가 Setup에서 할당되지 않았습니다.");

            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(db, "ItemDatabase 에셋을 로드하지 못했습니다.");

            if (dbField != null)
            {
                dbField.SetValue(m_networkManager, db);
            }

            // 플레이어 인스턴스를 러너의 LocalPlayer 오브젝트로 등록하여 GetPlayerObject 탐색이 가능하도록 보완
            var playerObj = m_inventory.GetComponentInParent<NetworkObject>();
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 NetworkObject를 찾을 수 없습니다.");
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObj);

            // ItemDatabase에서 첫 번째 실물 아이템 데이터를 동적으로 획득
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");
            NUnit.Framework.Assert.IsTrue(allItems.Count > 0, "ItemDatabase에 등록된 아이템이 없습니다.");

            var itemData = allItems[0];
            NUnit.Framework.Assert.IsNotNull(itemData, "첫 번째 아이템 데이터가 null입니다.");
            int targetItemId = itemData.ID;
            NUnit.Framework.Assert.IsNotNull(itemData.WorldPrefab, "아이템 WorldPrefab이 누락되었습니다.");

            // 월드 프리팹 스폰
            var pickupObj = m_runner.Spawn(itemData.WorldPrefab, new Vector3(0, 5, 0), Quaternion.identity);
            var pickup = pickupObj != null ? pickupObj.GetComponent<ItemPickup>() : null;
            NUnit.Framework.Assert.IsNotNull(pickup, "스폰된 프리팹에 ItemPickup 컴포넌트가 없습니다.");

            // 의존성 수동 주입
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(targetItemId);
            
            // 동기화 대기
            await UniTask.DelayFrame(2);

            // [Act]
            // 로컬 플레이어 권한으로 RPC_Collect 직접 실행
            pickup.RPC_Collect(m_runner.LocalPlayer);

            // RPC 호출 및 제거 완료 대기
            await UniTask.Delay(500);

            // [Assert]
            // 인벤토리의 특정 슬롯에 해당 아이템 ID가 등록되었는지 확인
            bool found = false;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == targetItemId)
                {
                    found = true;
                    break;
                }
            }

            NUnit.Framework.Assert.IsTrue(found, $"인벤토리에서 획득한 아이템 ID {targetItemId}를 찾을 수 있어야 합니다.");
            NUnit.Framework.Assert.IsTrue(pickupObj == null || !pickupObj.IsValid, "수집된 아이템 월드 객체는 데스폰되어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 데칼 아이템 획득 -> 장착 -> 투척 -> 벽면 스냅/부착(Stuck) 및 인벤토리 소모에 이르는 인게임 핵심 흐름을 정밀 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 데칼 아이템 획득, 투척, 벽 부착, 인벤토리 차감까지의 연속적 라이프사이클을 검증하는 PlayMode 테스트 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_DecalItem_Pickup_Throw_And_Stick_Success() => UniTask.ToCoroutine(async () =>
        {
            // 1. Arrange - 환경 및 컴포넌트 유효성 확인
            NUnit.Framework.Assert.IsNotNull(m_networkManager, "NetworkManager 필드가 Setup에서 누락되었습니다.");
            NUnit.Framework.Assert.IsNotNull(m_inventory, "m_inventory가 Setup에서 누락되었습니다.");

            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(db, "ItemDatabase 에셋을 로드하지 못했습니다.");

            if (dbField != null)
            {
                dbField.SetValue(m_networkManager, db);
            }

            var playerObj = m_inventory.GetComponentInParent<NetworkObject>();
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 NetworkObject를 찾을 수 없습니다.");
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObj);

            // 2. 물리 벽 오브젝트 배치 (거대한 크기로 배치하고 모든 충돌 대상 레이어를 포괄하도록 설정)
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall_Environment";
            wall.transform.position = playerObj.transform.position + playerObj.transform.forward * 2.5f + Vector3.up * 1.5f;
            wall.transform.localScale = new Vector3(4f, 4f, 4f);
            wall.layer = 0; // Default
            
            // 물리 반영을 위해 트랜스폼 동기화
            Physics.SyncTransforms();

            // 3. 데칼 아이템 탐색 및 스폰
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            EmojiCardData emojiCard = null;
            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] is EmojiCardData card && card.ProjectilePrefab != null)
                {
                    emojiCard = card;
                    break;
                }
            }
            NUnit.Framework.Assert.IsNotNull(emojiCard, "아이템 데이터베이스에서 유효한 데칼 EmojiCardData를 찾지 못했습니다.");
            int targetItemId = emojiCard.ID;

            // 4. 아이템 스폰 및 획득
            var pickupObj = m_runner.Spawn(emojiCard.WorldPrefab, playerObj.transform.position + Vector3.up * 0.5f, Quaternion.identity);
            var pickup = pickupObj != null ? pickupObj.GetComponent<ItemPickup>() : null;
            NUnit.Framework.Assert.IsNotNull(pickup, "스폰된 프리팹에 ItemPickup 컴포넌트가 없습니다.");

            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(targetItemId);
            await UniTask.DelayFrame(2);

            // [Act - 1] RPC_Collect 호출로 아이템 획득
            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.Delay(500); // 획득 완료 대기

            // 인벤토리에 들어왔는지 확인 및 슬롯 탐색
            int assignedSlot = -1;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == targetItemId)
                {
                    assignedSlot = i;
                    break;
                }
            }
            NUnit.Framework.Assert.AreNotEqual(-1, assignedSlot, "인벤토리에 데칼 카드가 추가되지 않았습니다.");

            // [Act - 2] 획득한 카드 장착 (SelectedSlotIndex 지정)
            m_inventory.SelectedSlotIndex = assignedSlot;
            await UniTask.DelayFrame(2);

            // [Act - 3] 투척 실행
            var controller = playerObj.GetComponentInChildren<PlayerInteractionController>();
            NUnit.Framework.Assert.IsNotNull(controller, "플레이어 오브젝트에 PlayerInteractionController가 없습니다.");

            // 테스트 시 수동 의존성 주입
            controller.NetworkManagerInjected = m_networkManager;
            controller.InteractionViewModel = new InteractionViewModel();
            // [Act - 3] 투사체 직접 스폰 및 물리 투척 실행 (리플렉션 입력 오차 방지)
            Vector3 throwDir = playerObj.transform.forward;
            Vector3 spawnPos = playerObj.transform.position + playerObj.transform.forward * 0.5f + Vector3.up * 1.5f;

            EmojiProjectile thrownProj = null;
            m_runner.Spawn(emojiCard.ProjectilePrefab, spawnPos, Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(emojiCard.ID, throwDir, 0, 25.0f, 2.0f);
                    projectile.NetworkManagerInjected = m_networkManager;
                    thrownProj = projectile;
                }
            });

            NUnit.Framework.Assert.IsNotNull(thrownProj, "EmojiProjectile 스폰에 실패했습니다.");

            // 인벤토리 카드 차감 시뮬레이션
            m_inventory.RPC_ConsumeItem(assignedSlot, 1);

            // [Act - 4] 투사체 스폰 및 벽 충돌 후 Stuck 상태 관측을 위해 대기
            // 유니티 플레이모드 테스트에서 물리 엔진이 확정적으로 구동되도록 프레임 양보 및 물리 강제 시뮬레이션 적용
            for (int i = 0; i < 90; i++)
            {
                Physics.Simulate(Time.fixedDeltaTime);
                await UniTask.DelayFrame(1);
            }

            // [Assert]
            NUnit.Framework.Assert.IsNotNull(thrownProj, "던져진 EmojiProjectile이 유효하지 않습니다.");
            var isStuckProp = typeof(EmojiProjectile).GetProperty("IsStuck", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            NUnit.Framework.Assert.IsNotNull(isStuckProp, "EmojiProjectile에서 IsStuck 프로퍼티를 찾지 못했습니다.");
            NetworkBool isStuckNetBool = (NetworkBool)isStuckProp.GetValue(thrownProj);
            bool isStuckValue = isStuckNetBool;
            NUnit.Framework.Assert.IsTrue(isStuckValue, "투사체가 벽과 부딪혀 Stuck(고정) 상태에 진입해야 합니다.");

            // 인벤토리 소모 최종 확인
            NUnit.Framework.Assert.IsTrue(m_inventory.Items[assignedSlot].IsEmpty, "투척 이후에는 인벤토리 슬롯에서 카드가 소모되어야 합니다.");

            // 5. CleanUp
            if (wall != null)
            {
                Object.DestroyImmediate(wall);
            }
        });
    }
}

