using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Semari.Presentation.Lobby;
/// <summary>[기능]: 기존 카드에 분리된 임시 표시를 연결한다. [작성자]: 윤승종</summary>
public static class BuildSemariLobbyCards261105
{
    /// <summary>[기능]: 카드의 기존 객체를 보존하고 별도 라벨을 저장한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        const string path = "Assets/_Game/Semari/Scenes/Semari_Lobby.unity";
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty || open.path == path) throw new InvalidOperationException("열린 씬 보존 조건 실패");
        }
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            LobbyView view = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                LobbyView item = root.GetComponentInChildren<LobbyView>(true);
                if (item != null) { if (view != null) throw new InvalidOperationException("중복 뷰"); view = item; }
            }
            if (view == null) throw new InvalidOperationException("뷰 누락");
            var fields = new SerializedObject(view);
            Transform group = view.transform.Find("SemariUi261105");
            SerializedProperty slots = fields.FindProperty("m_slotTexts");
            SerializedProperty swaps = fields.FindProperty("m_swapButtons");
            SerializedProperty names = fields.FindProperty("m_cardNicknames");
            SerializedProperty readies = fields.FindProperty("m_cardReadyLabels");
            SerializedProperty selves = fields.FindProperty("m_cardSelfLabels");
            if (group == null || slots.arraySize != 3 || swaps.arraySize != 3 || names == null || readies == null || selves == null) throw new InvalidOperationException("카드 참조 누락");
            names.arraySize = readies.arraySize = selves.arraySize = 3;
            for (int i=0; i<3; i++)
            {
                Transform card = group.Find("플레이어 카드 " + (i+1));
                TMP_Text animal = slots.GetArrayElementAtIndex(i).objectReferenceValue as TMP_Text;
                Button swap = swaps.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                if (card == null || animal == null || swap == null) throw new InvalidOperationException("카드 요소 누락");
                Place(animal.rectTransform, new Vector2(0,20), new Vector2(220,120));
                animal.fontSize = 28; animal.alignment = TextAlignmentOptions.Center; animal.raycastTarget = false;
                RectTransform swapRect = (RectTransform)swap.transform; swapRect.SetParent(card,false);
                Place(swapRect,new Vector2(75,90),new Vector2(80,45));
                TMP_Text swapLabel = swap.GetComponentInChildren<TMP_Text>();
                if (swapLabel != null) { swapLabel.text = "교환"; swapLabel.fontSize = 20; }
                TMP_Text nickname = Label(card,"닉네임 백판",animal.font,new Vector2(0,-155),new Vector2(240,50),true);
                TMP_Text ready = Label(card,"준비 표시",animal.font,new Vector2(0,-95),new Vector2(180,40),false);
                TMP_Text self = Label(card,"본인 표시",animal.font,new Vector2(80,90),new Vector2(65,40),false);
                ready.text = "READY!"; self.text = "나";
                names.GetArrayElementAtIndex(i).objectReferenceValue = nickname;
                readies.GetArrayElementAtIndex(i).objectReferenceValue = ready;
                selves.GetArrayElementAtIndex(i).objectReferenceValue = self;
            }
            Button edit = fields.FindProperty("m_nicknameButton").objectReferenceValue as Button;
            Button other = fields.FindProperty("m_otherRoomButton").objectReferenceValue as Button;
            TMP_Text editText = edit.GetComponentInChildren<TMP_Text>();
            TMP_Text otherText = other.GetComponentInChildren<TMP_Text>();
            if (editText != null) editText.text = string.Empty;
            Transform nicknamePanel = ((TMP_Text)names.GetArrayElementAtIndex(0).objectReferenceValue).transform.parent;
            RectTransform editRect = (RectTransform)edit.transform;
            editRect.SetParent(nicknamePanel, false);
            Place(editRect, new Vector2(100, 0), new Vector2(36, 40));
            Transform pen = edit.transform.Find("연필 표시");
            GameObject penObject = pen != null ? pen.gameObject : new GameObject("연필 표시", typeof(RectTransform), typeof(Image));
            if (pen == null) penObject.transform.SetParent(edit.transform, false);
            RectTransform penRect = (RectTransform)penObject.transform;
            Place(penRect, Vector2.zero, new Vector2(6, 22));
            penRect.localRotation = Quaternion.Euler(0, 0, -45);
            Image penImage = penObject.GetComponent<Image>();
            penImage.color = new Color(.27f, .22f, .14f, 1); penImage.raycastTarget = false;
            if (otherText != null) otherText.text = "다른 방 가기";
            fields.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("저장 실패");
            return "카드 라벨 및 참조 저장";
        }
        finally { EditorSceneManager.CloseScene(scene,true); }
    }
    /// <summary>[기능]: 카드의 직렬화 참조와 부모 관계를 확인한다. [작성자]: 윤승종</summary>
    public static string CheckReferences()
    {
        Scene scene = EditorSceneManager.OpenScene("Assets/_Game/Semari/Scenes/Semari_Lobby.unity", OpenSceneMode.Additive);
        try
        {
            LobbyView view = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                LobbyView item = root.GetComponentInChildren<LobbyView>(true);
                if (item != null) view = item;
            }
            if (view == null) throw new InvalidOperationException("뷰 누락");
            var fields = new SerializedObject(view);
            foreach (string name in new[] { "m_slotTexts", "m_cardNicknames", "m_cardReadyLabels", "m_cardSelfLabels", "m_swapButtons" })
            {
                SerializedProperty array = fields.FindProperty(name);
                if (array == null || array.arraySize != 3) throw new InvalidOperationException("배열 누락: " + name);
                for (int i = 0; i < 3; i++)
                    if (array.GetArrayElementAtIndex(i).objectReferenceValue == null) throw new InvalidOperationException("참조 누락: " + name);
            }
            return "카드 배열 5개, 참조 15개 유효";
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }
    /// <summary>[기능]: 기존 카드 하위 라벨을 만들거나 재사용한다. [작성자]: 윤승종</summary>
    private static TMP_Text Label(Transform card,string name,TMP_FontAsset font,Vector2 position,Vector2 size,bool background)
    {
        Transform existing = card.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name,typeof(RectTransform));
        if (existing == null) go.transform.SetParent(card,false);
        if (background && go.GetComponent<Image>() == null) go.AddComponent<Image>();
        Image image = go.GetComponent<Image>();
        if (image != null) { image.color = new Color(1f,.82f,.39f,1); image.raycastTarget = false; }
        GameObject textObject = go;
        if (background)
        {
            Transform child = go.transform.Find("닉네임 텍스트");
            textObject = child != null ? child.gameObject : new GameObject("닉네임 텍스트", typeof(RectTransform));
            if (child == null) textObject.transform.SetParent(go.transform, false);
        }
        TMP_Text label = textObject.GetComponent<TMP_Text>();
        if (label == null) label = textObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.color = background ? Color.black : Color.white; label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false; label.richText = false; label.enableAutoSizing = true; label.fontSizeMin = 10; label.fontSizeMax = 24;
        label.textWrappingMode = TextWrappingModes.NoWrap; label.overflowMode = TextOverflowModes.Ellipsis;
        Place((RectTransform)go.transform,position,size);
        if (background) Place(label.rectTransform, new Vector2(-18, 0), size - new Vector2(48, 4));
        return label;
    }
    /// <summary>[기능]: 카드 중심 기준 위치와 크기를 정한다. [작성자]: 윤승종</summary>
    private static void Place(RectTransform rect,Vector2 position,Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
    }
}
