#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using GW_Devpirot.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: GameScene의 Map_OBJ 렌더러를 정사영 이미지와 좌표 정의 에셋으로 베이크합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class MinimapMapBaker
    {
        #region 내부 상수 (Private Constants)
        private const string k_GameScenePath = "Assets/_Game/Scenes/GameScene.unity";
        private const string k_ImagePath = "Assets/_Game/Art_2D/Minimap/GameSceneMinimap.png";
        private const string k_DefinitionPath = "Assets/_Game/Data/Minimap/GameSceneMinimapDefinition.asset";
        private const int k_TextureSize = 1024;
        private const float k_BoundsPadding = 2.0f;
        private const float k_CameraSafetyMargin = 10.0f;
        private const float k_DefaultZoom = 10.0f;
        #endregion

        /// <summary>
        /// [기능]: GameScene의 Map_OBJ를 PNG와 MinimapMapDefinition 에셋으로 베이크합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 메뉴와 CI에서 공통으로 호출하는 미니맵 베이크 진입점을 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Minimap/Bake GameScene Minimap")]
        public static void BakeGameScene()
        {
            Scene previousActiveScene = SceneManager.GetActiveScene();
            bool previousActiveSceneWasDirty = previousActiveScene.IsValid() && previousActiveScene.isDirty;
            Object[] previousSelection = Selection.objects;
            Scene gameScene = FindLoadedScene(k_GameScenePath);
            bool openedScene = !gameScene.IsValid();

            try
            {
                if (openedScene)
                {
                    gameScene = EditorSceneManager.OpenScene(k_GameScenePath, OpenSceneMode.Additive);
                }

                BakeScene(gameScene);
                Debug.Log($"[MinimapMapBaker] GameScene 미니맵 베이크를 완료했습니다: {k_ImagePath}");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[MinimapMapBaker] GameScene 미니맵 베이크에 실패했습니다: {exception.Message}");
                throw;
            }
            finally
            {
                Selection.objects = previousSelection;

                if (openedScene && gameScene.IsValid() && gameScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }

                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                    if (!previousActiveSceneWasDirty && previousActiveScene.isDirty)
                    {
                        EditorSceneManager.MarkSceneClean(previousActiveScene);
                    }
                }
            }
        }

        /// <summary>
        /// [기능]: 로드된 GameScene에서 렌더러 경계 계산, 캡처 및 에셋 갱신을 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬을 저장하지 않는 베이크 본체를 추가했습니다.
        /// </summary>
        private static void BakeScene(Scene gameScene)
        {
            bool sceneWasDirty = gameScene.isDirty;
            GameObject mapRoot = FindMapRoot(gameScene);
            try
            {
                Renderer[] renderers = mapRoot.GetComponentsInChildren<Renderer>(false);
                Bounds bounds = CalculateBounds(renderers);
                float squareExtent = Mathf.Max(bounds.size.x + k_BoundsPadding * 2.0f,
                    bounds.size.z + k_BoundsPadding * 2.0f);

                if (!IsPositiveFinite(squareExtent))
                {
                    throw new InvalidOperationException("Map_OBJ의 X/Z 캡처 범위가 올바른 양의 유한값이 아닙니다.");
                }

                Vector2 worldCenter = new Vector2(bounds.center.x, bounds.center.z);
                Vector2 worldSize = new Vector2(squareExtent, squareExtent);
                int bakeLayer = FindUnusedRendererLayer();
                byte[] pngBytes = CapturePng(gameScene, renderers, bounds, squareExtent, bakeLayer);
                WriteImage(pngBytes);
                Sprite sprite = ImportSprite();
                WriteDefinition(sprite, worldCenter, worldSize);
            }
            finally
            {
                if (!sceneWasDirty && gameScene.isDirty)
                {
                    EditorSceneManager.MarkSceneClean(gameScene);
                }
            }
        }

        /// <summary>
        /// [기능]: 지정 경로의 씬이 이미 로드되어 있는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 씬 재사용을 위한 검색 로직을 추가했습니다.
        /// </summary>
        private static Scene FindLoadedScene(string scenePath)
        {
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (scene.isLoaded && scene.path == scenePath)
                {
                    return scene;
                }
            }

            return default;
        }

        /// <summary>
        /// [기능]: GameScene에서 이름이 정확히 Map_OBJ인 유일한 오브젝트를 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 한정 Map_OBJ 검색과 중복 검증을 추가했습니다.
        /// </summary>
        private static GameObject FindMapRoot(Scene scene)
        {
            GameObject found = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                Transform[] transforms = roots[rootIndex].GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < transforms.Length; index++)
                {
                    if (transforms[index].name != "Map_OBJ")
                    {
                        continue;
                    }

                    if (found != null)
                    {
                        throw new InvalidOperationException("GameScene에 이름이 Map_OBJ인 오브젝트가 둘 이상 있습니다.");
                    }

                    found = transforms[index].gameObject;
                }
            }

            if (found == null)
            {
                throw new InvalidOperationException("GameScene에서 이름이 정확히 Map_OBJ인 오브젝트를 찾을 수 없습니다.");
            }

            return found;
        }

        /// <summary>
        /// [기능]: 활성화되고 enabled 상태인 렌더러의 월드 경계를 결합합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 유효 렌더러와 유한 경계 검증을 추가했습니다.
        /// </summary>
        private static Bounds CalculateBounds(Renderer[] renderers)
        {
            bool hasBounds = false;
            Bounds combinedBounds = default;
            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer renderer = renderers[index];
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Bounds rendererBounds = renderer.bounds;
                if (!IsFinite(rendererBounds.center) || !IsFinite(rendererBounds.size))
                {
                    throw new InvalidOperationException($"Map_OBJ 렌더러의 경계가 유한값이 아닙니다: {renderer.name}");
                }

                if (!hasBounds)
                {
                    combinedBounds = rendererBounds;
                    hasBounds = true;
                }
                else
                {
                    combinedBounds.Encapsulate(rendererBounds);
                }
            }

            if (!hasBounds)
            {
                throw new InvalidOperationException("Map_OBJ 아래에 활성화되고 enabled 상태인 Renderer가 없습니다.");
            }

            return combinedBounds;
        }

        /// <summary>
        /// [기능]: 로드된 모든 씬의 활성 Renderer가 사용하지 않는 임시 베이크 레이어를 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 Renderer와 충돌하지 않는 레이어를 31번부터 역순으로 선택합니다.
        /// </summary>
        private static int FindUnusedRendererLayer()
        {
            bool[] usedLayers = new bool[32];
            for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
            {
                Scene scene = SceneManager.GetSceneAt(sceneIndex);
                if (!scene.isLoaded)
                {
                    continue;
                }

                GameObject[] roots = scene.GetRootGameObjects();
                for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
                {
                    Renderer[] renderers = roots[rootIndex].GetComponentsInChildren<Renderer>(false);
                    for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
                    {
                        Renderer renderer = renderers[rendererIndex];
                        if (renderer.enabled && renderer.gameObject.activeInHierarchy)
                        {
                            usedLayers[renderer.gameObject.layer] = true;
                        }
                    }
                }
            }

            for (int layer = 31; layer >= 0; layer--)
            {
                if (!usedLayers[layer])
                {
                    return layer;
                }
            }

            throw new InvalidOperationException("로드된 씬의 모든 레이어가 활성 Renderer에 사용 중이어서 미니맵을 격리할 수 없습니다.");
        }

        /// <summary>
        /// [기능]: 대상 렌더러만 임시 레이어로 격리해 투명 RGBA PNG 데이터를 캡처합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정사각 정사영 캡처와 모든 임시 상태 복원을 추가했습니다.
        /// </summary>
        private static byte[] CapturePng(
            Scene gameScene,
            Renderer[] renderers,
            Bounds bounds,
            float squareExtent,
            int bakeLayer)
        {
            Dictionary<GameObject, int> originalLayers = new Dictionary<GameObject, int>();
            RenderTexture previousActive = RenderTexture.active;
            RenderTexture renderTexture = null;
            Texture2D texture = null;
            GameObject cameraObject = null;

            try
            {
                for (int index = 0; index < renderers.Length; index++)
                {
                    Renderer renderer = renderers[index];
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                    {
                        continue;
                    }

                    GameObject rendererObject = renderer.gameObject;
                    if (!originalLayers.ContainsKey(rendererObject))
                    {
                        originalLayers.Add(rendererObject, rendererObject.layer);
                        rendererObject.layer = bakeLayer;
                    }
                }

                cameraObject = new GameObject("Minimap Bake Camera") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(cameraObject, gameScene);
                Camera bakeCamera = cameraObject.AddComponent<Camera>();
                float cameraHeight = bounds.max.y + k_CameraSafetyMargin;
                bakeCamera.transform.SetPositionAndRotation(
                    new Vector3(bounds.center.x, cameraHeight, bounds.center.z),
                    Quaternion.Euler(90.0f, 0.0f, 0.0f));
                bakeCamera.orthographic = true;
                bakeCamera.orthographicSize = squareExtent * 0.5f;
                bakeCamera.nearClipPlane = 0.1f;
                bakeCamera.farClipPlane = Mathf.Max(k_CameraSafetyMargin * 2.0f, cameraHeight - bounds.min.y + k_CameraSafetyMargin);
                bakeCamera.clearFlags = CameraClearFlags.SolidColor;
                bakeCamera.backgroundColor = Color.clear;
                bakeCamera.cullingMask = 1 << bakeLayer;
                bakeCamera.allowHDR = false;
                bakeCamera.allowMSAA = false;

                renderTexture = new RenderTexture(k_TextureSize, k_TextureSize, 24, RenderTextureFormat.ARGB32)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                renderTexture.Create();
                bakeCamera.targetTexture = renderTexture;
                bakeCamera.Render();

                RenderTexture.active = renderTexture;
                texture = new Texture2D(k_TextureSize, k_TextureSize, TextureFormat.RGBA32, false, false)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.ReadPixels(new Rect(0, 0, k_TextureSize, k_TextureSize), 0, 0, false);
                texture.Apply(false, false);
                return texture.EncodeToPNG();
            }
            finally
            {
                foreach (KeyValuePair<GameObject, int> originalLayer in originalLayers)
                {
                    if (originalLayer.Key != null)
                    {
                        originalLayer.Key.layer = originalLayer.Value;
                    }
                }

                RenderTexture.active = previousActive;
                if (renderTexture != null)
                {
                    renderTexture.Release();
                    Object.DestroyImmediate(renderTexture);
                }

                if (texture != null)
                {
                    Object.DestroyImmediate(texture);
                }

                if (cameraObject != null)
                {
                    Object.DestroyImmediate(cameraObject);
                }
            }
        }

        /// <summary>
        /// [기능]: 캡처된 PNG를 지정 출력 경로에 기록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 유효 캡처 이후에만 출력 파일을 갱신하도록 추가했습니다.
        /// </summary>
        private static void WriteImage(byte[] pngBytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(k_ImagePath));
            File.WriteAllBytes(k_ImagePath, pngBytes);
        }

        /// <summary>
        /// [기능]: PNG를 단일 비압축 Sprite로 가져오고 로드 결과를 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 전용 TextureImporter 설정을 추가했습니다.
        /// </summary>
        private static Sprite ImportSprite()
        {
            AssetDatabase.ImportAsset(k_ImagePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(k_ImagePath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("미니맵 PNG의 TextureImporter를 가져올 수 없습니다.");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;
            importer.SaveAndReimport();

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(k_ImagePath);
            if (sprite == null)
            {
                throw new InvalidOperationException("가져온 미니맵 PNG에서 Sprite를 로드할 수 없습니다.");
            }

            return sprite;
        }

        /// <summary>
        /// [기능]: 기존 GUID를 유지하며 미니맵 정의의 직렬화 필드를 생성 또는 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Sprite와 실제 정사각 캡처 범위를 정의 에셋에 기록합니다.
        /// </summary>
        private static void WriteDefinition(Sprite sprite, Vector2 worldCenter, Vector2 worldSize)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(k_DefinitionPath));
            MinimapMapDefinition definition = AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(k_DefinitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<MinimapMapDefinition>();
                AssetDatabase.CreateAsset(definition, k_DefinitionPath);
            }

            SerializedObject serializedDefinition = new SerializedObject(definition);
            serializedDefinition.FindProperty("m_mapSprite").objectReferenceValue = sprite;
            serializedDefinition.FindProperty("m_worldCenter").vector2Value = worldCenter;
            serializedDefinition.FindProperty("m_worldSize").vector2Value = worldSize;
            serializedDefinition.FindProperty("m_northRotation").floatValue = 0.0f;
            serializedDefinition.FindProperty("m_defaultZoom").floatValue = k_DefaultZoom;
            serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// [기능]: 실수 값이 NaN 또는 무한대가 아닌지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 렌더러 경계 검증을 위한 유한값 판정을 추가했습니다.
        /// </summary>
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>
        /// [기능]: 벡터의 모든 성분이 유한값인지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 렌더러 경계 벡터 검증을 추가했습니다.
        /// </summary>
        private static bool IsFinite(Vector3 value)
        {
            return IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        }

        /// <summary>
        /// [기능]: 값이 양의 유한값인지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 캡처 범위 검증을 추가했습니다.
        /// </summary>
        private static bool IsPositiveFinite(float value)
        {
            return value > 0.0f && IsFinite(value);
        }
    }
}
#endif
