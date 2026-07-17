using System;
using System.IO;
using System.Text;
using Fusion;
using UnityEngine;

namespace GW_Devpirot.Automation.Multiplayer
{
    [Serializable]
    public sealed class MultiplayerInteractionObservationDTO
    {
        public string Step;
        public string ActorRole;
        public int NetworkObjectId;
        public string ObjectKind;
        public bool IsPresent;
        public Vector3 Position;
        public Quaternion Rotation;
        public string State;
        public int ItemId;
        public int ItemCount;
        public string Error;

        public void WriteAtomic(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("Observation path is required.", nameof(path));
            }

            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string temporaryPath = path + ".tmp";
            File.WriteAllText(temporaryPath, JsonUtility.ToJson(this, true), Encoding.UTF8);
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temporaryPath, path);
        }

        public static bool TryRead(
            string path,
            out MultiplayerInteractionObservationDTO observation,
            out string error)
        {
            observation = null;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                error = $"Observation file does not exist: {path}";
                return false;
            }

            try
            {
                observation = JsonUtility.FromJson<MultiplayerInteractionObservationDTO>(
                    File.ReadAllText(path, Encoding.UTF8));
                if (observation == null || string.IsNullOrWhiteSpace(observation.Step))
                {
                    observation = null;
                    error = $"Observation file is malformed: {path}";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                observation = null;
                error = $"Observation file could not be read: {exception.Message}";
                return false;
            }
        }
    }

    public static class MultiplayerInteractionVerifier
    {
        public const float PositionTolerance = 0.10f;
        public const float RotationTolerance = 2.0f;

        public static bool IsPoseWithinTolerance(
            Vector3 expectedPosition,
            Quaternion expectedRotation,
            Vector3 observedPosition,
            Quaternion observedRotation,
            out float positionError,
            out float rotationError)
        {
            positionError = Vector3.Distance(expectedPosition, observedPosition);
            rotationError = Quaternion.Angle(expectedRotation, observedRotation);
            return positionError <= PositionTolerance && rotationError <= RotationTolerance;
        }

        public static MultiplayerTestRole GetActorRole(
            PlayerRef firstPlayer,
            PlayerRef secondPlayer,
            PlayerRef actor)
        {
            int hostPlayer = Math.Min(firstPlayer.RawEncoded, secondPlayer.RawEncoded);
            if (actor.RawEncoded != firstPlayer.RawEncoded && actor.RawEncoded != secondPlayer.RawEncoded)
            {
                throw new ArgumentOutOfRangeException(nameof(actor), "Actor is not one of the assigned players.");
            }

            return actor.RawEncoded == hostPlayer
                ? MultiplayerTestRole.Host
                : MultiplayerTestRole.Client;
        }
    }
}
