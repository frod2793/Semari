using GW_Devpirot.Network;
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
            Assert.AreEqual(NetworkConnectionState.InGame, state.NetworkConnectionState);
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
            Assert.AreEqual(NetworkConnectionState.RoomWaiting, state.NetworkConnectionState);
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
    }
}
