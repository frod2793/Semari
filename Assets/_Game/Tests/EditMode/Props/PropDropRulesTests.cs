using NUnit.Framework;
using GW_Devpirot.Props;

namespace GW_Devpirot.Tests
{
    [TestFixture]
    public class PropDropRulesTests
    {
        [Test]
        public void TryParse_NullOrEmptyJson_ReturnsFalse()
        {
            Assert.IsFalse(PropDropRules.TryParse(null, out var entries1));
            Assert.IsNull(entries1);

            Assert.IsFalse(PropDropRules.TryParse("", out var entries2));
            Assert.IsNull(entries2);

            Assert.IsFalse(PropDropRules.TryParse("   ", out var entries3));
            Assert.IsNull(entries3);
        }

        [Test]
        public void TryParse_MalformedJson_ReturnsFalse()
        {
            Assert.IsFalse(PropDropRules.TryParse("{ invalid json }", out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_TrailingGarbage_ReturnsFalse()
        {
            string json = "[{\"item\":101,\"probability\":0.5,\"quantity\":1}] trailing_garbage";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_MissingDropsFieldInRootObject_ReturnsFalse()
        {
            string json = "{}";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_EmptyDropsArray_ReturnsFalse()
        {
            Assert.IsFalse(PropDropRules.TryParse("[]", out var entries1));
            Assert.IsNull(entries1);

            Assert.IsFalse(PropDropRules.TryParse("{\"drops\":[]}", out var entries2));
            Assert.IsNull(entries2);
        }

        [Test]
        public void TryParse_UnknownFieldInRootObject_ReturnsFalse()
        {
            string json = "{\"drops\":[{\"item\":101,\"probability\":0.5,\"quantity\":1}],\"extra_field\":123}";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_UnknownFieldInEntry_ReturnsFalse()
        {
            string json = "[{\"item\":101,\"probability\":0.5,\"quantity\":1,\"unknown_field\":123}]";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_MissingFieldInEntry_ReturnsFalse()
        {
            string json = "[{\"item\":101,\"probability\":0.5}]";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_InvalidFieldType_ReturnsFalse()
        {
            string json = "[{\"item\":\"101\",\"probability\":0.5,\"quantity\":1}]";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_InvalidItemNumber_ReturnsFalse()
        {
            string json = "[{\"item\":0,\"probability\":0.5,\"quantity\":1}]";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_InvalidProbabilityBelowZero_ReturnsFalse()
        {
            string json = "[{\"item\":101,\"probability\":-0.1,\"quantity\":1}]";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_InvalidProbabilityAboveOne_ReturnsFalse()
        {
            string json = "[{\"item\":101,\"probability\":1.2,\"quantity\":1}]";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_InvalidQuantity_ReturnsFalse()
        {
            string json = "[{\"item\":101,\"probability\":0.5,\"quantity\":0}]";
            Assert.IsFalse(PropDropRules.TryParse(json, out var entries));
            Assert.IsNull(entries);
        }

        [Test]
        public void TryParse_ValidArrayJson_ReturnsTrueAndEntries()
        {
            string json = "[{\"item\":101,\"probability\":0.8,\"quantity\":2},{\"item\":102,\"probability\":1.0,\"quantity\":1}]";
            Assert.IsTrue(PropDropRules.TryParse(json, out var entries));
            Assert.IsNotNull(entries);
            Assert.AreEqual(2, entries.Count);
            Assert.AreEqual(101, entries[0].item);
            Assert.AreEqual(0.8f, entries[0].probability);
            Assert.AreEqual(2, entries[0].quantity);
        }

        [Test]
        public void TryParse_ValidObjectWrapperJson_ReturnsTrueAndEntries()
        {
            string json = "{\"drops\":[{\"item\":201,\"probability\":0.5,\"quantity\":1}]}";
            Assert.IsTrue(PropDropRules.TryParse(json, out var entries));
            Assert.IsNotNull(entries);
            Assert.AreEqual(1, entries.Count);
            Assert.AreEqual(201, entries[0].item);
        }

        [Test]
        public void ShouldBreak_NonBreakable_ReturnsFalse()
        {
            Assert.IsFalse(PropDropRules.ShouldBreak(isBreakable: false, isAlreadyBroken: false, hasValidBreakEvent: true));
        }

        [Test]
        public void ShouldBreak_AlreadyBroken_ReturnsFalse()
        {
            Assert.IsFalse(PropDropRules.ShouldBreak(isBreakable: true, isAlreadyBroken: true, hasValidBreakEvent: true));
        }

        [Test]
        public void ShouldBreak_InvalidBreakEvent_ReturnsFalse()
        {
            Assert.IsFalse(PropDropRules.ShouldBreak(isBreakable: true, isAlreadyBroken: false, hasValidBreakEvent: false));
        }

        [Test]
        public void ShouldBreak_ValidBreakableFirstEvent_ReturnsTrue()
        {
            Assert.IsTrue(PropDropRules.ShouldBreak(isBreakable: true, isAlreadyBroken: false, hasValidBreakEvent: true));
        }
    }
}
