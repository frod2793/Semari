using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using GW_Devpirot.Items;
using GW_Devpirot.Player.Logic;
using Fusion;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    public sealed class CooperativeCarryPlayModeTests
    {
        [Test]
        public void CooperativeCarryState_InitializesAndManagesQuorum()
        {
            var go = new GameObject("TestCooperativeCarry");
            var carryState = go.AddComponent<CooperativeCarryState>();
            carryState.RequiredCarrierCount = 2;

            Assert.That(carryState.RequiredCarrierCount, Is.EqualTo(2));
            Assert.That(carryState.CarrierCount, Is.EqualTo(0));
            Assert.That((bool)carryState.IsCarryActive, Is.False);

            Object.DestroyImmediate(go);
        }
    }
}
