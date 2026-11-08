using NUnit.Framework;
using Semari.Adapters.P2P.Protocol;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    /// <summary>
    /// [기능]: LevelLoadBarrier의 세대 분리(committedGen/pendingGen), 3인 고정 배열 SceneReady 집계,
    ///         호스트(전원 Ready) vs 클라이언트(로컬 Ready) LevelBegin/LobbyReturn 커밋 구분,
    ///         타임아웃·실패 세대 폐기 및 번호 재사용 금지, RetryCount 불변,
    ///         시뮬레이션 데이터(Playing만) vs 레벨 제어 데이터(Playing/Cleared/Aborted) 게이트,
    ///         u16 세대 소진 시 재매칭 신호를 검증하는 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelLoadBarrierTests
    {
        [Test]
        public void ReadyMaskTracksOnlyCurrentGeneration()
        {
            var barrier = new LevelLoadBarrier();
            barrier.SetActors(1, 2, 3);
            barrier.TryBeginHostLevelLoad(1, false, 0, out ushort generation, out _);
            Assert.AreEqual(0, barrier.ReadyMask);
            Assert.IsFalse(barrier.RecordSceneReady(1, (ushort)(generation + 1), BarrierSceneKind.Level));
            Assert.IsTrue(barrier.RecordSceneReady(1, generation, BarrierSceneKind.Level));
            Assert.IsTrue(barrier.RecordSceneReady(3, generation, BarrierSceneKind.Level));
            Assert.AreEqual(5, barrier.ReadyMask);
            Assert.IsFalse(barrier.IsComplete());
            barrier.AbortPendingBarrier();
            Assert.AreEqual(0, barrier.ReadyMask);
        }

        /// <summary>
        /// [기능]: 미점유 actor나 다른 gen·scene의 SceneReady는 무시되고, 호스트는 3명 전원 준비 완료 후에만 LevelBegin이 커밋되며,
        ///         시뮬레이션 데이터(Playing만)와 레벨 제어 데이터(Playing/Cleared/Aborted) 게이트가 구분 동작하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LevelLoadAndBegin_HostRequiresAllThreeReadyAndSeparatesSimVsControlDataGates()
        {
            LevelLoadBarrier barrier = new LevelLoadBarrier(20.0);
            barrier.SetActors(1, 2, 3);

            Assert.AreEqual(
                TransitionAcceptStatus.AcceptedNew,
                barrier.TryBeginHostLevelLoad(1, false, 10.0, out ushort gen1, out ushort retry1));
            Assert.AreEqual(1, gen1);
            Assert.AreEqual(0, retry1);
            Assert.AreEqual(0, barrier.CommittedGeneration);
            Assert.AreEqual(1, barrier.PendingGeneration);
            Assert.IsFalse(barrier.CanAcceptGameData(1, LevelPhase.Playing));
            Assert.IsFalse(barrier.CanAcceptLevelControlData(1, LevelPhase.Playing));

            // 동일 LevelLoad 재수신은 멱등
            Assert.AreEqual(
                TransitionAcceptStatus.AcceptedIdempotent,
                barrier.OnReceiveLevelLoad(1, 1, 0, 10.1));

            // 다른 세대(2), 다른 씬(Lobby), 미점유 actor(99) SceneReady는 무시
            Assert.IsFalse(barrier.RecordSceneReady(1, 2, BarrierSceneKind.Level));
            Assert.IsFalse(barrier.RecordSceneReady(1, 1, BarrierSceneKind.Lobby));
            Assert.IsFalse(barrier.RecordSceneReady(99, 1, BarrierSceneKind.Level));

            // 2명만 준비 완료 상태에서는 호스트 LevelBegin 커밋 불가
            Assert.IsTrue(barrier.RecordSceneReady(1, 1, BarrierSceneKind.Level));
            Assert.IsTrue(barrier.RecordSceneReady(2, 1, BarrierSceneKind.Level));
            Assert.IsFalse(barrier.IsComplete());
            Assert.AreEqual(TransitionAcceptStatus.Rejected, barrier.TryCommitLevelBegin(1));

            // 3번째 플레이어 준비 완료 -> 호스트 커밋 성공
            Assert.IsTrue(barrier.RecordSceneReady(3, 1, BarrierSceneKind.Level));
            Assert.IsTrue(barrier.IsComplete());
            Assert.AreEqual(TransitionAcceptStatus.AcceptedNew, barrier.TryCommitLevelBegin(1));
            Assert.AreEqual(1, barrier.CommittedGeneration);
            Assert.AreEqual(0, barrier.PendingGeneration);
            Assert.IsTrue(barrier.IsPlaying);

            // 중복 LevelBegin 수신은 호스트/클라이언트 모두 멱등(AcceptedIdempotent)
            Assert.AreEqual(TransitionAcceptStatus.AcceptedIdempotent, barrier.TryCommitLevelBegin(1));
            Assert.AreEqual(TransitionAcceptStatus.AcceptedIdempotent, barrier.TryCommitClientLevelBegin(1, 2));

            // 시뮬레이션 게임 데이터(Input/Snapshot)는 committedGen(1) && Playing 일 때만 수락
            Assert.IsTrue(barrier.CanAcceptGameData(1, LevelPhase.Playing));
            Assert.IsFalse(barrier.CanAcceptGameData(2, LevelPhase.Playing));
            Assert.IsFalse(barrier.CanAcceptGameData(1, LevelPhase.Cleared));
            Assert.IsFalse(barrier.CanAcceptGameData(1, LevelPhase.Aborted));
            Assert.IsFalse(barrier.CanAcceptGameData(1, LevelPhase.Loading));

            // 레벨 제어 데이터(LevelState/RequestRestart/RequestReturnToRoom/ResyncRequest)는 Playing·Cleared·Aborted에서 수락
            Assert.IsTrue(barrier.CanAcceptLevelControlData(1, LevelPhase.Playing));
            Assert.IsTrue(barrier.CanAcceptLevelControlData(1, LevelPhase.Cleared));
            Assert.IsTrue(barrier.CanAcceptLevelControlData(1, LevelPhase.Aborted));
            Assert.IsFalse(barrier.CanAcceptLevelControlData(2, LevelPhase.Cleared));
            Assert.IsFalse(barrier.CanAcceptLevelControlData(1, LevelPhase.Loading));
            Assert.IsFalse(barrier.CanAcceptLevelControlData(1, LevelPhase.Restarting));
        }

        /// <summary>
        /// [기능]: 클라이언트는 다른 피어 Ready 없이도 자신의 로컬 SceneReady 기록이 있으면 LevelBegin 및 LobbyReturn을 커밋할 수 있고,
        ///         로컬 SceneReady 전에는 거절되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ClientCommitPaths_RequireLocalActorReadyOnlyAndRejectBeforeLocalReady()
        {
            LevelLoadBarrier clientBarrier = new LevelLoadBarrier(20.0);
            clientBarrier.SetActors(1, 2, 3);

            // 1. 클라이언트 LevelLoad(gen=1) 수신
            Assert.AreEqual(
                TransitionAcceptStatus.AcceptedNew,
                clientBarrier.OnReceiveLevelLoad(1, 1, 0, 5.0));

            // 로컬 피어(actor=2)가 아직 SceneReady를 기록하지 않은 상태에서는 LevelBegin 거절
            Assert.AreEqual(TransitionAcceptStatus.Rejected, clientBarrier.TryCommitClientLevelBegin(1, 2));

            // 로컬 피어(actor=2)만 SceneReady 기록(호스트 1, 다른 클라이언트 3의 Ready는 클라이언트가 수신하지 않음)
            Assert.IsTrue(clientBarrier.RecordSceneReady(2, 1, BarrierSceneKind.Level));
            Assert.IsFalse(clientBarrier.IsComplete()); // 3명 전원은 아님
            Assert.AreEqual(TransitionAcceptStatus.Rejected, clientBarrier.TryCommitLevelBegin(1)); // 호스트 경로는 거절
            Assert.AreEqual(TransitionAcceptStatus.AcceptedNew, clientBarrier.TryCommitClientLevelBegin(1, 2)); // 클라이언트 경로는 수락
            Assert.AreEqual(1, clientBarrier.CommittedGeneration);
            Assert.IsTrue(clientBarrier.IsPlaying);

            // 2. 클라이언트 ReturnToRoom(gen=2) 수신
            Assert.AreEqual(
                TransitionAcceptStatus.AcceptedNew,
                clientBarrier.OnReceiveReturnToRoom(2, 30.0));

            // 로컬 로비 Ready 전에는 호스트/클라이언트 모두 로비 커밋 거절
            Assert.AreEqual(TransitionAcceptStatus.Rejected, clientBarrier.TryCommitLobbyReturn(2));
            Assert.AreEqual(TransitionAcceptStatus.Rejected, clientBarrier.TryCommitClientLobbyReturn(2, 2));

            // 로컬 피어(actor=2) 로비 SceneReady 기록 후 클라이언트 로비 커밋 성공 및 중복 멱등 확인
            Assert.IsTrue(clientBarrier.RecordSceneReady(2, 2, BarrierSceneKind.Lobby));
            Assert.AreEqual(TransitionAcceptStatus.AcceptedNew, clientBarrier.TryCommitClientLobbyReturn(2, 2));
            Assert.AreEqual(2, clientBarrier.CommittedGeneration);
            Assert.IsFalse(clientBarrier.IsPlaying);
            Assert.AreEqual(TransitionAcceptStatus.AcceptedIdempotent, clientBarrier.TryCommitClientLobbyReturn(2, 2));
        }

        /// <summary>
        /// [기능]: 다시하기(Restart) 중 20초 타임아웃 또는 SceneLoadFailed 발생 시 예정 세대를 폐기하고,
        ///         CommittedRetryCount는 불변으로 유지되며, 다음 발급 세대는 실패 세대를 절대 재사용하지 않는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TimeoutAndSceneLoadFailed_DoNotReuseFailedGenerationAndPreserveCommittedRetryCount()
        {
            LevelLoadBarrier barrier = new LevelLoadBarrier(20.0);
            barrier.SetActors(1, 2, 3);

            // 최초 레벨 로드(gen=1, retry=0) 커밋
            barrier.TryBeginHostLevelLoad(1, false, 0.0, out ushort gen1, out _);
            barrier.RecordSceneReady(1, gen1, BarrierSceneKind.Level);
            barrier.RecordSceneReady(2, gen1, BarrierSceneKind.Level);
            barrier.RecordSceneReady(3, gen1, BarrierSceneKind.Level);
            barrier.TryCommitLevelBegin(gen1);
            Assert.AreEqual(0, barrier.CommittedRetryCount);

            // 1차 다시하기 시도 -> gen=2, pendingRetry=1 발급 후 20초 타임아웃 발생
            Assert.AreEqual(
                TransitionAcceptStatus.AcceptedNew,
                barrier.TryBeginHostLevelLoad(1, true, 100.0, out ushort gen2, out ushort pendingRetry));
            Assert.AreEqual(2, gen2);
            Assert.AreEqual(1, pendingRetry);
            barrier.RecordSceneReady(1, gen2, BarrierSceneKind.Level);
            barrier.RecordSceneReady(2, gen2, BarrierSceneKind.Level);

            Assert.IsFalse(barrier.TryCheckTimeout(119.9, out _));
            Assert.IsTrue(barrier.TryCheckTimeout(120.0, out byte unreadyMask));
            Assert.AreEqual(0b100, unreadyMask); // 슬롯 2(actor 3) 미응답
            Assert.IsFalse(barrier.HasPending);
            Assert.IsFalse(barrier.IsPlaying);
            Assert.AreEqual(gen1, barrier.CommittedGeneration);
            Assert.AreEqual(0, barrier.CommittedRetryCount); // 확정 RetryCount 불변!
            // 재시작 장벽 타임아웃(AbortPendingBarrier) 직후 Aborted 단계에서 시뮬레이션 데이터는 차단하되 제어 데이터(종료/복귀/재동기화)는 수락해야 함
            Assert.IsFalse(barrier.CanAcceptGameData(gen1, LevelPhase.Aborted));
            Assert.IsTrue(barrier.CanAcceptLevelControlData(gen1, LevelPhase.Aborted));

            // 실패 복귀를 위한 로비 장벽 발급 시 gen=2가 아닌 새 세대(gen=3) 발급
            Assert.AreEqual(
                TransitionAcceptStatus.AcceptedNew,
                barrier.TryBeginHostReturnToRoom(120.1, out ushort lobbyGen));
            Assert.AreEqual(3, lobbyGen);
            Assert.AreEqual(BarrierSceneKind.Lobby, barrier.PendingScene);

            // 로비 장벽에서 Ready 미완료 시 호스트 커밋 거절, 3명 모두 Ready 후 커밋 성공
            Assert.AreEqual(TransitionAcceptStatus.Rejected, barrier.TryCommitLobbyReturn(lobbyGen));
            barrier.RecordSceneReady(1, lobbyGen, BarrierSceneKind.Lobby);
            barrier.RecordSceneReady(2, lobbyGen, BarrierSceneKind.Lobby);
            Assert.AreEqual(TransitionAcceptStatus.Rejected, barrier.TryCommitLobbyReturn(lobbyGen));
            barrier.RecordSceneReady(3, lobbyGen, BarrierSceneKind.Lobby);
            Assert.AreEqual(TransitionAcceptStatus.AcceptedNew, barrier.TryCommitLobbyReturn(lobbyGen));
            Assert.AreEqual(0, barrier.CommittedRetryCount);

            // 이후 레벨 로드 중 SceneLoadFailed 수신 시에도 실패 세대(4) 재사용 없이 다음 세대(5) 발급
            barrier.TryBeginHostLevelLoad(1, false, 200.0, out ushort gen4, out _);
            Assert.AreEqual(4, gen4);
            Assert.IsTrue(barrier.RecordSceneLoadFailed(2, gen4, BarrierSceneKind.Level));
            Assert.IsFalse(barrier.HasPending);

            barrier.TryBeginHostReturnToRoom(201.0, out ushort gen5);
            Assert.AreEqual(5, gen5);
        }

        /// <summary>
        /// [기능]: u16 세대 번호(65535)가 소진되었을 때 0으로 wrap하지 않고 GenerationExhausted(세션 종료·재매칭 신호)를 반환하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void IssueGeneration_WhenU16MaxReached_SignalsExhaustedWithoutWrap()
        {
            LevelLoadBarrier barrier = new LevelLoadBarrier(20.0);
            barrier.SetActors(1, 2, 3);
            barrier.SeedMaxIssuedGeneration(65534);

            // 65535까지는 정상 발급
            Assert.AreEqual(
                TransitionAcceptStatus.AcceptedNew,
                barrier.TryBeginHostLevelLoad(1, false, 0.0, out ushort lastValidGen, out _));
            Assert.AreEqual(65535, lastValidGen);
            barrier.AbortPendingBarrier();

            // 다음 발급 시도 시 wrap(0) 금지 및 GenerationExhausted 반환
            Assert.AreEqual(
                TransitionAcceptStatus.GenerationExhausted,
                barrier.TryBeginHostLevelLoad(1, true, 1.0, out ushort exhaustedGen, out _));
            Assert.AreEqual(0, exhaustedGen);
            Assert.IsTrue(barrier.IsGenerationExhausted);
            Assert.IsFalse(barrier.CanAcceptGameData(65535, LevelPhase.Playing));
        }
    }
}
