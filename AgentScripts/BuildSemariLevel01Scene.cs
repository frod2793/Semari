using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using Semari.Adapters.Level;
using Semari.Adapters.Input;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Rtc.Native;
using Semari.Adapters.P2P.Protocol;
using Semari.Composition;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Level;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;
using Debug = UnityEngine.Debug;

/// <summary>[기능]: 승인된 Level01 자산만 생성·검증하고 무관한 열린 씬/자산을 보존한다. [작성자]: 윤승종</summary>
public static class BuildSemariLevel01Scene
{
    private const string Root = "Assets/_Game/Semari/";
    private const string ScenePath = Root + "Scenes/Semari_Level01.unity";
    private const string NativePath = Root + "Plugins/macOS/libdatachannel.dylib";
    private static readonly string[] Names = { "Dog", "Cat", "Hamster" };

    /// <summary>[기능]: 플랫폼 지원·열린 씬·컴파일 상태를 읽기 전용으로 보고한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        string scenes = string.Join(";", Enumerable.Range(0, SceneManager.sceneCount).Select(i =>
        { var s = SceneManager.GetSceneAt(i); return s.path + ":dirty=" + s.isDirty + ":roots=" + string.Join(",", s.GetRootGameObjects().Select(o => o.name)); }));
        return "WebGL=" + BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL) +
            ";Windows=" + BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64) +
            ";preloaded=" + string.Join(",", PlayerSettings.GetPreloadedAssets().Select(o => o == null ? "null" : o.name + ":" + o.GetType().FullName)) + ";settings=" + (VContainerSettings.Instance == null ? "null" : VContainerSettings.Instance.name) + ";activeTarget=" + EditorUserBuildSettings.activeBuildTarget + ";fixedDelta=" + Time.fixedDeltaTime + ";scenes=" + scenes;
    }

    /// <summary>[기능]: 정식 PluginImporter로 macOS Editor/Standalone만 활성화한다. [작성자]: 윤승종</summary>
    public static string ConfigureNativePlugin()
    {
        var importer = AssetImporter.GetAtPath(NativePath) as PluginImporter;
        Require(importer != null, "Native PluginImporter 누락");
        importer.SetCompatibleWithAnyPlatform(false);
        foreach (BuildTarget target in Enum.GetValues(typeof(BuildTarget)))
        {
            if ((int)target > 0 && target != BuildTarget.StandaloneOSX)
            { try { importer.SetCompatibleWithPlatform(target, false); } catch (ArgumentException) { } }
        }
        importer.SetCompatibleWithEditor(true);
        importer.SetEditorData("OS", "OSX"); importer.SetEditorData("CPU", "AnyCPU");
        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, true);
        importer.SetPlatformData(BuildTarget.StandaloneOSX, "CPU", "AnyCPU");
        importer.SaveAndReimport();
        return "Editor=" + importer.GetCompatibleWithEditor() + ";OS=" + importer.GetEditorData("OS") +
            ";CPU=" + importer.GetEditorData("CPU") + ";OSX=" + importer.GetCompatibleWithPlatform(BuildTarget.StandaloneOSX) +
            ";Windows=" + importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64) + ";Any=" + importer.GetCompatibleWithAnyPlatform();
    }

    /// <summary>[기능]: 신규 프로필 3·프리팹 3·씬 1만 생성하고 BuildSettings 끝에 추가한다. [작성자]: 윤승종</summary>
    public static string Run(bool resumeGenerated = false)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++) { Require(!SceneManager.GetSceneAt(i).isDirty, "저장되지 않은 열린 씬 보존"); }
        Require(!File.Exists(ScenePath), "기존 Level01 덮어쓰기 금지");
        foreach (string name in Names)
        {
            Require(resumeGenerated || !File.Exists(Root + "Data/Animals/" + name + "Profile.asset"), "기존 동물 프로필 보존");
            Require(resumeGenerated || !File.Exists(Root + "Prefabs/Animals/Semari_" + name + ".prefab"), "기존 동물 프리팹 보존");
        }
        Folder(Root.TrimEnd('/')); Folder(Root + "Data"); Folder(Root + "Data/Animals"); Folder(Root + "Prefabs/Animals");
        var profiles = new AnimalProfile[3]; var prefabs = new AnimalMotor[3];
        float[] speed = { 3.5f, 3.5f, 3f }, jump = { 9f, 8.4f, 1.2f }, mass = { 3f, 1.5f, .5f }, radius = { .35f, .22f, .12f }, height = { .8f, .6f, .3f };
        for (int i = 0; i < 3; i++)
        {
            if (resumeGenerated)
            {
                profiles[i] = AssetDatabase.LoadAssetAtPath<AnimalProfile>(Root + "Data/Animals/" + Names[i] + "Profile.asset");
                prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab").GetComponent<AnimalMotor>();
                Require(profiles[i] != null && profiles[i].IsValid && prefabs[i].Animal == (Animal)(i + 1), "이번 작업의 부분 생성 자산 검증"); continue;
            }
            var p = ScriptableObject.CreateInstance<AnimalProfile>();
            p.Configure((Animal)(i + 1), speed[i], jump[i], mass[i], radius[i], height[i], i == 1 ? new Vector3(0, .55f, -.05f) : Vector3.up * height[i]);
            Require(p.IsValid, "동물 프로필 유효성");
            AssetDatabase.CreateAsset(p, Root + "Data/Animals/" + Names[i] + "Profile.asset"); profiles[i] = p;
            var go = new GameObject("Semari_" + Names[i]);
            try
            {
                var body = go.AddComponent<Rigidbody>(); body.mass = mass[i]; body.linearDamping = 0; body.constraints = RigidbodyConstraints.FreezeRotation;
                var capsule = go.AddComponent<CapsuleCollider>(); capsule.radius = radius[i]; capsule.height = height[i]; capsule.center = Vector3.up * height[i] * .5f;
                var entity = go.AddComponent<NetEntity>(); entity.Configure(0, body);
                var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.name = Names[i] + "Visual"; visual.transform.SetParent(go.transform, false); visual.transform.localPosition = Vector3.up * height[i] * .5f; visual.transform.localScale = new Vector3(2 * radius[i], height[i] * .5f, 2 * radius[i]);
                GameObject pouch = null;
                if (i == 2) { pouch = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(pouch.GetComponent<Collider>()); pouch.name = "KeyPouch"; pouch.transform.SetParent(go.transform, false); pouch.transform.localPosition = new Vector3(.13f, .17f, .08f); pouch.transform.localScale = Vector3.one * .12f; pouch.SetActive(false); }
                var motor = go.AddComponent<AnimalMotor>(); motor.Configure(p, entity, capsule, pouch);
                if (i == 1) { go.AddComponent<RiderMount>().Configure(motor); }
                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(go, Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab").GetComponent<AnimalMotor>();
            }
            finally { Object.DestroyImmediate(go); }
        }
        Scene original = SceneManager.GetActiveScene();
        bool emptyEditor = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(original.path) &&
            (original.rootCount == 0 || (original.rootCount == 2 && original.GetRootGameObjects().All(o =>
                (o.name == "Main Camera" && o.GetComponent<Camera>() != null) || (o.name == "Directional Light" && o.GetComponent<Light>() != null))));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, emptyEditor ? NewSceneMode.Single : NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            Cube("StartFloor", new Vector3(0, -.25f, 5), new Vector3(12, .5f, 18));
            Cube("LeftRim", new Vector3(-6.15f, .25f, 5), new Vector3(.3f, .5f, 18));
            Cube("BackRim", new Vector3(0, .25f, -4.15f), new Vector3(12, .5f, .3f));
            Cube("FrontRim", new Vector3(0, .25f, 14.15f), new Vector3(12, .5f, .3f));
            Cube("RightRimBack", new Vector3(6.15f, .25f, -2), new Vector3(.3f, .5f, 4));
            Cube("RightRimFront", new Vector3(6.15f, .25f, 8), new Vector3(.3f, .5f, 12));
            Cube("HighLedge", new Vector3(0, 1.325f, 11), new Vector3(6, 2.65f, 6));
            Cube("TunnelLeft", new Vector3(-1.625f, 3.65f, 12.1f), new Vector3(2.75f, 2, 3.8f));
            Cube("TunnelRight", new Vector3(1.625f, 3.65f, 12.1f), new Vector3(2.75f, 2, 3.8f));
            Cube("TunnelRoof", new Vector3(0, 3.86f, 12.1f), new Vector3(.5f, 1.58f, 3.8f));
            Cube("TunnelEnd", new Vector3(0, 2.86f, 13.6f), new Vector3(.5f, .42f, .8f));
            var marker = Cube("BoxTarget", new Vector3(0, .005f, 7.25f), new Vector3(1.6f, .01f, 1.6f)); Object.DestroyImmediate(marker.GetComponent<Collider>());
            var box = Cube("LargeBox", new Vector3(-3, .65f, 2), new Vector3(1.4f, 1.3f, 1.4f));
            var boxBody = box.AddComponent<Rigidbody>(); boxBody.constraints = RigidbodyConstraints.FreezeRotation;
            var boxEntity = box.AddComponent<NetEntity>(); boxEntity.Configure(1, boxBody); box.AddComponent<PushableBox>().Configure(BoxSize.Large, boxEntity);
            var keyGo = new GameObject("Key"); keyGo.transform.position = new Vector3(0, 2.8f, 12.7f);
            var keyVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(keyVisual.GetComponent<Collider>()); keyVisual.transform.SetParent(keyGo.transform, false); keyVisual.transform.localScale = Vector3.one * .1f;
            var key = keyGo.AddComponent<KeyItem>(); key.Configure(keyVisual, keyGo.transform);
            var doorGo = Cube("DoorBlocker", new Vector3(6.15f, 1.2f, 1), new Vector3(.3f, 2.4f, 2));
            var doorPoint = new GameObject("DoorInteraction"); doorPoint.transform.position = new Vector3(5.4f, .4f, 1);
            var door = doorGo.AddComponent<KeyDoor>(); door.Configure(new Collider[] { doorGo.GetComponent<BoxCollider>() }, doorGo.GetComponent<MeshRenderer>().gameObject, doorPoint.transform);
            Cube("DoorWallBack", new Vector3(6.15f, 2, -.5f), new Vector3(.3f, 4, 1)); Cube("DoorWallFront", new Vector3(6.15f, 2, 2.5f), new Vector3(.3f, 4, 1)); Cube("DoorLintel", new Vector3(6.15f, 3.2f, 1), new Vector3(.3f, 1.6f, 2));
            Cube("ExitFloor", new Vector3(8, -.25f, 1), new Vector3(4, .5f, 4)); Cube("ExitBack", new Vector3(8, 2, -1.15f), new Vector3(4, 4, .3f)); Cube("ExitFront", new Vector3(8, 2, 3.15f), new Vector3(4, 4, .3f)); Cube("ExitEnd", new Vector3(10.15f, 2, 1), new Vector3(.3f, 4, 4.6f)); Cube("ExitRoof", new Vector3(8, 4.15f, 1), new Vector3(4, .3f, 4.6f));
            var exitGo = new GameObject("ExitZone"); exitGo.transform.position = new Vector3(8.15f, 1.1f, 1); var exitBox = exitGo.AddComponent<BoxCollider>(); exitBox.size = new Vector3(3.4f, 2.2f, 3.6f); exitBox.isTrigger = true; var exit = exitGo.AddComponent<ExitZone>(); exit.Configure(exitBox);
            var respawnGo = new GameObject("RespawnVolume"); respawnGo.transform.position = new Vector3(2, -6, 5); var respawnBox = respawnGo.AddComponent<BoxCollider>(); respawnBox.size = new Vector3(40, 4, 40); respawnBox.isTrigger = true; var respawn = respawnGo.AddComponent<RespawnVolume>(); respawn.Configure(respawnBox);
            var spawns = new Transform[3]; for (int i = 0; i < 3; i++) { spawns[i] = new GameObject("Spawn" + i).transform; spawns[i].position = new Vector3((i - 1) * 1.5f, .05f, -2); }
            var cameraGo = new GameObject("Main Camera"); cameraGo.tag = "MainCamera"; cameraGo.AddComponent<Camera>(); var follow = cameraGo.AddComponent<LocalFollowCamera>(); cameraGo.transform.position = new Vector3(0, 7, -8); cameraGo.transform.rotation = Quaternion.Euler(30, 0, 0);
            var input = new GameObject("SemariInputCollector").AddComponent<SemariInputCollector>();
            var sync = new GameObject("LevelNetSync").AddComponent<LevelNetSync>(); sync.Configure(prefabs, spawns, new[] { boxEntity }, key, door, exit, respawn, follow, input);
            new GameObject("SemariLevelLifetimeScope").AddComponent<SemariLevelLifetimeScope>();
            var light = new GameObject("Directional Light").AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)); Hud();
            Require(EditorSceneManager.SaveScene(scene, ScenePath), "Level01 씬 저장 실패");
        }
        finally { if (!emptyEditor) { EditorSceneManager.CloseScene(scene, true); if (original.IsValid()) { SceneManager.SetActiveScene(original); } } }
        var old = EditorBuildSettings.scenes;
        Require(old.Length == 5, "기존 BuildSettings 5개 전제 불일치");
        Require(!old.Any(s => s.path == ScenePath), "중복 Level01");
        EditorBuildSettings.scenes = old.Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
        return "ok: profiles=3 prefabs=3 scene=1 HUD=9/2/3 buildScenes=6";
    }

    /// <summary>[기능]: 필요한 신규 폴더만 정식 생성한다. [작성자]: 윤승종</summary>
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) { return; }
        string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    /// <summary>[기능]: 정적 충돌 형상을 만든다. [작성자]: 윤승종</summary>
    private static GameObject Cube(string name, Vector3 position, Vector3 size)
    { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.position = position; go.transform.localScale = size; return go; }
    /// <summary>[기능]: HUD의 글리프가 있는 한글과 runtime 버튼을 연결한다. [작성자]: 윤승종</summary>
    private static void Hud()
    {
        var canvas = new GameObject("LevelHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
        var text = new TMP_Text[9]; string[] names = { "Objective", "MyAnimal", "KeyStatus", "DoorStatus", "ExitCount", "RetryCount", "Status", "ConnectionOverlay", "AbortedReason" };
        for (int i = 0; i < 9; i++) { text[i] = Text(canvas.transform, names[i], new Vector2(20, -20 - i * 48), names[i]); }
        var cleared = new GameObject("ClearedPanel", typeof(RectTransform)); cleared.transform.SetParent(canvas.transform, false); Text(cleared.transform, "Cleared", new Vector2(700, -250), "모두 출구에 도착했습니다"); cleared.SetActive(false);
        var aborted = new GameObject("AbortedPanel", typeof(RectTransform)); aborted.transform.SetParent(canvas.transform, false); Text(aborted.transform, "Aborted", new Vector2(700, -320), "진행이 중단되었습니다"); aborted.SetActive(false);
        var restart = Button(canvas.transform, "Restart", new Vector2(20, -560), "다시하기"); var back = Button(canvas.transform, "ReturnToRoom", new Vector2(300, -560), "방으로 복귀"); var leave = Button(canvas.transform, "Leave", new Vector2(580, -560), "나가기");
        canvas.AddComponent<LevelHudView>().Initialize(text[0], text[1], text[2], text[3], text[4], text[5], text[6], text[7], text[8], cleared, aborted, restart, back, leave);
    }
    /// <summary>[기능]: 기존 기본 폰트를 참조하는 텍스트만 생성한다. [작성자]: 윤승종</summary>
    private static TMP_Text Text(Transform parent, string name, Vector2 position, string value)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false); var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = position; rect.sizeDelta = new Vector2(950, 44); var text = go.GetComponent<TextMeshProUGUI>(); text.font = TMP_Settings.defaultFontAsset; text.fontSize = 28; text.text = value; return text;
    }
    /// <summary>[기능]: persistent listener 없는 버튼을 만든다. [작성자]: 윤승종</summary>
    private static Button Button(Transform parent, string name, Vector2 position, string value)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false); var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = position; rect.sizeDelta = new Vector2(260, 60); var label = Text(go.transform, "Label", Vector2.zero, value); StyleButton(go.GetComponent<Button>(), label); return go.GetComponent<Button>();
    }
    /// <summary>[기능]: 지원된 WebGL 대상의 스크립트만 컴파일한다. Player Build/플랫폼 설정 변경은 하지 않는다. [작성자]: 윤승종</summary>
    public static string CompileWebGlScripts()
    {
        Require(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL), "WebGL 모듈 지원 없음");
        string output = "/tmp/semari-n6-task_0f8865bde303/webgl-script-assemblies"; Directory.CreateDirectory(output);
        var settings = new UnityEditor.Build.Player.ScriptCompilationSettings { target = BuildTarget.WebGL, group = BuildTargetGroup.WebGL, options = UnityEditor.Build.Player.ScriptCompilationOptions.None };
        var result = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings, output);
        Require(result.assemblies != null && result.assemblies.Count > 0, "WebGL 스크립트 컴파일 결과 없음");
        return "WebGL script assemblies=" + result.assemblies.Count + ";activeTarget=" + EditorUserBuildSettings.activeBuildTarget;
    }

    /// <summary>[기능]: 실제 Unity Native 드라이버의 두 피어·양 채널 왕복·selected pair·콜백 해제를 검증한다. [작성자]: 윤승종</summary>
    public static async Task<string> NativeSmoke()
    {
        using var driver = new NativeRtcDriver();
        var config = new RtcPeerConfig(Array.Empty<RtcIceServer>());
        int[] ids = { driver.CreatePeer(in config), driver.CreatePeer(in config) }; Require(ids[0] > 0 && ids[1] > 0, "Unity native peer 생성");
        var opened = new int[2]; var received = new int[2]; var connected = new bool[2]; var remote = new bool[2];
        var pending = new[] { new List<RtcEvent>(), new List<RtcEvent>() }; var buffer = new byte[16384]; bool sent = false;
        driver.CreateOffer(ids[0]); var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 20)
        {
            while (driver.TryPollEvent(out RtcEvent ev, buffer))
            {
                int from = ev.Peer == ids[0] ? 0 : 1, to = 1 - from;
                switch (ev.Kind)
                {
                    case RtcEventKind.LocalOffer:
                    case RtcEventKind.LocalAnswer:
                        driver.SetRemoteDescription(ids[to], ev.Kind == RtcEventKind.LocalOffer ? RtcSdpKind.Offer : RtcSdpKind.Answer, ev.Sdp); remote[to] = true;
                        foreach (var candidate in pending[to]) { driver.AddRemoteCandidate(ids[to], candidate.Candidate, candidate.Mid); } pending[to].Clear();
                        if (ev.Kind == RtcEventKind.LocalOffer) { driver.CreateAnswer(ids[to]); } break;
                    case RtcEventKind.LocalCandidate:
                        if (remote[to]) { driver.AddRemoteCandidate(ids[to], ev.Candidate, ev.Mid); } else { pending[to].Add(ev); } break;
                    case RtcEventKind.ChannelOpen: opened[from] |= 1 << ev.Channel; break;
                    case RtcEventKind.PeerState: Require(ev.PeerState != RtcPeerState.Failed, "실제 peer Failed"); if (ev.PeerState == RtcPeerState.Connected) { connected[from] = true; } break;
                    case RtcEventKind.Message:
                        Require(buffer.AsSpan(0, ev.PayloadLength).SequenceEqual(new byte[] { 0, ev.Channel, (byte)to, 255, 42 }), "실제 바이너리 왕복 불일치"); received[from] |= 1 << ev.Channel; break;
                }
            }
            if (!sent && opened[0] == 3 && opened[1] == 3)
            {
                sent = true; for (int i = 0; i < 2; i++) { for (byte ch = 0; ch < 2; ch++) { Require(driver.Send(ids[i], ch, new byte[] { 0, ch, (byte)i, 255, 42 }), "실제 채널 송신"); } }
            }
            if (received[0] == 3 && received[1] == 3 && connected[0] && connected[1]) { break; }
            await Task.Delay(2);
        }
        Require(received[0] == 3 && received[1] == 3 && connected[0] && connected[1], "Unity 2peer 20초 왕복 제한");
        for (int i = 0; i < 2; i++) { Require(driver.TryGetSelectedPairIsRelay(ids[i], out bool relay) && !relay, "Unity selected pair direct"); driver.ClosePeer(ids[i]); }
        Require(driver.ActivePeerCount == 0, "Unity peer 제거"); driver.TryPollEvent(out _, buffer);
        Require(driver.PendingRetiredHandleCount == 0, "Unity quiescent GCHandle 해제"); driver.Dispose(); Require(driver.EventQueue.IsClosed, "Unity Dispose queue 닫힘");
        return "Unity actual Native 2peer Connected=2 channels=3/3 receive=3/3 direct=2 handles=0 Dispose=1 ms=" + clock.ElapsedMilliseconds;
    }

    /// <summary>[기능]: 내부 테스트 초기화 경계를 reflection으로 호출하며 물리 판정 자체는 제품 API로 실행한다. [작성자]: 윤승종</summary>
    private static void Internal(object target, string method, params object[] args)
    { target.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(target, args); }

    /// <summary>[기능]: 저장된 대상 씬만 열린 기본 PhysicsScene에서 실제 프리팹·물리·상호작용을 검증한다. [작성자]: 윤승종</summary>
    public static string PhysicsSmoke()
    {
        Require(!EditorApplication.isPlaying && SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "저장된 대상 씬 단독 상태 필요");
        Require(Physics.defaultPhysicsScene.IsValid(), "기본 PhysicsScene 필요");
        var originalMode = Physics.simulationMode; var created = new List<GameObject>(); var results = new List<string>(); Vector3 origin = new Vector3(10000, 0, 10000);
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            var floor = Cube("SmokeFloor", origin + Vector3.down * .25f, new Vector3(100, .5f, 100)); created.Add(floor);
            var motors = new AnimalMotor[3];
            for (int i = 0; i < 3; i++)
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab")); created.Add(go); go.transform.position = origin + Vector3.right * (i * 4);
                var m = go.GetComponent<AnimalMotor>(); motors[i] = m; Require(m.Entity.Initialize((ushort)(100 + i), true) && m.Initialize(i + 1, i, (Animal)(i + 1)), "실제 prefab 초기화"); Internal(m, "SetPlaying", true); m.Entity.SetSimulation(true);
            }
            Physics.SyncTransforms(); for (int step = 0; step < 20; step++) { Physics.Simulate(.02f); }
            float[] heights = new float[3];
            for (int i = 0; i < 3; i++)
            {
                var m = motors[i]; float start = m.Entity.Body.position.y; m.Apply(new ProcessedInputStep(1, 0, 0, 0, 0, true, false, false));
                for (int step = 0; step < 65; step++) { Physics.Simulate(.02f); heights[i] = Mathf.Max(heights[i], m.Entity.Body.position.y - start); }
            }
            Require(heights[0] < 1.3f && heights[1] > 1.35f && heights[2] < 1.3f, "점프 역할 검산"); results.Add("jump=" + string.Join("/", heights.Select(h => h.ToString("F3"))));
            var cat = motors[1]; var ham = motors[2]; ham.Entity.Body.position = cat.Entity.Body.position + Vector3.right * .6f; Physics.SyncTransforms(); var mount = cat.GetComponent<RiderMount>(); Require(mount.TryBoard(ham), "Cat Hamster 실제 탑승"); mount.Follow(); Require(!ham.GetComponent<CapsuleCollider>().enabled && ham.Entity.Body.isKinematic, "탑승 물리 정지"); Require(mount.TryDismount(ham), "기본 Physics.Raycast/Overlap 안전 하차"); results.Add("board/dismount=1");
            var boxGo = Cube("SmokeBox", origin + new Vector3(0, .65f, 1), new Vector3(1.4f, 1.3f, 1.4f)); created.Add(boxGo); var boxBody = boxGo.AddComponent<Rigidbody>(); var entity = boxGo.AddComponent<NetEntity>(); entity.Configure(1, boxBody); entity.Initialize(1, true); entity.SetSimulation(true); var box = boxGo.AddComponent<PushableBox>(); box.Configure(BoxSize.Large, entity); box.BeginStep();
            var dog = motors[0]; dog.Entity.Body.position = origin + new Vector3(0, .03f, -.08f); cat.Entity.Body.position = origin + new Vector3(0, .03f, -.08f); Physics.SyncTransforms(); Vector3 contact = boxGo.GetComponent<Collider>().ClosestPoint(origin + Vector3.up * .4f);
            Require(!box.TryPush(cat, Vector3.forward, 3.5f, contact), "Cat 대형 상자 거절"); cat.Entity.Body.position = origin + Vector3.right * 8; Physics.SyncTransforms(); Require(box.TryPush(dog, Vector3.forward, 3.5f, contact), "Dog 대형 상자 허용"); float boxZ = boxBody.position.z; Physics.Simulate(.02f); Require(boxBody.position.z > boxZ, "실물리 상자 이동"); results.Add("largeBox=DogOnly moved");
            var keyGo = new GameObject("SmokeKey"); created.Add(keyGo); keyGo.transform.position = ham.Entity.Body.position; var visual = new GameObject("Visual"); visual.transform.SetParent(keyGo.transform); var key = keyGo.AddComponent<KeyItem>(); key.Configure(visual, keyGo.transform); Internal(key, "SetAuthority", true); Require(key.TryPickUp(ham) && key.HolderActor == 3, "실제 열쇠 획득");
            var doorGo = Cube("SmokeDoor", ham.Entity.Body.position + Vector3.forward * .5f, Vector3.one); created.Add(doorGo); var door = doorGo.AddComponent<KeyDoor>(); door.Configure(new Collider[] { doorGo.GetComponent<Collider>() }, doorGo, doorGo.transform); Internal(door, "SetAuthority", true); var state = new LevelSnapshot(LevelPhase.Playing, false, 3, 0, 0, AbortReason.None); Require(door.TryOpen(ham, key, in state) && key.HolderActor == -1, "실제 문 열기·소모"); results.Add("key/door=1");
            var exitGo = new GameObject("SmokeExit"); created.Add(exitGo); exitGo.transform.position = origin + new Vector3(20, 1, 0); var volume = exitGo.AddComponent<BoxCollider>(); volume.size = new Vector3(4, 3, 4); volume.isTrigger = true; var exit = exitGo.AddComponent<ExitZone>(); exit.Configure(volume);
            for (int i = 0; i < 3; i++) { motors[i].Entity.Body.position = origin + new Vector3(19 + i * .7f, .1f, 0); } Physics.SyncTransforms(); Require(exit.Collect(motors) == 7, "실제 출구 3인 mask"); results.Add("exitMask=7");
            return "defaultPhysicsScene product APIs: " + string.Join(";", results);
        }
        finally
        {
            for (int i = created.Count - 1; i >= 0; i--) { if (created[i] != null) { Object.DestroyImmediate(created[i]); } }
            Physics.simulationMode = originalMode;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
    }

    /// <summary>[기능]: 실제 Root/Scoped DI와 저장된 필수 참조·폰트·build append를 검사한다. [작성자]: 윤승종</summary>
    public static string VerifyScene()
    {
        Require(EditorApplication.isPlaying && SceneManager.GetActiveScene().path == ScenePath, "실제 Level01 PlayMode 필요");
        var scene = SceneManager.GetActiveScene();
        var scope = Object.FindFirstObjectByType<SemariLevelLifetimeScope>(); Require(scope != null, "Level scope 누락");
        Require(VContainerSettings.Instance != null && VContainerSettings.Instance.RootLifetimeScope is SemariRootLifetimeScope, "실제 런타임 preloaded Semari Root");
        Require(scope.Container != null && scope.Parent != null, "실제 자동 초기화된 DI Scope");
        var resolver = scope.Container;
        var hub = resolver.Resolve<P2PLinkHub>(); Require(ReferenceEquals(hub, resolver.Resolve<IGameChannel>()), "동일 Root Hub");
        Require(resolver.Resolve<ISessionPort>() is Semari.Adapters.Network.Photon.PhotonP2PSessionAdapter && ReferenceEquals(resolver.Resolve<ISessionPort>(), resolver.Resolve<ILobbyPort>()) && ReferenceEquals(resolver.Resolve<ISessionPort>(), resolver.Resolve<ILevelFlowPort>()), "동일 P2P Adapter 3Port");
        var bridge = resolver.Resolve<LevelStateBridge>(); Require(ReferenceEquals(bridge, resolver.Resolve<ILevelStatePort>()), "동일 Scoped Bridge");
        resolver.Resolve<LevelSessionUseCase>(); resolver.Resolve<LevelHudViewModel>();
        var sync = resolver.Resolve<LevelNetSync>(); resolver.Resolve<SemariInputCollector>(); var view = resolver.Resolve<LevelHudView>();
        var fields = new SerializedObject(sync); Require(fields.FindProperty("m_animalPrefabs").arraySize == 3 && fields.FindProperty("m_spawnPoints").arraySize == 3 && fields.FindProperty("m_sceneEntities").arraySize == 1, "동물/스폰/엔티티 참조 수");
        foreach (string field in new[] { "m_key", "m_door", "m_exit", "m_respawn", "m_camera", "m_input" }) { Require(fields.FindProperty(field).objectReferenceValue != null, "필수 참조 " + field); }
        var ui = new SerializedObject(view); foreach (var field in typeof(LevelHudView).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
        { if (Attribute.IsDefined(field, typeof(SerializeField))) { Require(ui.FindProperty(field.Name).objectReferenceValue != null, "HUD 필수 참조 " + field.Name); } }
        Require(TMP_Settings.defaultFontAsset.HasCharacters("상자 → 고양이 → 햄스터 → 열쇠 → 출구"), "한글 목표 힌트 글리프");
        Require(Object.FindFirstObjectByType<ExitZone>().GetComponent<BoxCollider>().isTrigger && Object.FindFirstObjectByType<RespawnVolume>().GetComponent<BoxCollider>().isTrigger, "trigger 설정");
        Require(EditorBuildSettings.scenes.Length == 6 && EditorBuildSettings.scenes[5].path == ScenePath, "BuildSettings append");
        scope.DisposeCore(); Require(bridge.IsDisposed, "Scoped Bridge Dispose");
        if (scope.Parent != null) { scope.Parent.DisposeCore(); Object.DestroyImmediate(scope.Parent.gameObject); }
        return "DI Root sameHub/3Ports=1 Scoped6=1 refs=3/3/1+6 HUD=14 triggers=2 glyphs=1 disposedBridge=1 buildAppend=1";
    }

    /// <summary>[기능]: 대상 씬만 열린 깨끗한 전용 Editor에서 승인된 PlayMode 검증을 시작한다. [작성자]: 윤승종</summary>
    public static string BeginPlay()
    { Require(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "대상 씬 단독/clean 필요"); EditorApplication.EnterPlaymode(); return "PlayMode 시작 요청"; }
    /// <summary>[기능]: 이 작업이 시작한 PlayMode 검증을 종료한다. [작성자]: 윤승종</summary>
    public static string StopPlay() { EditorApplication.ExitPlaymode(); return "PlayMode 종료 요청"; }
    /// <summary>[기능]: 실접속 없이 Core 상태만 준비해 실제 PlayMode DI를 관측한다. 네트워크 성공 증거가 아니다. [작성자]: 윤승종</summary>
    public static async Task<string> PrepareLevelDi()
    {
        Require(EditorApplication.isPlaying, "PlayMode 필요");
        var root = Object.FindFirstObjectByType<SemariRootLifetimeScope>(); Require(root != null && root.Container != null, "실제 런타임 Root");
        var coordinator = root.Container.Resolve<SessionCoordinator>(); Require(coordinator.TryBeginConnect(), "오프라인 테스트 Core 초기화"); coordinator.CompleteConnect(true); coordinator.EnterLevel();
        var operation = SceneManager.LoadSceneAsync("Semari_Level01");
        while (!operation.isDone) { await Task.Delay(10); }
        return VerifyScene();
    }
    /// <summary>[기능]: 버튼 대비와 내부 라벨 범위를 명시한다. [작성자]: 윤승종</summary>
    private static void StyleButton(Button button, TMP_Text label)
    {
        button.GetComponent<Image>().color = new Color(.12f, .19f, .24f, 1);
        label.color = Color.white; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        var rect = label.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(240, 44);
    }
    /// <summary>[기능]: 이 작업이 생성한 Level01의 버튼 3개만 보정하고 해당 씬만 저장한다. [작성자]: 윤승종</summary>
    public static string FixHudButtons()
    {
        Require(!EditorApplication.isPlaying && SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "자기 Level01 단독 clean 필요");
        var buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None); Require(buttons.Length == 3, "버튼3개");
        foreach (var button in buttons) { var label = button.GetComponentInChildren<TMP_Text>(); StyleButton(button, label); Require(label.rectTransform.sizeDelta.x == 240 && !label.raycastTarget && button.onClick.GetPersistentEventCount() == 0, "대비/라벨/리스너 확인"); }
        Require(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), "자기 Level01 저장"); return "buttons=3 darkBackground/whiteText centered240x44 raycast0 persistent0";
    }
    /// <summary>[기능]: 공유 Composition/어셈블리 영향의 Semari EditMode만 실행하고 원본 NUnit XML을 보존한다. [작성자]: 윤승종</summary>
    public static string RunRelatedTests(string onlyTest = null)
    {
        Require(!EditorApplication.isPlaying && !EditorApplication.isCompiling, "정지/컴파일 완료 필요");
        var api = ScriptableObject.CreateInstance<UnityEditor.TestTools.TestRunner.Api.TestRunnerApi>();
        api.RegisterCallbacks(new TestReceipt(api));
        return api.Execute(new UnityEditor.TestTools.TestRunner.Api.ExecutionSettings(new UnityEditor.TestTools.TestRunner.Api.Filter
        { testMode = UnityEditor.TestTools.TestRunner.Api.TestMode.EditMode, assemblyNames = new[] { "Semari.Tests.EditMode" }, testNames = onlyTest == null ? null : new[] { onlyTest } }));
    }
    /// <summary>[기능]: TestRunner의 실제 원본 결과만 XML에 기록하고 콜백을 해제한다. [작성자]: 윤승종</summary>
    private sealed class TestReceipt : UnityEditor.TestTools.TestRunner.Api.ICallbacks
    {
        private readonly UnityEditor.TestTools.TestRunner.Api.TestRunnerApi m_api;
        /// <summary>[기능]: 실행 중 TestRunner 수명을 보유한다. [작성자]: 윤승종</summary>
        public TestReceipt(UnityEditor.TestTools.TestRunner.Api.TestRunnerApi api) { m_api = api; }
        /// <summary>[기능]: 시작 결과를 변경하지 않는다. [작성자]: 윤승종</summary>
        public void RunStarted(UnityEditor.TestTools.TestRunner.Api.ITestAdaptor test) { }
        /// <summary>[기능]: 개별 시작 결과를 변경하지 않는다. [작성자]: 윤승종</summary>
        public void TestStarted(UnityEditor.TestTools.TestRunner.Api.ITestAdaptor test) { }
        /// <summary>[기능]: 개별 실제 결과를 변경하지 않는다. [작성자]: 윤승종</summary>
        public void TestFinished(UnityEditor.TestTools.TestRunner.Api.ITestResultAdaptor result) { }
        /// <summary>[기능]: 실제 NUnit 결과를 저장하고 해당 TestRunner만 정리한다. [작성자]: 윤승종</summary>
        public void RunFinished(UnityEditor.TestTools.TestRunner.Api.ITestResultAdaptor result)
        {
            UnityEditor.TestTools.TestRunner.Api.TestRunnerApi.SaveResultToFile(result, "/tmp/semari-n6-task_0f8865bde303/related-final.xml");
            m_api.UnregisterCallbacks(this); Object.DestroyImmediate(m_api);
        }
    }
    /// <summary>[기능]: 실제 저장된 첫 퍼즐 형상의 상자→턱 탑승 점프·통로 역할 차단을 기본 물리로 검증한다. 전체 실접속 플레이테스트는 아니다. [작성자]: 윤승종</summary>
    public static string PuzzleGeometrySmoke()
    {
        Require(!EditorApplication.isPlaying && SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "저장된 자기 씬 단독 필요");
        var original = Physics.simulationMode; var objects = new List<GameObject>();
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            var catGo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_Cat.prefab")); objects.Add(catGo);
            var hamGo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_Hamster.prefab")); objects.Add(hamGo);
            var cat = catGo.GetComponent<AnimalMotor>(); var ham = hamGo.GetComponent<AnimalMotor>();
            catGo.transform.position = new Vector3(0, 1.33f, 7.6f); hamGo.transform.position = new Vector3(.5f, 1.33f, 7.6f);
            Require(cat.Entity.Initialize(101, true) && cat.Initialize(2, 1, Animal.Cat) && ham.Entity.Initialize(102, true) && ham.Initialize(3, 2, Animal.Hamster), "실제 프리팹 초기화");
            Internal(cat, "SetPlaying", true); Internal(ham, "SetPlaying", true); cat.Entity.SetSimulation(true); ham.Entity.SetSimulation(true);
            var box = GameObject.Find("LargeBox").GetComponent<NetEntity>(); box.Initialize(1, true); box.Body.position = new Vector3(0, .65f, 7.25f);
            Physics.SyncTransforms(); for (int i = 0; i < 10; i++) { Physics.Simulate(.02f); }
            var mount = cat.GetComponent<RiderMount>(); Require(mount.TryBoard(ham), "상자 위 실제 탑승");
            float peak = cat.Entity.Body.position.y;
            for (int i = 0; i < 100; i++)
            {
                float move = (i > 0 && cat.Entity.Body.position.y > 2.68f && cat.Entity.Body.position.z < 8.8f) ? 1 : 0;
                cat.Apply(new ProcessedInputStep((uint)(i + 1), 0, move, 0, 0, i == 0, false, false)); Physics.Simulate(.02f); mount.Follow(); peak = Mathf.Max(peak, cat.Entity.Body.position.y);
            }
            Require(cat.Entity.Body.position.y > 2.6f && cat.Entity.Body.position.z > 8.5f, "실제 상자→2.65m 턱 탑승 점프 실패 peak=" + peak + " position=" + cat.Entity.Body.position);
            Require(mount.TryDismount(ham) && ham.Entity.Body.position.y > 2.6f, "턱 위 안전 하차");
            cat.Entity.Body.position = new Vector3(0, 2.68f, 9.8f); ham.Entity.Body.position = new Vector3(0, 2.68f, 10.4f); Physics.SyncTransforms();
            for (int i = 0; i < 45; i++)
            { cat.Apply(new ProcessedInputStep((uint)(200+i), 0, 1, 0, 0, false, false, false)); ham.Apply(new ProcessedInputStep((uint)(200+i), 0, 1, 0, 0, false, false, false)); Physics.Simulate(.02f); }
            Require(cat.Entity.Body.position.z < 10.2f && ham.Entity.Body.position.z > 12.1f, "실제 좁은 통로 역할 차단");
            var key = Object.FindFirstObjectByType<KeyItem>(); Internal(key, "SetAuthority", true); Require(!key.TryPickUp(cat) && key.TryPickUp(ham), "깊은 열쇠의 외부 Cat 차단/Hamster 도달");
            return "actual Level01 geometry: mounted Cat box1.30→ledge2.65 peak=" + peak.ToString("F3") + ";dismountOnLedge=1;catZ=" + cat.Entity.Body.position.z.ToString("F3") + ";hamZ=" + ham.Entity.Body.position.z.ToString("F3") + ";deepKey=Hamster";
        }
        finally { foreach (var go in objects) { if (go != null) { Object.DestroyImmediate(go); } } Physics.simulationMode = original; EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); }
    }
    /// <summary>[기능]: 로비 원본을 preview로만 읽어 2줄 슬롯 텍스트의 실제 폰트 높이를 검사한다. 저장하지 않는다. [작성자]: 윤승종</summary>
    public static string InspectLobbyLayout()
    {
        var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Semari_Lobby.unity");
        try
        {
            var view = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Semari.Presentation.Lobby.LobbyView>(true)).Single();
            var slots = new SerializedObject(view).FindProperty("m_slotTexts"); Require(slots != null && slots.arraySize == 3, "로비 슬롯 3");
            var result = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                var text = (TMP_Text)slots.GetArrayElementAtIndex(i).objectReferenceValue;
                Vector2 preferred = text.GetPreferredValues("강아지 · 준비 완료\n연결됨 (직접)");
                result.Add(i + ":font=" + text.fontSize + ":rect=" + text.rectTransform.rect.size + ":twoLine=" + preferred + ":overflow=" + text.overflowMode);
            }
            return string.Join(";", result);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
    /// <summary>[기능]: 실패를 성공으로 숨기지 않는다. [작성자]: 윤승종</summary>
    private static void Require(bool condition, string reason) { if (!condition) { throw new InvalidOperationException("[BuildSemariLevel01Scene] " + reason); } }
    /// <summary>[기능]: 레벨 HUD 패치 대상을 저장 없이 확인한다. [작성자]: 윤승종</summary>
    public static string PatchLevelUi261105DryRun()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.isDirty || (open.path == ScenePath && open.isLoaded))
                {
                    throw new InvalidOperationException("열린 씬이 있어 점검을 중단합니다.");
                }
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    LevelHudView view = root.GetComponentInChildren<LevelHudView>(true);
                    if (view == null)
                    {
                        continue;
                    }

                    var fields = new SerializedObject(view);
                    TMP_Text objective = fields.FindProperty("m_objectiveText").objectReferenceValue as TMP_Text;
                    if (objective == null || objective.font == null)
                    {
                        throw new InvalidOperationException("HUD 폰트가 없습니다.");
                    }

                    return "레벨 대상 및 폰트 확인; 저장 없음";
                }

                throw new InvalidOperationException("HUD가 없습니다.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

    /// <summary>[기능]: 기존 레벨 HUD의 임시 시점 및 이모지 UI만 연결한다. [작성자]: 윤승종</summary>
    public static string PatchLevelUi261105()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.isDirty || (open.path == ScenePath && open.isLoaded))
                {
                    throw new InvalidOperationException("열린 씬을 보존하기 위해 레벨 HUD 패치를 중단합니다.");
                }
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                LevelHudView view = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    LevelHudView[] views = root.GetComponentsInChildren<LevelHudView>(true);
                    if (views.Length == 0)
                    {
                        continue;
                    }

                    if (view != null || views.Length != 1)
                    {
                        throw new InvalidOperationException("HUD 뷰가 여러 개입니다.");
                    }

                    view = views[0];
                }

                if (view == null)
                {
                    throw new InvalidOperationException("HUD 뷰가 없습니다.");
                }

                var fields = new SerializedObject(view);
                TMP_Text animal = fields.FindProperty("m_myAnimalText").objectReferenceValue as TMP_Text;
                TMP_Text objective = fields.FindProperty("m_objectiveText").objectReferenceValue as TMP_Text;
                if (animal == null || objective == null || objective.font == null)
                {
                    throw new InvalidOperationException("기존 HUD 또는 폰트 참조가 없습니다.");
                }

                Transform canvas = view.transform;
                animal.transform.SetParent(canvas, false);
                Transform old = canvas.Find("LevelUi261105");
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                GameObject group = new GameObject("LevelUi261105", typeof(RectTransform));
                group.transform.SetParent(canvas, false);
                RectTransform groupRect = group.GetComponent<RectTransform>();
                groupRect.anchorMin = Vector2.zero;
                groupRect.anchorMax = Vector2.one;
                groupRect.offsetMin = groupRect.offsetMax = Vector2.zero;
                GameObject portrait = new GameObject("내 동물 초상", typeof(RectTransform), typeof(Image));
                portrait.transform.SetParent(group.transform, false);
                var portraitRect = portrait.GetComponent<RectTransform>();
                portraitRect.anchorMin = portraitRect.anchorMax = portraitRect.pivot = new Vector2(0, 0);
                portraitRect.anchoredPosition = new Vector2(30, 30);
                portraitRect.sizeDelta = new Vector2(300, 120);
                portrait.GetComponent<Image>().color = new Color(.2f, .3f, .4f, .95f);
                portrait.GetComponent<Image>().raycastTarget = false;
                animal.transform.SetParent(portrait.transform, false);
                animal.rectTransform.anchorMin = Vector2.zero;
                animal.rectTransform.anchorMax = Vector2.one;
                animal.rectTransform.offsetMin = animal.rectTransform.offsetMax = Vector2.zero;
                animal.alignment = TextAlignmentOptions.Center;
                objective.rectTransform.anchorMin = objective.rectTransform.anchorMax = objective.rectTransform.pivot = new Vector2(.5f, 1);
                objective.rectTransform.anchoredPosition = new Vector2(0, -25);
                objective.rectTransform.sizeDelta = new Vector2(1000, 100);
                objective.alignment = TextAlignmentOptions.Center;
                Button first = UiButton261105(group.transform, "1인칭", new Vector2(1420, -30), objective.font);
                Button third = UiButton261105(group.transform, "3인칭", new Vector2(1650, -30), objective.font);
                string[] names =
                {
                    "따봉",
                    "엑스",
                    "위쪽",
                    "물음표"
                };
                Button[] emojis = new Button[4];
                for (int i = 0; i < 4; i++)
                {
                    emojis[i] = UiButton261105(group.transform, names[i], new Vector2(500 + i * 220, -920), objective.font);
                }

                TMP_Text emojiText = Text(group.transform, "이모지 알림", new Vector2(580, -820), "");
                emojiText.font = objective.font;
                emojiText.raycastTarget = false;
                SetHudRef261105(fields, "m_firstPersonPortrait", portrait);
                SetHudRef261105(fields, "m_emojiText", emojiText);
                SerializedProperty array = fields.FindProperty("m_emojiButtons");
                if (array == null)
                {
                    throw new InvalidOperationException("이모지 배열이 없습니다.");
                }

                array.arraySize = emojis.Length;
                for (int i = 0; i < emojis.Length; i++)
                {
                    array.GetArrayElementAtIndex(i).objectReferenceValue = emojis[i];
                }

                SetHudRef261105(fields, "m_firstPersonButton", first);
                SetHudRef261105(fields, "m_thirdPersonButton", third);
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene))
                {
                    throw new InvalidOperationException("레벨 씬 저장 실패");
                }

                return "레벨 HUD 저장 완료";
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static void SetHudRef261105(SerializedObject fields, string name, Object value)
        {
            SerializedProperty property = fields.FindProperty(name);
            if (property == null)
            {
                throw new InvalidOperationException("HUD 필드 누락: " + name);
            }

            property.objectReferenceValue = value;
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static Button UiButton261105(Transform parent, string title, Vector2 position, TMP_FontAsset font)
        {
            Button button = Button(parent, "UI_" + title, position, title);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            label.font = font;
            label.raycastTarget = false;
            button.GetComponent<Image>().color = new Color(.8f, .85f, .9f, 1);
            return button;
        }

}
