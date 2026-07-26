using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameScene Inspection 후 SceneManagerSetup 복원 및 씬 계약 검증 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class GameSceneStandardDoorContractTests
    {
        private SceneSetup[] m_previousSceneSetup;
        private const string ScenePath = "Assets/_Game/Scenes/GameScene.unity";

        private static readonly long[] ExpectedStandardDoorFileIds = new long[]
        {
            64560826L,
            349714532L,
            387995571L,
            717457138L,
            786942812L,
            1003791507L,
            1879261905L
        };

        /// <summary>
        /// [기능]: 테스트 실행 전 현재 작업 환경의 SceneManagerSetup을 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            m_previousSceneSetup = EditorSceneManager.GetSceneManagerSetup();
        }

        /// <summary>
        /// [기능]: 테스트 완료 후 이전 SceneManagerSetup으로 복원합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            if (m_previousSceneSetup != null && m_previousSceneSetup.Length > 0)
            {
                EditorSceneManager.RestoreSceneManagerSetup(m_previousSceneSetup);
            }
        }

        /// <summary>
        /// [기능]: GameScene 탐색/검사 실행 후 테스트 초기 씬 설정(SceneManagerSetup)이 정확하게 복원되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameSceneContract_RestoresExactSceneManagerSetup_AfterInspection()
        {
            SceneSetup[] beforeSetup = EditorSceneManager.GetSceneManagerSetup();

            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                isLoaded = gameScene.IsValid() && gameScene.isLoaded;
                Assert.IsTrue(isLoaded, "GameScene이 정상 로드되어야 합니다.");
            }
            finally
            {
                if (isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }

                if (m_previousSceneSetup != null && m_previousSceneSetup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(m_previousSceneSetup);
                }
            }

            SceneSetup[] afterSetup = EditorSceneManager.GetSceneManagerSetup();

            Assert.AreEqual(beforeSetup.Length, afterSetup.Length, "SceneManagerSetup 항목 수가 일치해야 합니다.");
            for (int i = 0; i < beforeSetup.Length; i++)
            {
                Assert.AreEqual(beforeSetup[i].path, afterSetup[i].path, $"[{i}] 씬 경로가 동일해야 합니다.");
                Assert.AreEqual(beforeSetup[i].isLoaded, afterSetup[i].isLoaded, $"[{i}] 씬 로드 상태가 동일해야 합니다.");
                Assert.AreEqual(beforeSetup[i].isActive, afterSetup[i].isActive, $"[{i}] 활성 씬 상태가 동일해야 합니다.");
            }
        }

        /// <summary>
        /// [기능]: GameScene의 GameManager가 m_standardDoorOpenDistance = 3m 설정을 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameScene_GameManagerHasThreeMeterStandardDoorDistance()
        {
            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                isLoaded = gameScene.IsValid() && gameScene.isLoaded;
                Assert.IsTrue(isLoaded, "GameScene이 정상 로드되어야 합니다.");

                GameManager gameManager = FindGameManagerInScene(gameScene);
                Assert.IsNotNull(gameManager, "GameScene 내에서 GameManager를 찾을 수 있어야 합니다.");

                SerializedObject so = new SerializedObject(gameManager);
                SerializedProperty distProp = so.FindProperty("m_standardDoorOpenDistance");
                Assert.IsNotNull(distProp, "m_standardDoorOpenDistance 직렬화 필드가 존재해야 합니다.");
                Assert.AreEqual(3f, distProp.floatValue, 0.0001f, "m_standardDoorOpenDistance는 3m이어야 합니다.");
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
        /// [기능]: GameScene의 GameManager가 정확히 지정된 7개의 일반문 fileID를 참조하고 VaultController가 미포함되었는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameScene_GameManagerReferencesExactlySevenExpectedStandardDoors()
        {
            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                isLoaded = gameScene.IsValid() && gameScene.isLoaded;
                Assert.IsTrue(isLoaded, "GameScene이 정상 로드되어야 합니다.");

                GameManager gameManager = FindGameManagerInScene(gameScene);
                Assert.IsNotNull(gameManager, "GameScene 내에서 GameManager를 찾을 수 있어야 합니다.");

                SerializedObject so = new SerializedObject(gameManager);
                SerializedProperty doorsProp = so.FindProperty("m_standardDoors");
                Assert.IsNotNull(doorsProp, "m_standardDoors 직렬화 필드가 존재해야 합니다.");
                Assert.AreEqual(ExpectedStandardDoorFileIds.Length, doorsProp.arraySize, "m_standardDoors 배열 크기는 7이어야 합니다.");

                for (int i = 0; i < ExpectedStandardDoorFileIds.Length; i++)
                {
                    SerializedProperty elemProp = doorsProp.GetArrayElementAtIndex(i);
                    Object referencedObject = elemProp.objectReferenceValue;
                    Assert.IsNotNull(referencedObject, $"[{i}] 번째 m_standardDoors 항목은 null이 아니어야 합니다.");

                    Component comp = referencedObject as Component;
                    Assert.IsNotNull(comp, $"[{i}] 번째 m_standardDoors 항목은 Component이어야 합니다.");
                    Assert.IsNull(comp.GetComponent<VaultController>(), $"[{i}] 번째 m_standardDoors 항목에 VaultController가 포함되면 안 됩니다.");

                    GlobalObjectId gid = GlobalObjectId.GetGlobalObjectIdSlow(referencedObject);
                    Assert.AreEqual((ulong)ExpectedStandardDoorFileIds[i], gid.targetObjectId, $"[{i}] 번째 일반문의 fileID가 일치해야 합니다.");
                }
            }
            finally
            {
                if (isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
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
    }
}

