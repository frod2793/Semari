using System;
using System.IO;
using System.Reflection;
using System.Text;
using GW_Devpirot.Automation.Multiplayer;
using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerRef = Fusion.PlayerRef;

namespace GW_Devpirot.Tests
{
    [TestFixture]
    public sealed class MultiplayerInteractionObservationTests
    {
        private string m_testDirectory;

        [SetUp]
        public void SetUp()
        {
            m_testDirectory = Path.Combine(
                Application.temporaryCachePath,
                $"GW_MultiplayerInteractionObservation_{Guid.NewGuid():N}");
            Directory.CreateDirectory(m_testDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_testDirectory))
            {
                Directory.Delete(m_testDirectory, true);
            }
        }

        [Test]
        public void FullComplianceObservation_RequiresEveryCheckpoint()
        {
            var observation = new MultiplayerInteractionObservationDTO();
            Assert.That(observation.IsRenewedRulesCompliant, Is.False);

            observation.IsExitSpawnPointChecked = true;
            observation.IsNumericKeyImmediateFireChecked = true;
            observation.IsBothMinimapMarkersChecked = true;
            observation.IsCooperativeCarryQuorumChecked = true;
            observation.IsCooperativeCarryLossChecked = true;
            observation.IsStorageCurrencyAndWeightChecked = true;
            Assert.That(observation.IsRenewedRulesCompliant, Is.True);
        }

        [Test]
        public void PhaseCompliance_RequiresOnlyTheCheckpointOwnedByThatStep()
        {
            var observation = new MultiplayerInteractionObservationDTO
            {
                IsExitSpawnPointChecked = true
            };

            Assert.That(
                observation.IsRenewedRulesPhaseCompliant("exit-dedicated-spawn-check"),
                Is.True);
            Assert.That(
                observation.IsRenewedRulesPhaseCompliant("numeric-key-fire-host"),
                Is.False);
            Assert.That(
                observation.IsRenewedRulesPhaseCompliant("bag-host-picked-with-e"),
                Is.True);
        }

        [TestCase("numeric-key-fire-client", nameof(MultiplayerInteractionObservationDTO.IsNumericKeyImmediateFireChecked))]
        [TestCase("numeric-key-fire-and-marker-check", nameof(MultiplayerInteractionObservationDTO.IsBothMinimapMarkersChecked))]
        [TestCase("cooperative-carry-quorum-check", nameof(MultiplayerInteractionObservationDTO.IsCooperativeCarryQuorumChecked))]
        [TestCase("cooperative-carry-loss-check", nameof(MultiplayerInteractionObservationDTO.IsCooperativeCarryLossChecked))]
        [TestCase("bag-host-stored-with-b", nameof(MultiplayerInteractionObservationDTO.IsStorageCurrencyAndWeightChecked))]
        public void PhaseCompliance_RejectsMissingOwnedCheckpoint(string step, string checkpoint)
        {
            var observation = new MultiplayerInteractionObservationDTO();

            Assert.That(observation.IsRenewedRulesPhaseCompliant(step), Is.False, checkpoint);
        }

        [Test]
        public void IsPoseWithinTolerance_AtAcceptedBoundary_ReturnsTrue()
        {
            bool result = MultiplayerInteractionVerifier.IsPoseWithinTolerance(
                Vector3.zero,
                Quaternion.identity,
                new Vector3(0.1f, 0.0f, 0.0f),
                Quaternion.Euler(0.0f, 2.0f, 0.0f),
                out float positionError,
                out float rotationError);

            Assert.IsTrue(result);
            Assert.AreEqual(0.1f, positionError, 0.0001f);
            Assert.AreEqual(2.0f, rotationError, 0.001f);
        }

        [Test]
        public void IsPoseWithinTolerance_OutsidePositionTolerance_ReturnsFalse()
        {
            bool result = MultiplayerInteractionVerifier.IsPoseWithinTolerance(
                Vector3.zero,
                Quaternion.identity,
                new Vector3(0.1001f, 0.0f, 0.0f),
                Quaternion.identity,
                out _,
                out _);

            Assert.IsFalse(result);
        }

        [Test]
        public void IsPoseWithinTolerance_OutsideRotationTolerance_ReturnsFalse()
        {
            bool result = MultiplayerInteractionVerifier.IsPoseWithinTolerance(
                Vector3.zero,
                Quaternion.identity,
                Vector3.zero,
                Quaternion.Euler(0.0f, 2.01f, 0.0f),
                out _,
                out _);

            Assert.IsFalse(result);
        }

        [Test]
        public void Write_ThenTryRead_RoundTripsObservationWithCurrentProtocolVersion()
        {
            string path = Path.Combine(m_testDirectory, "host-prop-held.json");
            var source = new MultiplayerInteractionObservationDTO
            {
                Step = "prop-held",
                ActorRole = "Host",
                NetworkObjectId = 17,
                ObjectKind = "InteractableProp",
                IsPresent = true,
                Position = new Vector3(1.0f, 2.0f, 3.0f),
                Rotation = Quaternion.Euler(10.0f, 20.0f, 30.0f),
                CheckPose = true,
                CheckActorHoldPoint = true,
                CheckEmojiPresentation = true,
                EmojiRecoverable = true,
                EmojiInteractionLayer = true,
                EmojiColliderEnabled = true,
                EmojiColliderIsTrigger = true,
                EmojiFlyingGraphicActive = false,
                EmojiDecalGraphicActive = true,
                State = "Held",
                ItemId = 42,
                ItemCount = 3,
                InputAction = "StoreInBag",
                InputYaw = 135.0f,
                InputPitch = -5.0f,
                CheckInventory = true,
                UsedBagCapacity = 250,
                StageCurrency = 600,
                BagSpeedMultiplier = 0.9f,
                CheckHeldObject = true,
                HeldObjectId = 17,
                CheckHud = true,
                HudFillAmount = 0.8f,
                HudIsWarning = true,
                HudHasNumericText = false,
                Error = string.Empty
            };

            source.Write(path);
            byte[] writtenBytes = File.ReadAllBytes(path);
            bool read = MultiplayerInteractionObservationDTO.TryRead(
                path,
                out MultiplayerInteractionObservationDTO observed,
                out string error);

            Assert.IsTrue(read, error);
            Assert.AreEqual(1, MultiplayerAutomationProtocol.CurrentVersion);
            Assert.AreEqual(MultiplayerAutomationProtocol.CurrentVersion, observed.ProtocolVersion);
            Assert.IsFalse(
                writtenBytes.Length >= 3 &&
                writtenBytes[0] == 0xEF &&
                writtenBytes[1] == 0xBB &&
                writtenBytes[2] == 0xBF,
                "Observation JSON must be UTF-8 without a BOM.");
            Assert.AreEqual(source.Step, observed.Step);
            Assert.AreEqual(source.ActorRole, observed.ActorRole);
            Assert.AreEqual(source.NetworkObjectId, observed.NetworkObjectId);
            Assert.AreEqual(source.ObjectKind, observed.ObjectKind);
            Assert.AreEqual(source.IsPresent, observed.IsPresent);
            Assert.AreEqual(source.Position, observed.Position);
            Assert.LessOrEqual(Quaternion.Angle(source.Rotation, observed.Rotation), 0.001f);
            Assert.AreEqual(source.CheckPose, observed.CheckPose);
            Assert.AreEqual(source.CheckActorHoldPoint, observed.CheckActorHoldPoint);
            Assert.AreEqual(source.CheckEmojiPresentation, observed.CheckEmojiPresentation);
            Assert.AreEqual(source.EmojiRecoverable, observed.EmojiRecoverable);
            Assert.AreEqual(source.EmojiInteractionLayer, observed.EmojiInteractionLayer);
            Assert.AreEqual(source.EmojiColliderEnabled, observed.EmojiColliderEnabled);
            Assert.AreEqual(source.EmojiColliderIsTrigger, observed.EmojiColliderIsTrigger);
            Assert.AreEqual(source.EmojiFlyingGraphicActive, observed.EmojiFlyingGraphicActive);
            Assert.AreEqual(source.EmojiDecalGraphicActive, observed.EmojiDecalGraphicActive);
            Assert.AreEqual(source.State, observed.State);
            Assert.AreEqual(source.ItemId, observed.ItemId);
            Assert.AreEqual(source.ItemCount, observed.ItemCount);
            Assert.AreEqual(source.InputAction, observed.InputAction);
            Assert.AreEqual(source.InputYaw, observed.InputYaw, 0.0001f);
            Assert.AreEqual(source.InputPitch, observed.InputPitch, 0.0001f);
            Assert.AreEqual(source.CheckInventory, observed.CheckInventory);
            Assert.AreEqual(source.UsedBagCapacity, observed.UsedBagCapacity);
            Assert.AreEqual(source.StageCurrency, observed.StageCurrency);
            Assert.AreEqual(source.BagSpeedMultiplier, observed.BagSpeedMultiplier, 0.0001f);
            Assert.AreEqual(source.CheckHeldObject, observed.CheckHeldObject);
            Assert.AreEqual(source.HeldObjectId, observed.HeldObjectId);
            Assert.AreEqual(source.CheckHud, observed.CheckHud);
            Assert.AreEqual(source.HudFillAmount, observed.HudFillAmount, 0.0001f);
            Assert.AreEqual(source.HudIsWarning, observed.HudIsWarning);
            Assert.AreEqual(source.HudHasNumericText, observed.HudHasNumericText);
            AssertNoPublicationArtifacts();
        }

        [Test]
        public void Write_ReplacingExistingObservation_LeavesNoTemporaryArtifacts()
        {
            string path = Path.Combine(m_testDirectory, "host-prop-held.json");
            new MultiplayerInteractionObservationDTO { Step = "first" }.Write(path);

            new MultiplayerInteractionObservationDTO { Step = "second" }.Write(path);

            bool read = MultiplayerInteractionObservationDTO.TryRead(
                path,
                out MultiplayerInteractionObservationDTO observed,
                out string error);
            Assert.IsTrue(read, error);
            Assert.AreEqual("second", observed.Step);
            AssertNoPublicationArtifacts();
        }

        [Test]
        public void TryRead_MissingOrUnsupportedProtocolVersion_RejectsBeforeStepValidation()
        {
            string missingVersionPath = Path.Combine(m_testDirectory, "missing-version.json");
            string unsupportedVersionPath = Path.Combine(m_testDirectory, "unsupported-version.json");
            File.WriteAllText(missingVersionPath, "{\"Step\":\"\"}");
            File.WriteAllText(unsupportedVersionPath, "{\"ProtocolVersion\":999,\"Step\":\"\"}");

            Assert.IsFalse(MultiplayerInteractionObservationDTO.TryRead(
                missingVersionPath,
                out _,
                out string missingError));
            StringAssert.Contains("ProtocolVersion", missingError);

            Assert.IsFalse(MultiplayerInteractionObservationDTO.TryRead(
                unsupportedVersionPath,
                out _,
                out string unsupportedError));
            StringAssert.Contains("ProtocolVersion", unsupportedError);
            StringAssert.Contains("unsupported", unsupportedError.ToLowerInvariant());
        }

        [Test]
        public void Write_WhenReplaceFails_PreservesOldContentsAndCleansTemporaryFile()
        {
            string path = Path.Combine(m_testDirectory, "host-prop-held.json");
            File.WriteAllText(path, "old completed contents");
            var fileSystem = new TestAtomicFileSystem
            {
                ReplaceException = new IOException("Injected replace failure")
            };

            IOException exception = Assert.Throws<IOException>(() =>
                MultiplayerAutomationJsonFile.Write(
                    path,
                    new MultiplayerInteractionObservationDTO { Step = "new" },
                    fileSystem));

            Assert.AreEqual("Injected replace failure", exception.Message);
            Assert.AreEqual("old completed contents", File.ReadAllText(path));
            AssertNoPublicationArtifacts();
        }

        [Test]
        public void Write_WhenReplaceIsUnsupported_PreservesOldDestinationAndCleansTemporaryFile()
        {
            string path = Path.Combine(m_testDirectory, "host-prop-held.json");
            new MultiplayerInteractionObservationDTO { Step = "old" }.Write(path);
            string oldContents = File.ReadAllText(path);
            var fileSystem = new TestAtomicFileSystem
            {
                ThrowPlatformNotSupportedOnReplace = true
            };

            PlatformNotSupportedException exception = Assert.Throws<PlatformNotSupportedException>(() =>
                MultiplayerAutomationJsonFile.Write(
                    path,
                    new MultiplayerInteractionObservationDTO { Step = "new" },
                    fileSystem));

            Assert.AreEqual("Injected unsupported replace", exception.Message);
            Assert.AreEqual(oldContents, File.ReadAllText(path));
            AssertNoPublicationArtifacts();
        }

        [Test]
        public void IsBagStateMatch_WithIdenticalReplicatedState_ReturnsTrue()
        {
            var expected = new MultiplayerInteractionObservationDTO
            {
                CheckInventory = true,
                UsedBagCapacity = 800,
                StageCurrency = 4000,
                BagSpeedMultiplier = 0.68f,
                CheckHeldObject = true,
                HeldObjectId = 91
            };
            var observed = new MultiplayerInteractionObservationDTO
            {
                UsedBagCapacity = 800,
                StageCurrency = 4000,
                BagSpeedMultiplier = 0.68f,
                HeldObjectId = 91
            };

            bool result = MultiplayerInteractionVerifier.IsBagStateMatch(expected, observed, out string error);

            Assert.IsTrue(result, error);
            Assert.IsEmpty(error);
        }

        [Test]
        public void IsBagStateMatch_WithStageCurrencyOrHeldMismatch_ReturnsFalseWithEvidence()
        {
            var expected = new MultiplayerInteractionObservationDTO
            {
                CheckInventory = true,
                UsedBagCapacity = 20,
                StageCurrency = 100,
                BagSpeedMultiplier = 0.992f,
                CheckHeldObject = true,
                HeldObjectId = 0
            };
            var observed = new MultiplayerInteractionObservationDTO
            {
                UsedBagCapacity = 20,
                StageCurrency = 200,
                BagSpeedMultiplier = 0.992f,
                HeldObjectId = 77
            };

            bool result = MultiplayerInteractionVerifier.IsBagStateMatch(expected, observed, out string error);

            Assert.IsFalse(result);
            StringAssert.Contains("StageCurrency", error);
            StringAssert.Contains("HeldObjectId", error);
        }

        [Test]
        public void IsHudStateMatch_AtWarningThreshold_RequiresFillWarningColorAndNoNumericText()
        {
            var expected = new MultiplayerInteractionObservationDTO
            {
                CheckHud = true,
                HudFillAmount = 0.8f,
                HudIsWarning = true,
                HudHasNumericText = false,
                HudColor = new Color32(0xEE, 0x48, 0x6A, 0xFF)
            };
            var observed = new MultiplayerInteractionObservationDTO
            {
                HudFillAmount = 0.8f,
                HudIsWarning = true,
                HudHasNumericText = false,
                HudColor = new Color32(0xEE, 0x48, 0x6A, 0xFF)
            };

            bool result = MultiplayerInteractionVerifier.IsHudStateMatch(expected, observed, out string error);

            Assert.IsTrue(result, error);
        }

        [Test]
        public void GetActorRole_ForUnorderedPlayerRefs_AssignsAscendingPlayerToHost()
        {
            PlayerRef higher = PlayerRef.FromIndex(4);
            PlayerRef lower = PlayerRef.FromIndex(1);

            Assert.AreEqual(
                MultiplayerTestRole.Host,
                MultiplayerInteractionVerifier.GetActorRole(higher, lower, lower));
            Assert.AreEqual(
                MultiplayerTestRole.Client,
                MultiplayerInteractionVerifier.GetActorRole(higher, lower, higher));
        }

        [Test]
        public void GetRawNetworkObjectId_UsesNetworkIdRawValueWithoutRunnerLookup()
        {
            var networkId = new Fusion.NetworkId { Raw = 1047 };

            Assert.AreEqual(1047, MultiplayerInteractionVerifier.GetRawNetworkObjectId(networkId));
            Assert.AreEqual(0, MultiplayerInteractionVerifier.GetRawNetworkObjectId(default));
        }

        [Test]
        public void ResolveBagSpeedMultiplier_WhenProxyPolicyIsNotInjected_UsesProductionLinearPolicy()
        {
            float speed = MultiplayerInteractionVerifier.ResolveBagSpeedMultiplier(null, 60, 1000);

            Assert.AreEqual(0.976f, speed, 0.0001f);
        }

        [Test]
        public void SelectFirstClearInteractionDirection_WhenForwardIsBlocked_UsesNextClearDirection()
        {
            Assert.AreEqual(
                2,
                MultiplayerInteractionVerifier.SelectFirstClearInteractionDirection(
                    new[] { true, true, false, true }));
            Assert.AreEqual(
                -1,
                MultiplayerInteractionVerifier.SelectFirstClearInteractionDirection(
                    new[] { true, true, true, true }));
        }

        [Test]
        public void ResolveFallbackInteractionOrigin_ForRemoteNestedController_UsesPlayerRoot()
        {
            var playerRoot = new GameObject("PlayerRoot");
            var interactionChild = new GameObject("Interaction");
            try
            {
                playerRoot.transform.position = new Vector3(18.0f, 0.5f, -12.0f);
                interactionChild.transform.SetParent(playerRoot.transform, false);
                interactionChild.transform.localPosition = new Vector3(-219.0f, -1.5f, 78.0f);
                MethodInfo method = typeof(PlayerInteractionController).GetMethod(
                    "ResolveFallbackInteractionOrigin",
                    BindingFlags.Static | BindingFlags.NonPublic);

                Assert.IsNotNull(method);
                Vector3 origin = (Vector3)method.Invoke(
                    null,
                    new object[] { interactionChild.transform, playerRoot.transform, 1.6f });

                Assert.AreEqual(playerRoot.transform.position + Vector3.up * 1.6f, origin);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(playerRoot);
            }
        }

        [Test]
        public void ReleaseLocalStatefulAction_PolicyContract_RetainsInteractInput_AndReleasesOnStoredOrOverCapacity()
        {
            var hostScenario = new MultiplayerTestScenarioDTO
            {
                Role = MultiplayerTestRole.Host,
                ResultPath = Path.Combine(m_testDirectory, "host-result.json")
            };
            var hostCoordinator = new MultiplayerInteractionTestCoordinator(null, hostScenario);

            var clientScenario = new MultiplayerTestScenarioDTO
            {
                Role = MultiplayerTestRole.Client,
                ResultPath = Path.Combine(m_testDirectory, "client-result.json")
            };
            var clientCoordinator = new MultiplayerInteractionTestCoordinator(null, clientScenario);

            System.Func<string, MultiplayerInteractionPhase> findPhase = name =>
            {
                foreach (var p in MultiplayerInteractionScenario.Phases)
                {
                    if (p.Step == name) return p;
                }
                throw new InvalidOperationException($"Step {name} not found.");
            };

            // Step 0: bag-host-unheld-before-hold-threshold (StoreInBag) -> B 해제, E는 해제 대상 아님
            var step0 = findPhase("bag-host-unheld-before-hold-threshold");
            MultiplayerInteractionTestCoordinator.ResolveActionKeyReleases(step0, out bool relE0, out bool relB0);
            Assert.IsFalse(relE0);
            Assert.IsTrue(relB0);

            // Step 1: bag-host-picked-with-e (Interact) -> E 해제하지 않음 (유지)
            var step1 = findPhase("bag-host-picked-with-e");
            Assert.AreEqual(MultiplayerInteractionAction.Interact, step1.Action);
            Assert.IsTrue(MultiplayerInteractionTestCoordinator.ShouldRetainStatefulAction(step1));
            MultiplayerInteractionTestCoordinator.ResolveActionKeyReleases(step1, out bool relE1, out bool relB1);
            Assert.IsFalse(relE1, "Step 1 (Interact) 정책은 E를 해제하지 않아야 합니다.");
            Assert.IsFalse(relB1);

            hostCoordinator.SetKeyHeldForTest(Key.E, true);
            hostCoordinator.ReleaseLocalStatefulAction(step1);
            Assert.IsTrue(hostCoordinator.IsKeyHeld(Key.E), "Step 1에서 ReleaseLocalStatefulAction 호출 시 E 키가 유지되어야 합니다.");

            // Step 2: bag-host-stored-with-b (StoreInBag) -> B와 E 모두 해제
            var step2 = findPhase("bag-host-stored-with-b");
            Assert.AreEqual(MultiplayerInteractionAction.StoreInBag, step2.Action);
            Assert.IsFalse(MultiplayerInteractionTestCoordinator.ShouldRetainStatefulAction(step2));
            MultiplayerInteractionTestCoordinator.ResolveActionKeyReleases(step2, out bool relE2, out bool relB2);
            Assert.IsTrue(relE2, "Step 2 (Stored) 정책은 E를 해제해야 합니다.");
            Assert.IsTrue(relB2, "Step 2 (Stored) 정책은 B를 해제해야 합니다.");

            hostCoordinator.SetKeyHeldForTest(Key.B, true);
            hostCoordinator.ReleaseLocalStatefulAction(step2);
            Assert.IsFalse(hostCoordinator.IsKeyHeld(Key.E), "Step 2에서 ReleaseLocalStatefulAction 호출 시 E 키가 해제되어야 합니다.");
            Assert.IsFalse(hostCoordinator.IsKeyHeld(Key.B), "Step 2에서 ReleaseLocalStatefulAction 호출 시 B 키가 해제되어야 합니다.");

            // Step 4: bag-client-picked-with-e (Interact) -> E 해제하지 않음 (유지)
            var step4 = findPhase("bag-client-picked-with-e");
            Assert.AreEqual(MultiplayerInteractionAction.Interact, step4.Action);
            Assert.IsTrue(MultiplayerInteractionTestCoordinator.ShouldRetainStatefulAction(step4));
            MultiplayerInteractionTestCoordinator.ResolveActionKeyReleases(step4, out bool relE4, out bool relB4);
            Assert.IsFalse(relE4, "Step 4 (Client Interact) 정책은 E를 해제하지 않아야 합니다.");
            Assert.IsFalse(relB4);

            clientCoordinator.SetKeyHeldForTest(Key.E, true);
            clientCoordinator.ReleaseLocalStatefulAction(step4);
            Assert.IsTrue(clientCoordinator.IsKeyHeld(Key.E), "Step 4에서 ReleaseLocalStatefulAction 호출 시 E 키가 유지되어야 합니다.");

            // Step 5: bag-client-over-capacity-held (StoreInBag) -> B와 E 모두 해제
            var step5 = findPhase("bag-client-over-capacity-held");
            Assert.AreEqual(MultiplayerInteractionAction.StoreInBag, step5.Action);
            Assert.IsFalse(MultiplayerInteractionTestCoordinator.ShouldRetainStatefulAction(step5));
            MultiplayerInteractionTestCoordinator.ResolveActionKeyReleases(step5, out bool relE5, out bool relB5);
            Assert.IsTrue(relE5, "Step 5 (OverCapacityHeld) 정책은 E를 해제해야 합니다.");
            Assert.IsTrue(relB5, "Step 5 (OverCapacityHeld) 정책은 B를 해제해야 합니다.");

            clientCoordinator.SetKeyHeldForTest(Key.B, true);
            clientCoordinator.ReleaseLocalStatefulAction(step5);
            Assert.IsFalse(clientCoordinator.IsKeyHeld(Key.E), "Step 5에서 ReleaseLocalStatefulAction 호출 시 E 키가 해제되어야 합니다.");
            Assert.IsFalse(clientCoordinator.IsKeyHeld(Key.B), "Step 5에서 ReleaseLocalStatefulAction 호출 시 B 키가 해제되어야 합니다.");
        }

        private void AssertNoPublicationArtifacts()
        {
            Assert.IsEmpty(Directory.GetFiles(m_testDirectory, "*.tmp-*"));
        }

        private sealed class TestAtomicFileSystem : IAtomicFileSystem
        {
            public Exception ReplaceException { get; set; }
            public bool ThrowPlatformNotSupportedOnReplace { get; set; }

            public void CreateDirectory(string path) => Directory.CreateDirectory(path);

            public void DeleteFile(string path) => File.Delete(path);

            public bool FileExists(string path) => File.Exists(path);

            public void MoveFile(string sourcePath, string destinationPath) =>
                File.Move(sourcePath, destinationPath);

            public void ReplaceFile(string sourcePath, string destinationPath)
            {
                if (ThrowPlatformNotSupportedOnReplace)
                {
                    throw new PlatformNotSupportedException("Injected unsupported replace");
                }

                if (ReplaceException != null)
                {
                    throw ReplaceException;
                }

                File.Replace(sourcePath, destinationPath, null);
            }

            public void WriteAllText(string path, string contents, Encoding encoding) =>
                File.WriteAllText(path, contents, encoding);
        }
    }
}
