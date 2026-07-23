using System.Reflection;
using Fusion;
using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 모든 플레이어 캐릭터 프리팹이 동일한 네트워크·카메라·장비 계약을 만족하는지 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerCharacterPrefabContractTests
    {
        private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>
        /// [기능]: 플레이어 변형 프리팹의 필수 컴포넌트와 리그별 참조를 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 원숭이·고양이·강아지 공통 플레이어 계약을 추가했습니다.
        /// </summary>
        [TestCase("Assets/_Game/Prefabs/Player.prefab")]
        [TestCase("Assets/_Game/Prefabs/Players/Player_Cat.prefab")]
        [TestCase("Assets/_Game/Prefabs/Players/Player_Dog.prefab")]
        public void PlayerPrefab_CharacterVariant_SatisfiesPlayableContract(string assetPath)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            Assert.IsNotNull(prefab, $"플레이어 프리팹을 찾을 수 없습니다: {assetPath}");

            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            Assert.IsNotNull(prefab.GetComponent<NetworkTransform>());
            Assert.IsNotNull(prefab.GetComponent<CharacterController>());
            Assert.IsNotNull(prefab.GetComponent<SimpleNetworkPlayerController>());

            NetworkCharacterBridge bridge = prefab.GetComponent<NetworkCharacterBridge>();
            Assert.IsNotNull(bridge);
            Assert.IsNotNull(ReadTransform(bridge, "m_headBone"), $"머리 본 참조가 없습니다: {assetPath}");
            Assert.IsNotNull(ReadTransform(bridge, "m_cameraRoot"), $"카메라 루트 참조가 없습니다: {assetPath}");
            Assert.IsNotNull(prefab.GetComponentInChildren<Animator>(true), $"Animator가 없습니다: {assetPath}");

            PlayerInteractionController interaction = prefab.GetComponentInChildren<PlayerInteractionController>(true);
            PlayerEquipment equipment = prefab.GetComponentInChildren<PlayerEquipment>(true);
            PlayerInventory inventory = prefab.GetComponentInChildren<PlayerInventory>(true);
            Assert.IsNotNull(interaction);
            Assert.IsNotNull(equipment);
            Assert.IsNotNull(inventory, $"PlayerInventory가 없습니다: {assetPath}");

            Transform holdPoint = ReadTransform(interaction, "m_holdPoint");
            Assert.IsNotNull(holdPoint, $"상호작용 손 기준점이 없습니다: {assetPath}");
            Assert.AreSame(holdPoint, ReadTransform(equipment, "m_handTransform"));

            Assert.AreEqual(6, ReadPrivateField<int>(inventory, "m_inventorySize"), $"m_inventorySize 계약 불일치: {assetPath}");
            Assert.AreEqual(1.5f, ReadPrivateField<float>(interaction, "m_emojiAutoPickupRadius"), 0.0001f, $"m_emojiAutoPickupRadius 계약 불일치: {assetPath}");
            Assert.AreEqual(1.5f, ReadPrivateField<float>(interaction, "m_bagStoreHoldDurationSeconds"), 0.0001f, $"m_bagStoreHoldDurationSeconds 계약 불일치: {assetPath}");
        }

        /// <summary>
        /// [기능]: 컴포넌트의 비공개 직렬화 필드를 읽습니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static T ReadPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, InstancePrivate);
            Assert.IsNotNull(field, $"직렬화 필드를 찾을 수 없습니다: {target.GetType().Name}.{fieldName}");
            return (T)field.GetValue(target);
        }

        /// <summary>
        /// [기능]: 컴포넌트의 비공개 Transform 직렬화 참조를 읽습니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static Transform ReadTransform(object target, string fieldName)
        {
            return ReadPrivateField<Transform>(target, fieldName);
        }
    }
}
