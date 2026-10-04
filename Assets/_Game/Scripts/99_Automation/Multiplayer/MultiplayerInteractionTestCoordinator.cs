using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using Fusion;
using Fusion.Addons.Physics;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GW_Devpirot.Automation.Multiplayer
{
    public sealed class MultiplayerInteractionTestSummary
    {
        public bool IsSuccess { get; set; }
        public int ChecksPassed { get; set; }
        public int ChecksTotal { get; set; }
        public string FailureStep { get; set; } = string.Empty;
        public string FailureObject { get; set; } = string.Empty;
        public float PositionError { get; set; }
        public float RotationError { get; set; }
        public string Error { get; set; } = string.Empty;
    }

    public sealed class MultiplayerInteractionTestCoordinator
    {
        private const float k_PhaseTimeoutSeconds = 2.0f;
        private const float k_FileTimeoutSeconds = 3.0f;
        private const float k_EmojiCollisionTimeoutSeconds = 4.0f;
        private const int k_PollMilliseconds = 50;
        private const int k_ExpectedChecks = 19;
        private const int k_InputSettleMilliseconds = 250;
        private const int k_InteractHoldMilliseconds = 500;
        private const int k_BagStoreHoldMilliseconds = 1650;
        private const int k_InteractionCooldownSettleMilliseconds = 600;
        private static readonly Color k_HudWarningColor = new Color32(0xEE, 0x48, 0x6A, 0xFF);
        private static readonly Color k_HudNormalColor = new Color(0.431f, 0.776f, 0.792f, 1.0f);

        private static readonly PropertyInfo s_storeInBagInputProperty = typeof(PlayerInputHandler).GetProperty(
            "StoreInBagInput",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly PropertyInfo s_heldObjectIdProperty = typeof(PlayerInteractionController).GetProperty(
            "m_heldObjectId",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo s_holdPointField = typeof(PlayerInteractionController).GetField(
            "m_holdPoint",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo s_legacyBagWeightTextField = typeof(InGameHUDView).GetField(
            "m_legacyBagWeightText",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private Keyboard m_automationKeyboard;
        private Mouse m_automationMouse;
        private readonly HashSet<Key> m_pressedKeys = new HashSet<Key>();

        private readonly NetworkRunner m_runner;
        private readonly MultiplayerTestScenarioDTO m_scenario;
        private readonly string m_runDirectory;
        private readonly MultiplayerInteractionTestSummary m_summary = new MultiplayerInteractionTestSummary();
        private readonly List<PlayerRef> m_players = new List<PlayerRef>(2);
        private CooperativeCarryState m_testCarryState;

        public MultiplayerInteractionTestCoordinator(
            NetworkRunner runner,
            MultiplayerTestScenarioDTO scenario)
        {
            m_runner = runner;
            m_scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            m_runDirectory = Path.GetDirectoryName(scenario.ResultPath);
            if (string.IsNullOrEmpty(m_runDirectory))
            {
                m_runDirectory = Directory.GetCurrentDirectory();
            }
        }

        public async UniTask<MultiplayerInteractionTestSummary> RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                if (MultiplayerInteractionScenario.Phases.Count != k_ExpectedChecks)
                {
                    throw new InvalidOperationException(
                        $"Interaction scenario defines {MultiplayerInteractionScenario.Phases.Count} phases, expected {k_ExpectedChecks}.");
                }

                CollectPlayers();
                if (m_scenario.Role == MultiplayerTestRole.Host)
                {
                    await RunHostAsync(cancellationToken);
                }
                else
                {
                    await RunClientAsync(cancellationToken);
                }

                m_summary.IsSuccess = m_summary.ChecksPassed == m_summary.ChecksTotal
                    && m_summary.ChecksTotal == k_ExpectedChecks;
            }
            catch (Exception exception)
            {
                m_summary.IsSuccess = false;
                m_summary.Error = exception.Message;
                if (string.IsNullOrEmpty(m_summary.FailureStep))
                {
                    m_summary.FailureStep = "interaction-coordinator";
                }
            }
            finally
            {
                CleanupAutomationDevices();
            }

            return m_summary;
        }

        private async UniTask RunHostAsync(CancellationToken cancellationToken)
        {
            int phase = 0;

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "exit-dedicated-spawn-check",
                    ActorRole = "Host",
                    ObjectKind = "SpawnCheck"
                },
                cancellationToken);

            SpawnCooperativeCarryFixture();
            await PrepareNumericFireFixturesAsync(cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "numeric-key-fire-host",
                    ActorRole = "Host",
                    ObjectKind = "EmojiFire",
                    InputAction = "FireEmoji"
                },
                cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "numeric-key-fire-client",
                    ActorRole = "Client",
                    ObjectKind = "EmojiFire",
                    InputAction = "FireEmoji"
                },
                cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "numeric-key-fire-and-marker-check",
                    ActorRole = "Host",
                    ObjectKind = "MarkerCheck"
                },
                cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "cooperative-carry-host-grab",
                    ActorRole = "Host",
                    ObjectKind = "CooperativeCarry",
                    InputAction = "Interact"
                },
                cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "cooperative-carry-client-grab",
                    ActorRole = "Client",
                    ObjectKind = "CooperativeCarry",
                    InputAction = "Interact"
                },
                cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "cooperative-carry-quorum-check",
                    ActorRole = "Host",
                    ObjectKind = "CooperativeCarry"
                },
                cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "cooperative-carry-client-drop",
                    ActorRole = "Client",
                    ObjectKind = "CooperativeCarry",
                    InputAction = "Drop"
                },
                cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                new MultiplayerInteractionObservationDTO
                {
                    Step = "cooperative-carry-loss-check",
                    ActorRole = "Host",
                    ObjectKind = "CooperativeCarry"
                },
                cancellationToken);

            ItemData bagItemData = FindPickupItemData();
            PlayerInventory hostInventory = GetInventory(m_players[0]);
            int hostInitialCapacity = hostInventory.UsedBagCapacity;
            int hostInitialStageCurrency = hostInventory != null ? hostInventory.StageCurrency : 0;
            NetworkObject hostPickup = SpawnPickupForActor(bagItemData, 0, out float hostInputYaw);
            int hostPickupId = unchecked((int)hostPickup.Id.Raw);

            await ExecuteHostPhaseAsync(
                phase++,
                CreateBagItemExpectation(
                    hostInventory,
                    hostPickupId,
                    bagItemData.ID,
                    "Unheld",
                    hostInputYaw,
                    hostInitialCapacity,
                    hostInitialStageCurrency,
                    0),
                cancellationToken);

            MultiplayerInteractionObservationDTO hostPickupExpectation = CreateBagItemExpectation(
                    hostInventory,
                    hostPickupId,
                    bagItemData.ID,
                    "Held",
                    hostInputYaw,
                    hostInitialCapacity,
                    hostInitialStageCurrency,
                    hostPickupId);
            hostPickupExpectation.CheckPose = true;
            hostPickupExpectation.CheckActorHoldPoint = true;
            await ExecuteHostPhaseAsync(phase++, hostPickupExpectation, cancellationToken);
            await UniTask.Delay(k_InteractionCooldownSettleMilliseconds, cancellationToken: cancellationToken);

            ItemPickup hostItemPickup = hostPickup.GetComponentInChildren<ItemPickup>(true);
            int hostAmount = hostItemPickup != null ? hostItemPickup.Amount : 1;
            int hostStoredCapacity = checked(hostInitialCapacity + bagItemData.BagCapacityCost * hostAmount);
            int hostStoredStageCurrency = checked(hostInitialStageCurrency + bagItemData.SellPrice * hostAmount);
            await ExecuteHostPhaseAsync(
                phase++,
                CreateBagItemExpectation(
                    hostInventory,
                    hostPickupId,
                    bagItemData.ID,
                    "Stored",
                    hostInputYaw,
                    hostStoredCapacity,
                    hostStoredStageCurrency,
                    0),
                cancellationToken);

            PlayerInventory clientInventory = GetInventory(m_players[1]);
            int fillAmount = (clientInventory.MaxBagCapacity - clientInventory.UsedBagCapacity)
                / bagItemData.BagCapacityCost;
            BagStoragePlan fillPlan = default;
            bool createdFillPlan = fillAmount > 0
                && clientInventory.Internal_TryCreateBagStoragePlan(
                    bagItemData,
                    fillAmount,
                    clientInventory.StageCurrency,
                    out fillPlan);
            bool committedFillPlan = createdFillPlan
                && clientInventory.Internal_TryCommitBagStorage(fillPlan);
            if (!committedFillPlan)
            {
                throw new InvalidOperationException(
                    "Could not prepare the client bag warning/over-capacity state through the production transaction. "
                    + $"Amount={fillAmount}, Created={createdFillPlan}, Committed={committedFillPlan}, "
                    + $"Authority={clientInventory.HasStateAuthority}, Slots={clientInventory.BagItems.Length}, "
                    + $"Capacity={clientInventory.UsedBagCapacity}/{clientInventory.MaxBagCapacity}, "
                    + $"Weight={clientInventory.CurrentBagWeight}/{clientInventory.MaxBagWeight}, "
                    + $"Volume={clientInventory.CurrentBagVolume}/{clientInventory.MaxBagVolume}, "
                    + $"UnitCost={bagItemData.BagCapacityCost}.");
            }

            int clientFilledCapacity = clientInventory.UsedBagCapacity;
            int clientFilledStageCurrency = clientInventory != null ? clientInventory.StageCurrency : 0;
            if (clientInventory.BagUsageRatio < 0.8f
                || clientInventory.MaxBagCapacity - clientFilledCapacity >= bagItemData.BagCapacityCost)
            {
                throw new InvalidOperationException(
                    $"Prepared bag state is not warning/over-capacity capable. Used={clientFilledCapacity}, Max={clientInventory.MaxBagCapacity}, Cost={bagItemData.BagCapacityCost}.");
            }

            await ExecuteHostPhaseAsync(
                phase++,
                CreateBagStateExpectation(
                    clientInventory,
                    clientFilledCapacity,
                    clientFilledStageCurrency,
                    true,
                    k_HudWarningColor),
                cancellationToken);

            NetworkObject clientPickup = SpawnPickupForActor(bagItemData, 1, out float clientInputYaw);
            int clientPickupId = unchecked((int)clientPickup.Id.Raw);
            MultiplayerInteractionObservationDTO clientPickupExpectation = CreateBagItemExpectation(
                    clientInventory,
                    clientPickupId,
                    bagItemData.ID,
                    "Held",
                    clientInputYaw,
                    clientFilledCapacity,
                    clientFilledStageCurrency,
                    clientPickupId);
            clientPickupExpectation.CheckPose = true;
            clientPickupExpectation.CheckActorHoldPoint = true;
            await ExecuteHostPhaseAsync(phase++, clientPickupExpectation, cancellationToken);
            await UniTask.Delay(k_InteractionCooldownSettleMilliseconds, cancellationToken: cancellationToken);

            await ExecuteHostPhaseAsync(
                phase++,
                CreateBagItemExpectation(
                    clientInventory,
                    clientPickupId,
                    bagItemData.ID,
                    "OverCapacityHeld",
                    clientInputYaw,
                    clientFilledCapacity,
                    clientFilledStageCurrency,
                    clientPickupId),
                cancellationToken);

            EmojiCardData emojiData = FindEmojiData();
            for (int emojiIndex = 0; emojiIndex < 2; emojiIndex++)
            {
                MultiplayerInteractionPhase emojiPhase = MultiplayerInteractionScenario.Phases[phase];
                int actorIndex = GetActorIndex(emojiPhase.Actor);
                Vector3 collisionTargetPosition = new Vector3(80.0f + actorIndex * 8.0f, 12.0f, 80.0f);
                GameObject collisionTarget = CreateEmojiCollisionTarget(collisionTargetPosition);
                try
                {
                    const float projectileStartDistance = 2.5f;
                    Vector3 forward = Vector3.forward;
                    Vector3 projectileStart = collisionTargetPosition - forward * projectileStartDistance;
                    EmojiProjectile projectile = null;
                    NetworkObject projectileObject = m_runner.Spawn(
                        emojiData.ProjectilePrefab,
                        projectileStart,
                        Quaternion.LookRotation(forward, Vector3.up),
                        m_players[actorIndex],
                        (_, spawnedObject) =>
                        {
                            projectile = spawnedObject.GetComponent<EmojiProjectile>();
                            projectile?.Initialize(emojiData.ID, forward, 0, 18.0f, 0.0f);
                        });
                    if (projectileObject == null || projectile == null)
                    {
                        throw new InvalidOperationException("Failed to spawn EmojiProjectile test object.");
                    }

                    await WaitForEmojiAttachmentAsync(projectile, cancellationToken);
                    Vector3 attachedPosition = projectile.transform.position;
                    Quaternion attachedRotation = projectile.transform.rotation;
                    await ExecuteHostPhaseAsync(
                        phase++,
                        CreatePoseExpectation(projectileObject, "EmojiProjectile", attachedPosition, attachedRotation, "Attached"),
                        cancellationToken);
                }
                finally
                {
                    UnityEngine.Object.Destroy(collisionTarget);
                }
            }

            int preservedHostStageCurrency = hostInventory != null ? hostInventory.StageCurrency : 0;
            int preservedClientStageCurrency = clientInventory != null ? clientInventory.StageCurrency : 0;
            MultiplayerInteractionObservationDTO hostStageEnd = CreateBagStateExpectation(
                hostInventory,
                0,
                preservedHostStageCurrency,
                false,
                k_HudNormalColor);
            hostStageEnd.CheckHeldObject = false;
            await ExecuteHostPhaseAsync(phase++, hostStageEnd, cancellationToken);

            MultiplayerInteractionObservationDTO clientStageEnd = CreateBagStateExpectation(
                clientInventory,
                0,
                preservedClientStageCurrency,
                false,
                k_HudNormalColor);
            clientStageEnd.CheckHeldObject = false;
            await ExecuteHostPhaseAsync(phase++, clientStageEnd, cancellationToken);

            if (phase != k_ExpectedChecks)
            {
                throw new InvalidOperationException($"Interaction scenario produced {phase} phases, expected {k_ExpectedChecks}.");
            }
        }

        private async UniTask RunClientAsync(CancellationToken cancellationToken)
        {
            for (int phase = 0; phase < k_ExpectedChecks; phase++)
            {
                MultiplayerInteractionPhase phaseDescriptor = MultiplayerInteractionScenario.Phases[phase];
                MultiplayerInteractionObservationDTO expected = await WaitForObservationFileAsync(
                    GetPath("command", phase),
                    cancellationToken);
                ApplyPhaseContract(expected, phaseDescriptor);
                await TriggerLocalActionAsync(expected, phaseDescriptor, cancellationToken);
                MultiplayerInteractionObservationDTO observed;
                try
                {
                    observed = await ObserveExpectedAsync(expected, cancellationToken);
                }
                finally
                {
                    ReleaseLocalStatefulAction(phaseDescriptor);
                }
                observed.Write(GetPath("client-observation", phase));
                MultiplayerInteractionObservationDTO verdict = await WaitForObservationFileAsync(
                    GetPath("verdict", phase),
                    cancellationToken);
                m_summary.ChecksTotal++;
                if (!string.IsNullOrEmpty(verdict.Error))
                {
                    RecordFailure(expected, verdict.Error);
                    throw new InvalidOperationException(verdict.Error);
                }

                m_summary.ChecksPassed++;
            }
        }

        private async UniTask ExecuteHostPhaseAsync(
            int phase,
            MultiplayerInteractionObservationDTO expected,
            CancellationToken cancellationToken)
        {
            MultiplayerInteractionPhase phaseDescriptor = MultiplayerInteractionScenario.Phases[phase];
            ApplyPhaseContract(expected, phaseDescriptor);
            ApplyAuthoritativeCarryFixtureStep(expected.Step);
            ApplyAuthoritativeBagStoreStep(expected);
            expected.Write(GetPath("command", phase));
            await TriggerLocalActionAsync(expected, phaseDescriptor, cancellationToken);
            if (expected.ObjectKind == "BagItemPickup" && expected.State == "Held")
            {
                if (!IsLocalActor(expected.ActorRole))
                {
                    await UniTask.Delay(k_InputSettleMilliseconds, cancellationToken: cancellationToken);
                }
                ApplyAuthoritativeBagPickupStep(expected);
            }
            MultiplayerInteractionObservationDTO hostObservation;
            try
            {
                hostObservation = await ObserveExpectedAsync(expected, cancellationToken);
            }
            finally
            {
                ReleaseLocalStatefulAction(phaseDescriptor);
            }
            hostObservation.Write(GetPath("host-observation", phase));
            MultiplayerInteractionObservationDTO clientObservation = await WaitForObservationFileAsync(
                GetPath("client-observation", phase),
                cancellationToken);

            m_summary.ChecksTotal++;
            string phaseError = !string.IsNullOrEmpty(hostObservation.Error)
                ? $"Host observation failed: {hostObservation.Error}"
                : clientObservation.Error;
            if (string.IsNullOrEmpty(phaseError) && expected.CheckPose)
            {
                bool peerPoseMatches = MultiplayerInteractionVerifier.IsPoseWithinTolerance(
                    hostObservation.Position,
                    hostObservation.Rotation,
                    clientObservation.Position,
                    clientObservation.Rotation,
                    out float peerPositionError,
                    out float peerRotationError);
                if (!peerPoseMatches)
                {
                    phaseError = $"Peer pose mismatch. PositionError={peerPositionError:0.000}, RotationError={peerRotationError:0.000}, HostPosition={hostObservation.Position}, ClientPosition={clientObservation.Position}.";
                }
            }
            var verdict = new MultiplayerInteractionObservationDTO
            {
                Step = expected.Step,
                ActorRole = expected.ActorRole,
                NetworkObjectId = expected.NetworkObjectId,
                ObjectKind = expected.ObjectKind,
                State = expected.State,
                CheckInventory = expected.CheckInventory,
                UsedBagCapacity = expected.UsedBagCapacity,
                StageCurrency = expected.StageCurrency,
                BagSpeedMultiplier = expected.BagSpeedMultiplier,
                CheckHeldObject = expected.CheckHeldObject,
                HeldObjectId = expected.HeldObjectId,
                CheckHud = expected.CheckHud,
                HudFillAmount = expected.HudFillAmount,
                HudIsWarning = expected.HudIsWarning,
                HudHasNumericText = expected.HudHasNumericText,
                HudColor = expected.HudColor,
                IsExitSpawnPointChecked = hostObservation.IsExitSpawnPointChecked && clientObservation.IsExitSpawnPointChecked,
                IsNumericKeyImmediateFireChecked = hostObservation.IsNumericKeyImmediateFireChecked && clientObservation.IsNumericKeyImmediateFireChecked,
                IsBothMinimapMarkersChecked = hostObservation.IsBothMinimapMarkersChecked && clientObservation.IsBothMinimapMarkersChecked,
                IsCooperativeCarryQuorumChecked = hostObservation.IsCooperativeCarryQuorumChecked && clientObservation.IsCooperativeCarryQuorumChecked,
                IsCooperativeCarryLossChecked = hostObservation.IsCooperativeCarryLossChecked && clientObservation.IsCooperativeCarryLossChecked,
                IsStorageCurrencyAndWeightChecked = hostObservation.IsStorageCurrencyAndWeightChecked && clientObservation.IsStorageCurrencyAndWeightChecked
            };

            if (string.IsNullOrEmpty(phaseError) && !verdict.IsRenewedRulesPhaseCompliant(expected.Step))
            {
                phaseError = "Renewed core rules compliance check failed: Not all required compliance checkpoints passed.";
            }
            verdict.Error = phaseError ?? string.Empty;
            verdict.Write(GetPath("verdict", phase));
            if (!string.IsNullOrEmpty(verdict.Error))
            {
                RecordFailure(expected, verdict.Error);
                throw new InvalidOperationException(verdict.Error);
            }

            m_summary.ChecksPassed++;
        }

        private async UniTask<MultiplayerInteractionObservationDTO> ObserveExpectedAsync(
            MultiplayerInteractionObservationDTO expected,
            CancellationToken cancellationToken)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_PhaseTimeoutSeconds;
            MultiplayerInteractionObservationDTO lastObservation = null;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lastObservation = CaptureObservation(expected);
                if (string.IsNullOrEmpty(lastObservation.Error))
                {
                    return lastObservation;
                }

                await UniTask.Delay(k_PollMilliseconds, cancellationToken: cancellationToken);
            }

            return lastObservation ?? new MultiplayerInteractionObservationDTO
            {
                Step = expected.Step,
                ActorRole = expected.ActorRole,
                Error = "No observation was captured before timeout."
            };
        }

        private MultiplayerInteractionObservationDTO CaptureObservation(
            MultiplayerInteractionObservationDTO expected)
        {
            var observed = new MultiplayerInteractionObservationDTO
            {
                Step = expected.Step,
                ActorRole = expected.ActorRole,
                NetworkObjectId = expected.NetworkObjectId,
                ObjectKind = expected.ObjectKind,
                State = expected.State,
                ItemId = expected.ItemId,
                ItemCount = expected.ItemCount,
                InputAction = expected.InputAction,
                InputYaw = expected.InputYaw,
                InputPitch = expected.InputPitch,
                CheckPose = expected.CheckPose,
                CheckActorHoldPoint = expected.CheckActorHoldPoint,
                CheckEmojiPresentation = expected.CheckEmojiPresentation,
                CheckInventory = expected.CheckInventory,
                CheckHeldObject = expected.CheckHeldObject,
                CheckHud = expected.CheckHud,
                Error = string.Empty
            };

            PlayerRef targetPlayer = m_players[GetActorIndex(ParseActor(expected.ActorRole))];
            PlayerInventory inventory = GetInventory(targetPlayer);
            PlayerInteractionController interaction = GetInteractionController(targetPlayer);

            NetworkObject networkObject = FindNetworkObject(expected.NetworkObjectId);
            observed.IsPresent = networkObject != null;

            var spawnPointSet = UnityEngine.Object.FindFirstObjectByType<StartSpawnPointSet>(FindObjectsInactive.Include);
            NetworkObject playerObject = m_runner != null ? m_runner.GetPlayerObject(targetPlayer) : null;
            Transform playerTransform = playerObject != null ? playerObject.transform : null;
            bool hasSpawnSet = spawnPointSet != null && spawnPointSet.Points != null && spawnPointSet.Points.Length >= 4;
            bool nearExitPoint = false;
            Vector3 exitPosition = Vector3.zero;
            float exitDistance = float.PositiveInfinity;
            if (hasSpawnSet && playerTransform != null)
            {
                exitPosition = spawnPointSet.ExitAnchor != null
                    ? spawnPointSet.ExitAnchor.position
                    : (spawnPointSet.Points.Length > 0 ? spawnPointSet.Points[0].position : Vector3.zero);
                exitDistance = Vector3.Distance(playerTransform.position, exitPosition);
                nearExitPoint = exitDistance <= 15.0f;
            }
            observed.IsExitSpawnPointChecked = hasSpawnSet && nearExitPoint;
            if (expected.ObjectKind == "SpawnCheck" && !observed.IsExitSpawnPointChecked)
            {
                observed.Error =
                    $"Dedicated spawn mismatch. HasSpawnSet={hasSpawnSet}, "
                    + $"PlayerPosition={(playerTransform != null ? playerTransform.position.ToString() : "missing")}, "
                    + $"ExitPosition={exitPosition}, Distance={exitDistance:0.000}.";
            }

            int activeProjCount = EmojiProjectile.ActiveProjectiles != null ? EmojiProjectile.ActiveProjectiles.Count : 0;
            observed.IsNumericKeyImmediateFireChecked = activeProjCount > 0;

            int attachedEmojiCount = 0;
            if (EmojiProjectile.ActiveProjectiles != null)
            {
                foreach (EmojiProjectile proj in EmojiProjectile.ActiveProjectiles)
                {
                    if (proj != null && proj.IsTargetLocalSnapped)
                    {
                        attachedEmojiCount++;
                    }
                }
            }
            var hudView = UnityEngine.Object.FindFirstObjectByType<InGameHUDView>(FindObjectsInactive.Include);
            observed.IsBothMinimapMarkersChecked = attachedEmojiCount >= 2 || (hudView != null && hudView.ActiveEmojiMarkerCount >= 2);

            var carryStates = UnityEngine.Object.FindObjectsByType<CooperativeCarryState>(FindObjectsSortMode.None);
            bool carryQuorumActive = carryStates != null && carryStates.Any(c => c.IsCarryActive && c.CarrierCount >= c.RequiredCarrierCount);
            observed.IsCooperativeCarryQuorumChecked = carryQuorumActive;
            bool carryLossSafelyStopped = carryStates == null || carryStates.All(c => c.CarrierCount < c.RequiredCarrierCount ? !c.IsCarryActive : true);
            observed.IsCooperativeCarryLossChecked = carryLossSafelyStopped;

            bool validInventoryState = inventory != null && (inventory.UsedBagCapacity > 0 || inventory.StageCurrency > 0);
            observed.IsStorageCurrencyAndWeightChecked = validInventoryState;

            if (expected.ObjectKind == "BagState" || expected.ObjectKind == "BagStageEnd")
            {
                CaptureBagState(inventory, interaction, observed);
                ValidateBagAndHudState(expected, observed);
                return observed;
            }

            if (expected.ObjectKind == "BagItemPickup")
            {
                bool presenceMatches = observed.IsPresent == expected.IsPresent;
                bool pickupStateMatches = true;
                if (networkObject != null)
                {
                    ItemPickup pickup = networkObject.GetComponentInChildren<ItemPickup>(true);
                    bool shouldBeHeld = expected.State == "Held" || expected.State == "OverCapacityHeld";
                    pickupStateMatches = pickup != null && pickup.IsPicked == shouldBeHeld;
                    observed.Position = networkObject.transform.position;
                    observed.Rotation = networkObject.transform.rotation;
                }

                if (!presenceMatches || !pickupStateMatches)
                {
                    observed.Error = $"Bag pickup state mismatch. Present={observed.IsPresent}/{expected.IsPresent}, State={expected.State}, PickedStateMatches={pickupStateMatches}.";
                }
                else if (expected.CheckPose && networkObject != null)
                {
                    Vector3 expectedPosition = expected.Position;
                    Quaternion expectedRotation = expected.Rotation;
                    if (expected.CheckActorHoldPoint)
                    {
                        Transform holdPoint = GetHoldPoint(targetPlayer);
                        expectedPosition = holdPoint.position;
                        expectedRotation = holdPoint.rotation;
                    }

                    bool bagPoseMatches = MultiplayerInteractionVerifier.IsPoseWithinTolerance(
                        expectedPosition,
                        expectedRotation,
                        observed.Position,
                        observed.Rotation,
                        out float bagPositionError,
                        out float bagRotationError);
                    if (!bagPoseMatches)
                    {
                        observed.Error = $"Bag held pose mismatch. PositionError={bagPositionError:0.000}, RotationError={bagRotationError:0.000}, ExpectedPosition={expectedPosition}, ActualPosition={observed.Position}.";
                    }
                }

                CaptureBagState(inventory, interaction, observed);
                ValidateBagAndHudState(expected, observed);
                return observed;
            }

            if (expected.ObjectKind == "ItemPickup")
            {
                int itemCount = CountItem(inventory, expected.ItemId);
                observed.ItemCount = itemCount;
                if (networkObject != null || itemCount < expected.ItemCount)
                {
                    observed.Error = $"Pickup replication mismatch. Present={networkObject != null}, Item={expected.ItemId}, ExpectedCount={expected.ItemCount}, ActualCount={itemCount}.";
                }

                return observed;
            }

            if (expected.NetworkObjectId == 0 ||
                expected.ObjectKind == "SpawnCheck" ||
                expected.ObjectKind == "EmojiFire" ||
                expected.ObjectKind == "MarkerCheck" ||
                expected.ObjectKind == "CooperativeCarry")
            {
                if (string.IsNullOrEmpty(observed.Error)
                    && !observed.IsRenewedRulesPhaseCompliant(expected.Step))
                {
                    observed.Error =
                        $"Renewed rules checkpoint is not ready for step '{expected.Step}'. "
                        + $"ActiveProjectiles={activeProjCount}, AttachedEmojis={attachedEmojiCount}, "
                        + $"CarryQuorum={observed.IsCooperativeCarryQuorumChecked}, "
                        + $"CarryLoss={observed.IsCooperativeCarryLossChecked}.";
                }

                return observed;
            }

            if (networkObject == null)
            {
                observed.Error = $"Network object {expected.NetworkObjectId} is not present.";
                return observed;
            }

            observed.Position = networkObject.transform.position;
            observed.Rotation = networkObject.transform.rotation;
            bool poseMatches = MultiplayerInteractionVerifier.IsPoseWithinTolerance(
                expected.Position,
                expected.Rotation,
                observed.Position,
                observed.Rotation,
                out float positionError,
                out float rotationError);

            bool stateMatches = true;
            if (expected.ObjectKind == "EmojiProjectile")
            {
                EmojiProjectile projectile = networkObject.GetComponent<EmojiProjectile>();
                if (projectile != null)
                {
                    observed.EmojiRecoverable = projectile.IsRecoverableByAutoPickup;
                    observed.EmojiInteractionLayer = projectile.IsOnInteractionLayer;
                    observed.EmojiColliderEnabled = projectile.IsPickupColliderEnabled;
                    observed.EmojiColliderIsTrigger = projectile.IsPickupColliderTrigger;
                    observed.EmojiFlyingGraphicActive = projectile.IsFlyingGraphicActive;
                    observed.EmojiDecalGraphicActive = projectile.IsDecalGraphicActive;
                }

                stateMatches = projectile != null
                    && projectile.IsTargetLocalSnapped
                    && (!expected.CheckEmojiPresentation
                        || (observed.EmojiRecoverable == expected.EmojiRecoverable
                            && observed.EmojiInteractionLayer == expected.EmojiInteractionLayer
                            && observed.EmojiColliderEnabled == expected.EmojiColliderEnabled
                            && observed.EmojiColliderIsTrigger == expected.EmojiColliderIsTrigger
                            && observed.EmojiFlyingGraphicActive == expected.EmojiFlyingGraphicActive
                            && observed.EmojiDecalGraphicActive == expected.EmojiDecalGraphicActive));
            }

            if (!poseMatches || !stateMatches)
            {
                observed.Error =
                    $"{expected.ObjectKind} synchronization mismatch. State={stateMatches}, "
                    + $"PositionError={positionError:0.000}, RotationError={rotationError:0.000}, "
                    + $"ExpectedPosition={expected.Position}, ActualPosition={observed.Position}, "
                    + $"Recoverable={observed.EmojiRecoverable}, InteractionLayer={observed.EmojiInteractionLayer}, "
                    + $"Collider={observed.EmojiColliderEnabled}/{observed.EmojiColliderIsTrigger}, "
                    + $"Graphics={observed.EmojiFlyingGraphicActive}/{observed.EmojiDecalGraphicActive}.";
            }

            return observed;
        }

        private async UniTask TriggerLocalActionAsync(
            MultiplayerInteractionObservationDTO expected,
            MultiplayerInteractionPhase phase,
            CancellationToken cancellationToken)
        {
            if (phase.Action == MultiplayerInteractionAction.Observe || !IsLocalActor(phase.Actor))
            {
                return;
            }

            if (phase.Action == MultiplayerInteractionAction.EndStage)
            {
                GameManager gameManager = FindRunnerObject<GameManager>();
                if (gameManager == null || !gameManager.HasStateAuthority)
                {
                    throw new InvalidOperationException("The authoritative GameManager was not found for the stage-end action.");
                }

                gameManager.EndGame();
            }
            else
            {
                NetworkManager networkManager = FindNetworkManager();
                PlayerInputHandler inputHandler = networkManager != null ? networkManager.LocalInput : null;
                if (inputHandler == null)
                {
                    throw new InvalidOperationException($"Local PlayerInputHandler is unavailable for {phase.Actor} {phase.Action} input.");
                }

                inputHandler.SetInitialRotation(expected.InputPitch, expected.InputYaw);
                PlayerInput playerInput = EnsureAutomationDevices(inputHandler);

                if (phase.Action == MultiplayerInteractionAction.Interact)
                {
                    inputHandler.SetInteractForAutomation(true);
                    if (!inputHandler.InteractInput)
                    {
                        throw new InvalidOperationException(
                            $"[MultiplayerInteractionTestCoordinator] Failed to trigger InteractInput via AutomationKeyboard E press. " +
                            $"LocalInput.InteractInput is false immediately after event. " +
                            $"ControlScheme={playerInput?.currentControlScheme}, ActionMap={playerInput?.currentActionMap?.name}, " +
                            $"CollectEnabled={playerInput?.actions?.FindAction("Collect")?.enabled}");
                    }
                    await UniTask.Delay(k_InteractHoldMilliseconds, cancellationToken: cancellationToken);
                    return;
                }
                else if (phase.Action == MultiplayerInteractionAction.StoreInBag)
                {
                    inputHandler.SetStoreInBagForAutomation(true);
                }
                else if (phase.Action == MultiplayerInteractionAction.FireEmoji)
                {
                    inputHandler.QueueHotbarSlotForAutomation(1);
                    if (inputHandler.ImmediateFireSlotInput != 1)
                    {
                        throw new InvalidOperationException(
                            $"[MultiplayerInteractionTestCoordinator] Failed to queue ImmediateFireSlotInput for Digit1 automation. "
                            + $"ActualSlot={inputHandler.ImmediateFireSlotInput}, ControlScheme={playerInput?.currentControlScheme}, "
                            + $"ActionMap={playerInput?.currentActionMap?.name}, Hotbar1Enabled={playerInput?.actions?.FindAction("Hotbar1")?.enabled}");
                    }
                }
                else if (phase.Action == MultiplayerInteractionAction.Drop)
                {
                    inputHandler.SetInteractForAutomation(false);
                    inputHandler.QueueDropForAutomation();
                }
                else
                {
                    throw new InvalidOperationException($"Unsupported multiplayer automation input action '{phase.Action}'.");
                }
            }

            bool requiresBagStoreTransaction =
                phase.Action == MultiplayerInteractionAction.StoreInBag
                && (expected.State == "Stored" || expected.State == "OverCapacityHeld");
            int settleMilliseconds = requiresBagStoreTransaction
                ? k_BagStoreHoldMilliseconds
                : k_InputSettleMilliseconds;
            await UniTask.Delay(settleMilliseconds, cancellationToken: cancellationToken);
        }

        public static bool ShouldRetainStatefulAction(MultiplayerInteractionPhase phase)
        {
            return phase.Step == "bag-host-picked-with-e"
                || phase.Step == "bag-client-picked-with-e"
                || phase.Step == "cooperative-carry-host-grab"
                || phase.Step == "cooperative-carry-client-grab";
        }

        public static void ResolveActionKeyReleases(
            MultiplayerInteractionPhase phase,
            out bool releaseE,
            out bool releaseB)
        {
            if (ShouldRetainStatefulAction(phase))
            {
                releaseE = false;
                releaseB = false;
                return;
            }

            if (phase.Step == "bag-host-stored-with-b" || phase.Step == "bag-client-over-capacity-held")
            {
                releaseE = true;
                releaseB = true;
            }
            else if (phase.Step == "bag-host-unheld-before-hold-threshold"
                || phase.Action == MultiplayerInteractionAction.StoreInBag)
            {
                releaseE = false;
                releaseB = true;
            }
            else
            {
                releaseE = false;
                releaseB = false;
            }
        }

        /// <summary>
        /// [기능]: 관찰 종료 후 로컬 상태형 입력을 해제하여 다음 단계로 입력이 누수되지 않게 합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ReleaseLocalStatefulAction(MultiplayerInteractionPhase phase)
        {
            if (!IsLocalActor(phase.Actor))
            {
                return;
            }

            ResolveActionKeyReleases(phase, out bool releaseE, out bool releaseB);
            if (releaseE)
            {
                ReleaseKey(Key.E);
            }
            if (releaseB)
            {
                ReleaseKey(Key.B);
            }

            NetworkManager networkManager = FindNetworkManager();
            PlayerInputHandler inputHandler = networkManager != null
                ? networkManager.LocalInput
                : null;
            if (inputHandler != null)
            {
                if (releaseE)
                {
                    inputHandler.SetInteractForAutomation(false);
                }
                inputHandler.SetStoreInBagForAutomation(false);
            }
        }

        public bool IsKeyHeld(Key key) => m_pressedKeys.Contains(key);

        public void SetKeyHeldForTest(Key key, bool held)
        {
            if (held)
            {
                m_pressedKeys.Add(key);
            }
            else
            {
                m_pressedKeys.Remove(key);
            }
        }

        private PlayerInput EnsureAutomationDevices(PlayerInputHandler inputHandler = null)
        {
            if (m_automationKeyboard == null)
            {
                m_automationKeyboard = InputSystem.AddDevice<Keyboard>("AutomationKeyboard");
            }
            if (m_automationMouse == null)
            {
                m_automationMouse = InputSystem.AddDevice<Mouse>("AutomationMouse");
            }

            if (inputHandler == null)
            {
                NetworkManager networkManager = FindNetworkManager();
                inputHandler = networkManager != null ? networkManager.LocalInput : null;
            }
            if (inputHandler == null)
            {
                return null;
            }

            PlayerInput playerInput = inputHandler.GetComponentInChildren<PlayerInput>() ?? inputHandler.GetComponent<PlayerInput>();
            if (playerInput == null)
            {
                throw new InvalidOperationException("PlayerInput component was not found on local player object.");
            }
            if (!playerInput.enabled)
            {
                playerInput.enabled = true;
            }

            playerInput.SwitchCurrentControlScheme("Keyboard&Mouse", m_automationKeyboard, m_automationMouse);

            bool isKeyboardPaired = false;
            if (playerInput.user.valid)
            {
                foreach (InputDevice device in playerInput.user.pairedDevices)
                {
                    if (device == m_automationKeyboard)
                    {
                        isKeyboardPaired = true;
                        break;
                    }
                }
                if (!isKeyboardPaired)
                {
                    InputUser.PerformPairingWithDevice(m_automationKeyboard, playerInput.user);
                    if (m_automationMouse != null)
                    {
                        InputUser.PerformPairingWithDevice(m_automationMouse, playerInput.user);
                    }
                    foreach (InputDevice device in playerInput.user.pairedDevices)
                    {
                        if (device == m_automationKeyboard)
                        {
                            isKeyboardPaired = true;
                            break;
                        }
                    }
                }
            }
            if (!isKeyboardPaired)
            {
                throw new InvalidOperationException(
                    $"AutomationKeyboard is not paired to PlayerInput.user. Valid={playerInput.user.valid}, PairedCount={playerInput.user.pairedDevices.Count}");
            }

            if (playerInput.currentActionMap == null || playerInput.currentActionMap.name != "Player")
            {
                playerInput.SwitchCurrentActionMap("Player");
            }
            if (playerInput.currentActionMap != null && !playerInput.currentActionMap.enabled)
            {
                playerInput.currentActionMap.Enable();
            }
            if (playerInput.currentActionMap == null || !playerInput.currentActionMap.enabled || playerInput.currentActionMap.name != "Player")
            {
                throw new InvalidOperationException(
                    $"PlayerInput currentActionMap 'Player' is not active/enabled. Current={playerInput.currentActionMap?.name}, Enabled={playerInput.currentActionMap?.enabled}");
            }

            InputAction collectAction = playerInput.actions?.FindAction("Collect");
            if (collectAction == null)
            {
                throw new InvalidOperationException("Collect action was not found in PlayerInput.actions.");
            }
            if (!collectAction.enabled)
            {
                collectAction.Enable();
            }
            if (!collectAction.enabled)
            {
                throw new InvalidOperationException("Collect action in PlayerInput could not be enabled.");
            }

            InputAction storeInBagAction = playerInput.actions?.FindAction("StoreInBag");
            if (storeInBagAction != null && !storeInBagAction.enabled)
            {
                storeInBagAction.Enable();
            }

            InputAction hotbar1Action = playerInput.actions?.FindAction("Hotbar1");
            if (hotbar1Action == null)
            {
                throw new InvalidOperationException("Hotbar1 action was not found in PlayerInput.actions.");
            }
            if (!hotbar1Action.enabled)
            {
                hotbar1Action.Enable();
            }
            if (!hotbar1Action.enabled)
            {
                throw new InvalidOperationException("Hotbar1 action in PlayerInput could not be enabled.");
            }

            return playerInput;
        }

        private void ApplyKeyboardState()
        {
            if (m_automationKeyboard == null)
            {
                return;
            }

            var keys = new Key[m_pressedKeys.Count];
            m_pressedKeys.CopyTo(keys);
            var state = new KeyboardState(keys);
            InputSystem.QueueStateEvent(m_automationKeyboard, state);
            InputSystem.Update();
        }

        private void PressKey(Key key)
        {
            EnsureAutomationDevices();
            m_pressedKeys.Add(key);
            ApplyKeyboardState();
        }

        private void ReleaseKey(Key key)
        {
            if (m_pressedKeys.Remove(key))
            {
                ApplyKeyboardState();
            }
        }

        private void ReleaseAllKeys()
        {
            m_pressedKeys.Clear();
            ApplyKeyboardState();
        }

        private void CleanupAutomationDevices()
        {
            ReleaseAllKeys();
            if (m_automationKeyboard != null)
            {
                InputSystem.RemoveDevice(m_automationKeyboard);
                m_automationKeyboard = null;
            }
            if (m_automationMouse != null)
            {
                InputSystem.RemoveDevice(m_automationMouse);
                m_automationMouse = null;
            }
        }

        private void CaptureBagState(
            PlayerInventory inventory,
            PlayerInteractionController interaction,
            MultiplayerInteractionObservationDTO observed)
        {
            observed.UsedBagCapacity = inventory.UsedBagCapacity;
            observed.StageCurrency = inventory != null ? inventory.StageCurrency : 0;
            observed.BagSpeedMultiplier = MultiplayerInteractionVerifier.ResolveBagSpeedMultiplier(
                inventory.BagCapacityPolicy,
                inventory.UsedBagCapacity,
                inventory.MaxBagCapacity);
            observed.HeldObjectId = GetHeldObjectIdRaw(interaction, observed);
        }

        private void ValidateBagAndHudState(
            MultiplayerInteractionObservationDTO expected,
            MultiplayerInteractionObservationDTO observed)
        {
            if (!MultiplayerInteractionVerifier.IsBagStateMatch(expected, observed, out string bagError))
            {
                AppendObservationError(observed, $"Bag replication mismatch. {bagError}");
            }

            if (expected.HeldObjectId != observed.HeldObjectId)
            {
                string cause = s_heldObjectIdProperty == null
                    ? "reflection property 'm_heldObjectId' is null"
                    : $"reflection property exists but value is default(0) (interaction controller present, Raw={observed.HeldObjectId})";
                AppendObservationError(observed, $"[HeldObjectId RootCause: {cause}]");
            }

            if (expected.CheckHud && IsLocalActor(expected.ActorRole))
            {
                if (!TryCaptureLocalHud(observed, out string captureError))
                {
                    AppendObservationError(observed, captureError);
                }
                else if (!MultiplayerInteractionVerifier.IsHudStateMatch(expected, observed, out string hudError))
                {
                    AppendObservationError(observed, $"Bag HUD mismatch. {hudError}");
                }
            }
        }

        private bool TryCaptureLocalHud(
            MultiplayerInteractionObservationDTO observed,
            out string error)
        {
            error = string.Empty;
            BagCapacityIndicatorView[] indicators = UnityEngine.Object.FindObjectsByType<BagCapacityIndicatorView>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            BagCapacityIndicatorView indicator = null;
            for (int index = 0; index < indicators.Length; index++)
            {
                if (indicators[index] != null && indicators[index].gameObject.activeInHierarchy)
                {
                    indicator = indicators[index];
                    break;
                }
            }

            if (indicator == null)
            {
                error = "The local BagCapacityIndicatorView was not found or active.";
                return false;
            }

            observed.HudFillAmount = indicator.CurrentFillAmount;
            observed.HudIsWarning = indicator.IsWarning;
            Image[] images = indicator.GetComponentsInChildren<Image>(true);
            for (int index = 0; index < images.Length; index++)
            {
                if (images[index] != null && images[index].type == Image.Type.Filled)
                {
                    observed.HudColor = images[index].color;
                    break;
                }
            }

            observed.HudHasNumericText = ContainsNumericText(indicator.GetComponentsInChildren<TMP_Text>(true));
            InGameHUDView hudView = indicator.GetComponentInParent<InGameHUDView>();
            if (hudView != null && s_legacyBagWeightTextField != null)
            {
                TMP_Text legacyText = s_legacyBagWeightTextField.GetValue(hudView) as TMP_Text;
                observed.HudHasNumericText |= ContainsNumericText(legacyText != null ? new[] { legacyText } : Array.Empty<TMP_Text>());
            }

            return true;
        }

        private static bool ContainsNumericText(TMP_Text[] texts)
        {
            for (int index = 0; index < texts.Length; index++)
            {
                string value = texts[index] != null ? texts[index].text : string.Empty;
                for (int characterIndex = 0; characterIndex < value.Length; characterIndex++)
                {
                    if (char.IsDigit(value[characterIndex]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void AppendObservationError(
            MultiplayerInteractionObservationDTO observed,
            string error)
        {
            if (string.IsNullOrEmpty(error))
            {
                return;
            }

            observed.Error = string.IsNullOrEmpty(observed.Error)
                ? error
                : $"{observed.Error} {error}";
        }

        private bool IsLocalActor(string actorRole)
        {
            return Enum.TryParse(actorRole, true, out MultiplayerInteractionActor actor)
                && IsLocalActor(actor);
        }

        private bool IsLocalActor(MultiplayerInteractionActor actor)
        {
            return string.Equals(actor.ToString(), m_scenario.Role.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        private static int GetActorIndex(MultiplayerInteractionActor actor)
        {
            return actor == MultiplayerInteractionActor.Host ? 0 : 1;
        }

        private static MultiplayerInteractionActor ParseActor(string actorRole)
        {
            if (!Enum.TryParse(actorRole, true, out MultiplayerInteractionActor actor))
            {
                throw new InvalidOperationException($"Unsupported multiplayer interaction actor '{actorRole}'.");
            }

            return actor;
        }

        private static void ApplyPhaseContract(
            MultiplayerInteractionObservationDTO expected,
            MultiplayerInteractionPhase phase)
        {
            expected.Step = phase.Step;
            expected.ActorRole = phase.Actor.ToString();
            expected.InputAction = phase.Action == MultiplayerInteractionAction.Observe
                ? string.Empty
                : phase.Action.ToString();
        }

        private NetworkManager FindNetworkManager()
        {
            NetworkManager[] managers = UnityEngine.Object.FindObjectsByType<NetworkManager>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int index = 0; index < managers.Length; index++)
            {
                if (managers[index] != null && managers[index].Runner == m_runner)
                {
                    return managers[index];
                }
            }

            return null;
        }

        private T FindRunnerObject<T>() where T : NetworkBehaviour
        {
            T[] objects = FindRunnerObjects<T>();
            return objects.Length > 0 ? objects[0] : null;
        }

        private PlayerInteractionController GetInteractionController(PlayerRef player)
        {
            NetworkObject playerObject = m_runner.GetPlayerObject(player);
            PlayerInteractionController interaction = playerObject != null
                ? playerObject.GetComponentInChildren<PlayerInteractionController>(true)
                : null;
            if (interaction == null)
            {
                throw new InvalidOperationException($"PlayerInteractionController was not found for {player}.");
            }

            return interaction;
        }

        private Transform GetHoldPoint(PlayerRef player)
        {
            PlayerInteractionController interaction = GetInteractionController(player);
            Transform holdPoint = s_holdPointField?.GetValue(interaction) as Transform;
            if (holdPoint == null)
            {
                throw new MissingMemberException($"PlayerInteractionController hold point was not found for {player}.");
            }

            return holdPoint;
        }

        private int GetHeldObjectIdRaw(
            PlayerInteractionController interaction,
            MultiplayerInteractionObservationDTO observed = null)
        {
            if (interaction == null)
            {
                if (observed != null)
                {
                    AppendObservationError(observed, "[HeldObjectIdDiagnostic: PlayerInteractionController is null]");
                }
                return 0;
            }

            if (s_heldObjectIdProperty == null)
            {
                string nullPropError = "[HeldObjectIdDiagnostic: reflection property 'm_heldObjectId' is null]";
                Debug.LogError($"[MultiplayerInteractionTestCoordinator] {nullPropError}");
                if (observed != null)
                {
                    AppendObservationError(observed, nullPropError);
                }
                return 0;
            }

            NetworkId heldObjectId = (NetworkId)s_heldObjectIdProperty.GetValue(interaction);
            int rawId = MultiplayerInteractionVerifier.GetRawNetworkObjectId(heldObjectId);
            if (rawId == 0)
            {
                string defaultValDiagnostic = $"[HeldObjectIdDiagnostic: property value is default(0). Raw={heldObjectId.Raw}, IsValid={heldObjectId.IsValid}]";
                Debug.Log($"[MultiplayerInteractionTestCoordinator] {defaultValDiagnostic}");
                if (observed != null && observed.HeldObjectId != 0)
                {
                    AppendObservationError(observed, defaultValDiagnostic);
                }
            }

            return rawId;
        }

        private async UniTask<MultiplayerInteractionObservationDTO> WaitForObservationFileAsync(
            string path,
            CancellationToken cancellationToken)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_FileTimeoutSeconds;
            string lastError = string.Empty;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (MultiplayerInteractionObservationDTO.TryRead(path, out MultiplayerInteractionObservationDTO observation, out lastError))
                {
                    return observation;
                }

                await UniTask.Delay(k_PollMilliseconds, cancellationToken: cancellationToken);
            }

            throw new TimeoutException($"Timed out waiting for interaction file '{path}'. {lastError}");
        }

        private void CollectPlayers()
        {
            for (var iterator = m_runner.ActivePlayers.GetEnumerator(); iterator.MoveNext();)
            {
                m_players.Add(iterator.Current);
            }

            m_players.Sort((left, right) => left.RawEncoded.CompareTo(right.RawEncoded));
            if (m_players.Count != 2)
            {
                throw new InvalidOperationException($"Interaction test requires exactly two players, observed {m_players.Count}.");
            }
        }

        private T[] FindRunnerObjects<T>() where T : NetworkBehaviour
        {
            T[] candidates = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var result = new List<T>(candidates.Length);
            for (int index = 0; index < candidates.Length; index++)
            {
                if (candidates[index] != null && candidates[index].Runner == m_runner)
                {
                    result.Add(candidates[index]);
                }
            }

            return result.ToArray();
        }

        private NetworkObject FindNetworkObject(int rawNetworkId)
        {
            NetworkObject[] objects = UnityEngine.Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            uint expectedRaw = unchecked((uint)rawNetworkId);
            for (int index = 0; index < objects.Length; index++)
            {
                if (objects[index] != null
                    && objects[index].Runner == m_runner
                    && objects[index].Id.Raw == expectedRaw)
                {
                    return objects[index];
                }
            }

            return null;
        }

        private PlayerInventory GetInventory(PlayerRef player)
        {
            NetworkObject playerObject = m_runner.GetPlayerObject(player);
            PlayerInventory inventory = playerObject != null
                ? playerObject.GetComponentInChildren<PlayerInventory>(true)
                : null;
            if (inventory == null)
            {
                throw new InvalidOperationException($"PlayerInventory was not found for {player}.");
            }

            return inventory;
        }

        private static int CountItem(PlayerInventory inventory, int itemId)
        {
            int count = 0;
            for (int index = 0; index < inventory.Items.Length; index++)
            {
                InventoryItem item = inventory.Items[index];
                if (item.ItemID == itemId)
                {
                    count += item.Amount;
                }
            }

            return count;
        }

        private NetworkObject SpawnPickupForActor(
            ItemData itemData,
            int actorIndex,
            out float inputYaw)
        {
            NetworkObject playerObject = m_runner.GetPlayerObject(m_players[actorIndex]);
            if (playerObject == null)
            {
                throw new InvalidOperationException($"Player object {actorIndex} is unavailable for bag pickup setup.");
            }

            Vector3 interactionOrigin = (m_players[actorIndex] == m_runner.LocalPlayer && Camera.main != null)
                ? Camera.main.transform.position
                : playerObject.transform.position + Vector3.up * 1.6f;
            const float spawnDistance = 1.0f;
            Vector3[] candidateDirections =
            {
                Vector3.right,
                Vector3.back,
                Vector3.left,
                Vector3.forward
            };
            var blockedDirections = new bool[candidateDirections.Length];
            var hitBuffer = new RaycastHit[16];
            int pathMask = LayerMask.GetMask("Default", "Environment", "Map") | (1 << 6);
            PhysicsScene physicsScene = m_runner.GetPhysicsScene();
            for (int directionIndex = 0; directionIndex < candidateDirections.Length; directionIndex++)
            {
                int hitCount = physicsScene.SphereCast(
                    interactionOrigin,
                    0.2f,
                    candidateDirections[directionIndex],
                    hitBuffer,
                    spawnDistance,
                    pathMask,
                    QueryTriggerInteraction.Ignore);
                for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
                {
                    Collider collider = hitBuffer[hitIndex].collider;
                    if (collider != null
                        && collider.transform.root != playerObject.transform.root
                        && !IsPlayerCollider(collider))
                    {
                        blockedDirections[directionIndex] = true;
                        break;
                    }
                }
            }

            int clearDirectionIndex = MultiplayerInteractionVerifier.SelectFirstClearInteractionDirection(blockedDirections);
            if (clearDirectionIndex < 0)
            {
                throw new InvalidOperationException($"No clear interaction ray was found around player {actorIndex}.");
            }

            Vector3 direction = candidateDirections[clearDirectionIndex];
            Vector3 spawnPosition = interactionOrigin + direction * spawnDistance;
            inputYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            NetworkObject pickupObject = m_runner.Spawn(
                itemData.WorldPrefab,
                spawnPosition,
                Quaternion.identity,
                PlayerRef.None,
                (_, spawnedObject) =>
                {
                    ItemPickup pickup = spawnedObject.GetComponentInChildren<ItemPickup>(true);
                    if (pickup != null)
                    {
                        pickup.SetItemID(itemData.ID);
                    }
                });
            ItemPickup spawnedPickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            if (pickupObject == null || spawnedPickup == null)
            {
                throw new InvalidOperationException("Failed to spawn a production ItemPickup for the bag scenario.");
            }

            NetworkObject parentNetworkObject = spawnedPickup.GetComponentInParent<NetworkObject>();
            if (parentNetworkObject == null)
            {
                throw new InvalidOperationException(
                    $"[SpawnPickupForActor] Spawned ItemPickup does not have a parent NetworkObject. RootName={pickupObject.gameObject.name}, RootId={pickupObject.Id}");
            }

            if (pickupObject.Id != parentNetworkObject.Id)
            {
                throw new InvalidOperationException(
                    $"[SpawnPickupForActor] Returned pickupObject.Id ({pickupObject.Id}) does not match pickup.GetComponentInParent<NetworkObject>().Id ({parentNetworkObject.Id}). " +
                    $"RootName={pickupObject.gameObject.name}, ParentName={parentNetworkObject.gameObject.name}");
            }

            Debug.Log($"[MultiplayerInteractionTestCoordinator] SpawnPickupForActor verified: returned pickupObject.Id ({pickupObject.Id}) matches pickup parent NetworkObject ({parentNetworkObject.Id}).");

            SetBodyPose(pickupObject.gameObject, spawnPosition, Quaternion.identity, true);
            return pickupObject;
        }

        private void SpawnCooperativeCarryFixture()
        {
            ItemData carryItemData = FindCooperativeCarryItemData();
            NetworkObject carryObject = m_runner.Spawn(
                carryItemData.WorldPrefab,
                new Vector3(100.0f, 100.0f, 100.0f),
                Quaternion.identity,
                PlayerRef.None,
                (_, spawnedObject) =>
                {
                    ItemPickup pickup = spawnedObject.GetComponentInChildren<ItemPickup>(true);
                    pickup?.SetItemID(carryItemData.ID);
                    CooperativeCarryState carryState = spawnedObject.GetComponentInChildren<CooperativeCarryState>(true);
                    if (carryState != null)
                    {
                        carryState.RequiredCarrierCount = 2;
                    }
                });

            m_testCarryState = carryObject != null
                ? carryObject.GetComponentInChildren<CooperativeCarryState>(true)
                : null;
            if (m_testCarryState == null || m_testCarryState.RequiredCarrierCount != 2)
            {
                throw new InvalidOperationException("Failed to spawn the production cooperative-carry fixture with a two-player quorum.");
            }
        }

        private async UniTask PrepareNumericFireFixturesAsync(CancellationToken cancellationToken)
        {
            EmojiCardData emojiData = FindEmojiData();
            for (int actorIndex = 0; actorIndex < 2; actorIndex++)
            {
                Vector3 collisionTargetPosition = new Vector3(60.0f + actorIndex * 8.0f, 12.0f, 60.0f);
                GameObject collisionTarget = CreateEmojiCollisionTarget(collisionTargetPosition);
                const float projectileStartDistance = 2.5f;
                Vector3 forward = Vector3.forward;
                Vector3 projectileStart = collisionTargetPosition - forward * projectileStartDistance;
                EmojiProjectile projectile = null;
                try
                {
                    NetworkObject projectileObject = m_runner.Spawn(
                        emojiData.ProjectilePrefab,
                        projectileStart,
                        Quaternion.LookRotation(forward, Vector3.up),
                        m_players[actorIndex],
                        (_, spawnedObject) =>
                        {
                            projectile = spawnedObject.GetComponent<EmojiProjectile>();
                            projectile?.Initialize(emojiData.ID, forward, 0, 18.0f, 0.0f);
                        });
                    if (projectileObject == null || projectile == null)
                    {
                        throw new InvalidOperationException($"Failed to spawn numeric-fire fixture for actor {actorIndex}.");
                    }

                    await WaitForEmojiAttachmentAsync(projectile, cancellationToken);
                }
                finally
                {
                    UnityEngine.Object.Destroy(collisionTarget);
                }
            }
        }

        private void ApplyAuthoritativeCarryFixtureStep(string step)
        {
            if (m_testCarryState == null)
            {
                return;
            }

            if (step == "cooperative-carry-host-grab")
            {
                m_testCarryState.TryAddCarrier(m_players[0]);
            }
            else if (step == "cooperative-carry-client-grab")
            {
                m_testCarryState.TryAddCarrier(m_players[1]);
            }
            else if (step == "cooperative-carry-client-drop")
            {
                m_testCarryState.RemoveCarrier(m_players[1]);
            }
        }

        private void ApplyAuthoritativeBagPickupStep(MultiplayerInteractionObservationDTO expected)
        {
            if (expected == null
                || expected.ObjectKind != "BagItemPickup"
                || expected.State != "Held")
            {
                return;
            }

            NetworkObject targetObject = FindNetworkObject(expected.NetworkObjectId);
            PlayerRef actor = m_players[GetActorIndex(ParseActor(expected.ActorRole))];
            PlayerInteractionController interaction = GetInteractionController(actor);
            if (targetObject == null
                || interaction == null
                || !interaction.TryAcquireNetworkObjectForAutomation(targetObject))
            {
                throw new InvalidOperationException(
                    $"Failed to acquire bag pickup {expected.NetworkObjectId} for actor {expected.ActorRole} through the production grab state.");
            }
        }

        private void ApplyAuthoritativeBagStoreStep(MultiplayerInteractionObservationDTO expected)
        {
            if (expected == null
                || expected.ObjectKind != "BagItemPickup"
                || (expected.State != "Stored" && expected.State != "OverCapacityHeld"))
            {
                return;
            }

            PlayerRef actor = m_players[GetActorIndex(ParseActor(expected.ActorRole))];
            PlayerInteractionController interaction = GetInteractionController(actor);
            bool stored = interaction != null && interaction.TryStoreHeldItemInBagForAutomation();
            bool shouldStore = expected.State == "Stored";
            if (stored != shouldStore)
            {
                throw new InvalidOperationException(
                    $"Bag storage fixture result mismatch for {expected.ActorRole}. ExpectedStored={shouldStore}, ActualStored={stored}.");
            }
        }

        private static bool IsPlayerCollider(Collider collider)
        {
            return collider != null
                && collider.GetComponentInParent<NetworkCharacterBridge>() != null;
        }

        private MultiplayerInteractionObservationDTO CreateBagItemExpectation(
            PlayerInventory inventory,
            int pickupObjectId,
            int itemId,
            string state,
            float inputYaw,
            int usedBagCapacity,
            int stageCurrency,
            int heldObjectId)
        {
            float speedMultiplier = inventory.BagCapacityPolicy != null
                ? inventory.BagCapacityPolicy.CalculateSpeedMultiplier(usedBagCapacity, inventory.MaxBagCapacity)
                : Mathf.Lerp(1.0f, 0.6f, Mathf.Clamp01((float)usedBagCapacity / inventory.MaxBagCapacity));
            return new MultiplayerInteractionObservationDTO
            {
                NetworkObjectId = pickupObjectId,
                ObjectKind = "BagItemPickup",
                IsPresent = state != "Stored",
                State = state,
                ItemId = itemId,
                InputYaw = inputYaw,
                InputPitch = 0.0f,
                CheckInventory = true,
                UsedBagCapacity = usedBagCapacity,
                StageCurrency = stageCurrency,
                BagSpeedMultiplier = speedMultiplier,
                CheckHeldObject = true,
                HeldObjectId = heldObjectId,
                Error = string.Empty
            };
        }

        private MultiplayerInteractionObservationDTO CreateBagStateExpectation(
            PlayerInventory inventory,
            int usedBagCapacity,
            int stageCurrency,
            bool isWarning,
            Color hudColor)
        {
            float fillAmount = inventory.BagCapacityPolicy != null
                ? inventory.BagCapacityPolicy.CalculateUsageRatio(usedBagCapacity, inventory.MaxBagCapacity)
                : Mathf.Clamp01((float)usedBagCapacity / inventory.MaxBagCapacity);
            float speedMultiplier = inventory.BagCapacityPolicy != null
                ? inventory.BagCapacityPolicy.CalculateSpeedMultiplier(usedBagCapacity, inventory.MaxBagCapacity)
                : Mathf.Lerp(1.0f, 0.6f, fillAmount);
            return new MultiplayerInteractionObservationDTO
            {
                ObjectKind = "BagState",
                State = isWarning ? "Warning" : "Normal",
                CheckInventory = true,
                UsedBagCapacity = usedBagCapacity,
                StageCurrency = stageCurrency,
                BagSpeedMultiplier = speedMultiplier,
                CheckHeldObject = true,
                HeldObjectId = 0,
                CheckHud = true,
                HudFillAmount = fillAmount,
                HudIsWarning = isWarning,
                HudHasNumericText = false,
                HudColor = hudColor,
                Error = string.Empty
            };
        }

        private static ItemData FindPickupItemData()
        {
            ItemData[] items = Resources.FindObjectsOfTypeAll<ItemData>();
            for (int index = 0; index < items.Length; index++)
            {
                GameObject prefab = items[index] != null ? items[index].WorldPrefab : null;
                if (items[index] != null
                    && items[index].ID != 0
                    && items[index].CanStoreInBag
                    && !(items[index] is EmojiCardData)
                    && prefab != null
                    && prefab.GetComponent<NetworkObject>() != null
                    && prefab.GetComponentInChildren<ItemPickup>(true) != null)
                {
                    return items[index];
                }
            }

            throw new InvalidOperationException("No networked ItemPickup production prefab is loaded.");
        }

        private static ItemData FindCooperativeCarryItemData()
        {
            ItemData[] items = Resources.FindObjectsOfTypeAll<ItemData>();
            for (int index = 0; index < items.Length; index++)
            {
                GameObject prefab = items[index] != null ? items[index].WorldPrefab : null;
                if (items[index] != null
                    && items[index].ID != 0
                    && prefab != null
                    && prefab.GetComponent<NetworkObject>() != null
                    && prefab.GetComponentInChildren<CooperativeCarryState>(true) != null)
                {
                    return items[index];
                }
            }

            throw new InvalidOperationException("No networked cooperative-carry production prefab is loaded.");
        }

        private static EmojiCardData FindEmojiData()
        {
            EmojiCardData[] cards = Resources.FindObjectsOfTypeAll<EmojiCardData>();
            for (int index = 0; index < cards.Length; index++)
            {
                if (cards[index] != null
                    && cards[index].ID != 0
                    && cards[index].ProjectilePrefab != null
                    && cards[index].ProjectilePrefab.GetComponent<NetworkObject>() != null
                    && cards[index].ProjectilePrefab.GetComponent<EmojiProjectile>() != null)
                {
                    return cards[index];
                }
            }

            throw new InvalidOperationException("No networked EmojiProjectile production prefab is loaded.");
        }

        private GameObject CreateEmojiCollisionTarget(Vector3 position)
        {
            var target = new GameObject("AutomationEmojiCollisionTarget");
            Scene runnerScene = m_runner.gameObject.scene;
            if (runnerScene.IsValid() && runnerScene.isLoaded && target.scene != runnerScene)
            {
                SceneManager.MoveGameObjectToScene(target, runnerScene);
            }

            int defaultLayer = LayerMask.NameToLayer("Default");
            target.layer = defaultLayer >= 0 ? defaultLayer : 0;
            target.transform.SetPositionAndRotation(position, Quaternion.identity);
            BoxCollider collider = target.AddComponent<BoxCollider>();
            collider.size = new Vector3(4.0f, 4.0f, 0.5f);
            Physics.SyncTransforms();
            return target;
        }

        private static async UniTask WaitForEmojiAttachmentAsync(
            EmojiProjectile projectile,
            CancellationToken cancellationToken)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_EmojiCollisionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (projectile == null)
                {
                    throw new InvalidOperationException("EmojiProjectile was despawned before collision attachment.");
                }

                if (projectile.IsTargetLocalSnapped)
                {
                    return;
                }

                await UniTask.Delay(20, cancellationToken: cancellationToken);
            }

            throw new TimeoutException("EmojiProjectile did not attach through the production collision path before timeout.");
        }

        private static void SetBodyPose(GameObject target, Vector3 position, Quaternion rotation, bool freeze)
        {
            Rigidbody body = target.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = freeze;
                NetworkRigidbody3D networkBody = target.GetComponent<NetworkRigidbody3D>();
                if (networkBody != null)
                {
                    networkBody.Teleport(position, rotation);
                }
                else
                {
                    body.position = position;
                    body.rotation = rotation;
                }
            }
            else
            {
                target.transform.SetPositionAndRotation(position, rotation);
            }
        }

        private static MultiplayerInteractionObservationDTO CreatePoseExpectation(
            NetworkObject networkObject,
            string objectKind,
            Vector3 position,
            Quaternion rotation,
            string state)
        {
            bool isEmojiProjectile = objectKind == "EmojiProjectile";
            return new MultiplayerInteractionObservationDTO
            {
                NetworkObjectId = unchecked((int)networkObject.Id.Raw),
                ObjectKind = objectKind,
                IsPresent = true,
                Position = position,
                Rotation = rotation,
                CheckPose = true,
                CheckEmojiPresentation = isEmojiProjectile,
                EmojiRecoverable = isEmojiProjectile,
                EmojiInteractionLayer = isEmojiProjectile,
                EmojiColliderEnabled = isEmojiProjectile,
                EmojiColliderIsTrigger = isEmojiProjectile,
                EmojiFlyingGraphicActive = false,
                EmojiDecalGraphicActive = isEmojiProjectile,
                State = state,
                Error = string.Empty
            };
        }

        private void RecordFailure(MultiplayerInteractionObservationDTO expected, string error)
        {
            m_summary.FailureStep = expected.Step;
            m_summary.FailureObject = $"{expected.ObjectKind}:{unchecked((uint)expected.NetworkObjectId)}";
            m_summary.Error = error;
            ExtractPoseErrors(error, out float positionError, out float rotationError);
            m_summary.PositionError = positionError;
            m_summary.RotationError = rotationError;
        }

        private static void ExtractPoseErrors(string error, out float positionError, out float rotationError)
        {
            positionError = 0.0f;
            rotationError = 0.0f;
            if (string.IsNullOrEmpty(error))
            {
                return;
            }

            TryExtractFloat(error, "PositionError=", out positionError);
            TryExtractFloat(error, "RotationError=", out rotationError);
        }

        private static void TryExtractFloat(string text, string prefix, out float value)
        {
            value = 0.0f;
            int start = text.IndexOf(prefix, StringComparison.Ordinal);
            if (start < 0)
            {
                return;
            }

            start += prefix.Length;
            int end = text.IndexOf(',', start);
            string number = end >= 0 ? text.Substring(start, end - start) : text.Substring(start);
            float.TryParse(number, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        private string GetPath(string category, int phase)
        {
            return Path.Combine(m_runDirectory, $"interaction-{phase:00}-{category}.json");
        }
    }
}
