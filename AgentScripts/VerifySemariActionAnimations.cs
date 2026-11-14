using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
/// <summary>[기능]: 실제 클립의 세 동물 액션 포즈를 임시 Editor 씬에서 캡처한다. [작성자]: 윤승종</summary>
public static class VerifySemariActionAnimations
{
    public static string Capture()
    {
        string output = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads/Semari_영상_20261114_unity66/action_animations");
        Directory.CreateDirectory(output);
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewPreviewScene();
        var roots = new System.Collections.Generic.List<GameObject>();
        var graphs = new System.Collections.Generic.List<PlayableGraph>();
        try
        {
            var camera = new GameObject("ActionPreviewCamera").AddComponent<Camera>();
            SceneManager.MoveGameObjectToScene(camera.gameObject,scene); camera.scene=scene;
            camera.transform.position=new Vector3(0,1.5f,-4.6f); camera.transform.LookAt(new Vector3(0,.5f,0)); camera.fieldOfView=42;
            camera.backgroundColor=new Color(.12f,.14f,.18f); camera.clearFlags=CameraClearFlags.SolidColor;
            var light=new GameObject("Light").AddComponent<Light>();SceneManager.MoveGameObjectToScene(light.gameObject,scene);
            light.type=LightType.Directional;light.intensity=2;light.transform.rotation=Quaternion.Euler(35,-25,0);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);SceneManager.MoveGameObjectToScene(floor,scene);floor.transform.position=new Vector3(0,-.08f,0);floor.transform.localScale=new Vector3(8,.1f,3);
            foreach(string action in new[]{"Kick","Punch","Crawl"})
            {
                int i=0;
                foreach(string animal in new[]{"Dog","Cat","Hamster"})
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_"+animal+".prefab");
                    var root=Object.Instantiate(prefab,new Vector3(-1.3f+i++*1.3f,0,0),Quaternion.Euler(0,160,0));SceneManager.MoveGameObjectToScene(root,scene);roots.Add(root);
                    var animator=root.GetComponentInChildren<Animator>();var overrides=(AnimatorOverrideController)animator.runtimeAnimatorController;var common=(AnimatorController)overrides.runtimeAnimatorController;
                    var clip=overrides[(AnimationClip)common.layers[0].stateMachine.states.Single(s=>s.state.name==action).state.motion];
                    var graph=PlayableGraph.Create("ActionPose");graphs.Add(graph);graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var playable=AnimationClipPlayable.Create(graph,clip);AnimationPlayableOutput.Create(graph,"Pose",animator).SetSourcePlayable(playable);graph.Play();playable.SetTime(clip.length*.4);graph.Evaluate(0);
                }
                var target=new RenderTexture(1600,900,24);var image=new Texture2D(1600,900,TextureFormat.RGB24,false);var previous=RenderTexture.active;
                try {camera.targetTexture=target;camera.Render();RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();File.WriteAllBytes(Path.Combine(output,action+"_editor_preview.png"),image.EncodeToPNG());}
                finally {camera.targetTexture=null;RenderTexture.active=previous;Object.DestroyImmediate(image);target.Release();Object.DestroyImmediate(target);}
                foreach(var graph in graphs)graph.Destroy();graphs.Clear();foreach(var root in roots)Object.DestroyImmediate(root);roots.Clear();
            }
        }
        finally {foreach(var graph in graphs)graph.Destroy();EditorSceneManager.ClosePreviewScene(scene);if(original.IsValid())SceneManager.SetActiveScene(original);}
        return output;
    }
}
