using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Semari.Presentation.Lobby;
using Semari.Presentation.Level;
/// <summary>[기능]: 스테이지 선택과 로딩 및 HUD를 배치한다. [작성자]: 윤승종</summary>
public static class PatchSemariStageHud261105Layout
{
    private const string Lobby = "Assets/_Game/Semari/Scenes/Semari_Lobby.unity";
    private const string Level = "Assets/_Game/Semari/Scenes/Semari_Level01.unity";
    private const string Root = "Assets/_Game/Semari/Prefabs/SemariRootLifetimeScope.prefab";
    /// <summary>[기능]: 기존 스테이지 선택 패널을 화면 왼쪽에 배치한다. [작성자]: 윤승종</summary>
    public static string Stage()
    {
        Scene scene = Open(Lobby);
        try
        {
            StageSelectionView view = Find<StageSelectionView>(scene);
            var fields = new SerializedObject(view);
            ScrollRect scroll = (ScrollRect)fields.FindProperty("m_scroll").objectReferenceValue;
            Button row = (Button)fields.FindProperty("m_rowTemplate").objectReferenceValue;
            RectTransform panel = (RectTransform)view.transform;
            panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one; panel.offsetMin = panel.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(.12f,.17f,.25f,1);
            TMP_Text title = panel.Find("텍스트").GetComponent<TMP_Text>();
            Place(title.rectTransform,new Vector2(.5f,.5f),new Vector2(-550,420),new Vector2(700,70));
            title.alignment = TextAlignmentOptions.Left; title.text = "스테이지 선택";
            Place(scroll.viewport,new Vector2(.5f,.5f),new Vector2(-480,0),new Vector2(850,680));
            VerticalLayoutGroup layout = scroll.content.GetComponent<VerticalLayoutGroup>();
            layout.childControlWidth = true;
            layout.childForceExpandWidth = true;
            LayoutElement element = row.GetComponent<LayoutElement>(); element.preferredHeight = 110;
            TMP_Text[] labels = row.GetComponentsInChildren<TMP_Text>(true);
            RectTransform label = labels[0].rectTransform;
            label.anchorMin = new Vector2(0,0); label.anchorMax = new Vector2(1,1);
            label.offsetMin = new Vector2(50,6); label.offsetMax = new Vector2(-180,-6);
            labels[0].alignment = TextAlignmentOptions.Left;
            if (labels.Length > 1) labels[1].gameObject.SetActive(false);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("스테이지 저장 실패");
            return "기존 스테이지 패널 저장";
        }
        finally { EditorSceneManager.CloseScene(scene,true); }
    }
    /// <summary>[기능]: 기존 로딩 객체를 하단 중앙에 배치한다. [작성자]: 윤승종</summary>
    public static string Loading()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(Root);
        try
        {
            Transform panel = root.transform.Find("LoadingOverlay261105/로딩 패널");
            if (panel == null) throw new InvalidOperationException("로딩 패널 누락");
            Image background = panel.GetComponent<Image>();
            Color backgroundColor = background.color; backgroundColor.a = 1; background.color = backgroundColor;
            TMP_Text[] labels = panel.GetComponentsInChildren<TMP_Text>(true);
            if (labels.Length < 2) throw new InvalidOperationException("로딩 텍스트 누락");
            Place(labels[0].rectTransform,new Vector2(.5f,.5f),new Vector2(0,-345),new Vector2(700,80));
            labels[0].text = "Loading...";
            Place((RectTransform)panel.Find("빈 진행 막대"),new Vector2(.5f,.5f),new Vector2(0,-420),new Vector2(900,45));
            Place(labels[1].rectTransform,new Vector2(.5f,.5f),new Vector2(0,-485),new Vector2(700,60));
            if (PrefabUtility.SaveAsPrefabAsset(root,Root) == null) throw new InvalidOperationException("로딩 저장 실패");
            return "기존 로딩 객체 저장";
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
    /// <summary>[기능]: 기존 HUD 참조를 유지하며 상단 힌트와 하단 슬롯을 배치한다. [작성자]: 윤승종</summary>
    public static string Hud()
    {
        Scene scene = Open(Level);
        try
        {
            LevelHudView view = Find<LevelHudView>(scene); var fields = new SerializedObject(view);
            TMP_Text objective = (TMP_Text)fields.FindProperty("m_objectiveText").objectReferenceValue;
            Transform canvas = view.transform;
            Transform existing = canvas.Find("힌트 백판");
            GameObject panel = existing != null ? existing.gameObject : new GameObject("힌트 백판",typeof(RectTransform),typeof(Image));
            if (existing == null) { panel.transform.SetParent(canvas,false); panel.transform.SetSiblingIndex(objective.transform.GetSiblingIndex()); }
            Image bg = panel.GetComponent<Image>(); bg.color = new Color(.35f,.29f,.24f,.94f); bg.raycastTarget = false;
            Place((RectTransform)panel.transform,new Vector2(.5f,1),new Vector2(0,-95),new Vector2(980,130));
            objective.transform.SetParent(panel.transform,false); Place(objective.rectTransform,new Vector2(.5f,.5f),Vector2.zero,new Vector2(950,120));
            objective.alignment = TextAlignmentOptions.Center; objective.enableAutoSizing = true; objective.fontSizeMin = 14; objective.fontSizeMax = 30;
            string[] status = {"m_keyStatusText","m_doorStatusText","m_exitCountText","m_retryCountText","m_statusText"};
            for (int i=0;i<status.Length;i++)
            {
                TMP_Text text = (TMP_Text)fields.FindProperty(status[i]).objectReferenceValue;
                Place(text.rectTransform,new Vector2(0,1),new Vector2(30,-155-i*42),new Vector2(350,38));
                text.alignment = TextAlignmentOptions.Left; text.enableAutoSizing = true; text.fontSizeMin = 14; text.fontSizeMax = 24;
            }
            GameObject portrait = (GameObject)fields.FindProperty("m_firstPersonPortrait").objectReferenceValue;
            Place((RectTransform)portrait.transform,new Vector2(0,0),new Vector2(160,90),new Vector2(300,120));
            string[] camera = {"m_firstPersonButton","m_thirdPersonButton"};
            for (int i=0;i<2;i++)
            {
                Button button = (Button)fields.FindProperty(camera[i]).objectReferenceValue;
                Place((RectTransform)button.transform,new Vector2(1,1),new Vector2(-220+i*145,-45),new Vector2(130,50));
                FitButtonLabel(button);
            }
            SerializedProperty emojis = fields.FindProperty("m_emojiButtons");
            for (int i=0;i<4;i++)
            {
                Button button = (Button)emojis.GetArrayElementAtIndex(i).objectReferenceValue;
                Place((RectTransform)button.transform,new Vector2(.5f,0),new Vector2(-195+i*130,70),new Vector2(110,100));
                FitButtonLabel(button);
                if (i == 2)
                {
                    ArrowPart(button.transform, "화살 몸통", Vector2.zero, new Vector2(8, 40), 0);
                    ArrowPart(button.transform, "화살 왼쪽", new Vector2(-8, 16), new Vector2(8, 28), -45);
                    ArrowPart(button.transform, "화살 오른쪽", new Vector2(8, 16), new Vector2(8, 28), 45);
                }
            }
            TMP_Text notice = (TMP_Text)fields.FindProperty("m_emojiText").objectReferenceValue;
            Place(notice.rectTransform,new Vector2(.5f,0),new Vector2(0,165),new Vector2(700,45)); notice.alignment = TextAlignmentOptions.Center;
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("HUD 저장 실패");
            return "기존 HUD 객체 저장";
        }
        finally { EditorSceneManager.CloseScene(scene,true); }
    }
    /// <summary>[기능]: 세 화면의 기존 직렬화 참조를 확인한다. [작성자]: 윤승종</summary>
    public static string CheckReferences()
    {
        Scene lobby = Open(Lobby);
        try
        {
            var fields = new SerializedObject(Find<StageSelectionView>(lobby));
            RequireReferences(fields, new[] { "m_scroll", "m_rowTemplate" });
        }
        finally { EditorSceneManager.CloseScene(lobby, true); }
        Scene level = Open(Level);
        try
        {
            var fields = new SerializedObject(Find<LevelHudView>(level));
            RequireReferences(fields, new[] { "m_objectiveText", "m_myAnimalText", "m_keyStatusText", "m_doorStatusText", "m_exitCountText", "m_retryCountText", "m_statusText", "m_connectionOverlayText", "m_abortedReasonText", "m_clearedPanel", "m_abortedPanel", "m_restartButton", "m_returnToRoomButton", "m_leaveButton", "m_firstPersonPortrait", "m_emojiText", "m_firstPersonButton", "m_thirdPersonButton" });
            SerializedProperty emojis = fields.FindProperty("m_emojiButtons");
            if (emojis == null || emojis.arraySize != 4) throw new InvalidOperationException("이모지 배열 누락");
            for (int i = 0; i < 4; i++) if (emojis.GetArrayElementAtIndex(i).objectReferenceValue == null) throw new InvalidOperationException("이모지 참조 누락");
        }
        finally { EditorSceneManager.CloseScene(level, true); }
        GameObject root = PrefabUtility.LoadPrefabContents(Root);
        try
        {
            LoadingOverlayView view = root.GetComponentInChildren<LoadingOverlayView>(true);
            if (view == null) throw new InvalidOperationException("로딩 뷰 누락");
            RequireReferences(new SerializedObject(view), new[] { "m_panel", "m_progress", "m_readyText" });
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return "스테이지 2, HUD 18 및 이모지 4, 로딩 3 참조 유효";
    }
    /// <summary>[기능]: 지정된 직렬화 참조가 비어 있지 않은지 확인한다. [작성자]: 윤승종</summary>
    private static void RequireReferences(SerializedObject fields, string[] names)
    {
        foreach (string name in names)
        {
            SerializedProperty property = fields.FindProperty(name);
            if (property == null || property.objectReferenceValue == null) throw new InvalidOperationException("참조 누락: " + name);
        }
    }
    /// <summary>[기능]: 버튼 내부 텍스트를 사각형에 맞춘다. [작성자]: 윤승종</summary>
    private static void FitButtonLabel(Button button)
    {
        TMP_Text label = button.GetComponentInChildren<TMP_Text>();
        Place(label.rectTransform,new Vector2(.5f,.5f),Vector2.zero,((RectTransform)button.transform).sizeDelta-new Vector2(8,8));
        label.alignment = TextAlignmentOptions.Center; label.enableAutoSizing = true; label.fontSizeMin=14; label.fontSizeMax=28;
        label.color = Color.black;
    }
    /// <summary>[기능]: 위쪽 화살표의 도형을 생성하거나 재사용한다. [작성자]: 윤승종</summary>
    private static void ArrowPart(Transform parent, string name, Vector2 position, Vector2 size, float angle)
    {
        Transform child = parent.Find(name);
        GameObject go = child != null ? child.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
        if (child == null) go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        Place(rect, new Vector2(.5f, .5f), position, size);
        rect.localRotation = Quaternion.Euler(0, 0, angle);
        Image image = go.GetComponent<Image>(); image.color = new Color(.1f, .18f, .22f, 1); image.raycastTarget = false;
    }
    /// <summary>[기능]: 기존 씬을 보존하며 대상 씬을 연다. [작성자]: 윤승종</summary>
    private static Scene Open(string path)
    {
        for(int i=0;i<SceneManager.sceneCount;i++) { Scene s=SceneManager.GetSceneAt(i); if(s.isDirty || s.path==path) throw new InvalidOperationException("열린 씬 보존 조건 실패"); }
        return EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
    }
    /// <summary>[기능]: 대상 씬에서 단일 뷰를 찾는다. [작성자]: 윤승종</summary>
    private static T Find<T>(Scene scene) where T : Component
    {
        T found = null;
        foreach(GameObject root in scene.GetRootGameObjects()) foreach(T item in root.GetComponentsInChildren<T>(true)) { if(found != null) throw new InvalidOperationException("중복 뷰"); found=item; }
        if(found == null) throw new InvalidOperationException("뷰 누락"); return found;
    }
    /// <summary>[기능]: 지정 앵커 기준 위치와 크기를 설정한다. [작성자]: 윤승종</summary>
    private static void Place(RectTransform rect,Vector2 anchor,Vector2 position,Vector2 size)
    {
        if(rect == null) throw new InvalidOperationException("사각형 누락"); rect.anchorMin=rect.anchorMax=rect.pivot=anchor; rect.anchoredPosition=position; rect.sizeDelta=size;
    }
}
