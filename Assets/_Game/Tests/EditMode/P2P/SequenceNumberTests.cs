using NUnit.Framework;
using Semari.Adapters.P2P.Wire;

namespace Semari.Tests.EditMode.P2P
{
    /// <summary>
    /// [기능]: SequenceNumber의 u16 serial 산술(65535 -> 0 wrap, 동일값 false, 반링 경계) 및 채널별 송수신 카운터 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SequenceNumberTests
    {
        /// <summary>
        /// [기능]: 동일한 시퀀스 번호에 대해 IsNewer가 항상 false를 반환하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void IsNewer_IdenticalValues_ReturnsFalse()
        {
            Assert.IsFalse(SequenceNumber.IsNewer(0, 0));
            Assert.IsFalse(SequenceNumber.IsNewer(1, 1));
            Assert.IsFalse(SequenceNumber.IsNewer(32768, 32768));
            Assert.IsFalse(SequenceNumber.IsNewer(ushort.MaxValue, ushort.MaxValue));
        }

        /// <summary>
        /// [기능]: 65535 -> 0 wrap-around 구간과 반링(32767 vs 32768) 경계에서 IsNewer가 정확히 판정하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void IsNewer_WrapAroundAndHalfRingBoundary_HandledCorrectly()
        {
            // 일반 증가
            Assert.IsTrue(SequenceNumber.IsNewer(10, 9));
            Assert.IsFalse(SequenceNumber.IsNewer(9, 10));

            // 65535 -> 0 wrap-around
            Assert.IsTrue(SequenceNumber.IsNewer(0, 65535));
            Assert.IsFalse(SequenceNumber.IsNewer(65535, 0));
            Assert.IsTrue(SequenceNumber.IsNewer(5, 65530));
            Assert.IsFalse(SequenceNumber.IsNewer(65530, 5));

            // 반링(HalfRing = 32768) 경계: +32767은 newer, +32768 이상은 older
            Assert.IsTrue(SequenceNumber.IsNewer(32767, 0));
            Assert.IsFalse(SequenceNumber.IsNewer(32768, 0));
        }

        /// <summary>
        /// [기능]: ctrl 및 state 채널 송신 카운터가 독립적으로 증가하고 state latest-wins가 wrap 구간에서도 동작하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ChannelCountersAndStateLatestWins_WrapAround_WorksIndependently()
        {
            SequenceNumber seq = new SequenceNumber();

            Assert.AreEqual(0, seq.NextSend(WireChannel.Ctrl));
            Assert.AreEqual(1, seq.NextSend(WireChannel.Ctrl));
            Assert.AreEqual(0, seq.NextSend(WireChannel.State));

            Assert.IsTrue(seq.TryAcceptState(65534));
            Assert.IsTrue(seq.TryAcceptState(65535));
            Assert.IsFalse(seq.TryAcceptState(65535)); // 중복 거절
            Assert.IsFalse(seq.TryAcceptState(65534)); // 역전 거절
            Assert.IsTrue(seq.TryAcceptState(0));      // 65535 -> 0 wrap 수락
            Assert.IsTrue(seq.TryAcceptState(2));
            Assert.IsFalse(seq.TryAcceptState(1));     // 이미 2를 수락했으므로 1 폐기
        }
    }
}
