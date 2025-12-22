using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using Fusion;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Reflection;

public class TestSceneAutoSetup : EditorWindow
{
    [MenuItem("Tools/Setup Photon Test Scene")]
    public static void SetupScene()
    {
        // 1. New Scene
        var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(newScene, "Assets/Scenes/GameScene.unity");

        // 2. Network System
        GameObject netSys = new GameObject("[NetworkSystem]");
        var netManager = netSys.AddComponent<NetworkManager>();
        var spawner = netSys.AddComponent<PlayerSpawner>();
        var poller = netSys.AddComponent<LocalInputPoller>();

        // 3. UI System
        GameObject uiObj = new GameObject("[GameUI]");
        Canvas canvas = uiObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        uiObj.AddComponent<CanvasScaler>();
        uiObj.AddComponent<GraphicRaycaster>();
        
        // Add EventSystem if missing
        if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        // Connection UI
        var connObj = new GameObject("ConnectionUI");
        connObj.transform.SetParent(uiObj.transform, false);
        var connUI = connObj.AddComponent<ConnectionUI>();

        // Host Button
        var hostBtnObj = CreateButton("Host Button", connObj.transform, new Vector2(0, 50));
        var hostBtn = hostBtnObj.GetComponent<Button>();
        hostBtn.GetComponentInChildren<Text>().text = "Quick Host";

        // Lobby Button
        var lobbyBtnObj = CreateButton("Lobby Button", connObj.transform, new Vector2(0, -50));
        var lobbyBtn = lobbyBtnObj.GetComponent<Button>();
        lobbyBtn.GetComponentInChildren<Text>().text = "Open Lobby";

        // Assign to ConnectionUI
        SetPrivateField(connUI, "m_hostButton", hostBtn);
        SetPrivateField(connUI, "m_joinButton", lobbyBtn); 

        // Lobby Panel
        var lobbyPanelObj = new GameObject("LobbyPanel");
        lobbyPanelObj.transform.SetParent(uiObj.transform, false);
        var panelImg = lobbyPanelObj.AddComponent<Image>();
        panelImg.color = new Color(0, 0, 0, 0.9f);
        var rect = lobbyPanelObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var lobbyUI = lobbyPanelObj.AddComponent<LobbyIUManager>();
        lobbyPanelObj.SetActive(false); // Hide initially

        // Assign LobbyIUManager to ConnectionUI
        SetPrivateField(connUI, "m_lobbyUI", lobbyUI);

        // Lobby UI Elements
        // InputField
        var inputObj = CreateInputField("RoomNameInput", lobbyPanelObj.transform, new Vector2(0, 150));
        var inputField = inputObj.GetComponent<InputField>();
        SetPrivateField(lobbyUI, "m_roomNameInput", inputField);

        // Create Button
        var createObj = CreateButton("CreateButton", lobbyPanelObj.transform, new Vector2(200, 150));
        createObj.GetComponent<RectTransform>().anchoredPosition = new Vector2(150, 150); // Offset
        var createBtn = createObj.GetComponent<Button>();
        createBtn.GetComponentInChildren<Text>().text = "Create Room";
        SetPrivateField(lobbyUI, "m_createRoomButton", createBtn);

        // Scroll View
        var scrollObj = new GameObject("Scroll View");
        scrollObj.transform.SetParent(lobbyPanelObj.transform, false);
        var scrollRect = scrollObj.AddComponent<ScrollRect>();
        var scrollImg = scrollObj.AddComponent<Image>();
        scrollImg.color = new Color(1,1,1,0.1f);
        var scrollTrans = scrollObj.GetComponent<RectTransform>();
        scrollTrans.sizeDelta = new Vector2(400, 300);
        
        var viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollObj.transform, false);
        var viewImg = viewport.AddComponent<Image>(); 
        viewport.AddComponent<Mask>().showMaskGraphic = false;
        var viewRect = viewport.GetComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero;
        viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = Vector2.zero;
        viewRect.offsetMax = Vector2.zero;

        var content = new GameObject("Content");
        content.transform.SetParent(viewport.transform, false);
        var contentRect = content.AddComponent<RectTransform>();
        var vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.childControlHeight = false;
        vlg.childForceExpandHeight = false;
        content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        contentRect.anchorMin = new Vector2(0, 1);
        contentRect.anchorMax = new Vector2(1, 1);
        contentRect.pivot = new Vector2(0.5f, 1);
        contentRect.sizeDelta = new Vector2(0, 300);

        scrollRect.content = contentRect;
        scrollRect.viewport = viewRect;

        SetPrivateField(lobbyUI, "m_sessionListContent", content.transform);

        // Create SessionEntry Prefab
        var entryObj = CreateButton("SessionEntry", null, Vector2.zero); 
        entryObj.name = "SessionEntryPrefab";
        var sessionEntryUI = entryObj.AddComponent<SessionEntryUI>();
        
        var txts = entryObj.GetComponentsInChildren<Text>();
        if(txts.Length > 0) SetPrivateField(sessionEntryUI, "m_sessionNameText", txts[0]); 
        
        var countTxtObj = new GameObject("CountText");
        countTxtObj.transform.SetParent(entryObj.transform, false);
        var countTxt = countTxtObj.AddComponent<Text>();
        countTxt.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); // Changed to Arial for better compatibility
        countTxt.alignment = TextAnchor.MiddleRight;
        countTxt.color = Color.black;
        SetPrivateField(sessionEntryUI, "m_playerCountText", countTxt);
        SetPrivateField(sessionEntryUI, "m_joinButton", entryObj.GetComponent<Button>());

        // Save as Prefab
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        string prefabPath = "Assets/Prefabs/SessionEntryUI.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(entryObj, prefabPath);
        DestroyImmediate(entryObj);

        SetPrivateField(lobbyUI, "m_sessionEntryPrefab", prefab.GetComponent<SessionEntryUI>());
        SetPrivateField(lobbyUI, "m_lobbyPanel", lobbyPanelObj); 

        // 4. Player Prefab
        var playerObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        playerObj.name = "PlayerCharacter";
        playerObj.AddComponent<NetworkObject>();
        playerObj.AddComponent<NetworkTransform>();
        playerObj.AddComponent<PlayerController>();
        string playerPath = "Assets/Prefabs/PlayerCharacter.prefab";
        var playerPrefab = PrefabUtility.SaveAsPrefabAsset(playerObj, playerPath);
        DestroyImmediate(playerObj);

        
        Debug.LogWarning("Test Scene Setup Complete. Please Assign PlayerPrefab to PlayerSpawner manually in inspector! Path: " + playerPath);

        EditorSceneManager.SaveScene(newScene);
    }

    private static GameObject CreateButton(string name, Transform parent, Vector2 pos)
    {
        var go = new GameObject(name);
        if (parent) go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        var rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(160, 30);

        var txtObj = new GameObject("Text");
        txtObj.transform.SetParent(go.transform, false);
        var txt = txtObj.AddComponent<Text>();
        txt.text = name;
        txt.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = Color.black;
        var txtRect = txtObj.GetComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        return go;
    }

    private static GameObject CreateInputField(string name, Transform parent, Vector2 pos)
    {
        var go = new GameObject(name);
        if (parent) go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        var input = go.AddComponent<InputField>();
        var rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(160, 30);

        var txtObj = new GameObject("Text");
        txtObj.transform.SetParent(go.transform, false);
        var txt = txtObj.AddComponent<Text>();
        txtRect(txtObj);
        input.textComponent = txt;

        var placeObj = new GameObject("Placeholder");
        placeObj.transform.SetParent(go.transform, false);
        var place = placeObj.AddComponent<Text>();
        place.text = "Enter Name...";
        place.color = Color.gray;
        txtRect(placeObj);
        input.placeholder = place;

        return go;
    }

    private static void txtRect(GameObject go)
    {
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(10, 0);
        r.offsetMax = new Vector2(-10, 0);
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        if (target == null) return;
        var type = target.GetType();
        var field = type.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        if (field != null)
        {
            field.SetValue(target, value);
        }
        else
        {
            Debug.LogError($"Field {fieldName} not found on {type}");
        }
    }
}