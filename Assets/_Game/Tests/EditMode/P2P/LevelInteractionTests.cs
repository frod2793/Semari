using NUnit.Framework;
using Semari.Adapters.Level;
using Semari.Adapters.Input;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class LevelInteractionTests
    {
        [Test]
        public void InteractionPriorityIsDoorThenDismountThenPickUpThenDrop()
        {
            Assert.That(InteractionResolver.Choose(true, true, true, true), Is.EqualTo(LevelInteraction.OpenDoor));
            Assert.That(InteractionResolver.Choose(true, true, false, true), Is.EqualTo(LevelInteraction.Dismount));
            Assert.That(InteractionResolver.Choose(false, true, false, true), Is.EqualTo(LevelInteraction.PickUpKey));
            Assert.That(InteractionResolver.Choose(false, false, false, true, true), Is.EqualTo(LevelInteraction.DropKey));
            Assert.That(InteractionResolver.Choose(false, false, false, false, true), Is.EqualTo(LevelInteraction.SetSign));
            Assert.That(InteractionResolver.Choose(false, false, false, false), Is.EqualTo(LevelInteraction.None));
        }

        [Test]
        public void FrozenStartingRosterLoadsInternallyWithoutPublishingLobbyStage()
        {
            var lobby = new N5bLobby().Current;
            var roster = new LevelRoster();
            Assert.That(LevelNetSync.LoadFrozenRoster(lobby, roster), Is.True);
            Assert.That(lobby.Stage, Is.EqualTo(LobbyStage.Starting));
            Assert.That(roster.TryAssign(2, out var animal, out var slot), Is.True);
            Assert.That(animal, Is.EqualTo(Animal.Cat));
            Assert.That(slot, Is.EqualTo(1));
            Assert.That(roster.TryAssign(2, out _, out _), Is.False);
        }

        [Test]
        public void KeyDoorAndRiderUseExistingAuthorityRules()
        {
            var cat = AnimalCatalog.Get(Animal.Cat);
            var hamster = AnimalCatalog.Get(Animal.Hamster);
            var dog = AnimalCatalog.Get(Animal.Dog);
            Assert.That(LevelRules.CanBoard(cat, hamster, false, false), Is.True);
            Assert.That(LevelRules.CanBoard(dog, hamster, false, false), Is.True);
            Assert.That(LevelRules.CanBoard(cat, hamster, false, true), Is.False);
            Assert.That(LevelRules.CanPush(cat, BoxSize.Large), Is.False);
            Assert.That(LevelRules.CanPush(dog, BoxSize.Large), Is.True);
            var state = new LevelSnapshot(LevelPhase.Playing, false, 3, 0, 0, AbortReason.None);
            Assert.That(LevelRules.CanOpenDoor(state, 2), Is.False);
            Assert.That(LevelRules.CanOpenDoor(state, 3), Is.True);
        }

        [Test]
        public void InputStreamRetainsPressBetweenThirtyHertzSamplesAndResetsOnBoundaries()
        {
            var stream = new SemariInputStream();
            stream.ObserveButtons(1);
            stream.ObserveButtons(0);
            var buffer = new byte[38];
            Assert.That(stream.TryWrite(buffer, 7, 1, 0, 90), Is.True);
            var reader = new WireReader(buffer);
            WireHeader.TryRead(ref reader, out var header);
            InputFrame.TryReadPacketBody(ref reader, out uint seq, out _, out _, out var latest);
            Assert.That(seq, Is.EqualTo(1));
            Assert.That(latest.JumpCount, Is.EqualTo(1));
            Assert.That(latest.Held, Is.Zero);
            Assert.That(latest.Yaw, Is.EqualTo(16384));
            Assert.That(header.LevelGeneration, Is.EqualTo(7));
            Assert.That(header.SessionEpoch, Is.Zero);
            Assert.That(header.Sequence, Is.Zero);
            stream.Reset();
            stream.TryWrite(buffer, 8, 0, 0, 0);
            reader = new WireReader(buffer);
            WireHeader.TryRead(ref reader, out header);
            InputFrame.TryReadPacketBody(ref reader, out seq, out _, out _, out latest);
            Assert.That(seq, Is.EqualTo(1));
            Assert.That(latest.JumpCount, Is.Zero);
        }
    }
}
