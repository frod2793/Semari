using System;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// [기능]: Windows x64용 datachannel.dll의 Unity PluginImporter 설정을 구성하고 검증하는 자동화 빌더.
///         Editor(Windows x64) 및 StandaloneWindows64(x64) 전용으로 플랫폼 호환성을 격리 설정한다.
/// [작성자]: 윤승종
/// </summary>
public static class ConfigureSemariWindowsNativePlugin
{
    private const string PluginPath = "Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll";

    /// <summary>
    /// [기능]: PluginImporter를 통해 datachannel.dll의 플랫폼 호환성을 구성하고 Getter로 재검증한 후 결과를 반환한다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-01
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: Windows x64 전용 플랫폼 바인딩 및 Getter 검증 로직 구현
    /// </summary>
    public static string Run()
    {
        PluginImporter importer = AssetImporter.GetAtPath(PluginPath) as PluginImporter;
        if (importer == null)
        {
            string notFoundMsg = $"[ConfigureSemariWindowsNativePlugin] 에셋을 찾을 수 없거나 PluginImporter가 아닙니다: {PluginPath}";
            Debug.LogError(notFoundMsg);
            throw new InvalidOperationException(notFoundMsg);
        }

        // 1. AnyPlatform 비활성화
        importer.SetCompatibleWithAnyPlatform(false);

        // 2. Editor 활성화 (OS: Windows, CPU: x86_64)
        importer.SetCompatibleWithEditor(true);
        importer.SetEditorData("OS", "Windows");
        importer.SetEditorData("CPU", "x86_64");

        // 3. StandaloneWindows64 활성화 (CPU: x86_64)
        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows64, true);
        importer.SetPlatformData(BuildTarget.StandaloneWindows64, "CPU", "x86_64");

        // 4. 기타 플랫폼 비활성화 (Windows32, macOS, Linux, WebGL 등)
        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneWindows, false);
        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, false);
        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneLinux64, false);
        importer.SetCompatibleWithPlatform(BuildTarget.WebGL, false);
        importer.SetCompatibleWithPlatform(BuildTarget.Android, false);
        importer.SetCompatibleWithPlatform(BuildTarget.iOS, false);

        // 5. 저장 및 리임포트
        importer.SaveAndReimport();

        // 6. Getter를 통한 설정 정합성 전수 검증
        PluginImporter reloadedImporter = AssetImporter.GetAtPath(PluginPath) as PluginImporter;
        if (reloadedImporter == null)
        {
            string reloadError = $"[ConfigureSemariWindowsNativePlugin] 리임포트 후 PluginImporter를 다시 로드하지 못했습니다: {PluginPath}";
            Debug.LogError(reloadError);
            throw new InvalidOperationException(reloadError);
        }

        bool anyPlatform = reloadedImporter.GetCompatibleWithAnyPlatform();
        bool editorCompat = reloadedImporter.GetCompatibleWithEditor();
        string editorOs = reloadedImporter.GetEditorData("OS");
        string editorCpu = reloadedImporter.GetEditorData("CPU");
        bool win64Compat = reloadedImporter.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64);
        string win64Cpu = reloadedImporter.GetPlatformData(BuildTarget.StandaloneWindows64, "CPU");
        bool win32Compat = reloadedImporter.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows);
        bool osxCompat = reloadedImporter.GetCompatibleWithPlatform(BuildTarget.StandaloneOSX);
        bool linuxCompat = reloadedImporter.GetCompatibleWithPlatform(BuildTarget.StandaloneLinux64);
        bool webglCompat = reloadedImporter.GetCompatibleWithPlatform(BuildTarget.WebGL);
        bool androidCompat = reloadedImporter.GetCompatibleWithPlatform(BuildTarget.Android);
        bool iosCompat = reloadedImporter.GetCompatibleWithPlatform(BuildTarget.iOS);

        if (anyPlatform)
        {
            throw new InvalidOperationException("[ConfigureSemariWindowsNativePlugin] AnyPlatform이 비활성화되지 않았습니다.");
        }

        if (!editorCompat || editorOs != "Windows" || editorCpu != "x86_64")
        {
            throw new InvalidOperationException($"[ConfigureSemariWindowsNativePlugin] Editor 설정 불일치: compat={editorCompat}, OS={editorOs}, CPU={editorCpu}");
        }

        if (!win64Compat || win64Cpu != "x86_64")
        {
            throw new InvalidOperationException($"[ConfigureSemariWindowsNativePlugin] StandaloneWindows64 설정 불일치: compat={win64Compat}, CPU={win64Cpu}");
        }

        if (win32Compat || osxCompat || linuxCompat || webglCompat || androidCompat || iosCompat)
        {
            throw new InvalidOperationException($"[ConfigureSemariWindowsNativePlugin] 불필요한 플랫폼이 활성화되어 있습니다: Win32={win32Compat}, OSX={osxCompat}, Linux={linuxCompat}, WebGL={webglCompat}, Android={androidCompat}, iOS={iosCompat}");
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("[ConfigureSemariWindowsNativePlugin] 플러그인 임포터 구성 및 검증 성공:");
        sb.AppendLine($"  - 대상: {PluginPath}");
        sb.AppendLine($"  - AnyPlatform: {anyPlatform}");
        sb.AppendLine($"  - Editor: compat={editorCompat}, OS={editorOs}, CPU={editorCpu}");
        sb.AppendLine($"  - StandaloneWindows64: compat={win64Compat}, CPU={win64Cpu}");
        sb.AppendLine($"  - 기타 플랫폼 격리(비활성화): Win32={win32Compat}, OSX={osxCompat}, Linux={linuxCompat}, WebGL={webglCompat}, Android={androidCompat}, iOS={iosCompat}");

        string resultMessage = sb.ToString();
        Debug.Log(resultMessage);
        return resultMessage;
    }
}
