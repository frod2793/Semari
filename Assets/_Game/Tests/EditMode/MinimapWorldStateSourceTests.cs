#if UNITY_EDITOR
using System.IO;
#endif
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
            var capturePlayers = typeof(IMinimapWorldStateSource).GetMethod(
                nameof(IMinimapWorldStateSource.CapturePlayers));
            Assert.That(capturePlayers, Is.Not.Null);
            Assert.That(capturePlayers.ReturnType, Is.EqualTo(typeof(int)));

            var captureParameters = capturePlayers.GetParameters();
            Assert.That(captureParameters, Has.Length.EqualTo(2));
            Assert.That(captureParameters[0].ParameterType, Is.EqualTo(typeof(MinimapWorldPlayerState[])));
            Assert.That(
                captureParameters[1].ParameterType,
                Is.EqualTo(typeof(MinimapWorldPlayerState).MakeByRefType()));
            Assert.That(captureParameters[1].IsOut, Is.True);

            var tryGetExitWorldPosition = typeof(IMinimapWorldStateSource).GetMethod(
                nameof(IMinimapWorldStateSource.TryGetExitWorldPosition));
            Assert.That(tryGetExitWorldPosition, Is.Not.Null);
            Assert.That(tryGetExitWorldPosition.ReturnType, Is.EqualTo(typeof(bool)));

            var exitParameters = tryGetExitWorldPosition.GetParameters();
            Assert.That(exitParameters, Has.Length.EqualTo(2));
            Assert.That(exitParameters[0].ParameterType, Is.EqualTo(typeof(float).MakeByRefType()));
            Assert.That(exitParameters[0].IsOut, Is.True);
            Assert.That(exitParameters[1].ParameterType, Is.EqualTo(typeof(float).MakeByRefType()));
            Assert.That(exitParameters[1].IsOut, Is.True);
        }

        /// <summary>
        /// [기능]: Fusion 상태 원본이 플레이어 정보 객체가 아닌 실제 캐릭터 객체를 조회하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: NetworkRunner PlayerObject 조회 계약을 추가합니다.
        /// </summary>
        [Test]
        public void FusionSource_ResolvesRunnerPlayerObjectInsteadOfPlayerInfoTransform()
        {
#if UNITY_EDITOR
            const string sourcePath =
                "Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs";
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("GetPlayerObject", source);
            StringAssert.DoesNotContain("playerInfo.transform.position", source);
            StringAssert.DoesNotContain("playerInfo.transform.eulerAngles", source);
#else
            Assert.Fail("이 계약은 Unity Editor에서 실행해야 합니다.");
#endif
        }

        /// <summary>
        /// [기능]: Fusion 상태 원본이 현재 Runner에서 생성된 플레이어 정보만 수집하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 복수 또는 이전 Runner의 동일 PlayerRef 혼입을 차단하는 계약을 추가합니다.
        /// </summary>
        [Test]
        public void FusionSource_SkipsPlayerInfoFromDifferentRunner()
        {
#if UNITY_EDITOR
            const string sourcePath =
                "Assets/_Game/Scripts/00_Systems/FusionMinimapWorldStateSource.cs";
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("playerInfo.Runner != runner", source);
#else
            Assert.Fail("이 계약은 Unity Editor에서 실행해야 합니다.");
#endif
        }
    }
}
