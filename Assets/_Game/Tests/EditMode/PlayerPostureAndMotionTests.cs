using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using GW_Devpirot.Player;
using GW_Devpirot.UI;

namespace GW_Devpirot.Tests
{
    public class PlayerPostureAndMotionTests
    {
        [TestCase(0, false, true, false, true, true, 2)]
        [TestCase(2, false, true, false, true, true, 0)]
        [TestCase(0, false, false, true, true, true, 3)]
        [TestCase(3, false, false, true, true, true, 0)]
        [TestCase(3, false, false, true, true, false, 3)]
        [TestCase(0, false, true, false, false, true, 0)]
        [TestCase(2, true, false, false, true, true, 1)]
        public void PostureInput_RespectsToggleGroundingAndCeiling(int current, bool crouch,
            bool sit, bool prone, bool grounded, bool canRaise, int expected)
        {
            var type = typeof(PlayerMovementLogic).Assembly.GetType("GW_Devpirot.Player.PlayerPostureLogic");
            Assert.That(type, Is.Not.Null, "Posture input logic is missing.");
            var method = type.GetMethod("Resolve", BindingFlags.Public | BindingFlags.Static);
            var postureType = method.GetParameters()[0].ParameterType;
            object result = method.Invoke(null, new[] { Enum.ToObject(postureType, current), (object)crouch, sit, prone, grounded, canRaise });
            Assert.That(Convert.ToInt32(result), Is.EqualTo(expected));
        }

        [Test]
        public void WaitingRoom_HasPlayerFacingStartRejectionEvent()
        {
            Assert.That(typeof(RoomWaitingPanelViewModel).GetEvent("OnStartRejected"), Is.Not.Null);
        }

        [Test]
        public void Locomotion_UsesEditedClipsAndDedicatedSprint()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller");
            var tree = (BlendTree)controller.layers[0].stateMachine.states.First(s => s.state.name == "Locomotion").state.motion;
            Assert.That(tree.children.Length, Is.EqualTo(3), "Idle, walk and sprint need distinct motions.");
            Assert.That(tree.children.All(c => AssetDatabase.GetAssetPath(c.motion).EndsWith(".anim")), Is.True);
        }

        [TestCase("SitIdle")]
        [TestCase("ProneIdle")]
        [TestCase("ProneCrawl")]
        public void PostureMotion_IsEditableHumanoidClip(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/" + name + ".anim");
            Assert.That(clip, Is.Not.Null);
            Assert.That(clip.humanMotion, Is.True);
            Assert.That(clip.isLooping, Is.True);
            Assert.That(AnimationUtility.GetCurveBindings(clip).Length, Is.GreaterThan(20));
        }
    }
}
