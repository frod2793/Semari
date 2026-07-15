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
            m_networkManager.IsTestMode = true; // [New]: 테스트 모드 지정
            
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new SessionContextService()); // 세션 서비스 추가
            builder.Register<LinearCarryWeightPolicy>(Lifetime.Singleton).As<ICarryWeightPolicy>();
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
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            if (m_runner != null)
            {
                await m_runner.Shutdown();
            }

            if (m_env != null) Object.DestroyImmediate(m_env);
        });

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
        /// [기능]: 손 슬롯이 가득 찬 경우 획득 실패가 원자적으로 처리되고 월드 아이템이 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 보상 실패에도 픽업이 소멸하던 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_06_02_FullInventory_PickupRemainsInWorld() => UniTask.ToCoroutine(async () =>
        {
            var databaseField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(database, "ItemDatabase 에셋을 로드하지 못했습니다.");
            databaseField?.SetValue(m_networkManager, database);

            var allItemsField = typeof(ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(database) as List<ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");
            NUnit.Framework.Assert.IsTrue(allItems.Count > 0, "ItemDatabase에 등록된 아이템이 없습니다.");

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            for (int i = 0; i < m_inventory.HandSlotCount; i++)
            {
                m_inventory.Items.Set(i, new InventoryItem { ItemID = 9000 + i, Amount = 1 });
            }

            ItemData itemData = allItems[0];
            NetworkObject pickupObject = m_runner.Spawn(itemData.WorldPrefab, Vector3.up * 5.0f, Quaternion.identity);
            ItemPickup pickup = pickupObject.GetComponent<ItemPickup>();
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(itemData.ID);
            await UniTask.DelayFrame(2);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            NUnit.Framework.Assert.IsTrue(pickupObject != null && pickupObject.IsValid, "인벤토리 적재 실패 시 월드 아이템이 유지되어야 합니다.");
            for (int i = 0; i < m_inventory.HandSlotCount; i++)
            {
                NUnit.Framework.Assert.AreNotEqual(itemData.ID, m_inventory.Items[i].ItemID, "실패한 획득은 인벤토리를 부분 변경하면 안 됩니다.");
            }
        });

        /// <summary>
        /// [기능]: 클라이언트가 임의 수량을 요청할 수 있었던 공개 인벤토리 RPC가 제거되었는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: RpcSources.All 기반 치팅 표면의 재도입을 방지합니다.
        /// </summary>
        [Test]
        public void Test_06_03_InventoryMutationRpc_IsNotExposed()
        {
            System.Type inventoryType = typeof(PlayerInventory);
            NUnit.Framework.Assert.IsNull(inventoryType.GetMethod("RPC_AddItem"), "아이템 추가 RPC는 외부에 노출되면 안 됩니다.");
            NUnit.Framework.Assert.IsNull(inventoryType.GetMethod("RPC_RemoveItem"), "아이템 제거 RPC는 외부에 노출되면 안 됩니다.");
            NUnit.Framework.Assert.IsNull(inventoryType.GetMethod("RPC_ConsumeItem"), "아이템 소비 RPC는 외부에 노출되면 안 됩니다.");
        }

        /// <summary>
        /// [시나리오]: 월드에 스폰된 이모지 데칼 카드 아이템을 획득(RPC_Collect)하면, 인벤토리의 빈 슬롯에 정상 등록되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (1단계: 획득) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_01_DecalItem_Pickup_Success() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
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

            // 이모지 카드 데이터 추출
            EmojiCardData emojiCard = null;
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] is EmojiCardData card && card.ProjectilePrefab != null)
                {
                    emojiCard = card;
                    break;
                }
            }
            NUnit.Framework.Assert.IsNotNull(emojiCard, "아이템 데이터베이스에서 유효한 데칼 EmojiCardData를 찾지 못했습니다.");

            // 월드 프리팹 스폰
            var pickupObj = m_runner.Spawn(emojiCard.WorldPrefab, playerObj.transform.position + Vector3.up * 0.5f, Quaternion.identity);
            var pickup = pickupObj != null ? pickupObj.GetComponent<ItemPickup>() : null;
            NUnit.Framework.Assert.IsNotNull(pickup, "스폰된 프리팹에 ItemPickup 컴포넌트가 없습니다.");

            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(emojiCard.ID);
            await UniTask.DelayFrame(2);

            // [Act] - RPC_Collect 호출로 아이템 획득
            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.Delay(500); // 획득 대기

            // [Assert] - 인벤토리 슬롯 존재 여부 확인 및 픽업 소멸 확인
            bool found = false;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == emojiCard.ID)
                {
                    found = true;
                    break;
                }
            }

            NUnit.Framework.Assert.IsTrue(found, $"인벤토리에서 획득한 이모지 ID {emojiCard.ID}를 찾을 수 있어야 합니다.");
            NUnit.Framework.Assert.IsTrue(pickupObj == null || !pickupObj.IsValid, "수집된 아이템 월드 객체는 데스폰되어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 인벤토리에 이모지 카드가 들어있는 상태에서 슬롯을 선택(SelectedSlotIndex)하면 핫바 슬롯이 정상 변경되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (2단계: 핫바 선택) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_02_DecalItem_Hotbar_Selection() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            int targetItemId = 200; // 가상 이모지 카드 ID
            m_inventory.Internal_AddItem(targetItemId, 1);
            int assignedSlot = -1;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == targetItemId)
                {
                    assignedSlot = i;
                    break;
                }
            }
            NUnit.Framework.Assert.AreNotEqual(-1, assignedSlot, "인벤토리에 이모지 아이템 등록을 실패했습니다.");

            // [Act] - 핫바 슬롯 선택
            m_inventory.SelectedSlotIndex = assignedSlot;
            await UniTask.DelayFrame(2);

            // [Assert] - 슬롯 매치 확인
            NUnit.Framework.Assert.AreEqual(assignedSlot, m_inventory.SelectedSlotIndex, "SelectedSlotIndex가 지정한 슬롯 인덱스로 올바르게 변경되어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 선택한 데칼 카드를 투척할 때, 슬롯에서 카드가 소모(차감)되고 월드에 EmojiProjectile 투사체가 생성되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (3단계: 투척 및 소모) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_03_DecalItem_Throw_ConsumesItemAndSpawns() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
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

            EmojiCardData emojiCard = null;
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] is EmojiCardData card && card.ProjectilePrefab != null)
                {
                    emojiCard = card;
                    break;
                }
            }
            NUnit.Framework.Assert.IsNotNull(emojiCard, "아이템 데이터베이스에서 유효한 데칼 EmojiCardData를 찾지 못했습니다.");

            // 인벤토리에 수동 추가 및 핫바 지정
            m_inventory.Internal_AddItem(emojiCard.ID, 1);
            int assignedSlot = -1;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == emojiCard.ID)
                {
                    assignedSlot = i;
                    break;
                }
            }
            NUnit.Framework.Assert.AreNotEqual(-1, assignedSlot, "인벤토리 추가에 실패했습니다.");
            m_inventory.SelectedSlotIndex = assignedSlot;
            await UniTask.DelayFrame(2);

            // [Act] - 투사체 스폰 및 서버 내부 슬롯 아이템 소모 시뮬레이션
            Vector3 throwDir = playerObj.transform.forward;
            Vector3 spawnPos = playerObj.transform.position + playerObj.transform.forward * 0.5f + Vector3.up * 1.5f;

            EmojiProjectile thrownProj = null;
            m_runner.Spawn(emojiCard.ProjectilePrefab, spawnPos, Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(emojiCard.ID, throwDir, 0, 25.0f, 2.0f);
                    projectile.IgnoreOwnerCollisions(playerObj.transform);
                    projectile.NetworkManagerInjected = m_networkManager;
                    thrownProj = projectile;
                }
            });

            m_inventory.Internal_ConsumeItem(assignedSlot, 1);
            await UniTask.DelayFrame(2);

            // [Assert] - 월드 내 투사체 유효 여부 및 인벤토리 소모 확인
            NUnit.Framework.Assert.IsNotNull(thrownProj, "EmojiProjectile 투사체 스폰에 실패했습니다.");
            NUnit.Framework.Assert.IsTrue(m_inventory.Items[assignedSlot].IsEmpty, "투척 이후에는 인벤토리 슬롯에서 카드가 소모되어 비어있어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 생성된 EmojiProjectile이 전방의 벽면과 물리 충돌했을 때 정상적으로 IsStuck 상태가 활성화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (4단계: 벽면 물리 스냅) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_04_DecalItem_Stick_To_Wall_Physics() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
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

            EmojiCardData emojiCard = null;
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] is EmojiCardData card && card.ProjectilePrefab != null)
                {
                    emojiCard = card;
                    break;
                }
            }

            // 물리 벽 오브젝트 배치
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall_Environment";
            wall.transform.position = playerObj.transform.position + playerObj.transform.forward * 2.5f + Vector3.up * 1.5f;
            wall.transform.localScale = new Vector3(4f, 4f, 4f);
            wall.layer = 0; // Default
            Physics.SyncTransforms();

            Vector3 throwDir = playerObj.transform.forward;
            Vector3 spawnPos = playerObj.transform.position + playerObj.transform.forward * 0.5f + Vector3.up * 1.5f;

            EmojiProjectile thrownProj = null;
            m_runner.Spawn(emojiCard.ProjectilePrefab, spawnPos, Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(emojiCard.ID, throwDir, 0, 25.0f, 2.0f);
                    projectile.IgnoreOwnerCollisions(playerObj.transform);
                    projectile.NetworkManagerInjected = m_networkManager;
                    thrownProj = projectile;
                }
            });

            NUnit.Framework.Assert.IsNotNull(thrownProj, "EmojiProjectile 스폰에 실패했습니다.");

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
            Rigidbody stuckBody = thrownProj.GetComponent<Rigidbody>();
            NUnit.Framework.Assert.IsNotNull(stuckBody, "EmojiProjectile의 Rigidbody를 찾지 못했습니다.");
            NUnit.Framework.Assert.Less(stuckBody.angularVelocity.sqrMagnitude, 0.0001f, "부착된 투사체의 회전은 정지해야 합니다.");

            // 5. CleanUp
            if (wall != null)
            {
                Object.DestroyImmediate(wall);
            }
        });

        /// <summary>
        /// [기능]: 투사체가 발사자 콜라이더를 물리적으로 무시하고 초기 조준 회전을 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 발사 직후 플레이어 본체에 튕겨 투척 궤도가 이탈하는 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_05_Projectile_IgnoresOwnerCollisionAndKeepsAim() => UniTask.ToCoroutine(async () =>
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(database, "ItemDatabase 에셋을 로드하지 못했습니다.");

            var allItemsField = typeof(ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(database) as List<ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            EmojiCardData emojiCard = null;
            for (int itemIndex = 0; itemIndex < allItems.Count; itemIndex++)
            {
                EmojiCardData candidate = allItems[itemIndex] as EmojiCardData;
                if (candidate != null && candidate.ProjectilePrefab != null)
                {
                    emojiCard = candidate;
                    break;
                }
            }
            NUnit.Framework.Assert.IsNotNull(emojiCard, "유효한 이모지 카드 데이터를 찾지 못했습니다.");

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            Vector3 throwDirection = new Vector3(0.6f, -0.5f, 0.6245f).normalized;
            Quaternion throwRotation = Quaternion.LookRotation(throwDirection, Vector3.up);
            EmojiProjectile projectile = null;
            m_runner.Spawn(emojiCard.ProjectilePrefab, playerObject.transform.position, throwRotation, m_runner.LocalPlayer, (runner, spawnedObject) =>
            {
                if (spawnedObject.TryGetComponent(out EmojiProjectile spawnedProjectile))
                {
                    projectile = spawnedProjectile;
                    projectile.Initialize(emojiCard.ID, throwDirection, 0, 15.0f, 2.0f);
                    projectile.IgnoreOwnerCollisions(playerObject.transform);
                }
            });
            NUnit.Framework.Assert.IsNotNull(projectile, "EmojiProjectile 스폰에 실패했습니다.");
            NUnit.Framework.Assert.Greater(Vector3.Dot(projectile.transform.forward, throwDirection), 0.999f, "투사체 초기 회전은 조준 방향과 일치해야 합니다.");
            Rigidbody projectileBody = projectile.GetComponent<Rigidbody>();
            NUnit.Framework.Assert.IsNotNull(projectileBody, "EmojiProjectile의 Rigidbody를 찾지 못했습니다.");
            NUnit.Framework.Assert.Greater(projectileBody.angularVelocity.magnitude, 0.1f, "비행 중인 투사체에는 회전 각속도가 적용되어야 합니다.");
            NUnit.Framework.Assert.Greater(
                Mathf.Abs(Vector3.Dot(projectileBody.angularVelocity.normalized, projectile.transform.up)),
                0.999f,
                "투사체는 카드의 로컬 Y축을 기준으로 회전해야 합니다.");

            Collider[] projectileColliders = projectile.GetComponentsInChildren<Collider>(true);
            Collider[] ownerColliders = playerObject.GetComponentsInChildren<Collider>(true);
            for (int projectileIndex = 0; projectileIndex < projectileColliders.Length; projectileIndex++)
            {
                for (int ownerIndex = 0; ownerIndex < ownerColliders.Length; ownerIndex++)
                {
                    NUnit.Framework.Assert.IsTrue(
                        Physics.GetIgnoreCollision(projectileColliders[projectileIndex], ownerColliders[ownerIndex]),
                        "투사체와 발사자 콜라이더 조합은 모두 충돌 제외되어야 합니다.");
                }
            }

            await UniTask.CompletedTask;
        });

        /// <summary>
        /// [기능]: 이모지 투척이 네트워크 입력의 State Authority 단일 경로로만 제공되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 입력 처리와 별도 RPC가 동시에 실행되어 투사체가 중복 생성되는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void Test_07_06_ThrowRequestRpc_IsNotExposed()
        {
            System.Reflection.MethodInfo throwRpc = typeof(PlayerInteractionController).GetMethod("RPC_RequestThrowEmojiCard");
            NUnit.Framework.Assert.IsNull(throwRpc, "이모지 투척 요청 RPC가 재도입되면 중복 생성 위험이 발생합니다.");
        }

        /// <summary>
        /// [기능]: 부착된 이모지 카드를 회수하면 회수 횟수가 증가한 상태로 인벤토리에 들어오는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 회수 횟수 증가 통합 테스트를 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_07_StuckEmojiRecovery_IncrementsRecoveryCount() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = PrepareRecoverableEmojiCard();
            NetworkObject pickupObject = SpawnRecoveryPickup(emojiCard, emojiCard.MaxRecoveryCount - 1);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            bool foundRecoveredCard = false;
            for (int index = 0; index < m_inventory.Items.Length; index++)
            {
                InventoryItem item = m_inventory.Items[index];
                if (item.ItemID == emojiCard.ID && item.RecoveryCount == emojiCard.MaxRecoveryCount)
                {
                    foundRecoveredCard = true;
                    break;
                }
            }

            NUnit.Framework.Assert.IsTrue(foundRecoveredCard, "회수된 카드는 회수 횟수가 1 증가한 상태로 인벤토리에 들어와야 합니다.");
            NUnit.Framework.Assert.IsTrue(pickupObject == null || !pickupObject.IsValid, "회수에 성공한 월드 카드는 제거되어야 합니다.");
        });

        /// <summary>
        /// [기능]: 최대 회수 횟수를 넘긴 이모지 카드는 보상 없이 월드에서 제거되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 회수 한도 초과 경계 테스트를 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_08_RecoveryLimitExceeded_DespawnsWithoutInventoryReward() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = PrepareRecoverableEmojiCard();
            NetworkObject pickupObject = SpawnRecoveryPickup(emojiCard, emojiCard.MaxRecoveryCount);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            for (int index = 0; index < m_inventory.Items.Length; index++)
            {
                NUnit.Framework.Assert.AreNotEqual(emojiCard.ID, m_inventory.Items[index].ItemID,
                    "회수 한도를 넘긴 카드는 인벤토리에 지급되면 안 됩니다.");
            }

            NUnit.Framework.Assert.IsTrue(pickupObject == null || !pickupObject.IsValid,
                "회수 한도를 넘긴 카드는 월드에서 제거되어야 합니다.");
        });

        /// <summary>
        /// [기능]: 손 슬롯이 가득 찬 상태에서는 이모지 카드 회수가 실패하고 부착 카드가 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 회수 실패의 원자성 테스트를 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_09_FullInventory_StuckEmojiRemainsRecoverable() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = PrepareRecoverableEmojiCard();
            for (int index = 0; index < m_inventory.HandSlotCount; index++)
            {
                m_inventory.Items.Set(index, new InventoryItem { ItemID = 8000 + index, Amount = 1 });
            }

            NetworkObject pickupObject = SpawnRecoveryPickup(emojiCard, 0);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            NUnit.Framework.Assert.IsTrue(pickupObject != null && pickupObject.IsValid,
                "인벤토리가 가득 차 회수하지 못한 카드는 월드에 남아야 합니다.");
            for (int index = 0; index < m_inventory.HandSlotCount; index++)
            {
                NUnit.Framework.Assert.AreNotEqual(emojiCard.ID, m_inventory.Items[index].ItemID,
                    "실패한 회수는 인벤토리를 부분 변경하면 안 됩니다.");
            }
        });

        /// <summary>
        /// [기능]: 데이터베이스와 플레이어 등록을 준비하고 회수 제한이 있는 이모지 카드를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 회수 테스트 공통 준비 로직을 추가했습니다.
        /// </summary>
        private EmojiCardData PrepareRecoverableEmojiCard()
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(database, "ItemDatabase 에셋을 로드하지 못했습니다.");
            System.Reflection.FieldInfo databaseField = typeof(NetworkManager).GetField(
                "m_itemDatabase",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            databaseField.SetValue(m_networkManager, database);

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);

            System.Reflection.FieldInfo itemsField = typeof(ItemDatabase).GetField(
                "m_allItemData",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            List<ItemData> items = itemsField.GetValue(database) as List<ItemData>;
            for (int index = 0; index < items.Count; index++)
            {
                EmojiCardData emojiCard = items[index] as EmojiCardData;
                if (emojiCard != null && emojiCard.MaxRecoveryCount > 0 && emojiCard.WorldItemPrefab != null)
                {
                    return emojiCard;
                }
            }

            NUnit.Framework.Assert.Fail("회수 제한이 설정된 이모지 카드를 찾지 못했습니다.");
            return null;
        }

        /// <summary>
        /// [기능]: 지정된 회수 횟수를 가진 이모지 월드 픽업을 네트워크에 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 회수 테스트용 픽업 생성 로직을 추가했습니다.
        /// </summary>
        private NetworkObject SpawnRecoveryPickup(EmojiCardData emojiCard, int recoveryCount)
        {
            NetworkObject pickupObject = m_runner.Spawn(emojiCard.WorldItemPrefab, Vector3.up * 3.0f, Quaternion.identity);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            NUnit.Framework.Assert.IsNotNull(pickup, "이모지 월드 프리팹에 ItemPickup이 필요합니다.");
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(emojiCard.ID);
            pickup.RecoveryCount = recoveryCount;
            return pickupObject;
        }
    }
}
