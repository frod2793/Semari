using System;
using System.IO;
using Semari.Presentation.Lobby;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>[기능]: 기존 UI 참조와 동작을 보존하며 1113 제공 리소스를 적용한다. [작성자]: 윤승종</summary>
public static class ApplySemariUi1113
{
    private const string Art = "Assets/_Game/Art_2D/UI_1113/";
    private const string LobbyPath = "Assets/_Game/Scenes/Lobby.unity";
    private const string RootPath = "Assets/_Game/Prefabs/SemariRootLifetimeScope.prefab";
    private static readonly Color Ink = new Color(.31f, .28f, .28f);

    /// <summary>[기능]: 원본 PNG의 Sprite 가져오기 설정만 Unity API로 저장한다. [작성자]: 윤승종</summary>
    public static string Import()
    {
        Identity();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        int count = 0;
        foreach (string path in Directory.GetFiles(Art, "*.png"))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            count++;
        }
        if (count != 40) throw new InvalidOperationException("원본 리소스 40개 필요");
        return "Sprite 40개 설정 완료";
    }

    /// <summary>[기능]: 기존 Lobby 씬과 Root 로딩 프리팹의 UI만 저장한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        Identity();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty || open.path == LobbyPath) throw new InvalidOperationException("열린 씬 보존 조건 실패");
        }
        Scene scene = EditorSceneManager.OpenScene(LobbyPath, OpenSceneMode.Additive);
        try
        {
            LobbyView view = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                LobbyView candidate = root.GetComponentInChildren<LobbyView>(true);
                if (candidate == null) continue;
                if (view != null) throw new InvalidOperationException("중복 LobbyView");
                view = candidate;
            }
            if (view == null) throw new InvalidOperationException("LobbyView 누락");
            Lobby(view);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Lobby 저장 실패");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
        Loading();
        return "1113 Lobby/Stage/Swap 및 Root Loading UI 저장 완료";
    }

    /// <summary>[기능]: 기존 버튼과 카드에 제공된 아트와 위치를 연결한다. [작성자]: 윤승종</summary>
    private static void Lobby(LobbyView view)
    {
        var fields = new SerializedObject(view);
        Transform ui = view.transform.Find("SemariUi261105");
        if (ui == null) throw new InvalidOperationException("기존 로비 UI 누락");
        Image background = ui.GetComponent<Image>();
        background.color = Color.white;
        background.raycastTarget = false;
        CanvasScaler scaler = view.GetComponentInParent<Canvas>().GetComponent<CanvasScaler>();
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        TMP_Text reference = Ref<TMP_Text>(fields, "m_readyLabel");
        TMP_FontAsset font = reference.font;
        reference.gameObject.SetActive(false);
        Image logo = Picture(ui, "Logo1113", "logo");
        Top(logo.rectTransform, 70, 80, 658, 191);
        TMP_Text title = ui.Find("텍스트").GetComponent<TMP_Text>();
        title.text = "셋이서, 함께 탈출!";
        Top(title.rectTransform, 85, 285, 650, 70);
        TextStyle(title, 48, Ink);
        title.alignment = TextAlignmentOptions.Left;

        Image[] portraits = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            Transform card = ui.Find("플레이어 카드 " + (i + 1));
            Top((RectTransform)card, 70 + i * 322, 444, 283, 309);
            Skin(card.GetComponent<Image>(), Sprite("profile_" + AnimalName(i)));
            portraits[i] = Picture(card, "Role1113", "stage_vote_" + AnimalName(i));
            Center(portraits[i].rectTransform, 0, 20, 150, 175);
            portraits[i].preserveAspect = true;
            TMP_Text animal = ArrayRef<TMP_Text>(fields, "m_slotTexts", i);
            Center(animal.rectTransform, 65, -110, 140, 60);
            TextStyle(animal, 32, Color.white);
            TMP_Text nickname = ArrayRef<TMP_Text>(fields, "m_cardNicknames", i);
            Transform bar = nickname.transform.parent;
            Center((RectTransform)bar, 0, -205.5f, 284, 63);
            Skin(bar.GetComponent<Image>(), Sprite("nickname_bg"));
            Stretch(nickname.rectTransform);
            TextStyle(nickname, 36, Color.white);
            nickname.enableAutoSizing = true;
            nickname.fontSizeMin = 12;
            nickname.fontSizeMax = 36;
            nickname.overflowMode = TextOverflowModes.Overflow;
            TMP_Text ready = ArrayRef<TMP_Text>(fields, "m_cardReadyLabels", i);
            ready.text = string.Empty;
            Center(ready.rectTransform, -63, 166, 205, 85);
            Stretch(Picture(ready.transform, "ReadyRibbon1113", "ready_ribbon").rectTransform);
            TMP_Text self = ArrayRef<TMP_Text>(fields, "m_cardSelfLabels", i);
            self.text = string.Empty;
            Center(self.rectTransform, -71, -111, 137, 87);
            Stretch(Picture(self.transform, "Me1113", "self_" + AnimalName(i)).rectTransform);
            Button swap = ArrayRef<Button>(fields, "m_swapButtons", i);
            SkinButton(swap, "swap_icon");
            Center((RectTransform)swap.transform, 100, 116, 38, 34);
        }
        Array(fields, "m_cardArtwork", portraits);
        Array(fields, "m_animalArtwork", Animals("stage_vote_"));
        Array(fields, "m_profileSprites", Animals("profile_"));
        Array(fields, "m_selfSprites", Animals("self_"));
        Button edit = Ref<Button>(fields, "m_nicknameButton");
        SkinButton(edit, "nickname_edit");
        Center((RectTransform)edit.transform, 100, 0, 32, 33);
        TMP_InputField input = Ref<TMP_InputField>(fields, "m_nicknameInput");
        input.GetComponent<Image>().color = Color.clear;
        TextStyle(input.textComponent, 36, Color.white);
        input.textComponent.enableAutoSizing = true;
        input.textComponent.fontSizeMin = 12;
        input.textComponent.fontSizeMax = 36;
        input.textComponent.overflowMode = TextOverflowModes.Overflow;
        input.textViewport.offsetMin = input.textViewport.offsetMax = Vector2.zero;
        Ref<TMP_InputField>(fields, "m_inviteText").gameObject.SetActive(false);
        Button invite = Ref<Button>(fields, "m_inviteButton");
        SkinButton(invite, "invite"); Top((RectTransform)invite.transform, 1484, 573, 352, 104);
        Button other = Ref<Button>(fields, "m_otherRoomButton");
        SkinButton(other, "other_room"); Top((RectTransform)other.transform, 1484, 697, 352, 103);
        Button help = Ref<Button>(fields, "m_helpButton");
        SkinButton(help, "help"); Top((RectTransform)help.transform, 1598, 60, 102, 103);
        Button settings = Ref<Button>(fields, "m_settingsButton");
        SkinButton(settings, "settings"); Top((RectTransform)settings.transform, 1748, 60, 102, 102);
        Button action = Ref<Button>(fields, "m_readyButton");
        SkinButton(action, "ready_button_bg"); Top((RectTransform)action.transform, 1305, 831, 537, 189);
        Image caption = Picture(action.transform, "ReadyCaption1113", "ready_button_label");
        Center(caption.rectTransform, 0, 0, 413, 129);
        caption.preserveAspect = true;
        Set(fields, "m_readyCaption", caption);
        Set(fields, "m_readySprite", Sprite("ready_button_bg"));
        Set(fields, "m_readyDoneSprite", Sprite("ready_button_done_bg"));
        Set(fields, "m_readyCaptionSprite", Sprite("ready_button_label"));
        Set(fields, "m_readyDoneCaptionSprite", Sprite("ready_button_done_label"));
        Button code = Ref<Button>(fields, "m_copyCodeButton");
        foreach (TMP_Text label in code.GetComponentsInChildren<TMP_Text>(true)) label.gameObject.SetActive(false);
        code.GetComponent<Image>().color = Color.clear;
        Top((RectTransform)code.transform, 85, 975, 800, 65);
        TMP_Text codeText = Label(code.transform, "RoomCode1113", font, 38);
        Stretch(codeText.rectTransform);
        codeText.alignment = TextAlignmentOptions.Left;
        Set(fields, "m_roomCodeLabel", codeText);
        Swap(fields);
        Stage(Ref<GameObject>(fields, "m_selectionPanel"), font);
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>[기능]: 받은/보낸 교환 팝업을 같은 기존 상태 전환에 연결한다. [작성자]: 윤승종</summary>
    private static void Swap(SerializedObject fields)
    {
        GameObject panel = Ref<GameObject>(fields, "m_swapPanel");
        panel.transform.SetAsLastSibling();
        Stretch((RectTransform)panel.transform);
        Skin(panel.GetComponent<Image>(), Sprite("swap_overlay"));
        panel.GetComponent<Image>().raycastTarget = true;
        Image surface = Picture(panel.transform, "SwapSurface1113", "swap_received_panel");
        Center(surface.rectTransform, 4, 0, 1003, 348);
        TMP_Text text = Ref<TMP_Text>(fields, "m_swapText");
        text.transform.SetParent(surface.transform, false);
        Center(text.rectTransform, -40, 60, 820, 130);
        TextStyle(text, 48, Color.white);
        text.enableAutoSizing = true;
        text.fontSizeMin = 24;
        text.fontSizeMax = 48;
        text.alignment = TextAlignmentOptions.Left;
        Button yes = Ref<Button>(fields, "m_swapAcceptButton");
        Button no = Ref<Button>(fields, "m_swapDeclineButton");
        yes.transform.SetParent(surface.transform, false); no.transform.SetParent(surface.transform, false);
        SkinButton(yes, "swap_accept"); SkinButton(no, "swap_decline");
        Center((RectTransform)yes.transform, 116, -70, 201, 111);
        Center((RectTransform)no.transform, 346, -70, 200, 111);
        Image timer = Picture(surface.transform, "SwapTimer1113", "swap_timer_bg");
        Center(timer.rectTransform, 416, 115, 51, 51);
        Image indicator = Picture(surface.transform, "SwapIndicator1113", "swap_spinner");
        Center(indicator.rectTransform, 416, 0, 51, 52);
        Set(fields, "m_swapSurface", surface);
        Set(fields, "m_swapReceivedSprite", Sprite("swap_received_panel"));
        Set(fields, "m_swapWaitingSprite", Sprite("swap_waiting_panel"));
        Set(fields, "m_swapIndicator", indicator);
        Set(fields, "m_swapReceivedIndicator", Sprite("swap_timer_fill"));
        Set(fields, "m_swapWaitingIndicator", Sprite("swap_spinner"));
        Set(fields, "m_swapIndicatorBackground", timer.gameObject);
        panel.SetActive(false);
    }

    /// <summary>[기능]: 행 템플릿과 기존 ScrollRect의 위치·이미지만 조정한다. [작성자]: 윤승종</summary>
    private static void Stage(GameObject panel, TMP_FontAsset font)
    {
        panel.transform.SetAsLastSibling();
        Stretch((RectTransform)panel.transform);
        panel.GetComponent<Image>().color = new Color(1f, .976f, .925f);
        panel.GetComponent<Image>().raycastTarget = true;
        TMP_Text oldTitle = panel.GetComponentInChildren<TMP_Text>(true);
        oldTitle.gameObject.SetActive(false);
        Image diagonal = Picture(panel.transform, "StageDiagonal1113", null);
        diagonal.color = Color.white;
        Top(diagonal.rectTransform, 820, 170, 2200, 2200);
        diagonal.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        diagonal.transform.SetAsFirstSibling();
        Image top = Picture(panel.transform, "StageTop1113", null);
        top.color = Color.white; Top(top.rectTransform, 0, 0, 1920, 90); top.transform.SetAsFirstSibling();
        Image title = Picture(panel.transform, "StageTitle1113", "stage_title");
        Top(title.rectTransform, 0, 90, 823, 167);
        var fields = new SerializedObject(panel.GetComponent<StageSelectionView>());
        ScrollRect scroll = Ref<ScrollRect>(fields, "m_scroll");
        Top(scroll.viewport, 160, 350, 1060, 650);
        scroll.viewport.GetComponent<Image>().color = Color.clear;
        scroll.content.anchorMin = scroll.content.anchorMax = new Vector2(0, 1);
        scroll.content.pivot = new Vector2(0, 1);
        scroll.content.anchoredPosition = Vector2.zero;
        scroll.content.sizeDelta = new Vector2(1060, 0);
        VerticalLayoutGroup layout = scroll.content.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 25;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.UpperLeft;
        Button row = Ref<Button>(fields, "m_rowTemplate");
        SkinButton(row, "stage_idle", false);
        LayoutElement element = row.GetComponent<LayoutElement>();
        element.preferredWidth = 1025; element.preferredHeight = 128;
        TMP_Text[] labels = row.GetComponentsInChildren<TMP_Text>(true);
        Center(labels[0].rectTransform, -60, 0, 660, 110);
        labels[0].alignment = TextAlignmentOptions.Left;
        TextStyle(labels[0], 48, Ink);
        if (labels.Length > 1) labels[1].gameObject.SetActive(false);
        TMP_Text number = Label(row.transform, "StageNumber", font, 60);
        Center(number.rectTransform, -458, 0, 90, 100);
        number.color = Color.white;
        Set(fields, "m_rowSprite", Sprite("stage_idle"));
        Set(fields, "m_selectedRowSprite", Sprite("stage_selected"));
        Set(fields, "m_clearedRowSprite", Sprite("stage_cleared_idle"));
        Set(fields, "m_clearedSelectedRowSprite", Sprite("stage_cleared_selected"));
        Set(fields, "m_starSprite", Sprite("stage_star"));
        Array(fields, "m_animalSprites", Animals("stage_vote_"));
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>[기능]: Root 수명의 실제 진행률 표시를 제공된 로딩 아트로 바꾼다. [작성자]: 윤승종</summary>
    private static void Loading()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(RootPath);
        try
        {
            LoadingOverlayView view = root.GetComponentInChildren<LoadingOverlayView>(true);
            if (view == null) throw new InvalidOperationException("LoadingOverlayView 누락");
            var fields = new SerializedObject(view);
            GameObject panel = Ref<GameObject>(fields, "m_panel");
            Skin(panel.GetComponent<Image>(), Sprite("loading_background"));
            Stretch((RectTransform)panel.transform);
            TMP_Text ready = Ref<TMP_Text>(fields, "m_readyText");
            foreach (TMP_Text text in panel.GetComponentsInChildren<TMP_Text>(true))
                if (text != ready) text.gameObject.SetActive(false);
            Image title = Picture(panel.transform, "LoadingTitle1113", "loading_label");
            Top(title.rectTransform, 735, 855, 450, 92);
            Image progress = Ref<Image>(fields, "m_progress");
            Image track = progress.transform.parent.GetComponent<Image>();
            Skin(track, Sprite("loading_empty"));
            Top(track.rectTransform, 0, 966, 1920, 33);
            Skin(progress, Sprite("loading_full"));
            Stretch(progress.rectTransform);
            progress.type = Image.Type.Filled;
            progress.fillMethod = Image.FillMethod.Horizontal;
            progress.fillOrigin = 0;
            Top(ready.rectTransform, 0, 1008, 1920, 60);
            TextStyle(ready, 24, Ink);
            view.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            panel.SetActive(false);
            if (PrefabUtility.SaveAsPrefabAsset(root, RootPath) == null) throw new InvalidOperationException("Root 저장 실패");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// <summary>[기능]: 실행 루트와 편집 상태를 확인한다. [작성자]: 윤승종</summary>
    private static void Identity()
    {
        if (Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd('/') != "/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot" || Application.isPlaying)
            throw new InvalidOperationException("대상 프로젝트/편집 상태 불일치");
    }
    /// <summary>[기능]: 제공된 Sprite가 실제로 import됐는지 확인한다. [작성자]: 윤승종</summary>
    private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png") ?? throw new InvalidOperationException("Sprite 누락: " + name);
    /// <summary>[기능]: 역할별 아트 이름을 반환한다. [작성자]: 윤승종</summary>
    private static string AnimalName(int index) => index == 0 ? "dog" : index == 1 ? "cat" : "hamster";
    /// <summary>[기능]: 역할별 원본 Sprite를 읽는다. [작성자]: 윤승종</summary>
    private static Sprite[] Animals(string prefix) => new[] { Sprite(prefix + "dog"), Sprite(prefix + "cat"), Sprite(prefix + "hamster") };
    /// <summary>[기능]: 직렬화 참조 누락 시 저장 전에 실패한다. [작성자]: 윤승종</summary>
    private static T Ref<T>(SerializedObject fields, string name) where T : Object => fields.FindProperty(name)?.objectReferenceValue as T ?? throw new InvalidOperationException("참조 누락: " + name);
    /// <summary>[기능]: 기존 배열 참조를 읽는다. [작성자]: 윤승종</summary>
    private static T ArrayRef<T>(SerializedObject fields, string name, int index) where T : Object => fields.FindProperty(name).GetArrayElementAtIndex(index).objectReferenceValue as T ?? throw new InvalidOperationException(name);
    /// <summary>[기능]: 표시 바인딩을 직렬화한다. [작성자]: 윤승종</summary>
    private static void Set(SerializedObject fields, string name, Object value) => fields.FindProperty(name).objectReferenceValue = value;
    /// <summary>[기능]: 아트 배열을 직렬화한다. [작성자]: 윤승종</summary>
    private static void Array<T>(SerializedObject fields, string name, T[] values) where T : Object
    {
        SerializedProperty array = fields.FindProperty(name); array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
    /// <summary>[기능]: 제공된 원본을 색상 변형 없이 적용한다. [작성자]: 윤승종</summary>
    private static void Skin(Image image, Sprite sprite) { image.sprite = sprite; image.color = Color.white; image.type = Image.Type.Simple; }
    /// <summary>[기능]: 기존 버튼의 콜백을 보존하고 아트만 적용한다. [작성자]: 윤승종</summary>
    private static void SkinButton(Button button, string name, bool hideText = true)
    {
        Skin(button.image, Sprite(name));
        button.image.raycastTarget = true;
        if (hideText) foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>(true)) text.enabled = false;
        ColorBlock colors = button.colors;
        colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.92f, .92f, .92f);
        colors.disabledColor = new Color(.65f, .65f, .65f);
        button.colors = colors;
    }
    /// <summary>[기능]: 멱등적으로 입력을 가리지 않는 장식 이미지를 만든다. [작성자]: 윤승종</summary>
    private static Image Picture(Transform parent, string name, string sprite)
    {
        Transform old = parent.Find(name);
        Image image = old != null ? old.GetComponent<Image>() : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        if (sprite != null) Skin(image, Sprite(sprite));
        return image;
    }
    /// <summary>[기능]: 기존 한글 폰트로 동적 값을 표시한다. [작성자]: 윤승종</summary>
    private static TMP_Text Label(Transform parent, string name, TMP_FontAsset font, float size)
    {
        Transform old = parent.Find(name);
        TMP_Text text = old != null ? old.GetComponent<TMP_Text>() : new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
        text.gameObject.SetActive(true);
        text.transform.SetParent(parent, false); text.font = font;
        TextStyle(text, size, Ink); return text;
    }
    /// <summary>[기능]: 텍스트가 클릭과 전체 문자열을 가리지 않게 설정한다. [작성자]: 윤승종</summary>
    private static void TextStyle(TMP_Text text, float size, Color color)
    {
        text.fontSize = size; text.color = color; text.raycastTarget = false;
        text.alignment = TextAlignmentOptions.Center; text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
    }
    /// <summary>[기능]: 시안의 왼쪽 위 기준 좌표를 적용한다. [작성자]: 윤승종</summary>
    private static void Top(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
    }
    /// <summary>[기능]: 부모 중심 기준 위치를 적용한다. [작성자]: 윤승종</summary>
    private static void Center(RectTransform rect, float x, float y, float w, float h)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(w, h);
    }
    /// <summary>[기능]: 부모 영역을 채운다. [작성자]: 윤승종</summary>
    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
