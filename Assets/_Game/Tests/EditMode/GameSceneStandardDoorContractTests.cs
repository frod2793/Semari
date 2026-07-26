using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameScene.unity 씬 파일 내 GameManager 및 Standard Door 연결 상태와 직렬화 계약을 검증하는 EditMode 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class GameSceneStandardDoorContractTests
    {
        private const string GameScenePath = "Assets/_Game/Scenes/GameScene.unity";
        private const ulong ExpectedGameManagerFileId = 328666925UL;
        private const float ExpectedDoorOpenDistance = 3.0f;

        private static readonly ulong[] ExpectedStandardDoorFileIds = new ulong[]
        {
            64560826UL,   // [0] Single
            349714532UL,  // [1] Single
            387995571UL,  // [2] Double
            717457138UL,  // [3] Double
            786942812UL,  // [4] Double
            1003791507UL, // [5] Double
            1879261905UL  // [6] Double
        };

        /// <summary>
        /// [기능]: GameScene의 GameManager에 설정된 m_standardDoorOpenDistance 값이 3m인지 SerializedObject를 통해 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameScene_GameManagerHasThreeMeterStandardDoorDistance()
        {
            // Arrange
            SceneSetupState sceneState = OpenGameScene();

            try
            {
                GameManager gameManager = Object.FindFirstObjectByType<GameManager>();
                Assert.IsNotNull(gameManager, "GameScene에서 GameManager를 찾을 수 없습니다.");

                GlobalObjectId managerId = GlobalObjectId.GetGlobalObjectIdSlow(gameManager);
                Assert.AreEqual(ExpectedGameManagerFileId, managerId.targetObjectId, "GameManager의 fileID가 예상한 328666925와 일치하지 않습니다.");

                // Act
                SerializedObject serializedObject = new SerializedObject(gameManager);
                SerializedProperty distanceProp = serializedObject.FindProperty("m_standardDoorOpenDistance");

                // Assert
                Assert.IsNotNull(distanceProp, "GameManager에서 'm_standardDoorOpenDistance' 필드를 찾을 수 없습니다.");
                Assert.AreEqual(ExpectedDoorOpenDistance, distanceProp.floatValue, 0.001f, "GameManager의 m_standardDoorOpenDistance 값이 3m가 아닙니다.");
            }
            finally
            {
                RestoreSceneState(sceneState);
            }
        }

        /// <summary>
        /// [기능]: GameScene의 GameManager가 지정된 fileID 순서대로 정확히 7개의 일반문(DoorTweenController)만 참조하고 있으며 VaultController가 포함되지 않았음을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameScene_GameManagerReferencesExactlySevenExpectedStandardDoors()
        {
            // Arrange
            SceneSetupState sceneState = OpenGameScene();

            try
            {
                GameManager gameManager = Object.FindFirstObjectByType<GameManager>();
                Assert.IsNotNull(gameManager, "GameScene에서 GameManager를 찾을 수 없습니다.");

                GlobalObjectId managerId = GlobalObjectId.GetGlobalObjectIdSlow(gameManager);
                Assert.AreEqual(ExpectedGameManagerFileId, managerId.targetObjectId, "GameManager의 fileID가 예상한 328666925와 일치하지 않습니다.");

                SerializedObject serializedObject = new SerializedObject(gameManager);
                SerializedProperty doorsProp = serializedObject.FindProperty("m_standardDoors");

                // Act & Assert
                Assert.IsNotNull(doorsProp, "GameManager에서 'm_standardDoors' 필드를 찾을 수 없습니다.");
                Assert.IsTrue(doorsProp.isArray, "m_standardDoors 필드가 배열 형태가 아닙니다.");
                Assert.AreEqual(ExpectedStandardDoorFileIds.Length, doorsProp.arraySize, $"m_standardDoors 배열 크기가 {ExpectedStandardDoorFileIds.Length}개가 아닙니다.");

                for (int i = 0; i < ExpectedStandardDoorFileIds.Length; i++)
                {
                    SerializedProperty element = doorsProp.GetArrayElementAtIndex(i);
                    DoorTweenController door = element.objectReferenceValue as DoorTweenController;
                    Assert.IsNotNull(door, $"m_standardDoors[{i}]에 연결된 DoorTweenController 참조가 null입니다.");

                    GlobalObjectId doorId = GlobalObjectId.GetGlobalObjectIdSlow(door);
                    Assert.AreEqual(ExpectedStandardDoorFileIds[i], doorId.targetObjectId, $"m_standardDoors[{i}]의 targetObjectId가 예상 값({ExpectedStandardDoorFileIds[i]})과 일치하지 않습니다. (실제: {doorId.targetObjectId})");

                    VaultController vaultController = door.GetComponent<VaultController>();
                    Assert.IsNull(vaultController, $"m_standardDoors[{i}] (fileID: {doorId.targetObjectId})에 VaultController가 포함되어 있습니다. 일반문만 참조되어야 합니다.");
                }
            }
            finally
            {
                RestoreSceneState(sceneState);
            }
        }

        private struct SceneSetupState
        {
            public string PreviousScenePath;
            public bool OpenedScene;
        }

        private static SceneSetupState OpenGameScene()
        {
            SceneSetupState state = new SceneSetupState
            {
                PreviousScenePath = EditorSceneManager.GetActiveScene().path,
                OpenedScene = false
            };

            if (EditorSceneManager.GetActiveScene().path != GameScenePath)
            {
                EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                state.OpenedScene = true;
            }

            return state;
        }

        private static void RestoreSceneState(SceneSetupState state)
        {
            if (state.OpenedScene && !string.IsNullOrEmpty(state.PreviousScenePath) && state.PreviousScenePath != GameScenePath)
            {
                EditorSceneManager.OpenScene(state.PreviousScenePath, OpenSceneMode.Single);
            }
        }
    }
}
