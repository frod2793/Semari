using System;
using System.IO;
using UnityEditor;

/// <summary>[기능]: 메인이 검토한 SDK 선별 패키지만 가져오는 독립 Editor 진입점입니다. [작성자]: 윤승종</summary>
public static class ImportPhotonVoiceSdk
{
    /// <summary>[기능]: 메인이 디스크의 실제 SDK 참조를 Unity에 재해석시키는 정식 AssetDatabase 진입점입니다. [작성자]: 윤승종</summary>
    public static object RefreshReferences()
    {
        const string assembly = "Assets/_Game/Scripts/GW_Devpirot.Main.asmdef";
        AssetDatabase.ImportAsset(assembly, ImportAssetOptions.ForceUpdate);
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        return new { assembly, refreshed = true, compile = "not_run: 메인 후속 컴파일" };
    }

    /// <summary>[기능]: SDK가 요구하는 공식 UPM 의존성 설치 요청만 반환하며 화면 캡처는 실행하지 않습니다. [작성자]: 윤승종</summary>
    public static object AddDependency()
    {
        const string url = "https://github.com/hecomi/uWindowCapture.git#upm";
        var request = UnityEditor.PackageManager.Client.Add(url);
        return new { package = url, requested = true, completed = request.IsCompleted, status = request.Status.ToString(),
            compile = "not_run: 메인 패키지 해석 완료 후 확인" };
    }

    /// <summary>[기능]: 기존 Fusion/PUN/Chat/PhotonLibs를 제외해 작성한 패키지를 비대화식 임포트합니다. [작성자]: 윤승종</summary>
    public static object Run()
    {
        const string package = "/tmp/gw-voice-settings-20261004/photon-voice-sdk-v2.64-filtered.unitypackage";
        if (!File.Exists(package)) throw new FileNotFoundException("메인이 검토한 Photon Voice 선별 패키지가 없습니다.", package);
        // 원본 전체 unitypackage는 사용하지 않습니다. 선별 manifest/충돌 검토는 메인이 수행합니다.
        AssetDatabase.ImportPackage(package, false);
        return new { package, importRequested = true, compile = "not_run: 메인 후속 확인" };
    }
}
