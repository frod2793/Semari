using System.Linq;
using NUnit.Framework;
using GW_Devpirot.Player.Logic;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class CooperativeCarryRulesTests
    {
        [Test]
        public void SecondUniqueCarrier_ActivatesTwoPersonCarry()
        {
            CarrySnapshot state = CarrySnapshot.Empty(requiredCarrierCount: 2);
            state = CooperativeCarryRules.Join(state, playerId: 1).State;
            CarryTransition result = CooperativeCarryRules.Join(state, playerId: 2);
            Assert.That(result.State.CarrierCount, Is.EqualTo(2));
            Assert.That(result.State.IsCarryActive, Is.True);
        }

        [Test]
        public void DuplicateCarrier_DoesNotIncreaseCount()
        {
            CarrySnapshot state = CooperativeCarryRules.Join(
                CarrySnapshot.Empty(2), playerId: 1).State;
            CarryTransition result = CooperativeCarryRules.Join(state, playerId: 1);
            Assert.That(result.Accepted, Is.False);
            Assert.That(result.State.CarrierCount, Is.EqualTo(1));
        }

        [Test]
        public void ReleaseOrDisconnect_StopsCarryAndRemovesCarrier()
        {
            CarrySnapshot active = CarrySnapshot.From(2, 1, 2);
            CarryTransition result = CooperativeCarryRules.Leave(active, playerId: 2);
            Assert.That(result.State.CarrierCount, Is.EqualTo(1));
            Assert.That(result.State.IsCarryActive, Is.False);
        }

        [Test]
        public void Prune_RemovesOutOfRangeCarrierBeforeMovement()
        {
            CarrySnapshot active = CarrySnapshot.From(2, 1, 2);
            CarryTransition result = CooperativeCarryRules.Prune(active,
                playerId => playerId == 1);
            Assert.That(result.State.CarrierIds, Is.EqualTo(new[] { 1 }));
            Assert.That(result.State.IsCarryActive, Is.False);
        }
    }
}
