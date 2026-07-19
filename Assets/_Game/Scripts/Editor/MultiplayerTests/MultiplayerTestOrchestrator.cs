using System;
using System.Diagnostics;
using System.IO;
using GW_Devpirot.Automation.Multiplayer;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GW_Devpirot.Editor.MultiplayerTests
{
    /// <summary>
    /// [기능]: 현재 Editor 플랫폼의 Standalone Development Build를 생성하고 Host 및 Client 프로세스를 자동 실행하여 결과를 취합합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class MultiplayerTestOrchestrator
    {
        #region 상수 (Constants)

        private const string m_buildRoot = "Temp/MultiplayerTests/Build";
        private const string m_runRoot = "Temp/MultiplayerTests/Runs";
        private const double m_clientLaunchDelaySeconds = 2.0d;
        private const double m_orchestratorTimeoutSeconds = 70.0d;

        #endregion

        #region 내부 필드 (Private Fields)

        private static Process m_hostProcess;
        private static Process m_clientProcess;
        private static string m_executablePath;
        private static string m_runDirectory;
        private static string m_sessionName;
        private static double m_startedAt;
        private static double m_clientLaunchAt;
        private static bool m_isMonitoring;

        #endregion

        #region 에디터 메뉴 (Editor Menu)

        /// <summary>
        /// [기능]: 현재 활성 빌드 씬으로 Editor 플랫폼 대응 테스트 빌드를 생성한 뒤 2인 스모크 테스트를 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 클릭 한 번으로 빌드와 Host 및 Client 실행을 연결했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Multiplayer/Build And Run 2-Player Smoke")]
        public static void BuildAndRunTwoPlayerSmoke()
        {
            StopOwnedProcesses();
            Directory.CreateDirectory(m_buildRoot);

            BuildTarget buildTarget = GetCurrentEditorBuildTarget();
            string buildPath = GetBuildPath(buildTarget);
            BuildReport report = BuildPipeline.BuildPlayer(
                GetEnabledScenePaths(),
                buildPath,
                buildTarget,
                BuildOptions.Development);

            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[MultiplayerTestOrchestrator] 테스트 빌드에 실패했습니다: {report.summary.result}");
                return;
            }

            m_executablePath = ResolveExecutablePath(buildPath);
            StartTwoPlayerSmoke();
        }

        /// <summary>
        /// [기능]: 이미 생성된 현재 Editor 플랫폼의 Development Build를 사용하여 2인 스모크 테스트만 다시 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 코드 변경이 없는 반복 네트워크 검증의 빌드 시간을 줄였습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Multiplayer/Run Existing 2-Player Smoke")]
        public static void RunExistingTwoPlayerSmoke()
        {
            BuildTarget buildTarget = GetCurrentEditorBuildTarget();
            string buildPath = GetBuildPath(buildTarget);
            if (!File.Exists(buildPath) && !Directory.Exists(buildPath))
            {
                Debug.LogError("[MultiplayerTestOrchestrator] 기존 테스트 빌드가 없습니다. Build And Run을 먼저 실행하십시오.");
                return;
            }

            StopOwnedProcesses();
            m_executablePath = ResolveExecutablePath(buildPath);
            StartTwoPlayerSmoke();
        }

        /// <summary>
        /// [기능]: 오케스트레이터가 시작한 Host 및 Client 프로세스를 중지하고 감시 상태를 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실행 중 테스트를 에디터 메뉴에서 명시적으로 중단할 수 있도록 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Multiplayer/Stop Running Smoke")]
        public static void StopRunningSmoke()
        {
            StopOwnedProcesses();
            Debug.Log("[MultiplayerTestOrchestrator] 실행 중인 멀티플레이 테스트를 중지했습니다.");
        }

        #endregion

        #region 실행 제어 (Execution Control)

        /// <summary>
        /// [기능]: 고유 세션과 결과 폴더를 생성하고 Host 프로세스를 먼저 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 실행 간 세션 및 결과 충돌을 방지하는 오케스트레이션을 추가했습니다.
        /// </summary>
        private static void StartTwoPlayerSmoke()
        {
            string runId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            m_sessionName = $"GW_AUTO_{runId}";
            m_runDirectory = Path.Combine(m_runRoot, runId);
            Directory.CreateDirectory(m_runDirectory);

            m_startedAt = EditorApplication.timeSinceStartup;
            m_clientLaunchAt = m_startedAt + m_clientLaunchDelaySeconds;
            m_hostProcess = StartProcess("host");
            m_clientProcess = null;
            m_isMonitoring = true;
            EditorApplication.update -= MonitorProcesses;
            EditorApplication.update += MonitorProcesses;

            Debug.Log($"[MultiplayerTestOrchestrator] 2인 스모크 테스트를 시작했습니다. 세션: {m_sessionName}, 결과: {m_runDirectory}");
        }

        /// <summary>
        /// [기능]: Host 준비 시간을 확보한 뒤 Client를 실행하고 양쪽 결과 파일을 감시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프로세스 경쟁 조건과 무한 대기를 방지하는 에디터 감시 루프를 추가했습니다.
        /// </summary>
        private static void MonitorProcesses()
        {
            if (!m_isMonitoring)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (m_clientProcess == null && now >= m_clientLaunchAt)
            {
                m_clientProcess = StartProcess("client");
            }

            string hostResultPath = GetResultPath("host");
            string clientResultPath = GetResultPath("client");
            if (File.Exists(hostResultPath) && File.Exists(clientResultPath))
            {
                CompleteMonitoring(hostResultPath, clientResultPath);
                return;
            }

            if (now - m_startedAt >= m_orchestratorTimeoutSeconds)
            {
                Debug.LogError($"[MultiplayerTestOrchestrator] {m_orchestratorTimeoutSeconds:0}초 안에 양쪽 결과를 받지 못했습니다. 로그: {m_runDirectory}");
                StopOwnedProcesses();
            }
        }

        /// <summary>
        /// [기능]: 지정 역할의 테스트 프로세스를 명령행 인자 및 전용 로그 파일과 함께 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host와 Client가 동일 세션 및 독립 결과 경로를 사용하도록 구성했습니다.
        /// </summary>
        private static Process StartProcess(string role)
        {
            string resultPath = GetResultPath(role);
            string logPath = Path.Combine(m_runDirectory, $"{role}.log");
            string arguments = string.Join(" ", new[]
            {
                "-batchmode",
                "-nographics",
                "-multiplayerTest",
                "-role", QuoteArgument(role),
                "-session", QuoteArgument(m_sessionName),
                "-resultPath", QuoteArgument(Path.GetFullPath(resultPath)),
                "-expectedPlayers", "2",
                "-timeout", "45",
                "-logFile", QuoteArgument(Path.GetFullPath(logPath))
            });

            var startInfo = new ProcessStartInfo
            {
                FileName = m_executablePath,
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(m_executablePath)
            };

            Process process = Process.Start(startInfo);
            if (process == null)
            {
                throw new InvalidOperationException($"{role} 테스트 프로세스를 시작하지 못했습니다.");
            }

            Debug.Log($"[MultiplayerTestOrchestrator] {role} 프로세스를 시작했습니다. PID: {process.Id}");
            return process;
        }

        /// <summary>
        /// [기능]: 양쪽 JSON 결과를 읽어 최종 성공 여부를 에디터 콘솔에 기록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 한 프로세스라도 실패하면 전체 멀티플레이 테스트를 실패로 판정합니다.
        /// </summary>
        private static void CompleteMonitoring(string hostResultPath, string clientResultPath)
        {
            bool hostWasRead = MultiplayerTestResultDTO.TryRead(
                hostResultPath,
                out MultiplayerTestResultDTO hostResult,
                out string hostError);
            bool clientWasRead = MultiplayerTestResultDTO.TryRead(
                clientResultPath,
                out MultiplayerTestResultDTO clientResult,
                out string clientError);
            bool isHostSuccess = hostWasRead && hostResult.IsSuccessfulInteractionRun;
            bool isClientSuccess = clientWasRead && clientResult.IsSuccessfulInteractionRun;

            StopMonitoring();
            if (isHostSuccess && isClientSuccess)
            {
                Debug.Log($"[MultiplayerTestOrchestrator] 2인 멀티플레이 스모크 테스트를 통과했습니다. 결과: {m_runDirectory}");
            }
            else
            {
                string hostDiagnostic = hostWasRead
                    ? $"IsSuccess={hostResult.IsSuccess}, Checks={hostResult.InteractionChecksPassed}/{hostResult.InteractionChecksTotal}"
                    : hostError;
                string clientDiagnostic = clientWasRead
                    ? $"IsSuccess={clientResult.IsSuccess}, Checks={clientResult.InteractionChecksPassed}/{clientResult.InteractionChecksTotal}"
                    : clientError;
                Debug.LogError(
                    $"[MultiplayerTestOrchestrator] 2인 멀티플레이 스모크 테스트가 실패했습니다. "
                    + $"Host={isHostSuccess} ({hostDiagnostic}), Client={isClientSuccess} ({clientDiagnostic}), "
                    + $"결과: {m_runDirectory}");
            }
        }

        #endregion

        #region 빌드 및 경로 (Build and Paths)

        /// <summary>
        /// [기능]: EditorBuildSettings에서 활성화된 씬 경로만 빌드 순서대로 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 프로젝트 빌드 씬 구성을 테스트 빌드의 기준으로 사용합니다.
        /// </summary>
        private static string[] GetEnabledScenePaths()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            int enabledCount = 0;
            for (int index = 0; index < scenes.Length; index++)
            {
                if (scenes[index].enabled)
                {
                    enabledCount++;
                }
            }

            var paths = new string[enabledCount];
            int destinationIndex = 0;
            for (int index = 0; index < scenes.Length; index++)
            {
                if (scenes[index].enabled)
                {
                    paths[destinationIndex] = scenes[index].path;
                    destinationIndex++;
                }
            }

            return paths;
        }

        private static BuildTarget GetCurrentEditorBuildTarget()
        {
            switch (Application.platform)
            {
                case RuntimePlatform.WindowsEditor:
                    return BuildTarget.StandaloneWindows64;
                case RuntimePlatform.OSXEditor:
                    return BuildTarget.StandaloneOSX;
                case RuntimePlatform.LinuxEditor:
                    return BuildTarget.StandaloneLinux64;
                default:
                    throw new PlatformNotSupportedException(
                        $"Multiplayer external test builds are not supported from {Application.platform}.");
            }
        }

        private static string GetBuildPath(BuildTarget buildTarget)
        {
            string productName = $"{PlayerSettings.productName}-MultiplayerTest";
            switch (buildTarget)
            {
                case BuildTarget.StandaloneWindows64:
                    return Path.Combine(m_buildRoot, productName + ".exe");
                case BuildTarget.StandaloneOSX:
                    return Path.Combine(m_buildRoot, productName + ".app");
                case BuildTarget.StandaloneLinux64:
                    return Path.Combine(m_buildRoot, productName);
                default:
                    throw new ArgumentOutOfRangeException(nameof(buildTarget), buildTarget, null);
            }
        }

        /// <summary>
        /// [기능]: Windows, macOS 또는 Linux 빌드에서 실제 플레이어 실행 파일 경로를 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Product Name 기반 실행 파일을 명시적으로 검증합니다.
        /// </summary>
        private static string ResolveExecutablePath(string buildPath)
        {
            string executablePath;
            switch (Application.platform)
            {
                case RuntimePlatform.WindowsEditor:
                case RuntimePlatform.LinuxEditor:
                    executablePath = buildPath;
                    break;
                case RuntimePlatform.OSXEditor:
                    executablePath = Path.Combine(buildPath, "Contents", "MacOS", PlayerSettings.productName);
                    break;
                default:
                    throw new PlatformNotSupportedException(
                        $"Multiplayer external test execution is not supported from {Application.platform}.");
            }

            if (!File.Exists(executablePath))
            {
                throw new FileNotFoundException("테스트 플레이어 실행 파일을 찾지 못했습니다.", executablePath);
            }

            return Path.GetFullPath(executablePath);
        }

        /// <summary>
        /// [기능]: 역할별 JSON 결과 파일 경로를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host와 Client 결과 파일 충돌을 방지합니다.
        /// </summary>
        private static string GetResultPath(string role)
        {
            return Path.Combine(m_runDirectory, $"{role}.json");
        }

        /// <summary>
        /// [기능]: 공백과 특수문자가 포함된 명령행 값을 안전하게 인용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프로젝트 및 결과 경로의 공백으로 인한 프로세스 실행 실패를 방지합니다.
        /// </summary>
        private static string QuoteArgument(string value)
        {
            return $"\"{value.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";
        }

        #endregion

        #region 프로세스 정리 (Process Cleanup)

        /// <summary>
        /// [기능]: 에디터 업데이트 감시만 안전하게 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 완료된 프로세스 결과를 보존하면서 중복 콜백을 방지합니다.
        /// </summary>
        private static void StopMonitoring()
        {
            m_isMonitoring = false;
            EditorApplication.update -= MonitorProcesses;
        }

        /// <summary>
        /// [기능]: 오케스트레이터가 소유한 프로세스만 종료하고 모든 실행 상태를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 다른 Unity 프로세스에 영향을 주지 않는 범위 제한 정리를 추가했습니다.
        /// </summary>
        private static void StopOwnedProcesses()
        {
            StopMonitoring();
            StopProcess(m_hostProcess);
            StopProcess(m_clientProcess);
            m_hostProcess = null;
            m_clientProcess = null;
        }

        /// <summary>
        /// [기능]: 전달된 테스트 프로세스가 실행 중일 때만 종료합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이미 종료된 프로세스와 OS 핸들 예외를 안전하게 처리합니다.
        /// </summary>
        private static void StopProcess(Process process)
        {
            if (process == null)
            {
                return;
            }

            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                }
            }
            catch (InvalidOperationException)
            {
                Debug.LogWarning("[MultiplayerTestOrchestrator] 테스트 프로세스가 이미 종료되어 정리를 건너뜁니다.");
            }
            finally
            {
                process.Dispose();
            }
        }

        #endregion
    }
}
