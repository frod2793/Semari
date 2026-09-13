using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 플레이어 이동 POCO의 속도, 중력, 회전 및 자세 계산 경계를 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerMovementLogicTests
    {
        #region 수평 이동 테스트
        /// <summary>
        /// [기능]: 이동 입력이 없을 때 수평 속도가 0인지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 무입력 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CalculateHorizontalVelocity_NoInput_ReturnsZero()
        {
            var logic = new PlayerMovementLogic();

            Vector3 result = logic.CalculateHorizontalVelocity(Vector2.zero, Quaternion.identity, 4.0f);

            Assert.AreEqual(Vector3.zero, result);
        }

        /// <summary>
        /// [기능]: 대각선 이동도 설정 속도를 초과하지 않도록 정규화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 대각선 속도 증가 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CalculateHorizontalVelocity_DiagonalInput_PreservesConfiguredSpeed()
        {
            var logic = new PlayerMovementLogic();

            Vector3 result = logic.CalculateHorizontalVelocity(Vector2.one, Quaternion.identity, 4.0f);

            Assert.AreEqual(4.0f, result.magnitude, 0.0001f);
            Assert.AreEqual(0.0f, result.y, 0.0001f);
        }

        /// <summary>
        /// [기능]: 일반·질주·웅크리기 상태별 이동 속도 우선순위를 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 웅크리기가 질주보다 우선하는 정책을 고정했습니다.
        /// </summary>
        [TestCase(false, false, 4.0f)]
        [TestCase(true, false, 7.0f)]
        [TestCase(false, true, 2.0f)]
        [TestCase(true, true, 2.0f)]
        public void CalculateMoveSpeed_StateCombination_ReturnsExpectedSpeed(bool isSprinting, bool isCrouching, float expected)
        {
            var logic = new PlayerMovementLogic();

            float result = logic.CalculateMoveSpeed(4.0f, 7.0f, isSprinting, isCrouching);

            Assert.AreEqual(expected, result, 0.0001f);
        }
        #endregion

        #region 수직 이동 테스트
        /// <summary>
        /// [기능]: 점프 높이와 중력으로부터 올바른 초기 수직 속도를 계산하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 점프 속도 공식 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CalculateJumpVelocity_ValidGravity_ReturnsPhysicsVelocity()
        {
            var logic = new PlayerMovementLogic();

            float result = logic.CalculateJumpVelocity(1.0f, -15.0f);

            Assert.AreEqual(Mathf.Sqrt(30.0f), result, 0.0001f);
        }

        /// <summary>
        /// [기능]: 접지 중 하강 속도는 고정되고 공중에서는 중력이 누적되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 접지와 공중 중력 분기 테스트를 추가했습니다.
        /// </summary>
        [TestCase(-3.0f, -15.0f, true, 0.02f, -2.0f)]
        [TestCase(2.0f, -10.0f, false, 0.1f, 1.0f)]
        public void ApplyGravity_State_ReturnsExpectedVelocity(float currentVelocity, float gravity, bool isGrounded, float deltaTime, float expected)
        {
            var logic = new PlayerMovementLogic();

            float result = logic.ApplyGravity(currentVelocity, gravity, isGrounded, deltaTime);

            Assert.AreEqual(expected, result, 0.0001f);
        }
        #endregion

        #region 회전 및 상호작용 테스트
        /// <summary>
        /// [기능]: 머리 회전이 제한 범위를 넘을 때만 몸통 목표 각도를 보정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 회전 경계 안팎 테스트를 추가했습니다.
        /// </summary>
        [TestCase(0.0f, 45.0f, 90.0f, 0.0f)]
        [TestCase(0.0f, 180.0f, 90.0f, 90.0f)]
        public void CalculateBodyRotation_HeadYaw_ReturnsClampedBodyYaw(float currentBodyYaw, float headYaw, float maxDegrees, float expected)
        {
            var logic = new PlayerMovementLogic();

            float result = logic.CalculateBodyRotation(currentBodyYaw, headYaw, maxDegrees);

            Assert.AreEqual(expected, result, 0.0001f);
        }

        /// <summary>
        /// [기능]: 중력 배율이 낮더라도 밀기 힘 계산의 최소 분모가 보장되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 0 중력 입력의 무한대 방지 테스트를 추가했습니다.
        /// </summary>
        [TestCase(2.0f, 2.0f, 1.0f)]
        [TestCase(2.0f, 0.0f, 20.0f)]
        public void CalculatePushPower_GravityScale_UsesMinimumDivisor(float basePower, float gravityScale, float expected)
        {
            var logic = new PlayerMovementLogic();

            float result = logic.CalculatePushPower(basePower, gravityScale);

            Assert.AreEqual(expected, result, 0.0001f);
        }

        /// <summary>
        /// [기능]: 웅크리기 상태에 맞는 콜라이더 높이와 중심점을 계산하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자세별 콜라이더 치수 테스트를 추가했습니다.
        /// </summary>
        [TestCase(false, 1.8f, 0.9f)]
        [TestCase(true, 0.9f, 0.45f)]
        public void CalculateCrouchDimensions_State_ReturnsExpectedDimensions(bool isCrouching, float expectedHeight, float expectedCenterY)
        {
            var logic = new PlayerMovementLogic();

            (float height, Vector3 center) result = logic.CalculateCrouchDimensions(isCrouching);

            Assert.AreEqual(expectedHeight, result.height, 0.0001f);
            Assert.AreEqual(expectedCenterY, result.center.y, 0.0001f);
        }

        /// <summary>
        /// [기능]: 웅크리기 해제 시 즉시 질주/기본 이동 속도로 복원되는지 검증합니다.
        /// </summary>
        [Test]
        public void CrouchState_OverridesSprintSpeed_Immediately()
        {
            var logic = new PlayerMovementLogic();
            float speedWhenSprintingAndCrouching = logic.CalculateMoveSpeed(4.0f, 7.0f, isSprinting: true, isCrouching: true);
            Assert.AreEqual(2.0f, speedWhenSprintingAndCrouching, 0.0001f);

            float speedWhenCrouchReleased = logic.CalculateMoveSpeed(4.0f, 7.0f, isSprinting: true, isCrouching: false);
            Assert.AreEqual(7.0f, speedWhenCrouchReleased, 0.0001f);
        }

        /// <summary>
        /// [기능]: 외부 속도가 지면/공중 감쇠율에 따라 0으로 점진 감쇠되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-09-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 외부 속도 감쇠 단위 테스트 추가 (M1 ID 04)
        /// </summary>
        [Test]
        public void DecayExternalVelocity_GroundedAndAir_DecaysTowardZero()
        {
            var logic = new PlayerMovementLogic();
            Vector3 initial = new Vector3(5f, 0f, 0f);

            // Ground decay: rate 10f, dt 0.1s -> decays by 1.0f -> magnitude 4.0f
            Vector3 groundDecayed = logic.DecayExternalVelocity(initial, isGrounded: true, deltaTime: 0.1f, groundDecayRate: 10f, airDecayRate: 2f);
            Assert.AreEqual(4.0f, groundDecayed.x, 0.0001f);

            // Air decay: rate 2f, dt 0.1s -> decays by 0.2f -> magnitude 4.8f
            Vector3 airDecayed = logic.DecayExternalVelocity(initial, isGrounded: false, deltaTime: 0.1f, groundDecayRate: 10f, airDecayRate: 2f);
            Assert.AreEqual(4.8f, airDecayed.x, 0.0001f);

            // Small magnitude clamps to zero
            Vector3 tiny = new Vector3(0.001f, 0f, 0f);
            Vector3 zeroClamped = logic.DecayExternalVelocity(tiny, isGrounded: true, deltaTime: 1f);
            Assert.AreEqual(Vector3.zero, zeroClamped);
        }

        private class MockGravityObject : IGravityObject
        {
            public float GravityScale { get; set; } = 1.0f;
            public bool UseFixedGravity { get; set; } = false;
            public float FixedGravityValue { get; set; } = -9.81f;
            public float CurrentGravity { get; set; } = -9.81f;
            public void SetGravityScale(float scale) => GravityScale = scale;
        }

        /// <summary>
        /// [기능]: 고정 중력(UseFixedGravity) 사용 시 기준 중력 대비 배수로 환산되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-09-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 고정 중력 배수 환산 단위 테스트 추가 (M1 ID 14)
        /// </summary>
        [Test]
        public void CalculateEffectiveGravityScale_FixedGravity_ConvertsToRatio()
        {
            var logic = new PlayerMovementLogic();

            // 1. 일반 중력 오브젝트 (GravityScale 직접 반환)
            var normalObj = new MockGravityObject { UseFixedGravity = false, GravityScale = 0.5f };
            Assert.AreEqual(0.5f, logic.CalculateEffectiveGravityScale(normalObj, 9.81f), 0.0001f);

            // 2. 고정 중력 오브젝트 (-4.905f를 기준 9.81f로 환산 -> 0.5f)
            var fixedObj = new MockGravityObject { UseFixedGravity = true, FixedGravityValue = -4.905f };
            Assert.AreEqual(0.5f, logic.CalculateEffectiveGravityScale(fixedObj, 9.81f), 0.0001f);

            // 3. Null 오브젝트 기본값 -> 1.0f
            Assert.AreEqual(1.0f, logic.CalculateEffectiveGravityScale(null, 9.81f), 0.0001f);
        }
        #endregion
    }
}
