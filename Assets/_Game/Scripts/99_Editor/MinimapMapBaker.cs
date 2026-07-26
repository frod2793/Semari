#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using GW_Devpirot.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo("GW_Devpirot.EditMode.Tests")]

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
        private const string k_LocalPlayerIconPath = "Assets/_Game/Art_2D/Minimap/MinimapLocalPlayer.png";
        private const string k_RemotePlayerIconPath = "Assets/_Game/Art_2D/Minimap/MinimapRemotePlayer.png";
        private const string k_ExitIconPath = "Assets/_Game/Art_2D/Minimap/MinimapExit.png";
        private const int k_TextureSize = 1024;
        private const int k_MarkerTextureSize = 32;
        private const float k_BoundsPadding = 2.0f;
        private const float k_CameraSafetyMargin = 10.0f;
        private const float k_DefaultZoom = 3.0f;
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
            Object[] previousSelection = Selection.objects;
            Scene gameScene = default;
            bool openedScene = false;
            bool restoreEmptyUntitledScene = false;
            bool emptyUntitledSceneWasActive = false;
            bool replaceLastUntitledScene = false;

            try
            {
                restoreEmptyUntitledScene = PrepareRestorableEmptyUntitledScene(
                    previousActiveScene,
                    out emptyUntitledSceneWasActive,
                    out replaceLastUntitledScene);
                gameScene = FindLoadedScene(k_GameScenePath);
                openedScene = !gameScene.IsValid();
                if (openedScene)
                {
                    OpenSceneMode openMode = replaceLastUntitledScene ? OpenSceneMode.Single : OpenSceneMode.Additive;
                    gameScene = EditorSceneManager.OpenScene(k_GameScenePath, openMode);
                }

                OutputTransaction outputTransaction = new OutputTransaction(k_ImagePath, k_DefinitionPath);
                ExecuteBakeOutputsAtomically(
                    outputTransaction,
                    () => BakeScene(gameScene),
                    GenerateMarkerAssets);
                Debug.Log($"[MinimapMapBaker] GameScene 미니맵 베이크를 완료했습니다: {k_ImagePath}");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[MinimapMapBaker] GameScene 미니맵 베이크에 실패했습니다: {exception.Message}");
                throw;
            }
            finally
            {
                if (!replaceLastUntitledScene && openedScene && gameScene.IsValid() && gameScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }

                Scene restoredEmptyScene = default;
                if (restoreEmptyUntitledScene)
                {
                    NewSceneMode mode = replaceLastUntitledScene || SceneManager.sceneCount == 0
                        ? NewSceneMode.Single
                        : NewSceneMode.Additive;
                    restoredEmptyScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
                }

                if (emptyUntitledSceneWasActive && restoredEmptyScene.IsValid())
                {
                    SceneManager.SetActiveScene(restoredEmptyScene);
                }
                else if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }

                Selection.objects = previousSelection;
            }
        }

        /// <summary>
        /// [기능]: 깨끗한 빈 untitled scene을 임시로 닫거나 마지막 scene 교체 대상으로 준비합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 마지막 loaded scene은 Single open으로 교체하도록 복원 상태를 기록합니다.
        /// </summary>
        private static bool PrepareRestorableEmptyUntitledScene(
            Scene previousActiveScene,
            out bool wasActive,
            out bool replaceLastScene)
        {
            wasActive = false;
            replaceLastScene = false;
            Scene untitledScene = default;
            int untitledCount = 0;
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (!scene.isLoaded || !string.IsNullOrEmpty(scene.path))
                {
                    continue;
                }

                untitledCount++;
                untitledScene = scene;
            }

            if (untitledCount == 0)
            {
                return false;
            }

            if (untitledCount > 1)
            {
                throw new InvalidOperationException("미저장 씬이 둘 이상입니다. 미저장 씬을 저장하거나 닫은 뒤 다시 베이크하세요.");
            }

            if (untitledScene.isDirty || untitledScene.rootCount > 0)
            {
                throw new InvalidOperationException("미저장 씬에 변경 또는 오브젝트가 있습니다. 미저장 씬을 저장하거나 닫은 뒤 다시 베이크하세요.");
            }

            wasActive = previousActiveScene == untitledScene;
            if (SceneManager.sceneCount == 1)
            {
                replaceLastScene = true;
                return true;
            }

            if (!EditorSceneManager.CloseScene(untitledScene, true))
            {
                throw new InvalidOperationException("빈 미저장 씬을 임시로 닫을 수 없습니다.");
            }

            return true;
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
            GameObject mapRoot = FindMapRoot(gameScene);
            Renderer[] renderers = CollectIncludedRenderers(mapRoot);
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
            byte[] pngBytes = CapturePng(mapRoot, bounds, squareExtent, bakeLayer);
            OutputTransaction outputTransaction = new OutputTransaction(k_ImagePath, k_DefinitionPath);
            OutputTransaction.Snapshot outputSnapshot = outputTransaction.Capture();
            try
            {
                WriteImage(pngBytes);
                Sprite sprite = ImportSprite();
                WriteDefinition(sprite, worldCenter, worldSize);
            }
            catch (Exception)
            {
                try
                {
                    outputTransaction.Restore(outputSnapshot);
                }
                catch (Exception rollbackException)
                {
                    Debug.LogError($"[MinimapMapBaker] 출력 롤백에도 실패했습니다: {rollbackException}");
                }

                throw;
            }

            Debug.Log($"[MinimapMapBaker] 캡처 범위 중심 {worldCenter}, 크기 {worldSize}");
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
        /// [기능]: 로드된 모든 씬의 GameObject와 프로젝트 명명 규칙이 사용하지 않는 임시 베이크 레이어를 찾습니다.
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
                    Transform[] transforms = roots[rootIndex].GetComponentsInChildren<Transform>(true);
                    for (int transformIndex = 0; transformIndex < transforms.Length; transformIndex++)
                    {
                        usedLayers[transforms[transformIndex].gameObject.layer] = true;
                    }
                }
            }

            for (int layer = 31; layer >= 8; layer--)
            {
                if (!usedLayers[layer] && string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
                {
                    return layer;
                }
            }

            throw new InvalidOperationException("사용되지 않고 프로젝트 이름도 지정되지 않은 사용자 레이어가 없어 미니맵을 격리할 수 없습니다.");
        }

        /// <summary>
        /// [기능]: 대상 렌더러만 임시 레이어로 격리해 투명 RGBA PNG 데이터를 캡처합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정사각 정사영 캡처와 모든 임시 상태 복원을 추가했습니다.
        /// </summary>
        private static byte[] CapturePng(
            GameObject mapRoot,
            Bounds bounds,
            float squareExtent,
            int bakeLayer)
        {
            RenderTexture previousActive = RenderTexture.active;
            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene temporaryScene = default;
            RenderTexture renderTexture = null;
            Texture2D texture = null;
            GameObject cameraObject = null;
            Camera bakeCamera = null;
            GameObject mapClone = null;
            Material floorMaterial = null;
            Material boundaryMaterial = null;

            try
            {
                temporaryScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                if (SceneManager.GetActiveScene() != temporaryScene)
                {
                    SceneManager.SetActiveScene(temporaryScene);
                    if (SceneManager.GetActiveScene() != temporaryScene)
                    {
                        throw new InvalidOperationException("미니맵 임시 Additive scene을 active scene으로 설정할 수 없습니다.");
                    }
                }

                mapClone = Object.Instantiate(mapRoot);
                mapClone.name = $"{mapRoot.name} (Minimap Bake Clone)";
                mapClone.hideFlags = HideFlags.DontSave;
                mapClone.transform.SetPositionAndRotation(mapRoot.transform.position, mapRoot.transform.rotation);
                mapClone.transform.localScale = mapRoot.transform.lossyScale;
                SceneManager.MoveGameObjectToScene(mapClone, temporaryScene);

                SanitizeCaptureClone(mapClone);
                MinimapBakeExclude[] exclusionMarkers = mapClone.GetComponentsInChildren<MinimapBakeExclude>(true);
                for (int index = 0; index < exclusionMarkers.Length; index++)
                {
                    exclusionMarkers[index].gameObject.SetActive(false);
                }

                Transform[] cloneTransforms = mapClone.GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < cloneTransforms.Length; index++)
                {
                    cloneTransforms[index].gameObject.layer = bakeLayer;
                }

                Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
                if (unlitShader == null)
                {
                    throw new InvalidOperationException("미니맵 단색 캡처에 필요한 URP Unlit shader를 찾을 수 없습니다.");
                }

                floorMaterial = CreateBakeMaterial(unlitShader, new Color(0.82f, 0.86f, 0.88f, 1.0f));
                boundaryMaterial = CreateBakeMaterial(unlitShader, new Color(0.08f, 0.48f, 0.52f, 1.0f));
                ApplySimplifiedMaterials(mapClone, floorMaterial, boundaryMaterial);

                Bounds cloneBounds = CalculateBounds(CollectIncludedRenderers(mapClone));
                if (!Approximately(bounds.center, cloneBounds.center, 0.01f)
                    || !Approximately(bounds.size, cloneBounds.size, 0.01f))
                {
                    throw new InvalidOperationException(
                        $"Map_OBJ clone 경계가 원본과 일치하지 않습니다. 원본 {bounds}, clone {cloneBounds}");
                }

                cameraObject = new GameObject("Minimap Bake Camera") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(cameraObject, temporaryScene);
                bakeCamera = cameraObject.AddComponent<Camera>();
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
                GraphicsFence captureFence = Graphics.CreateGraphicsFence(
                    GraphicsFenceType.AsyncQueueSynchronisation,
                    SynchronisationStageFlags.PixelProcessing);
                Graphics.WaitOnAsyncGraphicsFence(captureFence);

                RenderTexture.active = renderTexture;
                texture = new Texture2D(k_TextureSize, k_TextureSize, TextureFormat.RGBA32, false, false)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                texture.ReadPixels(new Rect(0, 0, k_TextureSize, k_TextureSize), 0, 0, false);
                texture.Apply(false, false);
                ValidateCapturedTexture(texture);
                return texture.EncodeToPNG();
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }

                if (bakeCamera != null)
                {
                    bakeCamera.targetTexture = null;
                }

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

                if (mapClone != null)
                {
                    Object.DestroyImmediate(mapClone);
                }

                if (floorMaterial != null)
                {
                    Object.DestroyImmediate(floorMaterial);
                }

                if (boundaryMaterial != null)
                {
                    Object.DestroyImmediate(boundaryMaterial);
                }

                if (temporaryScene.IsValid() && temporaryScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(temporaryScene, true);
                }
            }
        }

        /// <summary>
        /// [기능]: 미니맵 캡처에 필요 없는 clone의 probe와 light 등록을 비활성화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: URP 전역 probe/light 상태와 비동기 렌더 작업의 파기 경쟁을 방지합니다.
        /// </summary>
        private static void SanitizeCaptureClone(GameObject mapClone)
        {
            ReflectionProbe[] probes = mapClone.GetComponentsInChildren<ReflectionProbe>(true);
            for (int index = 0; index < probes.Length; index++)
            {
                probes[index].enabled = false;
            }

            Light[] lights = mapClone.GetComponentsInChildren<Light>(true);
            for (int index = 0; index < lights.Length; index++)
            {
                lights[index].enabled = false;
            }
        }

        /// <summary>
        /// [기능]: 임시 캡처용 불투명 단색 재질을 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 원본 자산을 변경하지 않는 미니맵 전용 임시 재질을 추가했습니다.
        /// </summary>
        private static Material CreateBakeMaterial(Shader shader, Color color)
        {
            Material material = new Material(shader)
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = color
            };
            material.SetColor("_BaseColor", color);
            return material;
        }

        /// <summary>
        /// [기능]: 임시 복제본의 바닥과 세로 경계를 서로 다른 단색 재질로 단순화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 낮고 넓은 Renderer는 밝은 바닥색, 나머지는 청록 경계색으로 교체합니다.
        /// </summary>
        private static void ApplySimplifiedMaterials(
            GameObject mapClone,
            Material floorMaterial,
            Material boundaryMaterial)
        {
            Renderer[] renderers = CollectIncludedRenderers(mapClone);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Renderer renderer = renderers[rendererIndex];
                Vector3 size = renderer.bounds.size;
                float horizontalExtent = Mathf.Max(size.x, size.z);
                Material material = size.y <= horizontalExtent * 0.25f
                    ? floorMaterial
                    : boundaryMaterial;
                Material[] materials = renderer.sharedMaterials;
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    materials[materialIndex] = material;
                }

                renderer.sharedMaterials = materials;
            }
        }

        /// <summary>
        /// [기능]: 미니맵 로컬, 원격, 출구 마커 PNG를 프로젝트 자산으로 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 32×32 RGBA 마커를 베이크와 함께 재생성하도록 추가했습니다.
        /// </summary>
        private static void GenerateMarkerAssets()
        {
            string[] paths = { k_LocalPlayerIconPath, k_RemotePlayerIconPath, k_ExitIconPath };
            GenerateMarkerAssetsAtomically(paths, path =>
            {
                MarkerIconKind markerKind = path == k_LocalPlayerIconPath
                    ? MarkerIconKind.LocalPlayer
                    : path == k_RemotePlayerIconPath
                        ? MarkerIconKind.RemotePlayer
                        : MarkerIconKind.Exit;
                WriteMarkerAsset(path, markerKind);
            });
        }

        /// <summary>
        /// [기능]: 지도/Definition 갱신과 마커 생성을 하나의 최상위 원자적 출력으로 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 마커 단계 실패 시 앞서 갱신한 지도와 Definition까지 복원합니다.
        /// </summary>
        private static void ExecuteBakeOutputsAtomically(
            OutputTransaction outputTransaction,
            Action writeMap,
            Action writeMarkers)
        {
            OutputTransaction.Snapshot snapshot = outputTransaction.Capture();
            try
            {
                writeMap();
                writeMarkers();
            }
            catch (Exception writeException)
            {
                try
                {
                    outputTransaction.Restore(snapshot);
                }
                catch (Exception rollbackException)
                {
                    throw new AggregateException(
                        "미니맵 전체 출력과 지도 원복이 실패했습니다.",
                        writeException,
                        rollbackException);
                }

                throw;
            }
        }

        /// <summary>
        /// [기능]: 모든 마커를 기록하고 중간 실패 시 PNG, meta와 importer를 전체 복원합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 세 마커의 부분 갱신을 막는 최소 출력 트랜잭션을 추가했습니다.
        /// </summary>
        private static void GenerateMarkerAssetsAtomically(string[] paths, Action<string> writeAsset)
        {
            bool[] existed = new bool[paths.Length];
            byte[][] bytes = new byte[paths.Length][];
            bool[] metaExisted = new bool[paths.Length];
            byte[][] metaBytes = new byte[paths.Length][];
            string[] importerJson = new string[paths.Length];
            for (int index = 0; index < paths.Length; index++)
            {
                string path = paths[index];
                existed[index] = File.Exists(path);
                bytes[index] = existed[index] ? File.ReadAllBytes(path) : null;
                metaExisted[index] = File.Exists($"{path}.meta");
                metaBytes[index] = metaExisted[index] ? File.ReadAllBytes($"{path}.meta") : null;
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                importerJson[index] = importer != null ? EditorJsonUtility.ToJson(importer) : null;
            }

            try
            {
                for (int index = 0; index < paths.Length; index++)
                {
                    writeAsset(paths[index]);
                }
            }
            catch (Exception writeException)
            {
                List<Exception> rollbackExceptions = new List<Exception>();
                for (int index = 0; index < paths.Length; index++)
                {
                    try
                    {
                        RestoreMarkerImage(
                            paths[index],
                            existed[index],
                            bytes[index],
                            metaExisted[index],
                            metaBytes[index],
                            importerJson[index]);
                    }
                    catch (Exception rollbackException)
                    {
                        rollbackExceptions.Add(rollbackException);
                    }
                }

                if (rollbackExceptions.Count == 0)
                {
                    throw;
                }

                rollbackExceptions.Insert(0, writeException);
                throw new AggregateException("마커 출력과 원복 일부가 실패했습니다.", rollbackExceptions);
            }
        }

        /// <summary>
        /// [기능]: 지정 마커를 PNG로 저장하고 단일 Sprite로 가져옵니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 Unity importer와 meta가 생성되는 공통 출력 경로를 추가했습니다.
        /// </summary>
        private static void WriteMarkerAsset(string path, MarkerIconKind markerKind)
        {
            Texture2D texture = CreateMarkerTexture(markerKind);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    throw new InvalidOperationException($"마커 PNG의 TextureImporter를 가져올 수 없습니다: {path}");
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// [기능]: 투명 배경에 종류별 32×32 미니맵 마커를 그립니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 노란 화살표, 흰 원형, 녹색 출구 문양을 코드로 재생성합니다.
        /// </summary>
        private static Texture2D CreateMarkerTexture(MarkerIconKind markerKind)
        {
            Texture2D texture = new Texture2D(
                k_MarkerTextureSize,
                k_MarkerTextureSize,
                TextureFormat.RGBA32,
                false,
                false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[k_MarkerTextureSize * k_MarkerTextureSize];

            for (int y = 0; y < k_MarkerTextureSize; y++)
            {
                for (int x = 0; x < k_MarkerTextureSize; x++)
                {
                    pixels[y * k_MarkerTextureSize + x] = GetMarkerPixel(markerKind, x, y);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>
        /// [기능]: 캡처가 1024×1024 RGBA이며 투명 배경과 보이는 구조를 모두 포함하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 완전 투명하거나 완전 불투명한 잘못된 베이크 출력을 거부합니다.
        /// </summary>
        private static void ValidateCapturedTexture(Texture2D texture)
        {
            if (texture == null
                || texture.width != k_TextureSize
                || texture.height != k_TextureSize
                || texture.format != TextureFormat.RGBA32)
            {
                throw new InvalidOperationException("미니맵 캡처는 1024×1024 RGBA32여야 합니다.");
            }

            bool hasTransparentPixel = false;
            bool hasVisiblePixel = false;
            Color32[] pixels = texture.GetPixels32();
            for (int index = 0; index < pixels.Length; index++)
            {
                hasTransparentPixel |= pixels[index].a == 0;
                hasVisiblePixel |= pixels[index].a > 0;
                if (hasTransparentPixel && hasVisiblePixel)
                {
                    return;
                }
            }

            throw new InvalidOperationException("미니맵 캡처에는 투명 배경과 보이는 구조 픽셀이 모두 필요합니다.");
        }

        /// <summary>
        /// [기능]: 마커 종류와 픽셀 좌표에 대응하는 RGBA 색상을 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 각 마커의 단순 기하 도형과 투명 외곽을 정의합니다.
        /// </summary>
        private static Color32 GetMarkerPixel(MarkerIconKind markerKind, int x, int y)
        {
            Color32 transparent = new Color32(0, 0, 0, 0);
            switch (markerKind)
            {
                case MarkerIconKind.LocalPlayer:
                    bool arrowHead = y >= 14 && y <= 27 && Mathf.Abs(x - 15) <= (27 - y);
                    bool arrowShaft = x >= 12 && x <= 18 && y >= 5 && y < 17;
                    return arrowHead || arrowShaft ? new Color32(255, 205, 48, 255) : transparent;

                case MarkerIconKind.RemotePlayer:
                    int dx = x - 15;
                    int dy = y - 15;
                    int radiusSquared = dx * dx + dy * dy;
                    if (radiusSquared <= 100)
                    {
                        return radiusSquared >= 72
                            ? new Color32(30, 42, 48, 255)
                            : new Color32(245, 248, 250, 255);
                    }

                    return transparent;

                case MarkerIconKind.Exit:
                    bool doorFrame = x >= 5 && x <= 20 && y >= 5 && y <= 26
                        && (x <= 8 || y >= 23 || x >= 17 && y >= 16);
                    bool exitArrow = x >= 11 && x <= 27
                        && (y >= 10 && y <= 14 || x >= 20 && Mathf.Abs(y - 12) <= 27 - x);
                    return doorFrame || exitArrow ? new Color32(70, 220, 110, 255) : transparent;

                default:
                    throw new ArgumentOutOfRangeException(nameof(markerKind), markerKind, null);
            }
        }

        private enum MarkerIconKind
        {
            LocalPlayer,
            RemotePlayer,
            Exit
        }

        /// <summary>
        /// [기능]: 마커 PNG, meta와 importer를 저장된 상태로 복원합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void RestoreMarkerImage(
            string path,
            bool existed,
            byte[] bytes,
            bool metaExisted,
            byte[] metaBytes,
            string importerJson)
        {
            if (!existed)
            {
                AssetDatabase.DeleteAsset(path);
                DeleteMarkerFile(path);
                DeleteMarkerFile($"{path}.meta");
                return;
            }

            File.WriteAllBytes(path, bytes);
            if (metaExisted)
            {
                File.WriteAllBytes($"{path}.meta", metaBytes);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException($"마커 PNG importer를 복원할 수 없습니다: {path}");
            }

            if (!string.IsNullOrEmpty(importerJson))
            {
                EditorJsonUtility.FromJsonOverwrite(importerJson, importer);
                importer.SaveAndReimport();
            }

            if (metaExisted)
            {
                File.WriteAllBytes($"{path}.meta", metaBytes);
            }
            else
            {
                DeleteMarkerFile($"{path}.meta");
            }
        }

        /// <summary>
        /// [기능]: 존재하는 마커 출력 파일만 삭제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void DeleteMarkerFile(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// [기능]: 두 월드 벡터가 지정 허용 오차 안에서 일치하는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 임시 Additive scene clone과 원본 Renderer 경계 일치 검증을 추가했습니다.
        /// </summary>
        private static bool Approximately(Vector3 left, Vector3 right, float tolerance)
        {
            return Mathf.Abs(left.x - right.x) <= tolerance
                && Mathf.Abs(left.y - right.y) <= tolerance
                && Mathf.Abs(left.z - right.z) <= tolerance;
        }

        /// <summary>
        /// [기능]: 활성 Renderer 중 자기 자신 또는 ancestor에 제외 marker가 없는 항목만 수집합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 명시적 MinimapBakeExclude 계층 계약을 베이크 입력에 적용합니다.
        /// </summary>
        private static Renderer[] CollectIncludedRenderers(GameObject mapRoot)
        {
            Renderer[] renderers = mapRoot.GetComponentsInChildren<Renderer>(false);
            List<Renderer> includedRenderers = new List<Renderer>();
            for (int index = 0; index < renderers.Length; index++)
            {
                Renderer renderer = renderers[index];
                if (renderer.enabled
                    && renderer.gameObject.activeInHierarchy
                    && renderer.GetComponentInParent<MinimapBakeExclude>(true) == null)
                {
                    includedRenderers.Add(renderer);
                }
            }

            return includedRenderers.ToArray();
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
            string temporaryPath = $"{k_ImagePath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllBytes(temporaryPath, pngBytes);
                if (File.Exists(k_ImagePath))
                {
                    File.Replace(temporaryPath, k_ImagePath, null);
                }
                else
                {
                    File.Move(temporaryPath, k_ImagePath);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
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
            TextureImporterPlatformSettings standaloneSettings = importer.GetPlatformTextureSettings("Standalone");
            standaloneSettings.overridden = false;
            importer.SetPlatformTextureSettings(standaloneSettings);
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
        /// [기능]: 출력 갱신 실패 시 복원할 PNG, importer 및 정의 에셋 상태를 저장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 출력 트랜잭션 스냅샷을 추가했습니다.
        /// </summary>
        internal sealed class OutputTransaction
        {
            private readonly string m_imagePath;
            private readonly string m_definitionPath;

            /// <summary>
            /// [기능]: 테스트 가능한 출력 트랜잭션 경로를 초기화합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 베이크와 테스트가 같은 롤백 구현을 사용하도록 분리했습니다.
            /// </summary>
            internal OutputTransaction(string imagePath, string definitionPath)
            {
                m_imagePath = imagePath;
                m_definitionPath = definitionPath;
            }

            /// <summary>
            /// [기능]: PNG/importer와 Definition의 명시적 직렬화 필드를 저장합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: Sprite GUID/localFileId를 포함한 롤백 스냅샷을 생성합니다.
            /// </summary>
            internal Snapshot Capture()
            {
                bool imageExisted = File.Exists(m_imagePath);
                byte[] imageBytes = imageExisted ? File.ReadAllBytes(m_imagePath) : null;
                bool imageMetaExisted = File.Exists($"{m_imagePath}.meta");
                byte[] imageMetaBytes = imageMetaExisted ? File.ReadAllBytes($"{m_imagePath}.meta") : null;
                TextureImporter importer = AssetImporter.GetAtPath(m_imagePath) as TextureImporter;
                string importerJson = importer != null ? EditorJsonUtility.ToJson(importer) : null;

                MinimapMapDefinition definition = AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(m_definitionPath);
                if (File.Exists(m_definitionPath) && definition == null)
                {
                    throw new InvalidOperationException("기존 미니맵 정의 파일을 MinimapMapDefinition으로 로드할 수 없습니다.");
                }

                if (definition == null)
                {
                    return new Snapshot(imageExisted, imageBytes, imageMetaExisted, imageMetaBytes, importerJson);
                }

                SerializedObject serializedDefinition = new SerializedObject(definition);
                Sprite sprite = serializedDefinition.FindProperty("m_mapSprite").objectReferenceValue as Sprite;
                string spriteGuid = null;
                long spriteLocalFileId = 0;
                if (sprite != null)
                {
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out spriteGuid, out spriteLocalFileId);
                }

                return new Snapshot(
                    imageExisted,
                    imageBytes,
                    imageMetaExisted,
                    imageMetaBytes,
                    importerJson,
                    serializedDefinition.FindProperty("m_worldCenter").vector2Value,
                    serializedDefinition.FindProperty("m_worldSize").vector2Value,
                    serializedDefinition.FindProperty("m_northRotation").floatValue,
                    serializedDefinition.FindProperty("m_defaultZoom").floatValue,
                    sprite == null,
                    sprite != null ? AssetDatabase.GetAssetPath(sprite) : null,
                    spriteGuid,
                    spriteLocalFileId);
            }

            /// <summary>
            /// [기능]: PNG/importer 복원 후 Definition 필드와 Sprite 참조를 명시적으로 복원합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: Definition JSON 덮어쓰기를 제거했습니다.
            /// </summary>
            internal void Restore(Snapshot snapshot)
            {
                List<Exception> exceptions = new List<Exception>();
                try
                {
                    RestoreImage(snapshot);
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                }

                try
                {
                    RestoreDefinition(snapshot);
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                }

                if (exceptions.Count > 0)
                {
                    throw new AggregateException("미니맵 출력 롤백 일부가 실패했습니다.", exceptions);
                }
            }

            /// <summary>
            /// [기능]: Definition의 스칼라 필드와 Sprite 참조를 이전 상태로 복원합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 이미지 롤백 실패와 독립적으로 Definition 롤백을 시도합니다.
            /// </summary>
            private void RestoreDefinition(Snapshot snapshot)
            {
                if (!snapshot.DefinitionExisted)
                {
                    DeleteAssetAndFiles(m_definitionPath);
                    return;
                }

                MinimapMapDefinition definition = AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(m_definitionPath);
                if (definition == null)
                {
                    throw new InvalidOperationException("기존 미니맵 정의 에셋을 복원할 수 없습니다.");
                }

                SerializedObject serializedDefinition = new SerializedObject(definition);
                serializedDefinition.FindProperty("m_worldCenter").vector2Value = snapshot.WorldCenter;
                serializedDefinition.FindProperty("m_worldSize").vector2Value = snapshot.WorldSize;
                serializedDefinition.FindProperty("m_northRotation").floatValue = snapshot.NorthRotation;
                serializedDefinition.FindProperty("m_defaultZoom").floatValue = snapshot.DefaultZoom;
                serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssets();

                Sprite sprite = snapshot.SpriteWasNull ? null : ResolveSprite(snapshot);
                serializedDefinition.Update();
                serializedDefinition.FindProperty("m_mapSprite").objectReferenceValue = sprite;
                serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(definition);
                AssetDatabase.SaveAssets();
            }

            /// <summary>
            /// [기능]: PNG bytes, meta와 importer를 이전 상태로 복원합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: Sprite 참조 해석 전에 이미지 import를 완료합니다.
            /// </summary>
            private void RestoreImage(Snapshot snapshot)
            {
                if (!snapshot.ImageExisted)
                {
                    DeleteAssetAndFiles(m_imagePath);
                    return;
                }

                File.WriteAllBytes(m_imagePath, snapshot.ImageBytes);
                if (snapshot.ImageMetaExisted)
                {
                    File.WriteAllBytes($"{m_imagePath}.meta", snapshot.ImageMetaBytes);
                }

                AssetDatabase.ImportAsset(m_imagePath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = AssetImporter.GetAtPath(m_imagePath) as TextureImporter;
                if (importer == null)
                {
                    throw new InvalidOperationException("기존 미니맵 PNG importer를 복원할 수 없습니다.");
                }

                if (!string.IsNullOrEmpty(snapshot.ImporterJson))
                {
                    EditorJsonUtility.FromJsonOverwrite(snapshot.ImporterJson, importer);
                    importer.SaveAndReimport();
                }

                if (!snapshot.ImageMetaExisted)
                {
                    DeleteFileIfPresent($"{m_imagePath}.meta");
                }
            }

            /// <summary>
            /// [기능]: 저장된 GUID/localFileId와 일치하는 Sprite를 복원된 이미지에서 찾습니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 동일 경로 단일 Sprite fallback을 포함합니다.
            /// </summary>
            private static Sprite ResolveSprite(Snapshot snapshot)
            {
                Object[] assets = AssetDatabase.LoadAllAssetsAtPath(snapshot.SpriteAssetPath);
                Sprite fallback = null;
                int spriteCount = 0;
                for (int index = 0; index < assets.Length; index++)
                {
                    Sprite candidate = assets[index] as Sprite;
                    if (candidate == null)
                    {
                        continue;
                    }

                    spriteCount++;
                    fallback = candidate;
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(candidate, out string guid, out long localFileId);
                    if (guid == snapshot.SpriteGuid && localFileId == snapshot.SpriteLocalFileId)
                    {
                        return candidate;
                    }
                }

                if (spriteCount == 1 && AssetDatabase.AssetPathToGUID(snapshot.SpriteAssetPath) == snapshot.SpriteGuid)
                {
                    return fallback;
                }

                throw new InvalidOperationException("기존 미니맵 Sprite의 GUID/localFileId 참조를 복원할 수 없습니다.");
            }

            /// <summary>
            /// [기능]: 신규 자산과 남은 파일/meta를 제거합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 신규 출력 롤백을 한 경로에서 처리합니다.
            /// </summary>
            private static void DeleteAssetAndFiles(string path)
            {
                AssetDatabase.DeleteAsset(path);
                DeleteFileIfPresent(path);
                DeleteFileIfPresent($"{path}.meta");
            }

            /// <summary>
            /// [기능]: 존재하는 파일만 제거합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-19
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 미등록 신규 파일 정리를 지원합니다.
            /// </summary>
            private static void DeleteFileIfPresent(string path)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }

            internal sealed class Snapshot
            {
                internal readonly bool ImageExisted;
                internal readonly byte[] ImageBytes;
                internal readonly bool ImageMetaExisted;
                internal readonly byte[] ImageMetaBytes;
                internal readonly string ImporterJson;
                internal readonly bool DefinitionExisted;
                internal readonly Vector2 WorldCenter;
                internal readonly Vector2 WorldSize;
                internal readonly float NorthRotation;
                internal readonly float DefaultZoom;
                internal readonly bool SpriteWasNull;
                internal readonly string SpriteAssetPath;
                internal readonly string SpriteGuid;
                internal readonly long SpriteLocalFileId;

                internal Snapshot(bool imageExisted, byte[] imageBytes, bool imageMetaExisted, byte[] imageMetaBytes, string importerJson)
                    : this(imageExisted, imageBytes, imageMetaExisted, imageMetaBytes, importerJson,
                        Vector2.zero, Vector2.zero, 0.0f, 0.0f, true, null, null, 0)
                {
                    DefinitionExisted = false;
                }

                internal Snapshot(
                    bool imageExisted, byte[] imageBytes, bool imageMetaExisted, byte[] imageMetaBytes,
                    string importerJson, Vector2 worldCenter, Vector2 worldSize, float northRotation,
                    float defaultZoom, bool spriteWasNull, string spriteAssetPath, string spriteGuid, long spriteLocalFileId)
                {
                    ImageExisted = imageExisted;
                    ImageBytes = imageBytes;
                    ImageMetaExisted = imageMetaExisted;
                    ImageMetaBytes = imageMetaBytes;
                    ImporterJson = importerJson;
                    DefinitionExisted = true;
                    WorldCenter = worldCenter;
                    WorldSize = worldSize;
                    NorthRotation = northRotation;
                    DefaultZoom = defaultZoom;
                    SpriteWasNull = spriteWasNull;
                    SpriteAssetPath = spriteAssetPath;
                    SpriteGuid = spriteGuid;
                    SpriteLocalFileId = spriteLocalFileId;
                }
            }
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
