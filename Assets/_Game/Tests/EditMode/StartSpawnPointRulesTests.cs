using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GW_Devpirot.Network;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class StartSpawnPointRulesTests
    {
        [Test]
        public void ResolveIndex_UsesDedicatedPointBeforeFallback()
        {
            Assert.That(StartSpawnPointRules.ResolveIndex(1, pointCount: 4), Is.EqualTo(1));
            Assert.That(StartSpawnPointRules.ResolveIndex(4, pointCount: 4), Is.EqualTo(-1));
        }

        [Test]
        public void ValidateLayout_RejectsFarOrOverlappingPoints()
        {
            Vector3 exit = Vector3.zero;
            Assert.That(StartSpawnPointRules.ValidateLayout(
                new[] { Vector3.right, Vector3.right * 1.1f }, exit,
                maxExitDistance: 10f, minSpacing: 1f, out string error), Is.False);
            StringAssert.Contains("간격", error);
        }
    }
}
