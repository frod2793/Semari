using System.Collections.Generic;
using GW_Devpirot.Props;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: StandardDoorProximityRules 문 근접 판정 및 비트마스크 동기화 정책 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class StandardDoorProximityRulesTests
    {
        /// <summary>
        /// [기능]: 플레이어가 개방 거리 기준(3m, 제곱거리 9m²)에 정확히 위치할 때 문이 개방 비트로 설정되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_PlayerExactlyThreeMetersAway_OpensDoor()
        {
            var distances = new float?[] { 9.0f }; // 3m squared = 9m^2
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(1u, openMask);
        }

        /// <summary>
        /// [기능]: 범위 안에 플레이어가 있는 문(거리 2m, openDistance 3m)이 개방 비트로 계산되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_OnePlayerInRange_OpensDoor()
        {
            var distances = new float?[] { 4.0f }; // 2m squared = 4m^2
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(1u, openMask);
        }

        /// <summary>
        /// [기능]: 모든 플레이어가 범위 외부에 있는 경우 모든 문이 닫힘(비트 0) 상태로 계산되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_AllPlayersOutOfRange_ClosesDoor()
        {
            var distances = new float?[] { 10.0f, 16.0f }; // 3.16m, 4m away (openDistance = 3m, sq = 9m^2)
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(0u, openMask);
        }

        /// <summary>
        /// [기능]: 문 주변에 감지된 플레이어가 없는 경우(null 항목) 모든 문 비트가 0으로 닫히는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_NoPlayers_ClosesAllDoors()
        {
            var distances = new float?[] { null, null };
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(0u, openMask);
        }

        /// <summary>
        /// [기능]: 여러 문이 존재하는 경우 범위 내 포함 여부에 따라 독립적인 비트(예: 문 0과 문 2)가 올바르게 설정되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_IndependentDoors_SetIndependentBits()
        {
            // door 0: 4m^2 (2m <= 3m -> open, bit 0)
            // door 1: 16m^2 (4m > 3m -> closed, bit 1)
            // door 2: 1m^2 (1m <= 3m -> open, bit 2)
            var distances = new float?[] { 4.0f, 16.0f, 1.0f };
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(5u, openMask); // (1u << 0) | (1u << 2) = 5
        }

        /// <summary>
        /// [기능]: 최대 용량인 32개의 문이 존재할 때 최상위 비트(bit 31)까지 정상 지원되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_ThirtyTwoDoors_SupportsHighestBit()
        {
            var distances = new float?[StandardDoorProximityRules.MaxDoorCount];
            distances[31] = 1.0f; // bit 31 = open

            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(1u << 31, openMask);
        }

        /// <summary>
        /// [기능]: 문 개수가 최대 지원 수량(32개)을 초과(33개)한 경우 실패 및 정확한 용량 초과 에러 메시지를 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_ThirtyThreeDoors_ReturnsCapacityError()
        {
            var distances = new float?[StandardDoorProximityRules.MaxDoorCount + 1];
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsFalse(success);
            Assert.AreEqual(0u, openMask);
            Assert.AreEqual("일반문 설정 수가 최대 지원 수량(32개)을 초과했습니다.", error);
        }

        /// <summary>
        /// [기능]: 일부 문에 감지 데이터가 없는 경우(null 항목) 해당 비트는 닫힌 채로 두고 타 문 비트는 정상 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_NullDoorEntry_LeavesBitClosedAndKeepsOtherDoor()
        {
            // door 0: null (closed)
            // door 1: 4.0f (open, bit 1)
            var distances = new float?[] { null, 4.0f };
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(2u, openMask); // 1u << 1
        }

        /// <summary>
        /// [기능]: 거리 목록이 null인 경우 실패하고 필수 목록 에러 메시지를 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_NullList_ReturnsError()
        {
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                null,
                3.0f,
                out uint openMask,
                out string error);

            Assert.IsFalse(success);
            Assert.AreEqual(0u, openMask);
            Assert.AreEqual("일반문 거리 목록이 필요합니다.", error);
        }

        /// <summary>
        /// [기능]: openDistance가 MinimumOpenDistance(0.1f)보다 작은 경우 최소 거리 0.1f로 안전 클램핑되어 판정되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryCalculateOpenMask_OpenDistanceLessThanMinimum_ClampsToMinimumDistance()
        {
            // openDistance = 0.05f (< 0.1f -> safeDistance = 0.1f, safeDistanceSquared = 0.01f)
            // door 0: 0.005f (<= 0.01f -> open, bit 0)
            // door 1: 0.02f (> 0.01f -> closed, bit 1)
            var distances = new float?[] { 0.005f, 0.02f };
            bool success = StandardDoorProximityRules.TryCalculateOpenMask(
                distances,
                0.05f,
                out uint openMask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(1u, openMask);
        }

        /// <summary>
        /// [기능]: 서버 권위 보유 여부 및 비트마스크 변경 유무에 따른 ShouldWriteNetworkMask 쓰기 제어를 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(true, 0u, 1u, ExpectedResult = true)]
        [TestCase(true, 1u, 1u, ExpectedResult = false)]
        [TestCase(false, 0u, 1u, ExpectedResult = false)]
        [TestCase(false, 1u, 1u, ExpectedResult = false)]
        public bool ShouldWriteNetworkMask_AuthorityAndChangeControlWrite(bool hasAuthority, uint currentMask, uint calculatedMask)
        {
            return StandardDoorProximityRules.ShouldWriteNetworkMask(hasAuthority, currentMask, calculatedMask);
        }
    }
}
