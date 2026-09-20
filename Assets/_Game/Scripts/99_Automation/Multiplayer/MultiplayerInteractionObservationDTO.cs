using System;
using System.Text;
using Fusion;
using GW_Devpirot.Systems;
using UnityEngine;

namespace GW_Devpirot.Automation.Multiplayer
{
    [Serializable]
    public sealed class MultiplayerInteractionObservationDTO
    {
        public int ProtocolVersion = MultiplayerAutomationProtocol.CurrentVersion;
        public string Step;
        public string ActorRole;
        public int NetworkObjectId;
        public string ObjectKind;
        public bool IsPresent;
        public Vector3 Position;
        public Quaternion Rotation;
        public bool CheckPose;
        public bool CheckActorHoldPoint;
        public bool CheckEmojiPresentation;
        public bool EmojiRecoverable;
        public bool EmojiInteractionLayer;
        public bool EmojiColliderEnabled;
        public bool EmojiColliderIsTrigger;
        public bool EmojiFlyingGraphicActive;
        public bool EmojiDecalGraphicActive;
        public string State;
        public int ItemId;
        public int ItemCount;
        public string InputAction;
        public float InputYaw;
        public float InputPitch;
        public bool CheckInventory;
        public int UsedBagCapacity;
        public int StageCurrency;
        public float BagSpeedMultiplier;
        public bool CheckHeldObject;
        public int HeldObjectId;
        public bool CheckHud;
        public float HudFillAmount;
        public bool HudIsWarning;
        public bool HudHasNumericText;
        public Color HudColor;
        public bool IsExitSpawnPointChecked;
        public bool IsNumericKeyImmediateFireChecked;
        public bool IsBothMinimapMarkersChecked;
        public bool IsCooperativeCarryQuorumChecked;
        public bool IsCooperativeCarryLossChecked;
        public bool IsStorageCurrencyAndWeightChecked;

        public bool IsRenewedRulesCompliant =>
            IsExitSpawnPointChecked &&
            IsNumericKeyImmediateFireChecked &&
            IsBothMinimapMarkersChecked &&
            IsCooperativeCarryQuorumChecked &&
            IsCooperativeCarryLossChecked &&
            IsStorageCurrencyAndWeightChecked;

        public bool IsRenewedRulesPhaseCompliant(string step)
        {
            switch (step)
            {
                case "exit-dedicated-spawn-check":
                    return IsExitSpawnPointChecked;
                case "numeric-key-fire-host":
                case "numeric-key-fire-client":
                    return IsNumericKeyImmediateFireChecked;
                case "numeric-key-fire-and-marker-check":
                    return IsBothMinimapMarkersChecked;
                case "cooperative-carry-quorum-check":
                    return IsCooperativeCarryQuorumChecked;
                case "cooperative-carry-loss-check":
                    return IsCooperativeCarryLossChecked;
                case "bag-host-stored-with-b":
                case "bag-client-warning-hud-and-speed":
                case "bag-client-over-capacity-held":
                    return IsStorageCurrencyAndWeightChecked;
                default:
                    return true;
            }
        }

        public string Error;

        public void Write(string path)
        {
            MultiplayerAutomationJsonFile.Write(path, this);
        }

        public static bool TryRead(
            string path,
            out MultiplayerInteractionObservationDTO observation,
            out string error)
        {
            return MultiplayerAutomationJsonFile.TryRead(
                path,
                Validate,
                out observation,
                out error);
        }

        private static string Validate(MultiplayerInteractionObservationDTO observation)
        {
            if (observation == null)
            {
                return "Observation file is malformed.";
            }

            if (observation.ProtocolVersion == 0)
            {
                return "Observation ProtocolVersion is missing.";
            }

            if (observation.ProtocolVersion != MultiplayerAutomationProtocol.CurrentVersion)
            {
                return $"Observation ProtocolVersion {observation.ProtocolVersion} is unsupported.";
            }

            return string.IsNullOrWhiteSpace(observation.Step)
                ? "Observation file is malformed: Step is required."
                : string.Empty;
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

        public static int GetRawNetworkObjectId(NetworkId networkId)
        {
            return networkId.IsValid ? unchecked((int)networkId.Raw) : 0;
        }

        public static float ResolveBagSpeedMultiplier(
            IBagCapacityPolicy policy,
            int usedCapacity,
            int maxCapacity)
        {
            return (policy ?? new LinearBagCapacityPolicy())
                .CalculateSpeedMultiplier(usedCapacity, maxCapacity);
        }

        public static int SelectFirstClearInteractionDirection(bool[] blockedDirections)
        {
            if (blockedDirections == null) throw new ArgumentNullException(nameof(blockedDirections));
            for (int index = 0; index < blockedDirections.Length; index++)
            {
                if (!blockedDirections[index])
                {
                    return index;
                }
            }

            return -1;
        }

        public static bool IsBagStateMatch(
            MultiplayerInteractionObservationDTO expected,
            MultiplayerInteractionObservationDTO observed,
            out string error)
        {
            if (expected == null) throw new ArgumentNullException(nameof(expected));
            if (observed == null) throw new ArgumentNullException(nameof(observed));

            var mismatches = new StringBuilder(128);
            if (expected.CheckInventory)
            {
                AppendMismatch(mismatches, "UsedBagCapacity", expected.UsedBagCapacity, observed.UsedBagCapacity);
                AppendMismatch(mismatches, "StageCurrency", expected.StageCurrency, observed.StageCurrency);
                if (Mathf.Abs(expected.BagSpeedMultiplier - observed.BagSpeedMultiplier) > 0.001f)
                {
                    AppendMismatch(
                        mismatches,
                        "BagSpeedMultiplier",
                        expected.BagSpeedMultiplier.ToString("0.000"),
                        observed.BagSpeedMultiplier.ToString("0.000"));
                }
            }

            if (expected.CheckHeldObject)
            {
                AppendMismatch(mismatches, "HeldObjectId", expected.HeldObjectId, observed.HeldObjectId);
            }

            error = mismatches.ToString();
            return error.Length == 0;
        }

        public static bool IsHudStateMatch(
            MultiplayerInteractionObservationDTO expected,
            MultiplayerInteractionObservationDTO observed,
            out string error)
        {
            if (expected == null) throw new ArgumentNullException(nameof(expected));
            if (observed == null) throw new ArgumentNullException(nameof(observed));
            if (!expected.CheckHud)
            {
                error = string.Empty;
                return true;
            }

            var mismatches = new StringBuilder(128);
            if (Mathf.Abs(expected.HudFillAmount - observed.HudFillAmount) > 0.01f)
            {
                AppendMismatch(
                    mismatches,
                    "HudFillAmount",
                    expected.HudFillAmount.ToString("0.000"),
                    observed.HudFillAmount.ToString("0.000"));
            }

            AppendMismatch(mismatches, "HudIsWarning", expected.HudIsWarning, observed.HudIsWarning);
            AppendMismatch(mismatches, "HudHasNumericText", expected.HudHasNumericText, observed.HudHasNumericText);
            if (MaxColorDifference(expected.HudColor, observed.HudColor) > (1.0f / 255.0f))
            {
                AppendMismatch(mismatches, "HudColor", expected.HudColor, observed.HudColor);
            }

            error = mismatches.ToString();
            return error.Length == 0;
        }

        private static float MaxColorDifference(Color left, Color right)
        {
            return Mathf.Max(
                Mathf.Abs(left.r - right.r),
                Mathf.Abs(left.g - right.g),
                Mathf.Abs(left.b - right.b),
                Mathf.Abs(left.a - right.a));
        }

        private static void AppendMismatch(StringBuilder builder, string name, object expected, object observed)
        {
            if (Equals(expected, observed))
            {
                return;
            }

            if (builder.Length > 0)
            {
                builder.Append("; ");
            }

            builder.Append(name);
            builder.Append(" expected=");
            builder.Append(expected);
            builder.Append(" observed=");
            builder.Append(observed);
        }
    }
}
