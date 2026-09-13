using System.Reflection;
using Fusion;
using GW_Devpirot.Network;
using NUnit.Framework;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: PlayerSpawner가 기본 플레이어 호환성을 유지하며 추가 캐릭터 프리팹을 선택하는지 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerSpawnerCharacterPrefabTests
    {
        private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject m_gameObject;
        private PlayerSpawner m_spawner;

        /// <summary>
        /// [기능]: 테스트용 PlayerSpawner를 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            m_gameObject = new GameObject("PlayerSpawnerCharacterPrefabTests");
            m_spawner = m_gameObject.AddComponent<PlayerSpawner>();
        }

        /// <summary>
        /// [기능]: 테스트용 오브젝트를 제거합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_gameObject);
        }

        /// <summary>
        /// [기능]: 기존 기본 프리팹 필드와 추가 프리팹 배열이 함께 존재하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 씬 직렬화 호환 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void SerializedFields_CharacterVariants_PreserveDefaultAndExposeAdditionalPrefabs()
        {
            FieldInfo defaultField = typeof(PlayerSpawner).GetField("m_playerPrefab", InstancePrivate);
            FieldInfo additionalField = typeof(PlayerSpawner).GetField("m_additionalPlayerPrefabs", InstancePrivate);
            FieldInfo testIndexField = typeof(PlayerSpawner).GetField("m_testCharacterIndex", InstancePrivate);

            Assert.IsNotNull(defaultField);
            Assert.AreEqual(typeof(NetworkPrefabRef), defaultField.FieldType);
            Assert.IsNotNull(additionalField);
            Assert.AreEqual(typeof(NetworkPrefabRef[]), additionalField.FieldType);
            Assert.IsNotNull(testIndexField);
            Assert.IsTrue(testIndexField.FieldType.IsEnum);
        }

        /// <summary>
        /// [기능]: 스폰 순서에 따라 기본·추가 프리팹이 순환 선택되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 세 캐릭터 선택 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void ResolvePlayerPrefabForSpawn_ValidVariants_ReturnsRoundRobinPrefab()
        {
            NetworkPrefabRef monkey = NetworkPrefabRef.Parse("11111111111111111111111111111111");
            NetworkPrefabRef cat = NetworkPrefabRef.Parse("22222222222222222222222222222222");
            NetworkPrefabRef dog = NetworkPrefabRef.Parse("33333333333333333333333333333333");
            ConfigurePrefabs(monkey, new[] { cat, dog });

            Assert.AreEqual(monkey, InvokeResolve(0));
            Assert.AreEqual(cat, InvokeResolve(1));
            Assert.AreEqual(dog, InvokeResolve(2));
            Assert.AreEqual(monkey, InvokeResolve(3));
        }

        /// <summary>
        /// [기능]: 선택된 추가 프리팹이 무효하면 기존 기본 프리팹으로 폴백하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잘못된 추가 프리팹에 대한 안전 폴백 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void ResolvePlayerPrefabForSpawn_InvalidAdditionalPrefab_ReturnsDefaultPrefab()
        {
            NetworkPrefabRef monkey = NetworkPrefabRef.Parse("11111111111111111111111111111111");
            ConfigurePrefabs(monkey, new[] { NetworkPrefabRef.Empty });

            Assert.AreEqual(monkey, InvokeResolve(1));
        }

        /// <summary>
        /// [기능]: 에디터 테스트 인덱스를 지정하면 스폰 순서와 무관하게 해당 캐릭터를 선택하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ResolvePlayerPrefabForSpawn_TestCharacterIndex_ReturnsSelectedPrefab()
        {
            NetworkPrefabRef monkey = NetworkPrefabRef.Parse("11111111111111111111111111111111");
            NetworkPrefabRef cat = NetworkPrefabRef.Parse("22222222222222222222222222222222");
            NetworkPrefabRef dog = NetworkPrefabRef.Parse("33333333333333333333333333333333");
            ConfigurePrefabs(monkey, new[] { cat, dog });
            SetTestCharacterIndex(2);

            Assert.AreEqual(dog, InvokeResolve(0));
            Assert.AreEqual(dog, InvokeResolve(7));
        }

        /// <summary>
        /// [기능]: 테스트 인덱스가 범위를 벗어나면 기존 자동 순환 선택을 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ResolvePlayerPrefabForSpawn_InvalidTestCharacterIndex_UsesRoundRobinPrefab()
        {
            NetworkPrefabRef monkey = NetworkPrefabRef.Parse("11111111111111111111111111111111");
            NetworkPrefabRef cat = NetworkPrefabRef.Parse("22222222222222222222222222222222");
            ConfigurePrefabs(monkey, new[] { cat });
            SetTestCharacterIndex(9);

            Assert.AreEqual(cat, InvokeResolve(1));
        }

        /// <summary>
        /// [기능]: 테스트 대상의 직렬화 프리팹 필드를 구성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ConfigurePrefabs(NetworkPrefabRef defaultPrefab, NetworkPrefabRef[] additionalPrefabs)
        {
            FieldInfo defaultField = typeof(PlayerSpawner).GetField("m_playerPrefab", InstancePrivate);
            FieldInfo additionalField = typeof(PlayerSpawner).GetField("m_additionalPlayerPrefabs", InstancePrivate);
            Assert.IsNotNull(defaultField);
            Assert.IsNotNull(additionalField);

            defaultField.SetValue(m_spawner, defaultPrefab);
            additionalField.SetValue(m_spawner, additionalPrefabs);
        }

        /// <summary>
        /// [기능]: 비공개 프리팹 선택 메서드를 호출합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private NetworkPrefabRef InvokeResolve(int spawnIndex)
        {
            MethodInfo method = typeof(PlayerSpawner).GetMethod("ResolvePlayerPrefabForSpawn", InstancePrivate);
            Assert.IsNotNull(method);
            return (NetworkPrefabRef)method.Invoke(m_spawner, new object[] { spawnIndex });
        }

        [TestCase("Assets/_Game/Prefabs/Player.prefab", 0)]
        [TestCase("Assets/_Game/Prefabs/Players/Player_Cat.prefab", 1)]
        [TestCase("Assets/_Game/Prefabs/Players/Player_Dog.prefab", 2)]
        public void ActualPrefab_StoresCharacterIdentityIndependentOfPlayerId(string path, int expected)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var bridge = prefab.GetComponentInChildren<GW_Devpirot.Player.NetworkCharacterBridge>(true);
            Assert.That(bridge, Is.Not.Null);
            Assert.That(bridge.CharacterId, Is.EqualTo(expected));
        }

        [Test]
        public void UnconfiguredCharacterIdentity_IsUnknown()
        {
            var bridge = m_gameObject.AddComponent<GW_Devpirot.Player.NetworkCharacterBridge>();
            Assert.That(bridge.CharacterId, Is.EqualTo(-1));
        }

        private void SetTestCharacterIndex(int characterIndex)
        {
            FieldInfo field = typeof(PlayerSpawner).GetField("m_testCharacterIndex", InstancePrivate);
            Assert.IsNotNull(field);
            field.SetValue(m_spawner, System.Enum.ToObject(field.FieldType, characterIndex));
        }
    }
}
