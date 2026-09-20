using System.Linq;
#if UNITY_EDITOR
using System.IO;
#endif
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

        [Test]
        public void CooperativeCarryAverage_ResolvesRegisteredPlayersWithoutGlobalSearchOrReflection()
        {
#if UNITY_EDITOR
            const string sourcePath = "Assets/_Game/Scripts/04_Items/CooperativeCarryState.cs";
            string source = File.ReadAllText(sourcePath);
            int methodStart = source.IndexOf("public Vector3 CalculateAverageCarrierPosition", System.StringComparison.Ordinal);
            int methodEnd = source.IndexOf("private void Awake", methodStart, System.StringComparison.Ordinal);

            Assert.That(methodStart, Is.GreaterThanOrEqualTo(0));
            Assert.That(methodEnd, Is.GreaterThan(methodStart));

            string methodSource = source.Substring(methodStart, methodEnd - methodStart);
            StringAssert.Contains("Runner.GetPlayerObject", methodSource);
            StringAssert.DoesNotContain("FindObjectsByType", methodSource);
            StringAssert.DoesNotContain("GetField", methodSource);
            StringAssert.DoesNotContain("ToList", methodSource);
#else
            Assert.Fail("Editor-only source contract.");
#endif
        }
    }
}
