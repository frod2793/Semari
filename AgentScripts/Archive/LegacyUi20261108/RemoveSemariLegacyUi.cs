using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>[기능]: 승인된 구형 UI만 씬 API로 제거하고 보존 계약을 검사한다. [작성자]: 윤승종</summary>
public static class RemoveSemariLegacyUi
{
    private const string m_output = "Temp/semari-legacy-ui-removal-20261108/ab/";
    private static readonly string[] m_scenes = { "Assets/_Game/Scenes/TitleScene.unity", "Assets/_Game/Semari/Scenes/Semari_Lobby.unity", "Assets/_Game/Semari/Scenes/Semari_Level01.unity", "Assets/_Game/Semari/Scenes/Semari_LevelEntry.unity" };
    private static readonly long[][] m_ids = { new long[] {664366719,532813138,840208452,2066037808,1265048069,1958768513,1519051356,282672216}, new long[] {1435510492,469674178,647337333,2046286911,1948826026,1843288427,667203203,219004709,1913426035}, new long[] {1082853034,2076631579,1444427196,515570295,1578937668}, new long[] {647337333,1631890246,822232207,454081549} };
    private const string m_cdOutput = "Temp/semari-legacy-ui-removal-20261108/cd/";
    private static readonly string[] m_cdScenes = { "Assets/_Game/Scenes/GameScene.unity", "Assets/_Game/Scenes/OutGameScene.unity" };
    private static readonly string[] m_deleteAssets = { "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/=====[UI]==============.prefab", "Assets/_Game/Prefabs/Player_Text (TMP).prefab", "Assets/_Game/Prefabs/RoomList.prefab", "Assets/_Game/Prefabs/UI/SettingsPanel.prefab", "Assets/_Game/Prefabs/player_Text (TMP) 1.prefab", "Assets/_Game/Prefabs/Slot Prefab.prefab", "Assets/_Game/Prefabs/UI/EmojiFeedEntry.prefab", "Assets/_Game/Resources/MainTitle.uxml", "Assets/_Game/Resources/OutGamePanel.asset" };

    /// <summary>[기능]: C/D 승인 범위의 원본 API 상태와 삭제 합집합을 기록한다. [작성자]: 윤승종</summary>
    public static string InspectCd()
    {
        return VisitCd(false, true);
    }

    /// <summary>[기능]: C 씬을 먼저 정리한 뒤 소비자 없는 D 자산만 정확 삭제한다. [작성자]: 윤승종</summary>
    public static string ApplyCd()
    {
        string sceneResult = VisitCd(true, false);
        JArray deleted = new JArray();
        foreach (string path in m_deleteAssets)
        {
            if (!File.Exists(path))
            {
                if (File.Exists(path + ".meta"))
                {
                    throw new InvalidOperationException("고립 meta가 있습니다: " + path);
                }
                continue;
            }
            JArray consumers = Consumers(path);
            File.WriteAllText(m_cdOutput + "consumers-" + Array.IndexOf(m_deleteAssets, path) + ".json", consumers.ToString());
            if (consumers.Count > 0)
            {
                throw new InvalidOperationException("승인 집합 밖 또는 선행 소비자가 남았습니다: " + path);
            }
            JArray loadReferences = LoadingReferences(path);
            File.WriteAllText(m_cdOutput + "loading-" + Array.IndexOf(m_deleteAssets, path) + ".json", loadReferences.ToString());
            if (loadReferences.Count > 0)
            {
                throw new InvalidOperationException("문자열 또는 Addressables 소비자가 남았습니다: " + path);
            }
            string guid = AssetDatabase.AssetPathToGUID(path);
            JObject backup = BackupCd(path);
            backup["guid"] = guid;
            File.WriteAllText(m_cdOutput + "delete-" + Array.IndexOf(m_deleteAssets, path) + ".json", backup.ToString());
            if (!AssetDatabase.DeleteAsset(path))
            {
                throw new InvalidOperationException("정확 자산 삭제 실패: " + path);
            }
            if (File.Exists(path) || File.Exists(path + ".meta"))
            {
                throw new InvalidOperationException("자산 삭제 후 파일이 남았습니다: " + path);
            }
            deleted.Add(new JObject { ["path"] = path, ["guid"] = guid });
        }
        JObject result = new JObject { ["scenes"] = JArray.Parse(sceneResult), ["deletedAssets"] = deleted };
        File.WriteAllText(m_cdOutput + (deleted.Count == 0 ? "idempotent-receipt.json" : "apply-receipt.json"), result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: C/D 재로드 보존 계약과 삭제 자산 잔존 여부를 검사한다. [작성자]: 윤승종</summary>
    public static string ValidateCd()
    {
        foreach (string path in m_deleteAssets)
        {
            if (File.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path) != null)
            {
                throw new InvalidOperationException("삭제 자산이 남았습니다: " + path);
            }
        }
        return VisitCd(false, false);
    }

    /// <summary>[기능]: 첫 C 저장의 Fusion 자동 bake 부작용만 정확한 원본 백업 바이트로 복원한다. [작성자]: 윤승종</summary>
    public static string RestoreGameSceneForRetry()
    {
        RequireClean();
        if (SceneManager.GetActiveScene().path != m_scenes[0] || SceneManager.sceneCount != 1)
        {
            throw new InvalidOperationException("clean Title 단독 상태가 필요합니다.");
        }
        string differences = m_cdOutput + "differences-0.json";
        JArray diff = JArray.Parse(File.ReadAllText(differences));
        if (diff.Count != 73 || diff.Any(d => d["before"].Value<string>("type") != "Fusion.NetworkObject"))
        {
            throw new InvalidOperationException("알려진 자동 bake 차이만 복원할 수 있습니다.");
        }
        File.Copy(differences, m_cdOutput + "failed-bake-differences.json", false);
        File.Copy(m_cdScenes[0], m_cdOutput + "failed-bake-GameScene.unity", false);
        FileUtil.ReplaceFile(m_cdOutput + "backup/" + m_cdScenes[0], m_cdScenes[0]);
        AssetDatabase.ImportAsset(m_cdScenes[0], ImportAssetOptions.ForceUpdate);
        return "승인 C 씬의 최초 백업 바이트 복원 완료";
    }

    /// <summary>[기능]: 승인된 기존 누락 참조의 script 부재와 자동화 bake 훅 해제를 확인한다. [작성자]: 윤승종</summary>
    public static string ValidateMissingNormalizations()
    {
        RequireClean();
        JArray mappings = JArray.Parse(File.ReadAllText(m_cdOutput + "missing-normalization-evidence.json"));
        if (mappings.Count != 7)
        {
            throw new InvalidOperationException("누락 참조 예외 수 불일치");
        }
        foreach (JObject mapping in mappings)
        {
            string guid = mapping["targetScript"].Value<string>("guid");
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MonoScript script = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            bool missing = script == null || script.GetClass() == null;
            mapping["apiScriptAssetPath"] = path;
            mapping["apiScriptClassMissing"] = missing;
            if (!missing || mapping.Value<string>("beforeSerializedObject") != "null" || mapping.Value<string>("afterSerializedObject") != "null")
            {
                throw new InvalidOperationException("기존 누락 참조가 아닌 예외입니다.");
            }
        }
        var eventField = typeof(Fusion.Editor.NetworkObjectPostprocessor).GetField("OnBakeScene", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        Delegate handlers = eventField.GetValue(null) as Delegate;
        bool hookRemoved = handlers == null || !handlers.GetInvocationList().Any(handler => handler.Method.Name == "PreserveNetworkBake");
        if (!hookRemoved)
        {
            throw new InvalidOperationException("임시 bake 훅이 남았습니다.");
        }
        JObject result = new JObject { ["mappings"] = mappings, ["temporaryBakeHookRemoved"] = hookRemoved };
        File.WriteAllText(m_cdOutput + "missing-normalization-api-verified.json", result.ToString());
        return "기존 Missing 참조 7개와 bake 훅 해제 확인 완료";
    }

    /// <summary>[기능]: 외부 정상 소비자를 재검사하고 C 씬의 허용 변경만 적용한다. [작성자]: 윤승종</summary>
    private static string VisitCd(bool apply, bool inspect)
    {
        RequireClean();
        Directory.CreateDirectory(m_cdOutput);
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        JArray results = new JArray();
        try
        {
            for (int i = 0; i < m_cdScenes.Length; i++)
            {
                Scene scene = EditorSceneManager.OpenScene(m_cdScenes[i], OpenSceneMode.Single);
                List<GameObject> targets = i == 0 ? CdTargets(scene) : new List<GameObject>();
                HashSet<Object> removalObjects = new HashSet<Object>();
                int removedMissing = 0;
                foreach (GameObject target in targets)
                {
                    foreach (Transform t in target.GetComponentsInChildren<Transform>(true))
                    {
                        removalObjects.Add(t.gameObject);
                        removedMissing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                        foreach (Component c in t.GetComponents<Component>())
                        {
                            if (c != null)
                            {
                                removalObjects.Add(c);
                            }
                        }
                    }
                }
                GameObject uiManager = null;
                Component document = null;
                if (i == 1)
                {
                    uiManager = scene.GetRootGameObjects().Single(g => Id(g) == 2016233063);
                    document = uiManager.GetComponents<Component>().SingleOrDefault(c => c != null && Id(c) == 2016233064 && c.GetType().FullName == "UnityEngine.UIElements.UIDocument");
                    if (document != null)
                    {
                        removalObjects.Add(document);
                    }
                    removedMissing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(uiManager);
                    if (removedMissing > 1)
                    {
                        throw new InvalidOperationException("OutGame 누락 수가 승인과 다릅니다.");
                    }
                }
                JObject current = Snapshot(scene);
                current["removed"] = new JArray(removalObjects.Select(Key));
                current["removedMissing"] = removedMissing;
                current["removedGoCount"] = removalObjects.Count(o => o is GameObject);
                current["rootCount"] = targets.Count;
                JArray external = ExternalConsumers(scene, removalObjects);
                File.WriteAllText(m_cdOutput + "external-" + i + ".json", external.ToString());
                if (external.Count > 0)
                {
                    throw new InvalidOperationException("새 정상 외부 소비자가 있습니다. 범위 확장이 필요합니다.");
                }
                string beforePath = m_cdOutput + "before-" + i + ".json";
                if (inspect)
                {
                    if (File.Exists(beforePath))
                    {
                        File.WriteAllText(m_cdOutput + "inspect-current-" + i + ".json", current.ToString());
                    }
                    else
                    {
                        File.WriteAllText(beforePath, current.ToString());
                        BackupCd(m_cdScenes[i]);
                    }
                }
                else
                {
                    if (!File.Exists(beforePath))
                    {
                        throw new InvalidOperationException("InspectCd 선행 실행이 필요합니다.");
                    }
                    if (apply && removalObjects.Count + removedMissing > 0)
                    {
                        if (i == 0)
                        {
                            foreach (GameObject target in targets)
                            {
                                Object.DestroyImmediate(target);
                            }
                        }
                        else
                        {
                            if (document != null)
                            {
                                Object.DestroyImmediate(document);
                            }
                            if (removedMissing == 1 && GameObjectUtility.RemoveMonoBehavioursWithMissingScript(uiManager) != 1)
                            {
                                throw new InvalidOperationException("승인 missing 제거 수 불일치");
                            }
                        }
                        EditorSceneManager.MarkSceneDirty(scene);
                        SaveCdWithoutBake(scene);
                        scene = EditorSceneManager.OpenScene(m_cdScenes[i], OpenSceneMode.Single);
                    }
                    JObject after = Snapshot(scene);
                    CompareCd(JObject.Parse(File.ReadAllText(beforePath)), after, i);
                    if (i == 0)
                    {
                        Transform canvas = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Single(t => Id(t.gameObject) == 1451502197);
                        if (canvas.childCount != 0 || canvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).Length != 0 || CdTargets(scene).Count != 0)
                        {
                            throw new InvalidOperationException("GameScene 구 UI가 남았습니다.");
                        }
                    }
                    else if (scene.GetRootGameObjects().Single(g => Id(g) == 2016233063).GetComponent<UnityEngine.UIElements.UIDocument>() != null || GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(scene.GetRootGameObjects().Single(g => Id(g) == 2016233063)) != 0)
                    {
                        throw new InvalidOperationException("OutGame 구 UI 컴포넌트가 남았습니다.");
                    }
                    File.WriteAllText(m_cdOutput + "after-" + i + ".json", after.ToString());
                    current = after;
                }
                results.Add(new JObject { ["scene"] = m_cdScenes[i], ["targetsThisRun"] = targets.Count, ["normalObjects"] = ((JObject)current["objects"]).Count, ["missing"] = current["missing"], ["dangling"] = current["dangling"] });
            }
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
        File.WriteAllText(m_cdOutput + (inspect ? "inspect" : apply ? "scenes-apply" : "validate") + "-receipt.json", results.ToString());
        return results.ToString();
    }

    /// <summary>[기능]: 중첩 승인 루트를 합집합으로 만들어 상위 루트를 한 번만 제거한다. [작성자]: 윤승종</summary>
    private static List<GameObject> CdTargets(Scene scene)
    {
        long[] ids = {1790212493,2126406723,1679519264,1706647119,998088747,1573736712,854498425,1546658653,481266282,1507089012,913078870,229415561};
        List<GameObject> all = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GlobalObjectId id = GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject);
                if (ids.Contains(Id(t.gameObject)) || ((long)id.targetObjectId == 5685732601946053375 && (long)id.targetPrefabId == 7292445008246834901))
                {
                    if (t.parent == null || Hierarchy(t).IndexOf("=====[UI]==============/Canvas/", StringComparison.Ordinal) != 0)
                    {
                        throw new InvalidOperationException("C 계층 경계 불일치");
                    }
                    all.Add(t.gameObject);
                }
            }
        }
        return all.Where(g => !all.Any(parent => parent != g && g.transform.IsChildOf(parent.transform))).ToList();
    }

    /// <summary>[기능]: UI 삭제 저장 동안만 Fusion 공식 처리 훅으로 무관한 네트워크 bake를 생략한다. [작성자]: 윤승종</summary>
    private static void SaveCdWithoutBake(Scene scene)
    {
        Fusion.Editor.NetworkObjectPostprocessor.OnBakeScene += PreserveNetworkBake;
        try
        {
            if (!EditorSceneManager.SaveScene(scene))
            {
                throw new InvalidOperationException("C 씬 저장 실패");
            }
        }
        finally
        {
            Fusion.Editor.NetworkObjectPostprocessor.OnBakeScene -= PreserveNetworkBake;
        }
    }

    /// <summary>[기능]: 승인된 C 씬 UI 편집에서는 기존 네트워크 직렬화 상태를 유지한다. [작성자]: 윤승종</summary>
    private static void PreserveNetworkBake(Fusion.Editor.NetworkObjectBakeSceneArgs args)
    {
        if (m_cdScenes.Contains(args.Scene.path))
        {
            args.Handled = true;
        }
    }

    /// <summary>[기능]: 삭제 집합 밖의 살아있는 정상 컴포넌트가 삭제 대상을 소비하는지 확인한다. [작성자]: 윤승종</summary>
    private static JArray ExternalConsumers(Scene scene, HashSet<Object> removed)
    {
        JArray result = new JArray();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Component c in root.GetComponentsInChildren<Component>(true))
            {
                if (c == null || removed.Contains(c))
                {
                    continue;
                }
                SerializedProperty p = new SerializedObject(c).GetIterator();
                while (p.Next(true))
                {
                    if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue != null && removed.Contains(p.objectReferenceValue) && !p.propertyPath.StartsWith("m_Children"))
                    {
                        result.Add(new JObject { ["owner"] = Key(c), ["type"] = c.GetType().FullName, ["field"] = p.propertyPath, ["target"] = Key(p.objectReferenceValue) });
                    }
                }
            }
        }
        return result;
    }

    /// <summary>[기능]: C의 정상 객체와 필드를 비교하고 기존 비UI 누락을 구분한다. [작성자]: 윤승종</summary>
    private static void CompareCd(JObject before, JObject after, int index)
    {
        HashSet<string> removed = new HashSet<string>(before["removed"].Values<string>());
        JObject oldObjects = (JObject)before["objects"];
        JObject newObjects = (JObject)after["objects"];
        JArray differences = new JArray();
        foreach (JProperty old in oldObjects.Properties())
        {
            if (removed.Contains(old.Name))
            {
                continue;
            }
            if (newObjects[old.Name] == null)
            {
                differences.Add(old.Name + ":missing");
                continue;
            }
            JObject previous = NormalizeCd((JObject)old.Value);
            JObject current = NormalizeCd((JObject)newObjects[old.Name]);
            if (!JToken.DeepEquals(previous, current))
            {
                differences.Add(new JObject { ["id"] = old.Name, ["before"] = previous, ["after"] = current });
            }
        }
        foreach (JProperty current in newObjects.Properties())
        {
            if (oldObjects[current.Name] == null || removed.Contains(current.Name))
            {
                differences.Add(current.Name + ":unexpected");
            }
        }
        File.WriteAllText(m_cdOutput + "differences-" + index + ".json", differences.ToString());
        if (differences.Count > 0)
        {
            throw new InvalidOperationException("C 정상 상태 보존 차이: " + differences.Count);
        }
        int expectedMissing = before.Value<int>("missing") - before.Value<int>("removedMissing");
        if (after.Value<int>("missing") != expectedMissing)
        {
            throw new InvalidOperationException("C 기존 비UI 누락 수 불일치");
        }
        HashSet<string> oldDangling = new HashSet<string>(before["dangling"].Values<string>());
        if (after["dangling"].Values<string>().Any(value => !oldDangling.Contains(value)))
        {
            throw new InvalidOperationException("C 신규 끊긴 참조 발생");
        }
    }

    /// <summary>[기능]: 승인된 자식 목록 변화와 Unity 임시 참조 핸들만 비교에서 정규화한다. [작성자]: 윤승종</summary>
    private static JObject NormalizeCd(JObject value)
    {
        JObject copy = (JObject)value.DeepClone();
        if (copy["fields"] is JObject fields)
        {
            foreach (JProperty field in fields.Properties().ToArray())
            {
                if (field.Name.StartsWith("m_Children") || field.Name == "m_RootOrder" || field.Name.EndsWith(".m_FileID") || field.Name.EndsWith(".m_PathID"))
                {
                    fields.Remove(field.Name);
                }
            }
        }
        return copy;
    }

    /// <summary>[기능]: 전역 직접 API 소비자 목록을 삭제 직전에 확인한다. [작성자]: 윤승종</summary>
    private static JArray Consumers(string source)
    {
        JArray result = new JArray();
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!path.StartsWith("Assets/") || path == source || AssetDatabase.IsValidFolder(path))
            {
                continue;
            }
            if (AssetDatabase.GetDependencies(path, false).Contains(source))
            {
                result.Add(path);
            }
        }
        return result;
    }

    /// <summary>[기능]: 삭제 직전 코드의 정확 로드 키와 Addressables 설정 GUID를 검색한다. [작성자]: 윤승종</summary>
    private static JArray LoadingReferences(string source)
    {
        string key = Path.GetFileNameWithoutExtension(source);
        string guid = AssetDatabase.AssetPathToGUID(source);
        JArray result = new JArray();
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!path.StartsWith("Assets/") || path == source || !File.Exists(path))
            {
                continue;
            }
            string extension = Path.GetExtension(path);
            if (extension != ".cs" && extension != ".json" && path.IndexOf("AddressableAssetsData", StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }
            string text = File.ReadAllText(path);
            if (text.Contains("\"" + key + "\"") || text.Contains("\"" + source + "\"") || (path.IndexOf("AddressableAssetsData", StringComparison.OrdinalIgnoreCase) >= 0 && text.Contains(guid)))
            {
                result.Add(path);
            }
        }
        return result;
    }

    /// <summary>[기능]: 승인된 파일과 meta의 실제 바이트 및 SHA256을 보존한다. [작성자]: 윤승종</summary>
    private static JObject BackupCd(string path)
    {
        if (!m_cdScenes.Contains(path) && !m_deleteAssets.Contains(path))
        {
            throw new InvalidOperationException("백업/삭제 경계 밖 경로입니다.");
        }
        JObject result = new JObject();
        foreach (string file in new[] {path, path + ".meta"})
        {
            string backup = m_cdOutput + "backup/" + file;
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if (!File.Exists(backup))
            {
                File.Copy(file, backup, false);
            }
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                string current = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file))).Replace("-", "");
                string saved = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(backup))).Replace("-", "");
                if (current != saved)
                {
                    throw new InvalidOperationException("백업 이후 원본 변경 감지: " + file);
                }
                result[file] = current;
            }
        }
        return result;
    }

    /// <summary>[기능]: 변경 전 정상 컴포넌트와 삭제 집합을 기록한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        return Visit("before", false);
    }

    /// <summary>[기능]: 원본 기록 후 승인된 UI만 제거하며 재실행 시 변경하지 않는다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        if (!File.Exists(m_output + "before-0.json"))
        {
            throw new InvalidOperationException("Inspect 원본 기록이 필요합니다.");
        }
        return Visit("after", true);
    }

    /// <summary>[기능]: API 재로드 결과를 원본과 비교하고 누락 및 끊긴 참조를 검사한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        return Visit("validate", false);
    }

    /// <summary>[기능]: Play 로비의 실제 바인딩과 점유 인원을 민감 정보 없이 기록한다. [작성자]: 윤승종</summary>
    public static string Runtime()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Semari_Lobby")
        {
            throw new InvalidOperationException("로비 Play 전용입니다.");
        }
        var view = Object.FindFirstObjectByType<Semari.Presentation.Lobby.LobbyView>();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var vm = (Semari.Presentation.Lobby.LobbyViewModel)view.GetType().GetField("m_viewModel", flags).GetValue(view);
        int occupied = 0;
        for (int i = 0; i < 3; i++)
        {
            if (vm.Snapshot.GetSlot(i).IsOccupied)
            {
                occupied++;
            }
        }
        JObject report = new JObject { ["scene"] = SceneManager.GetActiveScene().name, ["bound"] = (bool)view.GetType().GetField("m_isBound", flags).GetValue(view), ["occupied"] = occupied, ["state"] = vm.IsOffline ? "Offline" : "Connected" };
        report["bindings"] = Bindings(view);
        File.WriteAllText(m_output + "runtime-" + report.Value<string>("state") + ".json", report.ToString());
        return report.ToString();
    }

    /// <summary>[기능]: 기존 나가기 경로로 검증 세션을 종료한다. [작성자]: 윤승종</summary>
    public static string Leave()
    {
        var view = Object.FindFirstObjectByType<Semari.Presentation.Lobby.LobbyView>();
        view.GetType().GetMethod("func_OnLeaveClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
        return "기존 나가기 요청 완료";
    }

    /// <summary>[기능]: 정상 버튼 리스너로 도움말 설정 다른 방 모달의 열고 닫기를 확인한다. [작성자]: 윤승종</summary>
    public static string RuntimeUi()
    {
        if (!Application.isPlaying)
        {
            throw new InvalidOperationException("Play 전용입니다.");
        }
        var view = Object.FindFirstObjectByType<Semari.Presentation.Lobby.LobbyView>();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        JArray checks = new JArray();
        foreach (string prefix in new[] { "help", "settings", "otherRoom" })
        {
            var open = (UnityEngine.UI.Button)view.GetType().GetField("m_" + prefix + "Button", flags).GetValue(view);
            var close = (UnityEngine.UI.Button)view.GetType().GetField("m_" + prefix + "CloseButton", flags).GetValue(view);
            var panel = (GameObject)view.GetType().GetField("m_" + prefix + "Panel", flags).GetValue(view);
            open.onClick.Invoke();
            if (!panel.activeSelf)
            {
                throw new InvalidOperationException(prefix + " 열기 실패");
            }
            close.onClick.Invoke();
            if (panel.activeSelf)
            {
                throw new InvalidOperationException(prefix + " 닫기 실패");
            }
            checks.Add(prefix + ":open-close");
        }
        File.WriteAllText(m_output + "runtime-ui.json", checks.ToString());
        return checks.ToString();
    }

    /// <summary>[기능]: 연결 중 다른 방 클릭의 비동기 퇴장 완료 후 모달 표시와 닫기를 확인한다. [작성자]: 윤승종</summary>
    public static string CompleteOtherRoomUi()
    {
        if (!Application.isPlaying)
        {
            throw new InvalidOperationException("Play 전용입니다.");
        }
        var view = Object.FindFirstObjectByType<Semari.Presentation.Lobby.LobbyView>();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var vm = (Semari.Presentation.Lobby.LobbyViewModel)view.GetType().GetField("m_viewModel", flags).GetValue(view);
        var panel = (GameObject)view.GetType().GetField("m_otherRoomPanel", flags).GetValue(view);
        var close = (UnityEngine.UI.Button)view.GetType().GetField("m_otherRoomCloseButton", flags).GetValue(view);
        if (!vm.IsOffline || !panel.activeSelf)
        {
            throw new InvalidOperationException("다른 방의 비동기 퇴장/모달 표시가 완료되지 않았습니다.");
        }
        close.onClick.Invoke();
        if (panel.activeSelf)
        {
            throw new InvalidOperationException("다른 방 모달 닫기 실패");
        }
        string result = "기존 다른 방 요청: 비동기 Offline 전환 후 모달 표시 및 닫기 확인";
        File.WriteAllText(m_cdOutput + "async-other-room-verified.json", new JObject { ["offline"] = vm.IsOffline, ["openedAfterLeave"] = true, ["closed"] = true }.ToString());
        return result;
    }

    /// <summary>[기능]: 현재 UI 참조의 null과 배열 항목을 기록한다. [작성자]: 윤승종</summary>
    private static JObject Bindings(Component component)
    {
        JObject result = new JObject();
        SerializedObject so = new SerializedObject(component);
        SerializedProperty p = so.GetIterator();
        while (p.Next(true))
        {
            string rootField = p.propertyPath.Split('.')[0];
            if (p.propertyType == SerializedPropertyType.ObjectReference && component.GetType().GetField(rootField, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly) != null)
            {
                result[p.propertyPath] = p.objectReferenceValue != null;
            }
        }
        return result;
    }

    /// <summary>[기능]: C/D 후속 승인용 실제 컴포넌트와 외부 참조만 읽어 기록한다. [작성자]: 윤승종</summary>
    public static string InspectRemaining()
    {
        RequireClean();
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        JArray scenes = new JArray();
        try
        {
            foreach (string path in new[] { "Assets/_Game/Scenes/GameScene.unity", "Assets/_Game/Scenes/OutGameScene.unity" })
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                JArray objects = new JArray();
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        JArray components = new JArray();
                        foreach (Component c in t.GetComponents<Component>())
                        {
                            if (c == null)
                            {
                                continue;
                            }
                            JObject refs = new JObject();
                            SerializedObject so = new SerializedObject(c);
                            SerializedProperty p = so.GetIterator();
                            while (p.Next(true))
                            {
                                if (p.propertyType == SerializedPropertyType.ObjectReference)
                                {
                                    refs[p.propertyPath] = p.objectReferenceValue == null ? "null" : Key(p.objectReferenceValue);
                                }
                            }
                            components.Add(new JObject { ["id"] = Key(c), ["type"] = c.GetType().FullName, ["refs"] = refs });
                        }
                        objects.Add(new JObject { ["id"] = Key(t.gameObject), ["path"] = Hierarchy(t), ["missing"] = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), ["components"] = components });
                    }
                }
                scenes.Add(new JObject { ["scene"] = path, ["objects"] = objects, ["dependencies"] = new JArray(AssetDatabase.GetDependencies(path, true)) });
            }
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
        File.WriteAllText(m_output + "remaining-live.json", scenes.ToString());
        return "C/D 읽기 조사 완료: " + scenes.Count + " 씬";
    }

    /// <summary>[기능]: 후속 승인에 사용할 전체 계층을 반환한다. [작성자]: 윤승종</summary>
    private static string Hierarchy(Transform value)
    {
        return value.parent == null ? value.name : Hierarchy(value.parent) + "/" + value.name;
    }

    /// <summary>[기능]: 공용 UI 원본의 실제 계층과 에셋 소비자를 읽기 전용으로 기록한다. [작성자]: 윤승종</summary>
    public static string InspectSources()
    {
        RequireClean();
        string[] assets = { "Assets/_Game/Prefabs/Player_Text (TMP).prefab", "Assets/_Game/Prefabs/RoomList.prefab", "Assets/_Game/Prefabs/UI/SettingsPanel.prefab", "Assets/_Game/Prefabs/player_Text (TMP) 1.prefab", "Assets/_Game/Prefabs/Slot Prefab.prefab", "Assets/_Game/Prefabs/UI/EmojiFeedEntry.prefab", "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/=====[UI]==============.prefab", "Assets/_Game/Resources/MainTitle.uxml", "Assets/_Game/Resources/OutGamePanel.asset" };
        JObject report = new JObject();
        foreach (string path in assets)
        {
            JArray objects = new JArray();
            if (path.EndsWith(".prefab") && File.Exists(path))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        objects.Add(new JObject { ["path"] = Hierarchy(t), ["missing"] = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), ["types"] = new JArray(t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().FullName)) });
                    }
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            report[path] = new JObject { ["guid"] = AssetDatabase.AssetPathToGUID(path), ["objects"] = objects, ["consumers"] = new JArray() };
        }
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!path.StartsWith("Assets/") || AssetDatabase.IsValidFolder(path))
            {
                continue;
            }
            string[] dependencies = AssetDatabase.GetDependencies(path, false);
            foreach (string source in assets)
            {
                if (path != source && dependencies.Contains(source))
                {
                    ((JArray)report[source]["consumers"]).Add(path);
                }
            }
        }
        File.WriteAllText(m_output + "source-live.json", report.ToString());
        return "원본 UI 9개 API 조사 완료";
    }

    /// <summary>[기능]: clean 타이틀을 보존하며 각 씬의 검사 또는 삭제를 직렬 수행한다. [작성자]: 윤승종</summary>
    private static string Visit(string mode, bool apply)
    {
        RequireClean();
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        JArray results = new JArray();
        try
        {
            for (int i = 0; i < m_scenes.Length; i++)
            {
                Scene scene = EditorSceneManager.OpenScene(m_scenes[i], OpenSceneMode.Single);
                List<GameObject> targets = Targets(scene, i);
                HashSet<string> removed = new HashSet<string>();
                foreach (GameObject target in targets)
                {
                    foreach (Transform child in target.GetComponentsInChildren<Transform>(true))
                    {
                        if (i == 1 && (Id(child.gameObject) == 822232207 || Id(child.gameObject) == 454081549))
                        {
                            continue;
                        }
                        removed.Add(Key(child.gameObject));
                        foreach (Component component in child.GetComponents<Component>())
                        {
                            if (component != null)
                            {
                                removed.Add(Key(component));
                            }
                        }
                    }
                }
                if (apply && targets.Count > 0)
                {
                    if (i == 0)
                    {
                        MoveBridge(scene);
                    }
                    if (i == 1)
                    {
                        MoveReady(scene);
                    }
                    foreach (GameObject target in targets)
                    {
                        Object.DestroyImmediate(target);
                    }
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                    {
                        throw new InvalidOperationException("씬 저장 실패");
                    }
                    scene = EditorSceneManager.OpenScene(m_scenes[i], OpenSceneMode.Single);
                }
                JObject snapshot = Snapshot(scene);
                snapshot["removed"] = new JArray(removed);
                snapshot["targetCount"] = targets.Count;
                string file = m_output + mode + "-" + i + ".json";
                if (mode == "before" && File.Exists(file))
                {
                    file = m_output + "inspect-current-" + i + ".json";
                }
                File.WriteAllText(file, snapshot.ToString());
                if (mode != "before")
                {
                    Compare(JObject.Parse(File.ReadAllText(m_output + "before-" + i + ".json")), snapshot, i);
                }
                if (mode != "before" && i > 0)
                {
                    string type = i == 1 ? "Semari.Presentation.Lobby.LobbyView" : i == 2 ? "Semari.Presentation.Level.LevelHudView" : "Semari.Presentation.LevelEntry.LevelEntryView";
                    Component view = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Component>(true)).Single(c => c != null && c.GetType().FullName == type);
                    JObject bindings = Bindings(view);
                    File.WriteAllText(m_output + "bindings-" + i + ".json", bindings.ToString());
                    if (bindings.Properties().Any(p => !p.Value.Value<bool>()))
                    {
                        throw new InvalidOperationException("현재 UI 필드에 null이 있습니다.");
                    }
                }
                results.Add(new JObject { ["scene"] = m_scenes[i], ["targets"] = targets.Count, ["objects"] = ((JObject)snapshot["objects"]).Count, ["missing"] = snapshot["missing"], ["dangling"] = snapshot["dangling"] });
            }
        }
        finally
        {
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
        File.WriteAllText(m_output + mode + "-receipt.json", results.ToString());
        return results.ToString();
    }

    /// <summary>[기능]: 열린 씬에 사용자 미저장 변경이 없는지 확인한다. [작성자]: 윤승종</summary>
    private static void RequireClean()
    {
        if (Application.isPlaying || EditorApplication.isCompiling)
        {
            throw new InvalidOperationException("편집 상태가 아닙니다.");
        }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                throw new InvalidOperationException("미저장 씬 보존을 위해 중단합니다.");
            }
        }
    }

    /// <summary>[기능]: fileID와 계층 경계를 조합해 승인된 삭제 루트만 찾는다. [작성자]: 윤승종</summary>
    private static List<GameObject> Targets(Scene scene, int index)
    {
        List<GameObject> result = new List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = child.gameObject;
                bool matches = m_ids[index].Contains(Id(go));
                if (index == 0 && child.parent != null && child.parent.name == "[GameUI]" && go.name == "SettingsPanel")
                {
                    string source = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                    matches = AssetDatabase.AssetPathToGUID(source) == "bc539125e9ee247aaba2a95749b3323c";
                }
                if (matches)
                {
                    if (child.parent == null)
                    {
                        throw new InvalidOperationException("기반 루트 삭제 차단");
                    }
                    result.Add(go);
                }
            }
        }
        return result;
    }

    /// <summary>[기능]: 정상 진입 컴포넌트를 독립 부트스트랩으로 복사한다. [작성자]: 윤승종</summary>
    private static void MoveBridge(Scene scene)
    {
        var existing = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Semari.Presentation.Title.SemariTitleEntry>(true)).Single();
        GameObject bootstrap = new GameObject("SemariTitleBootstrap");
        SceneManager.MoveGameObjectToScene(bootstrap, scene);
        var bridge = bootstrap.AddComponent<Semari.Presentation.Title.SemariTitleEntry>();
        EditorUtility.CopySerialized(existing, bridge);
        Object.DestroyImmediate(existing);
    }

    /// <summary>[기능]: 준비 버튼과 문구의 화면 모서리 및 참조를 보존해 새 UI에 옮긴다. [작성자]: 윤승종</summary>
    private static void MoveReady(Scene scene)
    {
        Transform[] all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        Transform parent = all.Single(t => t.name == "SemariUi261105");
        foreach (long id in new long[] {822232207,454081549})
        {
            RectTransform rect = (RectTransform)all.Single(t => Id(t.gameObject) == id);
            Vector3[] before = new Vector3[4];
            rect.GetWorldCorners(before);
            rect.SetParent(parent, true);
            Vector3[] after = new Vector3[4];
            rect.GetWorldCorners(after);
            for (int i = 0; i < 4; i++)
            {
                if ((before[i] - after[i]).sqrMagnitude > 0.0001f)
                {
                    throw new InvalidOperationException("준비 UI 위치가 변경되었습니다.");
                }
            }
        }
    }

    /// <summary>[기능]: 씬 정상 객체의 직렬화 상태와 실제 null 참조를 기록한다. [작성자]: 윤승종</summary>
    private static JObject Snapshot(Scene scene)
    {
        JObject objects = new JObject();
        int missing = 0;
        JArray dangling = new JArray();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                objects[Key(t.gameObject)] = new JObject { ["name"] = t.name, ["active"] = t.gameObject.activeSelf, ["layer"] = t.gameObject.layer, ["tag"] = t.gameObject.tag, ["static"] = (int)GameObjectUtility.GetStaticEditorFlags(t.gameObject) };
                foreach (Component c in t.GetComponents<Component>())
                {
                    if (c == null)
                    {
                        continue;
                    }
                    JObject fields = new JObject();
                    SerializedObject serialized = new SerializedObject(c);
                    SerializedProperty p = serialized.GetIterator();
                    while (p.Next(true))
                    {
                        if (p.propertyType == SerializedPropertyType.ObjectReference)
                        {
                            fields[p.propertyPath] = p.objectReferenceValue == null ? "null" : Key(p.objectReferenceValue);
                            if (p.objectReferenceValue == null && p.objectReferenceInstanceIDValue != 0)
                            {
                                dangling.Add(Key(c) + ":" + p.propertyPath);
                            }
                        }
                        else if (!p.hasChildren)
                        {
                            fields[p.propertyPath] = p.propertyType == SerializedPropertyType.String ? p.stringValue : p.propertyType == SerializedPropertyType.Boolean ? p.boolValue.ToString() : p.propertyType == SerializedPropertyType.Float ? p.doubleValue.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : p.propertyType == SerializedPropertyType.Integer || p.propertyType == SerializedPropertyType.Enum || p.propertyType == SerializedPropertyType.ArraySize ? p.longValue.ToString() : p.propertyType.ToString();
                        }
                    }
                    objects[Key(c)] = new JObject { ["type"] = c.GetType().FullName, ["owner"] = Key(t.gameObject), ["fields"] = fields };
                }
            }
        }
        return new JObject { ["objects"] = objects, ["missing"] = missing, ["dangling"] = dangling };
    }

    /// <summary>[기능]: 의도한 삭제와 필드 정리 외의 정상 객체 상태 변경을 차단한다. [작성자]: 윤승종</summary>
    private static void Compare(JObject before, JObject after, int index)
    {
        if (after.Value<int>("missing") != 0 || ((JArray)after["dangling"]).Count != 0)
        {
            throw new InvalidOperationException("누락 또는 끊긴 참조가 남았습니다.");
        }
        HashSet<string> removed = new HashSet<string>(before["removed"].Values<string>());
        JObject oldObjects = (JObject)before["objects"];
        JObject newObjects = (JObject)after["objects"];
        JArray differences = new JArray();
        foreach (JProperty old in oldObjects.Properties())
        {
            if (removed.Contains(old.Name))
            {
                continue;
            }
            JObject current = newObjects[old.Name] as JObject;
            JObject previous = (JObject)old.Value.DeepClone();
            if (current == null)
            {
                if (previous.Value<string>("type") == "Semari.Presentation.Title.SemariTitleEntry")
                {
                    continue;
                }
                differences.Add(old.Name + ":missing");
                continue;
            }
            current = (JObject)current.DeepClone();
            if (previous["fields"] is JObject oldFields)
            {
                JObject fields = (JObject)current["fields"];
                foreach (JProperty field in oldFields.Properties().ToArray())
                {
                    string path = field.Name;
                    bool hierarchy = path.StartsWith("m_Children") || path == "m_RootOrder";
                    bool transientHandle = path.EndsWith(".m_FileID") || path.EndsWith(".m_PathID");
                    bool ready = index == 1 && (previous.Value<string>("owner").EndsWith("-822232207-0") || previous.Value<string>("owner").EndsWith("-454081549-0")) && (path == "m_Father" || path.StartsWith("m_AnchoredPosition") || path.StartsWith("m_LocalPosition"));
                    if (hierarchy || transientHandle || ready || (fields[path] == null && RemovedField(previous.Value<string>("type"), path)))
                    {
                        oldFields.Remove(path);
                        fields.Remove(path);
                    }
                }
                foreach (JProperty field in fields.Properties().ToArray())
                {
                    if (field.Name.StartsWith("m_Children") || field.Name.EndsWith(".m_FileID") || field.Name.EndsWith(".m_PathID"))
                    {
                        fields.Remove(field.Name);
                    }
                }
            }
            if (!JToken.DeepEquals(previous, current))
            {
                differences.Add(new JObject { ["id"] = old.Name, ["before"] = previous, ["after"] = current });
            }
        }
        File.WriteAllText(m_output + "differences-" + index + ".json", differences.ToString());
        if (differences.Count > 0)
        {
            throw new InvalidOperationException("보존 상태 차이: " + differences.Count + ", scene " + index);
        }
        if (Targets(SceneManager.GetActiveScene(), index).Count != 0)
        {
            throw new InvalidOperationException("삭제 대상이 남았습니다.");
        }
    }

    /// <summary>[기능]: 승인된 표시 필드 삭제만 비교 예외로 허용한다. [작성자]: 윤승종</summary>
    private static bool RemovedField(string type, string path)
    {
        string field = path.Split('.')[0];
        if (type == "Semari.Presentation.Lobby.LobbyView")
        {
            return new[] { "m_roomCodeInput", "m_createButton", "m_joinButton", "m_statusText", "m_roomPanel", "m_animalButtons", "m_startButton" }.Contains(field);
        }
        if (type == "Semari.Presentation.Level.LevelHudView")
        {
            return new[] { "m_keyStatusText", "m_doorStatusText", "m_exitCountText", "m_retryCountText", "m_statusText" }.Contains(field);
        }
        if (type == "Semari.Presentation.LevelEntry.LevelEntryView")
        {
            return field == "m_slotTexts" || field == "m_statusText";
        }
        return false;
    }

    /// <summary>[기능]: 재로드해도 일정한 전역 객체 식별자를 반환한다. [작성자]: 윤승종</summary>
    private static string Key(Object value)
    {
        return GlobalObjectId.GetGlobalObjectIdSlow(value).ToString();
    }

    /// <summary>[기능]: 씬의 로컬 fileID를 반환한다. [작성자]: 윤승종</summary>
    private static long Id(Object value)
    {
        return (long)GlobalObjectId.GetGlobalObjectIdSlow(value).targetObjectId;
    }
}
