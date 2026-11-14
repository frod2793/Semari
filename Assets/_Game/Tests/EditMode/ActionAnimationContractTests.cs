#if UNITY_EDITOR
using System.Linq;
using NUnit.Framework;
using Semari.Adapters.Input;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
namespace Semari.Tests.EditMode
{
    /// <summary>[기능]: 액션의 실제 자산 및 기존 wire byte 계약을 검사한다. [작성자]: 윤승종</summary>
    public sealed class ActionAnimationContractTests
    {
        [TestCase("Dog")][TestCase("Cat")][TestCase("Hamster")]
        public void ActionsUseAnimalAvatarLoopAndOverride(string animal)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_" + animal + ".prefab");
            var animator = prefab.GetComponentInChildren<Animator>();
            var controller = animator.runtimeAnimatorController as AnimatorOverrideController;
            Assert.IsNotNull(controller); Assert.IsFalse(animator.applyRootMotion);
            var common = controller.runtimeAnimatorController as AnimatorController;
            foreach (string action in new[] { "Kick", "Punch", "Crawl" })
            {
                var state = common.layers[0].stateMachine.states.Single(s => s.state.name == action).state;
                var clip = controller[(AnimationClip)state.motion];
                Assert.That(clip.name, Does.EndWith("_" + animal));
                Assert.IsTrue(clip.humanMotion); Assert.Greater(clip.length, .1f);
                Assert.AreEqual(action == "Crawl", clip.isLooping);
                var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                Assert.AreEqual(animator.avatar, importer.sourceAvatar); Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
                Assert.IsTrue(importer.clipAnimations[0].lockRootRotation);
                Assert.IsTrue(state.transitions.All(t => t.orderedInterruption));
            }
        }
        [Test]
        public void AllTransitions_PreserveOrderedInterruption()
        {
            var common = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Game/Art/Characters/Controllers/Semari_Animal.controller");
            foreach (var layer in common.layers) { AssertOrdered(layer.stateMachine); }
        }
        private static void AssertOrdered(AnimatorStateMachine machine)
        {
            foreach (var transition in machine.anyStateTransitions) { Assert.IsTrue(transition.orderedInterruption, machine.name + " AnyState"); }
            foreach (var child in machine.states)
                foreach (var transition in child.state.transitions) { Assert.IsTrue(transition.orderedInterruption, child.state.name); }
            foreach (var child in machine.stateMachines) { AssertOrdered(child.stateMachine); }
        }
        [Test]
        public void ShortActionTapSurvivesThirtyHzAndKeepsExistingBytes()
        {
            var stream = new SemariInputStream(); var bytes = new byte[InputFrame.PacketTotalByteSize];
            stream.ObserveButtons(0, AnimalActionRules.PunchBit); stream.ObserveButtons(0);
            Assert.IsTrue(stream.TryWrite(bytes, 1, 0, 0, 0)); Assert.AreEqual(38, bytes.Length);
            Assert.AreEqual(AnimalActionRules.PunchBit, bytes[34]);
            Assert.IsTrue(stream.TryWrite(bytes, 1, 0, 0, 0)); Assert.AreEqual(0, bytes[34]);
            var source = EntityRecord.CreateFromFloats(101, 248, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0);
            var buffer = new byte[EntityRecord.ByteSize]; var writer = new WireWriter(buffer, 0, buffer.Length);
            Assert.IsTrue(source.TryWrite(ref writer)); Assert.AreEqual(29, buffer.Length);
            var reader = new WireReader(buffer); Assert.IsTrue(EntityRecord.TryRead(ref reader, out var received));
            Assert.AreEqual(source.Flags, received.Flags); Assert.AreEqual(AnimalActionKind.Crawl, AnimalActionRules.Kind(received.Flags));
        }
    }
}
#endif
