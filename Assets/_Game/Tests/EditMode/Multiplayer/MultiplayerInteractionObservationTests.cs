using System;
using System.IO;
using GW_Devpirot.Automation.Multiplayer;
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
        public void WriteAtomic_ThenTryRead_RoundTripsObservationAndRemovesTemporaryFile()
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
                State = "Held",
                ItemId = 42,
                ItemCount = 3,
                Error = string.Empty
            };

            source.WriteAtomic(path);
            bool read = MultiplayerInteractionObservationDTO.TryRead(
                path,
                out MultiplayerInteractionObservationDTO observed,
                out string error);

            Assert.IsTrue(read, error);
            Assert.AreEqual(source.Step, observed.Step);
            Assert.AreEqual(source.ActorRole, observed.ActorRole);
            Assert.AreEqual(source.NetworkObjectId, observed.NetworkObjectId);
            Assert.AreEqual(source.ObjectKind, observed.ObjectKind);
            Assert.AreEqual(source.IsPresent, observed.IsPresent);
            Assert.AreEqual(source.Position, observed.Position);
            Assert.LessOrEqual(Quaternion.Angle(source.Rotation, observed.Rotation), 0.001f);
            Assert.AreEqual(source.State, observed.State);
            Assert.AreEqual(source.ItemId, observed.ItemId);
            Assert.AreEqual(source.ItemCount, observed.ItemCount);
            Assert.IsFalse(File.Exists(path + ".tmp"));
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
    }
}
