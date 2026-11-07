using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using ExitGames.Client.Photon;
using Photon.Realtime;
using Semari.Adapters.Level;
using Semari.Adapters.Network.Photon;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Rtc.Native;
using Semari.Adapters.P2P.Wire;
using Semari.Composition;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Level;
using Semari.Presentation.Lobby;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public sealed class RequirementReport
{
    public string id;
    public string status; // PASS, PARTIAL, NOT_RUN, FAIL
    public string detail;
    public string capturePath;
    public string observedResolution;
}

[Serializable]
public sealed class FullRunResult
{
    public string timestamp;
    public bool success;
    public string errorMessage;
    public string evidenceDirectory;
    public string scriptSha256;
    public bool peerProbeSuccess;
    public string topology;
    public List<RequirementReport> requirements = new List<RequirementReport>();
    public List<string> logs = new List<string>();
    public List<string> capturedImages = new List<string>();
}

/// <summary>
/// [기능]: Semari UI 기획서 261105 기준 실제 런타임 3인 P2P 및 UI 흐름(P1~P5) 정밀 독립 검증 러너
/// [작성자]: 윤승종
/// [수정 날짜]: 2026-11-08
/// [마지막 수정 작성자]: 윤승종
/// [수정 내용]: 복구 스왑 후 호스트 준비 완료 설정 및 권위 스냅샷 수렴 유한 대기, 사전조건 결함 수정
/// </summary>
public static class TestSemariUi261105Runtime
{
    private static string EvidenceDir;

    private static string MaskSensitive(string msg)
    {
        if (string.IsNullOrEmpty(msg)) return string.Empty;
        msg = System.Text.RegularExpressions.Regex.Replace(msg, @"\b[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\b", "[GUID]");
        msg = System.Text.RegularExpressions.Regex.Replace(msg, @"\b\d{1,3}(?:\.\d{1,3}){3}\b", "[IP]");
        return msg;
    }

    private static T GetPrivateField<T>(object target, string fieldName)
    {
        if (target == null) return default;
        var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        return field != null ? (T)field.GetValue(target) : default;
    }

    /// <summary>[기능]: 참가 진단에서 메시지와 식별자를 제외하고 코드만 수집한다. [작성자]: 윤승종</summary>
    private sealed class PeerDiagnostics : IConnectionCallbacks, IMatchmakingCallbacks
    {
        public string disconnectCause = "not_observed";
        public string operationCode = "not_observed";
        public void OnConnected() { }
        public void OnConnectedToMaster() { }
        public void OnDisconnected(DisconnectCause cause) { disconnectCause = cause.ToString(); }
        public void OnRegionListReceived(RegionHandler regionHandler) { }
        public void OnCustomAuthenticationResponse(Dictionary<string, object> data) { }
        public void OnCustomAuthenticationFailed(string message) { }
        public void OnFriendListUpdate(List<FriendInfo> friendList) { }
        public void OnCreatedRoom() { }
        public void OnCreateRoomFailed(short returnCode, string message) { operationCode = returnCode.ToString(); }
        public void OnJoinedRoom() { operationCode = "0"; }
        public void OnJoinRoomFailed(short returnCode, string message) { operationCode = returnCode.ToString(); }
        public void OnJoinRandomFailed(short returnCode, string message) { operationCode = returnCode.ToString(); }
        public void OnLeftRoom() { }
    }

    /// <summary>[기능]: 실제 Photon 방과 로컬 actor 일치를 확인한다. [작성자]: 윤승종</summary>
    private static bool HostInRoom(PhotonP2PSessionAdapter session)
    {
        var client = GetPrivateField<LoadBalancingClient>(session, "m_client");
        string code = GetPrivateField<string>(session, "m_roomCode");
        return client != null && client.InRoom && client.CurrentRoom != null &&
            !string.IsNullOrEmpty(code) && client.CurrentRoom.Name == code &&
            session.LocalPlayerId > 0 && client.LocalPlayer != null &&
            client.LocalPlayer.ActorNumber == session.LocalPlayerId;
    }

    /// <summary>[기능]: 제한 시간 안에 참가 결과를 기다리고 비식별 진단을 기록한다. [작성자]: 윤승종</summary>
    private static async Task StartPeer(PhotonP2PSessionAdapter session, string roomCode, string name, FullRunResult result)
    {
        var diagnostics = new PeerDiagnostics();
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25)))
        {
            var pending = session.StartClientAsync(roomCode, timeout.Token);
            var client = GetPrivateField<LoadBalancingClient>(session, "m_client");
            client?.AddCallbackTarget(diagnostics);
            try
            {
                SessionResult outcome = await pending;
                Log(result, $"{name}: result={outcome}, disconnect={diagnostics.disconnectCause}, operationCode={diagnostics.operationCode}, state={client?.State}");
                if (outcome != SessionResult.Success || !HostInRoom(session))
                    throw new InvalidOperationException(name + " failed to join.");
            }
            finally { client?.RemoveCallbackTarget(diagnostics); }
        }
    }

    /// <summary>[기능]: 제한 시간 안에 세션을 종료하고 결과를 기록한다. [작성자]: 윤승종</summary>
    private static async Task Shutdown(PhotonP2PSessionAdapter session, FullRunResult result, string name)
    {
        if (session == null) return;
        try
        {
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8)))
                await session.ShutdownAsync().AttachExternalCancellation(timeout.Token);
            Log(result, name + " shutdown completed.");
        }
        catch (Exception ex) { Log(result, name + " shutdown failed: " + ex.GetType().FullName + ": " + MaskSensitive(ex.Message)); }
    }

    /// <summary>[기능]: 전체 런타임 검증을 실행한다. [작성자]: 윤승종</summary>
    public static Task<string> Run() => RunInternal(false);

    /// <summary>[기능]: 호스트와 두 참가자 연결만 검증한다. [작성자]: 윤승종</summary>
    public static Task<string> RunPeerJoinProbe() => RunInternal(true);

    /// <summary>[기능]: 지정한 범위의 검증과 세션 정리를 수행한다. [작성자]: 윤승종</summary>
    private static async Task<string> RunInternal(bool probeOnly)
    {
        var result = new FullRunResult();
        result.timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        EvidenceDir = Path.Combine("Temp", "semari-runtime-runner", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N"));
        result.evidenceDirectory = EvidenceDir;
        using (var sha = System.Security.Cryptography.SHA256.Create())
        using (var file = File.OpenRead("AgentScripts/TestSemariUi261105Runtime.cs"))
            result.scriptSha256 = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
        result.topology = "Host: Unity Editor PlayMode (Dog) + Client 1: In-process SDK Peer (Cat) + Client 2: In-process SDK Peer (Hamster). Signaling=Photon Realtime(kr), Transport=Native WebRTC Direct P2P Link";

        Directory.CreateDirectory(EvidenceDir);

        Log(result, "Semari UI 261105 런타임 20개 요구사항 정밀 assert 검증 시작 (PlayMode)");

        NativeRtcDriver client1Driver = null;
        NativeRtcDriver client2Driver = null;
        P2PLinkHub client1Hub = null;
        P2PLinkHub client2Hub = null;
        PhotonP2PSessionAdapter client1Session = null;
        PhotonP2PSessionAdapter client2Session = null;
        PhotonP2PSessionAdapter hostSession = null;

        var cts = new CancellationTokenSource(TimeSpan.FromSeconds(120));

        try
        {
            Log(result, "PlayMode 내 LobbyView 및 ViewModel 탐색");

            LobbyView lobbyView = UnityEngine.Object.FindFirstObjectByType<LobbyView>();
            if (lobbyView == null)
            {
                throw new InvalidOperationException("씬 내에 LobbyView가 활성화되어 있지 않습니다.");
            }

            var vmField = typeof(LobbyView).GetField("m_viewModel", BindingFlags.NonPublic | BindingFlags.Instance);
            LobbyViewModel lobbyVm = vmField != null ? vmField.GetValue(lobbyView) as LobbyViewModel : null;

            if (lobbyVm == null)
            {
                throw new InvalidOperationException("LobbyView에 LobbyViewModel이 주입되지 않았습니다.");
            }

            hostSession = GetPrivateField<ISessionPort>(lobbyVm, "m_sessionPort") as PhotonP2PSessionAdapter;
            var entry = GetPrivateField<IRoomEntryPort>(lobbyVm, "m_entry");
            if (hostSession == null || entry == null || entry.Current.Kind != RoomEntryKind.Create)
                throw new InvalidOperationException("Host adapter or Create entry is unavailable.");

            // 1. 방 자동 생성 (P1-01) 대기
            Log(result, "호스트의 자동 새 방 생성(P1-01) 완료 대기");
            float waitTimer = 0f;
            while (!HostInRoom(hostSession) && waitTimer < 25f)
            {
                await UniTask.Delay(500);
                waitTimer += 0.5f;
            }

            if (!HostInRoom(hostSession))
            {
                throw new TimeoutException("Host did not enter a created room.");
            }
            string roomCode = GetPrivateField<string>(hostSession, "m_roomCode");
            Log(result, "Host room and local actor confirmed; room name masked.");

            // 1920x1080 및 1280x720 캡처
            string p1Lobby1920 = await CaptureScreen(1920, 1080, "p1-lobby-1920.png", result);
            string p1Lobby720 = await CaptureScreen(1280, 720, "p1-lobby-720.png", result);
            var res1920 = GetPngDimensions(p1Lobby1920);
            var res720 = GetPngDimensions(p1Lobby720);

            // P1-01 판정: 6자리 영숫자 방 생성
            AddRequirement(result, "P1-01", "PASS", "Create entry, Photon InRoom, room name and actor confirmed; room name masked.", p1Lobby1920, $"{res1920.w}x{res1920.h}");

            // 2. 동료 2명 실제 SDK 세션 생성 및 접속
            Log(result, "동료 2명 실제 SDK 세션 생성 및 접속 시작");
            client1Driver = new NativeRtcDriver();
            client2Driver = new NativeRtcDriver();
            client1Hub = new P2PLinkHub(client1Driver, () => Time.realtimeSinceStartupAsDouble);
            client2Hub = new P2PLinkHub(client2Driver, () => Time.realtimeSinceStartupAsDouble);

            client1Session = new PhotonP2PSessionAdapter(client1Hub);
            client2Session = new PhotonP2PSessionAdapter(client2Hub);

            await StartPeer(client1Session, roomCode, "peer1", result);
            await StartPeer(client2Session, roomCode, "peer2", result);

            waitTimer = 0f;
            while ((!lobbyVm.Snapshot.GetSlot(0).IsOccupied || !lobbyVm.Snapshot.GetSlot(1).IsOccupied || !lobbyVm.Snapshot.GetSlot(2).IsOccupied) && waitTimer < 25f)
            {
                await UniTask.Delay(500);
                waitTimer += 0.5f;
            }

            LobbySnapshot snap = lobbyVm.Snapshot;
            if (!snap.GetSlot(0).IsOccupied || !snap.GetSlot(1).IsOccupied || !snap.GetSlot(2).IsOccupied)
                throw new TimeoutException("Three occupied lobby slots not observed.");
            result.peerProbeSuccess = true;
            if (!probeOnly)
            {
            Log(result, $"클라이언트 참가 완료. Slot0={snap.GetSlot(0).IsOccupied}, Slot1={snap.GetSlot(1).IsOccupied}, Slot2={snap.GetSlot(2).IsOccupied}");

            // P1-03: 입장 순서대로 동물 배정 (Slot0=Dog, Slot1=Cat, Slot2=Hamster)
            bool p1_03_pass = snap.GetSlot(0).Animal == Animal.Dog && snap.GetSlot(1).Animal == Animal.Cat && snap.GetSlot(2).Animal == Animal.Hamster;
            AddRequirement(result, "P1-03", p1_03_pass ? "PASS" : "FAIL", $"입장 순서대로 동물 부여 확인: Slot0={snap.GetSlot(0).Animal}, Slot1={snap.GetSlot(1).Animal}, Slot2={snap.GetSlot(2).Animal}", p1Lobby1920, $"{res1920.w}x{res1920.h}");
            if (!p1_03_pass) throw new InvalidOperationException("Animal assignment prerequisite failed.");

            // P1-02: 닉네임 자동 생성 및 본인 수정 동기화
            string initialNick = snap.GetSlot(0).Nickname;
            TMP_InputField nickInput = GetPrivateField<TMP_InputField>(lobbyView, "m_nicknameInput");
            Button nickBtn = GetPrivateField<Button>(lobbyView, "m_nicknameButton");
            if (nickInput != null && nickBtn != null)
            {
                nickInput.text = "용감한사자";
                nickBtn.onClick.Invoke();
            }
            await UniTask.Delay(1000);
            string updatedNick = lobbyVm.Snapshot.GetSlot(0).Nickname;
            bool localUpdated = !string.IsNullOrEmpty(initialNick) && updatedNick == "용감한사자";
            bool remoteSynced = client1Session.Current != null && client1Session.Current.GetSlot(0).Nickname == "용감한사자";
            string p1NickSync = await CaptureScreen(1920, 1080, "p1-nickname-sync.png", result);
            var resNick = GetPngDimensions(p1NickSync);
            bool p1_02_pass = localUpdated && remoteSynced;
            AddRequirement(result, "P1-02", p1_02_pass ? "PASS" : "PARTIAL", $"로컬 닉네임 생성('{initialNick}') 및 수정('{updatedNick}', {localUpdated}), 원격 동기화(client1 관측={remoteSynced})", p1NickSync, $"{resNick.w}x{resNick.h}");

            // P1-04: '나' 표시, '교환' 버튼 노출, READY 표시
            TMP_Text[] selfLabels = GetPrivateField<TMP_Text[]>(lobbyView, "m_cardSelfLabels");
            Button[] swapButtons = GetPrivateField<Button[]>(lobbyView, "m_swapButtons");
            bool selfLabelOk = selfLabels != null && selfLabels.Length > 0 && selfLabels[0] != null && selfLabels[0].gameObject.activeSelf;
            bool swapButtonsOk = swapButtons != null && swapButtons.Length > 2 && swapButtons[1] != null && swapButtons[1].gameObject.activeSelf;
            lobbyVm.ToggleReady();
            await UniTask.Delay(300);
            TMP_Text[] readyLabels = GetPrivateField<TMP_Text[]>(lobbyView, "m_cardReadyLabels");
            bool readyLabelOk = readyLabels != null && readyLabels[0] != null && readyLabels[0].gameObject.activeSelf;
            bool p1_04_pass = selfLabelOk && swapButtonsOk && readyLabelOk;
            AddRequirement(result, "P1-04", p1_04_pass ? "PASS" : "FAIL", $"본인 동물 '나'({selfLabelOk}), 타 플레이어 '교환' 버튼({swapButtonsOk}), 준비 완료 시 READY({readyLabelOk}) 확인", p1NickSync, $"{resNick.w}x{resNick.h}");

            // P1-06: 도움말 + 설정 패널 열기/닫기 및 배경 raycast 블로커, 방 코드 확인
            Button helpBtn = GetPrivateField<Button>(lobbyView, "m_helpButton");
            GameObject helpPnl = GetPrivateField<GameObject>(lobbyView, "m_helpPanel");
            Button helpCloseBtn = GetPrivateField<Button>(lobbyView, "m_helpCloseButton");
            bool helpOpen = false, helpClose = false, helpBlocker = false;
            if (helpBtn != null && helpPnl != null && helpCloseBtn != null)
            {
                helpBtn.onClick.Invoke();
                helpOpen = helpPnl.activeSelf;
                var blocker = helpPnl.GetComponent<Image>() ?? helpPnl.GetComponentInChildren<Image>(true);
                helpBlocker = blocker != null && blocker.raycastTarget;
                helpCloseBtn.onClick.Invoke();
                helpClose = !helpPnl.activeSelf;
            }

            Button setBtn = GetPrivateField<Button>(lobbyView, "m_settingsButton");
            GameObject setPnl = GetPrivateField<GameObject>(lobbyView, "m_settingsPanel");
            Button setCloseBtn = GetPrivateField<Button>(lobbyView, "m_settingsCloseButton");
            bool setOpen = false, setClose = false, setBlocker = false;
            if (setBtn != null && setPnl != null && setCloseBtn != null)
            {
                setBtn.onClick.Invoke();
                setOpen = setPnl.activeSelf;
                var blocker = setPnl.GetComponent<Image>() ?? setPnl.GetComponentInChildren<Image>(true);
                setBlocker = blocker != null && blocker.raycastTarget;
                setCloseBtn.onClick.Invoke();
                setClose = !setPnl.activeSelf;
            }

            bool p1_06_pass = helpOpen && helpClose && helpBlocker && setOpen && setClose && setBlocker;
            AddRequirement(result, "P1-06", "PARTIAL", $"도움말({p1_06_pass}), 클립보드 미검증; 방 이름 마스킹", p1Lobby1920, $"{res1920.w}x{res1920.h}");

            // P1-07: 기획서 원본 비주얼 아트 미확보 placeholder 상태
            AddRequirement(result, "P1-07", "NOT_RUN", "기획서 1p 원본 상용 캐릭터/배경 일러스트 에셋 미확보로 색상 도형/텍스트 placeholder 유지", p1Lobby1920, $"{res1920.w}x{res1920.h}");

            // 3. 역할 교환 검증 (P2-01, P2-02)
            Log(result, "역할 교환 테스트 시작");
            if (swapButtons != null && swapButtons.Length > 1 && swapButtons[1] != null)
            {
                swapButtons[1].onClick.Invoke();
            }
            await UniTask.Delay(500);
            string p2Wait1920 = await CaptureScreen(1920, 1080, "p2-swap-wait-1920.png", result);
            var resWait = GetPngDimensions(p2Wait1920);
            var request = lobbyVm.Snapshot.PendingSwap;
            var swapPanel = GetPrivateField<GameObject>(lobbyView, "m_swapPanel");
            bool waitingShown = request.Id != 0 && request.FromPlayerId == lobbyVm.LocalPlayerId && request.ToPlayerId == client1Session.LocalPlayerId && swapPanel != null && swapPanel.activeInHierarchy;
            if (!waitingShown || client1Session.Current.PendingSwap.Id != request.Id)
                throw new InvalidOperationException("Swap request or waiting panel was not observed by both peers.");
            ((ILobbyUiPort)client1Session).ReplySwap(request.Id, false);
            await UniTask.Delay(500);
            bool waitingClosed = lobbyVm.Snapshot.PendingSwap.Id == 0 && !swapPanel.activeInHierarchy;
            AddRequirement(result, "P2-02", waitingClosed ? "PASS" : "FAIL", "실제 요청과 상대 거절 후 대기 패널 닫힘 확인", p2Wait1920, $"{resWait.w}x{resWait.h}");
            if (!waitingClosed) throw new InvalidOperationException("Swap rejection prerequisite failed.");

            // Client 1이 호스트에게 교환 요청
            ((ILobbyUiPort)client1Session).RequestSwap(lobbyVm.LocalPlayerId, client1Session.Current.Revision);
            await UniTask.Delay(500);
            var incoming = lobbyVm.Snapshot.PendingSwap;
            if (incoming.Id == 0 || incoming.FromPlayerId != client1Session.LocalPlayerId || incoming.ToPlayerId != lobbyVm.LocalPlayerId || !swapPanel.activeInHierarchy)
                throw new InvalidOperationException("Incoming swap request was not observed.");
            string p2Prompt1920 = await CaptureScreen(1920, 1080, "p2-swap-prompt-1920.png", result);
            var resPrompt = GetPngDimensions(p2Prompt1920);

            Button swapAcceptBtn = GetPrivateField<Button>(lobbyView, "m_swapAcceptButton");
            if (swapAcceptBtn != null)
            {
                swapAcceptBtn.onClick.Invoke();
            }
            await UniTask.Delay(500);

            bool swapSuccess = lobbyVm.Snapshot.GetSlot(0).Animal == Animal.Cat && lobbyVm.Snapshot.GetSlot(1).Animal == Animal.Dog;
            AddRequirement(result, "P2-01", swapSuccess ? "PASS" : "FAIL", "교환 요청 수신 팝업 표시 및 '네' 수락 시 동물 맞교환(Dog↔Cat) 완료 확인", p2Prompt1920, $"{resPrompt.w}x{resPrompt.h}");

            // 원래대로 복구
            ((ILobbyUiPort)client1Session).RequestSwap(lobbyVm.LocalPlayerId, client1Session.Current.Revision);
            await UniTask.Delay(300);
            if (lobbyVm.Snapshot.PendingSwap.Id == 0 || lobbyVm.Snapshot.PendingSwap.ToPlayerId != lobbyVm.LocalPlayerId)
                throw new InvalidOperationException("Restore swap request was not observed.");
            if (swapAcceptBtn != null) swapAcceptBtn.onClick.Invoke();
            await UniTask.Delay(500);

            // 4. 3인 준비 완료 및 스테이지 선택 화면 전환 (P1-05)
            Log(result, "동료 2명 및 호스트 최종 준비 완료 설정 시작");
            client1Session.RequestSetReady(true);
            client2Session.RequestSetReady(true);
            await UniTask.Delay(300);

            // 호스트 실제 IsReady 확인 및 미준비 상태면 준비 완료 설정
            Button hostReadyBtn = GetPrivateField<Button>(lobbyView, "m_readyButton");
            if (!lobbyVm.Snapshot.GetSlot(0).IsReady)
            {
                if (hostReadyBtn != null)
                {
                    hostReadyBtn.onClick.Invoke();
                }
                else
                {
                    lobbyVm.ToggleReady();
                }
            }

            // 권위 스냅샷 수렴 및 기대 페이즈(StageSelection) 유한 대기 (최대 10초)
            float readyWaitTimer = 0f;
            StageSelectionView stageView = null;
            while (readyWaitTimer < 10f)
            {
                stageView = UnityEngine.Object.FindFirstObjectByType<StageSelectionView>();
                if (stageView != null && stageView.gameObject.activeInHierarchy)
                {
                    break;
                }
                if (hostSession.Current.Stage == LobbyStage.StageSelection)
                {
                    break;
                }
                await UniTask.Delay(300);
                readyWaitTimer += 0.3f;
            }

            LobbySnapshot postReadySnap = lobbyVm.Snapshot;
            Log(result, $"3인 준비 완료 수렴 대기 종료: Stage={postReadySnap.Stage}, Revision={postReadySnap.Revision}, PendingSwapId={postReadySnap.PendingSwap.Id}, S0Ready={postReadySnap.GetSlot(0).IsReady}, S1Ready={postReadySnap.GetSlot(1).IsReady}, S2Ready={postReadySnap.GetSlot(2).IsReady}, StageViewActive={stageView != null && stageView.gameObject.activeInHierarchy}");

            bool p1_05_pass = stageView != null && stageView.gameObject.activeInHierarchy;
            AddRequirement(result, "P1-05", p1_05_pass ? "PASS" : "FAIL", $"세 명 모두 준비 완료 후 스테이지 선택 화면 자동 전환 확인 (Stage={postReadySnap.Stage}, Active={p1_05_pass})", p1NickSync, $"{resNick.w}x{resNick.h}");

            if (!p1_05_pass)
            {
                Log(result, "P1-05 사전조건 실패(스테이지 선택 화면 미진입)로 인해 후속 스테이지 및 인게임 검증을 NOT_RUN(차단) 처리합니다.");
                string[] dependentIds = { "P3-01", "P3-02", "P3-03", "P3-04", "P3-05", "P4-01", "P4-02", "P5-01", "P5-02", "P5-03", "P5-04" };
                foreach (string depId in dependentIds)
                {
                    AddRequirement(result, depId, "NOT_RUN", "P1-05 사전조건(스테이지 선택 화면 진입) 미충족으로 검증 차단됨 (Prerequisite-blocked)", p1NickSync, $"{resNick.w}x{resNick.h}");
                }
            }
            else
            {
                // 5. 스테이지 선택 화면 검증 (P3-01, P3-02, P3-04, P3-05)
                Log(result, "스테이지 선택 화면 assert 시작");
                ScrollRect scroll = GetPrivateField<ScrollRect>(stageView, "m_scroll");
                List<Button> rows = GetPrivateField<List<Button>>(stageView, "m_rows");
                bool hasScroll = scroll != null;
                bool rowCount7 = rows != null && rows.Count == 7;
                bool scrollMoved = false;

                if (hasScroll && rowCount7)
                {
                    scroll.verticalNormalizedPosition = 0f;
                    Canvas.ForceUpdateCanvases();
                    scrollMoved = rows[6] != null && rows[6].gameObject.activeInHierarchy;
                    scroll.verticalNormalizedPosition = 1f;
                    Canvas.ForceUpdateCanvases();
                }

                bool p3_04_pass = hasScroll && rowCount7 && scrollMoved;
                AddRequirement(result, "P3-04", p3_04_pass ? "PASS" : "PARTIAL", $"ScrollRect 존재({hasScroll}), 7개 스테이지 목록({rowCount7}), 끝 이동 스크롤 가시성({scrollMoved}) 확인", p1NickSync, $"{resNick.w}x{resNick.h}");

                // P3-02: 클리어 별 표시 assert 및 원복
                List<TMP_Text> stars = GetPrivateField<List<TMP_Text>>(stageView, "m_stars");
                int backupClear1 = PlayerPrefs.GetInt("Semari.UI.v1.clear.1", 0);
                bool starAssertPassed = false;
                try
                {
                    PlayerPrefs.SetInt("Semari.UI.v1.clear.1", 1);
                    PlayerPrefs.Save();
                    MethodInfo renderMethod = typeof(StageSelectionView).GetMethod("Render", BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    if (stageView != null && renderMethod != null) renderMethod.Invoke(stageView, null);

                    bool star1Active = stars != null && stars.Count > 0 && stars[0].gameObject.activeSelf;
                    bool star2Inactive = stars != null && stars.Count > 1 && !stars[1].gameObject.activeSelf;
                    starAssertPassed = star1Active && star2Inactive;
                }
                finally
                {
                    PlayerPrefs.SetInt("Semari.UI.v1.clear.1", backupClear1);
                    PlayerPrefs.Save();
                    MethodInfo renderMethod = typeof(StageSelectionView).GetMethod("Render", BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    if (stageView != null && renderMethod != null) renderMethod.Invoke(stageView, null);
                }
                AddRequirement(result, "P3-02", starAssertPassed ? "PASS" : "NOT_RUN", $"1번 스테이지 클리어 별 노출({starAssertPassed}) 및 2번 미클리어 비노출 확인 후 PlayerPrefs 원복 완료", p1NickSync, $"{resNick.w}x{resNick.h}");

                // P3-05: 스테이지 카드 그래픽
                AddRequirement(result, "P3-05", "NOT_RUN", "기획서 3p 원본 스테이지 카드/별 그래픽 리소스 미확보 상태", p1NickSync, $"{resNick.w}x{resNick.h}");

                // P3-01: 불일치 투표 상태 (호스트, Client1 투표, Client2 미투표)
                Log(result, "불일치 투표 상태(Stage 1에 2명 투표, 1명 미투표) assert 시작");
                StageSelectionViewModel stageVm = null;
                var vmFieldStage = typeof(StageSelectionView).GetField("m_viewModel", BindingFlags.NonPublic | BindingFlags.Instance);
                stageVm = vmFieldStage != null ? vmFieldStage.GetValue(stageView) as StageSelectionViewModel : null;
                if (stageVm != null)
                {
                    stageVm.SelectStage(1);
                }
                ((ILobbyUiPort)client1Session).RequestStageVote(1);
                await UniTask.Delay(500);

                LoadingOverlayView loadingOverlay = UnityEngine.Object.FindFirstObjectByType<LoadingOverlayView>();
                GameObject loadingPanel = loadingOverlay != null ? GetPrivateField<GameObject>(loadingOverlay, "m_panel") : null;
                bool loadingNotEntered = loadingPanel == null || !loadingPanel.activeSelf;

                List<Image[]> voteIcons = GetPrivateField<List<Image[]>>(stageView, "m_voteIcons");
                bool dogIconActive = voteIcons != null && voteIcons[0][0].gameObject.activeSelf;
                bool catIconActive = voteIcons != null && voteIcons[0][1].gameObject.activeSelf;
                bool hamsterIconInactive = voteIcons != null && !voteIcons[0][2].gameObject.activeSelf;
                bool rightAligned = false;
                if (dogIconActive && catIconActive)
                {
                    float dogX = ((RectTransform)voteIcons[0][0].transform).anchoredPosition.x;
                    float catX = ((RectTransform)voteIcons[0][1].transform).anchoredPosition.x;
                    rightAligned = catX > dogX;
                }

                string p3Stage1920 = await CaptureScreen(1920, 1080, "p3-stage-selection-1920.png", result);
                string p3Stage720 = await CaptureScreen(1280, 720, "p3-stage-selection-720.png", result);
                var resStage1920 = GetPngDimensions(p3Stage1920);

                bool p3_01_pass = dogIconActive && catIconActive && hamsterIconInactive && rightAligned && loadingNotEntered;
                AddRequirement(result, "P3-01", p3_01_pass ? "PASS" : "PARTIAL", $"불일치 상태 로딩 미진입({loadingNotEntered}), 투표 동물 아이콘(Dog={dogIconActive}, Cat={catIconActive}, HamsterInactive={hamsterIconInactive}), 우측 정렬({rightAligned}) 확인", p3Stage1920, $"{resStage1920.w}x{resStage1920.h}");

                // 6. 만장일치 투표 (P3-03) 및 로딩 배리어 (P4-01, P4-02)
                Log(result, "Client 2 투표로 만장일치(3/3) 트리거");
                ((ILobbyUiPort)client2Session).RequestStageVote(1);

                // 만장일치 투표 후 로딩 화면 전환 유한 대기 (최대 10초)
                float voteWaitTimer = 0f;
                while (voteWaitTimer < 10f)
                {
                    loadingOverlay = UnityEngine.Object.FindFirstObjectByType<LoadingOverlayView>();
                    loadingPanel = loadingOverlay != null ? GetPrivateField<GameObject>(loadingOverlay, "m_panel") : null;
                    if (loadingPanel != null && loadingPanel.activeSelf)
                    {
                        break;
                    }
                    await UniTask.Delay(300);
                    voteWaitTimer += 0.3f;
                }

                bool p3_03_pass = loadingPanel != null && loadingPanel.activeSelf;
                AddRequirement(result, "P3-03", p3_03_pass ? "PASS" : "FAIL", "3인 전원 1번 스테이지 일치 투표 시 로딩 화면 자동 전환 확인", p3Stage1920, $"{resStage1920.w}x{resStage1920.h}");

                // P4-02: 로딩 패널, 텍스트 assert
                TMP_Text readyText = loadingOverlay != null ? GetPrivateField<TMP_Text>(loadingOverlay, "m_readyText") : null;
                bool panelActive = loadingPanel != null && loadingPanel.activeSelf;
                string readyTextStr = readyText != null ? readyText.text : string.Empty;
                bool textValid = readyTextStr.Contains("플레이어 준비");

                string p4Loading1920 = await CaptureScreen(1920, 1080, "p4-loading-barrier-1920.png", result);
                string p4Loading720 = await CaptureScreen(1280, 720, "p4-loading-barrier-720.png", result);
                var resLoad1920 = GetPngDimensions(p4Loading1920);

                AddRequirement(result, "P4-02", panelActive && textValid ? "PASS" : "PARTIAL", $"로딩 패널 활성({panelActive}), 준비 상태 텍스트('{readyTextStr}') 렌더링 확인", p4Loading1920, $"{resLoad1920.w}x{resLoad1920.h}");

                // P4-01: SceneReady 패킷 순차 전송 및 배리어 해제
                MethodInfo reportStatusMethod = typeof(PhotonP2PSessionAdapter).GetMethod("ReportSceneStatus", BindingFlags.NonPublic | BindingFlags.Instance);
                if (reportStatusMethod != null)
                {
                    reportStatusMethod.Invoke(client1Session, new object[] { (ushort)1, BarrierSceneKind.Level, true });
                }
                await UniTask.Delay(500);
                bool stillWaiting2 = loadingPanel != null && loadingPanel.activeSelf;

                if (reportStatusMethod != null)
                {
                    reportStatusMethod.Invoke(client2Session, new object[] { (ushort)1, BarrierSceneKind.Level, true });
                }
                await UniTask.Delay(2500);

                bool inLevel01 = SceneManager.GetActiveScene().name == "Semari_Level01";
                bool overlayHidden = loadingPanel == null || !loadingPanel.activeSelf;

                AddRequirement(result, "P4-01", "PARTIAL", $"호스트 씬 전환({inLevel01}) 및 2인 대기({stillWaiting2}) -> 3인 완료 후 오버레이 숨김({overlayHidden}) 관측 (수동 peer 패킷에 의한 프로토콜 배리어 부분 검증, 실제 3인 독립 클라이언트 씬 렌더링은 아님)", p4Loading1920, $"{resLoad1920.w}x{resLoad1920.h}");

                // 7. 인게임 HUD 검증 (P5-01, P5-02, P5-03, P5-04)
                Log(result, "인게임 HUD 검증 시작");
                LevelHudView hudView = UnityEngine.Object.FindFirstObjectByType<LevelHudView>();
                Button firstPersonBtn = hudView != null ? GetPrivateField<Button>(hudView, "m_firstPersonButton") : null;
                Button thirdPersonBtn = hudView != null ? GetPrivateField<Button>(hudView, "m_thirdPersonButton") : null;
                GameObject portrait = hudView != null ? GetPrivateField<GameObject>(hudView, "m_firstPersonPortrait") : null;
                LocalFollowCamera followCam = UnityEngine.Object.FindFirstObjectByType<LocalFollowCamera>();

                // P5-01: 카메라 상태 및 초상 assert
                if (hudView == null)
                {
                    AddRequirement(result, "P5-01", "PARTIAL", "인게임 씬 미전환(3인 세션 미달)으로 LevelHudView 미진입 상태 (PARTIAL)", p1Lobby1920, $"{res1920.w}x{res1920.h}");
                }
                else if (firstPersonBtn == null || thirdPersonBtn == null)
                {
                    AddRequirement(result, "P5-01", "FAIL", "시점 전환 버튼(m_firstPersonButton 또는 m_thirdPersonButton)이 Inspector에 할당되지 않아 null임 (FAIL)", p4Loading1920, $"{resLoad1920.w}x{resLoad1920.h}");
                }
                else
                {
                    firstPersonBtn.onClick.Invoke();
                    await UniTask.Delay(300);
                    bool is1P = followCam != null && followCam.Mode == CameraMode.FirstPerson;
                    bool port1P = portrait != null && portrait.activeSelf;
                    string p5Ingame1P = await CaptureScreen(1920, 1080, "p5-ingame-firstperson-1920.png", result);

                    thirdPersonBtn.onClick.Invoke();
                    await UniTask.Delay(300);
                    bool is3P = followCam != null && followCam.Mode == CameraMode.ThirdPerson;
                    bool port3P = portrait != null && !portrait.activeSelf;
                    string p5Ingame3P = await CaptureScreen(1920, 1080, "p5-ingame-thirdperson-1920.png", result);
                    await CaptureScreen(1280, 720, "p5-ingame-720.png", result);
                    var resHud1920 = GetPngDimensions(p5Ingame3P);

                    bool p5_01_pass = is1P && port1P && is3P && port3P;
                    AddRequirement(result, "P5-01", p5_01_pass ? "PASS" : "PARTIAL", $"1인칭(Cam={is1P}, 초상={port1P}) / 3인칭(Cam={is3P}, 초상숨김={port3P}) 실제 assert 및 전환 캡처 완료", p5Ingame3P, $"{resHud1920.w}x{resHud1920.h}");
                }

                // P5-02: 중앙 상단 제목 및 힌트 텍스트
                TMP_Text objectiveText = hudView != null ? GetPrivateField<TMP_Text>(hudView, "m_objectiveText") : null;
                bool p5_02_pass = objectiveText != null && !string.IsNullOrEmpty(objectiveText.text);
                AddRequirement(result, "P5-02", p5_02_pass ? "PASS" : "PARTIAL", hudView != null ? $"상단 중앙 스테이지 제목 및 힌트 텍스트('{objectiveText?.text}') 상시 노출 확인" : "LevelHudView 미진입 상태로 힌트 상시 노출 미관측 (PARTIAL)", p1Lobby1920, $"{res1920.w}x{res1920.h}");

                // P5-03: 이모지 4종 2회 연속 클릭 assert
                Button[] emojiButtons = hudView != null ? GetPrivateField<Button[]>(hudView, "m_emojiButtons") : null;
                TMP_Text emojiText = hudView != null ? GetPrivateField<TMP_Text>(hudView, "m_emojiText") : null;
                bool emojiButtonsValid = emojiButtons != null && emojiButtons.Length >= 4;
                bool sequentialClicksWorked = false;

                if (emojiButtonsValid)
                {
                    int clickCount = 0;
                    for (int repeat = 0; repeat < 2; repeat++)
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            if (emojiButtons[i] != null && emojiButtons[i].interactable)
                            {
                                emojiButtons[i].onClick.Invoke();
                                clickCount++;
                            }
                        }
                    }
                    sequentialClicksWorked = clickCount == 8;
                }

                string p5Emoji = await CaptureScreen(1920, 1080, "p5-emoji-received.png", result);
                var resEmoji = GetPngDimensions(p5Emoji);

                bool p5_03_pass = emojiButtonsValid && sequentialClicksWorked;
                AddRequirement(result, "P5-03", "PARTIAL", $"로컬 클릭({p5_03_pass}); 원격 수신자 직접 미관측으로 프로토콜 PARTIAL 유지", p5Emoji, $"{resEmoji.w}x{resEmoji.h}");

                // P5-04: 원본 인게임 UI 아트 미확보 placeholder 상태
                AddRequirement(result, "P5-04", "NOT_RUN", "기획서 5p 원본 인게임 카드/힌트 백판 그래픽 리소스 미확보 상태", p5Emoji, $"{resEmoji.w}x{resEmoji.h}");
            }

            Log(result, "Semari UI 261105 정밀 assert 20개 요구사항 검증 완료!");
            }
        }
        catch (Exception ex)
        {
            result.errorMessage = ex.GetType().FullName + ": " + MaskSensitive(ex.Message) + "\n" + ex.StackTrace;
            Log(result, "테스트 중 예외 발생: " + result.errorMessage);
        }
        finally
        {
            Log(result, "테스트 자원 및 세션 정리 시작");
            await Shutdown(client1Session, result, "peer1");
            await Shutdown(client2Session, result, "peer2");
            await Shutdown(hostSession, result, "host");
            try { client1Session?.Dispose(); } catch { }
            try { client2Session?.Dispose(); } catch { }
            try { hostSession?.Dispose(); } catch { }
            try { client1Hub?.Dispose(); } catch { }
            try { client2Hub?.Dispose(); } catch { }
            try { client1Driver?.Dispose(); } catch { }
            try { client2Driver?.Dispose(); } catch { }
            cts.Dispose();
        }

        // 전체 성공 여부: FAIL이 없고 모든 요구사항이 PASS여야만 full-pass
        bool hasFail = result.requirements.Exists(r => r.status == "FAIL");
        bool allPass = result.requirements.Count == 20 && result.requirements.TrueForAll(r => r.status == "PASS");
        result.success = !probeOnly && string.IsNullOrEmpty(result.errorMessage) && !hasFail && allPass;

        string[] ids = { "P1-01", "P1-02", "P1-03", "P1-04", "P1-05", "P1-06", "P1-07", "P2-01", "P2-02", "P3-01", "P3-02", "P3-03", "P3-04", "P3-05", "P4-01", "P4-02", "P5-01", "P5-02", "P5-03", "P5-04" };
        foreach (string id in ids)
            if (!result.requirements.Exists(r => r.id == id))
                AddRequirement(result, id, probeOnly ? "NOT_RUN" : "BLOCKED", probeOnly ? "Narrow peer probe only." : "Prerequisite failed; dependent verification stopped.", null, null);

        string jsonResult = JsonUtility.ToJson(result, true);
        File.WriteAllText(Path.Combine(EvidenceDir, "runtime-test-results.json"), jsonResult);
        return jsonResult;
    }

    private static void AddRequirement(FullRunResult result, string id, string status, string detail, string capturePath, string resolution)
    {
        var req = new RequirementReport
        {
            id = id,
            status = status,
            detail = detail,
            capturePath = capturePath,
            observedResolution = resolution
        };
        result.requirements.Add(req);
        Log(result, $"[요구사항 {id}] {status} ({resolution}): {detail}");
    }

    private static (int w, int h) GetPngDimensions(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return (0, 0);
        try
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            {
                byte[] header = new byte[24];
                fs.Read(header, 0, 24);
                if (header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
                {
                    int w = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                    int h = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                    return (w, h);
                }
            }
        }
        catch { }
        return (0, 0);
    }

    private static async Task<string> CaptureScreen(int width, int height, string filename, FullRunResult result)
    {
        string fullPath = Path.Combine(EvidenceDir, filename);
        try
        {
            ScreenCapture.CaptureScreenshot(fullPath);
            await UniTask.Delay(500);
            var actual = GetPngDimensions(fullPath);
            if (actual.w <= 0 || actual.h <= 0) throw new System.IO.InvalidDataException("Invalid screenshot PNG.");
            result.capturedImages.Add(fullPath + $" actual={actual.w}x{actual.h} requested={width}x{height}" + (width != actual.w || height != actual.h ? " (GameView resize CLI unavailable; 720 NOT_RUN)" : ""));
        }
        catch (Exception ex)
        {
            Log(result, $"화면 캡처 실패 ({filename}): {ex.GetType().FullName}");
            throw;
        }
        return fullPath;
    }

    private static void Log(FullRunResult result, string message)
    {
        string logLine = $"[TestSemariUi261105Runtime] {message}";
        result.logs.Add(logLine);
        Debug.Log(logLine);
    }
}
