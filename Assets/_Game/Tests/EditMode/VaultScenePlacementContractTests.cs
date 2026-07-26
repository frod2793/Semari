using NUnit.Framework;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class VaultScenePlacementContractTests
    {
        private const string k_GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

        [Test]
        public void GameScene_ContainsValidVaultControllerAndTriggerSetup()
        {
            Scene scene = EditorSceneManager.OpenScene(k_GameScenePath, OpenSceneMode.Single);
            Assert.IsTrue(scene.IsValid(), "GameScene.unity 씬이 유효해야 합니다.");

            VaultController vault = Object.FindFirstObjectByType<VaultController>();
            Assert.IsNotNull(vault, "GameScene에 VaultController 컴포넌트가 배치되어 있어야 합니다.");

            BoxCollider trigger = vault.GetComponent<BoxCollider>();
            Assert.IsNotNull(trigger, "Vault 루트에는 BoxCollider 컴포넌트가 존재해야 합니다.");
            Assert.IsTrue(trigger.isTrigger, "Vault 루트의 BoxCollider는 IsTrigger = true 여야 합니다.");

            GameManager gm = Object.FindFirstObjectByType<GameManager>();
            Assert.IsNotNull(gm, "GameScene에는 GameManager가 배치되어 있어야 합니다.");
        }

        [Test]
        public void VaultKeyData_EnforcesCanStoreInBagIsFalse()
        {
            VaultKeyData[] keys = Resources.FindObjectsOfTypeAll<VaultKeyData>();
            foreach (VaultKeyData key in keys)
            {
                Assert.IsFalse(key.CanStoreInBag, $"[VaultKeyData] {key.name}은 가방 저장 불가(CanStoreInBag = false)여야 합니다.");
            }
        }
    }
}
