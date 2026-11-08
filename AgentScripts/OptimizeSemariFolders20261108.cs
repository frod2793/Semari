using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>[기능]: 승인된 도구3개 보관 이동과 빈 폴더4개만 정리한다. [작성자]: 윤승종</summary>
public static class OptimizeSemariFolders20261108
{
    private const string m_root = "E:/Unity_workSpace/Projects/GW_Devpirot";
    private const string m_output = "Temp/semari-folder-optimization-20261108/execution/";
    private const string m_archive = "AgentScripts/Archive/LegacyUi20261108/";
    private static readonly string[] m_tools = { "PatchSemariTitleEntry.cs", "RemoveSemariTitleMissingScripts.cs", "RemoveSemariLegacyUi.cs" };
    private static readonly string[] m_folders = { "Assets/_Game/Prefabs/UI", "Assets/_Game/Tests", "Assets/_Game/_DesignSource/Scenes/SampleScene", "Assets/_Game/_DesignSource/Scenes" };
    private static readonly string[] m_guids = { "5ee56d2369a3040dfa431f5cf64c2ea1", "29412762023f682458758825cae7aa5f", "4dac8a19941404552b658ceb873462fd", "75eb9ad7894ac4dcda61d25a58368799" };

    /// <summary>[기능]: Task 원본 파일과 폴더 meta 및 호출자 검사를 기록한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        RequireClean();
        Directory.CreateDirectory(Resolve(m_output));
        JObject tools = new JObject();
        foreach (string name in m_tools)
        {
            string source = "AgentScripts/" + name;
            string path = File.Exists(Resolve(source)) ? source : m_archive + name;
            if (!File.Exists(Resolve(path)))
            {
                throw new InvalidOperationException("도구 원본이 없습니다: " + source);
            }
            Backup(path, source);
            tools[name] = new JObject { ["source"] = source, ["destination"] = m_archive + name, ["sha256"] = Hash(Resolve(path)), ["bytes"] = new FileInfo(Resolve(path)).Length };
        }
        JObject folders = new JObject();
        for (int i = 0; i < m_folders.Length; i++)
        {
            string path = m_folders[i];
            if (File.Exists(Resolve(path + ".meta")))
            {
                Backup(path + ".meta", path + ".meta");
            }
            folders[path] = FolderState(i);
        }
        JArray callers = ToolCallers();
        if (callers.Count != 0)
        {
            throw new InvalidOperationException("도구의 새 정상 호출자가 있습니다.");
        }
        JObject result = new JObject { ["tools"] = tools, ["folders"] = folders, ["activeToolCallers"] = callers, ["buildSettingsSha256"] = Hash(Resolve("ProjectSettings/EditorBuildSettings.asset")), ["buildScenes"] = BuildScenes() };
        string pathBefore = m_output + "before.json";
        File.WriteAllText(Resolve(File.Exists(Resolve(pathBefore)) ? m_output + "inspect-current.json" : pathBefore), result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: 도구를 덮어쓰지 않고 이동한 뒤 실제 빈 폴더만 순서대로 삭제한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        RequireClean();
        JObject before = JObject.Parse(File.ReadAllText(Resolve(m_output + "before.json")));
        if (ToolCallers().Count != 0)
        {
            throw new InvalidOperationException("도구 정상 호출자가 생겨 보관 이동을 중단합니다.");
        }
        foreach (string name in m_tools)
        {
            string source = Resolve("AgentScripts/" + name);
            string destination = Resolve(m_archive + name);
            if (File.Exists(source) && File.Exists(destination))
            {
                throw new InvalidOperationException("목적지 충돌을 덮어쓰지 않습니다: " + destination);
            }
            if (!File.Exists(source) && File.Exists(destination) && !File.Exists(Resolve(m_output + "apply.json")))
            {
                throw new InvalidOperationException("자동화 기록 없는 외부 이동을 보존합니다.");
            }
        }
        int moved = 0;
        int deleted = 0;
        JArray checks = new JArray();
        foreach (string name in m_tools)
        {
            string source = Resolve("AgentScripts/" + name);
            string destination = Resolve(m_archive + name);
            string expected = before["tools"][name].Value<string>("sha256");
            if (File.Exists(source))
            {
                if (Hash(source) != expected)
                {
                    throw new InvalidOperationException("백업 후 도구 사용자 변경을 보존합니다.");
                }
                Directory.CreateDirectory(Resolve(m_archive));
                File.Move(source, destination);
                moved++;
            }
            if (!File.Exists(destination) || Hash(destination) != expected)
            {
                throw new InvalidOperationException("도구 보관 해시 불일치");
            }
        }
        for (int i = 0; i < m_folders.Length; i++)
        {
            string path = m_folders[i];
            if (!Directory.Exists(Resolve(path)))
            {
                if (File.Exists(Resolve(path + ".meta")))
                {
                    throw new InvalidOperationException("폴더 없이 meta만 남아 있습니다.");
                }
                continue;
            }
            JObject state = FolderState(i);
            checks.Add(state);
            if (!state.Value<bool>("empty") || ((JArray)state["normalConsumers"]).Count != 0 || ((JArray)state["runtimeStringConsumers"]).Count != 0)
            {
                throw new InvalidOperationException("새 파일 또는 소비자가 있어 폴더를 보존합니다: " + path);
            }
            if (state.Value<string>("guid") != m_guids[i] || Hash(Resolve(path + ".meta")) != Hash(Resolve(m_output + "backup/" + path + ".meta")))
            {
                throw new InvalidOperationException("폴더 GUID/meta 사용자 변경을 보존합니다.");
            }
            if (!AssetDatabase.DeleteAsset(path))
            {
                throw new InvalidOperationException("빈 폴더 API 삭제 실패: " + path);
            }
            deleted++;
        }
        JObject result = new JObject { ["movedThisRun"] = moved, ["deletedFoldersThisRun"] = deleted, ["preDeleteChecks"] = checks };
        File.WriteAllText(Resolve(m_output + (moved + deleted == 0 ? "idempotent.json" : "apply.json")), result.ToString());
        Validate();
        return result.ToString();
    }

    /// <summary>[기능]: 보관 파일의 바이트와 빈 폴더 제거 및 현행 씬 설정 불변을 확인한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        RequireClean();
        JObject before = JObject.Parse(File.ReadAllText(Resolve(m_output + "before.json")));
        foreach (string name in m_tools)
        {
            if (File.Exists(Resolve("AgentScripts/" + name)) || !File.Exists(Resolve(m_archive + name)) || Hash(Resolve(m_archive + name)) != before["tools"][name].Value<string>("sha256"))
            {
                throw new InvalidOperationException("도구 이동/바이트 보존 계약 불일치");
            }
        }
        foreach (string path in m_folders)
        {
            if (Directory.Exists(Resolve(path)) || File.Exists(Resolve(path + ".meta")) || AssetDatabase.IsValidFolder(path))
            {
                throw new InvalidOperationException("삭제 대상 폴더가 남았습니다.");
            }
        }
        if (Hash(Resolve("ProjectSettings/EditorBuildSettings.asset")) != before.Value<string>("buildSettingsSha256") || !JToken.DeepEquals(before["buildScenes"], BuildScenes()) || ToolCallers().Count != 0)
        {
            throw new InvalidOperationException("현행 설정 또는 호출자 계약 불일치");
        }
        JObject result = new JObject { ["archivedTools"] = 3, ["removedFolders"] = 4, ["toolBytesPreserved"] = true, ["activeToolCallers"] = 0, ["buildSettingsAndScenePathsPreserved"] = true };
        File.WriteAllText(Resolve(m_output + "validate.json"), result.ToString());
        return result.ToString();
    }

    /// <summary>[기능]: 폴더 직전 내용과 정상 참조 및 역사적 문자열을 구별한다. [작성자]: 윤승종</summary>
    private static JObject FolderState(int index)
    {
        string path = m_folders[index];
        JArray normal = new JArray();
        JArray runtime = new JArray();
        JArray historical = new JArray();
        foreach (string asset in AssetDatabase.GetAllAssetPaths())
        {
            if (!asset.StartsWith("Assets/") || asset == path || AssetDatabase.IsValidFolder(asset))
            {
                continue;
            }
            if (AssetDatabase.GetDependencies(asset, false).Contains(path))
            {
                normal.Add(asset);
            }
        }
        foreach (string root in new[] {"Assets", "AgentScripts"})
        {
            foreach (string file in Directory.GetFiles(Resolve(root), "*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (!new[] {".cs", ".ps1", ".cjs", ".json", ".asset", ".prefab", ".unity", ".asmdef", ".uxml"}.Contains(extension))
                {
                    continue;
                }
                string relative = file.Substring(Resolve("").Length).TrimStart(Path.DirectorySeparatorChar).Replace('\\', '/');
                string text = File.ReadAllText(file);
                if (!text.Contains(path) && !text.Contains(m_guids[index]))
                {
                    continue;
                }
                bool oldMap = relative.StartsWith(m_archive) || relative == "AgentScripts/OrganizeSemariScenes20261108.cs" || relative == "AgentScripts/OptimizeSemariFolders20261108.cs" || m_tools.Any(name => relative == "AgentScripts/" + name);
                if (oldMap)
                {
                    historical.Add(relative);
                }
                else
                {
                    runtime.Add(relative);
                }
            }
        }
        string[] children = AssetDatabase.IsValidFolder(path) ? AssetDatabase.FindAssets("", new[] {path}).Select(AssetDatabase.GUIDToAssetPath).Where(child => child != path && (File.Exists(Resolve(child)) || Directory.Exists(Resolve(child)))).ToArray() : new string[0];
        return new JObject { ["path"] = path, ["guid"] = AssetDatabase.AssetPathToGUID(path), ["empty"] = Directory.Exists(Resolve(path)) && !Directory.EnumerateFileSystemEntries(Resolve(path)).Any() && children.Length == 0, ["assetDatabaseChildren"] = new JArray(children), ["normalConsumers"] = normal, ["runtimeStringConsumers"] = runtime, ["historicalMapStrings"] = historical };
    }

    /// <summary>[기능]: 현재 코드나 운영 도구의 세 폐기 도구 호출을 검사한다. [작성자]: 윤승종</summary>
    private static JArray ToolCallers()
    {
        JArray result = new JArray();
        foreach (string root in new[] {"Assets/_Game", "AgentScripts"})
        {
            foreach (string file in Directory.GetFiles(Resolve(root), "*", SearchOption.AllDirectories))
            {
                if (!new[] {".cs", ".ps1", ".cjs", ".json"}.Contains(Path.GetExtension(file).ToLowerInvariant()))
                {
                    continue;
                }
                string relative = file.Substring(Resolve("").Length).TrimStart(Path.DirectorySeparatorChar).Replace('\\', '/');
                if (relative.StartsWith(m_archive) || relative == "AgentScripts/OptimizeSemariFolders20261108.cs" || m_tools.Any(name => relative == "AgentScripts/" + name))
                {
                    continue;
                }
                string text = File.ReadAllText(file);
                if (m_tools.Any(name => text.Contains(Path.GetFileNameWithoutExtension(name))))
                {
                    result.Add(relative);
                }
            }
        }
        return result;
    }

    /// <summary>[기능]: 빌드 씬 순서와 GUID 및 원본 바이트를 읽기 전용으로 기록한다. [작성자]: 윤승종</summary>
    private static JArray BuildScenes()
    {
        return new JArray(EditorBuildSettings.scenes.Select(scene => new JObject { ["path"] = scene.path, ["enabled"] = scene.enabled, ["guid"] = AssetDatabase.AssetPathToGUID(scene.path), ["sha256"] = Hash(Resolve(scene.path)), ["metaSha256"] = Hash(Resolve(scene.path + ".meta")) }));
    }

    /// <summary>[기능]: 승인 작업의 원본을 덮어쓰지 않고 백업한다. [작성자]: 윤승종</summary>
    private static void Backup(string path, string originalName)
    {
        string target = Resolve(m_output + "backup/" + originalName);
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        if (!File.Exists(target))
        {
            File.Copy(Resolve(path), target, false);
        }
    }

    /// <summary>[기능]: 워크스페이스 내부의 절대 경로와 reparse 경계를 검증한다. [작성자]: 윤승종</summary>
    private static string Resolve(string relative)
    {
        string root = Path.GetFullPath(m_root);
        string path = Path.GetFullPath(Path.Combine(root, relative));
        if (path != root && !path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("워크스페이스 밖 경로입니다.");
        }
        string cursor = path;
        while (cursor != null && cursor.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            if ((File.Exists(cursor) || Directory.Exists(cursor)) && (File.GetAttributes(cursor) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException("심볼릭 링크 또는 junction 경로를 사용하지 않습니다.");
            }
            cursor = Path.GetDirectoryName(cursor);
        }
        return path;
    }

    /// <summary>[기능]: 파일 SHA256을 계산한다. [작성자]: 윤승종</summary>
    private static string Hash(string path)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
    }

    /// <summary>[기능]: 사용자 미저장 씬과 기존 Editor 상태를 보존한다. [작성자]: 윤승종</summary>
    private static void RequireClean()
    {
        if (Application.isPlaying || EditorApplication.isCompiling || !Path.GetFullPath(Directory.GetCurrentDirectory()).Equals(Path.GetFullPath(m_root), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("정확한 프로젝트의 정지 편집 상태가 필요합니다.");
        }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                throw new InvalidOperationException("미저장 사용자 씬을 보존합니다.");
            }
        }
    }
}
