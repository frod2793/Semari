using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MeasurePlayerStride
{
    public static object Run()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var results = new List<object>();
        try
        {
            foreach (string character in new[] {"Dog", "Cat", "Monkey"})
            {
                string path = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab" : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                try
                {
                    model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                    var animator = model.GetComponentInChildren<Animator>(true);
                    animator.runtimeAnimatorController = null;
                    foreach (string name in new[] {"Walk", "Sprint", "CrouchWalk", "ProneCrawl", "SitIdle_" + character})
                    {
                        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/" + name + ".anim");
                        var samples = new List<object>();
                        float minZ = float.PositiveInfinity, maxZ = float.NegativeInfinity;
                        for (int i = 0; i <= 16; i++)
                        {
                            clip.SampleAnimation(animator.gameObject, clip.length * i / 16f);
                            var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                            var hand = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
                            minZ = Mathf.Min(minZ, foot.z); maxZ = Mathf.Max(maxZ, foot.z);
                            samples.Add(new {phase = i / 16f, footY = foot.y, footZ = foot.z, handY = hand.y, handZ = hand.z});
                        }
                        results.Add(new {character, clip = name, duration = clip.length, footTravel = maxZ - minZ,
                            approximateSpeed = 2f * (maxZ - minZ) / clip.length, samples = samples.ToArray()});
                    }
                }
                finally { Object.DestroyImmediate(model); }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        return results.ToArray();
    }
}
