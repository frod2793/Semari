using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using Fusion;
using Fusion.Addons.Physics;
using GW_Devpirot.Items;
using GW_Devpirot.Player;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Props;
using UnityEngine;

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
        private const int k_PollMilliseconds = 50;

        private static readonly PropertyInfo s_isEmojiStuckProperty = typeof(EmojiProjectile).GetProperty(
            "IsStuck",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo s_setEmojiStuckStateMethod = typeof(EmojiProjectile).GetMethod(
            "SetStuckState",
            BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly NetworkRunner m_runner;
        private readonly MultiplayerTestScenarioDTO m_scenario;
        private readonly string m_runDirectory;
        private readonly MultiplayerInteractionTestSummary m_summary = new MultiplayerInteractionTestSummary();
        private readonly List<PlayerRef> m_players = new List<PlayerRef>(2);

        public MultiplayerInteractionTestCoordinator(
            NetworkRunner runner,
            MultiplayerTestScenarioDTO scenario)
        {
            m_runner = runner ?? throw new ArgumentNullException(nameof(runner));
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
                    && m_summary.ChecksTotal == 8;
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

            return m_summary;
        }

        private async UniTask RunHostAsync(CancellationToken cancellationToken)
        {
            InteractableProp[] props = FindRunnerObjects<InteractableProp>();
            var grabbableProps = new List<InteractableProp>(2);
            for (int index = 0; index < props.Length && grabbableProps.Count < 2; index++)
            {
                if (props[index] != null && props[index].Object != null && props[index].Object.IsValid && props[index].CanPick)
                {
                    grabbableProps.Add(props[index]);
                }
            }

            if (grabbableProps.Count == 0)
            {
                throw new InvalidOperationException("A spawned grabbable InteractableProp object is required.");
            }

            int phase = 0;
            for (int actorIndex = 0; actorIndex < 2; actorIndex++)
            {
                InteractableProp prop = grabbableProps[actorIndex % grabbableProps.Count];
                string actorRole = actorIndex == 0 ? "Host" : "Client";
                Vector3 heldPosition = new Vector3(20.0f + actorIndex * 3.0f, 4.0f, 20.0f);
                Quaternion heldRotation = Quaternion.Euler(0.0f, 35.0f + actorIndex * 40.0f, 0.0f);
                prop.OnPickedUp(null);
                SetBodyPose(prop.gameObject, heldPosition, heldRotation, true);
                await ExecuteHostPhaseAsync(
                    phase++,
                    CreatePoseExpectation($"prop-{actorRole.ToLowerInvariant()}-held", actorRole, prop.Object, "InteractableProp", heldPosition, heldRotation, "Held"),
                    cancellationToken);

                Vector3 droppedPosition = heldPosition + new Vector3(0.5f, 0.25f, -0.5f);
                Quaternion droppedRotation = Quaternion.Euler(10.0f, 80.0f + actorIndex * 35.0f, 5.0f);
                prop.OnDropped(Vector3.zero);
                SetBodyPose(prop.gameObject, droppedPosition, droppedRotation, true);
                await ExecuteHostPhaseAsync(
                    phase++,
                    CreatePoseExpectation($"prop-{actorRole.ToLowerInvariant()}-dropped", actorRole, prop.Object, "InteractableProp", droppedPosition, droppedRotation, "Dropped"),
                    cancellationToken);
            }

            ItemData pickupData = FindPickupItemData();
            for (int actorIndex = 0; actorIndex < 2; actorIndex++)
            {
                string actorRole = actorIndex == 0 ? "Host" : "Client";
                PlayerInventory inventory = GetInventory(m_players[actorIndex]);
                int expectedCount = CountItem(inventory, pickupData.ID) + 1;
                NetworkObject pickupObject = null;
                pickupObject = m_runner.Spawn(
                    pickupData.WorldPrefab,
                    new Vector3(28.0f + actorIndex * 2.0f, 4.0f, 20.0f),
                    Quaternion.identity,
                    PlayerRef.None,
                    (_, spawnedObject) =>
                    {
                        ItemPickup pickup = spawnedObject.GetComponentInChildren<ItemPickup>(true);
                        if (pickup != null)
                        {
                            pickup.SetItemID(pickupData.ID);
                        }
                    });
                if (pickupObject == null)
                {
                    throw new InvalidOperationException("Failed to spawn ItemPickup test object.");
                }

                uint pickupId = pickupObject.Id.Raw;
                ItemPickup itemPickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
                if (itemPickup == null)
                {
                    throw new InvalidOperationException("Spawned pickup prefab does not contain ItemPickup.");
                }

                itemPickup.RPC_Collect(m_players[actorIndex]);
                var expected = new MultiplayerInteractionObservationDTO
                {
                    Step = $"pickup-{actorRole.ToLowerInvariant()}-collected",
                    ActorRole = actorRole,
                    NetworkObjectId = unchecked((int)pickupId),
                    ObjectKind = "ItemPickup",
                    IsPresent = false,
                    State = "Collected",
                    ItemId = pickupData.ID,
                    ItemCount = expectedCount,
                    Error = string.Empty
                };
                await ExecuteHostPhaseAsync(phase++, expected, cancellationToken);
            }

            EmojiCardData emojiData = FindEmojiData();
            for (int actorIndex = 0; actorIndex < 2; actorIndex++)
            {
                string actorRole = actorIndex == 0 ? "Host" : "Client";
                Vector3 attachedPosition = new Vector3(34.0f + actorIndex * 2.0f, 3.0f, 20.0f);
                Quaternion attachedRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                EmojiProjectile projectile = null;
                NetworkObject projectileObject = m_runner.Spawn(
                    emojiData.ProjectilePrefab,
                    attachedPosition,
                    attachedRotation,
                    m_players[actorIndex],
                    (_, spawnedObject) =>
                    {
                        projectile = spawnedObject.GetComponent<EmojiProjectile>();
                        projectile?.Initialize(emojiData.ID, Vector3.forward, 0, 0.0f, 0.0f);
                    });
                if (projectileObject == null || projectile == null)
                {
                    throw new InvalidOperationException("Failed to spawn EmojiProjectile test object.");
                }

                ApplyAttachedEmojiPose(projectile, attachedPosition, attachedRotation);
                await ExecuteHostPhaseAsync(
                    phase++,
                    CreatePoseExpectation($"emoji-{actorRole.ToLowerInvariant()}-attached", actorRole, projectileObject, "EmojiProjectile", attachedPosition, attachedRotation, "Attached"),
                    cancellationToken);
            }
        }

        private async UniTask RunClientAsync(CancellationToken cancellationToken)
        {
            for (int phase = 0; phase < 8; phase++)
            {
                MultiplayerInteractionObservationDTO expected = await WaitForObservationFileAsync(
                    GetPath("command", phase),
                    cancellationToken);
                MultiplayerInteractionObservationDTO observed = await ObserveExpectedAsync(expected, cancellationToken);
                observed.WriteAtomic(GetPath("client-observation", phase));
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
            expected.WriteAtomic(GetPath("command", phase));
            MultiplayerInteractionObservationDTO hostObservation = await ObserveExpectedAsync(expected, cancellationToken);
            hostObservation.WriteAtomic(GetPath("host-observation", phase));
            MultiplayerInteractionObservationDTO clientObservation = await WaitForObservationFileAsync(
                GetPath("client-observation", phase),
                cancellationToken);

            m_summary.ChecksTotal++;
            string phaseError = !string.IsNullOrEmpty(hostObservation.Error)
                ? $"Host observation failed: {hostObservation.Error}"
                : clientObservation.Error;
            var verdict = new MultiplayerInteractionObservationDTO
            {
                Step = expected.Step,
                ActorRole = expected.ActorRole,
                NetworkObjectId = expected.NetworkObjectId,
                ObjectKind = expected.ObjectKind,
                State = expected.State,
                Error = phaseError ?? string.Empty
            };
            verdict.WriteAtomic(GetPath("verdict", phase));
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
                Error = string.Empty
            };

            NetworkObject networkObject = FindNetworkObject(expected.NetworkObjectId);
            observed.IsPresent = networkObject != null;
            if (expected.ObjectKind == "ItemPickup")
            {
                PlayerRef targetPlayer = expected.ActorRole == "Host" ? m_players[0] : m_players[1];
                int itemCount = CountItem(GetInventory(targetPlayer), expected.ItemId);
                observed.ItemCount = itemCount;
                if (networkObject != null || itemCount < expected.ItemCount)
                {
                    observed.Error = $"Pickup replication mismatch. Present={networkObject != null}, Item={expected.ItemId}, ExpectedCount={expected.ItemCount}, ActualCount={itemCount}.";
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
            if (expected.ObjectKind == "InteractableProp")
            {
                InteractableProp prop = networkObject.GetComponent<InteractableProp>();
                bool expectedPicked = expected.State == "Held";
                stateMatches = prop != null && (bool)prop.IsPicked == expectedPicked;
            }
            else if (expected.ObjectKind == "EmojiProjectile")
            {
                EmojiProjectile projectile = networkObject.GetComponent<EmojiProjectile>();
                stateMatches = projectile != null && IsEmojiStuck(projectile);
            }

            if (!poseMatches || !stateMatches)
            {
                observed.Error = $"{expected.ObjectKind} synchronization mismatch. State={stateMatches}, PositionError={positionError:0.000}, RotationError={rotationError:0.000}, ExpectedPosition={expected.Position}, ActualPosition={observed.Position}.";
            }

            return observed;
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

        private static ItemData FindPickupItemData()
        {
            ItemData[] items = Resources.FindObjectsOfTypeAll<ItemData>();
            for (int index = 0; index < items.Length; index++)
            {
                GameObject prefab = items[index] != null ? items[index].WorldPrefab : null;
                if (items[index] != null
                    && items[index].ID != 0
                    && prefab != null
                    && prefab.GetComponent<NetworkObject>() != null
                    && prefab.GetComponentInChildren<ItemPickup>(true) != null)
                {
                    return items[index];
                }
            }

            throw new InvalidOperationException("No networked ItemPickup production prefab is loaded.");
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

        private static void ApplyAttachedEmojiPose(
            EmojiProjectile projectile,
            Vector3 position,
            Quaternion rotation)
        {
            if (s_isEmojiStuckProperty == null || s_setEmojiStuckStateMethod == null)
            {
                throw new MissingMemberException("EmojiProjectile attachment state members were not found.");
            }

            projectile.transform.SetParent(null, true);
            projectile.transform.SetPositionAndRotation(position, rotation);
            projectile.StuckNormal = Vector3.forward;
            projectile.TargetLocalPos = position;
            projectile.TargetLocalRot = rotation;
            projectile.IsTargetLocalSnapped = true;
            s_isEmojiStuckProperty.SetValue(projectile, (NetworkBool)true);
            s_setEmojiStuckStateMethod.Invoke(projectile, new object[] { true });
        }

        private static bool IsEmojiStuck(EmojiProjectile projectile)
        {
            if (s_isEmojiStuckProperty == null)
            {
                return false;
            }

            object value = s_isEmojiStuckProperty.GetValue(projectile);
            return value is NetworkBool networkBool && networkBool;
        }

        private static MultiplayerInteractionObservationDTO CreatePoseExpectation(
            string step,
            string actorRole,
            NetworkObject networkObject,
            string objectKind,
            Vector3 position,
            Quaternion rotation,
            string state)
        {
            return new MultiplayerInteractionObservationDTO
            {
                Step = step,
                ActorRole = actorRole,
                NetworkObjectId = unchecked((int)networkObject.Id.Raw),
                ObjectKind = objectKind,
                IsPresent = true,
                Position = position,
                Rotation = rotation,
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
