using System.Collections.Generic;
using GW_Devpirot.Network;
using GW_Devpirot.Systems;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 네트워크 씬 전환 완료 상태 정책의 씬별 판정 규칙을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class CoreRoundLifecyclePolicyTests
    {
        /// <summary>
        /// [기능]: 게임 씬 완료 시 인게임 상태 조합을 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 게임 씬 전환 완료 상태 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void TryResolveCompletion_GameScene_ReturnsInGameState()
        {
            bool resolved = NetworkSceneTransitionPolicy.TryResolveCompletion(2, 1, 2, out NetworkSceneCompletionState state);

            Assert.IsTrue(resolved);
            Assert.AreEqual(RoomPhase.InGame, state.RoomPhase);
            Assert.AreEqual(PlayerRoomState.SceneLoaded, state.PlayerRoomState);
            Assert.AreEqual(NetworkConnectionState.InGame, state.ConnectionState);
        }

        /// <summary>
        /// [기능]: 로비 씬 완료 시 대기방 상태 조합을 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로비 씬 전환 완료 상태 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void TryResolveCompletion_LobbyScene_ReturnsWaitingState()
        {
            bool resolved = NetworkSceneTransitionPolicy.TryResolveCompletion(1, 1, 2, out NetworkSceneCompletionState state);

            Assert.IsTrue(resolved);
            Assert.AreEqual(RoomPhase.Waiting, state.RoomPhase);
            Assert.AreEqual(PlayerRoomState.ProfileReady, state.PlayerRoomState);
            Assert.AreEqual(NetworkConnectionState.RoomWaiting, state.ConnectionState);
        }

        /// <summary>
        /// [기능]: 등록되지 않은 씬은 완료 상태로 판정하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미등록 씬 경계값 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void TryResolveCompletion_UnknownScene_ReturnsFalse()
        {
            bool resolved = NetworkSceneTransitionPolicy.TryResolveCompletion(3, 1, 2, out _);

            Assert.IsFalse(resolved);
        }

        /// <summary>
        /// [기능]: 로비와 게임 씬 인덱스가 같으면 완료 상태를 판정하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 씬 인덱스 구성의 모호성 방지 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void TryResolveCompletion_DuplicateConfiguredIndices_ReturnsFalse()
        {
            bool resolved = NetworkSceneTransitionPolicy.TryResolveCompletion(1, 1, 1, out _);

            Assert.IsFalse(resolved);
        }

        /// <summary>
        /// [기능]: 활성 플레이어와 준비 처리자 컬렉션이 모두 없으면 준비되지 않은 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미션 분배 준비 상태의 null 경계값 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_BothCollectionsAreNull_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(null, null);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 활성 플레이어 컬렉션만 없으면 준비되지 않은 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 활성 플레이어 null 경계값 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_ActivePlayersAreNull_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(null, new[] { 1 });

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 준비 처리자 컬렉션만 없으면 준비되지 않은 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 처리자 null 경계값 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_ReadyHandlersAreNull_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(new[] { 1 }, null);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 활성 플레이어와 준비 처리자가 비어 있으면 준비되지 않은 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빈 컬렉션 경계값 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_EmptyCollections_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(new int[0], new int[0]);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 일부 플레이어만 준비되면 준비되지 않은 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 부분 준비 상태 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_PartialReadyHandlers_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(new[] { 1, 2 }, new[] { 1 });

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 모든 플레이어가 순서와 무관하게 정확히 준비되면 준비된 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 순서 무관 전체 준비 상태 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_ExactUnorderedHandlers_ReturnsTrue()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(new[] { 1, 2, 3 }, new[] { 3, 1, 2 });

            Assert.IsTrue(result);
        }

        /// <summary>
        /// [기능]: 중복된 활성 플레이어 식별자를 하나로 축약해 준비 상태를 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 활성 플레이어 중복 식별자 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_DuplicateActivePlayerIds_ReturnsTrue()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(new[] { 1, 1, 2 }, new[] { 2, 1 });

            Assert.IsTrue(result);
        }

        /// <summary>
        /// [기능]: 활성 플레이어가 아닌 준비 처리자가 포함되면 준비되지 않은 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 추가 준비 처리자 식별자 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_ExtraReadyHandler_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(new[] { 1, 2 }, new[] { 1, 2, 3 });

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 버퍼 기반 준비 판정이 기존 내용을 제거하고 정확한 집합 일치를 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 재사용 버퍼의 초기 상태와 무관한 전원 준비 판정 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_DirtyReusableBuffers_ReturnsTrueAndReplacesContents()
        {
            HashSet<int> activeBuffer = new HashSet<int> { 99 };
            HashSet<int> readyBuffer = new HashSet<int> { 98 };

            bool result = MissionDistributionReadiness.AreAllPlayersReady(
                new List<int> { 1, 2, 3 },
                new List<int> { 3, 1, 2 },
                activeBuffer,
                readyBuffer);

            Assert.IsTrue(result);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, activeBuffer);
            CollectionAssert.AreEquivalent(new[] { 1, 2, 3 }, readyBuffer);
        }

        /// <summary>
        /// [기능]: 버퍼 기반 준비 판정이 일부 플레이어만 준비된 상태를 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 재사용 버퍼 경로의 부분 준비 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_ReusableBuffersWithPartialHandlers_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.AreAllPlayersReady(
                new List<int> { 1, 2 },
                new List<int> { 1 },
                new HashSet<int>(),
                new HashSet<int>());

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 버퍼 기반 준비 판정이 null 버퍼를 안전하게 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 재사용 버퍼 null 경계값 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void AreAllPlayersReady_NullReusableBuffer_ReturnsFalse()
        {
            bool nullActiveResult = MissionDistributionReadiness.AreAllPlayersReady(
                new List<int> { 1 },
                new List<int> { 1 },
                null,
                new HashSet<int>());
            bool nullReadyResult = MissionDistributionReadiness.AreAllPlayersReady(
                new List<int> { 1 },
                new List<int> { 1 },
                new HashSet<int>(),
                null);

            Assert.IsFalse(nullActiveResult);
            Assert.IsFalse(nullReadyResult);
        }

        /// <summary>
        /// [기능]: 자동 틱 진단이 같은 준비 실패를 반복 보고하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 동일 실패 원인 로그 중복 방지 정책 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ShouldReportFailure_SameAutomaticFailure_ReturnsFalse()
        {
            bool result = MissionDistributionReadiness.ShouldReportFailure(
                MissionDistributionReadinessFailure.PlayerObjectNotReady,
                MissionDistributionReadinessFailure.PlayerObjectNotReady,
                false);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 자동 틱 진단이 준비 실패 원인의 상태 전환을 보고하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실패 원인 변경 시 1회 보고 정책 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ShouldReportFailure_ChangedAutomaticFailure_ReturnsTrue()
        {
            bool result = MissionDistributionReadiness.ShouldReportFailure(
                MissionDistributionReadinessFailure.PlayerObjectNotReady,
                MissionDistributionReadinessFailure.MissionHandlerMissing,
                false);

            Assert.IsTrue(result);
        }

        /// <summary>
        /// [기능]: 공개 디버그 콜백의 명시적 요청은 동일 실패도 진단하도록 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 명시적 호출 실패의 반복 진단 정책 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ShouldReportFailure_ExplicitRequestWithSameFailure_ReturnsTrue()
        {
            bool result = MissionDistributionReadiness.ShouldReportFailure(
                MissionDistributionReadinessFailure.DuplicateHandler,
                MissionDistributionReadinessFailure.DuplicateHandler,
                true);

            Assert.IsTrue(result);
        }
    }
}
