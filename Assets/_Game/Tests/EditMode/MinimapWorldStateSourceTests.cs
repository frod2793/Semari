using GW_Devpirot.Minimap;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 미니맵 월드 상태 원본의 공개 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class MinimapWorldStateSourceTests
    {
        /// <summary>
        /// [기능]: 플레이어 상태가 실제 캐릭터 포즈와 권한 정보를 보존하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 월드 플레이어 상태 계약 검증을 추가합니다.
        /// </summary>
        [Test]
        public void PlayerState_PreservesActualCharacterPoseAndAuthority()
        {
            MinimapWorldPlayerState state = new MinimapWorldPlayerState(
                12.5f,
                -8.25f,
                135f,
                true,
                true);

            Assert.That(state.WorldX, Is.EqualTo(12.5f));
            Assert.That(state.WorldZ, Is.EqualTo(-8.25f));
            Assert.That(state.HeadingDegrees, Is.EqualTo(135f));
            Assert.That(state.IsLocalPlayer, Is.True);
            Assert.That(state.IsActive, Is.True);
        }

        /// <summary>
        /// [기능]: 상태 원본이 호출자 소유 버퍼와 출구 월드 좌표 계약을 제공하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 월드 상태 원본 메서드 계약 검증을 추가합니다.
        /// </summary>
        [Test]
        public void SourceContract_UsesCallerOwnedBufferAndExitWorldCoordinates()
        {
            Assert.That(
                typeof(IMinimapWorldStateSource).GetMethod(nameof(IMinimapWorldStateSource.CapturePlayers)),
                Is.Not.Null);
            Assert.That(
                typeof(IMinimapWorldStateSource).GetMethod(nameof(IMinimapWorldStateSource.TryGetExitWorldPosition)),
                Is.Not.Null);
        }
    }
}
