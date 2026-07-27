using System.Collections.Generic;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameScene 내 연구소 열쇠 9종 배치, 탈출 엘리베이터 문 연결 및 씬 계약 검증 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class GameSceneGameClearContractTests
    {
        private SceneSetup[] m_previousSceneSetup;
        private const string ScenePath = "Assets/_Game/Scenes/GameScene.unity";

        private static readonly Dictionary<LabKeyIdentity, string> ExpectedKeyItemDataNames = new Dictionary<LabKeyIdentity, string>
        {
            { LabKeyIdentity.CardRed, "ItemData_LabCardKey_Red" },
            { LabKeyIdentity.CardBlue, "ItemData_LabCardKey_Blue" },
            { LabKeyIdentity.CardYellow, "ItemData_LabCardKey_Yellow" },
            { LabKeyIdentity.FloppyRed, "ItemData_LabFloppyDisk_Red" },
            { LabKeyIdentity.FloppyBlue, "ItemData_LabFloppyDisk_Blue" },
            { LabKeyIdentity.FloppyYellow, "ItemData_LabFloppyDisk_Yellow" },
            { LabKeyIdentity.SmallKeyRed, "ItemData_LabSmallKey_Red" },
            { LabKeyIdentity.SmallKeyBlue, "ItemData_LabSmallKey_Blue" },
            { LabKeyIdentity.SmallKeyYellow, "ItemData_LabSmallKey_Yellow" },
        };

        [SetUp]
        public void SetUp()
        {
            m_previousSceneSetup = EditorSceneManager.GetSceneManagerSetup();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_previousSceneSetup != null && m_previousSceneSetup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(m_previousSceneSetup);
            }
        }

        /// <summary>
        /// [기능]: GameScene에 9종 연구소 열쇠가 각 구역별(LeftPurple, TopRed, CenterGreen) 규칙에 맞춰 배치되어 있는지 검증합니다.
        /// </summary>
        [Test]
        public void GameScene_ContainsAllNineLabKeysInCorrectZoneLayout()
        {
            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                isLoaded = gameScene.IsValid() && gameScene.isLoaded;
                Assert.IsTrue(isLoaded, "GameScene이 정상 로드되어야 합니다.");

                ItemPickup[] pickups = Object.FindObjectsByType<ItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Dictionary<LabKeyIdentity, ItemPickup> foundKeys = new Dictionary<LabKeyIdentity, ItemPickup>();

                foreach (ItemPickup pickup in pickups)
                {
                    if (pickup.gameObject.scene != gameScene) continue;

                    SerializedObject so = new SerializedObject(pickup);
                    SerializedProperty itemDataProp = so.FindProperty("m_itemData");
                    if (itemDataProp != null && itemDataProp.objectReferenceValue != null)
                    {
                        LabItemData labItemData = itemDataProp.objectReferenceValue as LabItemData;
                        if (labItemData != null && labItemData.LabKeyIdentity != LabKeyIdentity.None)
                        {
                            Assert.IsFalse(foundKeys.ContainsKey(labItemData.LabKeyIdentity), $"중복된 열쇠가 존재합니다: {labItemData.LabKeyIdentity}");
                            foundKeys[labItemData.LabKeyIdentity] = pickup;
                        }
                    }
                }

                Assert.AreEqual(9, foundKeys.Count, "GameScene에는 9종의 연구소 열쇠가 정확히 1개씩 존재해야 합니다.");

                VerifyZoneKeyPlacement(foundKeys, "LeftPurpleKeys", new[] { LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, LabKeyIdentity.SmallKeyYellow });
                VerifyZoneKeyPlacement(foundKeys, "TopRedKeys", new[] { LabKeyIdentity.CardBlue, LabKeyIdentity.FloppyYellow, LabKeyIdentity.SmallKeyRed });
                VerifyZoneKeyPlacement(foundKeys, "CenterGreenKeys", new[] { LabKeyIdentity.CardYellow, LabKeyIdentity.FloppyRed, LabKeyIdentity.SmallKeyBlue });
            }
            finally
            {
                if (isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }

        /// <summary>
        /// [기능]: GameScene 내 EscapeElevatorDoorController 및 Elevator_Door_L (1), Elevator_Door_R (1) 연결 상태를 검증합니다.
        /// </summary>
        [Test]
        public void GameScene_ContainsEscapeElevatorDoorController_WithCorrectDoorReferences()
        {
            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                isLoaded = gameScene.IsValid() && gameScene.isLoaded;
                Assert.IsTrue(isLoaded, "GameScene이 정상 로드되어야 합니다.");

                EscapeElevatorDoorController[] controllers = Object.FindObjectsByType<EscapeElevatorDoorController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                List<EscapeElevatorDoorController> sceneControllers = new List<EscapeElevatorDoorController>();
                foreach (var c in controllers)
                {
                    if (c.gameObject.scene == gameScene) sceneControllers.Add(c);
                }

                Assert.AreEqual(1, sceneControllers.Count, "GameScene 내 EscapeElevatorDoorController는 정확히 1개 존재해야 합니다.");

                EscapeElevatorDoorController controller = sceneControllers[0];
                SerializedObject controllerSo = new SerializedObject(controller);

                SerializedProperty doorProp = controllerSo.FindProperty("m_door");
                Assert.IsNotNull(doorProp, "EscapeElevatorDoorController에 m_door 필드가 존재해야 합니다.");
                DoorTweenController doorTween = doorProp.objectReferenceValue as DoorTweenController;
                Assert.IsNotNull(doorTween, "EscapeElevatorDoorController의 m_door 참조가 설정되어 있어야 합니다.");

                SerializedObject doorSo = new SerializedObject(doorTween);
                SerializedProperty leftDoorProp = doorSo.FindProperty("m_leftDoor");
                SerializedProperty rightDoorProp = doorSo.FindProperty("m_rightDoor");
                SerializedProperty doorTypeProp = doorSo.FindProperty("m_doorType");

                Assert.IsNotNull(leftDoorProp, "m_leftDoor 참조 필드가 존재해야 합니다.");
                Assert.IsNotNull(rightDoorProp, "m_rightDoor 참조 필드가 존재해야 합니다.");
                Assert.AreEqual(1, doorTypeProp.enumValueIndex, "m_doorType은 Double(1)이어야 합니다.");

                Transform leftTrans = leftDoorProp.objectReferenceValue as Transform;
                Transform rightTrans = rightDoorProp.objectReferenceValue as Transform;

                Assert.IsNotNull(leftTrans, "Elevator_Door_L (1) Transform 참조가 유효해야 합니다.");
                Assert.IsNotNull(rightTrans, "Elevator_Door_R (1) Transform 참조가 유효해야 합니다.");
                Assert.AreEqual("Elevator_Door_L (1)", leftTrans.name, "왼쪽 문 이름이 Elevator_Door_L (1) 이어야 합니다.");
                Assert.AreEqual("Elevator_Door_R (1)", rightTrans.name, "오른쪽 문 이름이 Elevator_Door_R (1) 이어야 합니다.");

                GameManager gameManager = FindGameManagerInScene(gameScene);
                Assert.IsNotNull(gameManager, "GameScene 내 GameManager가 존재해야 합니다.");

                SerializedObject gmSo = new SerializedObject(gameManager);
                SerializedProperty standardDoorsProp = gmSo.FindProperty("m_standardDoors");
                Assert.IsNotNull(standardDoorsProp, "m_standardDoors 필드가 존재해야 합니다.");
                Assert.AreEqual(7, standardDoorsProp.arraySize, "m_standardDoors 배열 크기는 탈출 엘리베이터 제외 7개 유지되어야 합니다.");
            }
            finally
            {
                if (isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }

        private static void VerifyZoneKeyPlacement(Dictionary<LabKeyIdentity, ItemPickup> keyPickups, string expectedParentName, LabKeyIdentity[] expectedKeys)
        {
            foreach (LabKeyIdentity keyId in expectedKeys)
            {
                Assert.IsTrue(keyPickups.ContainsKey(keyId), $"구역 {expectedParentName}에 배치될 {keyId} 열쇠가 씬에 존재하지 않습니다.");
                ItemPickup pickup = keyPickups[keyId];
                Transform parent = pickup.transform.parent;
                Assert.IsNotNull(parent, $"{keyId}는 구역 부모 오브젝트 아래에 있어야 합니다.");
                Assert.AreEqual(expectedParentName, parent.name, $"{keyId}의 부모 오브젝트 이름은 {expectedParentName}이어야 합니다.");
            }
        }

        private static GameManager FindGameManagerInScene(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                GameManager manager = root.GetComponentInChildren<GameManager>(true);
                if (manager != null)
                {
                    return manager;
                }
            }
            return null;
        }

        /// <summary>
        /// [기능]: GameScene GameManager가 고정 연구소 정답 계약의 직렬화 상태만 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 제거된 색상·테스트 정답 필드가 없고 고정 LabKeyIdentity.SmallKeyRed 계약임을 검증합니다.
        /// </summary>
        [Test]
        public void GameScene_GameManagerSerialization_UsesFixedLabKeyContract()
        {
            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                isLoaded = gameScene.IsValid() && gameScene.isLoaded;
                Assert.IsTrue(isLoaded, "GameScene이 정상 로드되어야 합니다.");

                GameManager gameManager = FindGameManagerInScene(gameScene);
                Assert.IsNotNull(gameManager, "GameScene 내 GameManager가 존재해야 합니다.");

                SerializedObject serialized = new SerializedObject(gameManager);

                Assert.IsNull(serialized.FindProperty("m_testCorrectKeyColor"), "제거된 m_testCorrectKeyColor 직렬화 필드가 존재하지 않아야 합니다.");
                Assert.IsNull(serialized.FindProperty("m_testCorrectLabKeyIdentity"), "제거된 m_testCorrectLabKeyIdentity 직렬화 필드가 존재하지 않아야 합니다.");
                Assert.IsNotNull(serialized.FindProperty("m_testTrapKeyColor"), "m_testTrapKeyColor 함정 설정 필드가 존재해야 합니다.");
            }
            finally
            {
                if (isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }

        /// <summary>
        /// [기능]: GameScene YAML 파일 원본 텍스트에 제거된 정답 필드가 없고 필수 필드가 포함되어 있는지 검증합니다.
        /// </summary>
        [Test]
        public void GameScene_Yaml_HasNoRemovedCorrectKeyFields()
        {
            string yaml = System.IO.File.ReadAllText(ScenePath);

            Assert.That(yaml, Does.Not.Contain("m_testCorrectKeyColor:"));
            Assert.That(yaml, Does.Not.Contain("m_testCorrectLabKeyIdentity:"));
            Assert.That(yaml, Does.Not.Contain("_CorrectKeyColor:"));
            Assert.That(yaml, Does.Contain("m_testTrapKeyColor:"));
            Assert.That(yaml, Does.Contain("_CorrectLabKeyIdentity:"));
            Assert.That(yaml, Does.Contain("_TrapKeyColor:"));
        }

        /// <summary>
        /// [기능]: Vault 루트 trigger의 로컬 maxZ가 Door local maxZ보다 크고, trigger minZ가 -1.5 이하임을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameScene_VaultTriggerBounds_CoversDoorOuterFaceAndPreservesInnerBoundary()
        {
            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                isLoaded = gameScene.IsValid() && gameScene.isLoaded;
                Assert.IsTrue(isLoaded, "GameScene이 정상 로드되어야 합니다.");

                VaultController vaultController = null;
                foreach (GameObject root in gameScene.GetRootGameObjects())
                {
                    vaultController = root.GetComponentInChildren<VaultController>(true);
                    if (vaultController != null) break;
                }
                Assert.IsNotNull(vaultController, "GameScene 내 VaultController가 존재해야 합니다.");

                GameObject vaultGo = vaultController.gameObject;
                BoxCollider triggerCollider = vaultGo.GetComponent<BoxCollider>();
                Assert.IsNotNull(triggerCollider, "Vault 루트에 BoxCollider가 존재해야 합니다.");
                Assert.IsTrue(triggerCollider.isTrigger, "Vault 루트 BoxCollider는 trigger이어야 합니다.");

                SerializedObject vaultSo = new SerializedObject(vaultController);
                SerializedProperty doorProp = vaultSo.FindProperty("m_doorCollider");
                Assert.IsNotNull(doorProp, "VaultController에 m_doorCollider 필드가 존재해야 합니다.");
                Collider doorCollider = doorProp.objectReferenceValue as Collider;
                Assert.IsNotNull(doorCollider, "VaultController의 m_doorCollider 참조가 설정되어 있어야 합니다.");

                float triggerMinZ = triggerCollider.center.z - (triggerCollider.size.z * 0.5f);
                float triggerMaxZ = triggerCollider.center.z + (triggerCollider.size.z * 0.5f);

                BoxCollider doorBox = doorCollider as BoxCollider;
                Assert.IsNotNull(doorBox, "Door collider는 BoxCollider 형태이어야 합니다.");

                Vector3 doorMaxLocalPoint = doorBox.center + new Vector3(0f, 0f, doorBox.size.z * 0.5f);
                Vector3 doorMaxWorldPoint = doorCollider.transform.TransformPoint(doorMaxLocalPoint);
                Vector3 doorMaxInVaultLocal = vaultGo.transform.InverseTransformPoint(doorMaxWorldPoint);
                float doorMaxZ = doorMaxInVaultLocal.z;

                Assert.Greater(triggerMaxZ, doorMaxZ, $"Vault trigger local maxZ({triggerMaxZ})가 Door local maxZ({doorMaxZ})보다 크지 않습니다.");
                Assert.LessOrEqual(triggerMinZ, -1.5f + 1e-4f, $"Vault trigger local minZ({triggerMinZ})가 -1.5 이하이어야 합니다.");
            }
            finally
            {
                if (isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }
    }
}


