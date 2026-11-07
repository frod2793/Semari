using System;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Semari.Presentation.Lobby;
using Semari.Presentation.Level;
using Semari.Core.Ports;
using Semari.Core.Domain;
using Semari.Core.UseCases;
using Semari.Tests.EditMode;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using TMPro;
using UnityEditor;
/// <summary>[기능]: Semari UI 배치 검증을 위한 임시 화면을 준비한다. [작성자]: 윤승종</summary>
public static class VerifySemariUi261105Layout
{
    /// <summary>[기능]: 로비 캔버스를 비네트워크 임시 씬에 복제한다. [작성자]: 윤승종</summary>
    public static string PrepareLobby()
    {
        if (EditorSceneManager.sceneCount != 1) throw new InvalidOperationException("열린 씬이 하나가 아닙니다.");
        Scene title = SceneManager.GetActiveScene();
        if (title.path != "Assets/_Game/Scenes/TitleScene.unity" || title.isDirty) throw new InvalidOperationException("기존 TitleScene이 변경되었거나 다릅니다.");
        Scene source = EditorSceneManager.OpenScene("Assets/_Game/Semari/Scenes/Semari_Lobby.unity", OpenSceneMode.Additive);
        try
        {
            Canvas canvas = null;
            foreach (GameObject root in source.GetRootGameObjects())
                foreach (Canvas candidate in root.GetComponentsInChildren<Canvas>(true)) if (candidate.name == "LobbyCanvas") canvas = candidate;
            if (canvas == null) throw new InvalidOperationException("로비 캔버스 누락");
            Scene fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            GameObject clone = UnityEngine.Object.Instantiate(canvas.gameObject);
            clone.name = "SemariLayoutFixture";
            SceneManager.MoveGameObjectToScene(clone, fixture);
            foreach (MonoBehaviour component in clone.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string ns = component.GetType().Namespace ?? "";
                if (!ns.StartsWith("UnityEngine.UI") && !ns.StartsWith("TMPro")) component.enabled = false;
            }
            clone.SetActive(true);
            foreach (GameObject root in source.GetRootGameObjects())
            {
                if (root.name == "Main Camera" || root.name == "EventSystem")
                {
                    GameObject copy = UnityEngine.Object.Instantiate(root);
                    SceneManager.MoveGameObjectToScene(copy, fixture);
                }
            }
            SceneManager.SetActiveScene(fixture);
        }
        finally { EditorSceneManager.CloseScene(source, true); }
        if (!EditorSceneManager.CloseScene(title, true)) throw new InvalidOperationException("TitleScene 닫기 실패");
        return "임시 로비 캔버스 준비; 제품 스크립트 비활성";
    }
    /// <summary>[기능]: 로비 검증 상태를 처리한다. [작성자]: 윤승종</summary>
    public static string Lobby() { return Publish(0); }
    /// <summary>[기능]: 로비 검증 상태를 처리한다. [작성자]: 윤승종</summary>
    public static string Receiving() { return Publish(1); }
    /// <summary>[기능]: 로비 검증 상태를 처리한다. [작성자]: 윤승종</summary>
    public static string Waiting() { return Publish(2); }
    /// <summary>[기능]: 로비 검증 상태를 처리한다. [작성자]: 윤승종</summary>
    private static string Publish(int state)
    {
        if (!Application.isPlaying) throw new InvalidOperationException("PlayMode required");
        GameObject root = GameObject.Find("SemariLayoutFixture");
        LobbyView view = root.GetComponent<LobbyView>();
        view.enabled = false;
        var coordinator = new SessionCoordinator();
        coordinator.TryBeginConnect(); coordinator.CompleteConnect(true);
        var session = new FakeSessionPort(); var lobby = new FakeLobbyPort { LocalPlayerId = 1 };
        SwapRequest pending = state == 1 ? new SwapRequest(1,2,1,100000) : state == 2 ? new SwapRequest(1,1,2,100000) : default;
        lobby.PublishSnapshot(new LobbySnapshot(1,LobbyStage.Lobby,1,
            new LobbySlot(1,Animal.Dog,false,"Alice",0), new LobbySlot(2,Animal.Cat,true,"Bob",0),
            new LobbySlot(3,Animal.Hamster,true,"Carol",0),0,pending));
        var ui = new LobbyUiUseCase(coordinator,lobby,new FakeLobbyUiPort());
        var vm = new LobbyViewModel(coordinator,session,new LobbyUseCase(coordinator,lobby),lobby,
            new CreateRoomUseCase(coordinator,session),new JoinRoomUseCase(coordinator,session),
            new LeaveSessionUseCase(coordinator,session),new FakeLevelFlowPort(),null,null,ui);
        view.Construct(vm); view.enabled = true; vm.PublishCurrent();
        return "fake snapshot " + state;
    }
    /// <summary>[기능]: UI 검증 정보를 확인한다. [작성자]: 윤승종</summary>
    public static string Audit()
    {
        Canvas.ForceUpdateCanvases();
        GameObject root = GameObject.Find("SemariLayoutFixture");
        Button[] buttons = root.GetComponentsInChildren<Button>(false);
        var problems = new List<string>();
        for (int i = 0; i < buttons.Length; i++)
        {
            Rect a = ScreenRect((RectTransform)buttons[i].transform);
            if (a.xMin < -1 || a.yMin < -1 || a.xMax > Screen.width+1 || a.yMax > Screen.height+1) problems.Add("bounds:"+buttons[i].name);
            for (int j = i+1; j < buttons.Length; j++)
            {
                if (buttons[i].transform.IsChildOf(buttons[j].transform) || buttons[j].transform.IsChildOf(buttons[i].transform)) continue;
                Rect b = ScreenRect((RectTransform)buttons[j].transform);
                if (a.Overlaps(b)) problems.Add("overlap:"+buttons[i].name+":"+buttons[j].name);
            }
        }
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(false))
        {
            text.ForceMeshUpdate();
            if (text.isTextOverflowing) problems.Add("text-overflow:"+text.transform.parent.name);
        }
        return "screen="+Screen.width+"x"+Screen.height+"; buttons="+buttons.Length+"; "+string.Join(",",problems);
    }
    /// <summary>[기능]: UI 검증 정보를 확인한다. [작성자]: 윤승종</summary>
    private static Rect ScreenRect(RectTransform rect)
    {
        Vector3[] points = new Vector3[4]; rect.GetWorldCorners(points);
        return Rect.MinMaxRect(points[0].x,points[0].y,points[2].x,points[2].y);
    }
    /// <summary>[기능]: 설정 모달을 확인한다. [작성자]: 윤승종</summary>
    public static string OpenSettings()
    {
        GameObject root = GameObject.Find("SemariLayoutFixture");
        var fields = new SerializedObject(root.GetComponent<LobbyView>());
        ((Button)fields.FindProperty("m_settingsButton").objectReferenceValue).onClick.Invoke();
        return "opened";
    }
    /// <summary>[기능]: UI 검증 정보를 확인한다. [작성자]: 윤승종</summary>
    public static string TestSettingsModal()
    {
        GameObject root = GameObject.Find("SemariLayoutFixture");
        SerializedObject fields = new SerializedObject(root.GetComponent<LobbyView>());
        Button open = (Button)fields.FindProperty("m_settingsButton").objectReferenceValue;
        GameObject modal = (GameObject)fields.FindProperty("m_settingsPanel").objectReferenceValue;
        Button close = (Button)fields.FindProperty("m_settingsCloseButton").objectReferenceValue;
        open.onClick.Invoke(); Canvas.ForceUpdateCanvases();
        bool opened = modal.activeInHierarchy;
        Rect r = ScreenRect((RectTransform)open.transform);
        var data = new PointerEventData(EventSystem.current) { position = r.center };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        bool blocked = hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(modal.transform);
        close.onClick.Invoke();
        return "modalImageRaycast="+modal.GetComponent<Image>().raycastTarget+" modalRect="+ScreenRect((RectTransform)modal.transform)+" settings opened="+opened+" blocked="+blocked+" hits="+hits.Count+" first="+(hits.Count>0?hits[0].gameObject.name:"none")+" closed="+!modal.activeInHierarchy;
    }
    /// <summary>[기능]: 검증 해상도를 설정한다. [작성자]: 윤승종</summary>
    public static string Resolution720() { Screen.SetResolution(1280,720,false); return "requested"; }
    /// <summary>[기능]: 버튼 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string ClickSettings()
    {
        GameObject root = GameObject.Find("SemariLayoutFixture");
        var fields = new SerializedObject(root.GetComponent<LobbyView>());
        Button button = (Button)fields.FindProperty("m_settingsButton").objectReferenceValue;
        var data = new PointerEventData(EventSystem.current) { position = ScreenRect((RectTransform)button.transform).center, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        if (hits.Count == 0) return "no hit";
        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        GameObject modal = (GameObject)fields.FindProperty("m_settingsPanel").objectReferenceValue;
        return "top="+hits[0].gameObject.name+" opened="+modal.activeInHierarchy;
    }
    /// <summary>[기능]: 버튼 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string ClickOther()
    {
        GameObject root = GameObject.Find("SemariLayoutFixture");
        var fields = new SerializedObject(root.GetComponent<LobbyView>());
        Button button = (Button)fields.FindProperty("m_otherRoomButton").objectReferenceValue;
        var data = new PointerEventData(EventSystem.current) { position = ScreenRect((RectTransform)button.transform).center, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        if (hits.Count == 0) return "no hit";
        ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        return "top="+hits[0].gameObject.name;
    }
    /// <summary>[기능]: 버튼 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string AuditOther()
    {
        GameObject root = GameObject.Find("SemariLayoutFixture");
        var fields = new SerializedObject(root.GetComponent<LobbyView>());
        GameObject modal = (GameObject)fields.FindProperty("m_otherRoomPanel").objectReferenceValue;
        Button close = (Button)fields.FindProperty("m_otherRoomCloseButton").objectReferenceValue;
        bool opened = modal.activeInHierarchy;
        Button underlying = (Button)fields.FindProperty("m_otherRoomButton").objectReferenceValue;
        var data = new PointerEventData(EventSystem.current) { position = ScreenRect((RectTransform)underlying.transform).center, button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        bool blocked = hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(modal.transform);
        bool legacy = ((Component)fields.FindProperty("m_roomCodeInput").objectReferenceValue).transform.IsChildOf(modal.transform);
        Rect r = ScreenRect((RectTransform)close.transform); data.position = r.center; hits.Clear(); EventSystem.current.RaycastAll(data,hits);
        if (hits.Count > 0) ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        return "opened="+opened+" blocked="+blocked+" legacy="+legacy+" closed="+!modal.activeInHierarchy;
    }
    /// <summary>[기능]: Game View 설정을 조회한다. [작성자]: 윤승종</summary>
    public static string InspectGameView()
    {
        var t = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        var names = new List<string>();
        foreach (var p in t.GetProperties(flags)) if (p.Name.ToLowerInvariant().Contains("size")) names.Add(p.Name+":"+p.PropertyType+":"+p.CanWrite);
        foreach (var m in t.GetMethods(flags)) if (m.Name.ToLowerInvariant().Contains("size")) names.Add(m.ToString());
        return string.Join(",",names);
    }
    /// <summary>[기능]: 검증 화면 크기를 설정한다. [작성자]: 윤승종</summary>
    public static string Set720()
    {
        var t = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
        var f = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var m = t.GetMethod("SetMainPlayModeViewSize", f);
        if (m == null) return "method unavailable";
        m.Invoke(null, new object[]{new Vector2(1280,720)}); return "requested 1280";
    }
    /// <summary>[기능]: Game View 해상도를 조회한다. [작성자]: 윤승종</summary>
    public static string ListSizes()
    {
        var asm = typeof(EditorWindow).Assembly;
        var gv = asm.GetType("UnityEditor.GameView");
        var windows = Resources.FindObjectsOfTypeAll(gv);
        if (windows.Length == 0) return "no game view";
        var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var groupType = gv.GetProperty("currentSizeGroupType",flags | System.Reflection.BindingFlags.Static).GetValue(null);
        var sizesType = asm.GetType("UnityEditor.GameViewSizes");
        var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group = sizesType.GetMethod("GetGroup",flags).Invoke(singleton,new object[]{groupType});
        var gt = group.GetType(); int count = (int)gt.GetMethod("GetTotalCount",flags).Invoke(group,null);
        var result = new List<string>();
        for (int i=0;i<count;i++)
        {
            var size=gt.GetMethod("GetGameViewSize",flags).Invoke(group,new object[]{i});
            var st=size.GetType();
            int w=(int)st.GetProperty("width",flags).GetValue(size); int h=(int)st.GetProperty("height",flags).GetValue(size);
            result.Add(i+":"+w+"x"+h);
        }
        foreach (var m in gt.GetMethods(flags)) if (m.Name.Contains("Custom")) result.Add(m.ToString());
        var stype=asm.GetType("UnityEditor.GameViewSize"); foreach (var c in stype.GetConstructors(flags)) result.Add(c.ToString());
        return string.Join(",",result);
    }
    /// <summary>[기능]: 검증 화면 크기를 조정한다. [작성자]: 윤승종</summary>
    public static string Select720()
    {
        var asm=typeof(EditorWindow).Assembly; var gv=asm.GetType("UnityEditor.GameView");
        var flags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
        var window=Resources.FindObjectsOfTypeAll(gv)[0]; var selected=gv.GetProperty("selectedSizeIndex",flags);
        int previous=(int)selected.GetValue(window); SessionState.SetInt("semari.layout.previousSize",previous);
        var kind=gv.GetProperty("currentSizeGroupType",flags).GetValue(null);
        var sizesType=asm.GetType("UnityEditor.GameViewSizes"); var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group=sizesType.GetMethod("GetGroup",flags).Invoke(singleton,new object[]{kind}); var gt=group.GetType();
        int total=(int)gt.GetMethod("GetTotalCount",flags).Invoke(group,null);
        var type=asm.GetType("UnityEditor.GameViewSizeType"); var size=Activator.CreateInstance(asm.GetType("UnityEditor.GameViewSize"),new object[]{Enum.ToObject(type,1),1280,720,"Semari temporary"});
        gt.GetMethod("AddCustomSize",flags).Invoke(group,new object[]{size}); SessionState.SetInt("semari.layout.customTotal",total);
        selected.SetValue(window,total); return "selected="+total+" previous="+previous;
    }
    /// <summary>[기능]: 검증 화면 크기를 조정한다. [작성자]: 윤승종</summary>
    public static string RestoreSize()
    {
        var asm=typeof(EditorWindow).Assembly; var gv=asm.GetType("UnityEditor.GameView");
        var flags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
        var window=Resources.FindObjectsOfTypeAll(gv)[0]; var selected=gv.GetProperty("selectedSizeIndex",flags);
        int previous=SessionState.GetInt("semari.layout.previousSize",-1); int total=SessionState.GetInt("semari.layout.customTotal",-1);
        if (previous < 0 || total < 0) throw new InvalidOperationException("No recorded size");
        selected.SetValue(window,previous);
        var kind=gv.GetProperty("currentSizeGroupType",flags).GetValue(null); var st=asm.GetType("UnityEditor.GameViewSizes");
        var singleton=typeof(ScriptableSingleton<>).MakeGenericType(st).GetProperty("instance").GetValue(null);
        var group=st.GetMethod("GetGroup",flags).Invoke(singleton,new object[]{kind}); var gt=group.GetType();
        gt.GetMethod("RemoveCustomSize",flags).Invoke(group,new object[]{total});
        SessionState.EraseInt("semari.layout.previousSize"); SessionState.EraseInt("semari.layout.customTotal"); return "restored="+previous;
    }
    /// <summary>[기능]: 임시 해상도를 제거한다. [작성자]: 윤승종</summary>
    public static string RemoveTemporarySize()
    {
        var asm=typeof(EditorWindow).Assembly; var gv=asm.GetType("UnityEditor.GameView");
        var flags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
        var kind=gv.GetProperty("currentSizeGroupType",flags).GetValue(null); var st=asm.GetType("UnityEditor.GameViewSizes");
        var singleton=typeof(ScriptableSingleton<>).MakeGenericType(st).GetProperty("instance").GetValue(null);
        var group=st.GetMethod("GetGroup",flags).Invoke(singleton,new object[]{kind}); var gt=group.GetType();
        int count=(int)gt.GetMethod("GetTotalCount",flags).Invoke(group,null);
        if (count != 9 || !(bool)gt.GetMethod("IsCustomSize",flags).Invoke(group,new object[]{8})) throw new InvalidOperationException("Size list changed");
        gt.GetMethod("RemoveCustomSize",flags).Invoke(group,new object[]{8}); return "removed temporary";
    }
    /// <summary>[기능]: 설정 모달 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string AuditSettingsOpen()
    {
        var fields = new SerializedObject(GameObject.Find("SemariLayoutFixture").GetComponent<LobbyView>());
        GameObject modal=(GameObject)fields.FindProperty("m_settingsPanel").objectReferenceValue;
        Button underlying=(Button)fields.FindProperty("m_settingsButton").objectReferenceValue;
        var data=new PointerEventData(EventSystem.current){position=ScreenRect((RectTransform)underlying.transform).center,button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        bool blocked=hits.Count>0 && hits[0].gameObject.transform.IsChildOf(modal.transform);
        Button close=(Button)fields.FindProperty("m_settingsCloseButton").objectReferenceValue;
        data.position=ScreenRect((RectTransform)close.transform).center; hits.Clear(); EventSystem.current.RaycastAll(data,hits);
        if (hits.Count>0) ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        return "blocked="+blocked+" closed="+!modal.activeInHierarchy;
    }
    /// <summary>[기능]: 모달 입력 대상을 검증한다. [작성자]: 윤승종</summary>
    public static string AuditInput()
    {
        var fields=new SerializedObject(GameObject.Find("SemariLayoutFixture").GetComponent<LobbyView>());
        var input=(TMP_InputField)fields.FindProperty("m_roomCodeInput").objectReferenceValue;
        var data=new PointerEventData(EventSystem.current){position=ScreenRect((RectTransform)input.transform).center,button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        bool target=hits.Count>0 && hits[0].gameObject.transform.IsChildOf(input.transform);
        if (hits.Count>0) ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        return "screen="+Screen.width+"x"+Screen.height+" inputHit="+target+" interactable="+input.IsInteractable();
    }
    /// <summary>[기능]: 카드 상태를 검증한다. [작성자]: 윤승종</summary>
    public static string UpdateLongNames()
    {
        LobbyView view=GameObject.Find("SemariLayoutFixture").GetComponent<LobbyView>();
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=(LobbyViewModel)typeof(LobbyView).GetField("m_viewModel",flags).GetValue(view);
        var lobby=(FakeLobbyPort)typeof(LobbyViewModel).GetField("m_lobbyPort",flags).GetValue(vm);
        string longName="WWWWWWWWWWWWWWWW";
        lobby.PublishSnapshot(new LobbySnapshot(2,LobbyStage.Lobby,1,
            new LobbySlot(1,Animal.Dog,true,longName,0),new LobbySlot(2,Animal.Cat,false,longName,0),
            new LobbySlot(3,Animal.Hamster,true,longName,0)));
        return "updated snapshot";
    }
    /// <summary>[기능]: 카드 상태를 검증한다. [작성자]: 윤승종</summary>
    public static string CheckCards()
    {
        var fields=new SerializedObject(GameObject.Find("SemariLayoutFixture").GetComponent<LobbyView>());
        var slots=fields.FindProperty("m_slotTexts"); var names=fields.FindProperty("m_cardNicknames");
        var ready=fields.FindProperty("m_cardReadyLabels"); var self=fields.FindProperty("m_cardSelfLabels");
        Canvas.ForceUpdateCanvases(); var issues=new List<string>();
        for (int i=0;i<3;i++)
        {
            var a=(TMP_Text)slots.GetArrayElementAtIndex(i).objectReferenceValue;
            var n=(TMP_Text)names.GetArrayElementAtIndex(i).objectReferenceValue;
            var r=(TMP_Text)ready.GetArrayElementAtIndex(i).objectReferenceValue;
            var me=(TMP_Text)self.GetArrayElementAtIndex(i).objectReferenceValue;
            n.ForceMeshUpdate();
            if (n.text != "WWWWWWWWWWWWWWWW" || n.isTextOverflowing || n.textInfo.characterCount != 16) issues.Add("nickname:"+i);
            if (r.gameObject.activeSelf != (i!=1) || me.gameObject.activeSelf != (i==0)) issues.Add("state:"+i);
            if (a.text.Contains("READY") || a.text.Contains("?") || a.text.Contains("WWWW")) issues.Add("mixed:"+i);
        }
        return "screen="+Screen.width+"x"+Screen.height+" issues="+string.Join(",",issues);
    }
    /// <summary>[기능]: 로컬 슬롯 변경을 검증한다. [작성자]: 윤승종</summary>
    public static string LocalSecond()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponent<LobbyView>();
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=(LobbyViewModel)typeof(LobbyView).GetField("m_viewModel",flags).GetValue(view);
        var lobby=(FakeLobbyPort)typeof(LobbyViewModel).GetField("m_lobbyPort",flags).GetValue(vm);
        lobby.LocalPlayerId=2;
        lobby.PublishSnapshot(new LobbySnapshot(3,LobbyStage.Lobby,1,new LobbySlot(1,Animal.Dog,true,"Alice",0),new LobbySlot(2,Animal.Cat,false,"Bob",0),new LobbySlot(3,Animal.Hamster,true,"Carol",0)));
        var f=new SerializedObject(view); var names=f.FindProperty("m_cardNicknames"); var selves=f.FindProperty("m_cardSelfLabels");
        var edit=(Button)f.FindProperty("m_nicknameButton").objectReferenceValue;
        var parent=((TMP_Text)names.GetArrayElementAtIndex(1).objectReferenceValue).transform.parent;
        bool valid=edit.transform.parent==parent && !((TMP_Text)selves.GetArrayElementAtIndex(0).objectReferenceValue).gameObject.activeSelf && ((TMP_Text)selves.GetArrayElementAtIndex(1).objectReferenceValue).gameObject.activeSelf;
        return "localSecond="+valid;
    }
    /// <summary>[기능]: 로컬 슬롯 변경을 검증한다. [작성자]: 윤승종</summary>
    public static string EditButtonHit()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponent<LobbyView>(); var f=new SerializedObject(view);
        var edit=(Button)f.FindProperty("m_nicknameButton").objectReferenceValue;
        var data=new PointerEventData(EventSystem.current){position=ScreenRect((RectTransform)edit.transform).center,button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        return "hit="+(hits.Count>0 && hits[0].gameObject.transform.IsChildOf(edit.transform))+" interactable="+edit.IsInteractable();
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string StageFixture()
    {
        GameObject root=GameObject.Find("SemariLayoutFixture"); var lobbyView=root.GetComponent<LobbyView>();
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var lobbyVm=(LobbyViewModel)typeof(LobbyView).GetField("m_viewModel",flags).GetValue(lobbyView);
        var port=(FakeLobbyPort)typeof(LobbyViewModel).GetField("m_lobbyPort",flags).GetValue(lobbyVm);
        var stage=root.GetComponentInChildren<StageSelectionView>(true); var local=new FakeLocalUiStatePort(); local.MarkCleared(1);
        stage.enabled=true; stage.Construct(new StageSelectionViewModel(port,new StageFixturePort(),local));
        port.PublishSnapshot(new LobbySnapshot(4,LobbyStage.StageSelection,1,new LobbySlot(1,Animal.Dog,true,"Alice",1),new LobbySlot(2,Animal.Cat,true,"Bob",1),new LobbySlot(3,Animal.Hamster,true,"Carol",1)));
        return "fake stage selection with three votes and local clear";
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string StageAudit()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true);
        var fields=new SerializedObject(view); var scroll=(ScrollRect)fields.FindProperty("m_scroll").objectReferenceValue;
        Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        int active=0; foreach(Transform child in scroll.content) if(child.gameObject.activeSelf) active++;
        float top=scroll.content.anchoredPosition.y; scroll.verticalNormalizedPosition=0; Canvas.ForceUpdateCanvases();
        float bottom=scroll.content.anchoredPosition.y;
        return "screen="+Screen.width+"x"+Screen.height+" rows="+active+" top="+top+" bottom="+bottom+" moved="+(bottom>top);
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string StageTop()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true);
        var fields=new SerializedObject(view); ((ScrollRect)fields.FindProperty("m_scroll").objectReferenceValue).verticalNormalizedPosition=1;
        return "top";
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string LoadingZero() { return LoadingFixture(0f,0,true); }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string LoadingPartial() { return LoadingFixture(.55f,1,true); }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string LoadingFull() { return LoadingFixture(1f,2,true); }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string LoadingDone() { return LoadingFixture(1f,3,false); }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    private static string LoadingFixture(float progress,int ready,bool waiting)
    {
        GameObject old=GameObject.Find("LoadingFixture"); if(old!=null) UnityEngine.Object.DestroyImmediate(old);
        GameObject prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Semari/Prefabs/SemariRootLifetimeScope.prefab");
        Transform template=prefab.transform.Find("LoadingOverlay261105");
        GameObject clone=UnityEngine.Object.Instantiate(template.gameObject); clone.name="LoadingFixture";
        var port=new FakeLoadingStatusPort(); port.Publish(new LoadingStatus(1,1,progress,ready,waiting,false));
        clone.GetComponent<LoadingOverlayView>().Construct(new LoadingOverlayViewModel(port));
        var fields=new SerializedObject(clone.GetComponent<LoadingOverlayView>());
        var panel=(GameObject)fields.FindProperty("m_panel").objectReferenceValue;
        var fill=(Image)fields.FindProperty("m_progress").objectReferenceValue;
        return "waiting="+panel.activeSelf+" fill="+fill.fillAmount+" ready="+ready;
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string PrepareLevel()
    {
        if(EditorSceneManager.sceneCount!=1) throw new InvalidOperationException("scene count");
        Scene title=SceneManager.GetActiveScene(); if(title.isDirty || title.path!="Assets/_Game/Scenes/TitleScene.unity") throw new InvalidOperationException("title dirty");
        Scene source=EditorSceneManager.OpenScene("Assets/_Game/Semari/Scenes/Semari_Level01.unity",OpenSceneMode.Additive);
        try
        {
            LevelHudView view=null; foreach(GameObject root in source.GetRootGameObjects()) { var item=root.GetComponentInChildren<LevelHudView>(true); if(item!=null) view=item; }
            if(view==null) throw new InvalidOperationException("HUD missing");
            Scene fixture=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            GameObject clone=UnityEngine.Object.Instantiate(view.gameObject); clone.name="SemariLevelFixture"; SceneManager.MoveGameObjectToScene(clone,fixture);
            foreach(MonoBehaviour component in clone.GetComponentsInChildren<MonoBehaviour>(true)) { string ns=component.GetType().Namespace??""; if(!ns.StartsWith("UnityEngine.UI")&&!ns.StartsWith("TMPro")) component.enabled=false; }
            GameObject camera=new GameObject("Fixture Camera",typeof(Camera)); camera.GetComponent<Camera>().backgroundColor=new Color(.12f,.12f,.14f); camera.GetComponent<Camera>().clearFlags=CameraClearFlags.SolidColor; SceneManager.MoveGameObjectToScene(camera,fixture);
            GameObject events=new GameObject("Fixture Events",typeof(EventSystem),typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule)); SceneManager.MoveGameObjectToScene(events,fixture);
            SceneManager.SetActiveScene(fixture);
        }
        finally { EditorSceneManager.CloseScene(source,true); }
        EditorSceneManager.CloseScene(title,true); return "isolated level fixture";
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string HudFixture()
    {
        GameObject root=GameObject.Find("SemariLevelFixture"); var view=root.GetComponent<LevelHudView>();
        var coordinator=new SessionCoordinator(); coordinator.TryBeginConnect(); coordinator.CompleteConnect(true); coordinator.EnterLevel();
        var lobby=new FakeLobbyPort{LocalPlayerId=1}; lobby.PublishSnapshot(new LobbySnapshot(1,LobbyStage.InLevel,1,new LobbySlot(1,Animal.Dog,true),new LobbySlot(2,Animal.Cat,true),new LobbySlot(3,Animal.Hamster,true),1,default));
        var state=new FakeLevelStatePort(); state.Publish(new LevelSnapshot(LevelPhase.Playing,false,0,0,0,AbortReason.None));
        var session=new FakeSessionPort(); var local=new FakeLocalUiStatePort(); var emoji=new FakeEmojiPort();
        var vm=new LevelHudViewModel(state,lobby,new LevelSessionUseCase(coordinator,state,new LeaveSessionUseCase(coordinator,session)),coordinator,new FakeLevelFlowPort(),emoji,local);
        view.Construct(vm); view.enabled=true; vm.PublishCurrent(); return "fake playing HUD";
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string HudFirstAndEmoji()
    {
        var view=GameObject.Find("SemariLevelFixture").GetComponent<LevelHudView>(); var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=(LevelHudViewModel)typeof(LevelHudView).GetField("m_viewModel",flags).GetValue(view);
        vm.SelectCameraMode(CameraMode.FirstPerson); vm.UseEmoji(EmojiKind.UpArrow);
        var fields=new SerializedObject(view); var portrait=(GameObject)fields.FindProperty("m_firstPersonPortrait").objectReferenceValue;
        var buttons=fields.FindProperty("m_emojiButtons"); var selected=(Button)buttons.GetArrayElementAtIndex(2).objectReferenceValue;
        return "portrait="+portrait.activeSelf+" selectedColor="+selected.image.color;
    }
    /// <summary>[기능]: 스테이지 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string HudThird()
    {
        var view=GameObject.Find("SemariLevelFixture").GetComponent<LevelHudView>(); var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=(LevelHudViewModel)typeof(LevelHudView).GetField("m_viewModel",flags).GetValue(view); vm.SelectCameraMode(CameraMode.ThirdPerson);
        var fields=new SerializedObject(view); return "portrait="+((GameObject)fields.FindProperty("m_firstPersonPortrait").objectReferenceValue).activeSelf;
    }
    /// <summary>[기능]: 스테이지 행 경계를 확인한다. [작성자]: 윤승종</summary>
    public static string StageMetrics()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true); var f=new SerializedObject(view);
        var scroll=(ScrollRect)f.FindProperty("m_scroll").objectReferenceValue; scroll.verticalNormalizedPosition=1; Canvas.ForceUpdateCanvases(); LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        Transform row=null; foreach(Transform child in scroll.content) if(child.gameObject.activeSelf){row=child;break;}
        var layout=scroll.content.GetComponent<VerticalLayoutGroup>(); var result="viewport="+ScreenRect(scroll.viewport)+" content="+ScreenRect(scroll.content)+" row="+ScreenRect((RectTransform)row)+" control="+layout.childControlWidth;
        foreach(Transform child in row) if(child.name.StartsWith("투표")) result+=" "+child.name+":"+ScreenRect((RectTransform)child);
        return result;
    }
    /// <summary>[기능]: 선택 화면을 검증한다. [작성자]: 윤승종</summary>
    private sealed class StageFixturePort : ILobbyUiPort
    {
        public int Count;
    /// <summary>[기능]: 선택 화면을 검증한다. [작성자]: 윤승종</summary>
        public void RequestNickname(string value) { }
    /// <summary>[기능]: 선택 화면을 검증한다. [작성자]: 윤승종</summary>
        public void RequestSwap(int id,int revision) { }
    /// <summary>[기능]: 선택 화면을 검증한다. [작성자]: 윤승종</summary>
        public void ReplySwap(uint id,bool accept) { }
    /// <summary>[기능]: 선택 화면을 검증한다. [작성자]: 윤승종</summary>
        public void RequestStageVote(ushort id) { Count++; }
    }
    /// <summary>[기능]: 선택 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string StageClick()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true); var f=new SerializedObject(view);
        var scroll=(ScrollRect)f.FindProperty("m_scroll").objectReferenceValue; scroll.verticalNormalizedPosition=1; Canvas.ForceUpdateCanvases();
        Button row=null; foreach(Transform child in scroll.content) if(child.gameObject.activeSelf){row=child.GetComponent<Button>();break;}
        var data=new PointerEventData(EventSystem.current){position=ScreenRect((RectTransform)row.transform).center,button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        if(hits.Count>0) ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=typeof(StageSelectionView).GetField("m_viewModel",flags).GetValue(view);
        var ui=vm.GetType().GetField("m_ui",flags).GetValue(vm);
        return "hit="+(hits.Count>0 && hits[0].gameObject.transform.IsChildOf(row.transform))+" calls="+ui.GetType().GetField("Count").GetValue(ui);
    }
    /// <summary>[기능]: 선택 화면을 검증한다. [작성자]: 윤승종</summary>
    public static string StageLong()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true);
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=typeof(StageSelectionView).GetField("m_viewModel",flags).GetValue(view);
        var stages=new List<StageDefinition>();
        for(ushort i=1;i<=7;i++) stages.Add(new StageDefinition(i,i==1?"Very long stage title WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW":("Stage "+i),"", "",i==1));
        vm.GetType().GetField("m_catalog",flags).SetValue(vm,new StageCatalog(stages));
        var lobby=(FakeLobbyPort)vm.GetType().GetField("m_lobby",flags).GetValue(vm); lobby.PublishSnapshot(lobby.Current);
        var fields=new SerializedObject(view); var scroll=(ScrollRect)fields.FindProperty("m_scroll").objectReferenceValue;
        foreach(Transform row in scroll.content) if(row.gameObject.activeSelf){var text=row.GetComponentInChildren<TMP_Text>();text.ForceMeshUpdate();return "longTextOverflow="+text.isTextOverflowing+" rendered="+text.text;}
        return "no row";
    }
    /// <summary>[기능]: 스크롤 마지막 행을 확인한다. [작성자]: 윤승종</summary>
    public static string StageBottomCheck()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true); var f=new SerializedObject(view);
        var scroll=(ScrollRect)f.FindProperty("m_scroll").objectReferenceValue; Transform last=null;
        foreach(Transform item in scroll.content) if(item.gameObject.activeSelf) last=item;
        Rect viewport=ScreenRect(scroll.viewport); Rect row=ScreenRect((RectTransform)last);
        return "screen="+Screen.width+"x"+Screen.height+" bottomVisible="+(row.yMin>=viewport.yMin-1 && row.yMax<=viewport.yMax+1)+" row="+row+" viewport="+viewport;
    }
    /// <summary>[기능]: HUD 입력과 배치를 검증한다. [작성자]: 윤승종</summary>
    public static string HudAudit()
    {
        GameObject root=GameObject.Find("SemariLevelFixture"); Canvas.ForceUpdateCanvases();
        var issues=new List<string>(); var buttons=root.GetComponentsInChildren<Button>(false);
        for(int i=0;i<buttons.Length;i++)
        {
            Rect a=ScreenRect((RectTransform)buttons[i].transform);
            if(a.xMin < -1 || a.yMin < -1 || a.xMax > Screen.width+1 || a.yMax > Screen.height+1) issues.Add("bounds:"+buttons[i].name);
            for(int j=i+1;j<buttons.Length;j++) if(a.Overlaps(ScreenRect((RectTransform)buttons[j].transform))) issues.Add("overlap:"+buttons[i].name+":"+buttons[j].name);
        }
        foreach(var text in root.GetComponentsInChildren<TMP_Text>(false)){text.ForceMeshUpdate();if(text.isTextOverflowing) issues.Add("text:"+text.name);}
        return "screen="+Screen.width+"x"+Screen.height+" buttons="+buttons.Length+" issues="+string.Join(",",issues);
    }
    /// <summary>[기능]: HUD 입력과 배치를 검증한다. [작성자]: 윤승종</summary>
    public static string HudClickFirst() { return ClickHud("m_firstPersonButton",-1); }
    /// <summary>[기능]: HUD 입력과 배치를 검증한다. [작성자]: 윤승종</summary>
    public static string HudClickEmoji() { return ClickHud("m_emojiButtons",2); }
    /// <summary>[기능]: HUD 입력과 배치를 검증한다. [작성자]: 윤승종</summary>
    private static string ClickHud(string name,int index)
    {
        var view=GameObject.Find("SemariLevelFixture").GetComponent<LevelHudView>(); var f=new SerializedObject(view); var p=f.FindProperty(name);
        Button button=(Button)(index<0?p.objectReferenceValue:p.GetArrayElementAtIndex(index).objectReferenceValue);
        var data=new PointerEventData(EventSystem.current){position=ScreenRect((RectTransform)button.transform).center,button=PointerEventData.InputButton.Left};
        var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
        bool hit=hits.Count>0 && hits[0].gameObject.transform.IsChildOf(button.transform);
        if(hit) ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=(LevelHudViewModel)typeof(LevelHudView).GetField("m_viewModel",flags).GetValue(view);
        var emoji=(FakeEmojiPort)typeof(LevelHudViewModel).GetField("m_emoji",flags).GetValue(vm);
        return "hit="+hit+" portrait="+((GameObject)f.FindProperty("m_firstPersonPortrait").objectReferenceValue).activeSelf+" emojiCount="+emoji.Count+" color="+button.image.color;
    }
    /// <summary>[기능]: 로딩 경계를 검증한다. [작성자]: 윤승종</summary>
    public static string LoadingAudit()
    {
        var view=GameObject.Find("LoadingFixture").GetComponent<LoadingOverlayView>(); var f=new SerializedObject(view);
        var panel=(GameObject)f.FindProperty("m_panel").objectReferenceValue; var fill=(Image)f.FindProperty("m_progress").objectReferenceValue;
        Canvas.ForceUpdateCanvases(); Rect screen=ScreenRect((RectTransform)panel.transform); Rect track=ScreenRect((RectTransform)fill.transform.parent);
        var issues=new List<string>(); if(screen.xMin < -1 || screen.yMin < -1 || screen.xMax > Screen.width+1 || screen.yMax > Screen.height+1) issues.Add("panelBounds");
        if(track.xMin < 0 || track.xMax>Screen.width || track.yMin < 0 || track.yMax>Screen.height || track.center.y>Screen.height*.3f) issues.Add("trackBounds");
        foreach(var label in panel.GetComponentsInChildren<TMP_Text>(true)){label.ForceMeshUpdate();if(label.isTextOverflowing) issues.Add("text:"+label.name);}
        return "screen="+Screen.width+"x"+Screen.height+" panel="+screen+" track="+track+" fill="+fill.fillAmount+" issues="+string.Join(",",issues);
    }
    /// <summary>[기능]: 화면 상태와 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string StageNoVote()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true); var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=typeof(StageSelectionView).GetField("m_viewModel",flags).GetValue(view); var lobby=(FakeLobbyPort)vm.GetType().GetField("m_lobby",flags).GetValue(vm);
        lobby.PublishSnapshot(new LobbySnapshot(5,LobbyStage.StageSelection,1,new LobbySlot(1,Animal.Dog,true,"Alice",0),new LobbySlot(2,Animal.Cat,true,"Bob",0),new LobbySlot(3,Animal.Hamster,true,"Carol",0)));
        var f=new SerializedObject(view); var scroll=(ScrollRect)f.FindProperty("m_scroll").objectReferenceValue;
        int active=0; foreach(Transform row in scroll.content) foreach(Transform child in row) if(child.name.StartsWith("투표") && child.gameObject.activeSelf) active++;
        return "activeVotes="+active;
    }
    /// <summary>[기능]: 화면 상태와 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string HudClickThird() { return ClickHud("m_thirdPersonButton",-1); }
    /// <summary>[기능]: 화면 상태와 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string HudClickAll()
    {
        var view=GameObject.Find("SemariLevelFixture").GetComponent<LevelHudView>(); var f=new SerializedObject(view);
        var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=(LevelHudViewModel)typeof(LevelHudView).GetField("m_viewModel",flags).GetValue(view);
        var emoji=(FakeEmojiPort)typeof(LevelHudViewModel).GetField("m_emoji",flags).GetValue(vm); int before=emoji.Count; int hitsCount=0;
        var arr=f.FindProperty("m_emojiButtons");
        for(int i=0;i<4;i++)
        {
            var button=(Button)arr.GetArrayElementAtIndex(i).objectReferenceValue;
            var data=new PointerEventData(EventSystem.current){position=ScreenRect((RectTransform)button.transform).center,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(data,hits);
            if(hits.Count>0 && hits[0].gameObject.transform.IsChildOf(button.transform)){hitsCount++;ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);}
        }
        return "hits="+hitsCount+" requests="+(emoji.Count-before);
    }
    /// <summary>[기능]: 화면 상태와 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string HudLong()
    {
        var view=GameObject.Find("SemariLevelFixture").GetComponent<LevelHudView>(); var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=(LevelHudViewModel)typeof(LevelHudView).GetField("m_viewModel",flags).GetValue(view);
        var catalog=new StageCatalog(new[]{new StageDefinition(1,"Long stage title WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW","Hint WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW","Semari_Level01",true)});
        typeof(LevelHudViewModel).GetField("m_catalog",flags).SetValue(vm,catalog); vm.PublishCurrent();
        var f=new SerializedObject(view); var label=(TMP_Text)f.FindProperty("m_objectiveText").objectReferenceValue; label.ForceMeshUpdate();
        return "overflow="+label.isTextOverflowing+" text="+label.text;
    }
    /// <summary>[기능]: 화면 상태와 입력을 검증한다. [작성자]: 윤승종</summary>
    public static string HudTextAudit()
    {
        GameObject root=GameObject.Find("SemariLevelFixture"); Canvas.ForceUpdateCanvases();
        var labels=new List<TMP_Text>(); foreach(var t in root.GetComponentsInChildren<TMP_Text>(false)) if(!string.IsNullOrWhiteSpace(t.text)) labels.Add(t);
        var issues=new List<string>();
        for(int i=0;i<labels.Count;i++)
        {
            labels[i].ForceMeshUpdate(); Rect a=ScreenRect(labels[i].rectTransform);
            if(labels[i].isTextOverflowing) issues.Add("overflow:"+labels[i].name);
            if(a.xMin < -1 || a.yMin < -1 || a.xMax>Screen.width+1 || a.yMax>Screen.height+1) issues.Add("bounds:"+labels[i].name);
            for(int j=i+1;j<labels.Count;j++) if(a.Overlaps(ScreenRect(labels[j].rectTransform))) issues.Add("overlap:"+labels[i].name+":"+labels[j].name);
        }
        return "screen="+Screen.width+"x"+Screen.height+" texts="+labels.Count+" issues="+string.Join(",",issues);
    }
    /// <summary>[기능]: 선택 표시 상태를 검증한다. [작성자]: 윤승종</summary>
    public static string StageMixed()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true); var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=typeof(StageSelectionView).GetField("m_viewModel",flags).GetValue(view); var lobby=(FakeLobbyPort)vm.GetType().GetField("m_lobby",flags).GetValue(vm);
        lobby.PublishSnapshot(new LobbySnapshot(6,LobbyStage.StageSelection,1,new LobbySlot(1,Animal.Dog,true,"Alice",0),new LobbySlot(2,Animal.Cat,true,"Bob",1),new LobbySlot(3,Animal.Hamster,true,"Carol",1)));
        var f=new SerializedObject(view); var scroll=(ScrollRect)f.FindProperty("m_scroll").objectReferenceValue; scroll.verticalNormalizedPosition=1; Canvas.ForceUpdateCanvases();
        Transform row=null; foreach(Transform child in scroll.content) if(child.gameObject.activeSelf){row=child;break;}
        var icons=new List<Rect>(); foreach(Transform child in row) if(child.name.StartsWith("투표") && child.gameObject.activeSelf) icons.Add(ScreenRect((RectTransform)child));
        Rect r=ScreenRect((RectTransform)row); bool flush=icons.Count==2 && Math.Abs(icons[1].xMax-(r.xMax-8*Screen.width/1920f))<2;
        bool spaced=icons.Count==2 && icons[1].xMin>=icons[0].xMax && icons[1].xMin-icons[0].xMax < 8*Screen.width/1920f;
        return "icons="+icons.Count+" flush="+flush+" compact="+spaced;
    }
    /// <summary>[기능]: 선택 표시 상태를 검증한다. [작성자]: 윤승종</summary>
    public static string StageNoClear()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true); var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var vm=typeof(StageSelectionView).GetField("m_viewModel",flags).GetValue(view); vm.GetType().GetField("m_local",flags).SetValue(vm,new FakeLocalUiStatePort());
        var lobby=(FakeLobbyPort)vm.GetType().GetField("m_lobby",flags).GetValue(vm); lobby.PublishSnapshot(lobby.Current);
        var f=new SerializedObject(view); var scroll=(ScrollRect)f.FindProperty("m_scroll").objectReferenceValue;
        foreach(Transform row in scroll.content) if(row.gameObject.activeSelf) { var star=row.Find("클리어 별"); return "starVisible="+star.gameObject.activeSelf; }
        return "no row";
    }
    /// <summary>[기능]: 선택 표시 상태를 검증한다. [작성자]: 윤승종</summary>
    public static string StageTextAudit()
    {
        var view=GameObject.Find("SemariLayoutFixture").GetComponentInChildren<StageSelectionView>(true); var f=new SerializedObject(view);
        var scroll=(ScrollRect)f.FindProperty("m_scroll").objectReferenceValue; scroll.verticalNormalizedPosition=1; Canvas.ForceUpdateCanvases();
        Transform row=null; foreach(Transform child in scroll.content) if(child.gameObject.activeSelf){row=child;break;}
        var labels=row.GetComponentsInChildren<TMP_Text>(false); var issues=new List<string>();
        for(int i=0;i<labels.Length;i++){labels[i].ForceMeshUpdate();if(labels[i].isTextOverflowing) issues.Add("overflow:"+labels[i].name);for(int j=i+1;j<labels.Length;j++)if(ScreenRect(labels[i].rectTransform).Overlaps(ScreenRect(labels[j].rectTransform)))issues.Add("overlap:"+labels[i].name+":"+labels[j].name);}
        return "screen="+Screen.width+"x"+Screen.height+" texts="+labels.Length+" issues="+string.Join(",",issues);
    }
    /// <summary>[기능]: 임시 씬을 닫고 원래 TitleScene을 다시 연다. [작성자]: 윤승종</summary>
    public static string Restore()
    {
        if (Application.isPlaying) throw new InvalidOperationException("PlayMode 종료가 필요합니다.");
        Scene fixture = SceneManager.GetActiveScene();
        if (!string.IsNullOrEmpty(fixture.path)) throw new InvalidOperationException("임시 씬이 아닙니다.");
        Scene title = EditorSceneManager.OpenScene("Assets/_Game/Scenes/TitleScene.unity", OpenSceneMode.Additive);
        SceneManager.SetActiveScene(title);
        EditorSceneManager.CloseScene(fixture, true);
        return "TitleScene 복원";
    }
}
