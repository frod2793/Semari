using GW_Devpirot.Player;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: PlayerInteractionStateLogic의 상호작용 상태 전이 및 250ms 타임 규칙을 검증하는 EditMode 테스트
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public sealed class PlayerInteractionStateLogicTests
    {
        [Test]
        public void GrabPress_To_250msWindup_Produces_AcquireNearest_And_HoldingState()
        {
            var state = new InteractionActionState(PlayerInteractionMode.Idle);
            var frameInput = new InteractionInputFrame(
                isGrabHeld: true, isGrabPressed: true, isGrabReleased: false,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            );

            // Step 1: Initial press -> enters GrabWindup
            var trans1 = PlayerInteractionStateLogic.Evaluate(state, frameInput, 0.1f);
            Assert.AreEqual(PlayerInteractionMode.GrabWindup, trans1.NextState.Mode);
            Assert.AreEqual(InteractionStateCommand.None, trans1.Command);

            // Step 2: Hold for remaining time (total 0.25s)
            var trans2 = PlayerInteractionStateLogic.Evaluate(trans1.NextState, new InteractionInputFrame(
                isGrabHeld: true, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            ), 0.15f);

            Assert.AreEqual(PlayerInteractionMode.Holding, trans2.NextState.Mode);
            Assert.AreEqual(InteractionStateCommand.AcquireNearest, trans2.Command);
        }

        [Test]
        public void EarlyGrabRelease_Before250ms_ReturnsToIdle_WithoutAcquire()
        {
            var state = new InteractionActionState(PlayerInteractionMode.Idle);
            var trans1 = PlayerInteractionStateLogic.Evaluate(state, new InteractionInputFrame(
                isGrabHeld: true, isGrabPressed: true, isGrabReleased: false,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            ), 0.1f);

            Assert.AreEqual(PlayerInteractionMode.GrabWindup, trans1.NextState.Mode);

            // Early release at 0.1s
            var trans2 = PlayerInteractionStateLogic.Evaluate(trans1.NextState, new InteractionInputFrame(
                isGrabHeld: false, isGrabPressed: false, isGrabReleased: true,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            ), 0.05f);

            Assert.AreEqual(PlayerInteractionMode.Idle, trans2.NextState.Mode);
            Assert.AreEqual(InteractionStateCommand.None, trans2.Command);
        }

        [Test]
        public void HoldingState_KickOrCrouch_Triggers_ReleaseHeld()
        {
            var state = new InteractionActionState(PlayerInteractionMode.Holding);

            // Kick during holding
            var transKick = PlayerInteractionStateLogic.Evaluate(state, new InteractionInputFrame(
                isGrabHeld: true, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: true, isKickPressed: true, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            ), 0.016f);

            Assert.AreEqual(InteractionStateCommand.ReleaseHeld, transKick.Command);

            // Crouch during holding
            var transCrouch = PlayerInteractionStateLogic.Evaluate(state, new InteractionInputFrame(
                isGrabHeld: true, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: true, isCrouchPressed: true, isCrouchReleased: false
            ), 0.016f);

            Assert.AreEqual(InteractionStateCommand.ReleaseHeld, transCrouch.Command);
        }

        [Test]
        public void CrouchHeld_TransitionsCorrectly_And_RestoresOnRelease()
        {
            var state = new InteractionActionState(PlayerInteractionMode.Idle);

            var transHeld = PlayerInteractionStateLogic.Evaluate(state, new InteractionInputFrame(
                isGrabHeld: false, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: true, isCrouchPressed: true, isCrouchReleased: false
            ), 0.016f);

            Assert.AreEqual(PlayerInteractionMode.Crouching, transHeld.NextState.Mode);
            Assert.IsTrue(transHeld.IsCrouching);

            var transReleased = PlayerInteractionStateLogic.Evaluate(transHeld.NextState, new InteractionInputFrame(
                isGrabHeld: false, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: true
            ), 0.016f);

            Assert.AreEqual(PlayerInteractionMode.Idle, transReleased.NextState.Mode);
            Assert.IsFalse(transReleased.IsCrouching);
        }

        [Test]
        public void Kick250msWindup_LocksMovement_And_EmitsApplyKick()
        {
            var state = new InteractionActionState(PlayerInteractionMode.Idle);

            var trans1 = PlayerInteractionStateLogic.Evaluate(state, new InteractionInputFrame(
                isGrabHeld: false, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: true, isKickPressed: true, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            ), 0.1f);

            Assert.AreEqual(PlayerInteractionMode.KickWindup, trans1.NextState.Mode);
            Assert.IsTrue(trans1.MovementLocked);
            Assert.AreEqual(InteractionStateCommand.None, trans1.Command);

            var trans2 = PlayerInteractionStateLogic.Evaluate(trans1.NextState, new InteractionInputFrame(
                isGrabHeld: false, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: true, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            ), 0.15f);

            Assert.AreEqual(PlayerInteractionMode.Idle, trans2.NextState.Mode);
            Assert.IsFalse(trans2.MovementLocked);
            Assert.AreEqual(InteractionStateCommand.ApplyKick, trans2.Command);
        }

        [Test]
        public void HoldingState_GrabReleased_Triggers_ReleaseHeld()
        {
            var state = new InteractionActionState(PlayerInteractionMode.Holding);
            var frameInput = new InteractionInputFrame(
                isGrabHeld: false, isGrabPressed: false, isGrabReleased: true,
                isKickHeld: false, isKickPressed: false, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            );

            var transition = PlayerInteractionStateLogic.Evaluate(state, frameInput, 0.016f);

            Assert.AreEqual(PlayerInteractionMode.Idle, transition.NextState.Mode);
            Assert.AreEqual(InteractionStateCommand.ReleaseHeld, transition.Command);
        }
    }
}
