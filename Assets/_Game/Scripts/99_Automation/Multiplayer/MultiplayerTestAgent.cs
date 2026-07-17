using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Network;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace GW_Devpirot.Automation.Multiplayer
{
    /// <summary>
    /// [기능]: Development Build 한 프로세스에서 Host 또는 Client 스모크 시나리오를 수행합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class MultiplayerTestAgent : IStartable, IDisposable
    {
        #region 상수 (Constants)

        private const int m_successExitCode = 0;
        private const int m_failureExitCode = 1;
        private const int m_pollIntervalMilliseconds = 100;

        #endregion

        #region 내부 필드 (Private Fields)

        private CancellationTokenSource m_lifetimeCancellation;
        private MultiplayerTestScenarioDTO m_scenario;
        private string m_lastStep = "초기화";
        private float m_startedAt;
        private int m_observedPlayerCount;
        private int m_observedSpawnedPlayerCount;
        private int m_interactionChecksPassed;
        private int m_interactionChecksTotal;
        private string m_interactionFailureStep = string.Empty;
        private string m_interactionFailureObject = string.Empty;
        private float m_interactionPositionError;
        private float m_interactionRotationError;

        #endregion

        #region 주입 프로퍼티 (Injection Properties)

        [Inject]
        public NetworkManager NetworkManager { get; set; }

        #endregion

        #region VContainer 생명주기 (VContainer Lifecycle)

        /// <summary>
        /// [기능]: 멀티플레이 테스트 명령행 플래그가 있을 때만 자동화 시나리오를 시작합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 일반 게임 실행과 분리된 테스트 진입점을 추가했습니다.
        /// </summary>
        public void Start()
        {
            string defaultResultPath = System.IO.Path.Combine(Application.persistentDataPath, "multiplayer-test-result.json");
            bool isParsed = MultiplayerTestScenarioDTO.TryParse(
                Environment.GetCommandLineArgs(),
                defaultResultPath,
                out m_scenario,
                out string error);

            if (!isParsed && string.IsNullOrEmpty(error))
            {
                return;
            }

            if (!isParsed)
            {
                WriteArgumentFailure(defaultResultPath, error);
                Application.Quit(m_failureExitCode);
                return;
            }

            m_lifetimeCancellation = new CancellationTokenSource();
            m_startedAt = Time.realtimeSinceStartup;
            RunAsync(m_lifetimeCancellation.Token).Forget();
        }

        /// <summary>
        /// [기능]: 실행 중인 테스트 시나리오를 취소하고 비동기 자원을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프로세스 종료 및 스코프 해제 시 테스트 작업 누수를 방지합니다.
        /// </summary>
        public void Dispose()
        {
            if (m_lifetimeCancellation == null)
            {
                return;
            }

            m_lifetimeCancellation.Cancel();
            m_lifetimeCancellation.Dispose();
            m_lifetimeCancellation = null;
        }

        #endregion

        #region 시나리오 실행 (Scenario Execution)

        /// <summary>
        /// [기능]: 접속, 준비, 씬 전환, 플레이어 스폰 단계를 순서대로 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host 1개와 Client 1개 기반의 첫 멀티 프로세스 스모크 시나리오를 구현했습니다.
        /// </summary>
        private async UniTaskVoid RunAsync(CancellationToken cancellationToken)
        {
            int exitCode = m_failureExitCode;
            string error = string.Empty;

            try
            {
                ValidateDependencies();
                NetworkManager.IsTestMode = true;
                NetworkManager.LocalNickname = $"Test_{m_scenario.Role}";

                float timeoutAt = Time.realtimeSinceStartup + m_scenario.TimeoutSeconds;
                await ConnectAsync(timeoutAt, cancellationToken);

                m_lastStep = "참가자 동기화";
                await WaitUntilAsync(
                    () => CountPlayerInfos(NetworkManager.Runner) == m_scenario.ExpectedPlayers,
                    "모든 참가자의 NetworkPlayerInfo가 동기화되지 않았습니다.",
                    timeoutAt,
                    cancellationToken);
                m_observedPlayerCount = CountPlayerInfos(NetworkManager.Runner);

                m_lastStep = "로컬 준비 상태 설정";
                NetworkPlayerInfo localPlayerInfo = FindLocalPlayerInfo(NetworkManager.Runner);
                if (localPlayerInfo == null)
                {
                    throw new InvalidOperationException("로컬 NetworkPlayerInfo를 찾지 못했습니다.");
                }

                localPlayerInfo.SetReady(true);

                if (m_scenario.Role == MultiplayerTestRole.Host)
                {
                    m_lastStep = "전체 준비 상태 확인";
                    await WaitUntilAsync(
                        () => AreAllPlayersReady(NetworkManager.Runner, m_scenario.ExpectedPlayers),
                        "모든 참가자가 준비 상태에 도달하지 못했습니다.",
                        timeoutAt,
                        cancellationToken);

                    m_lastStep = "게임 씬 전환 요청";
                    NetworkManager.LoadGameScene(NetworkManager.GameSceneIndex);
                }

                m_lastStep = "게임 씬 동기화";
                await WaitUntilAsync(
                    () => IsSceneLoaded(NetworkManager.GameSceneIndex),
                    "게임 씬 전환이 모든 프로세스에 완료되지 않았습니다.",
                    timeoutAt,
                    cancellationToken);

                m_lastStep = "플레이어 캐릭터 스폰";
                await WaitUntilAsync(
                    () => CountSpawnedPlayerObjects(NetworkManager.Runner) == m_scenario.ExpectedPlayers,
                    "모든 플레이어 캐릭터가 스폰되지 않았습니다.",
                    timeoutAt,
                    cancellationToken);
                m_observedSpawnedPlayerCount = CountSpawnedPlayerObjects(NetworkManager.Runner);

                m_lastStep = "인게임 상호작용 동기화";
                var interactionCoordinator = new MultiplayerInteractionTestCoordinator(
                    NetworkManager.Runner,
                    m_scenario);
                MultiplayerInteractionTestSummary interactionSummary =
                    await interactionCoordinator.RunAsync(cancellationToken);
                m_interactionChecksPassed = interactionSummary.ChecksPassed;
                m_interactionChecksTotal = interactionSummary.ChecksTotal;
                m_interactionFailureStep = interactionSummary.FailureStep;
                m_interactionFailureObject = interactionSummary.FailureObject;
                m_interactionPositionError = interactionSummary.PositionError;
                m_interactionRotationError = interactionSummary.RotationError;
                if (!interactionSummary.IsSuccess)
                {
                    throw new InvalidOperationException(
                        $"상호작용 동기화 실패 ({interactionSummary.FailureStep}): {interactionSummary.Error}");
                }

                m_lastStep = "프로세스 완료 장벽";
                WriteReadyMarker();
                await WaitUntilAsync(
                    IsPeerReady,
                    "상대 프로세스가 완료 장벽에 도달하지 못했습니다.",
                    timeoutAt,
                    cancellationToken);

                m_lastStep = "완료";
                exitCode = m_successExitCode;
                Debug.Log($"[MultiplayerTestAgent] {m_scenario.Role} 멀티플레이 스모크 테스트를 통과했습니다.");
            }
            catch (Exception exception)
            {
                error = exception.Message;
                Debug.LogError($"[MultiplayerTestAgent] {m_scenario.Role} 테스트 실패 ({m_lastStep}): {exception}");
            }

            WriteResult(exitCode == m_successExitCode, error);
            await ShutdownAsync();
            Application.Quit(exitCode);
        }

        /// <summary>
        /// [기능]: 프로세스 역할에 맞춰 동일한 Fusion 세션을 생성하거나 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host 접속과 방 생성 지연을 견디는 Client 재시도 경로를 프로덕션 NetworkManager API로 연결했습니다.
        /// </summary>
        private async UniTask ConnectAsync(float timeoutAt, CancellationToken cancellationToken)
        {
            GameMode gameMode = m_scenario.Role == MultiplayerTestRole.Host ? GameMode.Host : GameMode.Client;
            int attempt = 0;
            string lastError = string.Empty;

            while (Time.realtimeSinceStartup < timeoutAt)
            {
                cancellationToken.ThrowIfCancellationRequested();
                attempt++;
                m_lastStep = m_scenario.Role == MultiplayerTestRole.Host
                    ? "Host 세션 생성"
                    : $"Client 세션 참가 {attempt}회차";

                NetworkOperationResult result = await NetworkManager.StartGameAsync(
                    gameMode,
                    m_scenario.SessionName,
                    null,
                    NetworkManager.LobbySceneIndex,
                    true,
                    m_scenario.ExpectedPlayers);

                if (result.IsSuccess)
                {
                    return;
                }

                lastError = result.Message;
                if (m_scenario.Role == MultiplayerTestRole.Host)
                {
                    break;
                }

                await UniTask.Delay(1000, cancellationToken: cancellationToken);
            }

            throw new InvalidOperationException($"Fusion 세션 접속 실패: {lastError}");
        }

        /// <summary>
        /// [기능]: 지정 조건이 충족되거나 전체 시나리오 제한 시간이 만료될 때까지 비동기로 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 고정 지연 대신 상태 기반 장벽과 제한 시간을 적용했습니다.
        /// </summary>
        private static async UniTask WaitUntilAsync(
            Func<bool> predicate,
            string timeoutMessage,
            float timeoutAt,
            CancellationToken cancellationToken)
        {
            while (!predicate())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (Time.realtimeSinceStartup >= timeoutAt)
                {
                    throw new TimeoutException(timeoutMessage);
                }

                await UniTask.Delay(m_pollIntervalMilliseconds, cancellationToken: cancellationToken);
            }
        }

        #endregion

        #region 상태 조회 (State Queries)

        /// <summary>
        /// [기능]: 현재 Runner에 속한 플레이어 정보 객체 수를 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 서로 다른 Runner의 정적 캐시 항목이 결과를 오염시키지 않도록 필터링합니다.
        /// </summary>
        private static int CountPlayerInfos(NetworkRunner runner)
        {
            if (runner == null)
            {
                return 0;
            }

            int count = 0;
            for (int index = 0; index < NetworkPlayerInfo.SpawnedInstances.Count; index++)
            {
                NetworkPlayerInfo playerInfo = NetworkPlayerInfo.SpawnedInstances[index];
                if (playerInfo != null && playerInfo.Runner == runner)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// [기능]: 현재 프로세스가 입력 권한을 가진 플레이어 정보 객체를 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 상태 명령을 정확한 로컬 플레이어에게 전달합니다.
        /// </summary>
        private static NetworkPlayerInfo FindLocalPlayerInfo(NetworkRunner runner)
        {
            if (runner == null)
            {
                return null;
            }

            for (int index = 0; index < NetworkPlayerInfo.SpawnedInstances.Count; index++)
            {
                NetworkPlayerInfo playerInfo = NetworkPlayerInfo.SpawnedInstances[index];
                if (playerInfo != null
                    && playerInfo.Runner == runner
                    && playerInfo.Object != null
                    && playerInfo.Object.InputAuthority == runner.LocalPlayer)
                {
                    return playerInfo;
                }
            }

            return null;
        }

        /// <summary>
        /// [기능]: 기대 인원의 플레이어 정보가 모두 준비 상태인지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host 씬 전환 전 멀티 프로세스 준비 장벽을 추가했습니다.
        /// </summary>
        private static bool AreAllPlayersReady(NetworkRunner runner, int expectedPlayers)
        {
            if (runner == null)
            {
                return false;
            }

            int readyCount = 0;
            for (int index = 0; index < NetworkPlayerInfo.SpawnedInstances.Count; index++)
            {
                NetworkPlayerInfo playerInfo = NetworkPlayerInfo.SpawnedInstances[index];
                if (playerInfo != null
                    && playerInfo.Runner == runner
                    && playerInfo.RoomState == PlayerRoomState.Ready)
                {
                    readyCount++;
                }
            }

            return readyCount == expectedPlayers;
        }

        /// <summary>
        /// [기능]: 현재 Runner에 등록된 플레이어 캐릭터 객체 수를 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host와 Client 양쪽의 캐릭터 스폰 완료를 동일 기준으로 검증합니다.
        /// </summary>
        private static int CountSpawnedPlayerObjects(NetworkRunner runner)
        {
            if (runner == null || !runner.IsRunning)
            {
                return 0;
            }

            int count = 0;
            for (var iterator = runner.ActivePlayers.GetEnumerator(); iterator.MoveNext();)
            {
                NetworkObject playerObject = runner.GetPlayerObject(iterator.Current);
                if (playerObject != null)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// [기능]: 지정된 빌드 인덱스의 씬이 현재 프로세스에 실제로 로드되었는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Fusion Client의 추가 씬 로드 환경에서 활성 씬만 비교하던 잘못된 판정을 수정했습니다.
        /// </summary>
        private static bool IsSceneLoaded(int sceneIndex)
        {
            Scene scene = SceneManager.GetSceneByBuildIndex(sceneIndex);
            return scene.IsValid() && scene.isLoaded;
        }

        #endregion

        #region 결과 및 종료 (Result and Shutdown)

        /// <summary>
        /// [기능]: 테스트 실행에 필요한 주입 의존성이 준비되었는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잘못된 RootLifetimeScope 구성에서 명확한 실패를 반환합니다.
        /// </summary>
        private void ValidateDependencies()
        {
            if (NetworkManager == null)
            {
                throw new InvalidOperationException("NetworkManager가 VContainer에 등록되지 않았습니다.");
            }
        }

        /// <summary>
        /// [기능]: 최종 네트워크 상태를 포함한 프로세스별 결과 파일을 저장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 외부 오케스트레이터의 합격 판정을 위한 JSON 증거를 생성합니다.
        /// </summary>
        private void WriteResult(bool isSuccess, string error)
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = isSuccess,
                Role = m_scenario.Role.ToString(),
                SessionName = m_scenario.SessionName,
                LastStep = m_lastStep,
                Error = error,
                PlayerCount = m_observedPlayerCount,
                SpawnedPlayerCount = m_observedSpawnedPlayerCount,
                InteractionChecksPassed = m_interactionChecksPassed,
                InteractionChecksTotal = m_interactionChecksTotal,
                InteractionFailureStep = m_interactionFailureStep,
                InteractionFailureObject = m_interactionFailureObject,
                PositionError = m_interactionPositionError,
                RotationError = m_interactionRotationError,
                SceneIndex = ResolveObservedSceneIndex(),
                ElapsedSeconds = Time.realtimeSinceStartup - m_startedAt
            };

            result.WriteJson(m_scenario.ResultPath);
        }

        /// <summary>
        /// [기능]: 잘못된 명령행 인자를 구조화된 실패 결과로 저장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자동화 구성 오류도 결과 파일로 진단할 수 있도록 추가했습니다.
        /// </summary>
        private static void WriteArgumentFailure(string resultPath, string error)
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = false,
                Role = "Unknown",
                SessionName = string.Empty,
                LastStep = "명령행 인자 검증",
                Error = error,
                PlayerCount = 0,
                SpawnedPlayerCount = 0,
                SceneIndex = SceneManager.GetActiveScene().buildIndex,
                ElapsedSeconds = 0.0f
            };

            result.WriteJson(resultPath);
            Debug.LogError($"[MultiplayerTestAgent] 테스트 인자가 올바르지 않습니다: {error}");
        }

        /// <summary>
        /// [기능]: 현재 프로세스가 모든 검증 단계를 통과했음을 공유 결과 폴더에 기록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 먼저 성공한 프로세스가 상대 검증 전에 세션을 종료하는 경쟁 조건을 방지합니다.
        /// </summary>
        private void WriteReadyMarker()
        {
            string readyPath = GetReadyMarkerPath(m_scenario.Role);
            string directoryPath = Path.GetDirectoryName(readyPath);
            if (!string.IsNullOrEmpty(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            File.WriteAllText(readyPath, m_scenario.Role.ToString());
        }

        /// <summary>
        /// [기능]: 상대 역할 프로세스가 모든 검증 단계를 통과했는지 완료 마커로 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host와 Client 종료 시점을 상호 동기화합니다.
        /// </summary>
        private bool IsPeerReady()
        {
            MultiplayerTestRole peerRole = m_scenario.Role == MultiplayerTestRole.Host
                ? MultiplayerTestRole.Client
                : MultiplayerTestRole.Host;
            return File.Exists(GetReadyMarkerPath(peerRole));
        }

        /// <summary>
        /// [기능]: 역할별 완료 마커 파일 경로를 결과 JSON과 동일한 폴더에서 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 오케스트레이터와 별도 전역 상태 없이 프로세스 간 완료 장벽을 구성합니다.
        /// </summary>
        private string GetReadyMarkerPath(MultiplayerTestRole role)
        {
            string directoryPath = Path.GetDirectoryName(m_scenario.ResultPath);
            string fileName = role == MultiplayerTestRole.Host ? "host.ready" : "client.ready";
            return string.IsNullOrEmpty(directoryPath) ? fileName : Path.Combine(directoryPath, fileName);
        }

        /// <summary>
        /// [기능]: 결과 기록 시 GameScene 로드가 확인되면 해당 인덱스를 우선 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Client의 활성 씬이 TitleScene으로 유지되는 Fusion 추가 로드 방식을 결과에 반영합니다.
        /// </summary>
        private int ResolveObservedSceneIndex()
        {
            if (NetworkManager != null && IsSceneLoaded(NetworkManager.GameSceneIndex))
            {
                return NetworkManager.GameSceneIndex;
            }

            return SceneManager.GetActiveScene().buildIndex;
        }

        /// <summary>
        /// [기능]: 결과 저장 후 현재 Fusion 세션을 정상 종료합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 다음 테스트 실행에 세션과 Runner가 남지 않도록 정리합니다.
        /// </summary>
        private async UniTask ShutdownAsync()
        {
            if (NetworkManager == null || NetworkManager.Runner == null)
            {
                return;
            }

            NetworkOperationResult result = await NetworkManager.LeaveSession();
            if (!result.IsSuccess)
            {
                Debug.LogWarning($"[MultiplayerTestAgent] 테스트 세션 정리가 완료되지 않았습니다: {result.Message}");
            }
        }

        #endregion
    }
}
