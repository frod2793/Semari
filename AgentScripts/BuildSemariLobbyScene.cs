using System.IO;
using Semari.Composition;
using Semari.Presentation.LevelEntry;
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
/// [기능]: Semari 로비 씬·레벨 진입 씬·Root 프리팹을 생성하고 VContainerSettings 및 EditorBuildSettings를 연결한다.
///         열린 씬은 보존한다(새 씬을 additive로 만들어 저장·닫은 뒤 원래 활성 씬으로 복귀). 옛 자산은 건드리지 않는다.
///         실행: unity command script run --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run
/// [작성자]: 윤승종
/// [수정 날짜]: 2026-10-29
/// [마지막 수정 작성자]: 윤승종
/// [수정 내용]: 3인 슬롯·동물·준비·시작 패널 UI 추가, Semari_LevelEntry 씬 생성, EditorBuildSettings 2개 씬 끝 추가
/// </summary>
public static class BuildSemariLobbyScene
{
    #region 상수 (Constants)
    private const string PrefabFolder = "Assets/_Game/Semari/Prefabs";
    private const string SceneFolder = "Assets/_Game/Semari/Scenes";
    private const string PrefabPath = PrefabFolder + "/SemariRootLifetimeScope.prefab";
    private const string ScenePath = SceneFolder + "/Semari_Lobby.unity";
    private const string LevelEntryScenePath = SceneFolder + "/Semari_LevelEntry.unity";
    private const string SettingsPath = "Assets/_Game/Data/VContainerSettings.asset";
    private const string DefaultRoomCode = "SEMARI";
    #endregion

    /// <summary>
    /// [기능]: 진입점. 순서: 열린 씬 dirty 사전검사 → Root 프리팹 → VContainerSettings 연결 → 로비 씬 저장 → 진입 씬 저장 → BuildSettings 추가.
    ///         전역 SaveAssets는 쓰지 않아 무관한 더러운 자산을 저장하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public static string Run()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene openScene = SceneManager.GetSceneAt(i);
            if (openScene.isDirty)
            {
                Debug.LogError($"[BuildSemariLobbyScene] 변경사항이 저장되지 않은 씬({openScene.name}, path={openScene.path})이 열려 있어 보존을 위해 작업을 중단합니다.");
                return "failed: dirty scene open";
            }
        }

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
            return "failed: lobby scene";
        }
        if (!CreateLevelEntryScene())
        {
            return "failed: level entry scene";
        }
        if (!UpdateEditorBuildSettings())
        {
            return "failed: build settings";
        }

        Debug.Log("[BuildSemariLobbyScene] 로비 씬·레벨 진입 씬·Root 프리팹 및 BuildSettings 설정 완료");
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
    /// [기능]: VContainerSettings.RootLifetimeScope를 새 프리팹으로 교체하고 그 자산만 저장한다.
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
    /// [기능]: 로비 씬 — Camera, EventSystem, Lobby 스코프 아래 Canvas·LobbyView·RoomPanel(슬롯 3·동물 3·준비·Start).
    /// [작성자]: 윤승종
    /// </summary>
    private static bool CreateLobbyScene()
    {
        if (!EnsurePathNotOpen(ScenePath))
        {
            return false;
        }

        Scene previousActive = SceneManager.GetActiveScene();
        bool canUseAdditive = HasOnlySavedScenes();
        if (!canUseAdditive && HasDirtyUntitledScene())
        {
            Debug.LogError("[BuildSemariLobbyScene] 저장되지 않은 Untitled 씬이 열려 있어 보존을 위해 중단합니다.");
            return false;
        }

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

        TMP_InputField input = CreateInput(canvasObject.transform, new Vector2(0, 140));
        Button create = CreateButton(canvasObject.transform, "방 만들기", new Vector2(-160, 60));
        Button join = CreateButton(canvasObject.transform, "참가", new Vector2(0, 60));
        Button leave = CreateButton(canvasObject.transform, "나가기", new Vector2(160, 60));
        TMP_Text status = CreateText(canvasObject.transform, "Offline", new Vector2(0, -10), 26);

        // 방 패널
        GameObject roomPanel = new GameObject("RoomPanel", typeof(RectTransform));
        roomPanel.transform.SetParent(canvasObject.transform, false);
        RectTransform panelRect = roomPanel.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.sizeDelta = Vector2.zero;

        TMP_Text[] slotTexts = new TMP_Text[3];
        slotTexts[0] = CreateText(roomPanel.transform, "빈 자리", new Vector2(-400, -100), 22);
        slotTexts[1] = CreateText(roomPanel.transform, "빈 자리", new Vector2(0, -100), 22);
        slotTexts[2] = CreateText(roomPanel.transform, "빈 자리", new Vector2(400, -100), 22);

        Button[] animalButtons = new Button[3];
        animalButtons[0] = CreateButton(roomPanel.transform, "강아지", new Vector2(-160, -180));
        animalButtons[1] = CreateButton(roomPanel.transform, "고양이", new Vector2(0, -180));
        animalButtons[2] = CreateButton(roomPanel.transform, "햄스터", new Vector2(160, -180));

        Button readyButton = CreateButton(roomPanel.transform, "준비", new Vector2(-100, -260));
        TMP_Text readyLabel = readyButton.GetComponentInChildren<TMP_Text>();
        Button startButton = CreateButton(roomPanel.transform, "Start", new Vector2(100, -260));
        startButton.gameObject.SetActive(false);

        SerializedObject serializedView = new SerializedObject(view);
        serializedView.FindProperty("m_roomCodeInput").objectReferenceValue = input;
        serializedView.FindProperty("m_createButton").objectReferenceValue = create;
        serializedView.FindProperty("m_joinButton").objectReferenceValue = join;
        serializedView.FindProperty("m_leaveButton").objectReferenceValue = leave;
        serializedView.FindProperty("m_statusText").objectReferenceValue = status;

        serializedView.FindProperty("m_roomPanel").objectReferenceValue = roomPanel;

        SerializedProperty slotTextsProp = serializedView.FindProperty("m_slotTexts");
        slotTextsProp.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            slotTextsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotTexts[i];
        }

        SerializedProperty animalButtonsProp = serializedView.FindProperty("m_animalButtons");
        animalButtonsProp.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            animalButtonsProp.GetArrayElementAtIndex(i).objectReferenceValue = animalButtons[i];
        }

        serializedView.FindProperty("m_readyButton").objectReferenceValue = readyButton;
        serializedView.FindProperty("m_readyLabel").objectReferenceValue = readyLabel;
        serializedView.FindProperty("m_startButton").objectReferenceValue = startButton;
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
    /// [기능]: 레벨 진입 씬 — Camera, EventSystem, Scope 아래 Canvas·LevelEntryView(슬롯 3·상태·나가기).
    /// [작성자]: 윤승종
    /// </summary>
    private static bool CreateLevelEntryScene()
    {
        if (!EnsurePathNotOpen(LevelEntryScenePath))
        {
            return false;
        }

        Scene previousActive = SceneManager.GetActiveScene();
        bool canUseAdditive = HasOnlySavedScenes();
        if (!canUseAdditive && HasDirtyUntitledScene())
        {
            Debug.LogError("[BuildSemariLobbyScene] 저장되지 않은 Untitled 씬이 열려 있어 보존을 위해 중단합니다.");
            return false;
        }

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

        GameObject scopeObject = new GameObject("SemariLevelEntryLifetimeScope");
        scopeObject.AddComponent<SemariLevelEntryLifetimeScope>();

        GameObject canvasObject = new GameObject("LevelEntryCanvas");
        canvasObject.transform.SetParent(scopeObject.transform, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasObject.AddComponent<GraphicRaycaster>();
        LevelEntryView view = canvasObject.AddComponent<LevelEntryView>();

        TMP_Text statusText = CreateText(canvasObject.transform, "레벨 진입 — 게임플레이 미구현", new Vector2(0, 120), 28);
        TMP_Text[] slotTexts = new TMP_Text[3];
        slotTexts[0] = CreateText(canvasObject.transform, "슬롯 0: 빈 자리", new Vector2(0, 40), 24);
        slotTexts[1] = CreateText(canvasObject.transform, "슬롯 1: 빈 자리", new Vector2(0, -20), 24);
        slotTexts[2] = CreateText(canvasObject.transform, "슬롯 2: 빈 자리", new Vector2(0, -80), 24);
        Button leaveButton = CreateButton(canvasObject.transform, "나가기", new Vector2(0, -160));

        SerializedObject serializedView = new SerializedObject(view);
        serializedView.FindProperty("m_statusText").objectReferenceValue = statusText;
        SerializedProperty slotTextsProp = serializedView.FindProperty("m_slotTexts");
        slotTextsProp.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            slotTextsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotTexts[i];
        }
        serializedView.FindProperty("m_leaveButton").objectReferenceValue = leaveButton;
        serializedView.ApplyModifiedPropertiesWithoutUndo();

        bool isSaved = EditorSceneManager.SaveScene(scene, LevelEntryScenePath);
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
            Debug.LogError($"[BuildSemariLobbyScene] 씬 저장에 실패했습니다: {LevelEntryScenePath}");
        }
        return isSaved;
    }

    /// <summary>
    /// [기능]: EditorBuildSettings.scenes 끝에 Semari_Lobby와 Semari_LevelEntry를 추가한다 (승인 D1). 멱등.
    /// [작성자]: 윤승종
    /// </summary>
    private static bool UpdateEditorBuildSettings()
    {
        EditorBuildSettingsScene[] existingScenes = EditorBuildSettings.scenes;
        bool hasLobby = false;
        bool hasLevelEntry = false;
        foreach (EditorBuildSettingsScene s in existingScenes)
        {
            if (s.path == ScenePath)
            {
                hasLobby = true;
            }
            if (s.path == LevelEntryScenePath)
            {
                hasLevelEntry = true;
            }
        }

        if (hasLobby && hasLevelEntry)
        {
            return true;
        }

        int addCount = (hasLobby ? 0 : 1) + (hasLevelEntry ? 0 : 1);
        EditorBuildSettingsScene[] newScenes = new EditorBuildSettingsScene[existingScenes.Length + addCount];
        for (int i = 0; i < existingScenes.Length; i++)
        {
            newScenes[i] = existingScenes[i];
        }

        int insertIndex = existingScenes.Length;
        if (!hasLobby)
        {
            newScenes[insertIndex++] = new EditorBuildSettingsScene(ScenePath, true);
        }
        if (!hasLevelEntry)
        {
            newScenes[insertIndex++] = new EditorBuildSettingsScene(LevelEntryScenePath, true);
        }

        EditorBuildSettings.scenes = newScenes;

        EditorBuildSettings settingsAsset = AssetDatabase.LoadAssetAtPath<EditorBuildSettings>("ProjectSettings/EditorBuildSettings.asset");
        if (settingsAsset != null)
        {
            EditorUtility.SetDirty(settingsAsset);
            AssetDatabase.SaveAssetIfDirty(settingsAsset);
        }

        Debug.Log($"[BuildSemariLobbyScene] EditorBuildSettings에 Semari 씬 {addCount}개 추가 및 저장 완료.");
        return true;
    }

    /// <summary>
    /// [기능]: 대상 씬 경로가 이미 열려있을 경우 안전하게 닫거나 교체한다. 변경사항이 있으면 실패 처리한다.
    /// [작성자]: 윤승종
    /// </summary>
    private static bool EnsurePathNotOpen(string targetPath)
    {
        Scene openTarget = SceneManager.GetSceneByPath(targetPath);
        if (openTarget.IsValid() && openTarget.isLoaded)
        {
            if (openTarget.isDirty)
            {
                Debug.LogError($"[BuildSemariLobbyScene] 대상 씬({targetPath})이 더러운 상태로 열려 있어 닫지 않고 실패 처리합니다.");
                return false;
            }
            if (SceneManager.sceneCount == 1)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            else
            {
                EditorSceneManager.CloseScene(openTarget, true);
            }
        }
        return true;
    }

    /// <summary>
    /// [기능]: 열려 있는 모든 씬이 저장된 경로를 가지고 있는지(Untitled가 아닌지) 검사한다.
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
    /// [기능]: 경로가 없는 Untitled 씬 중 변경사항(dirty)이 있는 씬이 존재하는지 확인한다.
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
    /// [기능]: Canvas 아래에 TextMeshProUGUI 오브젝트를 생성하고 위치 및 폰트 크기를 설정한다.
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
    /// [기능]: Canvas 아래에 Button 및 자식 텍스트 오브젝트를 생성하고 위치 및 레이블을 설정한다.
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
    /// [기능]: Canvas 아래에 TMP_InputField 오브젝트를 생성하고 방 코드 입력을 위한 뷰포트와 텍스트를 구성한다.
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
