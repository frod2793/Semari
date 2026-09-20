#if UNITY_EDITOR
using System.IO;
#endif
using GW_Devpirot.Minimap;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    public sealed class MinimapWorldStateSourceTests
    {
        [Test]
        public void PlayerState_PreservesActualCharacterPoseAndAuthority()
        {
            MinimapWorldPlayerState state = new MinimapWorldPlayerState(12.5f, -8.25f, 135f, true, true);

            Assert.That(state.WorldX, Is.EqualTo(12.5f));
            Assert.That(state.WorldZ, Is.EqualTo(-8.25f));
            Assert.That(state.HeadingDegrees, Is.EqualTo(135f));
            Assert.That(state.IsLocalPlayer, Is.True);
            Assert.That(state.IsActive, Is.True);
        }

        [Test]
        public void SourceContract_UsesCallerOwnedBufferAndExitWorldCoordinates()
        {
            var capturePlayers = typeof(IMinimapWorldStateSource).GetMethod(nameof(IMinimapWorldStateSource.CapturePlayers));
            Assert.That(capturePlayers, Is.Not.Null);
            Assert.That(capturePlayers.ReturnType, Is.EqualTo(typeof(int)));

            var captureParameters = capturePlayers.GetParameters();
            Assert.That(captureParameters, Has.Length.EqualTo(2));
            Assert.That(captureParameters[0].ParameterType, Is.EqualTo(typeof(MinimapWorldPlayerState[])));
            Assert.That(captureParameters[1].ParameterType, Is.EqualTo(typeof(MinimapWorldPlayerState).MakeByRefType()));
            Assert.That(captureParameters[1].IsOut, Is.True);

            var tryGetExitWorldPosition = typeof(IMinimapWorldStateSource).GetMethod(nameof(IMinimapWorldStateSource.TryGetExitWorldPosition));
            Assert.That(tryGetExitWorldPosition, Is.Not.Null);
            Assert.That(tryGetExitWorldPosition.ReturnType, Is.EqualTo(typeof(bool)));
        }

        [Test]
        public void FusionSource_ResolvesRunnerPlayerObjectInsteadOfPlayerInfoTransform()
        {
#if UNITY_EDITOR
            string source = File.ReadAllText("Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs");
            StringAssert.Contains("GetPlayerObject", source);
            StringAssert.DoesNotContain("playerInfo.transform.position", source);
            StringAssert.DoesNotContain("playerInfo.transform.eulerAngles", source);
#else
            Assert.Fail("Editor-only source contract.");
#endif
        }

        [Test]
        public void FusionSource_UsesOnlyTheCurrentRunnerPlayerObjects()
        {
#if UNITY_EDITOR
            string source = File.ReadAllText("Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs");
            StringAssert.Contains("foreach (PlayerRef player in runner.ActivePlayers)", source);
            StringAssert.Contains("runner.GetPlayerObject(player)", source);
            StringAssert.DoesNotContain("playerInfo.", source);
#else
            Assert.Fail("Editor-only source contract.");
#endif
        }

        [Test]
        public void SelectAttachedEmojis_ReturnsOnlyAttachedValidObjectsInStableIdOrder()
        {
            var states = new[] {
                new GW_Devpirot.Systems.MinimapWorldEmojiState(new Fusion.NetworkId { Raw = 9 }, 217, 3f, 4f, true),
                new GW_Devpirot.Systems.MinimapWorldEmojiState(new Fusion.NetworkId { Raw = 2 }, 202, 1f, 2f, true),
                new GW_Devpirot.Systems.MinimapWorldEmojiState(new Fusion.NetworkId { Raw = 5 }, 214, 2f, 3f, false)
            };
            var output = new GW_Devpirot.Systems.MinimapWorldEmojiState[2];
            int count = GW_Devpirot.Systems.MinimapEmojiStatePolicy.SelectAttached(states, output);
            Assert.That(count, Is.EqualTo(2));
            Assert.That(output[0].ObjectId.Raw, Is.EqualTo(2));
            Assert.That(output[1].ObjectId.Raw, Is.EqualTo(9));
        }

        [Test]
        public void ReconcileMarkerIds_RemovesMissingObject()
        {
            Fusion.NetworkId[] previous = { new Fusion.NetworkId { Raw = 2 }, new Fusion.NetworkId { Raw = 9 } };
            Fusion.NetworkId[] current = { new Fusion.NetworkId { Raw = 9 } };
            CollectionAssert.AreEqual(new[] { new Fusion.NetworkId { Raw = 2 } },
                GW_Devpirot.Systems.MinimapEmojiStatePolicy.FindRemoved(previous, current));
        }
    }
}
