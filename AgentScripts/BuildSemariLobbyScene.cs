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
    /// <summary>[기능]: 저장하지 않고 로비 패치의 대상과 폰트를 확인한다. [작성자]: 윤승종</summary>
    public static string PatchLobbyUi261105DryRun()
        {
            return PatchLobbyUi261105Internal(true);
        }

    /// <summary>[기능]: 기존 로비 씬에 임시 UI 계층만 연결한다. [작성자]: 윤승종</summary>
    public static string PatchLobbyUi261105()
        {
            return PatchLobbyUi261105Internal(false);
        }

    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static string PatchLobbyUi261105Internal(bool dryRun)
        {
            Scene existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded)
            {
                throw new System.InvalidOperationException("대상 로비가 이미 열려 있어 보존을 위해 중단합니다.");
            }

            if (HasDirtyUntitledScene())
            {
                throw new System.InvalidOperationException("저장되지 않은 변경 씬이 있어 보존을 위해 중단합니다.");
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                LobbyView view = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    LobbyView[] views = root.GetComponentsInChildren<LobbyView>(true);
                    if (views.Length > 0)
                    {
                        if (view != null || views.Length != 1)
                        {
                            throw new System.InvalidOperationException("로비 뷰가 여러 개입니다.");
                        }

                        view = views[0];
                    }
                }

                if (view == null)
                {
                    throw new System.InvalidOperationException("로비 뷰가 없습니다.");
                }

                var fields = new SerializedObject(view);
                var status = fields.FindProperty("m_statusText").objectReferenceValue as TMP_Text;
                if (status == null || status.font == null)
                {
                    throw new System.InvalidOperationException("기존 한글 폰트 참조가 없습니다.");
                }

                if (dryRun)
                {
                    return "로비 대상 및 폰트 확인; 저장 없음";
                }

                Transform parent = view.transform;
                GameObject room = fields.FindProperty("m_roomPanel").objectReferenceValue as GameObject;
                SerializedProperty slotFields = fields.FindProperty("m_slotTexts");
                if (room == null || slotFields == null || slotFields.arraySize != 3)
                {
                    throw new System.InvalidOperationException("기존 카드 참조가 없습니다.");
                }

                TMP_Text[] slotLabels = new TMP_Text[3];
                for (int i = 0; i < 3; i++)
                {
                    slotLabels[i] = slotFields.GetArrayElementAtIndex(i).objectReferenceValue as TMP_Text;
                    if (slotLabels[i] == null)
                    {
                        throw new System.InvalidOperationException("기존 카드 텍스트가 없습니다.");
                    }

                    slotLabels[i].transform.SetParent(room.transform, false);
                }

                Transform old = parent.Find("SemariUi261105");
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                GameObject group = UiPanel(parent, "SemariUi261105", Vector2.zero, new Vector2(1800, 1000), new Color(0, 0, 0, 0));
                group.GetComponent<Image>().raycastTarget = false;
                RectTransform groupRect = group.GetComponent<RectTransform>();
                groupRect.anchorMin = Vector2.zero;
                groupRect.anchorMax = Vector2.one;
                groupRect.offsetMin = groupRect.offsetMax = Vector2.zero;
                status.rectTransform.anchorMin = status.rectTransform.anchorMax = status.rectTransform.pivot = new Vector2(0, 0);
                status.rectTransform.anchoredPosition = new Vector2(30, 30);
                status.rectTransform.sizeDelta = new Vector2(780, 65);
                status.alignment = TextAlignmentOptions.Left;
                Transform ui = group.transform;
                TMP_FontAsset font = status.font;
                UiText(ui, "세마리", new Vector2(0, 210), new Vector2(600, 90), font, 44);
                Color[] cardColors =
                {
                    new Color(.44f, .32f, .22f, .95f),
                    new Color(.22f, .3f, .45f, .95f),
                    new Color(.4f, .25f, .35f, .95f)
                };
                for (int i = 0; i < 3; i++)
                {
                    GameObject card = UiPanel(ui, "플레이어 카드 " + (i + 1), new Vector2(-400 + i * 400, -100), new Vector2(370, 150), cardColors[i]);
                    card.GetComponent<Image>().raycastTarget = false;
                    slotLabels[i].transform.SetParent(card.transform, false);
                    RectTransform labelRect = slotLabels[i].rectTransform;
                    labelRect.anchorMin = Vector2.zero;
                    labelRect.anchorMax = Vector2.one;
                    labelRect.offsetMin = new Vector2(10, 8);
                    labelRect.offsetMax = new Vector2(-10, -8);
                    slotLabels[i].alignment = TextAlignmentOptions.Center;
                    slotLabels[i].enableWordWrapping = true;
                }

                TMP_InputField nickname = UiInput(ui, "닉네임", new Vector2(-400, 315), new Vector2(300, 54), font);
                Button edit = UiButton(ui, "닉네임 저장", new Vector2(-170, 315), new Vector2(150, 54), font);
                Button[] swaps = new Button[3];
                for (int i = 0; i < 3; i++)
                {
                    swaps[i] = UiButton(ui, "역할 교환", new Vector2(-400 + i * 400, -180), new Vector2(150, 55), font);
                }

                Button invite = UiButton(ui, "초대하기", new Vector2(-690, 420), new Vector2(165, 55), font);
                Button codeCopy = UiButton(ui, "방 코드 복사", new Vector2(-490, 420), new Vector2(190, 55), font);
                TMP_InputField share = UiInput(ui, "초대 정보", new Vector2(0, 420), new Vector2(740, 66), font);
                share.characterLimit = 0;
                share.readOnly = true;
                share.lineType = TMP_InputField.LineType.MultiLineNewline;
                Button other = UiButton(ui, "다른 방", new Vector2(560, 420), new Vector2(160, 55), font);
                Button help = UiButton(ui, "도움말", new Vector2(740, 420), new Vector2(150, 55), font);
                Button settings = UiButton(ui, "설정", new Vector2(740, 350), new Vector2(150, 55), font);
                GameObject swapPanel = UiPanel(ui, "교환 요청", new Vector2(-470, -330), new Vector2(600, 220), new Color(.15f, .2f, .3f, .98f));
                TMP_Text swapText = UiText(swapPanel.transform, "요청 문구", new Vector2(0, 55), new Vector2(560, 95), font, 26);
                Button accept = UiButton(swapPanel.transform, "네", new Vector2(-100, -60), new Vector2(150, 55), font);
                Button decline = UiButton(swapPanel.transform, "싫어요", new Vector2(100, -60), new Vector2(150, 55), font);
                swapPanel.SetActive(false);
                GameObject otherPanel = UiModal(ui, "다른 방 선택");
                TMP_InputField otherCode = UiInput(otherPanel.transform, "방 코드", new Vector2(0, 80), new Vector2(400, 55), font);
                Button otherJoin = UiButton(otherPanel.transform, "참가", new Vector2(-200, -40), new Vector2(160, 55), font);
                Button otherCreate = UiButton(otherPanel.transform, "새 방", new Vector2(0, -40), new Vector2(160, 55), font);
                Button otherClose = UiButton(otherPanel.transform, "닫기", new Vector2(200, -40), new Vector2(160, 55), font);
                otherPanel.SetActive(false);
                GameObject helpPanel = UiModal(ui, "도움말");
                TMP_Text helpText = UiText(helpPanel.transform, "조작 안내", new Vector2(0, 45), new Vector2(780, 250), font, 28);
                Button helpClose = UiButton(helpPanel.transform, "닫기", new Vector2(0, -150), new Vector2(160, 55), font);
                helpPanel.SetActive(false);
                GameObject settingsPanel = UiModal(ui, "설정");
                Button first = UiButton(settingsPanel.transform, "1인칭", new Vector2(-170, 30), new Vector2(160, 55), font);
                Button third = UiButton(settingsPanel.transform, "3인칭", new Vector2(20, 30), new Vector2(160, 55), font);
                Button settingsClose = UiButton(settingsPanel.transform, "닫기", new Vector2(0, -80), new Vector2(160, 55), font);
                settingsPanel.SetActive(false);
                GameObject selection = UiPanel(ui, "스테이지 선택", Vector2.zero, new Vector2(1150, 750), new Color(.12f, .17f, .25f, .98f));
                UiText(selection.transform, "스테이지를 선택하세요", new Vector2(0, 320), new Vector2(1000, 60), font, 34);
                GameObject viewport = UiPanel(selection.transform, "Viewport", new Vector2(0, -15), new Vector2(1050, 600), new Color(.2f, .24f, .32f, 1));
                viewport.AddComponent<RectMask2D>();
                GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
                content.transform.SetParent(viewport.transform, false);
                RectTransform contentRect = content.GetComponent<RectTransform>();
                contentRect.anchorMin = new Vector2(0, 1);
                contentRect.anchorMax = new Vector2(1, 1);
                contentRect.pivot = new Vector2(.5f, 1);
                contentRect.sizeDelta = Vector2.zero;
                var layout = content.GetComponent<VerticalLayoutGroup>();
                layout.spacing = 8;
                layout.childControlHeight = true;
                layout.childForceExpandHeight = false;
                content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                Button row = UiButton(content.transform, "스테이지", Vector2.zero, new Vector2(1000, 72), font);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 72;
                TMP_Text titleLabel = row.GetComponentInChildren<TMP_Text>();
                titleLabel.alignment = TextAlignmentOptions.Left;
                titleLabel.rectTransform.anchorMin = new Vector2(0, 0);
                titleLabel.rectTransform.anchorMax = new Vector2(.48f, 1);
                titleLabel.rectTransform.offsetMin = new Vector2(24, 4);
                titleLabel.rectTransform.offsetMax = new Vector2(0, -4);
                TMP_Text voteLabel = UiText(row.transform, "", Vector2.zero, Vector2.zero, font, 22);
                voteLabel.color = Color.black;
                voteLabel.alignment = TextAlignmentOptions.Right;
                voteLabel.rectTransform.anchorMin = new Vector2(.48f, 0);
                voteLabel.rectTransform.anchorMax = Vector2.one;
                voteLabel.rectTransform.offsetMin = new Vector2(0, 4);
                voteLabel.rectTransform.offsetMax = new Vector2(0, -4);
                row.gameObject.SetActive(false);
                ScrollRect scroll = selection.AddComponent<ScrollRect>();
                scroll.viewport = viewport.GetComponent<RectTransform>();
                scroll.content = contentRect;
                scroll.horizontal = false;
                selection.transform.SetSiblingIndex(swapPanel.transform.GetSiblingIndex());
                StageSelectionView selectionView = selection.AddComponent<StageSelectionView>();
                var selectionFields = new SerializedObject(selectionView);
                SetRef(selectionFields, "m_scroll", scroll);
                SetRef(selectionFields, "m_rowTemplate", row);
                selectionFields.ApplyModifiedPropertiesWithoutUndo();
                selection.SetActive(false);
                SetRef(fields, "m_nicknameInput", nickname);
                SetRef(fields, "m_nicknameButton", edit);
                SetArray(fields, "m_swapButtons", swaps);
                SetRef(fields, "m_swapPanel", swapPanel);
                SetRef(fields, "m_swapText", swapText);
                SetRef(fields, "m_swapAcceptButton", accept);
                SetRef(fields, "m_swapDeclineButton", decline);
                SetRef(fields, "m_inviteButton", invite);
                SetRef(fields, "m_copyCodeButton", codeCopy);
                SetRef(fields, "m_inviteText", share);
                SetRef(fields, "m_otherRoomButton", other);
                SetRef(fields, "m_otherRoomPanel", otherPanel);
                SetRef(fields, "m_otherRoomCodeInput", otherCode);
                SetRef(fields, "m_otherRoomJoinButton", otherJoin);
                SetRef(fields, "m_otherRoomCreateButton", otherCreate);
                SetRef(fields, "m_otherRoomCloseButton", otherClose);
                SetRef(fields, "m_helpButton", help);
                SetRef(fields, "m_helpPanel", helpPanel);
                SetRef(fields, "m_helpText", helpText);
                SetRef(fields, "m_helpCloseButton", helpClose);
                SetRef(fields, "m_settingsButton", settings);
                SetRef(fields, "m_settingsPanel", settingsPanel);
                SetRef(fields, "m_settingsCloseButton", settingsClose);
                SetRef(fields, "m_firstPersonButton", first);
                SetRef(fields, "m_thirdPersonButton", third);
                SetRef(fields, "m_selectionPanel", selection);
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene))
                {
                    throw new System.InvalidOperationException("로비 씬 저장 실패");
                }

                return "로비 UI 저장 완료";
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

    /// <summary>[기능]: Root 프리팹에 상시 구독자와 별도 로딩 패널을 연결한다. [작성자]: 윤승종</summary>
    public static string PatchRootLoadingOverlay261105()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform old = root.transform.Find("LoadingOverlay261105");
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                GameObject host = new GameObject("LoadingOverlay261105", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(LoadingOverlayView));
                host.transform.SetParent(root.transform, false);
                host.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                host.GetComponent<Canvas>().sortingOrder = 1000;
                var scaler = host.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath("87290193e0c734ce284e5475615078b6"));
                if (font == null)
                {
                    throw new System.InvalidOperationException("기존 한글 폰트를 찾지 못했습니다.");
                }

                GameObject panel = UiPanel(host.transform, "로딩 패널", Vector2.zero, new Vector2(1920, 1080), new Color(.08f, .11f, .17f, .98f));
                RectTransform panelRect = panel.GetComponent<RectTransform>();
                panelRect.anchorMin = Vector2.zero;
                panelRect.anchorMax = Vector2.one;
                panelRect.offsetMin = panelRect.offsetMax = Vector2.zero;
                UiText(panel.transform, "로딩 중", new Vector2(0, 120), new Vector2(700, 80), font, 44);
                GameObject track = UiPanel(panel.transform, "빈 진행 막대", Vector2.zero, new Vector2(900, 45), new Color(.3f, .32f, .35f, 1));
                GameObject bar = UiPanel(track.transform, "진행 막대", Vector2.zero, Vector2.zero, new Color(.8f, .7f, .25f));
                RectTransform fillRect = bar.GetComponent<RectTransform>();
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
                Image fill = bar.GetComponent<Image>();
                Sprite fillSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                if (fillSprite == null)
                {
                    throw new System.InvalidOperationException("Unity 기본 UI 스프라이트를 찾지 못했습니다.");
                }

                fill.sprite = fillSprite;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                TMP_Text ready = UiText(panel.transform, "플레이어 준비 0/3", new Vector2(0, -100), new Vector2(700, 60), font, 30);
                var fields = new SerializedObject(host.GetComponent<LoadingOverlayView>());
                SetRef(fields, "m_panel", panel);
                SetRef(fields, "m_progress", fill);
                SetRef(fields, "m_readyText", ready);
                fields.ApplyModifiedPropertiesWithoutUndo();
                panel.SetActive(false);
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                {
                    throw new System.InvalidOperationException("Root 프리팹 저장 실패");
                }

                return "Root 로딩 UI 저장 완료";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static void SetRef(SerializedObject target, string name, Object value)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null)
            {
                throw new System.InvalidOperationException("직렬화 필드 누락: " + name);
            }

            property.objectReferenceValue = value;
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static void SetArray(SerializedObject target, string name, Button[] values)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null)
            {
                throw new System.InvalidOperationException("직렬화 배열 누락: " + name);
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static GameObject UiModal(Transform parent, string name)
        {
            GameObject modal = UiPanel(parent, name, Vector2.zero, Vector2.zero, new Color(.08f, .1f, .15f, .96f));
            RectTransform rect = modal.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return modal;
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static GameObject UiPanel(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return go;
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static TMP_Text UiText(Transform parent, string text, Vector2 pos, Vector2 size, TMP_FontAsset font, float fontSize)
        {
            GameObject go = new GameObject("텍스트", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TMP_Text label = go.GetComponent<TMP_Text>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            RectTransform rect = label.rectTransform;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            return label;
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static Button UiButton(Transform parent, string label, Vector2 pos, Vector2 size, TMP_FontAsset font)
        {
            GameObject go = UiPanel(parent, "버튼_" + label, pos, size, new Color(.8f, .85f, .9f, 1));
            Button button = go.AddComponent<Button>();
            TMP_Text text = UiText(go.transform, label, Vector2.zero, size - new Vector2(10, 4), font, 24);
            text.color = Color.black;
            return button;
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static TMP_InputField UiInput(Transform parent, string name, Vector2 pos, Vector2 size, TMP_FontAsset font)
        {
            TMP_InputField field = CreateInput(parent, pos);
            field.name = name;
            field.text = string.Empty;
            field.characterLimit = 0;
            field.textComponent.font = font;
            field.GetComponent<RectTransform>().sizeDelta = size;
            return field;
        }

}
