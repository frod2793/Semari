using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GW_Devpirot.Editor.Items.Lab;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Managers;
using GW_Devpirot.Systems;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests.Items
{
    public sealed class LabKeyRulesTests
    {
        [Test]
        public void DrawDistinct_EveryValidIndex_ReturnsUniqueIdentitiesFromNineKeySet()
        {
            IReadOnlyList<LabKeyIdentity> allKeys = LabKeyRules.All;
            Assert.That(allKeys.Count, Is.EqualTo(9));

            for (int c = 0; c < 9; c++)
            {
                for (int t = 0; t < 8; t++)
                {
                    int correctIdx = c;
                    int trapOffset = t;
                    RoundKeySelection selection = RoundKeyRules.DrawDistinct((min, max) => max == 9 ? correctIdx : trapOffset);

                    Assert.That(allKeys.Contains(selection.Correct), Is.True);
                    Assert.That(allKeys.Contains(selection.Trap), Is.True);
                    Assert.That(selection.Correct, Is.Not.EqualTo(selection.Trap));
                }
            }
        }
        [Test]
        public void All_ContainsNineUniqueNonNoneIdentities()
        {
            IReadOnlyList<LabKeyIdentity> identities = LabKeyRules.All;

            Assert.That(identities, Has.Count.EqualTo(9));
            Assert.That(identities, Has.None.EqualTo(LabKeyIdentity.None));
            Assert.That(identities.Distinct(), Has.Count.EqualTo(9));
        }

        [Test]
        public void All_MatchesManifestKeyIdentities()
        {
            List<LabKeyIdentity> manifestKeys = LabItemAssetManifest.Entries
                .Where(entry => entry.LabKeyIdentity != LabKeyIdentity.None)
                .Select(entry => entry.LabKeyIdentity)
                .ToList();

            Assert.That(manifestKeys, Has.Count.EqualTo(9));
            CollectionAssert.AreEquivalent(LabKeyRules.All, manifestKeys);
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

        [TestCase(LabKeyIdentity.None)]
        [TestCase((LabKeyIdentity)999)]
        public void TestMode_InvalidSerializedIdentity_FailsRoundConfiguration(LabKeyIdentity identity)
        {
            GameObject target = new GameObject("InvalidLabKeyGameManager");
            try
            {
                GameManager gameManager = target.AddComponent<GameManager>();
                SetPrivateField(gameManager, "m_isTestMode", true);
                SetPrivateField(gameManager, "m_testCorrectLabKeyIdentity", identity);
                MethodInfo validate = typeof(GameManager).GetMethod(
                    "ValidateRoundObjectiveConfiguration",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(validate, Is.Not.Null);
                object[] arguments = { null };

                bool isValid = (bool)validate.Invoke(gameManager, arguments);

                Assert.That(isValid, Is.False);
                Assert.That(arguments[0], Is.TypeOf<string>());
                Assert.That((string)arguments[0], Does.Contain(identity.ToString()));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }
    }
}
