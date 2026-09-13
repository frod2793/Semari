using System.Collections.Generic;
using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests.EditMode
{
    /// <summary>
    /// [기능]: BagStorageRules 가방 저장 규칙 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class BagStorageRulesTests
    {
        /// <summary>
        /// [기능]: 기본 플레이어 가방의 중량·부피 상한이 1000 용량 계약 전체를 수용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PlayerInventory_DefaultPhysicalLimitsCoverBagCapacityContract()
        {
            GameObject gameObject = new GameObject("PlayerInventory_DefaultPhysicalLimits");
            try
            {
                PlayerInventory inventory = gameObject.AddComponent<PlayerInventory>();

                Assert.GreaterOrEqual(inventory.MaxBagWeight, inventory.MaxBagCapacity);
                Assert.GreaterOrEqual(inventory.MaxBagVolume, inventory.MaxBagCapacity);
            }
            finally
            {
                Object.DestroyImmediate(gameObject);
            }
        }

        /// <summary>
        /// [기능]: 모든 실제 플레이어 프리팹이 가방 물리 상한 1000을 명시적으로 직렬화하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase("Assets/_Game/Prefabs/Player.prefab")]
        [TestCase("Assets/_Game/Prefabs/Players/Player_Cat.prefab")]
        [TestCase("Assets/_Game/Prefabs/Players/Player_Dog.prefab")]
        public void PlayerPrefab_SerializesPhysicalLimitsForFullBagCapacity(string prefabPath)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, $"플레이어 프리팹을 로드하지 못했습니다: {prefabPath}");

            PlayerInventory inventory = prefab.GetComponentInChildren<PlayerInventory>(true);
            Assert.IsNotNull(inventory, $"PlayerInventory가 없습니다: {prefabPath}");

            SerializedObject serializedInventory = new SerializedObject(inventory);
            Assert.AreEqual(1000f, serializedInventory.FindProperty("m_maxBagWeight").floatValue);
            Assert.AreEqual(1000f, serializedInventory.FindProperty("m_maxBagVolume").floatValue);
        }

        [Test]
        public void Test_TryCreate_EmptySlot_CreatesValidPlan()
        {
            var slots = new BagSlotState[]
            {
                new BagSlotState(0, 0),
                new BagSlotState(0, 0)
            };

            bool success = BagStorageRules.TryCreate(
                slots: slots,
                currentWeight: 10f,
                maxWeight: 100f,
                currentVolume: 10f,
                maxVolume: 100f,
                currentStageCurrency: 500,
                itemId: 101,
                amount: 2,
                unitWeight: 2f,
                unitVolume: 3f,
                unitPrice: 50,
                out BagStoragePlan plan);

            Assert.IsTrue(success);
            Assert.AreEqual(0, plan.TargetIndex);
            Assert.AreEqual(0, plan.Before.ItemId);
            Assert.AreEqual(0, plan.Before.Amount);
            Assert.AreEqual(101, plan.After.ItemId);
            Assert.AreEqual(2, plan.After.Amount);
            Assert.AreEqual(10f, plan.PreviousWeight);
            Assert.AreEqual(14f, plan.FinalWeight);
            Assert.AreEqual(10f, plan.PreviousVolume);
            Assert.AreEqual(16f, plan.FinalVolume);
            Assert.AreEqual(500, plan.PreviousStageCurrency);
            Assert.AreEqual(600, plan.FinalStageCurrency);
        }

        [Test]
        public void Test_TryCreate_ExistingMatchingSlot_StacksItem()
        {
            var slots = new BagSlotState[]
            {
                new BagSlotState(200, 5),
                new BagSlotState(101, 3)
            };

            bool success = BagStorageRules.TryCreate(
                slots: slots,
                currentWeight: 20f,
                maxWeight: 100f,
                currentVolume: 20f,
                maxVolume: 100f,
                currentStageCurrency: 100,
                itemId: 101,
                amount: 4,
                unitWeight: 1f,
                unitVolume: 1f,
                unitPrice: 10,
                out BagStoragePlan plan);

            Assert.IsTrue(success);
            Assert.AreEqual(1, plan.TargetIndex);
            Assert.AreEqual(101, plan.Before.ItemId);
            Assert.AreEqual(3, plan.Before.Amount);
            Assert.AreEqual(101, plan.After.ItemId);
            Assert.AreEqual(7, plan.After.Amount);
            Assert.AreEqual(24f, plan.FinalWeight);
            Assert.AreEqual(24f, plan.FinalVolume);
            Assert.AreEqual(140, plan.FinalStageCurrency);
        }

        [Test]
        public void Test_TryCreate_FullBagNoMatchingSlot_ReturnsFalse()
        {
            var slots = new BagSlotState[]
            {
                new BagSlotState(200, 5),
                new BagSlotState(300, 2)
            };

            bool success = BagStorageRules.TryCreate(
                slots: slots,
                currentWeight: 0f,
                maxWeight: 100f,
                currentVolume: 0f,
                maxVolume: 100f,
                currentStageCurrency: 0,
                itemId: 101,
                amount: 1,
                unitWeight: 1f,
                unitVolume: 1f,
                unitPrice: 10,
                out BagStoragePlan plan);

            Assert.IsFalse(success);
            Assert.AreEqual(default(BagStoragePlan), plan);
        }

        [Test]
        public void Test_TryCreate_WeightOverflow_ReturnsFalse()
        {
            var slots = new BagSlotState[] { new BagSlotState(0, 0) };

            bool success = BagStorageRules.TryCreate(
                slots: slots,
                currentWeight: 90f,
                maxWeight: 100f,
                currentVolume: 0f,
                maxVolume: 100f,
                currentStageCurrency: 0,
                itemId: 101,
                amount: 3,
                unitWeight: 5f,
                unitVolume: 1f,
                unitPrice: 10,
                out BagStoragePlan plan);

            Assert.IsFalse(success);
        }

        [Test]
        public void Test_TryCreate_VolumeOverflow_ReturnsFalse()
        {
            var slots = new BagSlotState[] { new BagSlotState(0, 0) };

            bool success = BagStorageRules.TryCreate(
                slots: slots,
                currentWeight: 0f,
                maxWeight: 100f,
                currentVolume: 90f,
                maxVolume: 100f,
                currentStageCurrency: 0,
                itemId: 101,
                amount: 3,
                unitWeight: 1f,
                unitVolume: 5f,
                unitPrice: 10,
                out BagStoragePlan plan);

            Assert.IsFalse(success);
        }

        [Test]
        public void Test_TryCreate_CurrencyOverflow_ReturnsFalse()
        {
            var slots = new BagSlotState[] { new BagSlotState(0, 0) };

            bool success = BagStorageRules.TryCreate(
                slots: slots,
                currentWeight: 0f,
                maxWeight: 100f,
                currentVolume: 0f,
                maxVolume: 100f,
                currentStageCurrency: int.MaxValue - 50,
                itemId: 101,
                amount: 1,
                unitWeight: 1f,
                unitVolume: 1f,
                unitPrice: 100,
                out BagStoragePlan plan);

            Assert.IsFalse(success);
        }

        [Test]
        public void Test_TryCreate_InvalidInputs_ReturnsFalse()
        {
            var slots = new BagSlotState[] { new BagSlotState(0, 0) };

            Assert.IsFalse(BagStorageRules.TryCreate(null, 0f, 100f, 0f, 100f, 0, 101, 1, 1f, 1f, 10, out _));
            Assert.IsFalse(BagStorageRules.TryCreate(slots, 0f, 100f, 0f, 100f, 0, 0, 1, 1f, 1f, 10, out _));
            Assert.IsFalse(BagStorageRules.TryCreate(slots, 0f, 100f, 0f, 100f, 0, -1, 1, 1f, 1f, 10, out _));
            Assert.IsFalse(BagStorageRules.TryCreate(slots, 0f, 100f, 0f, 100f, 0, 101, 0, 1f, 1f, 10, out _));
            Assert.IsFalse(BagStorageRules.TryCreate(slots, 0f, 100f, 0f, 100f, 0, 101, -2, 1f, 1f, 10, out _));
            Assert.IsFalse(BagStorageRules.TryCreate(slots, 0f, 100f, 0f, 100f, 0, 101, 1, -1f, 1f, 10, out _));
            Assert.IsFalse(BagStorageRules.TryCreate(slots, 0f, 100f, 0f, 100f, 0, 101, 1, 1f, -1f, 10, out _));
            Assert.IsFalse(BagStorageRules.TryCreate(slots, 0f, 100f, 0f, 100f, 0, 101, 1, 1f, 1f, -5, out _));
        }

        /// <summary>
        /// [기능]: 가방 보관 수율 및 용량 계산 시 단위 부피/중량이 올바르게 누적되는지 검증합니다.
        /// </summary>
        [Test]
        public void Test_TryCreate_AccumulatesWeightAndVolume_Correctly()
        {
            var slots = new BagSlotState[] { new BagSlotState(0, 0) };

            bool success = BagStorageRules.TryCreate(
                slots: slots,
                currentWeight: 50f,
                maxWeight: 100f,
                currentVolume: 50f,
                maxVolume: 100f,
                currentStageCurrency: 0,
                itemId: 202,
                amount: 5,
                unitWeight: 2f,
                unitVolume: 3f,
                unitPrice: 10,
                out BagStoragePlan plan);

            Assert.IsTrue(success);
            Assert.AreEqual(60f, plan.FinalWeight);
            Assert.AreEqual(65f, plan.FinalVolume);
        }

        [Test]
        public void IndependentBagStates_CommittingPlayerAPlan_LeavesPlayerBStateUnchanged()
        {
            BagSlotState[] playerASlots = { new BagSlotState(0, 0) };
            BagSlotState[] playerBSlots = { new BagSlotState(0, 0) };

            bool success = BagStorageRules.TryCreate(
                playerASlots, 0f, 100f, 0f, 100f, 0,
                itemId: 101, amount: 3, unitWeight: 2f, unitVolume: 2f, unitPrice: 100,
                out BagStoragePlan plan);

            Assert.That(success, Is.True);
            playerASlots[plan.TargetIndex] = plan.After;

            Assert.That(playerASlots[0].ItemId, Is.EqualTo(101));
            Assert.That(playerASlots[0].Amount, Is.EqualTo(3));
            Assert.That(playerBSlots[0].ItemId, Is.EqualTo(0));
            Assert.That(playerBSlots[0].Amount, Is.EqualTo(0));
        }
    }
}
