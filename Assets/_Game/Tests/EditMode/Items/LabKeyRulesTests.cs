using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Managers;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests.Items
{
    public sealed class LabKeyRulesTests
    {
        [Test]
        public void All_ContainsNineUniqueNonNoneIdentities()
        {
            IReadOnlyList<LabKeyIdentity> identities = LabKeyRules.All;

            Assert.That(identities, Has.Count.EqualTo(9));
            Assert.That(identities, Has.None.EqualTo(LabKeyIdentity.None));
            Assert.That(identities.Distinct(), Has.Count.EqualTo(9));
        }

        [Test]
        public void Draw_EachIndex_ReturnsMatchingIdentity()
        {
            for (int index = 0; index < LabKeyRules.All.Count; index++)
            {
                int selectedIndex = index;
                Assert.That(
                    LabKeyRules.Draw((min, max) => selectedIndex),
                    Is.EqualTo(LabKeyRules.All[index]));
            }
        }

        [TestCase(LabKeyIdentity.CardRed, "빨간 카드키")]
        [TestCase(LabKeyIdentity.FloppyBlue, "파란 플로피 디스크")]
        [TestCase(LabKeyIdentity.SmallKeyYellow, "노란 소형 열쇠")]
        [TestCase(LabKeyIdentity.SmallKeyRed, "빨간 소형 열쇠")]
        public void Format_ReturnsKoreanConcreteName(LabKeyIdentity identity, string expected)
        {
            Assert.That(LabKeyRules.Format(identity), Is.EqualTo(expected));
        }

        [TestCase(LabKeyIdentity.None)]
        [TestCase((LabKeyIdentity)999)]
        public void TestMode_InvalidSerializedIdentity_IsRejected(LabKeyIdentity identity)
        {
            Assert.That(LabKeyRules.IsConcrete(identity), Is.False);
        }
    }
}
