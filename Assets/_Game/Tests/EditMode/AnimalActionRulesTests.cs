using NUnit.Framework;
using Semari.Core.Domain;
namespace Semari.Tests.EditMode
{
    public sealed class AnimalActionRulesTests
    {
        [Test]
        public void PriorityEdgesDurationCancelAndCrawl_AreDeterministic()
        {
            var s = new AnimalActionState(); s.Tick(96, true, 0, 1, .5);
            Assert.AreEqual(AnimalActionKind.Kick,s.Kind); Assert.AreEqual(1,AnimalActionRules.Sequence(s.Flags));
            s.Tick(64,true,.1,1,.5); Assert.AreEqual(AnimalActionKind.Kick,s.Kind);
            s.Tick(64,true,1.1,1,.5); Assert.AreEqual(AnimalActionKind.None,s.Kind,"중간 누름 큐잉 금지");
            s.Tick(128,true,1.2,1,.5); Assert.AreEqual(AnimalActionKind.Crawl,s.Kind);
            s.Tick(128,false,1.3,1,.5); Assert.AreEqual(AnimalActionKind.None,s.Kind);
            s.Tick(0,true,1.4,1,.5); s.Tick(64,true,1.5,1,.5); Assert.AreEqual(AnimalActionKind.Punch,s.Kind);
            Assert.AreEqual(AnimalActionKind.Punch,AnimalActionRules.Kind(s.Flags));
        }
        [Test]
        public void SequenceWrapsAndBlockedHeldDoesNotQueue()
        {
            var state = new AnimalActionState();
            for (int i = 0; i < 9; i++)
            {
                state.Tick(0, true, i * 2, .1, .1);
                state.Tick(32, true, i * 2, .1, .1);
                Assert.AreEqual((i + 1) & 7, AnimalActionRules.Sequence(state.Flags));
            }
            state.Tick(0, false, 20, .1, .1); state.Tick(64, false, 21, .1, .1);
            state.Tick(64, true, 22, .1, .1); Assert.AreEqual(AnimalActionKind.None, state.Kind);
        }
        [Test]
        public void JumpInteractRidingAndAir_PreventAction()
        {
            Assert.IsTrue(AnimalActionRules.CanStart(true,true,false,false,false));
            Assert.IsFalse(AnimalActionRules.CanStart(false,true,false,false,false));
            Assert.IsFalse(AnimalActionRules.CanStart(true,false,false,false,false));
            Assert.IsFalse(AnimalActionRules.CanStart(true,true,true,false,false));
            Assert.IsFalse(AnimalActionRules.CanStart(true,true,false,true,false));
            Assert.IsFalse(AnimalActionRules.CanStart(true,true,false,false,true));
            Assert.IsFalse(AnimalActionRules.CanPunch(false,true,true,false));
            Assert.IsFalse(AnimalActionRules.CanPunch(true,true,true,true));
            Assert.IsTrue(AnimalActionRules.CanPunch(true,true,true,false));
        }
    }
}
