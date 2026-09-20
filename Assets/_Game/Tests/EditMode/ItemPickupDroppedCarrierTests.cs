using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GW_Devpirot.Items;
using Fusion;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class ItemPickupDroppedCarrierTests
    {
        [Test]
        public void OnDropped_WithDroppingPlayer_RemovesSpecificCarrier()
        {
            var go = new GameObject("TestItem");
            var pickup = go.AddComponent<ItemPickup>();
            var carryState = go.AddComponent<CooperativeCarryState>();
            carryState.RequiredCarrierCount = 2;

            PlayerRef player1 = PlayerRef.FromEncoded(1);
            PlayerRef player2 = PlayerRef.FromEncoded(2);

            carryState.TryAddCarrier(player1);
            carryState.TryAddCarrier(player2);

            Assert.That(carryState.CarrierCount, Is.EqualTo(2));
            Assert.That((bool)carryState.IsCarryActive, Is.True);

            pickup.OnDropped(Vector3.zero, player1);

            Assert.That(carryState.CarrierCount, Is.EqualTo(1));
            Assert.That((bool)carryState.IsCarryActive, Is.False);
            Assert.That(carryState.GetCarriers().Contains(player1), Is.False);
            Assert.That(carryState.GetCarriers().Contains(player2), Is.True);

            Object.DestroyImmediate(go);
        }
    }
}
