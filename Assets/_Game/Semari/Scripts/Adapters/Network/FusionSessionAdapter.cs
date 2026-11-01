using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Fusion;
using Fusion.Sockets;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Semari.Adapters.Network
{
    /// <summary>
    /// [기능]: ISessionPort 및 ILobbyPort의 Photon Fusion 구현.
    ///         Runner 생성·시작·종료, ReliableData 기반 로비 동기화 및 씬 로드를 담당한다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-10-29
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: ILobbyPort 구현, ReliableData 통신, 호스트 Roster 관리, 씬 로드 및 시작 게이트 추가
    /// </summary>
    public sealed class FusionSessionAdapter : ISessionPort, ILobbyPort, IDisposable
    {
        #region 상수 (Constants)
        private const int MaxPlayers = 3;
        private const string RunnerObjectName = "SemariNetworkRunner";
        private const string LevelEntryScenePath = "Assets/_Game/Semari/Scenes/Semari_LevelEntry.unity";
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly CancellationTokenSource m_lifetimeCts = new CancellationTokenSource();
        private readonly LobbyRoster m_roster = new LobbyRoster();
        private readonly int[] m_activeIds = new int[MaxPlayers];
        private NetworkRunner m_runner;
        private string m_roomCode = string.Empty;
        private LobbySnapshot m_current = LobbySnapshot.Empty;
        private int m_reliableSequence;
        private bool m_isStarting;
        private bool m_isSessionActive;
        private bool m_isDisposed;
        #endregion

        #region 이벤트 (Events)
        public event Action<RoomState> RoomChanged;
        public event Action SessionEnded;
        public event Action<LobbySnapshot> LobbyChanged;
        #endregion

        #region 프로퍼티 (Properties)
        public LobbySnapshot Current => m_current;

        public int LocalPlayerId => m_runner != null && m_runner.IsRunning
            ? m_runner.LocalPlayer.RawEncoded
            : LobbySlot.EmptyPlayerId;
        #endregion

        #region ISessionPort 구현 (ISessionPort Implementation)
        /// <summary>
        /// [기능]: 호스트로 세션을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken cancellationToken)
        {
            return StartAsync(GameMode.Host, roomCode, cancellationToken);
        }

        /// <summary>
        /// [기능]: 클라이언트로 세션에 참가한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartClientAsync(string roomCode, CancellationToken cancellationToken)
        {
            return StartAsync(GameMode.Client, roomCode, cancellationToken);
        }

        /// <summary>
        /// [기능]: 현재 Runner를 종료하고 완료까지 기다린다. 자발적 종료이므로 SessionEnded를 내지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask ShutdownAsync()
        {
            NetworkRunner runner = m_runner;
            if (ReferenceEquals(runner, null))
            {
                return UniTask.CompletedTask;
            }
            return ShutdownRunnerAsync(runner);
        }
        #endregion

        #region ILobbyPort 구현 (ILobbyPort Implementation)
        /// <summary>
        /// [기능]: 동물 선택을 요청한다. 호스트는 직접 적용 및 브로드캐스트, 클라이언트는 서버로 전송.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestSelectAnimal(Animal animal)
        {
            NetworkRunner runner = m_runner;
            if (!m_isSessionActive || runner == null || !runner.IsRunning)
            {
                return;
            }

            if (runner.IsServer)
            {
                if (m_roster.TryApplySelect(runner.LocalPlayer.RawEncoded, animal))
                {
                    BroadcastRoster(runner);
                }
            }
            else
            {
                byte[] bytes = LobbyWireCodec.EncodeSelectRequest(animal);
                ReliableKey key = LobbyWireCodec.CreateKey(LobbyWireCodec.KindSelect, unchecked(++m_reliableSequence));
                runner.SendReliableDataToServer(key, bytes);
            }
        }

        /// <summary>
        /// [기능]: 준비 상태를 요청한다. 호스트는 직접 적용 및 브로드캐스트, 클라이언트는 서버로 전송.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestSetReady(bool isReady)
        {
            NetworkRunner runner = m_runner;
            if (!m_isSessionActive || runner == null || !runner.IsRunning)
            {
                return;
            }

            if (runner.IsServer)
            {
                if (m_roster.TryApplyReady(runner.LocalPlayer.RawEncoded, isReady))
                {
                    BroadcastRoster(runner);
                }
            }
            else
            {
                byte[] bytes = LobbyWireCodec.EncodeReadyRequest(isReady);
                ReliableKey key = LobbyWireCodec.CreateKey(LobbyWireCodec.KindReady, unchecked(++m_reliableSequence));
                runner.SendReliableDataToServer(key, bytes);
            }
        }

        /// <summary>
        /// [기능]: 호스트가 레벨 진입 씬으로의 전환을 비동기 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask<SessionResult> StartLevelAsync()
        {
            NetworkRunner runner = m_runner;
            if (!m_isSessionActive || runner == null || !runner.IsServer || !m_roster.TryBeginStart())
            {
                return SessionResult.Failed;
            }
            bool wasClosed = false;
            try
            {
                BroadcastRoster(runner);

                int buildIndex = SceneUtility.GetBuildIndexByScenePath(LevelEntryScenePath);
                if (buildIndex < 0)
                {
                    Debug.LogError($"[FusionSessionAdapter] 빌드 세팅에 레벨 진입 씬이 없습니다: {LevelEntryScenePath}");
                    FailStart(runner, wasClosed);
                    return SessionResult.Failed;
                }

                CollectActivePlayers(runner, out int activeCount);
                m_roster.SyncPlayers(m_activeIds, activeCount);
                if (m_roster.Snapshot.Stage != LobbyStage.Starting || !LobbyRules.HasReadyPlayers(m_roster.Snapshot))
                {
                    Debug.LogWarning("[FusionSessionAdapter] 로드 직전 3인 조건이 충족되지 않아 시작을 취소합니다.");
                    FailStart(runner, wasClosed);
                    return SessionResult.Failed;
                }

                if (runner.SessionInfo != null)
                {
                    runner.SessionInfo.IsOpen = false;
                    wasClosed = true;
                }

                await runner.LoadScene(SceneRef.FromIndex(buildIndex));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[FusionSessionAdapter] StartLevelAsync 처리 중 예외가 발생했습니다: {exception.Message}");
                FailStart(runner, wasClosed);
                return SessionResult.Failed;
            }

            if (!ReferenceEquals(m_runner, runner) || !m_isSessionActive)
            {
                Debug.LogWarning("[FusionSessionAdapter] LoadScene 대기 중 세션이 종료되었거나 Runner가 교체되었습니다.");
                return SessionResult.Failed;
            }

            m_roster.CompleteStart();
            BroadcastRoster(runner);
            return SessionResult.Success;
        }

        /// <summary>
        /// [기능]: 레벨 시작 실패 시 현재 Runner/세션 일치일 때만 안전하게 시작 상태를 롤백하고 방을 다시 연다.
        /// [작성자]: 윤승종
        /// </summary>
        private void FailStart(NetworkRunner runner, bool wasClosed)
        {
            if (ReferenceEquals(m_runner, runner) && m_isSessionActive)
            {
                m_roster.AbortStart();
                if (wasClosed && runner.SessionInfo != null)
                {
                    runner.SessionInfo.IsOpen = true;
                }
                BroadcastRoster(runner);
            }
        }
        #endregion

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: Root 스코프 파괴 시 VContainer가 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }
            m_isDisposed = true;
            m_lifetimeCts.Cancel();
            m_lifetimeCts.Dispose();
            if (!m_isStarting)
            {
                ShutdownAsync().Forget();
            }
        }
        #endregion

        #region 내부 세션 제어 (Session Control)
        /// <summary>
        /// [기능]: Runner를 만들고 세션을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTask<SessionResult> StartAsync(GameMode mode, string roomCode, CancellationToken cancellationToken)
        {
            if (m_isDisposed || !ReferenceEquals(m_runner, null))
            {
                Debug.LogWarning("[FusionSessionAdapter] 이전 Runner가 아직 정리 중이거나 해제된 상태라 시작을 거부합니다.");
                return SessionResult.Failed;
            }

            m_current = LobbySnapshot.Empty;
            m_roomCode = roomCode;
            NetworkRunner runner = CreateRunner();
            m_runner = runner;
            m_isStarting = true;

            StartGameResult result;
            Task<StartGameResult> startTask = null;
            try
            {
                startTask = runner.StartGame(new StartGameArgs
                {
                    GameMode = mode,
                    SessionName = roomCode,
                    PlayerCount = MaxPlayers,
                    SceneManager = runner.GetComponent<NetworkSceneManagerDefault>(),
                });
                using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, m_lifetimeCts.Token))
                {
                    result = await startTask.AsUniTask().AttachExternalCancellation(linked.Token);
                }
            }
            catch (OperationCanceledException)
            {
                m_isStarting = false;
                Debug.Log("[FusionSessionAdapter] 세션 시작 대기가 취소되었습니다. 원작업 완료 후 같은 Runner를 정리합니다.");
                CleanupLateStartAsync(runner, startTask).Forget();
                return SessionResult.Cancelled;
            }
            catch (Exception exception)
            {
                m_isStarting = false;
                Debug.LogWarning($"[FusionSessionAdapter] 세션 시작 중 예외가 발생했습니다: {exception.Message}");
                await ShutdownRunnerAsync(runner);
                return SessionResult.Failed;
            }

            m_isStarting = false;
            if (!result.Ok || !ReferenceEquals(m_runner, runner))
            {
                Debug.LogWarning($"[FusionSessionAdapter] 세션 시작 실패: {result.ShutdownReason}");
                await ShutdownRunnerAsync(runner);
                return SessionResult.Failed;
            }

            m_isSessionActive = true;
            Debug.Log($"[FusionSessionAdapter] 세션 시작 성공: 모드={mode}, 방 코드={roomCode}");
            if (runner.IsServer)
            {
                m_roster.Reset(runner.LocalPlayer.RawEncoded);
                HostSyncAndBroadcast(runner);
            }
            PublishRoomState(runner);
            return SessionResult.Success;
        }

        /// <summary>
        /// [기능]: Runner GameObject를 생성하고 씬 매니저·콜백을 붙인다.
        /// [작성자]: 윤승종
        /// </summary>
        private NetworkRunner CreateRunner()
        {
            GameObject runnerObject = new GameObject(RunnerObjectName);
            UnityEngine.Object.DontDestroyOnLoad(runnerObject);
            NetworkRunner runner = runnerObject.AddComponent<NetworkRunner>();
            runnerObject.AddComponent<NetworkSceneManagerDefault>();
            runner.AddCallbacks(new SemariRunnerCallbacks(PublishRoomState, HandleRunnerShutdown, HandleReliableData));
            return runner;
        }

        /// <summary>
        /// [기능]: 취소 뒤 늦게 끝난 StartGame을 관찰해 그 Runner를 종료한다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTaskVoid CleanupLateStartAsync(NetworkRunner runner, Task<StartGameResult> startTask)
        {
            if (startTask != null)
            {
                try
                {
                    await startTask.AsUniTask();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[FusionSessionAdapter] 지연 완료된 StartGame이 예외로 끝났습니다: {exception.Message}");
                }
            }
            await ShutdownRunnerAsync(runner);
        }

        /// <summary>
        /// [기능]: 지정한 Runner를 종료하고 완료 후 상태를 정리한다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTask ShutdownRunnerAsync(NetworkRunner runner)
        {
            if (ReferenceEquals(m_runner, runner))
            {
                m_isSessionActive = false;
            }
            if (runner != null)
            {
                try
                {
                    await runner.Shutdown().AsUniTask();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[FusionSessionAdapter] Runner 종료 중 예외가 발생했습니다: {exception.Message}");
                }
            }
            if (ReferenceEquals(m_runner, runner))
            {
                m_runner = null;
                SetCurrent(LobbySnapshot.Empty);
            }
        }

        /// <summary>
        /// [기능]: 현재 활성 세션의 Runner일 때만 ActivePlayers를 세어 RoomState DTO를 발행한다 (LINQ 없음).
        /// [작성자]: 윤승종
        /// </summary>
        private void PublishRoomState(NetworkRunner runner)
        {
            if (!m_isSessionActive || !ReferenceEquals(runner, m_runner) || runner == null)
            {
                return;
            }
            int playerCount = 0;
            foreach (PlayerRef _ in runner.ActivePlayers)
            {
                playerCount++;
            }
            if (runner.IsServer)
            {
                HostSyncAndBroadcast(runner);
            }
            RoomChanged?.Invoke(new RoomState(m_roomCode, playerCount, MaxPlayers, runner.IsServer));
        }

        /// <summary>
        /// [기능]: 호스트가 인원 변화 시 Roster를 동기화하고 스냅샷을 전원 브로드캐스트한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HostSyncAndBroadcast(NetworkRunner runner)
        {
            CollectActivePlayers(runner, out int count);
            m_roster.SyncPlayers(m_activeIds, count);
            BroadcastRoster(runner);
        }

        /// <summary>
        /// [기능]: 현재 Roster 스냅샷을 로컬에 반영하고 다른 활성 플레이어에게 전송한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void BroadcastRoster(NetworkRunner runner)
        {
            LobbySnapshot snapshot = m_roster.Snapshot;
            SetCurrent(snapshot);

            byte[] bytes = LobbyWireCodec.EncodeSnapshot(snapshot);
            foreach (PlayerRef player in runner.ActivePlayers)
            {
                if (player != runner.LocalPlayer)
                {
                    ReliableKey key = LobbyWireCodec.CreateKey(LobbyWireCodec.KindSnapshot, unchecked(++m_reliableSequence));
                    runner.SendReliableDataToPlayer(player, key, bytes);
                }
            }
        }

        /// <summary>
        /// [기능]: Runner 활성 플레이어 ID를 내부 고정 버퍼에 복사한다 (LINQ 없음).
        /// [작성자]: 윤승종
        /// </summary>
        private void CollectActivePlayers(NetworkRunner runner, out int count)
        {
            count = 0;
            foreach (PlayerRef player in runner.ActivePlayers)
            {
                if (count < m_activeIds.Length)
                {
                    m_activeIds[count++] = player.RawEncoded;
                }
            }
        }

        /// <summary>
        /// [기능]: 수신된 ReliableData를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleReliableData(NetworkRunner runner, PlayerRef sender, ReliableKey key, ArraySegment<byte> data)
        {
            if ((!m_isSessionActive && !m_isStarting) || !ReferenceEquals(runner, m_runner) || runner == null)
            {
                return;
            }
            if (!LobbyWireCodec.IsLobbyKey(key, out _))
            {
                return;
            }

            if (runner.IsServer)
            {
                bool isSenderActive = false;
                foreach (PlayerRef player in runner.ActivePlayers)
                {
                    if (player == sender)
                    {
                        isSenderActive = true;
                        break;
                    }
                }
                if (!isSenderActive)
                {
                    Debug.LogWarning($"[FusionSessionAdapter] 비활성 플레이어의 요청을 무시합니다: {sender}");
                    return;
                }

                if (!LobbyWireCodec.TryReadRequest(data, out byte reqKind, out byte value))
                {
                    Debug.LogWarning("[FusionSessionAdapter] 요청 바이트 파싱에 실패했습니다.");
                    return;
                }

                if (reqKind == LobbyWireCodec.KindSelect)
                {
                    if (m_roster.TryApplySelect(sender.RawEncoded, (Animal)value))
                    {
                        BroadcastRoster(runner);
                    }
                }
                else if (reqKind == LobbyWireCodec.KindReady)
                {
                    if (m_roster.TryApplyReady(sender.RawEncoded, value == 1))
                    {
                        BroadcastRoster(runner);
                    }
                }
            }
            else
            {
                // [서버 권위 근거]: Fusion Host/Client 모드에서 클라이언트는 서버(Host)와만 1:1 연결을 유지하며,
                // 클라이언트 간 직접 ReliableData 송신 경로는 존재하지 않는다 (Photon Data Streaming 공식 사양).
                // 따라서 runner가 GameMode.Client로 서버에 연결된 상태 자체가 수신 데이터의 서버 권위 근거가 된다.
                if (runner.GameMode != GameMode.Client)
                {
                    Debug.LogWarning($"[FusionSessionAdapter] 지원하지 않는 GameMode에서의 스냅샷 수신을 무시합니다: {runner.GameMode}");
                    return;
                }

                if (!LobbyWireCodec.TryReadSnapshot(data, out LobbySnapshot snapshot))
                {
                    Debug.LogWarning("[FusionSessionAdapter] 스냅샷 바이트 파싱에 실패했습니다.");
                    return;
                }

                // 페이로드 무결성 검증: 유효한 호스트 ID, 호스트의 슬롯 점유, 유효한 스테이지
                if (snapshot.HostPlayerId <= 0 || snapshot.FindSlot(snapshot.HostPlayerId) < 0 || snapshot.Stage == LobbyStage.None)
                {
                    Debug.LogWarning($"[FusionSessionAdapter] 페이로드 무결성 검증 실패(호스트ID={snapshot.HostPlayerId}, 슬롯={snapshot.FindSlot(snapshot.HostPlayerId)}, Stage={snapshot.Stage})로 스냅샷을 무시합니다.");
                    return;
                }

                // 호스트 마이그레이션 미지원이므로 이미 확정된 호스트 ID가 변경된 패킷은 거절
                if (m_current.HostPlayerId > 0 && snapshot.HostPlayerId != m_current.HostPlayerId)
                {
                    Debug.LogWarning($"[FusionSessionAdapter] 기존 호스트({m_current.HostPlayerId})와 불일치하는 스냅샷({snapshot.HostPlayerId})을 무시합니다.");
                    return;
                }

                // 단조 증가 Revision 검증
                if (snapshot.Revision > m_current.Revision)
                {
                    SetCurrent(snapshot);
                }
            }
        }

        /// <summary>
        /// [기능]: 현재 스냅샷을 갱신하고 이벤트를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetCurrent(LobbySnapshot snapshot)
        {
            m_current = snapshot;
            LobbyChanged?.Invoke(snapshot);
        }

        /// <summary>
        /// [기능]: Runner OnShutdown 처리.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRunnerShutdown(NetworkRunner runner, ShutdownReason reason)
        {
            if (!ReferenceEquals(runner, m_runner))
            {
                Debug.Log($"[FusionSessionAdapter] 이전 Runner의 종료 콜백을 무시합니다: {reason}");
                return;
            }
            if (!m_isSessionActive)
            {
                return;
            }
            m_isSessionActive = false;
            m_runner = null;
            SetCurrent(LobbySnapshot.Empty);
            SessionEnded?.Invoke();
        }
        #endregion
    }
}
