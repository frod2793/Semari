using System.IO;
using Semari.Composition;
using Semari.Presentation.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer.Unity;

/// <summary>
/// [기능]: Semari 1단계 로비 씬·Root 프리팹을 생성하고 VContainerSettings를 새 Root 프리팹으로 연결한다.
///         열린 씬은 보존한다(새 씬을 additive로 만들어 저장·닫은 뒤 원래 활성 씬으로 복귀). 옛 자산은 건드리지 않는다.
///         실행: unity command script run --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run
/// [작성자]: 윤승종
/// </summary>
public static class BuildSemariLobbyScene
{
    private const string PrefabFolder = "Assets/_Game/Semari/Prefabs";
    private const string SceneFolder = "Assets/_Game/Semari/Scenes";
    private const string PrefabPath = PrefabFolder + "/SemariRootLifetimeScope.prefab";
    private const string ScenePath = SceneFolder + "/Semari_Lobby.unity";
    private const string SettingsPath = "Assets/_Game/Data/VContainerSettings.asset";
    private const string DefaultRoomCode = "SEMARI";

    /// <summary>
    /// [기능]: 진입점. 순서: Root 프리팹 → VContainerSettings 연결 → 로비 씬 저장. 전역 SaveAssets는 쓰지 않아 무관한 더러운 자산을 저장하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public static string Run()
    {
        Directory.CreateDirectory(PrefabFolder);
        Directory.CreateDirectory(SceneFolder);
        AssetDatabase.Refresh();

        GameObject rootPrefab = CreateRootPrefab();
        if (rootPrefab == null)
        {
            Debug.LogError("[BuildSemariLobbyScene] Root 프리팹 저장에 실패했습니다.");
            return "failed: prefab";
        }
        if (!LinkVContainerSettings(rootPrefab))
        {
            return "failed: settings";
        }
        if (!CreateLobbyScene())
        {
            return "failed: scene";
        }
        Debug.Log("[BuildSemariLobbyScene] 로비 씬·Root 프리팹 생성 완료");
        return "ok";
    }

    /// <summary>
    /// [기능]: SemariRootLifetimeScope 컴포넌트만 가진 Root 프리팹을 생성(또는 같은 GUID로 덮어쓰기)한다.
    /// [작성자]: 윤승종
    /// </summary>
    private static GameObject CreateRootPrefab()
    {
        GameObject temp = new GameObject("SemariRootLifetimeScope");
        temp.AddComponent<SemariRootLifetimeScope>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
        Object.DestroyImmediate(temp);
        return prefab;
    }

    /// <summary>
    /// [기능]: VContainerSettings.RootLifetimeScope를 새 프리팹으로 교체하고 그 자산만 저장한다 (승인 A4).
    /// [작성자]: 윤승종
    /// </summary>
    private static bool LinkVContainerSettings(GameObject rootPrefab)
    {
        VContainerSettings settings = AssetDatabase.LoadAssetAtPath<VContainerSettings>(SettingsPath);
        if (settings == null)
        {
            Debug.LogError("[BuildSemariLobbyScene] VContainerSettings.asset을 찾지 못했습니다.");
            return false;
        }
        settings.RootLifetimeScope = rootPrefab.GetComponent<LifetimeScope>();
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
        return true;
    }

    /// <summary>
    /// [기능]: 로비 씬 — Camera, EventSystem(InputSystem 모듈), Lobby 스코프 아래 Canvas·LobbyView. 열린 씬을 보존한 채 저장한다.
    /// [작성자]: 윤승종
    /// </summary>
    private static bool CreateLobbyScene()
    {
        Scene previousActive = SceneManager.GetActiveScene();
        bool canUseAdditive = HasOnlySavedScenes();
        if (!canUseAdditive && HasDirtyUntitledScene())
        {
            Debug.LogError("[BuildSemariLobbyScene] 저장되지 않은 Untitled 씬이 열려 있어 보존을 위해 중단합니다. 씬을 저장한 뒤 다시 실행하세요.");
            return false;
        }

        // 저장된 씬만 열려 있으면 additive로 만들어 보존하고, 깨끗한 Untitled 씬뿐이면(배치 기본 상태) 잃을 것이 없으므로 Single로 만든다.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, canUseAdditive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);

        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.12f, 0.12f, 0.14f);

        GameObject eventSystem = new GameObject("EventSystem");
        eventSystem.AddComponent<EventSystem>();
        eventSystem.AddComponent<InputSystemUIInputModule>();

        GameObject scopeObject = new GameObject("SemariLobbyLifetimeScope");
        scopeObject.AddComponent<SemariLobbyLifetimeScope>();

        GameObject canvasObject = new GameObject("LobbyCanvas");
        canvasObject.transform.SetParent(scopeObject.transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObject.AddComponent<GraphicRaycaster>();
        LobbyView view = canvasObject.AddComponent<LobbyView>();

        TMP_InputField input = CreateInput(canvasObject.transform, new Vector2(0, 120));
        Button create = CreateButton(canvasObject.transform, "방 만들기", new Vector2(-160, 40));
        Button join = CreateButton(canvasObject.transform, "참가", new Vector2(0, 40));
        Button leave = CreateButton(canvasObject.transform, "나가기", new Vector2(160, 40));
        TMP_Text status = CreateText(canvasObject.transform, "Offline", new Vector2(0, -60), 28);

        SerializedObject serializedView = new SerializedObject(view);
        serializedView.FindProperty("m_roomCodeInput").objectReferenceValue = input;
        serializedView.FindProperty("m_createButton").objectReferenceValue = create;
        serializedView.FindProperty("m_joinButton").objectReferenceValue = join;
        serializedView.FindProperty("m_leaveButton").objectReferenceValue = leave;
        serializedView.FindProperty("m_statusText").objectReferenceValue = status;
        serializedView.ApplyModifiedPropertiesWithoutUndo();

        bool isSaved = EditorSceneManager.SaveScene(scene, ScenePath);
        if (canUseAdditive)
        {
            if (previousActive.IsValid() && previousActive.isLoaded)
            {
                SceneManager.SetActiveScene(previousActive);
            }
            EditorSceneManager.CloseScene(scene, true);
        }
        if (!isSaved)
        {
            Debug.LogError($"[BuildSemariLobbyScene] 씬 저장에 실패했습니다: {ScenePath}");
        }
        return isSaved;
    }

    /// <summary>
    /// [기능]: 열린 씬이 모두 경로가 있는(저장된) 씬인지 확인한다. Untitled 씬이 있으면 additive 새 씬을 만들 수 없다.
    /// [작성자]: 윤승종
    /// </summary>
    private static bool HasOnlySavedScenes()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// [기능]: 변경 사항이 있는 Untitled 씬이 열려 있는지 확인한다.
    /// [작성자]: 윤승종
    /// </summary>
    private static bool HasDirtyUntitledScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene openScene = SceneManager.GetSceneAt(i);
            if (string.IsNullOrEmpty(openScene.path) && openScene.isDirty)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// [기능]: TMP 텍스트 생성 헬퍼. 기본 폰트는 TMP Settings의 정적 한글 폰트를 사용한다.
    /// [작성자]: 윤승종
    /// </summary>
    private static TMP_Text CreateText(Transform parent, string text, Vector2 anchoredPosition, float fontSize)
    {
        GameObject go = new GameObject("Text_" + (text.Length > 0 ? text : "Value"));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        RectTransform rect = tmp.rectTransform;
        rect.sizeDelta = new Vector2(600, 50);
        rect.anchoredPosition = anchoredPosition;
        return tmp;
    }

    /// <summary>
    /// [기능]: 버튼 생성 헬퍼 (Image + Button + 라벨).
    /// [작성자]: 윤승종
    /// </summary>
    private static Button CreateButton(Transform parent, string label, Vector2 anchoredPosition)
    {
        GameObject go = new GameObject("Button_" + label);
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = new Color(0.85f, 0.85f, 0.85f);
        Button button = go.AddComponent<Button>();
        button.targetGraphic = image;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(140, 44);
        rect.anchoredPosition = anchoredPosition;
        TMP_Text text = CreateText(go.transform, label, Vector2.zero, 22);
        text.color = Color.black;
        text.rectTransform.sizeDelta = rect.sizeDelta;
        return button;
    }

    /// <summary>
    /// [기능]: 방 코드 입력 필드 생성 헬퍼 (최대 6자, 기본 SEMARI — 승인 A8). 텍스트는 RectMask2D 뷰포트 안에 둔다.
    /// [작성자]: 윤승종
    /// </summary>
    private static TMP_InputField CreateInput(Transform parent, Vector2 anchoredPosition)
    {
        GameObject go = new GameObject("Input_RoomCode");
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.color = Color.white;
        TMP_InputField field = go.AddComponent<TMP_InputField>();
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(300, 44);
        rect.anchoredPosition = anchoredPosition;

        GameObject viewport = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(go.transform, false);
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = new Vector2(10, 4);
        viewportRect.offsetMax = new Vector2(-10, -4);

        TMP_Text text = CreateText(viewport.transform, string.Empty, Vector2.zero, 22);
        text.color = Color.black;
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.sizeDelta = Vector2.zero;

        field.textViewport = viewportRect;
        field.textComponent = text;
        field.targetGraphic = image;
        field.characterLimit = 6;
        field.text = DefaultRoomCode;
        return field;
    }
}
