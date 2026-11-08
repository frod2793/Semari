using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using Semari.Presentation.Title;
using Semari.Presentation.Lobby;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>[기능]: 현행 타이틀 진입 문제의 씬·버튼·입력 연결을 조사한다. [작성자]: 윤승종</summary>
public static class PatchSemariTitleEntry
{
    private const string m_output = "Temp/semari-title-entry-20261108/";
    private const string m_title = "Assets/_Game/Scenes/TitleScene.unity";

    /// <summary>[기능]: 현재 타이틀의 막힌 스플래시와 플레이 진입 연결만 씬 API로 수정한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || EditorApplication.isCompiling || scene.path != m_title || scene.isDirty || SceneManager.sceneCount != 1)
        {
            throw new InvalidOperationException("단독 clean TitleScene의 편집 모드에서만 적용합니다.");
        }

        if (!EditorBuildSettings.scenes.Any(s => s.enabled && s.path == "Assets/_Game/Semari/Scenes/Semari_Lobby.unity"))
        {
            throw new InvalidOperationException("현행 로비 씬 등록이 없습니다. BuildSettings는 변경하지 않습니다.");
        }

        GameObject ui = scene.GetRootGameObjects().Single(g => g.name == "[GameUI]");
        Transform panel = ui.transform.Find("Title_panel");
        Transform splash = ui.transform.Find("SplashPanel");
        Button button = panel.Find("Btn_Group/Play_Btn").GetComponent<Button>();
        SemariTitleEntry[] entries = ui.GetComponentsInChildren<SemariTitleEntry>(true);
        if (entries.Length > 1 || button == null || splash == null)
        {
            throw new InvalidOperationException("기존 타이틀 계층 또는 진입 컴포넌트 수가 예상과 다릅니다.");
        }

        if (entries.Length == 1)
        {
            Validate();
            return "기존 타이틀 패치 계약 일치, 재저장/중복 연결 없음";
        }

        if (button.onClick.GetPersistentEventCount() != 0 || GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(splash.gameObject) != 1)
        {
            throw new InvalidOperationException("조사 이후 타이틀 연결 또는 스플래시가 바뀌었습니다.");
        }

        SemariTitleEntry entry = panel.gameObject.AddComponent<SemariTitleEntry>();
        entry.Configure(button);
        UnityEventTools.AddPersistentListener(button.onClick, entry.func_OnPlayClicked);
        splash.gameObject.SetActive(false);
        EditorUtility.SetDirty(button);
        EditorUtility.SetDirty(entry);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, m_title))
        {
            throw new InvalidOperationException("승인된 TitleScene 저장에 실패했습니다.");
        }

        return Validate();
    }

    /// <summary>[기능]: 한 개의 영구 진입 연결과 비활성 스플래시 및 정상 목적지 등록을 확인한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != m_title)
        {
            throw new InvalidOperationException("TitleScene 계약 검사입니다.");
        }

        GameObject ui = scene.GetRootGameObjects().Single(g => g.name == "[GameUI]");
        SemariTitleEntry[] entries = ui.GetComponentsInChildren<SemariTitleEntry>(true);
        Button button = ui.transform.Find("Title_panel/Btn_Group/Play_Btn").GetComponent<Button>();
        Transform splash = ui.transform.Find("SplashPanel");
        bool valid = entries.Length == 1 && !splash.gameObject.activeSelf && button.onClick.GetPersistentEventCount() == 1 && button.onClick.GetPersistentTarget(0) == entries[0] && button.onClick.GetPersistentMethodName(0) == "func_OnPlayClicked";
        if (valid)
        {
            var fields = new SerializedObject(entries[0]);
            valid = fields.FindProperty("m_playButton").objectReferenceValue == button;
        }

        if (!valid)
        {
            throw new InvalidOperationException("타이틀 진입 연결 계약 불일치");
        }

        string result = JsonConvert.SerializeObject(new { valid, entryCount = entries.Length, persistentListeners = button.onClick.GetPersistentEventCount(), splashActive = splash.gameObject.activeSelf, destination = "Semari_Lobby", scene.isDirty });
        File.WriteAllText(m_output + "validate.json", result);
        return result;
    }

    /// <summary>[기능]: 현재 씬과 실제 uGUI 버튼의 persistent/runtime 리스너 및 입력 상태를 기록한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject[] roots = scene.GetRootGameObjects();
        var objects = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
        var buttons = objects.SelectMany(g => g.GetComponents<Button>()).Select(b => new { path = PathOf(b.transform), b.interactable, active = b.isActiveAndEnabled, persistent = b.onClick.GetPersistentEventCount(), totalListeners = ListenerCount(b.onClick), label = b.GetComponentInChildren<TMPro.TMP_Text>(true) != null ? b.GetComponentInChildren<TMPro.TMP_Text>(true).text : null, center = RectTransformUtility.WorldToScreenPoint(null, b.transform.position).ToString("F2") }).ToArray();
        var systems = objects.SelectMany(g => g.GetComponents<EventSystem>()).Select(e => new { path = PathOf(e.transform), e.enabled, currentModule = e.currentInputModule != null ? e.currentInputModule.GetType().FullName : null, modules = e.GetComponents<BaseInputModule>().Select(m => new { type = m.GetType().FullName, m.enabled }).ToArray(), inputActions = e.GetComponent<InputSystemUIInputModule>() != null && e.GetComponent<InputSystemUIInputModule>().actionsAsset != null }).ToArray();
        var report = new { playing = Application.isPlaying, scene = scene.path, dirty = scene.isDirty, width = Screen.width, height = Screen.height, roots = roots.Select(r => r.name).ToArray(), buttons, systems, groups = objects.SelectMany(g => g.GetComponents<CanvasGroup>()).Select(g => new { path = PathOf(g.transform), active = g.gameObject.activeInHierarchy, g.alpha, g.blocksRaycasts, g.interactable }).ToArray(), missing = objects.Where(g => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g) > 0).Select(g => new { path = PathOf(g.transform), count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g) }).ToArray(), components = objects.Select(g => new { path = PathOf(g.transform), types = g.GetComponents<Component>().Select(c => c != null ? c.GetType().FullName : "MISSING").ToArray() }).ToArray() };
        string text = JsonConvert.SerializeObject(report, Formatting.Indented);
        Directory.CreateDirectory(m_output);
        File.WriteAllText(m_output + (Application.isPlaying ? "runtime-inspect.json" : "edit-inspect.json"), text);
        return text;
    }

    /// <summary>[기능]: 사용자 버튼의 실제 PointerClick 경로를 레이캐스트 대상 확인 후 실행한다. [작성자]: 윤승종</summary>
    public static string ClickPlay()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "TitleScene")
        {
            throw new InvalidOperationException("TitleScene PlayMode에서만 버튼을 검증합니다.");
        }

        Button[] buttons = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)).Where(b => b.name == "Play_Btn" && b.isActiveAndEnabled).ToArray();
        if (buttons.Length != 1 || EventSystem.current == null)
        {
            throw new InvalidOperationException("타이틀 버튼 또는 EventSystem 수가 예상과 다릅니다.");
        }

        Button button = buttons[0];
        Canvas.ForceUpdateCanvases();
        var canvas = button.GetComponentInParent<Canvas>();
        Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 center = RectTransformUtility.WorldToScreenPoint(camera, button.transform.position);
        var pointer = new PointerEventData(EventSystem.current) { position = center, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        bool reachable = hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button;
        File.WriteAllText(m_output + "click-raycast.json", JsonConvert.SerializeObject(new { center = center.ToString("F2"), reachable, hits = hits.Select(h => PathOf(h.gameObject.transform)).ToArray() }, Formatting.Indented));
        if (!reachable || !button.IsInteractable())
        {
            throw new InvalidOperationException("현재 UI 레이캐스트에서 플레이 버튼에 도달하지 못했습니다.");
        }

        int listeners = ListenerCount(button.onClick);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
        return JsonConvert.SerializeObject(new { reachable, listeners, clicked = PathOf(button.transform), sceneImmediatelyAfter = SceneManager.GetActiveScene().name, hit = hits[0].gameObject.name });
    }

    /// <summary>[기능]: 누락된 옛 스플래시만 런타임 임시로 숨겨 그 아래 버튼의 별도 미연결을 재현한다. [작성자]: 윤승종</summary>
    public static string HideStuckSplashForDiagnosis()
    {
        if (!Application.isPlaying || SceneManager.GetActiveScene().name != "TitleScene")
        {
            throw new InvalidOperationException("타이틀 런타임 진단 전용입니다.");
        }

        Transform splash = SceneManager.GetActiveScene().GetRootGameObjects().Single(g => g.name == "[GameUI]").transform.Find("SplashPanel");
        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(splash.gameObject) != 1)
        {
            throw new InvalidOperationException("관측한 스플래시 누락 상태가 다릅니다.");
        }

        splash.gameObject.SetActive(false);
        return "임시 PlayMode instance의 SplashPanel만 숨겼으며 씬 저장은 하지 않았습니다.";
    }

    /// <summary>[기능]: 실제 로비 도달·View 주입·정상 인원 대기 상태만 읽어 기록한다. [작성자]: 윤승종</summary>
    public static string InspectLobby()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!Application.isPlaying || scene.name != "Semari_Lobby")
        {
            throw new InvalidOperationException("실제 Semari_Lobby PlayMode 도달이 필요합니다.");
        }

        LobbyView view = UnityEngine.Object.FindObjectsByType<LobbyView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
        var model = (LobbyViewModel)typeof(LobbyView).GetField("m_viewModel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
        if (model == null)
        {
            throw new InvalidOperationException("로비 ViewModel 주입이 없습니다.");
        }

        var snapshot = model.Snapshot;
        var slots = new[] { snapshot.Slot0, snapshot.Slot1, snapshot.Slot2 };
        var report = new { scene = scene.path, playing = Application.isPlaying, modelInjected = true, model.IsOffline, stage = snapshot.Stage.ToString(), occupied = slots.Count(s => s.PlayerId > 0), slots = slots.Select(s => new { s.PlayerId, animal = s.Animal.ToString(), s.IsReady }).ToArray(), texts = view.GetComponentsInChildren<TMPro.TMP_Text>(true).Where(t => t.isActiveAndEnabled).Select(t => t.text).ToArray(), levelLoaded = SceneManager.GetSceneByName("Semari_Level01").isLoaded };
        string text = JsonConvert.SerializeObject(report, Formatting.Indented);
        File.WriteAllText(m_output + "lobby-runtime.json", text);
        return text;
    }

    /// <summary>[기능]: 직렬화 이벤트와 런타임 AddListener를 합친 실제 호출 목록 수를 읽는다. [작성자]: 윤승종</summary>
    private static int ListenerCount(UnityEventBase value)
    {
        MethodInfo prepare = typeof(UnityEventBase).GetMethod("PrepareInvoke", BindingFlags.Instance | BindingFlags.NonPublic);
        return ((ICollection)prepare.Invoke(value, null)).Count;
    }

    /// <summary>[기능]: 사용자 오브젝트의 계층 경로를 읽는다. [작성자]: 윤승종</summary>
    private static string PathOf(Transform value)
    {
        string path = value.name;
        while (value.parent != null)
        {
            value = value.parent;
            path = value.name + "/" + path;
        }

        return path;
    }
}
