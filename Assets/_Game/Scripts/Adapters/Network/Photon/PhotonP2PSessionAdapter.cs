using System;
using System.Collections.Generic;
using System.Buffers.Binary;
using System.Threading;
using Cysharp.Threading.Tasks;
using Photon.Realtime;
using ExitGames.Client.Photon;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;
using UnityEngine.SceneManagement;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Semari.Adapters.Network.Photon
{
    /// <summary>[기능]: Photon 방·시그널링과 Root P2P 채널/로비/씬 장벽을 연결한다. 실게임 바이트는 Photon으로 보내지 않는다. [작성자]: 윤승종</summary>
    public sealed class PhotonP2PSessionAdapter : ISessionPort, ILobbyPort, ILobbyUiPort, ILevelFlowPort, ILoadingStatusPort, IDisposable
    {
        private const string LobbyScene = "Lobby";
        private readonly P2PLinkHub m_hub;
        private readonly Func<PhotonRoomConfig> m_configSource;
        private readonly Func<double> m_clock;
        private readonly Func<string, CancellationToken, UniTask<bool>> m_loadScene;
        private readonly StageCatalog m_stageCatalog = new StageCatalog();
        private readonly LobbyRoster m_roster = new LobbyRoster();
        private readonly bool m_hasCustomLoader;
        private ushort m_selectedStage;
        private LoadingStatus m_loading;
        private byte m_lastReadyMask = 255;
        LoadingStatus ILoadingStatusPort.Current => m_loading;
        public event Action<LoadingStatus> Changed;
        private readonly Dictionary<int, uint> m_uiCommands = new Dictionary<int, uint>();
        private uint m_uiCommandId;
        private readonly int[] m_gameActors = new int[3];
        private readonly byte[] m_transitionPacket = new byte[64];
        private LoadBalancingClient m_client;
        private SessionCallbacks m_callbacks;
        private PhotonSignaling m_signaling;
        private PhotonRoomPolicy m_policy;
        private CancellationTokenSource m_sessionLifetime;
        private UniTaskCompletionSource<SessionResult> m_start;
        private UniTaskCompletionSource<SessionResult> m_flow;
        private UniTaskCompletionSource<bool> m_cas;
        private UniTaskCompletionSource m_shutdown;
        private string m_roomCode;
        private int m_sessionId;
        private int m_sceneOperationId;
        private int m_localActor;
        private int m_hostActor;
        private uint m_epoch;
        private bool m_requestedHost;
        private bool m_isActive;
        private bool m_isConnecting;
        private bool m_isClosing;
        private bool m_isSceneTransition;
        private bool m_isCommitting;
        private bool m_recoveryRequested;
        private bool m_gameCommitted;
        private bool m_isDisposed;
        private double m_connectDeadline;
        private double m_closeDeadline;
        private double m_requestDeadline;
        private LevelPhase m_levelPhase;
        public LobbySnapshot Current { get; private set; } = LobbySnapshot.Empty;
        public int LocalPlayerId => m_localActor;
        public LevelLoadContext CurrentLevelLoad => new LevelLoadContext(
            m_hub.Barrier.HasPending ? m_hub.Barrier.PendingGeneration : m_hub.Barrier.CommittedGeneration,
            m_hub.Barrier.HasPending ? m_hub.Barrier.PendingRetryCount : (m_hub.Barrier.IsPlaying ? m_hub.Barrier.CommittedRetryCount : 0));
        public event Action<RoomState> RoomChanged;
        public event Action SessionEnded;
        public event Action<LobbySnapshot> LobbyChanged;
        public event Action LinkStatusChanged;

        /// <summary>[기능]: DI의 동일 Root Hub와 오프라인 검사 가능한 설정·시계·로컬 씬 경계를 주입한다. [작성자]: 윤승종</summary>
        public PhotonP2PSessionAdapter(P2PLinkHub hub, Func<PhotonRoomConfig> configSource = null,
            Func<double> clock = null, Func<string, CancellationToken, UniTask<bool>> loadScene = null)
        {
            m_hub = hub ?? throw new ArgumentNullException(nameof(hub));
            m_configSource = configSource ?? LoadConfig;
            m_clock = clock ?? (() => Time.realtimeSinceStartupAsDouble);
            m_hasCustomLoader = loadScene != null;
            m_loadScene = loadScene ?? LoadLocalScene;
            m_hub.MessageReceived += HandleGameMessage;
            m_hub.PeerReady += HandlePeerReady;
            m_hub.PeerLeft += HandlePeerLeft;
            m_hub.LocalSignal += HandleLocalSignal;
            m_hub.LinkStatusChanged += HandleLinkStatusChanged;
        }

        /// <summary>[기능]: 기본 개발 설정만 읽는다. [작성자]: 윤승종</summary>
        private static PhotonRoomConfig LoadConfig() => PhotonRoomConfig.TryLoad(out PhotonRoomConfig config) ? config : null;

        /// <summary>[기능]: 호스트 생성을 시작하며 취소는 호출자의 대기만 취소한다. [작성자]: 윤승종</summary>
        public UniTask<SessionResult> StartHostAsync(string code, CancellationToken cancellationToken) => StartAsync(code, true, cancellationToken);

        /// <summary>[기능]: 코드 참가를 시작하며 Fusion AppId/Runner를 대체 경로로 사용하지 않는다. [작성자]: 윤승종</summary>
        public UniTask<SessionResult> StartClientAsync(string code, CancellationToken cancellationToken) => StartAsync(code, false, cancellationToken);

        /// <summary>[기능]: 세션당 단일 연결과 Service 루프를 연다. [작성자]: 윤승종</summary>
        private async UniTask<SessionResult> StartAsync(string code, bool host, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) { return SessionResult.Cancelled; }
            if (m_isDisposed || m_isActive || m_isConnecting || m_isClosing || string.IsNullOrWhiteSpace(code)) { return SessionResult.Failed; }
            PhotonRoomConfig config;
            try { config = m_configSource(); } catch { config = null; }
            if (config == null) { return SessionResult.Failed; }
            m_hub.ResetSession();
            m_uiCommands.Clear(); m_uiCommandId = 0;
            m_roomCode = code; m_requestedHost = host; m_isConnecting = true;
            m_epoch = host ? NewEpoch() : 0; m_gameCommitted = false;
            m_levelPhase = LevelPhase.None; m_requestDeadline = 0; m_isCommitting = false; m_recoveryRequested = false;
            m_start = new UniTaskCompletionSource<SessionResult>();
            var start = m_start;
            int session = ++m_sessionId;
            m_client = config.CreateClient();
            var client = m_client;
            m_callbacks = new SessionCallbacks(this, client, session);
            client.AddCallbackTarget(m_callbacks);
            m_sessionLifetime = new CancellationTokenSource();
            m_connectDeadline = m_clock() + 20;
            ServiceLoop(client, session, m_sessionLifetime.Token).Forget();
            if (!client.ConnectUsingSettings(config.CreateSettings())) { FailStart(); }
            try { return await start.Task.AttachExternalCancellation(ct); }
            catch (OperationCanceledException) { return SessionResult.Cancelled; }
        }

        /// <summary>[기능]: 단일 Update 지점에서 SDK와 Hub 및 만료를 처리한다. [작성자]: 윤승종</summary>
        private async UniTask ServiceLoop(LoadBalancingClient client, int session, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && IsCurrent(client, session))
                {
                    client.Service();
                    if (!m_isClosing) { m_hub.Poll(); }
                    CheckDeadlines();
                    if (IsHost && m_isActive && !m_isSceneTransition && m_roster.ExpireSwap(m_clock())) { PublishRoster(); EvaluateUiProgress(); }
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                }
            }
            catch (OperationCanceledException) { }
            catch
            {
                Debug.LogWarning("[PhotonP2PSessionAdapter] 통신 처리 중 오류가 발생했습니다.");
                if (IsCurrent(client, session)) { EndSession(); }
            }
        }

        /// <summary>[기능]: 명시 종료는 링크를 먼저 닫고 OpLeaveRoom(false)를 보낸다. SessionEnded는 발행하지 않는다. [작성자]: 윤승종</summary>
        public UniTask ShutdownAsync()
        {
            if (m_isDisposed) { return UniTask.CompletedTask; }
            if (m_shutdown != null) { return m_shutdown.Task; }
            if (m_client == null) { m_hub.ResetSession(); return UniTask.CompletedTask; }
            m_shutdown = new UniTaskCompletionSource();
            var completion = m_shutdown;
            m_isClosing = true; m_isActive = false; m_isConnecting = false; m_isSceneTransition = false;
            m_sceneOperationId++;
            m_start?.TrySetResult(SessionResult.Failed); m_flow?.TrySetResult(SessionResult.Failed); m_cas?.TrySetResult(false);
            m_hub.ResetSession();
            m_signaling?.Dispose(); m_signaling = null;
            m_closeDeadline = m_clock() + 5;
            if (!m_client.InRoom || !m_client.OpLeaveRoom(false)) { m_client.Disconnect(); }
            return completion.Task;
        }

        /// <summary>[기능]: 종료 확인/제한 시간 후 SDK 구독과 세션 수명만 정리하고 Root 채널은 보존한다. [작성자]: 윤승종</summary>
        private void FinishShutdown()
        {
            var completion = m_shutdown;
            var client = m_client;
            m_client = null; m_sessionId++;
            if (client != null)
            {
                if (m_callbacks != null) { client.RemoveCallbackTarget(m_callbacks); }
                client.Disconnect();
            }
            m_sceneOperationId++;
            m_sessionLifetime?.Cancel(); m_sessionLifetime?.Dispose(); m_sessionLifetime = null;
            m_client = null; m_callbacks = null; m_policy = null; m_shutdown = null;
            m_localActor = 0; m_hostActor = 0; m_epoch = 0;
            m_isClosing = false; m_isConnecting = false; m_isActive = false; m_isSceneTransition = false; m_isCommitting = false; m_recoveryRequested = false;
            Current = LobbySnapshot.Empty; Array.Clear(m_gameActors, 0, 3);
            m_selectedStage = 0; SetLoading(default);
            completion?.TrySetResult();
        }

        /// <summary>[기능]: 사용자 요청을 P2P ctrl로만 전송하거나 호스트 로스터에 적용한다. [작성자]: 윤승종</summary>
        public void RequestSelectAnimal(Animal animal)
        {
            // UI 방은 직접 선택 대신 호스트가 배정하고 교환한다.
        }

        /// <summary>[기능]: 준비 요청을 P2P ctrl로만 전달한다. [작성자]: 윤승종</summary>
        public void RequestSetReady(bool ready)
        {
            if (!m_isActive || m_isSceneTransition) { return; }
            if (IsHost) { if (m_roster.TryApplyReady(m_localActor, ready)) { PublishRoster(); EvaluateUiProgress(); } }
            else { SendLobbyRequest(WireMessageType.LobbyReady, LobbyWireCodec.EncodeReadyRequest(ready)); }
        }

        /// <summary>[기능]: 최초 시작은 호스트와 3인 로비 규칙·P2P 준비를 모두 요구한다. [작성자]: 윤승종</summary>
        public UniTask<SessionResult> StartLevelAsync()
        {
            if (!IsHost || !m_isActive || m_isSceneTransition || !LobbyUiRules.CanBeginSelectedStage(Current, m_stageCatalog) || !AllLinksHealthy()) { return UniTask.FromResult(SessionResult.Failed); }
            return RunLevelTransition(false);
        }

        /// <summary>[기능]: 클라이언트 요청 또는 호스트 재시작을 커밋 완료까지 기다린다. [작성자]: 윤승종</summary>
        public async UniTask<SessionResult> RestartLevelAsync()
        {
            if (!m_isActive || m_isSceneTransition || !m_gameCommitted || Current.Stage != LobbyStage.InLevel) { return SessionResult.Failed; }
            if (IsHost) { return await RunLevelTransition(true); }
            m_isSceneTransition = true; m_flow = new UniTaskCompletionSource<SessionResult>(); m_requestDeadline = m_clock() + 20;
            if (!SendEmptyRequest(WireMessageType.RequestRestart)) { m_isSceneTransition = false; return SessionResult.Failed; }
            return await m_flow.Task;
        }

        /// <summary>[기능]: 방 복귀는 호스트만 허용하고 Detached 호스트는 전원 오프라인으로 종료한다. [작성자]: 윤승종</summary>
        public UniTask<SessionResult> ReturnToRoomAsync()
        {
            if (!IsHost || !m_isActive || m_isSceneTransition || !m_gameCommitted) { return UniTask.FromResult(SessionResult.Failed); }
            if (m_hub.IsSignalingDetached(m_hostActor)) { EndSession(); return UniTask.FromResult(SessionResult.Failed); }
            return RunLobbyReturn();
        }

        /// <summary>[기능]: 표시용 연결 상태를 조회한다. [작성자]: 윤승종</summary>
        public LinkStatus GetLinkStatus(int actor) => actor == m_localActor && m_isActive ? LinkStatus.Connected : m_hub.GetLinkStatus(actor);

        private bool IsHost => m_localActor > 0 && m_localActor == m_hostActor;
        /// <summary>[기능]: SDK 인스턴스와 로컬 수명 세대를 함께 검사한다. [작성자]: 윤승종</summary>
        private bool IsCurrent(LoadBalancingClient client, int session) => !m_isDisposed && ReferenceEquals(client, m_client) && session == m_sessionId;

        /// <summary>[기능]: 0이 아닌 방 epoch를 발급한다. [작성자]: 윤승종</summary>
        private static uint NewEpoch()
        {
            uint epoch; do { epoch = unchecked((uint)PhotonSignaling.CreateOfferToken()); } while (epoch == 0); return epoch;
        }

        /// <summary>[기능]: 최초 ph1 서버 확정→로스터 동결→최종 Snapshot→LevelLoad 순서를 지킨다. [작성자]: 윤승종</summary>
        private async UniTask<SessionResult> RunLevelTransition(bool restart)
        {
            m_isSceneTransition = true; m_flow = new UniTaskCompletionSource<SessionResult>();
            var completion = m_flow; int session = m_sessionId;
            if (!restart)
            {
                if (!await ChangePhase(0, 1) || session != m_sessionId) { completion.TrySetResult(SessionResult.Failed); return SessionResult.Failed; }
                if (!m_roster.TryBeginSelectedStage()) { RecoverLoadFailure(); return await completion.Task; }
            }
            ushort stageId = restart ? m_selectedStage : m_roster.Snapshot.SelectedStageId;
            if (!m_stageCatalog.TryGet(stageId, out StageDefinition stage) || !stage.IsPlayable || string.IsNullOrEmpty(stage.SceneName))
            {
                RecoverLoadFailure();
                return await completion.Task;
            }
            m_selectedStage = stageId;
            SyncBarrierActors();
            var accepted = m_hub.Barrier.TryBeginHostLevelLoad(stageId, restart, m_clock(), out ushort generation, out ushort retry);
            if (accepted != TransitionAcceptStatus.AcceptedNew)
            {
                completion.TrySetResult(SessionResult.Failed);
                if (accepted == TransitionAcceptStatus.GenerationExhausted) { EndSession(); }
                else { RecoverLoadFailure(); }
                return SessionResult.Failed;
            }
            m_levelPhase = LevelPhase.Loading; m_hub.SetLevelPhase(m_levelPhase);
            if (!restart) { PublishRoster(); }
            var writer = new WireWriter(m_transitionPacket);
            LevelLoadBarrier.TryWriteLevelLoadPacket(ref writer, m_epoch, 0, generation, stageId, retry);
            m_hub.Broadcast(WireChannel.Ctrl, writer.WrittenSpan);
            SetLoading(new LoadingStatus(generation, stageId, 0, 0, true, false));
            m_lastReadyMask = 255;
            LoadTransitionScene(stage.SceneName, generation, BarrierSceneKind.Level).Forget();
            return await completion.Task;
        }

        /// <summary>[기능]: 무료 signaling이 분리된 클라이언트를 먼저 제거한 뒤 공통 로비 장벽을 연다. [작성자]: 윤승종</summary>
        private async UniTask<SessionResult> RunLobbyReturn()
        {
            if (m_hub.IsSignalingDetached(m_hostActor)) { EndSession(); return SessionResult.Failed; }
            m_isSceneTransition = true; m_flow = new UniTaskCompletionSource<SessionResult>();
            var completion = m_flow;
            for (int i = 0; i < 3; i++)
            {
                int actor = m_gameActors[i];
                if (actor > 0 && actor != m_localActor && m_hub.IsSignalingDetached(actor)) { m_hub.RemovePeer(actor); }
            }
            if (!BeginLobbyBarrier()) { completion.TrySetResult(SessionResult.Failed); EndSession(); }
            return await completion.Task;
        }

        /// <summary>[기능]: 실패 세대를 재사용하지 않고 새 로비 세대를 발급한다. [작성자]: 윤승종</summary>
        private bool BeginLobbyBarrier()
        {
            SyncBarrierActors();
            if (m_hub.Barrier.TryBeginHostReturnToRoom(m_clock(), out ushort generation) != TransitionAcceptStatus.AcceptedNew) { return false; }
            m_levelPhase = LevelPhase.Loading; m_hub.SetLevelPhase(m_levelPhase);
            var writer = new WireWriter(m_transitionPacket);
            LevelLoadBarrier.TryWriteReturnToRoomPacket(ref writer, m_epoch, generation, 0, Current.Revision + 1);
            m_hub.Broadcast(WireChannel.Ctrl, writer.WrittenSpan);
            LoadTransitionScene(LobbyScene, generation, BarrierSceneKind.Lobby).Forget();
            return true;
        }

        /// <summary>[기능]: 로컬 로드 완료만 관측한다. 레벨 동물 등록 완료 SceneReady는 Scoped 송신만 인정한다. [작성자]: 윤승종</summary>
        private async UniTask LoadTransitionScene(string scene, ushort generation, BarrierSceneKind kind)
        {
            int session = m_sessionId; int operation = ++m_sceneOperationId;
            bool loaded;
            try { loaded = m_hasCustomLoader ? await m_loadScene(scene, m_sessionLifetime.Token) : await LoadSceneWithProgress(scene, generation, session, operation, m_sessionLifetime.Token); }
            catch { loaded = false; }
            if (session != m_sessionId || operation != m_sceneOperationId || m_isClosing || m_isDisposed ||
                !m_hub.Barrier.HasPending || generation != m_hub.Barrier.PendingGeneration) { return; }
            if (!loaded)
            {
                if (kind == BarrierSceneKind.Level) SetLoading(new LoadingStatus(generation, m_selectedStage, m_loading.LocalProgress, m_loading.ReadyCount, false, true));
                ReportSceneStatus(generation, kind, false); return;
            }
            if (kind == BarrierSceneKind.Level) SetLoading(new LoadingStatus(generation, m_selectedStage, 1, m_loading.ReadyCount, true, false));
            // 로비는 Root가 로드 완료를 알 수 있다. 레벨에서는 가짜 Ready를 만들지 않는다.
            if (kind == BarrierSceneKind.Lobby) { ReportSceneStatus(generation, kind, true); }
        }

        /// <summary>[기능]: 실제 로드 결과를 호스트/로컬 loopback 한 경로로 전달한다. [작성자]: 윤승종</summary>
        private void ReportSceneStatus(ushort generation, BarrierSceneKind kind, bool ready)
        {
            var writer = new WireWriter(m_transitionPacket);
            LevelLoadBarrier.TryWriteSceneStatusPacket(ref writer, ready, m_epoch, 0, generation, kind);
            m_hub.Send(m_hostActor, WireChannel.Ctrl, writer.WrittenSpan);
        }

        /// <summary>[기능]: 초기 시작은 ph2 CAS 확인 뒤에만 세대·InLevel을 커밋한다. 다시하기는 ph2를 유지한다. [작성자]: 윤승종</summary>
        private async UniTask CommitLevel()
        {
            if (m_isCommitting) { return; }
            m_isCommitting = true; int session = m_sessionId; ushort generation = m_hub.Barrier.PendingGeneration;
            try
            {
                if (m_policy.Phase == 1 && !await ChangePhase(1, 2)) { return; }
                if (m_recoveryRequested || session != m_sessionId || m_isClosing || generation != m_hub.Barrier.PendingGeneration) { return; }
                if (m_hub.Barrier.TryCommitLevelBegin(generation) != TransitionAcceptStatus.AcceptedNew) { RecoverLoadFailure(); return; }
                SetLoading(new LoadingStatus(generation, m_selectedStage, 1, 3, false, false));
                m_gameCommitted = true; m_levelPhase = LevelPhase.Playing; m_hub.SetLevelPhase(m_levelPhase);
                var writer = new WireWriter(m_transitionPacket);
                LevelLoadBarrier.TryWriteLevelBeginPacket(ref writer, m_epoch, 0, generation, 0);
                m_hub.Broadcast(WireChannel.Ctrl, writer.WrittenSpan);
                m_hub.Send(m_localActor, WireChannel.Ctrl, writer.WrittenSpan);
                if (m_roster.Snapshot.Stage == LobbyStage.Starting) { m_roster.CompleteStart(); }
                PublishRoster(); m_isSceneTransition = false; m_requestDeadline = 0;
                m_flow?.TrySetResult(SessionResult.Success);
            }
            finally
            {
                if (session == m_sessionId)
                {
                    m_isCommitting = false;
                    if (m_recoveryRequested) { m_recoveryRequested = false; RecoverLoadFailure(); }
                }
            }
        }

        /// <summary>[기능]: 로비 장벽 성공→ph0 서버 확정→로스터 Lobby→방 개방 순서로 복귀한다. [작성자]: 윤승종</summary>
        private async UniTask CommitLobbyReturn()
        {
            if (m_isCommitting) { return; }
            m_isCommitting = true; int session = m_sessionId; ushort generation = m_hub.Barrier.PendingGeneration;
            try
            {
                bool confirmed = m_policy.Phase == 1 ? await ChangeFailedStartRecovery() : await ChangePhase(2, 0);
                if (!confirmed || session != m_sessionId || generation != m_hub.Barrier.PendingGeneration || m_isClosing) { return; }
                if (m_hub.Barrier.TryCommitLobbyReturn(generation) != TransitionAcceptStatus.AcceptedNew) { EndSession(); return; }
                if (!m_roster.ReturnToLobby())
                {
                    m_roster.AbortStart();
                    for (int i = 0; i < 3; i++) { if (m_gameActors[i] > 0) { m_roster.TryApplyReady(m_gameActors[i], false); } }
                }
                SetLoading(default);
                m_gameCommitted = false; m_isSceneTransition = false; m_levelPhase = LevelPhase.None;
                m_hub.SetLevelPhase(m_levelPhase);
                PublishRoster();
                m_client.CurrentRoom.IsOpen = true;
                m_flow?.TrySetResult(SessionResult.Success);
            }
            finally { if (session == m_sessionId) { m_isCommitting = false; } }
        }

        /// <summary>[기능]: 실패한 LevelLoad 번호를 폐기하고 Aborted(LoadFailed) 뒤 전원 로비 장벽으로 복구한다. [작성자]: 윤승종</summary>
        private void RecoverLoadFailure()
        {
            if (!IsHost || m_isClosing) { return; }
            if (m_isCommitting) { m_recoveryRequested = true; m_flow?.TrySetResult(SessionResult.Failed); return; }
            if (m_hub.Barrier.HasPending && m_hub.Barrier.PendingScene == BarrierSceneKind.Level)
            {
                ushort generation = m_hub.Barrier.PendingGeneration;
                byte mask = m_hub.Barrier.ReadyMask;
                m_hub.Broadcast(WireChannel.Ctrl, LobbyUiWireCodec.EncodeLoadingStatus(m_epoch, generation, m_selectedStage, mask, true));
                SetLoading(new LoadingStatus(generation, m_selectedStage, m_loading.LocalProgress, CountReady(mask), false, true));
            }
            m_sceneOperationId++; m_hub.Barrier.AbortPendingBarrier();
            m_levelPhase = LevelPhase.Aborted; m_hub.SetLevelPhase(m_levelPhase);
            PublishAborted(AbortReason.LoadFailed);
            m_flow?.TrySetResult(SessionResult.Failed); m_isSceneTransition = false;
            RunLobbyReturn().Forget();
        }

        /// <summary>[기능]: 정상 ph0→1→2→0 CAS만 요청한다. [작성자]: 윤승종</summary>
        private UniTask<bool> ChangePhase(int from, int to)
        {
            if (m_policy == null || !m_policy.BeginPhase(from, to, m_clock())) { return UniTask.FromResult(false); }
            return SendPendingCas();
        }

        /// <summary>[기능]: 초기 Starting 실패의 복구 전이만 별도로 허용한다. [작성자]: 윤승종</summary>
        private UniTask<bool> ChangeFailedStartRecovery()
        {
            if (!m_policy.BeginFailedStartRecovery(m_clock())) { return UniTask.FromResult(false); }
            return SendPendingCas();
        }

        /// <summary>[기능]: int 기대값의 CAS를 보내며 서버 콜백 이전에는 성공으로 처리하지 않는다. [작성자]: 윤승종</summary>
        private UniTask<bool> SendPendingCas()
        {
            m_cas = new UniTaskCompletionSource<bool>(); var completion = m_cas;
            if (m_policy.PendingKey == "ph" && m_policy.DesiredValue == 1) { m_client.CurrentRoom.IsOpen = false; }
            var desired = new Hashtable { { m_policy.PendingKey, m_policy.DesiredValue } };
            var expected = new Hashtable { { m_policy.PendingKey, m_policy.ExpectedValue } };
            if (!m_client.CurrentRoom.SetCustomProperties(desired, expected)) { completion.TrySetResult(false); FailStartOrFlow(); }
            return completion.Task;
        }

        /// <summary>[기능]: 시계 기반 연결/CAS/로드/닫기 만료를 처리하고 장벽 완료를 커밋한다. [작성자]: 윤승종</summary>
        private void CheckDeadlines()
        {
            double now = m_clock();
            if (m_isClosing) { if (now >= m_closeDeadline) { FinishShutdown(); } return; }
            if (m_isConnecting && now >= m_connectDeadline) { FailStart(); return; }
            if (m_policy?.IsExpired(now) == true) { m_cas?.TrySetResult(false); FailStartOrFlow(); return; }
            if (m_requestDeadline > 0 && now >= m_requestDeadline)
            {
                m_requestDeadline = 0; m_isSceneTransition = false; m_flow?.TrySetResult(SessionResult.Failed);
            }
            var barrier = m_hub.Barrier;
            if (!m_isActive || !barrier.HasPending || !IsHost) { return; }
            if (barrier.PendingScene == BarrierSceneKind.Lobby && m_hub.IsSignalingDetached(m_hostActor)) { EndSession(); return; }
            BarrierSceneKind scene = barrier.PendingScene;
            if (scene == BarrierSceneKind.Level && barrier.ReadyMask != m_lastReadyMask)
            {
                m_lastReadyMask = barrier.ReadyMask;
                int ready = CountReady(m_lastReadyMask);
                SetLoading(new LoadingStatus(barrier.PendingGeneration, m_selectedStage, m_loading.LocalProgress, ready, true, false));
                m_hub.Broadcast(WireChannel.Ctrl, LobbyUiWireCodec.EncodeLoadingStatus(m_epoch, barrier.PendingGeneration, m_selectedStage, m_lastReadyMask, false));
            }
            if (barrier.IsComplete())
            {
                if (scene == BarrierSceneKind.Level) { CommitLevel().Forget(); }
                else { CommitLobbyReturn().Forget(); }
                return;
            }
            if (barrier.TryCheckTimeout(now, out byte missing))
            {
                if (scene == BarrierSceneKind.Level) { RecoverLoadFailure(); }
                else
                {
                    int localSlot = Current.FindSlot(m_localActor);
                    if (localSlot < 0 || (missing & (1 << localSlot)) != 0) { EndSession(); return; }
                    for (int i = 0; i < 3; i++) { if ((missing & (1 << i)) != 0 && m_gameActors[i] > 0) { m_hub.RemovePeer(m_gameActors[i]); } }
                    if (!BeginLobbyBarrier()) { EndSession(); }
                }
                return;
            }
        }

        /// <summary>[기능]: 변경된 로딩 상태만 발행한다. [작성자]: 윤승종</summary>
        private void SetLoading(LoadingStatus value)
        {
            if (m_loading.Generation == value.Generation && m_loading.StageId == value.StageId && m_loading.LocalProgress == value.LocalProgress && m_loading.ReadyCount == value.ReadyCount && m_loading.IsWaiting == value.IsWaiting && m_loading.HasFailed == value.HasFailed) return;
            m_loading = value;
            Changed?.Invoke(value);
        }
        private static int CountReady(byte mask) => (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);
        private async UniTask<bool> LoadSceneWithProgress(string scene, ushort generation, int session, int operationId, CancellationToken token)
        {
            try
            {
                AsyncOperation operation = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
                if (operation == null) return false;
                while (!operation.isDone)
                {
                    if (token.IsCancellationRequested || session != m_sessionId || operationId != m_sceneOperationId || generation != m_hub.Barrier.PendingGeneration) return false;
                    if (m_hub.Barrier.PendingScene == BarrierSceneKind.Level)
                    {
                        float progress = Mathf.Clamp01(operation.progress);
                        SetLoading(new LoadingStatus(generation, m_selectedStage, progress, m_loading.ReadyCount, true, false));
                    }
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
                return true;
            }
            catch (OperationCanceledException) { return false; }
        }

        /// <summary>[기능]: 씬 작업의 실제 로드 완료만 반환한다. [작성자]: 윤승종</summary>
        private static async UniTask<bool> LoadLocalScene(string scene, CancellationToken ct)
        {
            try
            {
                var operation = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
                if (operation == null) { return false; }
                await operation.ToUniTask(cancellationToken: ct);
                return true;
            }
            catch (OperationCanceledException) { return false; }
            catch { Debug.LogWarning("[PhotonP2PSessionAdapter] 로컬 씬을 불러오지 못했습니다."); return false; }
        }

        /// <summary>[기능]: NameServer 연결 뒤에만 정확한 Create/Join 요청을 보낸다. [작성자]: 윤승종</summary>
        private void HandleMasterReady()
        {
            if (!m_isConnecting || m_isClosing) { return; }
            bool accepted = m_requestedHost
                ? m_client.OpCreateRoom(new EnterRoomParams { RoomName = m_roomCode, RoomOptions = PhotonRoomConfig.CreateRoomOptions(m_epoch) })
                : m_client.OpJoinRoom(new EnterRoomParams { RoomName = m_roomCode });
            if (!accepted) { FailStart(); }
        }

        /// <summary>[기능]: 생성자는 hs0→local CAS를 시작하고 참가자는 서버 방 identity를 검증한다. [작성자]: 윤승종</summary>
        private void HandleJoinedRoom()
        {
            if (m_isClosing || !m_isConnecting || m_client.CurrentRoom == null) { return; }
            m_localActor = m_client.LocalPlayer.ActorNumber;
            m_policy = new PhotonRoomPolicy(m_localActor);
            if (m_requestedHost)
            {
                if (!m_policy.BeginHostClaim(m_epoch, m_clock())) { FailStart(); return; }
                SendPendingCas().Forget();
            }
            else
            {
                if (!ReadRoomIdentity(out uint epoch, out int host, out int phase) || phase != 0 ||
                    !m_policy.Observe(epoch, host, phase, IsRoomMember(host), m_clock())) { FailStart(); return; }
                m_epoch = epoch; m_hostActor = host; InitializeTransport();
            }
        }

        /// <summary>[기능]: hs 불변성과 서버 CAS 확정만 처리하고 MasterClient 승격은 수행하지 않는다. [작성자]: 윤승종</summary>
        private void HandleProperties()
        {
            if (m_isClosing || m_client?.CurrentRoom == null || m_policy == null) { return; }
            if (m_policy.PendingKey == "hs" && m_client.CurrentRoom.CustomProperties["hs"] is int pendingHost && pendingHost == 0) { return; }
            if (!ReadRoomIdentity(out uint epoch, out int host, out int phase) ||
                !m_policy.Observe(epoch, host, phase, IsRoomMember(host), m_clock(),
                    m_gameCommitted && m_hub.IsSignalingDetached(host))) { FailStartOrFlow(); return; }
            m_hostActor = host;
            if (m_policy.PendingKey == null) { m_cas?.TrySetResult(true); }
            if (m_isClosing || m_client?.CurrentRoom == null) { return; }
            if (m_requestedHost && m_signaling == null)
            {
                InitializeTransport();
                m_client.CurrentRoom.IsOpen = true;
                m_isConnecting = false; m_isActive = true;
                m_start.TrySetResult(SessionResult.Success); PublishRoom();
            }
        }

        /// <summary>[기능]: 방 속성 숫자 타입과 호환 ID를 엄격하게 읽는다. [작성자]: 윤승종</summary>
        private bool ReadRoomIdentity(out uint epoch, out int host, out int phase)
        {
            var properties = m_client.CurrentRoom.CustomProperties;
            return PhotonRoomConfig.TryDecodeProperties(properties["v"], properties["ep"], properties["hs"], properties["ph"], out epoch, out host, out phase);
        }

        /// <summary>[기능]: 동일 Root Hub를 새 session에 설정하고 신호/멤버십 경계를 연결한다. [작성자]: 윤승종</summary>
        private void InitializeTransport()
        {
            m_hub.ConfigureSession(m_localActor, m_hostActor, m_epoch, PhotonRoomConfig.CompatibilityId);
            if (!IsHost) { m_connectDeadline = m_clock() + 45; }
            m_signaling = new PhotonSignaling(m_localActor, m_hostActor, m_epoch, IsRoomMember, SendPhotonSignal);
            m_signaling.Received += HandleRemoteSignal;
            m_signaling.Overflowed += m_hub.RemovePeer;
            if (IsHost)
            {
                m_roster.Reset(m_localActor); SyncRosterFromRoom(); m_roster.EnsureUiDefaults(m_epoch); PublishRoster();
                for (int i = 0; i < 3; i++)
                {
                    if (m_gameActors[i] > 0 && m_gameActors[i] != m_localActor) { m_hub.AddPeer(m_gameActors[i], (byte)i); }
                }
            }
        }

        /// <summary>[기능]: 실제 Photon 송신은 101~105/reliable/한 상대/무캐시만 허용한다. [작성자]: 윤승종</summary>
        private bool SendPhotonSignal(byte code, int actor, byte[] payload)
        {
            return m_client != null && m_client.InRoom && SignalCodec.IsDefinedEventCode((SignalEventCode)code) && IsRoomMember(actor) &&
                m_client.OpRaiseEvent(code, payload, new RaiseEventOptions { TargetActors = new[] { actor }, CachingOption = EventCaching.DoNotCache }, SendOptions.SendReliable);
        }

        /// <summary>[기능]: 현재 서버 방 멤버 여부만 반환한다. 게임 actor identity는 이 조회로 덮어쓰지 않는다. [작성자]: 윤승종</summary>
        private bool IsRoomMember(int actor) => actor > 0 && m_client?.CurrentRoom != null && m_client.CurrentRoom.Players.ContainsKey(actor);

        /// <summary>[기능]: 검증된 SDP 적용 요청 이후에만 버퍼 후보를 drain한다. [작성자]: 윤승종</summary>
        private void HandleRemoteSignal(int actor, SignalMessage message)
        {
            if (m_isClosing || message.SessionEpoch != m_epoch) { return; }
            m_hub.ReceiveSignal(actor, message);
            if (message.EventCode == SignalEventCode.Offer || message.EventCode == SignalEventCode.Answer) { m_signaling.MarkRemoteDescriptionSet(actor); }
        }

        /// <summary>[기능]: 로컬 RTC의 SDP/후보를 현재 attempt에만 실어 보낸다. [작성자]: 윤승종</summary>
        private void HandleLocalSignal(int actor, ushort attempt, ulong token, RtcEvent ev)
        {
            if (m_signaling == null || m_isClosing) { return; }
            switch (ev.Kind)
            {
                case RtcEventKind.LocalOffer: m_signaling.Send(actor, SignalEventCode.Offer, attempt, ev.Sdp, token: token); break;
                case RtcEventKind.LocalAnswer: m_signaling.Send(actor, SignalEventCode.Answer, attempt, ev.Sdp); break;
                case RtcEventKind.LocalCandidate: m_signaling.Send(actor, SignalEventCode.Candidate, attempt, ev.Candidate, ev.Mid); break;
                case RtcEventKind.IceGatheringDone: m_signaling.Send(actor, SignalEventCode.CandidatesDone, attempt); break;
            }
        }

        /// <summary>[기능]: Welcome 확정 후 클라이언트 접속을 완료하고 호스트 로비 스냅샷을 전송한다. [작성자]: 윤승종</summary>
        private void HandlePeerReady(int actor)
        {
            if (m_isClosing || m_isDisposed) { return; }
            if (IsHost) { PublishRoster(); EvaluateUiProgress(); }
            else if (actor == m_hostActor)
            {
                m_isConnecting = false; m_isActive = true; m_start?.TrySetResult(SessionResult.Success);
            }
            PublishRoom();
        }

        /// <summary>[기능]: P2P 영구 이탈은 호스트 종료 또는 슬롯 해제/Aborted로 반영한다. [작성자]: 윤승종</summary>
        private void HandlePeerLeft(int actor)
        {
            if (m_isClosing || m_isDisposed) { return; }
            if (actor == m_hostActor || !IsHost) { EndSession(); return; }
            for (int i = 0; i < 3; i++) { if (m_gameActors[i] == actor) { m_gameActors[i] = 0; } }
            m_signaling?.RemovePeer(actor);
            m_roster.SyncPlayers(m_gameActors, 3); SyncActorsFromSnapshot(m_roster.Snapshot); SyncBarrierActors();
            if (m_hub.Barrier.HasPending && m_hub.Barrier.PendingScene == BarrierSceneKind.Level) { RecoverLoadFailure(); }
            else if (m_gameCommitted && !m_isSceneTransition) { PublishAborted(AbortReason.PlayerLeft); }
            PublishRoster(); PublishRoom();
        }

        /// <summary>[기능]: 새 멤버는 로비 단계에서만 P2P 협상을 시작한다. [작성자]: 윤승종</summary>
        private void HandlePlayerEntered(Player player)
        {
            if (!IsHost || m_isClosing || m_isSceneTransition || m_gameCommitted || m_policy?.Phase != 0) { return; }
            int count = 0;
            for (int i = 0; i < m_gameActors.Length; i++)
            {
                if (m_gameActors[i] > 0) { m_memberScratch[count++] = m_gameActors[i]; }
            }
            // Photon 방에 남은 P2P 영구탈락 actor를 전체 멤버 재조회로 부활시키지 않는다.
            if (!player.IsInactive && m_roster.Snapshot.FindSlot(player.ActorNumber) < 0 && count < 3)
            {
                m_memberScratch[count++] = player.ActorNumber;
            }
            m_roster.SyncPlayers(m_memberScratch, count); m_roster.EnsureUiDefaults(m_epoch); SyncActorsFromSnapshot(m_roster.Snapshot);
            int slot = m_roster.Snapshot.FindSlot(player.ActorNumber);
            if (slot >= 0) { m_hub.AddPeer(player.ActorNumber, (byte)slot); }
            PublishRoster(); PublishRoom();
        }

        /// <summary>[기능]: Photon actor 제거와 레벨의 P2P actor 제거를 구분한다. [작성자]: 윤승종</summary>
        private void HandlePhotonLoss(int actor, bool localDisconnected)
        {
            if (m_isClosing) { if (localDisconnected) { FinishShutdown(); } return; }
            if (m_isConnecting || m_signaling == null) { FailStart(); return; }
            bool healthy = localDisconnected ? AllLinksHealthy() : m_hub.IsHealthyMember(actor);
            var decision = PhotonRoomPolicy.DecideLoss(m_gameCommitted, healthy, actor == m_hostActor || (localDisconnected && IsHost));
            if (decision == PhotonLossAction.Detach)
            {
                m_hub.MarkSignalingDetached(actor);
                if (m_hub.Barrier.HasPending && m_hub.Barrier.PendingScene == BarrierSceneKind.Lobby)
                {
                    if (actor == m_hostActor || localDisconnected) { EndSession(); }
                    else if (IsHost) { m_hub.RemovePeer(actor); }
                }
                return;
            }
            if (decision == PhotonLossAction.EndSession || localDisconnected) { EndSession(); }
            else { m_hub.RemovePeer(actor); }
        }

        /// <summary>[기능]: P2P 로비/전환 메시지만 Root가 소비한다. 25/26 실행은 Scoped LevelStateBridge 한 곳이 맡는다. [작성자]: 윤승종</summary>
        private void HandleGameMessage(int from, WireChannel channel, ReadOnlySpan<byte> bytes)
        {
            if (m_isClosing || m_isDisposed || !WireHeader.TryRead(bytes, out WireHeader header) || header.SessionEpoch != m_epoch) { return; }
            byte[] copy = m_gameScratch;
            bytes.CopyTo(copy); var reader = new WireReader(copy, 10, bytes.Length - 10);
            switch (header.MessageType)
            {
                case WireMessageType.LobbySelect:
                case WireMessageType.LobbyReady:
                    if (!IsHost || m_isSceneTransition || !LobbyWireCodec.TryReadRequest(new ArraySegment<byte>(copy, 10, 2), out byte kind, out byte value)) { return; }
                    if (header.MessageType == WireMessageType.LobbyReady && kind == LobbyWireCodec.KindReady)
                    { if (m_roster.TryApplyReady(from, value != 0)) { PublishRoster(); EvaluateUiProgress(); } }
                    break;
                case WireMessageType.UiSnapshot:
                    if (IsHost || from != m_hostActor || !LobbyUiWireCodec.TryReadSnapshot(bytes, out LobbySnapshot snapshot) ||
                        snapshot.HostPlayerId != m_hostActor || snapshot.Revision <= Current.Revision ||
                        (snapshot.Stage == LobbyStage.InLevel && !m_hub.Barrier.IsPlaying)) { return; }
                    if (snapshot.Stage == LobbyStage.Lobby && m_hub.Barrier.HasPending && m_hub.Barrier.PendingScene == BarrierSceneKind.Lobby)
                    {
                        if (m_hub.Barrier.TryCommitClientLobbyReturn(m_hub.Barrier.PendingGeneration, m_localActor) != TransitionAcceptStatus.AcceptedNew) { return; }
                        SetLoading(default);
                        m_isSceneTransition = false; m_gameCommitted = false; m_levelPhase = LevelPhase.None;
                        m_hub.SetLevelPhase(m_levelPhase); m_flow?.TrySetResult(SessionResult.Success);
                    }
                    Current = snapshot; SyncActorsFromSnapshot(snapshot); SyncBarrierActors(); LobbyChanged?.Invoke(Current); PublishRoom();
                    break;
                case WireMessageType.Nickname:
                case WireMessageType.SwapRequest:
                case WireMessageType.SwapReply:
                case WireMessageType.StageVote:
                    if (IsHost && !m_isSceneTransition) { ApplyUiPacket(from, header.MessageType, bytes); }
                    break;
                case WireMessageType.LevelLoad:
                    if (IsHost || from != m_hostActor || !LevelLoadBarrier.TryReadLevelLoadBody(ref reader, out ushort generation, out ushort level, out ushort retry) || generation != header.LevelGeneration) { return; }
                    if (!m_stageCatalog.TryGet(level, out StageDefinition receivedStage) || !receivedStage.IsPlayable || string.IsNullOrEmpty(receivedStage.SceneName) || Current.SelectedStageId != level) { return; }
                    SyncBarrierActors();
                    if (m_hub.Barrier.OnReceiveLevelLoad(generation, level, retry, m_clock()) != TransitionAcceptStatus.AcceptedNew) { return; }
                    m_isSceneTransition = true; m_requestDeadline = 0; m_levelPhase = LevelPhase.Loading; m_hub.SetLevelPhase(m_levelPhase);
                    m_selectedStage = level;
                    SetLoading(new LoadingStatus(generation, level, 0, 0, true, false));
                    LoadTransitionScene(receivedStage.SceneName, generation, BarrierSceneKind.Level).Forget();
                    break;
                case WireMessageType.SceneReady:
                case WireMessageType.SceneLoadFailed:
                    if (!IsHost || !LevelLoadBarrier.TryReadSceneStatusBody(ref reader, out ushort readyGen, out BarrierSceneKind scene) || readyGen != header.LevelGeneration) { return; }
                    if (header.MessageType == WireMessageType.SceneReady) { m_hub.Barrier.RecordSceneReady(from, readyGen, scene); }
                    else if (m_hub.Barrier.RecordSceneLoadFailed(from, readyGen, scene))
                    {
                        if (scene == BarrierSceneKind.Level) { RecoverLoadFailure(); }
                        else if (from == m_localActor) { EndSession(); }
                        else { m_hub.RemovePeer(from); if (!BeginLobbyBarrier()) { EndSession(); } }
                    }
                    break;
                case WireMessageType.LoadingReadyStatus:
                    if (!IsHost && from == m_hostActor && LobbyUiWireCodec.TryReadLoadingStatus(bytes, out ushort statusGen, out ushort statusStage, out byte readyMask, out bool failed) && statusGen == m_hub.Barrier.PendingGeneration && statusStage == m_selectedStage)
                    {
                        SetLoading(new LoadingStatus(statusGen, statusStage, m_loading.LocalProgress, CountReady(readyMask), !failed, failed));
                    }
                    break;
                case WireMessageType.LevelBegin:
                    // 호스트는 이미 커밋했다. local loopback은 Scoped에만 전달하고 재커밋하지 않는다.
                    if (IsHost || from != m_hostActor || !LevelLoadBarrier.TryReadLevelBeginBody(ref reader, out ushort beginGen, out _) || beginGen != header.LevelGeneration) { return; }
                    if (m_hub.Barrier.TryCommitClientLevelBegin(beginGen, m_localActor) != TransitionAcceptStatus.AcceptedNew) { return; }
                    SetLoading(new LoadingStatus(beginGen, m_selectedStage, 1, 3, false, false));
                    m_gameCommitted = true; m_isSceneTransition = false; m_requestDeadline = 0; m_levelPhase = LevelPhase.Playing;
                    m_hub.SetLevelPhase(m_levelPhase); m_flow?.TrySetResult(SessionResult.Success);
                    break;
                case WireMessageType.ReturnToRoom:
                    if (IsHost || from != m_hostActor || !LevelLoadBarrier.TryReadReturnToRoomBody(ref reader, out _)) { return; }
                    if (m_hub.IsSignalingDetached(m_localActor)) { EndSession(); return; }
                    SyncBarrierActors();
                    if (m_hub.Barrier.OnReceiveReturnToRoom(header.LevelGeneration, m_clock()) != TransitionAcceptStatus.AcceptedNew) { return; }
                    m_flow?.TrySetResult(SessionResult.Failed); m_flow = null;
                    m_isSceneTransition = true; m_levelPhase = LevelPhase.Loading; m_hub.SetLevelPhase(m_levelPhase);
                    LoadTransitionScene(LobbyScene, header.LevelGeneration, BarrierSceneKind.Lobby).Forget();
                    break;
                case WireMessageType.LevelState:
                    if (!IsHost && LevelStateRecord.TryRead(ref reader, out LevelStateRecord state)) { m_levelPhase = state.Phase; }
                    break;
            }
        }
        private readonly byte[] m_gameScratch = new byte[WireHeader.MaxControlMessageBytes];

        /// <summary>[기능]: 기존 LobbyWireCodec 바이트를 공통 헤더 뒤에 그대로 싣는다. [작성자]: 윤승종</summary>
        private void SendLobbyRequest(WireMessageType type, byte[] body)
        {
            byte[] packet = new byte[WireHeader.ByteSize + body.Length];
            var writer = new WireWriter(packet); new WireHeader(type, m_epoch, 0, 0).TryWrite(ref writer);
            writer.TryWriteBytes(body); m_hub.Send(m_hostActor, WireChannel.Ctrl, writer.WrittenSpan);
        }

        /// <summary>[기능]: UI 명령을 호스트 권위 경로에 전달한다. [작성자]: 윤승종</summary>
        public void RequestNickname(string nickname) => SendUiPacket(LobbyUiWireCodec.EncodeNickname(m_epoch, NextUiCommand(), nickname));
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        public void RequestSwap(int targetPlayerId, int expectedRevision) => SendUiPacket(LobbyUiWireCodec.EncodeSwapRequest(m_epoch, NextUiCommand(), targetPlayerId, expectedRevision));
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        public void ReplySwap(uint requestId, bool accept) => SendUiPacket(LobbyUiWireCodec.EncodeSwapReply(m_epoch, requestId, accept));
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        public void RequestStageVote(ushort stageId) => SendUiPacket(LobbyUiWireCodec.EncodeStageVote(m_epoch, NextUiCommand(), stageId));
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private uint NextUiCommand()
        {
            m_uiCommandId++;
            if (m_uiCommandId == 0)
            {
                m_uiCommandId++;
            }

            return m_uiCommandId;
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void SendUiPacket(byte[] packet)
        {
            if (!m_isActive || m_isSceneTransition || packet == null)
            {
                return;
            }

            if (IsHost)
            {
                ApplyUiPacket(m_localActor, (WireMessageType)packet[1], packet);
            }
            else
            {
                m_hub.Send(m_hostActor, WireChannel.Ctrl, packet);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void ApplyUiPacket(int actor, WireMessageType type, ReadOnlySpan<byte> packet)
        {
            if (m_roster.Snapshot.FindSlot(actor) < 0)
            {
                return;
            }

            uint id = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(10));
            if (id == 0)
            {
                return;
            }

            if (type != WireMessageType.SwapReply)
            {
                if (m_uiCommands.TryGetValue(actor, out uint previous) && id <= previous)
                {
                    return;
                }

                m_uiCommands[actor] = id;
            }

            bool changed = false;
            switch (type)
            {
                case WireMessageType.Nickname:
                    if (LobbyUiWireCodec.TryReadNickname(packet, out _, out string name))
                    {
                        changed = m_roster.TryApplyNickname(actor, name);
                    }

                    break;
                case WireMessageType.SwapRequest:
                    changed = m_roster.TryRequestSwap(actor, BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(14)), BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(18)), m_clock());
                    break;
                case WireMessageType.SwapReply:
                    if (packet[14] <= 1)
                    {
                        changed = m_roster.TryReplySwap(actor, id, packet[14] == 1, m_clock());
                    }

                    break;
                case WireMessageType.StageVote:
                    changed = m_roster.TryApplyStageVote(actor, BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(14)));
                    break;
            }

            if (changed)
            {
                PublishRoster();
                EvaluateUiProgress();
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void EvaluateUiProgress()
        {
            if (m_roster.TryEnterStageSelection())
            {
                PublishRoster();
            }

            if (!m_isSceneTransition && AllLinksHealthy() && LobbyUiRules.CanBeginSelectedStage(m_roster.Snapshot, m_stageCatalog))
            {
                RunLevelTransition(false).Forget();
            }
        }

        /// <summary>[기능]: 레벨 제어 요청을 P2P로만 전송한다. [작성자]: 윤승종</summary>
        private bool SendEmptyRequest(WireMessageType type)
        {
            var writer = new WireWriter(m_transitionPacket);
            WireHeader.TryWriteEmptyControlPacket(ref writer, type, m_epoch, m_hub.Barrier.CommittedGeneration, 0);
            return m_hub.Send(m_hostActor, WireChannel.Ctrl, writer.WrittenSpan);
        }

        /// <summary>[기능]: 권위 로스터를 로컬 이벤트와 원격 ctrl로 발행한다. Starting과 InLevel 순서를 보존한다. [작성자]: 윤승종</summary>
        private void PublishRoster()
        {
            if (!IsHost || m_isClosing) { return; }
            Current = m_roster.Snapshot; SyncActorsFromSnapshot(Current);
            byte[] packet = LobbyUiWireCodec.EncodeSnapshot(m_epoch, Current);
            m_hub.Broadcast(WireChannel.Ctrl, packet);
            LobbyChanged?.Invoke(Current);
            PublishRoom();
        }

        /// <summary>[기능]: 레벨 로드/이탈 실패를 공통 LevelState 바이트로 알린다. [작성자]: 윤승종</summary>
        private void PublishAborted(AbortReason reason)
        {
            m_levelPhase = LevelPhase.Aborted; m_hub.SetLevelPhase(m_levelPhase);
            var state = new LevelStateRecord(LevelPhase.Aborted, false, 0, 0, m_hub.Barrier.CommittedRetryCount, reason);
            var writer = new WireWriter(m_transitionPacket);
            LevelStateRecord.TryWritePacket(ref writer, m_epoch, m_hub.Barrier.CommittedGeneration, 0, in state);
            m_hub.Broadcast(WireChannel.Ctrl, writer.WrittenSpan);
            m_hub.Send(m_localActor, WireChannel.Ctrl, writer.WrittenSpan);
        }

        /// <summary>[기능]: 최초 로비에서만 Photon 멤버십을 로스터로 반영한다. [작성자]: 윤승종</summary>
        private void SyncRosterFromRoom()
        {
            int count = 0;
            foreach (var pair in m_client.CurrentRoom.Players)
            {
                if (!pair.Value.IsInactive && count < 3) { m_memberScratch[count++] = pair.Key; }
            }
            m_roster.SyncPlayers(m_memberScratch, count); m_roster.EnsureUiDefaults(m_epoch); SyncActorsFromSnapshot(m_roster.Snapshot);
        }
        private readonly int[] m_memberScratch = new int[3];

        /// <summary>[기능]: 동결된 슬롯의 game actor를 보관하며 Photon-only 손실로 바꾸지 않는다. [작성자]: 윤승종</summary>
        private void SyncActorsFromSnapshot(LobbySnapshot snapshot)
        {
            m_gameActors[0] = snapshot.Slot0.PlayerId;
            m_gameActors[1] = snapshot.Slot1.PlayerId;
            m_gameActors[2] = snapshot.Slot2.PlayerId;
        }

        /// <summary>[기능]: Root Hub의 유일한 세대 장벽에 슬롯 바인딩만 설정한다. [작성자]: 윤승종</summary>
        private void SyncBarrierActors() => m_hub.Barrier.SetActors(m_gameActors[0], m_gameActors[1], m_gameActors[2]);

        /// <summary>[기능]: HostPaused·Unstable을 포함해 모든 원격 게임 멤버가 살아 있는지 판정한다. [작성자]: 윤승종</summary>
        private bool AllLinksHealthy()
        {
            for (int i = 0; i < 3; i++)
            {
                int actor = m_gameActors[i];
                if (actor > 0 && actor != m_localActor && !m_hub.IsHealthyMember(actor)) { return false; }
            }
            return true;
        }

        /// <summary>[기능]: 화면에는 계정/개발 경로 대신 기존 RoomState만 전달한다. [작성자]: 윤승종</summary>
        private void PublishRoom()
        {
            if (!m_isActive) { return; }
            int count = 0; for (int i = 0; i < 3; i++) { if (m_gameActors[i] > 0) { count++; } }
            RoomChanged?.Invoke(new RoomState(m_roomCode, count, 3, IsHost));
        }

        /// <summary>[기능]: 전송 상태 변경을 기존 표시 Port로 중계한다. [작성자]: 윤승종</summary>
        private void HandleLinkStatusChanged()
        {
            LinkStatusChanged?.Invoke();
            if (IsHost && m_isActive && !m_isSceneTransition) { EvaluateUiProgress(); }
        }

        /// <summary>[기능]: 아직 성립하지 않은 접속은 Failed로 완료하며 가짜 SessionEnded를 만들지 않는다. [작성자]: 윤승종</summary>
        private void FailStart()
        {
            Debug.LogWarning("[PhotonP2PSessionAdapter] 방 연결을 완료하지 못했습니다.");
            m_start?.TrySetResult(SessionResult.Failed);
            ShutdownAsync().Forget();
        }

        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void FailRoomCodeCollision()
        {
            m_start?.TrySetResult(SessionResult.RoomCodeCollision);
            ShutdownAsync().Forget();
        }

        /// <summary>[기능]: CAS/identity 실패는 성립 여부에 따라 실패 또는 외부 종료로 정리한다. [작성자]: 윤승종</summary>
        private void FailStartOrFlow()
        {
            m_cas?.TrySetResult(false); m_flow?.TrySetResult(SessionResult.Failed);
            if (m_isActive) { EndSession(); } else { FailStart(); }
        }

        /// <summary>[기능]: 외부 종료는 성립된 세션에만 한 번 알리고 동일 종료 경로로 정리한다. [작성자]: 윤승종</summary>
        private void EndSession()
        {
            if (m_isClosing || m_isDisposed) { return; }
            bool wasActive = m_isActive; m_isActive = false;
            if (wasActive) { SessionEnded?.Invoke(); }
            m_start?.TrySetResult(SessionResult.Failed); m_flow?.TrySetResult(SessionResult.Failed);
            ShutdownAsync().Forget();
        }

        /// <summary>[기능]: Root 해제에서만 최종 RTC 드라이버를 Dispose하고 모든 구독을 해제한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            if (m_isDisposed) { return; }
            m_isDisposed = true; m_isClosing = true;
            m_start?.TrySetResult(SessionResult.Failed); m_flow?.TrySetResult(SessionResult.Failed); m_cas?.TrySetResult(false);
            m_hub.MessageReceived -= HandleGameMessage; m_hub.PeerReady -= HandlePeerReady; m_hub.PeerLeft -= HandlePeerLeft;
            m_hub.LocalSignal -= HandleLocalSignal; m_hub.LinkStatusChanged -= HandleLinkStatusChanged;
            m_hub.ResetSession(); m_signaling?.Dispose(); m_signaling = null;
            if (m_client?.InRoom == true) { m_client.OpLeaveRoom(false); }
            FinishShutdown(); m_hub.Dispose();
            RoomChanged = null; SessionEnded = null; LobbyChanged = null; LinkStatusChanged = null; Changed = null;
        }

        /// <summary>[기능]: SDK 콜백에 client 참조/세션 fence를 캡처해 이전 세션 콜백을 폐기한다. [작성자]: 윤승종</summary>
        private sealed class SessionCallbacks : IConnectionCallbacks, IMatchmakingCallbacks, IInRoomCallbacks, IOnEventCallback
        {
            private readonly PhotonP2PSessionAdapter m_owner;
            private readonly LoadBalancingClient m_client;
            private readonly int m_session;
            private bool IsCurrent => m_owner.IsCurrent(m_client, m_session);
            /// <summary>[기능]: 현재 SDK 인스턴스의 수명을 고정한다. [작성자]: 윤승종</summary>
            public SessionCallbacks(PhotonP2PSessionAdapter owner, LoadBalancingClient client, int session) { m_owner = owner; m_client = client; m_session = session; }
            /// <summary>[기능]: Master 확정 이전 Connected는 방 입장으로 취급하지 않는다. [작성자]: 윤승종</summary>
            public void OnConnected() { }
            /// <summary>[기능]: 확정 Master 연결을 처리한다. [작성자]: 윤승종</summary>
            public void OnConnectedToMaster() { if (IsCurrent) { m_owner.HandleMasterReady(); } }
            /// <summary>[기능]: 연결 손실/명시 종료를 구분한다. [작성자]: 윤승종</summary>
            public void OnDisconnected(DisconnectCause cause) { if (IsCurrent) { m_owner.HandlePhotonLoss(m_owner.m_localActor, true); } }
            /// <summary>[기능]: 고정 kr 경로에서 별도 지역 선택을 하지 않는다. [작성자]: 윤승종</summary>
            public void OnRegionListReceived(RegionHandler handler) { }
            /// <summary>[기능]: 사용자 인증 응답값을 저장하거나 로그에 쓰지 않는다. [작성자]: 윤승종</summary>
            public void OnCustomAuthenticationResponse(Dictionary<string, object> data) { }
            /// <summary>[기능]: 인증 실패는 값 없이 일반 실패로 처리한다. [작성자]: 윤승종</summary>
            public void OnCustomAuthenticationFailed(string message) { if (IsCurrent) { m_owner.FailStart(); } }
            /// <summary>[기능]: Create 성공만으로 hs 확정을 가정하지 않는다. [작성자]: 윤승종</summary>
            public void OnCreatedRoom() { }
            /// <summary>[기능]: 방 생성 실패를 전달한다. [작성자]: 윤승종</summary>
            public void OnCreateRoomFailed(short code, string message)
            {
                if (!IsCurrent)
                {
                    return;
                }
                if (code == ErrorCode.GameIdAlreadyExists)
                {
                    m_owner.FailRoomCodeCollision();
                }
                else
                {
                    m_owner.FailStart();
                }
            }
            /// <summary>[기능]: 서버의 방 참가 완료를 전달한다. [작성자]: 윤승종</summary>
            public void OnJoinedRoom() { if (IsCurrent) { m_owner.HandleJoinedRoom(); } }
            /// <summary>[기능]: 코드 참가 실패를 전달한다. [작성자]: 윤승종</summary>
            public void OnJoinRoomFailed(short code, string message) { if (IsCurrent) { m_owner.FailStart(); } }
            /// <summary>[기능]: 사용하지 않는 랜덤 참가 실패도 일반 실패로 닫는다. [작성자]: 윤승종</summary>
            public void OnJoinRandomFailed(short code, string message) { if (IsCurrent) { m_owner.FailStart(); } }
            /// <summary>[기능]: 명시 퇴장 확인 뒤 소켓을 닫는다. 임의 방 손실은 TTL0 정책을 따른다. [작성자]: 윤승종</summary>
            public void OnLeftRoom()
            {
                if (!IsCurrent) { return; }
                if (m_owner.m_isClosing) { m_client.Disconnect(); }
                else { m_owner.HandlePhotonLoss(m_owner.m_localActor, true); }
            }
            /// <summary>[기능]: 로비 신규 멤버를 처리한다. [작성자]: 윤승종</summary>
            public void OnPlayerEnteredRoom(Player player) { if (IsCurrent) { m_owner.HandlePlayerEntered(player); } }
            /// <summary>[기능]: Photon-only 손실의 게임 identity를 먼저 판정한다. [작성자]: 윤승종</summary>
            public void OnPlayerLeftRoom(Player player) { if (IsCurrent) { m_owner.HandlePhotonLoss(player.ActorNumber, false); } }
            /// <summary>[기능]: 방 속성 서버 확정을 처리한다. [작성자]: 윤승종</summary>
            public void OnRoomPropertiesUpdate(Hashtable changed) { if (IsCurrent) { m_owner.HandleProperties(); } }
            /// <summary>[기능]: Photon player properties로 게임/로비 데이터를 받지 않는다. [작성자]: 윤승종</summary>
            public void OnPlayerPropertiesUpdate(Player player, Hashtable changed) { }
            /// <summary>[기능]: Host Migration을 하지 않으므로 Master 승격을 무시한다. [작성자]: 윤승종</summary>
            public void OnMasterClientSwitched(Player player) { }
            /// <summary>[기능]: 허용 시그널만 실제 Sender와 함께 검증기로 넘긴다. [작성자]: 윤승종</summary>
            public void OnEvent(EventData ev)
            {
                if (IsCurrent && !m_owner.m_isClosing && ev.CustomData is byte[] bytes) { m_owner.m_signaling?.Receive(ev.Sender, ev.Code, bytes); }
            }
            /// <summary>[기능]: 친구 조회 기능을 호출하지 않으며 응답값도 사용하지 않는다. [작성자]: 윤승종</summary>
            public void OnFriendListUpdate(List<FriendInfo> friends) { }
        }
    }
}
