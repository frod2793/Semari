using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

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

            const string scenePath = "Assets/_Game/Scenes/GameScene.unity";
            Scene gameScene = default;
            bool isLoaded = false;

            try
            {
                gameScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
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
    }
}
