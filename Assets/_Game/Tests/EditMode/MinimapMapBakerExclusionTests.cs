using System;
using System.Reflection;
using GW_Devpirot.Editor;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 미니맵 베이크 제외 marker가 Renderer 수집 범위에 적용되는지 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MinimapMapBakerExclusionTests
    {
        /// <summary>
        /// [기능]: MinimapBakeExclude가 붙은 ancestor 아래 Renderer만 베이크 대상에서 제외되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이름과 무관한 명시적 hierarchy 제외 계약의 RED 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CollectIncludedRenderers_ExcludesRendererUnderMarkedAncestor()
        {
            Type markerType = typeof(MinimapMapBaker).Assembly.GetType("GW_Devpirot.Editor.MinimapBakeExclude");
            Assert.IsNotNull(markerType, "MinimapBakeExclude marker 컴포넌트가 필요합니다.");

            MethodInfo collectMethod = typeof(MinimapMapBaker).GetMethod(
                "CollectIncludedRenderers",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(collectMethod, "베이커가 marker를 적용하는 Renderer 수집 메서드를 제공해야 합니다.");

            GameObject root = new GameObject("MapRoot");
            GameObject excludedAncestor = new GameObject("ArbitraryExcludedGroup");
            GameObject excludedObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject includedObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                excludedAncestor.transform.SetParent(root.transform);
                excludedObject.name = "ExcludedRendererWithoutNameConvention";
                excludedObject.transform.SetParent(excludedAncestor.transform);
                includedObject.name = "IncludedRenderer";
                includedObject.transform.SetParent(root.transform);
                excludedAncestor.AddComponent(markerType);

                Renderer[] result = collectMethod.Invoke(null, new object[] { root }) as Renderer[];
                Assert.IsNotNull(result);
                CollectionAssert.Contains(result, includedObject.GetComponent<Renderer>());
                CollectionAssert.DoesNotContain(result, excludedObject.GetComponent<Renderer>());
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// [기능]: 임시 캡처 복제본만 단색 재질을 사용하고 원본 Renderer 재질은 보존하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 바닥과 경계 단색화가 원본 씬 재질을 변경하지 않는 RED 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void ApplySimplifiedMaterials_ChangesCloneOnlyAndSeparatesFloorFromBoundary()
        {
            MethodInfo applyMethod = typeof(MinimapMapBaker).GetMethod(
                "ApplySimplifiedMaterials",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(applyMethod, "베이커가 임시 복제본 단색화 메서드를 제공해야 합니다.");

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Assert.IsNotNull(shader, "URP Unlit shader가 필요합니다.");

            Material originalMaterial = new Material(shader);
            Material floorMaterial = new Material(shader);
            Material boundaryMaterial = new Material(shader);
            GameObject original = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject clone = null;
            try
            {
                original.name = "Floor";
                original.transform.localScale = new Vector3(8.0f, 0.1f, 8.0f);
                Renderer originalRenderer = original.GetComponent<Renderer>();
                originalRenderer.sharedMaterial = originalMaterial;

                clone = Object.Instantiate(original);
                GameObject boundary = GameObject.CreatePrimitive(PrimitiveType.Cube);
                boundary.name = "Wall";
                boundary.transform.SetParent(clone.transform);
                boundary.transform.localScale = new Vector3(0.1f, 30.0f, 1.0f);

                applyMethod.Invoke(null, new object[] { clone, floorMaterial, boundaryMaterial });

                Assert.AreSame(originalMaterial, originalRenderer.sharedMaterial,
                    "원본 Renderer 재질은 변경되면 안 됩니다.");
                Assert.AreSame(floorMaterial, clone.GetComponent<Renderer>().sharedMaterial,
                    "낮고 넓은 바닥 Renderer에는 밝은 바닥 재질이 필요합니다.");
                Assert.AreSame(boundaryMaterial, boundary.GetComponent<Renderer>().sharedMaterial,
                    "세로 경계 Renderer에는 대비되는 경계 재질이 필요합니다.");
            }
            finally
            {
                Object.DestroyImmediate(original);
                if (clone != null)
                {
                    Object.DestroyImmediate(clone);
                }

                Object.DestroyImmediate(originalMaterial);
                Object.DestroyImmediate(floorMaterial);
                Object.DestroyImmediate(boundaryMaterial);
            }
        }

        /// <summary>
        /// [기능]: 로컬, 원격, 출구 마커 텍스처가 32×32 RGBA와 투명 배경을 사용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 재생성 가능한 마커 텍스처 생성기의 RED 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void CreateMarkerTexture_AllKindsProduce32PixelRgbaWithTransparentBackground()
        {
            Type markerKindType = typeof(MinimapMapBaker).GetNestedType(
                "MarkerIconKind",
                BindingFlags.NonPublic);
            MethodInfo createMethod = typeof(MinimapMapBaker).GetMethod(
                "CreateMarkerTexture",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(markerKindType, "마커 종류 계약이 필요합니다.");
            Assert.IsNotNull(createMethod, "마커 텍스처 생성기가 필요합니다.");

            string[] markerKinds = { "LocalPlayer", "RemotePlayer", "Exit" };
            for (int kindIndex = 0; kindIndex < markerKinds.Length; kindIndex++)
            {
                Texture2D texture = null;
                try
                {
                    object markerKind = Enum.Parse(markerKindType, markerKinds[kindIndex]);
                    texture = createMethod.Invoke(null, new[] { markerKind }) as Texture2D;
                    Assert.IsNotNull(texture);
                    Assert.AreEqual(32, texture.width);
                    Assert.AreEqual(32, texture.height);
                    Assert.AreEqual(TextureFormat.RGBA32, texture.format);

                    Color32[] pixels = texture.GetPixels32();
                    Assert.That(Array.Exists(pixels, pixel => pixel.a == 0), Is.True,
                        $"{markerKinds[kindIndex]} 마커에는 투명 배경이 필요합니다.");
                    Assert.That(Array.Exists(pixels, pixel => pixel.a > 0), Is.True,
                        $"{markerKinds[kindIndex]} 마커에는 보이는 픽셀이 필요합니다.");
                }
                finally
                {
                    if (texture != null)
                    {
                        Object.DestroyImmediate(texture);
                    }
                }
            }
        }

        /// <summary>
        /// [기능]: 캡처 복제본의 ReflectionProbe와 Light를 비활성화하고 Renderer는 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: URP 전역 probe/light 상태를 오염시키지 않는 캡처 정리 RED 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void SanitizeCaptureClone_DisablesProbeAndLightsButKeepsRenderer()
        {
            MethodInfo sanitizeMethod = typeof(MinimapMapBaker).GetMethod(
                "SanitizeCaptureClone",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(sanitizeMethod, "캡처 clone의 비-Renderer 렌더 컴포넌트 정리가 필요합니다.");

            GameObject root = new GameObject("CaptureClone");
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(root.transform);
            ReflectionProbe probe = cube.AddComponent<ReflectionProbe>();
            Light light = cube.AddComponent<Light>();
            try
            {
                sanitizeMethod.Invoke(null, new object[] { root });

                Assert.IsFalse(probe.enabled);
                Assert.IsFalse(light.enabled);
                Assert.IsTrue(cube.GetComponent<Renderer>().enabled);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// [기능]: GameScene의 측정용 계층 두 곳에 명시적 미니맵 제외 marker가 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Test_C_Size 전체 subtree와 Box의 씬 자산 계약 RED 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void GameScene_MeasurementHierarchiesHaveMinimapBakeExcludeMarkers()
        {
            const string gameScenePath = "Assets/_Game/Scenes/GameScene.unity";
            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene gameScene = SceneManager.GetSceneByPath(gameScenePath);
            bool openedScene = !gameScene.IsValid() || !gameScene.isLoaded;

            try
            {
                if (openedScene)
                {
                    gameScene = EditorSceneManager.OpenScene(gameScenePath, OpenSceneMode.Additive);
                }

                bool sceneWasDirty = gameScene.isDirty;
                Transform mapRoot = FindTransformInScene(gameScene, "Map_OBJ");
                Assert.IsNotNull(mapRoot, "GameScene에 Map_OBJ가 필요합니다.");

                Transform testSize = mapRoot.Find("Testmap/Test_C_Size");
                Transform box = mapRoot.Find("Testmap/Box");
                Assert.IsNotNull(testSize, "Map_OBJ/Testmap/Test_C_Size 경로가 필요합니다.");
                Assert.IsNotNull(box, "Map_OBJ/Testmap/Box 경로가 필요합니다.");
                Assert.IsNotNull(testSize.GetComponent<MinimapBakeExclude>(),
                    "Map_OBJ/Testmap/Test_C_Size 전체 subtree에 MinimapBakeExclude marker가 필요합니다.");
                Assert.IsNotNull(box.GetComponent<MinimapBakeExclude>(),
                    "Map_OBJ/Testmap/Box에 MinimapBakeExclude marker가 필요합니다.");
                Assert.AreEqual(sceneWasDirty, gameScene.isDirty, "씬 계약 검사가 GameScene dirty 상태를 변경하면 안 됩니다.");
            }
            finally
            {
                if (openedScene && gameScene.IsValid() && gameScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }

                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
            }
        }

        /// <summary>
        /// [기능]: 지정 Scene 전체에서 이름이 정확히 일치하는 Transform 하나를 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 자산 계약 경로의 Map_OBJ 검색을 추가했습니다.
        /// </summary>
        private static Transform FindTransformInScene(Scene scene, string objectName)
        {
            Transform found = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                Transform[] transforms = roots[rootIndex].GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < transforms.Length; index++)
                {
                    if (transforms[index].name != objectName)
                    {
                        continue;
                    }

                    Assert.IsNull(found, $"{scene.path}에 이름이 {objectName}인 오브젝트가 하나만 있어야 합니다.");
                    found = transforms[index];
                }
            }

            return found;
        }
    }
}
