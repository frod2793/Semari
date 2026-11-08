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

/// <summary>[기능]: 승인된 씬 이동과 레거시 삭제를 GUID 및 원본 보존 계약으로 수행한다. [작성자]: 윤승종</summary>
public static class OrganizeSemariScenes20261108
{
    private const string m_output = "Temp/semari-scene-cleanup-20261108/";
    private const string m_lighting = "Assets/_Game/Scenes/GameScene/LightingData.asset";
    private static readonly string[] m_old = { "Assets/_Game/Scenes/TitleScene.unity", "Assets/_Game/Semari/Scenes/Semari_Lobby.unity", "Assets/_Game/Semari/Scenes/Semari_Level01.unity", "Assets/_Game/Semari/Scenes/Semari_LevelEntry.unity" };
    private static readonly string[] m_new = { "Assets/_Game/Scenes/Bootstrap.unity", "Assets/_Game/Scenes/Lobby.unity", "Assets/_Game/Scenes/Level01.unity", "Assets/_Game/Scenes/LevelEntry.unity" };
    private static readonly string[] m_guids = { "39638a2fc12d82d4089076859edb51db", "4dc5bc00b87ec45558ff05b2a8e7bbe1", "a5858cf28a4b04431ba321a6429fbc60", "b91b950dd257d4bc69bd203c1febf31e" };
    private static readonly string[] m_delete = { "Assets/_Game/Scenes/GameScene.unity", "Assets/_Game/Scenes/OutGameScene.unity", "Assets/_Game/_DesignSource/Scenes/SampleScene.unity", "Assets/_Game/_DesignSource/Scenes/TestMap_01.unity" };

    /// <summary>[기능]: 수정 전 파일과 소비자 및 씬 계약을 기록하고 반복 호출 시 원본을 보존한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        RequireClean();
        Directory.CreateDirectory(m_output);
        JObject assets = new JObject();
        foreach (string old in m_old.Concat(m_delete))
        {
            int index = Array.IndexOf(m_old, old);
            string path = File.Exists(old) ? old : index >= 0 ? m_new[index] : old;
            if (!File.Exists(path))
            {
                assets[old] = new JObject { ["deleted"] = true };
                continue;
            }
            Backup(path);
            assets[old] = new JObject { ["path"] = path, ["guid"] = AssetDatabase.AssetPathToGUID(path), ["sha256"] = Hash(path), ["metaSha256"] = Hash(path + ".meta"), ["consumers"] = Consumers(path), ["dependencies"] = new JArray(AssetDatabase.GetDependencies(path, false)) };
        }
        Backup("ProjectSettings/EditorBuildSettings.asset");
        JObject report = new JObject { ["assets"] = assets, ["buildScenes"] = BuildScenes(), ["configObjects"] = ConfigObjects(), ["buildProfiles"] = new JArray(AssetDatabase.FindAssets("t:BuildProfile").Select(AssetDatabase.GUIDToAssetPath)), ["currentScenes"] = CurrentContracts() };
        string file = m_output + (File.Exists(m_output + "before.json") ? "inspect-current.json" : "before.json");
        File.WriteAllText(file, report.ToString());
        return new JObject { ["file"] = file, ["buildProfiles"] = report["buildProfiles"], ["deleteConsumers"] = new JArray(m_delete.Select(path => assets[path]["consumers"] ?? new JArray())) }.ToString();
    }

    /// <summary>[기능]: 정해진 경로만 이동·삭제하고 BuildSettings의 씬 목록만 갱신한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        RequireClean();
        JObject before = JObject.Parse(File.ReadAllText(m_output + "before.json"));
        if (((JArray)before["buildProfiles"]).Count > 0)
        {
            throw new InvalidOperationException("추가 BuildProfile 파일 검토가 필요합니다.");
        }
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        int moved = 0;
        int deleted = 0;
        int deletedCompanions = 0;
        try
        {
            for (int i = 0; i < m_old.Length; i++)
            {
                if (File.Exists(m_old[i]))
                {
                    if (File.Exists(m_new[i]) || File.Exists(m_new[i] + ".meta"))
                    {
                        throw new InvalidOperationException("목적지 덮어쓰기 금지: " + m_new[i]);
                    }
                    if (AssetDatabase.AssetPathToGUID(m_old[i]) != m_guids[i])
                    {
                        throw new InvalidOperationException("이동 원본 GUID 불일치");
                    }
                    AssertBackupBytes(m_old[i]);
                    string error = AssetDatabase.MoveAsset(m_old[i], m_new[i]);
                    if (!string.IsNullOrEmpty(error))
                    {
                        throw new InvalidOperationException(error);
                    }
                    moved++;
                }
                else if (AssetDatabase.AssetPathToGUID(m_new[i]) != m_guids[i])
                {
                    throw new InvalidOperationException("이동 완료 경로/GUID 불일치");
                }
            }
            EditorBuildSettingsScene[] desired = m_new.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            if (!EditorBuildSettings.scenes.Select(scene => scene.path + ":" + scene.enabled).SequenceEqual(desired.Select(scene => scene.path + ":" + scene.enabled)))
            {
                EditorBuildSettings.scenes = desired;
            }
            if (!JToken.DeepEquals(before["configObjects"], ConfigObjects()))
            {
                throw new InvalidOperationException("BuildSettings 입력 설정이 변경됐습니다.");
            }
            PersistBuildSettings();
            if (File.Exists(m_lighting))
            {
                JArray lightingConsumers = Consumers(m_lighting);
                JArray sceneConsumers = Consumers(m_delete[0]);
                if (lightingConsumers.Values<string>().Any(path => path != m_delete[0]) || sceneConsumers.Values<string>().Any(path => path != m_lighting))
                {
                    throw new InvalidOperationException("옛 조명/씬 순환쌍 밖의 소비자가 있습니다.");
                }
                File.WriteAllText(m_output + "lighting-pair-consumers-before-delete.json", new JObject { ["lightingConsumers"] = lightingConsumers, ["sceneConsumers"] = sceneConsumers }.ToString());
                AssertBackupBytes(m_lighting);
                if (!AssetDatabase.DeleteAsset(m_lighting))
                {
                    throw new InvalidOperationException("옛 조명 데이터 삭제 실패");
                }
                deletedCompanions++;
            }
            foreach (string path in m_delete)
            {
                if (!File.Exists(path))
                {
                    continue;
                }
                AssertBackupBytes(path);
                JArray consumers = Consumers(path);
                File.WriteAllText(m_output + Path.GetFileNameWithoutExtension(path) + "-consumers-before-delete.json", consumers.ToString());
                if (consumers.Count != 0)
                {
                    throw new InvalidOperationException("삭제 씬의 정상 자산 소비자가 남았습니다: " + path);
                }
                if (!AssetDatabase.DeleteAsset(path))
                {
                    throw new InvalidOperationException("삭제 실패: " + path);
                }
                deleted++;
            }
        }
        finally
        {
            foreach (SceneSetup item in setup)
            {
                int index = Array.IndexOf(m_old, item.path);
                if (index >= 0)
                {
                    item.path = m_new[index];
                }
            }
            EditorSceneManager.RestoreSceneManagerSetup(setup);
        }
        JObject result = new JObject { ["movedThisRun"] = moved, ["deletedScenesThisRun"] = deleted, ["deletedLightingAssetsThisRun"] = deletedCompanions, ["buildScenes"] = BuildScenes() };
        File.WriteAllText(m_output + (moved + deleted + deletedCompanions == 0 ? "idempotent.json" : "apply.json"), result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: GUID·원본 바이트·씬 계약·BuildSettings 입력 설정의 보존을 검사한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        RequireClean();
        JObject before = JObject.Parse(File.ReadAllText(m_output + "before.json"));
        if (File.Exists(m_lighting) || File.Exists(m_lighting + ".meta") || AssetDatabase.LoadMainAssetAtPath(m_lighting) != null || AssetDatabase.GetAllAssetPaths().Contains(m_lighting))
        {
            throw new InvalidOperationException("옛 조명 데이터가 남았습니다.");
        }
        for (int i = 0; i < m_old.Length; i++)
        {
            if (File.Exists(m_old[i]) || File.Exists(m_old[i] + ".meta") || AssetDatabase.GUIDToAssetPath(m_guids[i]) != m_new[i])
            {
                throw new InvalidOperationException("씬 이동/GUID 계약 불일치");
            }
            if (Hash(m_new[i]) != before["assets"][m_old[i]].Value<string>("sha256") || Hash(m_new[i] + ".meta") != before["assets"][m_old[i]].Value<string>("metaSha256"))
            {
                throw new InvalidOperationException("씬 또는 meta 바이트가 변경됐습니다.");
            }
        }
        foreach (string path in m_delete)
        {
            string guid = before["assets"][path].Value<string>("guid");
            string cachedPath = AssetDatabase.GUIDToAssetPath(guid);
            if (File.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(cachedPath) != null || AssetDatabase.GetAllAssetPaths().Contains(path))
            {
                throw new InvalidOperationException("삭제 씬이 남았습니다.");
            }
        }
        if (!EditorBuildSettings.scenes.Select(scene => scene.path).SequenceEqual(m_new) || EditorBuildSettings.scenes.Any(scene => !scene.enabled || !File.Exists(scene.path)) || !JToken.DeepEquals(before["configObjects"], ConfigObjects()))
        {
            throw new InvalidOperationException("BuildSettings 계약 불일치");
        }
        ValidateSettingsDisk();
        JArray contracts = CurrentContracts();
        if (!JToken.DeepEquals(before["currentScenes"], contracts))
        {
            throw new InvalidOperationException("현행 씬의 정상 계약이 변경됐습니다.");
        }
        string catalogScene = new Semari.Core.Domain.StageCatalog().Stages[0].SceneName;
        if (catalogScene != "Level01")
        {
            throw new InvalidOperationException("StageCatalog 경로 불일치");
        }
        JObject result = new JObject { ["guidAndBytesPreserved"] = true, ["deleted"] = new JArray(m_delete), ["buildScenes"] = BuildScenes(), ["configObjects"] = ConfigObjects(), ["sceneContracts"] = contracts, ["catalogScene"] = catalogScene };
        File.WriteAllText(m_output + "validate.json", result.ToString());
        return new JObject { ["guidAndBytesPreserved"] = true, ["configPreserved"] = true, ["sceneContractsPreserved"] = true, ["catalogScene"] = catalogScene }.ToString();
    }

    /// <summary>[기능]: 추가 승인된 옛 조명 데이터의 원본과 순환 참조를 기록한다. [작성자]: 윤승종</summary>
    public static string InspectLighting()
    {
        RequireClean();
        Backup(m_lighting);
        JObject report = new JObject { ["path"] = m_lighting, ["guid"] = AssetDatabase.AssetPathToGUID(m_lighting), ["sha256"] = Hash(m_lighting), ["metaSha256"] = Hash(m_lighting + ".meta"), ["type"] = AssetDatabase.GetMainAssetTypeAtPath(m_lighting).FullName, ["consumers"] = Consumers(m_lighting), ["dependencies"] = new JArray(AssetDatabase.GetDependencies(m_lighting, false)) };
        string file = m_output + "lighting-before.json";
        if (!File.Exists(file))
        {
            File.WriteAllText(file, report.ToString());
        }
        return report.ToString();
    }

    /// <summary>[기능]: 삭제 후 GUID 캐시와 실제 자산 생존 상태를 구별해 기록한다. [작성자]: 윤승종</summary>
    public static string InspectDeletionState()
    {
        JObject before = JObject.Parse(File.ReadAllText(m_output + "before.json"));
        JArray result = new JArray();
        foreach (string path in m_delete.Concat(new[] {m_lighting}))
        {
            string guid = path == m_lighting ? "2edb2086adfc0004b900f8961669b02e" : before["assets"][path].Value<string>("guid");
            string cached = AssetDatabase.GUIDToAssetPath(guid);
            result.Add(new JObject { ["path"] = path, ["fileExists"] = File.Exists(path), ["metaExists"] = File.Exists(path + ".meta"), ["cachedGuidPath"] = cached, ["loadedAssetExists"] = AssetDatabase.LoadMainAssetAtPath(path) != null, ["listedInAssetDatabase"] = AssetDatabase.GetAllAssetPaths().Contains(path) });
        }
        File.WriteAllText(m_output + "deletion-state.json", result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: 씬 목록의 메모리와 디스크 상태를 구분할 저장 객체를 읽는다. [작성자]: 윤승종</summary>
    public static string InspectBuildSettingsStorage()
    {
        RequireClean();
        Type type = typeof(EditorBuildSettings);
        JArray objects = new JArray();
        foreach (Object value in Resources.FindObjectsOfTypeAll(type))
        {
            objects.Add(new JObject { ["name"] = value.name, ["type"] = value.GetType().FullName, ["instanceId"] = value.GetInstanceID(), ["assetPath"] = AssetDatabase.GetAssetPath(value), ["json"] = EditorJsonUtility.ToJson(value) });
        }
        JObject report = new JObject { ["baseType"] = type.BaseType.FullName, ["settingsObjects"] = objects, ["saveMethods"] = new JArray(type.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Where(method => method.Name.IndexOf("Save", StringComparison.OrdinalIgnoreCase) >= 0).Select(method => method.ToString())) };
        File.WriteAllText(m_output + "build-settings-storage.json", report.ToString());
        return report.ToString();
    }

    /// <summary>[기능]: 다음 import 경계에서도 설정과 GUID 계약이 유지되는지 확인한다. [작성자]: 윤승종</summary>
    public static string ValidateAfterRefresh()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        return Validate();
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

    /// <summary>[기능]: BuildSettings의 등록 순서와 활성 여부를 기록한다. [작성자]: 윤승종</summary>
    private static JArray BuildScenes()
    {
        return new JArray(EditorBuildSettings.scenes.Select(scene => new JObject { ["path"] = scene.path, ["enabled"] = scene.enabled, ["guid"] = AssetDatabase.AssetPathToGUID(scene.path) }));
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

    /// <summary>[기능]: 원본 파일과 meta를 덮어쓰지 않고 보존한다. [작성자]: 윤승종</summary>
    private static void Backup(string path)
    {
        foreach (string file in new[] { path, path + ".meta" })
        {
            if (!File.Exists(file))
            {
                continue;
            }
            string backup = m_output + "backup/" + file;
            Directory.CreateDirectory(Path.GetDirectoryName(backup));
            if (!File.Exists(backup))
            {
                File.Copy(file, backup, false);
            }
        }
    }

    /// <summary>[기능]: 작업 중 외부 원본 변경을 발견하면 저장·삭제를 중단한다. [작성자]: 윤승종</summary>
    private static void AssertBackupBytes(string path)
    {
        foreach (string file in new[] { path, path + ".meta" })
        {
            if (Hash(file) != Hash(m_output + "backup/" + file))
            {
                throw new InvalidOperationException("백업 후 사용자 변경 감지: " + file);
            }
        }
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
}
