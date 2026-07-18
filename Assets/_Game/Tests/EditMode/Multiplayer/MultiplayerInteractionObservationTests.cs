using System;
using System.IO;
using System.Reflection;
using System.Text;
using GW_Devpirot.Automation.Multiplayer;
using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEngine;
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
                State = "Held",
                ItemId = 42,
                ItemCount = 3,
                InputAction = "StoreInBag",
                InputYaw = 135.0f,
                InputPitch = -5.0f,
                CheckInventory = true,
                UsedBagCapacity = 250,
                Wallet = 600,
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
            Assert.AreEqual(source.State, observed.State);
            Assert.AreEqual(source.ItemId, observed.ItemId);
            Assert.AreEqual(source.ItemCount, observed.ItemCount);
            Assert.AreEqual(source.InputAction, observed.InputAction);
            Assert.AreEqual(source.InputYaw, observed.InputYaw, 0.0001f);
            Assert.AreEqual(source.InputPitch, observed.InputPitch, 0.0001f);
            Assert.AreEqual(source.CheckInventory, observed.CheckInventory);
            Assert.AreEqual(source.UsedBagCapacity, observed.UsedBagCapacity);
            Assert.AreEqual(source.Wallet, observed.Wallet);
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
        public void Write_ReplacingExistingObservation_LeavesNoTemporaryOrBackupArtifacts()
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
        public void Write_WhenReplaceIsUnsupported_UsesFallbackAndPublishesNewContents()
        {
            string path = Path.Combine(m_testDirectory, "host-prop-held.json");
            new MultiplayerInteractionObservationDTO { Step = "old" }.Write(path);
            var fileSystem = new TestAtomicFileSystem
            {
                ThrowPlatformNotSupportedOnReplace = true
            };

            MultiplayerAutomationJsonFile.Write(
                path,
                new MultiplayerInteractionObservationDTO { Step = "new" },
                fileSystem);

            Assert.IsTrue(MultiplayerInteractionObservationDTO.TryRead(path, out var observed, out var error), error);
            Assert.AreEqual("new", observed.Step);
            AssertNoPublicationArtifacts();
        }

        [Test]
        public void Write_WhenFallbackMoveFails_RestoresOldDestination()
        {
            string path = Path.Combine(m_testDirectory, "host-prop-held.json");
            new MultiplayerInteractionObservationDTO { Step = "old" }.Write(path);
            string oldContents = File.ReadAllText(path);
            var fileSystem = new TestAtomicFileSystem
            {
                ThrowPlatformNotSupportedOnReplace = true,
                ThrowOnTemporaryMove = true
            };

            IOException exception = Assert.Throws<IOException>(() =>
                MultiplayerAutomationJsonFile.Write(
                    path,
                    new MultiplayerInteractionObservationDTO { Step = "new" },
                    fileSystem));

            Assert.AreEqual("Injected fallback move failure", exception.Message);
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
                Wallet = 4000,
                BagSpeedMultiplier = 0.68f,
                CheckHeldObject = true,
                HeldObjectId = 91
            };
            var observed = new MultiplayerInteractionObservationDTO
            {
                UsedBagCapacity = 800,
                Wallet = 4000,
                BagSpeedMultiplier = 0.68f,
                HeldObjectId = 91
            };

            bool result = MultiplayerInteractionVerifier.IsBagStateMatch(expected, observed, out string error);

            Assert.IsTrue(result, error);
            Assert.IsEmpty(error);
        }

        [Test]
        public void IsBagStateMatch_WithWalletOrHeldMismatch_ReturnsFalseWithEvidence()
        {
            var expected = new MultiplayerInteractionObservationDTO
            {
                CheckInventory = true,
                UsedBagCapacity = 20,
                Wallet = 100,
                BagSpeedMultiplier = 0.992f,
                CheckHeldObject = true,
                HeldObjectId = 0
            };
            var observed = new MultiplayerInteractionObservationDTO
            {
                UsedBagCapacity = 20,
                Wallet = 200,
                BagSpeedMultiplier = 0.992f,
                HeldObjectId = 77
            };

            bool result = MultiplayerInteractionVerifier.IsBagStateMatch(expected, observed, out string error);

            Assert.IsFalse(result);
            StringAssert.Contains("Wallet", error);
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

        private void AssertNoPublicationArtifacts()
        {
            Assert.IsEmpty(Directory.GetFiles(m_testDirectory, "*.tmp-*"));
            Assert.IsEmpty(Directory.GetFiles(m_testDirectory, "*.bak-*"));
        }

        private sealed class TestAtomicFileSystem : IAtomicFileSystem
        {
            public Exception ReplaceException { get; set; }
            public bool ThrowPlatformNotSupportedOnReplace { get; set; }
            public bool ThrowOnTemporaryMove { get; set; }

            public void CreateDirectory(string path) => Directory.CreateDirectory(path);

            public void DeleteFile(string path) => File.Delete(path);

            public bool FileExists(string path) => File.Exists(path);

            public void MoveFile(string sourcePath, string destinationPath)
            {
                if (ThrowOnTemporaryMove && sourcePath.Contains(".tmp-"))
                {
                    throw new IOException("Injected fallback move failure");
                }

                File.Move(sourcePath, destinationPath);
            }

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
