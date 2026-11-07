using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Semari.Presentation.Lobby;
/// <summary>[기능]: 기존 로비 UI의 위치만 조정한다. [작성자]: 윤승종</summary>
public static class PatchSemariLobbyUi261105Layout
{
    /// <summary>[기능]: 기존 오브젝트와 참조를 유지하며 로비 배치를 저장한다. [작성자]: 윤승종</summary>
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
            if (view == null) throw new InvalidOperationException("로비 뷰 누락");
            SerializedObject fields = new SerializedObject(view);
            Transform group = view.transform.Find("SemariUi261105");
            if (group == null) throw new InvalidOperationException("UI 계층 누락");
            Transform other = Reference(fields, "m_otherRoomPanel").transform;
            Transform settings = Reference(fields, "m_settingsPanel").transform;
            Move(Reference(fields, "m_roomCodeInput").transform, other, new Vector2(0, 235), new Vector2(300, 50));
            Move(Reference(fields, "m_createButton").transform, other, new Vector2(-100, 160), new Vector2(160, 50));
            Move(Reference(fields, "m_joinButton").transform, other, new Vector2(100, 160), new Vector2(160, 50));
            Component leave = Reference(fields, "m_leaveButton");
            Move(leave.transform, settings, new Vector2(0, -160), new Vector2(220, 50));
            TMP_Text leaveLabel = leave.GetComponentInChildren<TMP_Text>();
            if (leaveLabel != null) leaveLabel.text = "현재 방 나가기";
            Place(group.Find("텍스트"), new Vector2(-600, 320), new Vector2(600, 90));
            Color[] colors = { new Color(1f,.54f,.49f,1), new Color(1f,.82f,.39f,1), new Color(.31f,.78f,.72f,1) };
            SerializedProperty swaps = fields.FindProperty("m_swapButtons");
            for (int i = 0; i < 3; i++)
            {
                Transform card = group.Find("플레이어 카드 " + (i + 1));
                Place(card, new Vector2(-720 + i * 270, 50), new Vector2(240, 250));
                card.GetComponent<Image>().color = colors[i];
                Component swap = swaps.GetArrayElementAtIndex(i).objectReferenceValue as Component;
                Place(swap.transform, new Vector2(-720 + i * 270, -110), new Vector2(150, 50));
            }
            Place(Reference(fields,"m_nicknameInput").transform, new Vector2(-720,-185), new Vector2(240,50));
            Place(Reference(fields,"m_nicknameButton").transform, new Vector2(-505,-185), new Vector2(150,50));
            Place(Reference(fields,"m_inviteButton").transform, new Vector2(720,-210), new Vector2(200,55));
            Place(Reference(fields,"m_otherRoomButton").transform, new Vector2(720,-280), new Vector2(200,55));
            Place(Reference(fields,"m_helpButton").transform, new Vector2(620,440), new Vector2(150,55));
            Place(Reference(fields,"m_settingsButton").transform, new Vector2(800,440), new Vector2(150,55));
            Place(Reference(fields,"m_readyButton").transform, new Vector2(720,-360), new Vector2(240,70));
            Place(Reference(fields,"m_copyCodeButton").transform, new Vector2(-690,-455), new Vector2(190,55));
            Place(Reference(fields,"m_inviteText").transform, new Vector2(-330,-455), new Vector2(500,55));
            Place(Reference(fields,"m_swapPanel").transform, new Vector2(-570,-350), new Vector2(600,140));
            Place(Reference(fields,"m_swapText").transform, new Vector2(0,30), new Vector2(560,65));
            Place(Reference(fields,"m_swapAcceptButton").transform, new Vector2(-100,-42), new Vector2(150,45));
            Place(Reference(fields,"m_swapDeclineButton").transform, new Vector2(100,-42), new Vector2(150,45));
            RectTransform status = (RectTransform)Reference(fields,"m_statusText").transform;
            status.anchorMin = status.anchorMax = status.pivot = Vector2.zero;
            status.anchoredPosition = new Vector2(30,10); status.sizeDelta = new Vector2(780,40);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("씬 저장 실패");
            return "기존 로비 객체 배치 저장";
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }
    /// <summary>[기능]: 직렬화 참조를 검증한다. [작성자]: 윤승종</summary>
    public static string CheckReferences()
    {
        const string path = "Assets/_Game/Semari/Scenes/Semari_Lobby.unity";
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            LobbyView view = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                LobbyView candidate = root.GetComponentInChildren<LobbyView>(true);
                if (candidate != null) view = candidate;
            }
            if (view == null) throw new InvalidOperationException("View missing");
            var fields = new SerializedObject(view);
            string[] names = {"m_roomCodeInput","m_createButton","m_joinButton","m_leaveButton","m_statusText","m_roomPanel","m_readyButton","m_readyLabel","m_startButton","m_nicknameInput","m_nicknameButton","m_swapPanel","m_swapText","m_swapAcceptButton","m_swapDeclineButton","m_inviteButton","m_copyCodeButton","m_inviteText","m_otherRoomButton","m_otherRoomPanel","m_otherRoomCodeInput","m_otherRoomJoinButton","m_otherRoomCreateButton","m_otherRoomCloseButton","m_helpButton","m_helpPanel","m_helpText","m_helpCloseButton","m_settingsButton","m_settingsPanel","m_settingsCloseButton","m_firstPersonButton","m_thirdPersonButton","m_selectionPanel"};
            foreach (string name in names) if (fields.FindProperty(name).objectReferenceValue == null) throw new InvalidOperationException("Missing: "+name);
            foreach (string name in new[]{"m_slotTexts","m_animalButtons","m_swapButtons"})
            {
                var array=fields.FindProperty(name); if (array.arraySize != 3) throw new InvalidOperationException("Array: "+name);
                for (int i=0;i<3;i++) if (array.GetArrayElementAtIndex(i).objectReferenceValue == null) throw new InvalidOperationException("Missing: "+name+":"+i);
            }
            return "34 references and 9 array elements valid";
        }
        finally { EditorSceneManager.CloseScene(scene,true); }
    }
    /// <summary>[기능]: 직렬화 참조를 확인한다. [작성자]: 윤승종</summary>
    private static Component Reference(SerializedObject fields, string name)
    {
        SerializedProperty property = fields.FindProperty(name);
        UnityEngine.Object raw = property == null ? null : property.objectReferenceValue;
        Component value = raw is GameObject go ? go.transform : raw as Component;
        if (value == null) throw new InvalidOperationException("참조 누락: " + name);
        return value;
    }
    /// <summary>[기능]: 기존 요소를 다른 부모로 옮긴다. [작성자]: 윤승종</summary>
    private static void Move(Transform target, Transform parent, Vector2 position, Vector2 size)
    {
        target.SetParent(parent, false); Place(target, position, size);
    }
    /// <summary>[기능]: 화면 중심 기준 위치와 크기를 설정한다. [작성자]: 윤승종</summary>
    private static void Place(Transform target, Vector2 position, Vector2 size)
    {
        if (target == null) throw new InvalidOperationException("배치 대상 누락");
        RectTransform rect = target as RectTransform;
        if (rect == null) throw new InvalidOperationException("RectTransform 누락");
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
    }
}
