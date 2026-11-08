using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: SessionCoordinator의 상태 전이와 중복 진입 게이트를 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SessionCoordinatorTests
    {
        /// <summary>
        /// [기능]: Offline에서 TryBeginConnect는 true를 반환하고 Connecting·전환 중 상태가 된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginConnect_FromOffline_EntersConnecting()
        {
            SessionCoordinator coordinator = new SessionCoordinator();

            bool isAccepted = coordinator.TryBeginConnect();

            Assert.IsTrue(isAccepted);
            Assert.AreEqual(SessionPhase.Connecting, coordinator.Phase);
            Assert.IsTrue(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: 전환 중에는 두 번째 TryBeginConnect가 거절된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginConnect_WhileTransitioning_IsRejected()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();

            bool isAccepted = coordinator.TryBeginConnect();

            Assert.IsFalse(isAccepted);
        }

        /// <summary>
        /// [기능]: CompleteConnect(true)는 InRoom, CompleteConnect(false)는 Offline으로 돌아가며 PhaseChanged를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CompleteConnect_SuccessEntersInRoom_FailureReturnsOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            SessionPhase lastPhase = SessionPhase.Offline;
            coordinator.PhaseChanged += phase => lastPhase = phase;

            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
            Assert.AreEqual(SessionPhase.InRoom, lastPhase);
            Assert.IsFalse(coordinator.IsTransitioning);

            coordinator.TryBeginLeave();
            coordinator.CompleteLeave();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(false);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.AreEqual(SessionPhase.Offline, lastPhase);
        }

        /// <summary>
        /// [기능]: Offline에서는 TryBeginLeave가 거절되고 InRoom에서는 수락되며, 나가는 중 두 번째 요청은 거절된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginLeave_OnlyWhenNotOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            Assert.IsFalse(coordinator.TryBeginLeave());

            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);

            Assert.IsTrue(coordinator.TryBeginLeave());
            Assert.IsTrue(coordinator.IsTransitioning);
            Assert.IsFalse(coordinator.TryBeginLeave());
        }

        /// <summary>
        /// [기능]: ForceOffline은 어떤 상태에서도 Offline·비전환으로 되돌리며 이미 Offline이면 이벤트를 내지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ForceOffline_ResetsFromAnyState_NoEventWhenAlreadyOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            int eventCount = 0;
            coordinator.PhaseChanged += _ => eventCount++;

            coordinator.ForceOffline();
            Assert.AreEqual(0, eventCount);

            coordinator.TryBeginConnect();
            coordinator.ForceOffline();

            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
            Assert.AreEqual(2, eventCount);
        }
        [Test]
        public void ReturnToRoom_InLevelOnlyAndNotLeaving_IsIdempotent()
        {
            var coordinator = new SessionCoordinator();
            coordinator.ReturnToRoom();
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            coordinator.CompleteConnect(true);
            coordinator.EnterLevel();
            int changes = 0;
            coordinator.PhaseChanged += _ => changes++;
            coordinator.ReturnToRoom();
            coordinator.ReturnToRoom();
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
            Assert.AreEqual(1, changes);
            coordinator.EnterLevel();
            coordinator.TryBeginLeave();
            coordinator.ReturnToRoom();
            Assert.AreEqual(SessionPhase.InLevel, coordinator.Phase);
            Assert.IsTrue(coordinator.IsTransitioning);
        }
    }
}
