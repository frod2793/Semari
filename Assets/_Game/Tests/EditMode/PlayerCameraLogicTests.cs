using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 플레이어 카메라의 회전 누적과 제한 계산을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerCameraLogicTests
    {
        #region 회전 테스트
        /// <summary>
        /// [기능]: 입력 델타와 감도에 따라 Pitch와 Yaw가 갱신되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기본 카메라 회전 계산 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void UpdateRotation_InputDelta_UpdatesPitchAndYaw()
        {
            var logic = new PlayerCameraLogic();
            float pitch = 10.0f;
            float yaw = 20.0f;

            logic.UpdateRotation(ref pitch, ref yaw, new Vector2(2.0f, 3.0f), 2.0f, 80.0f, -70.0f);

            Assert.AreEqual(4.0f, pitch, 0.0001f);
            Assert.AreEqual(24.0f, yaw, 0.0001f);
        }

        /// <summary>
        /// [기능]: 상하 입력이 Pitch 제한 범위를 넘지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Pitch 상한과 하한 테스트를 추가했습니다.
        /// </summary>
        [TestCase(-100.0f, 80.0f)]
        [TestCase(100.0f, -70.0f)]
        public void UpdateRotation_ExcessivePitch_ClampsToLimit(float inputY, float expectedPitch)
        {
            var logic = new PlayerCameraLogic();
            float pitch = 0.0f;
            float yaw = 0.0f;

            logic.UpdateRotation(ref pitch, ref yaw, new Vector2(0.0f, inputY), 1.0f, 80.0f, -70.0f);

            Assert.AreEqual(expectedPitch, pitch, 0.0001f);
        }

        /// <summary>
        /// [기능]: 180도 경계를 넘는 Yaw 차이가 최단 각도로 계산되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 각도 래핑 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CalculateRelativeYaw_WrappedAngles_UsesShortestDelta()
        {
            var logic = new PlayerCameraLogic();

            float result = logic.CalculateRelativeYaw(170.0f, -170.0f);

            Assert.AreEqual(20.0f, result, 0.0001f);
        }

        /// <summary>
        /// [기능]: 상대 Yaw가 머리 회전 제한을 넘지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 양방향 상대 회전 제한 테스트를 추가했습니다.
        /// </summary>
        [TestCase(0.0f, 120.0f, 90.0f)]
        [TestCase(0.0f, -120.0f, -90.0f)]
        public void CalculateRelativeYaw_OutsideLimit_Clamps(float bodyYaw, float targetYaw, float expected)
        {
            var logic = new PlayerCameraLogic();

            float result = logic.CalculateRelativeYaw(bodyYaw, targetYaw);

            Assert.AreEqual(expected, result, 0.0001f);
        }
        #endregion
    }
}
