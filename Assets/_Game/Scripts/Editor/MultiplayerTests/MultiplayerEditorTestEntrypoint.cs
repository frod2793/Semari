using System;
using System.Globalization;
using System.IO;
using GW_Devpirot.Automation.Multiplayer;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.MultiplayerTests
{
    /// <summary>
    /// Starts the existing multiplayer automation inside a batch-mode Editor and
    /// terminates the Editor after the atomically-published result is available.
    /// </summary>
    public static class MultiplayerEditorTestEntrypoint
    {
        private const string ActiveKey = "GW.MultiplayerEditorTest.Active";
        private const string ResultPathKey = "GW.MultiplayerEditorTest.ResultPath";
        private const string DeadlineKey = "GW.MultiplayerEditorTest.Deadline";
        private const string PendingExitCodeKey = "GW.MultiplayerEditorTest.PendingExitCode";
        private const int ConfigurationFailureExitCode = 2;
        private const double ExitGraceSeconds = 30.0d;
        private const string GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

        [InitializeOnLoadMethod]
        private static void ResumeAfterDomainReload()
        {
            if (SessionState.GetBool(ActiveKey, false))
            {
                SubscribeMonitor();
            }
        }

        /// <summary>
        /// Command-line entry point used with -executeMethod. The runtime agent still
        /// owns connection, scenario execution, and result publication.
        /// </summary>
        public static void Run()
        {
            string defaultResultPath = Path.Combine(
                Application.persistentDataPath,
                "multiplayer-editor-test-result.json");
            if (!MultiplayerTestScenarioDTO.TryParse(
                    Environment.GetCommandLineArgs(),
                    defaultResultPath,
                    out MultiplayerTestScenarioDTO scenario,
                    out string error))
            {
                Debug.LogError($"[MultiplayerEditorTestEntrypoint] Invalid arguments: {error}");
                EditorApplication.Exit(ConfigurationFailureExitCode);
                return;
            }

            SessionState.SetBool(ActiveKey, true);
            SessionState.SetString(ResultPathKey, Path.GetFullPath(scenario.ResultPath));
            SessionState.SetString(
                DeadlineKey,
                (EditorApplication.timeSinceStartup + scenario.TimeoutSeconds + ExitGraceSeconds)
                    .ToString("R", CultureInfo.InvariantCulture));
            SessionState.SetInt(PendingExitCodeKey, -1);
            SubscribeMonitor();

            AssetDatabase.ImportAsset(
                GameScenePath,
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);

            EditorApplication.delayCall += BeginPlayMode;
        }

        private static void BeginPlayMode()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                return;
            }

            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.EnterPlaymode();
            }
        }

        private static void SubscribeMonitor()
        {
            EditorApplication.update -= Monitor;
            EditorApplication.update += Monitor;
        }

        private static void Monitor()
        {
            if (!SessionState.GetBool(ActiveKey, false))
            {
                EditorApplication.update -= Monitor;
                return;
            }

            int pendingExitCode = SessionState.GetInt(PendingExitCodeKey, -1);
            if (pendingExitCode >= 0)
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    return;
                }

                Exit(pendingExitCode);
                return;
            }

            string resultPath = SessionState.GetString(ResultPathKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(resultPath) && File.Exists(resultPath))
            {
                bool wasRead = MultiplayerTestResultDTO.TryRead(
                    resultPath,
                    out MultiplayerTestResultDTO result,
                    out string error);
                int exitCode = wasRead && result.IsSuccessfulInteractionRun ? 0 : 1;
                if (!wasRead)
                {
                    Debug.LogError($"[MultiplayerEditorTestEntrypoint] Result read failed: {error}");
                }

                RequestExit(exitCode);
                return;
            }

            if (EditorApplication.timeSinceStartup >= ReadDeadline())
            {
                Debug.LogError(
                    $"[MultiplayerEditorTestEntrypoint] Timed out waiting for result: {resultPath}");
                RequestExit(ConfigurationFailureExitCode);
            }
        }

        private static double ReadDeadline()
        {
            string value = SessionState.GetString(DeadlineKey, "0");
            return double.TryParse(
                value,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double deadline)
                ? deadline
                : 0.0d;
        }

        private static void RequestExit(int exitCode)
        {
            SessionState.SetInt(PendingExitCodeKey, exitCode);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.ExitPlaymode();
                return;
            }

            Exit(exitCode);
        }

        private static void Exit(int exitCode)
        {
            SessionState.SetBool(ActiveKey, false);
            SessionState.EraseString(ResultPathKey);
            SessionState.EraseString(DeadlineKey);
            SessionState.EraseInt(PendingExitCodeKey);
            EditorApplication.update -= Monitor;
            EditorApplication.Exit(exitCode);
        }
    }
}
