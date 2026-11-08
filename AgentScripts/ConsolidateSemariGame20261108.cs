using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>[기능]: 승인된 Semari 폴더와 경로만 통합하며 원본 identity를 검증한다. [작성자]: 윤승종</summary>
public static class ConsolidateSemariGame20261108
{
    private const string m_plan = "Temp/semari-game-folder-consolidation-20261108/";
    private const string m_output = m_plan + "execution/";
    private const string m_source = "Assets/_Game/Semari";
    private static readonly string[] m_old = { "Assets/_Game/Semari/Scenes/Bootstrap.unity", "Assets/_Game/Semari/Scenes/Lobby.unity", "Assets/_Game/Semari/Scenes/Level01.unity", "Assets/_Game/Semari/Scenes/LevelEntry.unity" };
    private static readonly string[] m_new = { "Assets/_Game/Scenes/Bootstrap.unity", "Assets/_Game/Scenes/Lobby.unity", "Assets/_Game/Scenes/Level01.unity", "Assets/_Game/Scenes/LevelEntry.unity" };
    private static readonly string[] m_guids = { "39638a2fc12d82d4089076859edb51db", "4dc5bc00b87ec45558ff05b2a8e7bbe1", "a5858cf28a4b04431ba321a6429fbc60", "b91b950dd257d4bc69bd203c1febf31e" };
    private static readonly string[] m_retire = { m_source + "/Data", m_source + "/Prefabs", m_source + "/Resources", m_source + "/Scenes", m_source };
    private static readonly string[] m_retireGuids = { "35ed739c4f2284e4c997d6760ebd311d", "c016ebefd83b34aa69d6bde5cef390f5", "60ecda578ff2a4dabb8d43cad6ebb647", "9f38ccfe7ef174daa92abcfb1a49681b", "964280881d489493a8a578dfabf1ffef" };

    /// <summary>[기능]: 최신 원본·충돌·폴더 소비자와 import 경계를 읽어 dry-run을 기록한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        RequireClean();
        if (File.Exists(m_output + "before.json") && Moves().OfType<JObject>().All(move => File.Exists(move.Value<string>("to")) || Directory.Exists(move.Value<string>("to"))))
        {
            return Validate();
        }
        if (AssetDatabase.FindAssets("t:BuildProfile").Length != 0)
        {
            throw new InvalidOperationException("예상 밖 BuildProfile을 main이 검수해야 합니다.");
        }
        foreach (JObject move in Moves())
        {
            string from = move.Value<string>("from");
            string to = move.Value<string>("to");
            if (File.Exists(to) || Directory.Exists(to) || File.Exists(to + ".meta"))
            {
                throw new InvalidOperationException("목적지 충돌을 덮어쓰지 않습니다: " + to);
            }
            if (!File.Exists(from) && !Directory.Exists(from))
            {
                throw new InvalidOperationException("원본이 없습니다: " + from);
            }
        }
        foreach (JObject item in Inventory())
        {
            string from = item.Value<string>("from");
            if (Hash(from) != item.Value<string>("sha256"))
            {
                throw new InvalidOperationException("계획 후 사용자 원본 변경: " + from);
            }
            if (item.Value<bool>("isMeta") && AssetDatabase.AssetPathToGUID(from.Substring(0, from.Length - 5)) != item.Value<string>("guid"))
            {
                throw new InvalidOperationException("원본 GUID 불일치: " + from);
            }
        }
        foreach (string folder in m_retire)
        {
            if (Consumers(folder).Count != 0)
            {
                throw new InvalidOperationException("정상 폴더 소비자가 있습니다: " + folder);
            }
        }
        JObject result = new JObject { ["configObjects"] = ConfigObjects(), ["plugins"] = Plugins(), ["scenes"] = CurrentContracts(), ["moveCount"] = Moves().Count, ["collisionCount"] = 0 };
        string path = m_output + "before.json";
        if (File.Exists(path))
        {
            throw new InvalidOperationException("초기 검사 원본을 덮어쓰지 않습니다.");
        }
        File.WriteAllText(path, result.ToString());
        return new JObject { ["dryRun"] = true, ["moves"] = Moves().Count, ["files"] = Inventory().Count, ["collisionCount"] = 0, ["sceneMissing"] = 0 }.ToString();
    }

    /// <summary>[기능]: 승인된 API 이동과 SHA 조건부 literal 수정만 한 import 묶음으로 실행한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        RequireClean();
        if (!File.Exists(m_output + "before.json") || AssetDatabase.FindAssets("t:BuildProfile").Length != 0)
        {
            throw new InvalidOperationException("초기 검사 또는 BuildProfile 조건 불일치");
        }
        int moved = 0;
        int edited = 0;
        foreach (JObject move in Moves())
        {
            string from = move.Value<string>("from");
            string to = move.Value<string>("to");
            bool sourceExists = File.Exists(from) || Directory.Exists(from);
            bool targetExists = File.Exists(to) || Directory.Exists(to) || File.Exists(to + ".meta");
            if (sourceExists && targetExists)
            {
                throw new InvalidOperationException("목적지 충돌: " + to);
            }
            if (!sourceExists && !targetExists)
            {
                throw new InvalidOperationException("원본과 목적지가 모두 없습니다.");
            }
        }
        foreach (JObject item in Inventory())
        {
            string from = item.Value<string>("from");
            if (File.Exists(from) && Hash(from) != item.Value<string>("sha256"))
            {
                throw new InvalidOperationException("이동 직전 사용자 변경 보존: " + from);
            }
        }
        bool editing = false;
        AssetDatabase.DisallowAutoRefresh();
        try
        {
            AssetDatabase.StartAssetEditing();
            editing = true;
            foreach (JObject move in Moves())
            {
                string from = move.Value<string>("from");
                string to = move.Value<string>("to");
                if (!File.Exists(from) && !Directory.Exists(from))
                {
                    continue;
                }
                string error = AssetDatabase.MoveAsset(from, to);
                if (!string.IsNullOrEmpty(error))
                {
                    throw new InvalidOperationException(error);
                }
                moved++;
                File.AppendAllText(m_output + "move-receipts.jsonl", move.ToString(Newtonsoft.Json.Formatting.None) + "\n");
            }
            foreach (JObject edit in Edits())
            {
                string path = edit.Value<string>("path");
                string hash = Hash(path);
                if (hash == edit.Value<string>("after"))
                {
                    continue;
                }
                if (hash != edit.Value<string>("before"))
                {
                    throw new InvalidOperationException("문자열 수정 직전 사용자 변경: " + path);
                }
                byte[] desired = File.ReadAllBytes(edit.Value<string>("desired"));
                File.WriteAllBytes(path, desired);
                if (Hash(path) != edit.Value<string>("after"))
                {
                    throw new InvalidOperationException("수정 SHA 불일치: " + path);
                }
                edited++;
            }
        }
        finally
        {
            try
            {
                if (editing)
                {
                    AssetDatabase.StopAssetEditing();
                }
            }
            finally
            {
                AssetDatabase.AllowAutoRefresh();
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }
        EditorBuildSettingsScene[] desiredScenes = m_new.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
        if (!EditorBuildSettings.scenes.Select(scene => scene.path + ":" + scene.guid + ":" + scene.enabled).SequenceEqual(desiredScenes.Select(scene => scene.path + ":" + scene.guid + ":" + scene.enabled)))
        {
            EditorBuildSettings.scenes = desiredScenes;
        }
        PersistBuildSettings();
        JObject result = new JObject { ["movedThisRun"] = moved, ["pathEditsThisRun"] = edited, ["deletedFoldersThisRun"] = 0, ["settings"] = JObject.Parse(File.ReadAllText(m_output + "build-settings-persist-result.json")) };
        File.WriteAllText(m_output + (File.Exists(m_output + "apply.json") ? "reapply.json" : "apply.json"), result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: 컴파일 후 검증이 성공한 다음에만 빈 원본 폴더 identity 다섯 개를 retire한다. [작성자]: 윤승종</summary>
    public static string Retire()
    {
        RequireClean();
        Validate();
        int deleted = 0;
        JArray checks = new JArray();
        for (int i = 0; i < m_retire.Length; i++)
        {
            string path = m_retire[i];
            if (!Directory.Exists(path))
            {
                if (File.Exists(path + ".meta"))
                {
                    throw new InvalidOperationException("폴더 없이 meta만 있습니다.");
                }
                continue;
            }
            string guid = AssetDatabase.AssetPathToGUID(path);
            JArray consumers = Consumers(path);
            string[] children = AssetDatabase.FindAssets("", new[] {path}).Select(AssetDatabase.GUIDToAssetPath).Where(child => child != path).ToArray();
            if (guid != m_retireGuids[i] || Directory.GetFileSystemEntries(path).Length != 0 || children.Length != 0 || consumers.Count != 0 || Hash(path + ".meta") != Hash(m_output + "backup/" + path + ".meta"))
            {
                throw new InvalidOperationException("폴더 사용자 변경 또는 정상 소비자를 보존합니다: " + path);
            }
            checks.Add(new JObject { ["path"] = path, ["guid"] = guid, ["diskEntries"] = 0, ["apiChildren"] = 0, ["normalConsumers"] = consumers });
            if (!AssetDatabase.DeleteAsset(path))
            {
                throw new InvalidOperationException("빈 폴더 API 삭제 실패: " + path);
            }
            deleted++;
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        JObject result = new JObject { ["deletedFoldersThisRun"] = deleted, ["checks"] = checks };
        File.WriteAllText(m_output + "retire.json", result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: 이동 GUID·원본 byte·필수 씬 바인딩·플러그인 및 설정 계약을 재검증한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        RequireClean();
        if (File.Exists(m_output + "retire.json") && m_retire.Any(path => Directory.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.IsValidFolder(path)))
        {
            throw new InvalidOperationException("Retire 뒤 새로 생긴 원본 폴더를 보존합니다.");
        }
        int files = 0;
        int metadata = 0;
        foreach (JObject item in Inventory())
        {
            string from = item.Value<string>("from");
            if (m_retire.Take(4).Any(path => from == path + ".meta"))
            {
                continue;
            }
            string to = item.Value<string>("to");
            JObject edit = Edits().OfType<JObject>().FirstOrDefault(value => value.Value<string>("path") == to);
            string expected = edit == null ? item.Value<string>("sha256") : edit.Value<string>("after");
            if (File.Exists(from) || !File.Exists(to) || Hash(to) != expected)
            {
                throw new InvalidOperationException("이동 파일 SHA/경로 불일치: " + to);
            }
            if (item.Value<bool>("isMeta"))
            {
                metadata++;
                if (AssetDatabase.AssetPathToGUID(to.Substring(0, to.Length - 5)) != item.Value<string>("guid"))
                {
                    throw new InvalidOperationException("이동 meta GUID 불일치: " + to);
                }
            }
            else
            {
                files++;
            }
        }
        foreach (JObject edit in Edits())
        {
            if (Hash(edit.Value<string>("path")) != edit.Value<string>("after"))
            {
                throw new InvalidOperationException("허용된 경로 수정 결과 불일치");
            }
        }
        foreach (string folder in new[] {"Data", "Prefabs", "Resources", "Scenes"})
        {
            string path = "Assets/_Game/" + folder + ".meta";
            if (Hash(path) != Hash(m_output + "backup/" + path))
            {
                throw new InvalidOperationException("목적지 기존 폴더 meta 변경");
            }
        }
        JObject before = JObject.Parse(File.ReadAllText(m_output + "before.json"));
        JArray plugins = Plugins();
        if (!JToken.DeepEquals(before["plugins"], plugins) || !JToken.DeepEquals(before["configObjects"], ConfigObjects()))
        {
            throw new InvalidOperationException("플러그인 importer 또는 입력 설정 변경");
        }
        ValidateSettingsDisk();
        if (!EditorBuildSettings.scenes.Select(scene => scene.path).SequenceEqual(m_new) || EditorBuildSettings.scenes.Any(scene => !scene.enabled))
        {
            throw new InvalidOperationException("메모리 BuildSettings 경로/활성 상태 불일치");
        }
        JArray contracts = CurrentContracts();
        if (!JToken.DeepEquals(before["scenes"], contracts))
        {
            throw new InvalidOperationException("정상 씬 직렬화 계약 변경");
        }
        string prefab = AssetDatabase.GUIDToAssetPath("3815b6ecf0b9b49f1a89b7e938ed64c1");
        if (prefab != "Assets/_Game/Prefabs/SemariRootLifetimeScope.prefab" || !AssetDatabase.GetDependencies("Assets/_Game/Data/VContainerSettings.asset", false).Contains(prefab))
        {
            throw new InvalidOperationException("VContainer 정상 GUID 연결 불일치");
        }
        JObject result = new JObject { ["bodyFiles"] = files, ["metadata"] = metadata, ["scenes"] = contracts, ["plugins"] = plugins, ["configObjects"] = ConfigObjects(), ["vContainerPrefabResolved"] = true, ["missing"] = 0 };
        File.WriteAllText(m_output + "validate.json", result.ToString());
        return new JObject { ["bodyFiles"] = files, ["metadata"] = metadata, ["scenes"] = contracts.Count, ["missing"] = 0, ["pluginImporters"] = plugins.Count, ["vContainerPrefabResolved"] = true }.ToString();
    }

    /// <summary>[기능]: 경로만 정규화한 importer 플랫폼 계약을 수집한다. [작성자]: 윤승종</summary>
    private static JArray Plugins()
    {
        JArray result = new JArray();
        foreach (JObject item in Inventory())
        {
            string from = item.Value<string>("from");
            if (item.Value<bool>("isMeta") || !from.Contains("/Plugins/"))
            {
                continue;
            }
            string path = File.Exists(from) ? from : item.Value<string>("to");
            PluginImporter importer = AssetImporter.GetAtPath(path) as PluginImporter;
            if (importer != null)
            {
                result.Add(new JObject { ["path"] = item.Value<string>("to"), ["json"] = EditorJsonUtility.ToJson(importer).Replace(m_source + "/", "Assets/_Game/") });
            }
        }
        return result;
    }

    /// <summary>[기능]: 승인된 API 이동 목록을 읽는다. [작성자]: 윤승종</summary>
    private static JArray Moves()
    {
        return JArray.Parse(File.ReadAllText(m_plan + "exact-move-operations.json"));
    }

    /// <summary>[기능]: 승인된 원본 byte·GUID 매핑을 읽는다. [작성자]: 윤승종</summary>
    private static JArray Inventory()
    {
        return JArray.Parse(File.ReadAllText(m_plan + "file-move-inventory.json"));
    }

    /// <summary>[기능]: 원본 SHA와 원하는 bytes가 고정된 문자열 수정 목록을 읽는다. [작성자]: 윤승종</summary>
    private static JArray Edits()
    {
        return JArray.Parse(File.ReadAllText(m_output + "path-edits.json"));
    }

    /// <summary>[기능]: 마지막 API import 뒤에도 경로·참조 계약을 확인한다. [작성자]: 윤승종</summary>
    public static string ValidateAfterRefresh()
    {
        RequireClean();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return Validate();
    }

    /// <summary>[기능]: 정확 승인된 설정 파일의 씬 목록 블록만 원본 바이트 경계 안에서 영속화한다. [작성자]: 윤승종</summary>
    public static string PersistBuildSettings()
    {
        RequireClean();
        string path = Path.GetFullPath("E:/Unity_workSpace/Projects/GW_Devpirot/ProjectSettings/EditorBuildSettings.asset");
        if (!Path.GetFullPath("ProjectSettings/EditorBuildSettings.asset").Equals(path, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("승인된 물리 설정 경로와 다릅니다.");
        }
        string backup = m_output + "backup/ProjectSettings/EditorBuildSettings.asset";
        byte[] original = File.ReadAllBytes(backup);
        bool bom = original.Length >= 3 && original[0] == 239 && original[1] == 187 && original[2] == 191;
        var encoding = new System.Text.UTF8Encoding(false, true);
        string text = encoding.GetString(original, bom ? 3 : 0, original.Length - (bom ? 3 : 0));
        string startMarker = "  m_Scenes:";
        string endMarker = "  m_configObjects:";
        int start = text.IndexOf(startMarker, StringComparison.Ordinal);
        int end = text.IndexOf(endMarker, StringComparison.Ordinal);
        if (start < 0 || end <= start || start != text.LastIndexOf(startMarker, StringComparison.Ordinal) || end != text.LastIndexOf(endMarker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("설정 목록 경계가 유일하지 않습니다.");
        }
        string newline = text.Contains("\r\n") ? "\r\n" : "\n";
        string oldBlock = text.Substring(start, end - start);
        foreach (string line in oldBlock.Split(new[] {newline}, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(line, "^(  m_Scenes:|  - enabled: [01]|    path: [^\\r\\n]+|    guid: [a-f0-9]{32})$"))
            {
                throw new InvalidOperationException("씬 목록 밖의 예상하지 못한 설정이 있습니다.");
            }
        }
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        if (!scenes.Select(scene => scene.path).SequenceEqual(m_new) || scenes.Any(scene => !scene.enabled || !File.Exists(scene.path)))
        {
            throw new InvalidOperationException("API 씬 목록이 승인된 네 씬과 다릅니다.");
        }
        var block = new System.Text.StringBuilder(startMarker + newline);
        for (int i = 0; i < scenes.Length; i++)
        {
            string guid = AssetDatabase.AssetPathToGUID(scenes[i].path);
            if (guid != m_guids[i])
            {
                throw new InvalidOperationException("설정 저장 직전 씬 GUID 불일치");
            }
            block.Append("  - enabled: 1").Append(newline).Append("    path: ").Append(scenes[i].path).Append(newline).Append("    guid: ").Append(guid).Append(newline);
        }
        string expected = text.Substring(0, start) + block + text.Substring(end);
        byte[] encoded = encoding.GetBytes(expected);
        byte[] desired = bom ? new byte[] {239, 187, 191}.Concat(encoded).ToArray() : encoded;
        byte[] current = File.ReadAllBytes(path);
        if (!current.SequenceEqual(original) && !current.SequenceEqual(desired))
        {
            throw new InvalidOperationException("예상 SHA 범위 밖의 사용자 설정 변경을 보존합니다.");
        }
        bool wrote = !current.SequenceEqual(desired);
        if (wrote)
        {
            File.WriteAllBytes(path, desired);
        }
        if (!File.ReadAllBytes(path).SequenceEqual(desired))
        {
            throw new InvalidOperationException("설정 블록 저장 후 읽기 불일치");
        }
        JObject before = JObject.Parse(File.ReadAllText(m_output + "before.json"));
        if (!JToken.DeepEquals(before["configObjects"], ConfigObjects()))
        {
            throw new InvalidOperationException("입력 설정 객체가 변경됐습니다.");
        }
        JObject result = new JObject { ["physicalPath"] = path, ["memorySceneCount"] = scenes.Length, ["wroteThisRun"] = wrote, ["bomPreserved"] = true, ["lineEndingsPreserved"] = true, ["outsideSceneBlockBytesPreserved"] = true, ["beforeSha256"] = Hash(backup), ["diskSha256"] = Hash(path), ["diskContainsBootstrap"] = true };
        File.WriteAllText(m_output + "build-settings-persist-result.json", result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: 설정 파일을 다시 읽어 API와 씬 블록 외 원본 바이트를 대조한다. [작성자]: 윤승종</summary>
    private static void ValidateSettingsDisk()
    {
        string path = "ProjectSettings/EditorBuildSettings.asset";
        string current = File.ReadAllText(path);
        string original = File.ReadAllText(m_output + "backup/" + path);
        string[] paths = System.Text.RegularExpressions.Regex.Matches(current, "(?m)^    path: ([^\\r\\n]+)").Cast<System.Text.RegularExpressions.Match>().Select(match => match.Groups[1].Value).ToArray();
        string[] guids = System.Text.RegularExpressions.Regex.Matches(current, "(?m)^    guid: ([a-f0-9]{32})").Cast<System.Text.RegularExpressions.Match>().Select(match => match.Groups[1].Value).ToArray();
        if (!paths.SequenceEqual(m_new) || !guids.SequenceEqual(m_guids) || current.Substring(0, current.IndexOf("  m_Scenes:", StringComparison.Ordinal)) != original.Substring(0, original.IndexOf("  m_Scenes:", StringComparison.Ordinal)) || current.Substring(current.IndexOf("  m_configObjects:", StringComparison.Ordinal)) != original.Substring(original.IndexOf("  m_configObjects:", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("디스크 BuildSettings 또는 블록 밖 설정이 일치하지 않습니다.");
        }
    }

    /// <summary>[기능]: 변경 없이 현행 네 씬의 누락과 UI 참조를 기록한다. [작성자]: 윤승종</summary>
    private static JArray CurrentContracts()
    {
        JArray result = new JArray();
        for (int i = 0; i < m_old.Length; i++)
        {
            string path = File.Exists(m_old[i]) ? m_old[i] : m_new[i];
            Scene scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                JArray roots = new JArray();
                JArray views = new JArray();
                int missing = 0;
                int components = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    roots.Add(root.name);
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    {
                        missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                        foreach (Component c in t.GetComponents<Component>())
                        {
                            if (c == null)
                            {
                                continue;
                            }
                            components++;
                            if (!c.GetType().FullName.StartsWith("Semari.Presentation."))
                            {
                                continue;
                            }
                            JObject fields = new JObject();
                            SerializedProperty property = new SerializedObject(c).GetIterator();
                            while (property.Next(true))
                            {
                                string field = property.propertyPath.Split('.')[0];
                                if (property.propertyType == SerializedPropertyType.ObjectReference && c.GetType().GetField(field, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly) != null)
                                {
                                    bool present = property.objectReferenceValue != null;
                                    fields[property.propertyPath] = present;
                                    if (!present)
                                    {
                                        throw new InvalidOperationException("현행 UI 필수 참조 누락: " + c.GetType().Name + "/" + property.propertyPath);
                                    }
                                }
                            }
                            views.Add(new JObject { ["type"] = c.GetType().FullName, ["fields"] = fields });
                        }
                    }
                }
                if (missing != 0)
                {
                    throw new InvalidOperationException("현행 씬 Missing이 있습니다.");
                }
                result.Add(new JObject { ["guid"] = m_guids[i], ["roots"] = roots, ["normalComponents"] = components, ["missing"] = missing, ["views"] = views });
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
        return result;
    }

    /// <summary>[기능]: 전체 자산의 씬 직접 소비자를 읽기 전용으로 찾는다. [작성자]: 윤승종</summary>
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

    /// <summary>[기능]: 씬 목록 외의 입력 구성 객체를 전역 ID로 기록한다. [작성자]: 윤승종</summary>
    private static JObject ConfigObjects()
    {
        JObject result = new JObject();
        foreach (string name in EditorBuildSettings.GetConfigObjectNames().OrderBy(value => value))
        {
            EditorBuildSettings.TryGetConfigObject<Object>(name, out Object value);
            result[name] = value == null ? "null" : GlobalObjectId.GetGlobalObjectIdSlow(value).ToString();
        }
        return result;
    }

    /// <summary>[기능]: 파일의 SHA256을 계산한다. [작성자]: 윤승종</summary>
    private static string Hash(string path)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
    }

    /// <summary>[기능]: 미저장 사용자 씬과 실행 중 Play 상태를 보존한다. [작성자]: 윤승종</summary>
    private static void RequireClean()
    {
        if (Application.isPlaying || EditorApplication.isCompiling)
        {
            throw new InvalidOperationException("정지된 편집 상태가 필요합니다.");
        }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                throw new InvalidOperationException("사용자 미저장 씬을 보존합니다.");
            }
        }
    }

    /// <summary>[기능]: 새 Lobby 씬의 실제 주입·카드3개·점유 인원을 민감 정보 없이 검사한다. [작성자]: 윤승종</summary>
    public static string Runtime()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Lobby")
        {
            throw new InvalidOperationException("새 Lobby Play 상태가 아닙니다.");
        }
        var view = Object.FindFirstObjectByType<Semari.Presentation.Lobby.LobbyView>();
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var vm = (Semari.Presentation.Lobby.LobbyViewModel)view.GetType().GetField("m_viewModel", flags).GetValue(view);
        bool bound = (bool)view.GetType().GetField("m_isBound", flags).GetValue(view);
        int occupied = 0;
        for (int i = 0; i < 3; i++)
        {
            if (vm.Snapshot.GetSlot(i).IsOccupied)
            {
                occupied++;
            }
        }
        SerializedObject so = new SerializedObject(view);
        JObject cards = new JObject();
        foreach (string name in new[] {"m_slotTexts", "m_cardNicknames", "m_cardReadyLabels", "m_cardSelfLabels", "m_swapButtons"})
        {
            SerializedProperty property = so.FindProperty(name);
            if (property.arraySize != 3)
            {
                throw new InvalidOperationException("카드3개 계약 불일치");
            }
            for (int i = 0; i < 3; i++)
            {
                if (property.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    throw new InvalidOperationException("카드 바인딩 누락");
                }
            }
            cards[name] = property.arraySize;
        }
        if (!bound)
        {
            throw new InvalidOperationException("Lobby View 바인딩 실패");
        }
        JObject report = new JObject { ["scene"] = SceneManager.GetActiveScene().path, ["bound"] = bound, ["cards"] = cards, ["occupied"] = occupied, ["offline"] = vm.IsOffline };
        File.WriteAllText(m_output + (vm.IsOffline ? "runtime-offline.json" : "runtime-connected.json"), report.ToString());
        return report.ToString();
    }

    /// <summary>[기능]: 기존 나가기 콜백으로 확인 세션을 정리한다. [작성자]: 윤승종</summary>
    public static string Leave()
    {
        if (!Application.isPlaying)
        {
            throw new InvalidOperationException("Play 전용입니다.");
        }
        var view = Object.FindFirstObjectByType<Semari.Presentation.Lobby.LobbyView>();
        view.GetType().GetMethod("func_OnLeaveClicked", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
        return "기존 Leave 경로 호출 완료";
    }

}
