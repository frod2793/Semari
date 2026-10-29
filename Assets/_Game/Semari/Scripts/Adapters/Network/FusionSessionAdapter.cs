using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Fusion;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;

namespace Semari.Adapters.Network
{
    /// <summary>
    /// [기능]: ISessionPort의 Photon Fusion 구현. Runner 생성·시작·종료와 Task→UniTask 변환은 이 클래스 한 곳에서만 일어난다.
    ///         중복 진입 게이트는 Core SessionCoordinator가 담당하고, 여기서는 Runner 수명과 취소 뒤 지연 완료 정리만 책임진다.
    ///         Runner는 시작·종료가 완전히 끝날 때까지 m_runner에 남아 새 시작을 거절하며(덮어쓰기 금지),
    ///         모든 정리·콜백은 작업이 잡아 둔 Runner identity가 현재 m_runner와 같을 때만 상태를 바꾼다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FusionSessionAdapter : ISessionPort, IDisposable
    {
        #region 상수 (Constants)
        private const int MaxPlayers = 3;
        private const string RunnerObjectName = "SemariNetworkRunner";
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly CancellationTokenSource m_lifetimeCts = new CancellationTokenSource();
        private NetworkRunner m_runner;
        private string m_roomCode = string.Empty;
        private bool m_isStarting;
        private bool m_isSessionActive;
        private bool m_isDisposed;
        #endregion

        #region 이벤트 (Events)
        public event Action<RoomState> RoomChanged;
        public event Action SessionEnded;
        #endregion

        #region Port 구현 (Port Implementation)
        /// <summary>
        /// [기능]: 호스트로 세션을 시작한다. 토폴로지 Host Mode는 승인 항목 A3.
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
        /// [기능]: 현재 Runner를 종료하고 완료까지 기다린다. Runner가 없으면 즉시 반환. 자발적 종료라 SessionEnded를 내지 않는다.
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

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: Root 스코프 파괴 시 VContainer가 호출. 자기 CTS를 취소·해제하고 살아 있는 Runner를 종료한다.
        ///         시작 대기 중이면 취소 경로(CleanupLateStartAsync)가 그 Runner를 정리하므로 중복 종료하지 않는다.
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

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: Runner를 만들고 StartGame을 UniTask로 대기한다. 이전 Runner가 아직 정리 중이면 즉시 Failed로 거절한다.
        ///         취소는 대기만 끊으며 원작업은 CleanupLateStartAsync가 같은 Runner로 정리한다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTask<SessionResult> StartAsync(GameMode mode, string roomCode, CancellationToken cancellationToken)
        {
            if (m_isDisposed || !ReferenceEquals(m_runner, null))
            {
                Debug.LogWarning("[FusionSessionAdapter] 이전 Runner가 아직 정리 중이거나 해제된 상태라 시작을 거부합니다.");
                return SessionResult.Failed;
            }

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
            PublishRoomState(runner);
            return SessionResult.Success;
        }

        /// <summary>
        /// [기능]: Runner GameObject를 생성하고 씬 매니저·콜백을 붙인다. 씬 전환을 견디도록 DontDestroyOnLoad.
        /// [작성자]: 윤승종
        /// </summary>
        private NetworkRunner CreateRunner()
        {
            GameObject runnerObject = new GameObject(RunnerObjectName);
            UnityEngine.Object.DontDestroyOnLoad(runnerObject);
            NetworkRunner runner = runnerObject.AddComponent<NetworkRunner>();
            runnerObject.AddComponent<NetworkSceneManagerDefault>();
            runner.AddCallbacks(new SemariRunnerCallbacks(PublishRoomState, HandleRunnerShutdown));
            return runner;
        }

        /// <summary>
        /// [기능]: 취소 뒤 늦게 끝난 StartGame을 관찰해 그 Runner를 종료한다 (대기 취소 ≠ 원작업 중단).
        ///         정리가 끝날 때까지 m_runner가 유지되어 새 시작이 이 Runner를 덮어쓰지 않는다.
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
        /// [기능]: 지정한 Runner를 종료하고 완료 후 그 Runner가 여전히 현재 Runner일 때만 참조를 끊는다.
        ///         종료 시작 시 세션 활성 플래그를 내려 자발적 종료의 OnShutdown이 SessionEnded로 번지지 않게 한다.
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
            RoomChanged?.Invoke(new RoomState(m_roomCode, playerCount, MaxPlayers, runner.IsServer));
        }

        /// <summary>
        /// [기능]: Fusion OnShutdown 처리. 이전 Runner의 늦은 콜백은 무시하고, 시작 중·자발적 종료는 소유 작업이 정리하도록 둔다.
        ///         성립된 현재 세션이 외부 요인으로 끝났을 때만 참조를 끊고 SessionEnded를 발행한다.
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
            SessionEnded?.Invoke();
        }
        #endregion
    }
}
