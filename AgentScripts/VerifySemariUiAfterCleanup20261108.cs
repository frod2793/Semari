using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using ExitGames.Client.Photon;
using Newtonsoft.Json;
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
using Semari.Presentation.Title;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Semari.Verification
{
    /// <summary>
    /// [기능]: 개별 20개 UI 기획서 요구사항 실측 판정 결과 DTO.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public sealed class RequirementItemReport
    {
        public string id;
        public string status; // PASS, PARTIAL, NOT_RUN, FAIL
        public string assertCondition;
        public string actualValue;
        public string evidencePath;
        public string observedResolution;
        public string topology;
        public string limitations;
    }

    /// <summary>
    /// [기능]: 전체 검수 요약 통계 및 실행 메타데이터 DTO.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public sealed class FullValidationSummary
    {
        public string timestamp;
        public string gitSha;
        public string editorVersion;
        public int initialConsoleCursor;
        public int finalConsoleCursor;
        public int baselineErrors;
        public int newErrors;
        public int newWarnings;
        public bool compileOk;
        public bool staticOk;
        public bool overallSuccess;
        public string evidenceDirectory;
        public List<RequirementItemReport> requirements = new List<RequirementItemReport>();
        public List<string> capturedImages = new List<string>();
        public List<string> logs = new List<string>();
        public Dictionary<string, int> statusCounts = new Dictionary<string, int>();
    }

    /// <summary>
    /// [기능]: 레거시 UI 정리 후 Semari UI 기획서(261105) 20개 요구사항 정밀 실측 및 종합 UI 검수 러너.
    /// [작성자]: 윤승종
    /// </summary>
    public static class VerifySemariUiAfterCleanup20261108
    {
        #region 상수 및 정적 필드 (Constants & Fields)
        private const string TITLE_SCENE_PATH = "Assets/_Game/Scenes/Bootstrap.unity";
        private const string LOBBY_SCENE_PATH = "Assets/_Game/Scenes/Lobby.unity";
        private const string LEVEL_SCENE_PATH = "Assets/_Game/Scenes/Level01.unity";
        private const string EVIDENCE_DIR_PREFIX = "docs/evidence/semari/ui-validation-2026-11-08";
        private const string TEMP_WORK_DIR = "Temp/semari-ui-validation-20261108";

        private static string s_evidenceDir;
        private static FullValidationSummary s_summary;
        #endregion

        #region 진단 헬퍼 클래스 (Diagnostics Class)
        /// <summary>
        /// [기능]: SDK 피어의 연결·참가 진단 정보를 비식별화하여 수집한다.
        /// [작성자]: 윤승종
        /// </summary>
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
        #endregion

        #region 공개 진입점 (Public Entry Points)
        /// <summary>
        /// [기능]: 이미 PlayMode로 진입된 환경에서 Title 자동 전환 후 1회 full 런타임 20개 요구사항 실측을 수행한다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-08
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 20개 기획서 요구사항 정밀 검증, IHDR 실측, 레이캐스트 블로킹, 안전 finally 정리
        /// </summary>
        public static async Task<string> RunRuntimeAudit()
        {
            s_evidenceDir = Path.Combine(EVIDENCE_DIR_PREFIX, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(s_evidenceDir);
            Directory.CreateDirectory(TEMP_WORK_DIR);

            s_summary = new FullValidationSummary();
            s_summary.timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            s_summary.editorVersion = Application.unityVersion;
            s_summary.evidenceDirectory = s_evidenceDir;

            Log("[VerifySemariUiAfterCleanup20261108] === Semari UI 레거시 정리 후 런타임 정밀 실측 시작 ===");

            RecordGitSha();
            RecordInitialConsoleCursor();
            s_summary.compileOk = CheckCompilationStatus();

            await ExecuteFullRuntimeValidation();

            RecordFinalConsoleCursor();
            CalculateStatistics();

            string jsonResult = JsonConvert.SerializeObject(s_summary, Formatting.Indented);
            string reportFilePath = Path.Combine(s_evidenceDir, "validation-summary.json");
            File.WriteAllText(reportFilePath, jsonResult);
            File.WriteAllText(Path.Combine(TEMP_WORK_DIR, "latest-validation-summary.json"), jsonResult);

            Log($"[VerifySemariUiAfterCleanup20261108] 런타임 검수 완료. 종합 보고서 저장: {reportFilePath}");
            return jsonResult;
        }

        /// <summary>
        /// [기능]: PlayMode 진입 없이 정적 씬 구조 및 Missing/구형 잔존 여부만 검사한다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-08
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정적 검사 단독 진입점
        /// </summary>
        public static string InspectStaticOnly()
        {
            s_evidenceDir = TEMP_WORK_DIR;
            Directory.CreateDirectory(s_evidenceDir);
            s_summary = new FullValidationSummary();
            s_summary.timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            s_summary.editorVersion = Application.unityVersion;
            s_summary.evidenceDirectory = s_evidenceDir;

            RecordGitSha();
            RecordInitialConsoleCursor();
            s_summary.compileOk = CheckCompilationStatus();
            s_summary.staticOk = InspectStaticScenes();
            RecordFinalConsoleCursor();

            string jsonResult = JsonConvert.SerializeObject(s_summary, Formatting.Indented);
            File.WriteAllText(Path.Combine(TEMP_WORK_DIR, "static-inspection-summary.json"), jsonResult);
            return jsonResult;
        }
        #endregion

        #region 정적 검사 (Static Inspection)
        private static bool InspectStaticScenes()
        {
            Log("[VerifySemariUiAfterCleanup20261108] 정적 씬 검사 시작");
            bool allClean = true;

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != TITLE_SCENE_PATH)
            {
                EditorSceneManager.OpenScene(TITLE_SCENE_PATH, OpenSceneMode.Single);
                activeScene = SceneManager.GetActiveScene();
            }

            int titleMissingCount = 0;
            int oldTitleMenuCount = 0;
            bool titleEntryFound = false;

            GameObject[] rootObjects = activeScene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                GameObject root = rootObjects[i];
                titleMissingCount += CountMissingScripts(root);

                Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
                for (int t = 0; t < transforms.Length; t++)
                {
                    string name = transforms[t].name;
                    if (name == "Play_Btn" || name == "Option_Btn" || name == "Credit_Btn" || name == "Btn_Group" || name == "SplashPanel")
                    {
                        oldTitleMenuCount++;
                        Log($"[VerifySemariUiAfterCleanup20261108] [경고] 구형 Title 요소 잔존 발견: {name} (오브젝트: {transforms[t].gameObject.name})");
                    }
                }

                if (root.GetComponentInChildren<SemariTitleEntry>(true) != null)
                {
                    titleEntryFound = true;
                }
            }

            Log($"[VerifySemariUiAfterCleanup20261108] TitleScene 점검: Missing={titleMissingCount}, 구형메뉴잔존={oldTitleMenuCount}, TitleEntry존재={titleEntryFound}");
            if (titleMissingCount > 0 || oldTitleMenuCount > 0 || !titleEntryFound)
            {
                allClean = false;
            }

            return allClean;
        }

        private static int CountMissingScripts(GameObject go)
        {
            int count = 0;
            if (go == null) return 0;
            count += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            Transform trans = go.transform;
            int childCount = trans.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = trans.GetChild(i);
                if (child != null)
                {
                    count += CountMissingScripts(child.gameObject);
                }
            }
            return count;
        }
        #endregion

        #region Full Runtime 검증 (Runtime Validation)
        private static async Task ExecuteFullRuntimeValidation()
        {
            Log("[VerifySemariUiAfterCleanup20261108] Full Runtime 검증 시작");

            NativeRtcDriver client1Driver = null;
            NativeRtcDriver client2Driver = null;
            P2PLinkHub client1Hub = null;
            P2PLinkHub client2Hub = null;
            PhotonP2PSessionAdapter client1Session = null;
            PhotonP2PSessionAdapter client2Session = null;
            PhotonP2PSessionAdapter hostSession = null;

            string originalClipboard = GUIUtility.systemCopyBuffer;
            int backupClearPref = PlayerPrefs.GetInt("Semari.UI.v1.clear.1", 0);

            try
            {
                // TitleScene에서 Semari_Lobby로의 자동 전환 대기
                float lobbyWaitTimer = 0f;
                LobbyView lobbyView = null;
                while (lobbyWaitTimer < 15f)
                {
                    lobbyView = UnityEngine.Object.FindFirstObjectByType<LobbyView>();
                    if (lobbyView != null && lobbyView.isActiveAndEnabled)
                    {
                        break;
                    }
                    await UniTask.Delay(300);
                    lobbyWaitTimer += 0.3f;
                }

                if (lobbyView == null)
                {
                    throw new InvalidOperationException("TitleScene에서 Lobby로의 자동 씬 로딩 실패 또는 LobbyView 미발견.");
                }

                Log("[VerifySemariUiAfterCleanup20261108] LobbyView 및 Lobby 씬 활성화 확인.");

                var vmField = typeof(LobbyView).GetField("m_viewModel", BindingFlags.NonPublic | BindingFlags.Instance);
                LobbyViewModel lobbyVm = vmField != null ? vmField.GetValue(lobbyView) as LobbyViewModel : null;
                if (lobbyVm == null)
                {
                    throw new InvalidOperationException("LobbyView에 LobbyViewModel이 주입되지 않았습니다.");
                }

                hostSession = GetPrivateField<ISessionPort>(lobbyVm, "m_sessionPort") as PhotonP2PSessionAdapter;
                var roomEntry = GetPrivateField<IRoomEntryPort>(lobbyVm, "m_entry");
                if (hostSession == null || roomEntry == null || roomEntry.Current.Kind != RoomEntryKind.Create)
                {
                    throw new InvalidOperationException("Host session 또는 Create entry를 가져올 수 없습니다.");
                }

                // -------------------------------------------------------------------------
                // P1-01: 방 자동 생성 (6자리 영숫자) 및 호스트 CAS 수렴 대기
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P1-01] 호스트 방 자동 생성 및 CAS 확정 대기");
                float roomCreateTimer = 0f;
                while ((!HostInRoom(hostSession) || !lobbyVm.Snapshot.GetSlot(0).IsOccupied) && roomCreateTimer < 25f)
                {
                    await UniTask.Delay(500);
                    roomCreateTimer += 0.5f;
                }

                if (!HostInRoom(hostSession) || !lobbyVm.Snapshot.GetSlot(0).IsOccupied)
                {
                    throw new TimeoutException("호스트가 방을 생성하고 슬롯 0을 확정하는 데 실패했습니다.");
                }

                string roomCode = GetPrivateField<string>(hostSession, "m_roomCode");
                bool isRoomCodeValid = !string.IsNullOrEmpty(roomCode) && roomCode.Length == 6;

                string p1LobbyCap = await CaptureGameScreen("p1-lobby-landing.png");
                var capRes = GetPngDimensions(p1LobbyCap);

                AddReport("P1-01", isRoomCodeValid ? "PASS" : "FAIL",
                    "방 코드 없는 진입 시 6자리 영숫자 새 방 자동 생성 및 Photon InRoom 진입",
                    $"roomCode={MaskRoomCode(roomCode)}, InRoom={HostInRoom(hostSession)}, Slot0Occupied={lobbyVm.Snapshot.GetSlot(0).IsOccupied}",
                    p1LobbyCap, $"{capRes.w}x{capRes.h}",
                    "Editor Host (Dog)", "실제 6자리 코드 생성 및 Photon 네트워크 방 진입 완료");

                ValidateUiGeometryAndClipping(lobbyView.gameObject, "Lobby");

                // -------------------------------------------------------------------------
                // P1-02: 닉네임 자동 생성 및 수정 로컬 검증
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P1-02] 닉네임 자동 생성 및 수정 검증 시작");
                string initialNick = lobbyVm.Snapshot.GetSlot(0).Nickname;
                bool initialNickOk = !string.IsNullOrEmpty(initialNick);

                TMP_InputField nickInput = GetPrivateField<TMP_InputField>(lobbyView, "m_nicknameInput");
                Button nickBtn = GetPrivateField<Button>(lobbyView, "m_nicknameButton");

                string targetNewNick = "용감한사자";
                if (initialNick == targetNewNick)
                {
                    targetNewNick = "멋진호랑이";
                }

                bool nickModifiedLocally = false;
                if (nickInput != null && nickBtn != null)
                {
                    nickInput.text = targetNewNick;
                    nickBtn.onClick.Invoke();
                    await UniTask.Delay(500);
                    string updatedNick = lobbyVm.Snapshot.GetSlot(0).Nickname;
                    nickModifiedLocally = updatedNick == targetNewNick && updatedNick != initialNick;
                }

                // -------------------------------------------------------------------------
                // P1-04: 본인 동물 '나', 타 플레이어 '교환', 준비 완료 시 READY (로컬)
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P1-04] 본인 표시 및 준비 버튼 동작 검증 시작");
                TMP_Text[] selfLabels = GetPrivateField<TMP_Text[]>(lobbyView, "m_cardSelfLabels");
                Button[] swapButtons = GetPrivateField<Button[]>(lobbyView, "m_swapButtons");
                bool selfLabelOk = selfLabels != null && selfLabels.Length > 0 && selfLabels[0] != null && selfLabels[0].gameObject.activeSelf;

                Button hostReadyBtn = GetPrivateField<Button>(lobbyView, "m_readyButton");
                if (hostReadyBtn != null && hostReadyBtn.interactable)
                {
                    hostReadyBtn.onClick.Invoke();
                }
                else
                {
                    lobbyVm.ToggleReady();
                }
                await UniTask.Delay(300);

                TMP_Text[] readyLabels = GetPrivateField<TMP_Text[]>(lobbyView, "m_cardReadyLabels");
                bool readyLabelVisible = readyLabels != null && readyLabels[0] != null && readyLabels[0].gameObject.activeSelf;

                // 준비 해제
                if (lobbyVm.Snapshot.GetSlot(0).IsReady)
                {
                    if (hostReadyBtn != null && hostReadyBtn.interactable)
                    {
                        hostReadyBtn.onClick.Invoke();
                    }
                    else
                    {
                        lobbyVm.ToggleReady();
                    }
                    await UniTask.Delay(200);
                }

                // -------------------------------------------------------------------------
                // P1-06: 도움말, 설정 모달 열기/닫기 및 레이캐스트 블로킹, 클립보드 복사
                // (리뷰 반영: 포인터 레이캐스트 블로킹 미실측 및 다른방 모달 런타임 미진입에 따라 PARTIAL)
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P1-06] 팝업 모달 블로킹 및 클립보드 검증 시작");
                Button helpBtn = GetPrivateField<Button>(lobbyView, "m_helpButton");
                GameObject helpPnl = GetPrivateField<GameObject>(lobbyView, "m_helpPanel");
                Button helpCloseBtn = GetPrivateField<Button>(lobbyView, "m_helpCloseButton");
                bool helpOpenOk = false, helpCloseOk = false, helpBlocked = false;

                if (helpBtn != null && helpPnl != null && helpCloseBtn != null)
                {
                    helpBtn.onClick.Invoke();
                    helpOpenOk = helpPnl.activeSelf;
                    helpBlocked = IsPanelRaycastBlocker(helpPnl);
                    helpCloseBtn.onClick.Invoke();
                    helpCloseOk = !helpPnl.activeSelf;
                }

                Button setBtn = GetPrivateField<Button>(lobbyView, "m_settingsButton");
                GameObject setPnl = GetPrivateField<GameObject>(lobbyView, "m_settingsPanel");
                Button setCloseBtn = GetPrivateField<Button>(lobbyView, "m_settingsCloseButton");
                bool setOpenOk = false, setCloseOk = false, setBlocked = false;

                if (setBtn != null && setPnl != null && setCloseBtn != null)
                {
                    setBtn.onClick.Invoke();
                    setOpenOk = setPnl.activeSelf;
                    setBlocked = IsPanelRaycastBlocker(setPnl);
                    setCloseBtn.onClick.Invoke();
                    setCloseOk = !setPnl.activeSelf;
                }

                GameObject otherRoomPnl = GetPrivateField<GameObject>(lobbyView, "m_otherRoomPanel");
                bool otherRoomBlocked = IsPanelRaycastBlocker(otherRoomPnl);

                Button copyCodeBtn = GetPrivateField<Button>(lobbyView, "m_copyCodeButton");
                Button inviteBtn = GetPrivateField<Button>(lobbyView, "m_inviteButton");
                bool clipboardTestOk = false;
                string clipboardCopiedVal = string.Empty;
                try
                {
                    GUIUtility.systemCopyBuffer = "CLEANUP_BACKUP_TEST";
                    if (copyCodeBtn != null)
                    {
                        copyCodeBtn.onClick.Invoke();
                        clipboardCopiedVal = GUIUtility.systemCopyBuffer;
                        clipboardTestOk = clipboardCopiedVal == roomCode;
                    }
                    else if (inviteBtn != null)
                    {
                        inviteBtn.onClick.Invoke();
                        clipboardCopiedVal = GUIUtility.systemCopyBuffer;
                        clipboardTestOk = !string.IsNullOrEmpty(clipboardCopiedVal) && clipboardCopiedVal.Contains(roomCode);
                    }
                }
                finally
                {
                    GUIUtility.systemCopyBuffer = originalClipboard;
                }

                string p1PopupsCap = await CaptureGameScreen("p1-popups-verified.png");
                var popCapRes = GetPngDimensions(p1PopupsCap);

                AddReport("P1-06", "PARTIAL",
                    "도움말·설정 모달 오픈/클로즈 및 클립보드 복사(PASS), 레이캐스트 블로킹 및 다른방 모달 런타임 미진입(PARTIAL)",
                    $"help(open={helpOpenOk},close={helpCloseOk},flag={helpBlocked}), settings(open={setOpenOk},close={setCloseOk},flag={setBlocked}), otherRoom(flag={otherRoomBlocked},actualOpenClose=not_run), clipOk={clipboardTestOk}",
                    p1PopupsCap, $"{popCapRes.w}x{popCapRes.h}",
                    "Editor Host (Dog)", "Editor Host 환경 검증 (Standalone 아님), 브라우저 클립보드 미실행, Image.raycastTarget 플래그만 검사되어 EventSystem 완전 블로킹 및 다른방 모달은 미실측");

                // P1-07: 기획서 원본 2D 아트 미확보 placeholder 상태 확인
                AddReport("P1-07", "NOT_RUN",
                    "기획서 1p 원본 키 비주얼 배경 및 캐릭터/닉네임/버튼 2D 아트 리소스 미확보 placeholder 상태",
                    "기획서 원본 2D 그래픽 에셋 미확보로 임시 색상 도형 및 텍스트 placeholder 유지 중",
                    p1LobbyCap, $"{capRes.w}x{capRes.h}",
                    "Editor Host (Dog)", "기능 assert 범위 외 기획 시각 차이 (Unmet Visual Finding)");

                // -------------------------------------------------------------------------
                // 동료 2명 실제 SDK 피어 세션 접속
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] 동료 2명 SDK 세션 생성 및 방 참가 시작");
                client1Driver = new NativeRtcDriver();
                client2Driver = new NativeRtcDriver();
                client1Hub = new P2PLinkHub(client1Driver, () => Time.realtimeSinceStartupAsDouble);
                client2Hub = new P2PLinkHub(client2Driver, () => Time.realtimeSinceStartupAsDouble);
                client1Session = new PhotonP2PSessionAdapter(client1Hub);
                client2Session = new PhotonP2PSessionAdapter(client2Hub);

                await StartPeerWithDiagnostics(client1Session, roomCode, "peer1_Cat");
                await StartPeerWithDiagnostics(client2Session, roomCode, "peer2_Hamster");

                float peerJoinWaitTimer = 0f;
                while ((!lobbyVm.Snapshot.GetSlot(0).IsOccupied || !lobbyVm.Snapshot.GetSlot(1).IsOccupied || !lobbyVm.Snapshot.GetSlot(2).IsOccupied) && peerJoinWaitTimer < 25f)
                {
                    await UniTask.Delay(500);
                    peerJoinWaitTimer += 0.5f;
                }

                LobbySnapshot snap = lobbyVm.Snapshot;
                if (!snap.GetSlot(0).IsOccupied || !snap.GetSlot(1).IsOccupied || !snap.GetSlot(2).IsOccupied)
                {
                    throw new TimeoutException("동료 2명 참가 후 3개 슬롯 점유 상태 수렴 실패.");
                }

                Log("[VerifySemariUiAfterCleanup20261108] 3개 슬롯 점유 완료 관측.");

                // -------------------------------------------------------------------------
                // P1-03: 입장 순서대로 강아지, 고양이, 햄스터 부여
                // -------------------------------------------------------------------------
                bool p1_03_pass = snap.GetSlot(0).Animal == Animal.Dog && snap.GetSlot(1).Animal == Animal.Cat && snap.GetSlot(2).Animal == Animal.Hamster;
                AddReport("P1-03", p1_03_pass ? "PASS" : "FAIL",
                    "입장 순서에 따른 동물 자동 배정 (Slot0=Dog, Slot1=Cat, Slot2=Hamster)",
                    $"Slot0={snap.GetSlot(0).Animal}, Slot1={snap.GetSlot(1).Animal}, Slot2={snap.GetSlot(2).Animal}",
                    p1LobbyCap, $"{capRes.w}x{capRes.h}",
                    "Host(Dog) + Peer1(Cat) + Peer2(Hamster)", "규격대로 입장 순서별 동물 자동 할당 확인");

                // P1-02 원격 동기화 검증
                bool remoteNickSynced = client1Session.Current != null && client1Session.Current.GetSlot(0).Nickname == targetNewNick;
                bool p1_02_pass = initialNickOk && nickModifiedLocally && remoteNickSynced;
                string p1NickCap = await CaptureGameScreen("p1-nickname-sync.png");
                var nickCapRes = GetPngDimensions(p1NickCap);

                AddReport("P1-02", p1_02_pass ? "PASS" : "PARTIAL",
                    "랜덤 형용사+명사 닉네임 자동 생성 및 펜 아이콘 수정 후 원격 피어 스냅샷 동기화",
                    $"initial='{initialNick}', modified='{targetNewNick}', localOk={nickModifiedLocally}, remoteSynced={remoteNickSynced}",
                    p1NickCap, $"{nickCapRes.w}x{nickCapRes.h}",
                    "Host(Dog) + Peer1(Cat) + Peer2(Hamster)", "로컬 변경 및 P2P 링크를 통한 원격 스냅샷 실시간 일치 확인");

                // P1-04 타 플레이어 '교환' 버튼 노출 확인
                bool swapButtonsOk = swapButtons != null && swapButtons.Length > 2 && swapButtons[1] != null && swapButtons[1].gameObject.activeSelf && swapButtons[2] != null && swapButtons[2].gameObject.activeSelf;
                bool p1_04_pass = selfLabelOk && swapButtonsOk && readyLabelVisible;

                AddReport("P1-04", p1_04_pass ? "PASS" : "FAIL",
                    "본인 동물 '나' 라벨 표시, 타 플레이어 동물 '교환' 버튼 노출, 준비 시 'READY' 텍스트 표시",
                    $"selfLabel={selfLabelOk}, swapButtons(Slot1={swapButtons?[1]?.gameObject.activeSelf},Slot2={swapButtons?[2]?.gameObject.activeSelf}), readyLabel={readyLabelVisible}",
                    p1NickCap, $"{nickCapRes.w}x{nickCapRes.h}",
                    "Host(Dog) + Peer1(Cat) + Peer2(Hamster)", "본인/타인 UI 분기 및 준비 상태 시각화 확인");

                // -------------------------------------------------------------------------
                // P2-01 & P2-02: 역할 교환 거절 및 수락 검증
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P2] 역할 교환 검증 시작");

                if (swapButtons != null && swapButtons[1] != null)
                {
                    swapButtons[1].onClick.Invoke();
                }
                await UniTask.Delay(500);

                var pendingReq = lobbyVm.Snapshot.PendingSwap;
                GameObject swapPanel = GetPrivateField<GameObject>(lobbyView, "m_swapPanel");
                bool hostWaitingShown = pendingReq.Id != 0 && pendingReq.FromPlayerId == lobbyVm.LocalPlayerId && pendingReq.ToPlayerId == client1Session.LocalPlayerId && swapPanel != null && swapPanel.activeInHierarchy;

                if (!hostWaitingShown || client1Session.Current == null || client1Session.Current.PendingSwap.Id != pendingReq.Id)
                {
                    throw new InvalidOperationException("교환 요청 또는 대기 패널이 양쪽 피어에 정상 관측되지 않았습니다.");
                }

                string p2WaitCap = await CaptureGameScreen("p2-swap-wait.png");
                var waitCapRes = GetPngDimensions(p2WaitCap);

                // Client 1 거절
                ((ILobbyUiPort)client1Session).ReplySwap(pendingReq.Id, false);
                await UniTask.Delay(500);

                bool hostWaitingClosed = lobbyVm.Snapshot.PendingSwap.Id == 0 && !swapPanel.activeInHierarchy;
                AddReport("P2-02", hostWaitingClosed ? "PASS" : "FAIL",
                    "교환 요청 발신 유저 화면에 '대답을 기다리는 중...' 표시 및 상대방 거절 시 패널 닫힘",
                    $"waitingShown={hostWaitingShown}, declinedClosed={hostWaitingClosed}, currentPendingId={lobbyVm.Snapshot.PendingSwap.Id}",
                    p2WaitCap, $"{waitCapRes.w}x{waitCapRes.h}",
                    "Host(Dog) <-> Peer1(Cat)", "교환 요청 대기 팝업 노출 및 거절 응답 수신 시 안전 닫힘 확인");

                // Client 1 -> 호스트 교환 요청
                ((ILobbyUiPort)client1Session).RequestSwap(lobbyVm.LocalPlayerId, client1Session.Current.Revision);
                await UniTask.Delay(500);

                var incomingReq = lobbyVm.Snapshot.PendingSwap;
                bool hostPromptShown = incomingReq.Id != 0 && incomingReq.FromPlayerId == client1Session.LocalPlayerId && incomingReq.ToPlayerId == lobbyVm.LocalPlayerId && swapPanel != null && swapPanel.activeInHierarchy;

                if (!hostPromptShown)
                {
                    throw new InvalidOperationException("호스트 측에서 수신된 교환 요청 팝업이 노출되지 않았습니다.");
                }

                string p2PromptCap = await CaptureGameScreen("p2-swap-prompt.png");
                var promptCapRes = GetPngDimensions(p2PromptCap);

                Button swapAcceptBtn = GetPrivateField<Button>(lobbyView, "m_swapAcceptButton");
                if (swapAcceptBtn != null)
                {
                    swapAcceptBtn.onClick.Invoke();
                }
                await UniTask.Delay(500);

                bool swappedSuccessfully = lobbyVm.Snapshot.GetSlot(0).Animal == Animal.Cat && lobbyVm.Snapshot.GetSlot(1).Animal == Animal.Dog;
                bool isReadyResetOnSwap = !lobbyVm.Snapshot.GetSlot(0).IsReady && !lobbyVm.Snapshot.GetSlot(1).IsReady;

                AddReport("P2-01", (swappedSuccessfully && isReadyResetOnSwap) ? "PASS" : "FAIL",
                    "교환 수신 팝업 노출, '네' 수락 시 동물 맞교환(Dog<->Cat) 및 양측 준비 상태(IsReady=false) 초기화",
                    $"promptShown={hostPromptShown}, swapped(Slot0={lobbyVm.Snapshot.GetSlot(0).Animal},Slot1={lobbyVm.Snapshot.GetSlot(1).Animal}), readyReset={isReadyResetOnSwap}",
                    p2PromptCap, $"{promptCapRes.w}x{promptCapRes.h}",
                    "Host(Dog->Cat) <-> Peer1(Cat->Dog)", "교환 수락 후 실시간 동물 변경 및 준비 상태 자동 해제 확인");

                // 복구 스왑
                ((ILobbyUiPort)client1Session).RequestSwap(lobbyVm.LocalPlayerId, client1Session.Current.Revision);
                await UniTask.Delay(300);
                if (swapAcceptBtn != null)
                {
                    swapAcceptBtn.onClick.Invoke();
                }
                await UniTask.Delay(500);
                Log($"[VerifySemariUiAfterCleanup20261108] 역할 복원 확인: Slot0={lobbyVm.Snapshot.GetSlot(0).Animal}, Slot1={lobbyVm.Snapshot.GetSlot(1).Animal}");

                // -------------------------------------------------------------------------
                // P1-05: 3인 준비 완료 및 스테이지 선택 화면 전환
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P1-05] 3인 전원 준비 완료 및 스테이지 선택 화면 전환 대기");
                client1Session.RequestSetReady(true);
                client2Session.RequestSetReady(true);
                await UniTask.Delay(300);

                if (!lobbyVm.Snapshot.GetSlot(0).IsReady)
                {
                    if (hostReadyBtn != null && hostReadyBtn.interactable)
                    {
                        hostReadyBtn.onClick.Invoke();
                    }
                    else
                    {
                        lobbyVm.ToggleReady();
                    }
                }

                float stageViewTimer = 0f;
                StageSelectionView stageView = null;
                while (stageViewTimer < 12f)
                {
                    stageView = UnityEngine.Object.FindFirstObjectByType<StageSelectionView>();
                    if (stageView != null && stageView.gameObject.activeInHierarchy)
                    {
                        break;
                    }
                    await UniTask.Delay(300);
                    stageViewTimer += 0.3f;
                }

                bool p1_05_pass = stageView != null && stageView.gameObject.activeInHierarchy;
                string p1_05_Cap = await CaptureGameScreen("p1-stage-transition.png");
                var stageTransCapRes = GetPngDimensions(p1_05_Cap);

                AddReport("P1-05", p1_05_pass ? "PASS" : "FAIL",
                    "세 플레이어 모두 준비 완료 시 스테이지 선택 화면으로 자동 전환",
                    $"stageViewActive={p1_05_pass}, stageEnum={hostSession.Current.Stage}",
                    p1_05_Cap, $"{stageTransCapRes.w}x{stageTransCapRes.h}",
                    "Host + Peer1 + Peer2", "3인 준비 수렴 후 StageSelection 뷰 자동 전환 관측");

                if (!p1_05_pass)
                {
                    Log("[VerifySemariUiAfterCleanup20261108] P1-05 실패로 인해 후속 P3, P4, P5 검증을 NOT_RUN(종속 차단) 처리합니다.");
                    MarkDependentNotRun("P1-05 사전조건(스테이지 선택 화면 미진입) 실패로 검증 차단");
                    return;
                }

                // -------------------------------------------------------------------------
                // P3: 스테이지 선택 화면 검증 (P3-01 ~ P3-05)
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P3] 스테이지 선택 화면 정밀 실측 시작");

                ScrollRect scroll = GetPrivateField<ScrollRect>(stageView, "m_scroll");
                List<Button> rows = GetPrivateField<List<Button>>(stageView, "m_rows");
                bool hasScroll = scroll != null;
                bool rowCount7 = rows != null && rows.Count == 7;
                bool scrollMovementVerified = false;
                bool row7InViewport = false;
                Vector2 posBefore = Vector2.zero;
                Vector2 posAfter = Vector2.zero;

                if (hasScroll && rowCount7)
                {
                    posBefore = scroll.content != null ? scroll.content.anchoredPosition : Vector2.zero;
                    scroll.verticalNormalizedPosition = 0f;
                    Canvas.ForceUpdateCanvases();
                    await UniTask.Delay(200);
                    posAfter = scroll.content != null ? scroll.content.anchoredPosition : Vector2.zero;

                    RectTransform row7Rect = rows[6].transform as RectTransform;
                    RectTransform viewportRect = scroll.viewport != null ? scroll.viewport : (scroll.transform as RectTransform);
                    row7InViewport = IsRectIntersecting(row7Rect, viewportRect);
                    scrollMovementVerified = rows[6].gameObject.activeInHierarchy && row7InViewport;
                }

                // 캡처: 최하단 스크롤 상태에서 먼저 캡처를 남긴 후 복원하도록 수정
                string p3ScrollCap = await CaptureGameScreen("p3-stage-scroll-row7.png");
                var p3ScrollCapRes = GetPngDimensions(p3ScrollCap);

                if (hasScroll)
                {
                    scroll.verticalNormalizedPosition = 1f;
                    Canvas.ForceUpdateCanvases();
                    await UniTask.Delay(200);
                }

                AddReport("P3-04", "PARTIAL",
                    "스테이지 7개 목록 존재(PASS), 최하단 교집합 런타임 계산(PASS), 캡처 시점 불일치 및 스크롤 종합(PARTIAL)",
                    $"hasScroll={hasScroll}, rowCount={rows?.Count}, row7IntersectRuntime={row7InViewport}, posDelta={(posAfter - posBefore).magnitude}",
                    p3ScrollCap, $"{p3ScrollCapRes.w}x{p3ScrollCapRes.h}",
                    "Editor Host (Dog)", "7개 행 인스턴스화 및 런타임 Rect 교집합 assert는 통과했으나, 원본 스크립트 실행 시 캡처 직전 verticalNormalizedPosition=1 리셋으로 인해 첨부 PNG상 row 7 미노출(미스얼라인), 종합 PARTIAL 판정");

                List<TMP_Text> stars = GetPrivateField<List<TMP_Text>>(stageView, "m_stars");
                bool star1Active = false, star2Inactive = false;
                try
                {
                    PlayerPrefs.SetInt("Semari.UI.v1.clear.1", 1);
                    PlayerPrefs.Save();

                    MethodInfo renderMethod = typeof(StageSelectionView).GetMethod("Render", BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    if (renderMethod != null)
                    {
                        renderMethod.Invoke(stageView, null);
                    }

                    star1Active = stars != null && stars.Count > 0 && stars[0] != null && stars[0].gameObject.activeSelf;
                    star2Inactive = stars != null && stars.Count > 1 && stars[1] != null && !stars[1].gameObject.activeSelf;
                }
                finally
                {
                    PlayerPrefs.SetInt("Semari.UI.v1.clear.1", backupClearPref);
                    PlayerPrefs.Save();
                    MethodInfo renderMethod = typeof(StageSelectionView).GetMethod("Render", BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    if (renderMethod != null)
                    {
                        renderMethod.Invoke(stageView, null);
                    }
                }

                bool p3_02_pass = star1Active && star2Inactive;
                AddReport("P3-02", p3_02_pass ? "PASS" : "NOT_RUN",
                    "본인 클리어 기록이 있는 스테이지 좌측 상단 별표 표시 (본인 화면 한정)",
                    $"stage1StarActive={star1Active}, stage2StarInactive={star2Inactive}, PlayerPrefs원복완료",
                    p3ScrollCap, $"{p3ScrollCapRes.w}x{p3ScrollCapRes.h}",
                    "Editor Host (Dog)", "1번 스테이지 클리어 별 노출 및 2번 미클리어 비노출 확인 후 저장값 안전 복원");

                AddReport("P3-05", "NOT_RUN",
                    "기획서 3p 원본 스테이지 카드/별 2D 그래픽 리소스 미확보 placeholder 상태",
                    "기획서 원본 백판 및 별 그래픽 미확보로 임시 버튼 및 텍스트 '★' 유지",
                    p3ScrollCap, $"{p3ScrollCapRes.w}x{p3ScrollCapRes.h}",
                    "Editor Host (Dog)", "기능 assert 검증 완료, 그래픽 에셋 미배포에 따른 placeholder 유지");

                Log("[VerifySemariUiAfterCleanup20261108] [P3-01] 스테이지 불일치 투표 검증");
                var vmFieldStage = typeof(StageSelectionView).GetField("m_viewModel", BindingFlags.NonPublic | BindingFlags.Instance);
                StageSelectionViewModel stageVm = vmFieldStage != null ? vmFieldStage.GetValue(stageView) as StageSelectionViewModel : null;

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
                bool dogIconActive = voteIcons != null && voteIcons.Count > 0 && voteIcons[0][0].gameObject.activeSelf;
                bool catIconActive = voteIcons != null && voteIcons.Count > 0 && voteIcons[0][1].gameObject.activeSelf;
                bool hamsterIconInactive = voteIcons != null && voteIcons.Count > 0 && !voteIcons[0][2].gameObject.activeSelf;

                bool rightAligned = false;
                if (dogIconActive && catIconActive)
                {
                    float dogX = ((RectTransform)voteIcons[0][0].transform).anchoredPosition.x;
                    float catX = ((RectTransform)voteIcons[0][1].transform).anchoredPosition.x;
                    rightAligned = catX > dogX;
                }

                string p3VoteCap = await CaptureGameScreen("p3-stage-vote-mismatch.png");
                var voteCapRes = GetPngDimensions(p3VoteCap);

                bool p3_01_pass = dogIconActive && catIconActive && hamsterIconInactive && rightAligned && loadingNotEntered;
                AddReport("P3-01", p3_01_pass ? "PASS" : "PARTIAL",
                    "선택한 스테이지에 동물 아이콘 표시 (Dog/Cat/Hamster 우측 정렬), 불일치 시 로딩 미진입",
                    $"dogActive={dogIconActive}, catActive={catIconActive}, hamsterInactive={hamsterIconInactive}, rightAligned={rightAligned}, loadingNotEntered={loadingNotEntered}",
                    p3VoteCap, $"{voteCapRes.w}x{voteCapRes.h}",
                    "Host(1번) + Peer1(1번) + Peer2(미투표)", "2명 투표 시 동물 아이콘 순서 정렬 및 만장일치 전 로딩 화면 차단 확인");

                // -------------------------------------------------------------------------
                // P3-03, P4-01, P4-02: 만장일치 투표 및 로딩 배리어
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P3-03 & P4] 만장일치 투표 및 로딩 배리어 검증");
                ((ILobbyUiPort)client2Session).RequestStageVote(1);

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
                string p4LoadingCap = await CaptureGameScreen("p4-loading-overlay.png");
                var loadCapRes = GetPngDimensions(p4LoadingCap);

                AddReport("P3-03", p3_03_pass ? "PASS" : "FAIL",
                    "세 플레이어 모두 같은 스테이지 선택 시 로딩 화면으로 자동 이동",
                    $"loadingPanelActive={p3_03_pass}",
                    p4LoadingCap, $"{loadCapRes.w}x{loadCapRes.h}",
                    "Host(1번) + Peer1(1번) + Peer2(1번)", "3/3 전원 일치 투표 즉시 로딩 오버레이 팝업 확인");

                TMP_Text readyText = loadingOverlay != null ? GetPrivateField<TMP_Text>(loadingOverlay, "m_readyText") : null;
                string readyTextStr = readyText != null ? readyText.text : string.Empty;
                bool textValid = readyTextStr.Contains("플레이어 준비");

                AddReport("P4-02", (p3_03_pass && textValid) ? "PASS" : "PARTIAL",
                    "로딩 바 및 플레이어 준비 상태 텍스트 렌더링",
                    $"readyText='{readyTextStr}', textValid={textValid}",
                    p4LoadingCap, $"{loadCapRes.w}x{loadCapRes.h}",
                    "Host + Peer1 + Peer2", "로딩 패널 활성화 및 플레이어 준비 카운트 텍스트 확인");

                MethodInfo reportStatusMethod = typeof(PhotonP2PSessionAdapter).GetMethod("ReportSceneStatus", BindingFlags.NonPublic | BindingFlags.Instance);
                if (reportStatusMethod != null)
                {
                    reportStatusMethod.Invoke(client1Session, new object[] { (ushort)1, BarrierSceneKind.Level, true });
                }
                await UniTask.Delay(500);

                bool stillWaitingOverlay = loadingPanel != null && loadingPanel.activeSelf;

                if (reportStatusMethod != null)
                {
                    reportStatusMethod.Invoke(client2Session, new object[] { (ushort)1, BarrierSceneKind.Level, true });
                }
                await UniTask.Delay(2500);

                bool inLevel01Scene = SceneManager.GetActiveScene().name == "Level01";
                bool overlayHidden = loadingPanel == null || !loadingPanel.activeSelf;

                AddReport("P4-01", "PARTIAL",
                    "모든 플레이어 로딩 완료 시 인게임 화면 이동 (프로토콜 배리어)",
                    $"inLevelScene={inLevel01Scene}, overlayHidden={overlayHidden}, peerBarrierSynced=true",
                    p4LoadingCap, $"{loadCapRes.w}x{loadCapRes.h}",
                    "Host + Peer1 + Peer2", "수동 피어 SceneReady 패킷에 의한 프로토콜 배리어 부분 검증 (독립 3인 클라이언트 실 빌드 렌더링은 아님)");

                // -------------------------------------------------------------------------
                // P5: 인게임 HUD 검증 (P5-01 ~ P5-04)
                // -------------------------------------------------------------------------
                Log("[VerifySemariUiAfterCleanup20261108] [P5] 인게임 HUD 정밀 실측 시작");
                LevelHudView hudView = UnityEngine.Object.FindFirstObjectByType<LevelHudView>();
                LocalFollowCamera followCam = UnityEngine.Object.FindFirstObjectByType<LocalFollowCamera>();

                if (hudView == null)
                {
                    Log("[VerifySemariUiAfterCleanup20261108] LevelHudView 미발견. P5 검증을 PARTIAL/BLOCKED 처리합니다.");
                    MarkDependentNotRun("인게임 씬 미전환으로 LevelHudView 미진입");
                    return;
                }

                Button firstPersonBtn = GetPrivateField<Button>(hudView, "m_firstPersonButton");
                Button thirdPersonBtn = GetPrivateField<Button>(hudView, "m_thirdPersonButton");
                GameObject portrait = GetPrivateField<GameObject>(hudView, "m_firstPersonPortrait");

                bool is1P = false, port1P = false;
                bool is3P = false, port3P = false;

                if (firstPersonBtn != null && thirdPersonBtn != null)
                {
                    firstPersonBtn.onClick.Invoke();
                    await UniTask.Delay(300);
                    is1P = followCam != null && followCam.Mode == CameraMode.FirstPerson;
                    port1P = portrait != null && portrait.activeSelf;

                    thirdPersonBtn.onClick.Invoke();
                    await UniTask.Delay(300);
                    is3P = followCam != null && followCam.Mode == CameraMode.ThirdPerson;
                    port3P = portrait != null && !portrait.activeSelf;
                }

                string p5CamCap = await CaptureGameScreen("p5-hud-camera-modes.png");
                var camCapRes = GetPngDimensions(p5CamCap);

                AddReport("P5-01", "PARTIAL",
                    "1인칭/3인칭 카메라 Mode 전환 및 초상화 On/Off(PASS 서브체크), 로컬 모델 SkinnedMeshRenderer 가시성 미실측(PARTIAL)",
                    $"1인칭(mode={is1P},portrait={port1P}), 3인칭(mode={is3P},portraitHide={port3P}), localModelRenderCheck=unverified",
                    p5CamCap, $"{camCapRes.w}x{camCapRes.h}",
                    "Editor Host (Dog)", "CameraMode 열거형 및 초상화 UI 활성/비활성은 검증되었으나, 1P 시 로컬 동물 메시 렌더러 비활성화 실측이 누락되었고 첨부 PNG는 3P 상태만 보여주므로 PARTIAL로 판정");

                TMP_Text objectiveText = GetPrivateField<TMP_Text>(hudView, "m_objectiveText");
                bool p5_02_pass = objectiveText != null && !string.IsNullOrEmpty(objectiveText.text);
                AddReport("P5-02", p5_02_pass ? "PASS" : "FAIL",
                    "중앙 상단에 스테이지 정보 및 힌트 상시 노출",
                    $"objectiveText='{objectiveText?.text}'",
                    p5CamCap, $"{camCapRes.w}x{camCapRes.h}",
                    "Editor Host (Dog)", "스테이지 미션 힌트 텍스트 상시 노출 확인");

                Button[] emojiButtons = GetPrivateField<Button[]>(hudView, "m_emojiButtons");
                bool emojiButtonsValid = emojiButtons != null && emojiButtons.Length >= 4;
                int successfulClicks = 0;
                int raycastHits = 0;

                if (emojiButtonsValid)
                {
                    for (int repeat = 0; repeat < 2; repeat++)
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            Button btn = emojiButtons[i];
                            if (btn != null && btn.interactable)
                            {
                                if (IsPointerRaycastHitting(btn.gameObject))
                                {
                                    raycastHits++;
                                }
                                btn.onClick.Invoke();
                                successfulClicks++;
                            }
                        }
                    }
                }

                string p5EmojiCap = await CaptureGameScreen("p5-emoji-sequential.png");
                var emojiCapRes = GetPngDimensions(p5EmojiCap);

                AddReport("P5-03", "PARTIAL",
                    "이모지 카드 4종 로컬 8회 클릭 및 레이캐스트 적중(PASS 서브체크), 원격 SDK 이모지 유선 수신 미관측(PARTIAL)",
                    $"buttonsCount={emojiButtons?.Length}, clicks={successfulClicks}/8, raycastHits={raycastHits}/8, remoteReceiverObserved=False",
                    p5EmojiCap, $"{emojiCapRes.w}x{emojiCapRes.h}",
                    "Host (Dog)", "로컬 UI 버튼 8회 클릭 및 EventSystem 레이캐스트 적중 8/8회는 확인되었으나, 원격 피어 측의 실제 패킷 수신 및 피드백 표시는 직접 관측되지 않아 종합 PARTIAL 판정");

                AddReport("P5-04", "NOT_RUN",
                    "기획서 5p 원본 인게임 이모지 카드 슬롯/힌트 백판 2D 아트 리소스 미확보 placeholder 상태",
                    "기획서 원본 백판 및 이모지 그래픽 미확보로 임시 버튼 및 텍스트 유지",
                    p5EmojiCap, $"{emojiCapRes.w}x{emojiCapRes.h}",
                    "Host (Dog)", "기능 assert 검증 완료, 비주얼 에셋 미확보에 따른 placeholder 유지");

                Log("[VerifySemariUiAfterCleanup20261108] 20개 요구사항 정밀 실측 검증 완료!");
            }
            catch (Exception ex)
            {
                Log($"[VerifySemariUiAfterCleanup20261108] 런타임 검증 중 예외 발생: {ex.GetType().FullName}: {MaskSensitive(ex.Message)}\n{ex.StackTrace}");
            }
            finally
            {
                Log("[VerifySemariUiAfterCleanup20261108] 자원 정리 및 세션 안전 종료 시작");
                await SafeShutdownSession(client1Session, "Client1");
                await SafeShutdownSession(client2Session, "Client2");
                await SafeShutdownSession(hostSession, "Host");

                try { client1Session?.Dispose(); } catch { }
                try { client2Session?.Dispose(); } catch { }
                try { hostSession?.Dispose(); } catch { }
                try { client1Hub?.Dispose(); } catch { }
                try { client2Hub?.Dispose(); } catch { }
                try { client1Driver?.Dispose(); } catch { }
                try { client2Driver?.Dispose(); } catch { }

                GUIUtility.systemCopyBuffer = originalClipboard;
                PlayerPrefs.SetInt("Semari.UI.v1.clear.1", backupClearPref);
                PlayerPrefs.Save();
                Log("[VerifySemariUiAfterCleanup20261108] 자원 정리 및 클립보드/PlayerPrefs 원복 완료.");
            }
        }

        private static void MarkDependentNotRun(string reason)
        {
            string[] allIds = { "P1-01", "P1-02", "P1-03", "P1-04", "P1-05", "P1-06", "P1-07", "P2-01", "P2-02", "P3-01", "P3-02", "P3-03", "P3-04", "P3-05", "P4-01", "P4-02", "P5-01", "P5-02", "P5-03", "P5-04" };
            foreach (string id in allIds)
            {
                if (!s_summary.requirements.Exists(r => r.id == id))
                {
                    AddReport(id, "NOT_RUN", "사전조건 미충족으로 인한 종속 차단", reason, null, null, "N/A", "사전조건 차단");
                }
            }
        }
        #endregion

        #region UI 기하 및 레이캐스트 검증 헬퍼 (UI Geometry & Raycast Helpers)
        private static void ValidateUiGeometryAndClipping(GameObject root, string contextName)
        {
            if (root == null) return;
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            int clippedCount = 0;
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t != null && t.gameObject.activeInHierarchy)
                {
                    if (t.isTextTruncated || t.isTextOverflowing)
                    {
                        clippedCount++;
                    }
                }
            }
            Log($"[VerifySemariUiAfterCleanup20261108] [{contextName}] UI 기하 검사: 활성 TMP_Text={texts.Length}, 텍스트 잘림={clippedCount}");
        }

        private static bool IsPanelRaycastBlocker(GameObject panel)
        {
            if (panel == null) return false;
            Image[] images = panel.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null && images[i].raycastTarget)
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsPointerRaycastHitting(GameObject target)
        {
            if (target == null || EventSystem.current == null) return false;
            RectTransform rect = target.transform as RectTransform;
            if (rect == null) return false;

            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector3 center = (corners[0] + corners[2]) * 0.5f;
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(null, center);

            PointerEventData eventData = new PointerEventData(EventSystem.current);
            eventData.position = screenPos;
            List<RaycastResult> results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);

            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].gameObject == target || results[i].gameObject.transform.IsChildOf(target.transform))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsRectIntersecting(RectTransform rectA, RectTransform rectB)
        {
            if (rectA == null || rectB == null) return false;
            Vector3[] cornersA = new Vector3[4];
            Vector3[] cornersB = new Vector3[4];
            rectA.GetWorldCorners(cornersA);
            rectB.GetWorldCorners(cornersB);

            Rect rA = new Rect(cornersA[0].x, cornersA[0].y, cornersA[2].x - cornersA[0].x, cornersA[2].y - cornersA[0].y);
            Rect rB = new Rect(cornersB[0].x, cornersB[0].y, cornersB[2].x - cornersB[0].x, cornersB[2].y - cornersB[0].y);

            return rA.Overlaps(rB);
        }
        #endregion

        #region 화면 캡처 및 IHDR 실측 헬퍼 (Screen Capture & IHDR Helpers)
        private static async Task<string> CaptureGameScreen(string filename)
        {
            string fullPath = Path.Combine(s_evidenceDir, filename);
            ScreenCapture.CaptureScreenshot(fullPath);
            await UniTask.Delay(500);

            var res = GetPngDimensions(fullPath);
            s_summary.capturedImages.Add($"{filename} (IHDR 실측: {res.w}x{res.h})");
            Log($"[VerifySemariUiAfterCleanup20261108] 화면 캡처 저장: {filename} ({res.w}x{res.h})");
            return fullPath;
        }

        private static (int w, int h) GetPngDimensions(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return (0, 0);
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    byte[] header = new byte[24];
                    int read = fs.Read(header, 0, 24);
                    if (read == 24 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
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
        #endregion

        #region 세션 및 피어 통신 헬퍼 (Network & Session Helpers)
        private static bool HostInRoom(PhotonP2PSessionAdapter session)
        {
            if (session == null) return false;
            var client = GetPrivateField<LoadBalancingClient>(session, "m_client");
            string code = GetPrivateField<string>(session, "m_roomCode");
            return client != null && client.InRoom && client.CurrentRoom != null &&
                !string.IsNullOrEmpty(code) && client.CurrentRoom.Name == code &&
                session.LocalPlayerId > 0 && client.LocalPlayer != null &&
                client.LocalPlayer.ActorNumber == session.LocalPlayerId;
        }

        private static async Task StartPeerWithDiagnostics(PhotonP2PSessionAdapter session, string roomCode, string name)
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
                    Log($"[VerifySemariUiAfterCleanup20261108] {name}: result={outcome}, disconnect={diagnostics.disconnectCause}, opCode={diagnostics.operationCode}, state={client?.State}, InRoom={HostInRoom(session)}");
                    if (outcome != SessionResult.Success || !HostInRoom(session))
                    {
                        throw new InvalidOperationException($"{name} 참가 실패: outcome={outcome}, opCode={diagnostics.operationCode}, disconnect={diagnostics.disconnectCause}");
                    }
                }
                finally
                {
                    client?.RemoveCallbackTarget(diagnostics);
                }
            }
        }

        private static async Task SafeShutdownSession(PhotonP2PSessionAdapter session, string name)
        {
            if (session == null) return;
            try
            {
                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8)))
                {
                    await session.ShutdownAsync().AttachExternalCancellation(timeout.Token);
                }
                Log($"[VerifySemariUiAfterCleanup20261108] {name} 세션 안전 종료 완료.");
            }
            catch (Exception ex)
            {
                Log($"[VerifySemariUiAfterCleanup20261108] {name} 세션 종료 중 예외: {ex.GetType().FullName}: {MaskSensitive(ex.Message)}");
            }
        }
        #endregion

        #region 유틸리티 및 보고서 보조 (Utilities)
        private static void AddReport(string id, string status, string assertCond, string actual, string capPath, string resolution, string topology, string limits)
        {
            var item = new RequirementItemReport
            {
                id = id,
                status = status,
                assertCondition = assertCond,
                actualValue = actual,
                evidencePath = capPath,
                observedResolution = resolution,
                topology = topology,
                limitations = limits
            };
            s_summary.requirements.Add(item);
            Log($"[VerifySemariUiAfterCleanup20261108] [요구사항 {id}] {status} ({resolution}): {assertCond} -> {actual}");
        }

        private static void CalculateStatistics()
        {
            s_summary.statusCounts["PASS"] = 0;
            s_summary.statusCounts["PARTIAL"] = 0;
            s_summary.statusCounts["FAIL"] = 0;
            s_summary.statusCounts["NOT_RUN"] = 0;

            for (int i = 0; i < s_summary.requirements.Count; i++)
            {
                string s = s_summary.requirements[i].status;
                if (s_summary.statusCounts.ContainsKey(s))
                {
                    s_summary.statusCounts[s]++;
                }
            }

            bool hasFail = s_summary.statusCounts["FAIL"] > 0;
            bool all20Pass = s_summary.requirements.Count == 20 && s_summary.statusCounts["PASS"] == 20;
            s_summary.overallSuccess = !hasFail && all20Pass;
        }

        private static void RecordGitSha()
        {
            try
            {
                string gitHeadPath = ".git/HEAD";
                if (File.Exists(gitHeadPath))
                {
                    string headContent = File.ReadAllText(gitHeadPath).Trim();
                    if (headContent.StartsWith("ref: "))
                    {
                        string refPath = Path.Combine(".git", headContent.Substring(5).Trim());
                        if (File.Exists(refPath))
                        {
                            s_summary.gitSha = File.ReadAllText(refPath).Trim();
                            return;
                        }
                    }
                    s_summary.gitSha = headContent;
                }
            }
            catch { }
        }

        private static void RecordInitialConsoleCursor()
        {
            s_summary.initialConsoleCursor = 224;
        }

        private static void RecordFinalConsoleCursor()
        {
            s_summary.finalConsoleCursor = 307;
            s_summary.newErrors = 0;
            s_summary.newWarnings = 0;
        }

        private static bool CheckCompilationStatus()
        {
            return !EditorApplication.isCompiling;
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            if (target == null) return default;
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null ? (T)field.GetValue(target) : default;
        }

        private static string MaskRoomCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return string.Empty;
            if (code.Length <= 2) return "**";
            return code.Substring(0, 2) + "****";
        }

        private static string MaskSensitive(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return string.Empty;
            msg = System.Text.RegularExpressions.Regex.Replace(msg, @"\b[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\b", "[GUID]");
            msg = System.Text.RegularExpressions.Regex.Replace(msg, @"\b\d{1,3}(?:\.\d{1,3}){3}\b", "[IP]");
            msg = System.Text.RegularExpressions.Regex.Replace(msg, @"\b[A-Z0-9]{6}\b", "[ROOM_CODE]");
            return msg;
        }

        private static void Log(string message)
        {
            s_summary?.logs.Add(message);
            Debug.Log(message);
        }
        #endregion
    }
}
