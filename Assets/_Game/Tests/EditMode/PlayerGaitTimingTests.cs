using System;
using System.Reflection;
using GW_Devpirot.Player;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    public sealed class PlayerGaitTimingTests
    {
        [TestCase(4f, 0.8f, 0.8f, 4f)]
        [TestCase(2f, 0.8f, 0.8f, 2f)]
        [TestCase(6f, 0.8f, 0.8f, 6f)]
        [TestCase(1f, 0.4f, 1.2f, 3f)]
        [TestCase(0f, 0.4f, 1.2f, 1f)]
        public void Playback_AccountsForMetersTravelledPerCycle(float speed, float distance, float duration, float expected)
        {
            var type = typeof(PlayerPostureLogic).Assembly.GetType("GW_Devpirot.Player.PlayerGaitLogic");
            Assert.That(type, Is.Not.Null, "Distance-based gait timing is missing.");
            var method = type.GetMethod("CalculatePlayback", BindingFlags.Public | BindingFlags.Static);
            Assert.That(Convert.ToSingle(method.Invoke(null, new object[] { speed, distance, duration })), Is.EqualTo(expected).Within(0.001f));
        }
    }
}
