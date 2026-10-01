using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class PreviewPlayerMotions
{
    public static object Run() => Render(false);
    public static object RunCycles() => Render(true);
    static object Render(bool cycles)
    {
        string output = "Temp/motion-preview";
        Directory.CreateDirectory(output);
        var scene = EditorSceneManager.NewPreviewScene();
        var metrics = new List<object>();
        try
        {
            var cameraObject = new GameObject("MotionPreviewCamera", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
            camera.cameraType = CameraType.Preview;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.17f, 0.20f, 0.24f);
            camera.orthographic = true;
            camera.orthographicSize = 1.5f;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 20f;
            var lightObject = new GameObject("MotionPreviewLight", typeof(Light));
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            var light = lightObject.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.6f;
            lightObject.transform.rotation = Quaternion.Euler(40f, -25f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(ground, scene);
            ground.transform.position = new Vector3(0f, -0.025f, 0f);
            ground.transform.localScale = new Vector3(4f, 0.05f, 4f);
            foreach (var character in new[] {"Dog", "Cat", "Monkey"})
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                    : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                var animator = model.GetComponentInChildren<Animator>();
                animator.runtimeAnimatorController = null;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var renderer in model.GetComponentsInChildren<Renderer>()) renderer.enabled = true;
                var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>();
                var bakedMeshes = new Mesh[skins.Length];
                for (int i = 0; i < skins.Length; i++)
                {
                    bakedMeshes[i] = new Mesh();
                    var baked = new GameObject("BakedPreview", typeof(MeshFilter), typeof(MeshRenderer));
                    baked.transform.SetParent(skins[i].transform, false);
                    baked.GetComponent<MeshFilter>().sharedMesh = bakedMeshes[i];
                    baked.GetComponent<MeshRenderer>().sharedMaterials = skins[i].sharedMaterials;
                    skins[i].enabled = false;
                }
                var sheet = new Texture2D(480 * (cycles ? 4 : 6), 480 * (cycles ? 4 : 1), TextureFormat.RGB24, false);
                var names = cycles ? new[] {"Walk", "CrouchWalk", "SitMove", "ProneCrawl"}.SelectMany(n => Enumerable.Repeat(n, 4)).ToArray()
                    : new[] {"Idle", "Walk", "Sprint", "CrouchIdle", "SitIdle", "ProneIdle"};
                for (int index = 0; index < names.Length; index++)
                {
                    string clipName = new[] {"Walk", "CrouchWalk", "SitIdle", "SitMove", "ProneCrawl"}.Contains(names[index])
                        ? names[index] + "_" + character : names[index];
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/" + clipName + ".anim");
                    float phase = cycles ? index % 4 * 0.25f : 0.25f;
                    clip.SampleAnimation(animator.gameObject, clip.length * phase);
                    for (int i = 0; i < skins.Length; i++) skins[i].BakeMesh(bakedMeshes[i]);
                    var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                    var head = animator.GetBoneTransform(HumanBodyBones.Head);
                    var feet = new[] {HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot}.Select(b => animator.GetBoneTransform(b).position).ToArray();
                    var hand = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
                    metrics.Add(new { character, clip = names[index], phase, hipsY = hips.position.y, headY = head.position.y,
                        headZ = head.position.z, footY = feet[0].y,
                        handY = hand.y, handZ = hand.z,
                        minY = skins.Select((s, i) => bakedMeshes[i].vertices.Min(v => s.transform.TransformPoint(v).y)).Min(),
                        maxY = skins.Select((s, i) => bakedMeshes[i].vertices.Max(v => s.transform.TransformPoint(v).y)).Max(),
                        humanScale = animator.humanScale,
                        bounds = model.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => new {r.name, active = r.gameObject.activeInHierarchy, r.bounds.size.y}).ToArray() });
                    cameraObject.transform.position = new Vector3(3.4f, 1.7f, 3.8f);
                    cameraObject.transform.LookAt(new Vector3(0f, 1f, 0f));
                    var rt = new RenderTexture(480, 480, 24);
                    camera.targetTexture = rt;
                    camera.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = rt;
                    var image = new Texture2D(480, 480, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0f, 0f, 480f, 480f), 0, 0);
                    image.Apply();
                    sheet.SetPixels(cycles ? index % 4 * 480 : index * 480, cycles ? (3 - index / 4) * 480 : 0, 480, 480, image.GetPixels());
                    File.WriteAllBytes(output + "/" + character + "_" + names[index] + (cycles ? "_" + (index % 4) : "") + ".png", image.EncodeToPNG());
                    RenderTexture.active = previous;
                    camera.targetTexture = null;
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(image);
                }
                sheet.Apply();
                File.WriteAllBytes(output + "/" + character + (cycles ? "_cycles.png" : "_poses.png"), sheet.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(sheet);
                UnityEngine.Object.DestroyImmediate(model);
                foreach (var mesh in bakedMeshes) UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        return new { output, order = cycles ? "Rows: Walk | CrouchWalk | SitMove | ProneCrawl; phases: 0 .25 .5 .75" : "Idle | Walk | Sprint | Crouch | Sit | Prone", metrics = metrics.ToArray() };
    }
}
