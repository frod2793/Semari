using NUnit.Framework;
using GW_Devpirot.Props;

namespace GW_Devpirot.Tests
{
    [TestFixture]
    public class InteractablePropRulesTests
    {
        [Test]
        public void OneShotBreak_DuplicateDamageIgnored()
        {
            bool isBreakable = true;
            bool isAlreadyBroken = false;

            // First damage event triggers break
            bool firstEventResult = PropDropRules.ShouldBreak(isBreakable, isAlreadyBroken, hasValidBreakEvent: true);
            Assert.IsTrue(firstEventResult);

            // After first event, object state changes to broken
            isAlreadyBroken = true;

            // Second damage event on already broken object is ignored
            bool secondEventResult = PropDropRules.ShouldBreak(isBreakable, isAlreadyBroken, hasValidBreakEvent: true);
            Assert.IsFalse(secondEventResult);
        }

        [Test]
        public void FailClosedDropTable_RejectsAnyInvalidEntryInList()
        {
            // Valid first entry, invalid second entry (probability > 1)
            string json = "[{\"item\":101,\"probability\":0.5,\"quantity\":1},{\"item\":102,\"probability\":1.5,\"quantity\":1}]";
            bool result = PropDropRules.TryParse(json, out var entries);
            Assert.IsFalse(result, "Entire drop table must fail closed when any entry is invalid.");
            Assert.IsNull(entries);
        }
    }
}
