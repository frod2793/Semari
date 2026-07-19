using System;
using System.Reflection;
using GW_Devpirot.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 미니맵 GPU 캡처의 RenderTexture 정리 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MinimapMapBakerRenderCleanupTests
    {
        /// <summary>
        /// [기능]: Camera targetTexture를 해제한 뒤 RenderTexture를 정리하여 경고가 발생하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 CapturePng cleanup 경고의 RED 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CapturePng_ReleasesCameraTargetBeforeRenderTexture()
        {
            MethodInfo captureMethod = typeof(MinimapMapBaker).GetMethod(
                "CapturePng",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(captureMethod);

            EditorSceneManager.OpenScene("Assets/_Game/Scenes/GameScene.unity", OpenSceneMode.Single);
            GameObject root = new GameObject("MinimapCleanupTestRoot");
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(root.transform);
            Renderer renderer = cube.GetComponent<Renderer>();
            bool receivedTargetTextureWarning = false;
            Application.LogCallback logCallback = (condition, stackTrace, logType) =>
            {
                if (condition.Contains("Releasing render texture that is set as Camera.targetTexture"))
                {
                    receivedTargetTextureWarning = true;
                }
            };

            Application.logMessageReceived += logCallback;
            bool previousIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;
            try
            {
                byte[] pngBytes = captureMethod.Invoke(
                    null,
                    new object[] { root, renderer.bounds, 4.0f, 31 }) as byte[];
                Assert.IsNotNull(pngBytes);
                Assert.Greater(pngBytes.Length, 0);
            }
            finally
            {
                Application.logMessageReceived -= logCallback;
                LogAssert.ignoreFailingMessages = previousIgnoreFailingMessages;
                Object.DestroyImmediate(root);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            Assert.IsFalse(receivedTargetTextureWarning,
                "RenderTexture를 해제하기 전에 Camera.targetTexture를 null로 복원해야 합니다.");
        }
    }
}
