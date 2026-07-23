using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GW_Devpirot.Tests.UI
{
    /// <summary>
    /// [기능]: GameScene.unity 내 InteractionUI 컴포넌트의 m_holdProgressFill 및 m_holdTargetText 직렬화 참조 유효성을 검증하는 에디터 계약 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class InteractionUISceneContractTests
    {
        private const string GameScenePath = "Assets/_Game/Scenes/GameScene.unity";
        private const BindingFlags InstancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>
        /// [기능]: GameScene의 InteractionUI에 m_holdProgressFill과 m_holdTargetText가 모두 직렬화 연결되어 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GameScene_InteractionUI_HasValidHoldUIReferences()
        {
            Scene previousScene = SceneManager.GetActiveScene();
            Scene gameScene = SceneManager.GetSceneByPath(GameScenePath);
            bool openedScene = !gameScene.IsValid() || !gameScene.isLoaded;

            try
            {
                if (openedScene)
                {
                    gameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
                }

                InteractionUI interactionUI = null;
                GameObject[] rootObjects = gameScene.GetRootGameObjects();
                foreach (GameObject root in rootObjects)
                {
                    interactionUI = root.GetComponentInChildren<InteractionUI>(true);
                    if (interactionUI != null)
                    {
                        break;
                    }
                }

                Assert.IsNotNull(interactionUI, $"GameScene에서 InteractionUI 컴포넌트를 찾을 수 없습니다: {GameScenePath}");

                Image holdProgressFill = ReadPrivateField<Image>(interactionUI, "m_holdProgressFill");
                Component holdTargetText = ReadPrivateField<Component>(interactionUI, "m_holdTargetText");

                Assert.IsNotNull(holdProgressFill, $"m_holdProgressFill이 직렬화 할당되지 않았습니다: {GameScenePath}");
                Assert.IsNotNull(holdTargetText, $"m_holdTargetText가 직렬화 할당되지 않았습니다: {GameScenePath}");
            }
            finally
            {
                if (openedScene && gameScene.IsValid() && gameScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }

        private static T ReadPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, InstancePrivate);
            Assert.IsNotNull(field, $"직렬화 필드를 찾을 수 없습니다: {target.GetType().Name}.{fieldName}");
            return (T)field.GetValue(target);
        }
    }
}
