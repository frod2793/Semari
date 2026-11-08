using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>[기능]: 타이틀의 실제 Missing Script만 제거하고 정상 직렬화 상태를 비교한다. [작성자]: 윤승종</summary>
public static class RemoveSemariTitleMissingScripts
{
    private const string m_title = "Assets/_Game/Scenes/TitleScene.unity";
    private const string m_output = "Temp/semari-title-missing-20261108/";

    /// <summary>[기능]: 승인된 세 원본 프리팹의 누락 5개만 API로 제거한다. [작성자]: 윤승종</summary>
    public static string ApplySourcePrefabs()
    {
        RequireTitle();
        string[] paths = { "Assets/_Game/Prefabs/RoomList.prefab", "Assets/_Game/Prefabs/Player_Text (TMP).prefab", "Assets/_Game/Prefabs/UI/SettingsPanel.prefab" };
        int[] expected = { 1, 1, 3 };
        int removed = 0;
        for (int i = 0; i < paths.Length; i++)
        {
            string path = paths[i];
            string prefix = m_output + "prefab-" + i;
            File.Copy(path, prefix + ".before.prefab", false);
            File.Copy(path + ".meta", prefix + ".before.meta", false);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                JObject before = PrefabSnapshot(root);
                File.WriteAllText(prefix + "-before.json", before.ToString());
                if (before.Value<int>("missingCount") != expected[i])
                {
                    throw new InvalidOperationException("승인된 누락 수와 다릅니다: " + path);
                }
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                    {
                        removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(child.gameObject);
                    }
                }
                JObject after = PrefabSnapshot(root);
                File.WriteAllText(prefix + "-after.json", after.ToString());
                Compare(before, after);
                if (after.Value<int>("missingCount") != 0)
                {
                    throw new InvalidOperationException("프리팹 누락이 남았습니다.");
                }
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success)
                {
                    throw new InvalidOperationException("프리팹 저장 실패: " + path);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        string result = JsonConvert.SerializeObject(new { removed, expected = 5, prefabCount = 3 });
        File.WriteAllText(m_output + "prefab-apply.json", result);
        return result;
    }

    /// <summary>[기능]: 프리팹 편집 객체의 정상 상태와 컴포넌트 순서를 기록한다. [작성자]: 윤승종</summary>
    private static JObject PrefabSnapshot(GameObject root)
    {
        Transform[] objects = root.GetComponentsInChildren<Transform>(true);
        var normal = objects.Select(t => new { path = PathOf(t), sibling = t.GetSiblingIndex(), t.gameObject.name, t.gameObject.activeSelf, t.gameObject.layer, t.gameObject.tag, flags = (int)t.gameObject.hideFlags, staticFlags = (int)GameObjectUtility.GetStaticEditorFlags(t.gameObject), components = t.GetComponents<Component>().Where(c => c != null).Select(c => new { instanceId = c.GetInstanceID(), type = c.GetType().AssemblyQualifiedName, json = EditorJsonUtility.ToJson(c) }).ToArray() }).ToArray();
        return JObject.FromObject(new { objectCount = objects.Length, normalComponentCount = normal.Sum(g => g.components.Length), missingCount = objects.Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)), normal });
    }

    /// <summary>[기능]: 검증에서 생성된 세션을 기존 Leave 핸들러로 종료한다. [작성자]: 윤승종</summary>
    public static string CleanupSession()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Semari_Lobby")
        {
            throw new InvalidOperationException("로비 PlayMode 정리 전용입니다.");
        }
        var view = UnityEngine.Object.FindFirstObjectByType<Semari.Presentation.Lobby.LobbyView>();
        view.GetType().GetMethod("func_OnLeaveClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
        return "기존 Leave 핸들러 호출 완료";
    }

    /// <summary>[기능]: 경고와 연관된 세 프리팹을 변경 없이 읽는다. [작성자]: 윤승종</summary>
    public static string InspectSourcePrefabs()
    {
        string[] paths = { "Assets/_Game/Prefabs/RoomList.prefab", "Assets/_Game/Prefabs/Player_Text (TMP).prefab", "Assets/_Game/Prefabs/UI/SettingsPanel.prefab" };
        var report = paths.Select(path => new { asset = path, missing = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Transform>(true).Where(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0).Select(t => new { path = PathOf(t), count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) }).ToArray() }).ToArray();
        string result = JsonConvert.SerializeObject(report, Formatting.Indented);
        File.WriteAllText(m_output + "source-prefabs-inspect.json", result);
        return result;
    }

    /// <summary>[기능]: clean 단독 타이틀의 삭제 전 상태를 기록한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        RequireTitle();
        Directory.CreateDirectory(m_output);
        JObject snapshot = Snapshot();
        File.WriteAllText(m_output + "before.json", snapshot.ToString());
        return Summary(snapshot);
    }

    /// <summary>[기능]: 백업 후 null MonoBehaviour 컴포넌트만 API로 제거하여 저장한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        RequireTitle();
        JObject before = JObject.Parse(File.ReadAllText(m_output + "before.json"));
        if (!JToken.DeepEquals(before, Snapshot()))
        {
            throw new InvalidOperationException("검사 후 씬 상태가 변경되었습니다.");
        }
        if (!File.Exists(m_output + "TitleScene.api-backup.unity"))
        {
            File.Copy(m_title, m_output + "TitleScene.api-backup.unity");
        }
        GameObject[] objects = Objects();
        int removed = 0;
        foreach (GameObject item in objects)
        {
            if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item) > 0)
            {
                removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(item);
            }
        }
        JObject after = Snapshot();
        File.WriteAllText(m_output + "after-unsaved.json", after.ToString());
        Compare(before, after);
        if (removed != before.Value<int>("missingCount") || after.Value<int>("missingCount") != 0)
        {
            throw new InvalidOperationException("제거 수 또는 잔여 누락 수 불일치입니다. 저장하지 않습니다.");
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), m_title))
        {
            throw new InvalidOperationException("타이틀 저장 실패입니다.");
        }
        return Validate();
    }

    /// <summary>[기능]: 정상 객체·컴포넌트·필드 보존과 누락 0을 확인한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        RequireTitle();
        JObject before = JObject.Parse(File.ReadAllText(m_output + "before.json"));
        JObject after = Snapshot();
        File.WriteAllText(m_output + "after.json", after.ToString());
        Compare(before, after);
        if (after.Value<int>("missingCount") != 0)
        {
            throw new InvalidOperationException("Missing Script가 남아 있습니다.");
        }
        string result = JsonConvert.SerializeObject(new { beforeMissing = before.Value<int>("missingCount"), afterMissing = 0, objects = after.Value<int>("objectCount"), normalComponents = after.Value<int>("normalComponentCount"), preserved = true, dirty = SceneManager.GetActiveScene().isDirty });
        File.WriteAllText(m_output + "validate.json", result);
        return result;
    }

    /// <summary>[기능]: 저장 가능한 단독 clean 편집 씬인지 확인한다. [작성자]: 윤승종</summary>
    private static void RequireTitle()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || EditorApplication.isCompiling || SceneManager.sceneCount != 1 || scene.path != m_title || scene.isDirty)
        {
            throw new InvalidOperationException("단독 clean TitleScene 편집 상태가 필요합니다.");
        }
    }

    /// <summary>[기능]: 비활성 객체를 포함한 현재 씬 객체를 반환한다. [작성자]: 윤승종</summary>
    private static GameObject[] Objects()
    {
        return SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
    }

    /// <summary>[기능]: 보존 대상과 누락 위치를 안정된 ID 순서로 직렬화한다. [작성자]: 윤승종</summary>
    private static JObject Snapshot()
    {
        GameObject[] objects = Objects();
        var normal = objects.Select(g => new
        {
            id = GlobalObjectId.GetGlobalObjectIdSlow(g).ToString(),
            path = PathOf(g.transform),
            parent = g.transform.parent != null ? GlobalObjectId.GetGlobalObjectIdSlow(g.transform.parent.gameObject).ToString() : "",
            sibling = g.transform.GetSiblingIndex(),
            g.name, g.layer, g.tag, g.activeSelf, flags = (int)g.hideFlags,
            staticFlags = (int)GameObjectUtility.GetStaticEditorFlags(g),
            components = g.GetComponents<Component>().Where(c => c != null).Select(c => new { id = GlobalObjectId.GetGlobalObjectIdSlow(c).ToString(), type = c.GetType().AssemblyQualifiedName, json = EditorJsonUtility.ToJson(c) }).ToArray()
        }).OrderBy(g => g.id).ToArray();
        var missing = objects.Where(g => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g) > 0).Select(g => new { path = PathOf(g.transform), count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g), prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) }).ToArray();
        return JObject.FromObject(new { objectCount = objects.Length, normalComponentCount = normal.Sum(g => g.components.Length), missingCount = missing.Sum(g => g.count), missing, normal });
    }

    /// <summary>[기능]: 누락 이외의 직렬화 상태가 동일함을 검사한다. [작성자]: 윤승종</summary>
    private static void Compare(JObject before, JObject after)
    {
        if (!JToken.DeepEquals(before["normal"], after["normal"]))
        {
            throw new InvalidOperationException("정상 객체 또는 컴포넌트 상태가 바뀌었습니다. 저장하지 않습니다.");
        }
    }

    /// <summary>[기능]: 검사 요약을 반환한다. [작성자]: 윤승종</summary>
    private static string Summary(JObject snapshot)
    {
        return JsonConvert.SerializeObject(new { objects = snapshot.Value<int>("objectCount"), normalComponents = snapshot.Value<int>("normalComponentCount"), missing = snapshot.Value<int>("missingCount"), locations = snapshot["missing"] });
    }

    /// <summary>[기능]: 계층 경로를 반환한다. [작성자]: 윤승종</summary>
    private static string PathOf(Transform value)
    {
        return value.parent != null ? PathOf(value.parent) + "/" + value.name : value.name;
    }
}
