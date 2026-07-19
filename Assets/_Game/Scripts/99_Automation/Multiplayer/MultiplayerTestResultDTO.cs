using System;

namespace GW_Devpirot.Automation.Multiplayer
{
    /// <summary>
    /// Represents the final result produced by one multiplayer automation process.
    /// </summary>
    [Serializable]
    public sealed class MultiplayerTestResultDTO
    {
        public int ProtocolVersion = MultiplayerAutomationProtocol.CurrentVersion;
        public bool IsSuccess;
        public string Role;
        public string SessionName;
        public string LastStep;
        public string Error;
        public int PlayerCount;
        public int SpawnedPlayerCount;
        public int SceneIndex;
        public int InteractionChecksPassed;
        public int InteractionChecksTotal;
        public string InteractionFailureStep;
        public string InteractionFailureObject;
        public float PositionError;
        public float RotationError;
        public float ElapsedSeconds;

        public bool IsSuccessfulInteractionRun =>
            IsSuccess
            && InteractionChecksTotal == MultiplayerInteractionScenario.Phases.Count
            && InteractionChecksPassed == InteractionChecksTotal;

        public void Write(string path)
        {
            MultiplayerAutomationJsonFile.Write(path, this);
        }

        public static bool TryRead(
            string path,
            out MultiplayerTestResultDTO result,
            out string error)
        {
            return MultiplayerAutomationJsonFile.TryRead(
                path,
                Validate,
                out result,
                out error);
        }

        private static string Validate(MultiplayerTestResultDTO result)
        {
            if (result == null)
            {
                return "Result file is malformed.";
            }

            if (result.ProtocolVersion == 0)
            {
                return "Result ProtocolVersion is missing.";
            }

            return result.ProtocolVersion == MultiplayerAutomationProtocol.CurrentVersion
                ? string.Empty
                : $"Result ProtocolVersion {result.ProtocolVersion} is unsupported.";
        }
    }
}
