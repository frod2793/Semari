using NUnit.Framework;
using Semari.Adapters.P2P.Protocol;

namespace Semari.Tests.EditMode.P2P
{
    /// <summary>
    /// [기능]: PeerHandshake의 actor/sender·token·compat 일치 검증 및 PeerParseErrorWindow(10회/10초) 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PeerHandshakeTests
    {
        /// <summary>
        /// [기능]: actor, token, compat가 모두 기대값과 일치할 때만 Accept를 반환하고 하나라도 다르면 해당 사유로 Reject하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Validate_ActorTokenCompatChecks_ReturnsExpectedResult()
        {
            const int expectedActor = 2;
            const ulong expectedToken = 0x9988776655443322ul;
            const uint expectedCompat = 0x00010001u;

            HandshakeResult ok = PeerHandshake.Validate(
                expectedActor,
                expectedActor,
                expectedToken,
                expectedToken,
                expectedCompat,
                expectedCompat);
            Assert.IsTrue(ok.IsAccepted);
            Assert.AreEqual(HandshakeRejectReason.None, ok.RejectReason);

            // actor 불일치 또는 0 이하
            HandshakeResult badActor = PeerHandshake.Validate(
                3,
                expectedActor,
                expectedToken,
                expectedToken,
                expectedCompat,
                expectedCompat);
            Assert.IsFalse(badActor.IsAccepted);
            Assert.AreEqual(HandshakeRejectReason.ActorMismatch, badActor.RejectReason);

            HandshakeResult zeroActor = PeerHandshake.Validate(
                0,
                0,
                expectedToken,
                expectedToken,
                expectedCompat,
                expectedCompat);
            Assert.IsFalse(zeroActor.IsAccepted);
            Assert.AreEqual(HandshakeRejectReason.ActorMismatch, zeroActor.RejectReason);

            // token 불일치 또는 0
            HandshakeResult badToken = PeerHandshake.Validate(
                expectedActor,
                expectedActor,
                expectedToken + 1ul,
                expectedToken,
                expectedCompat,
                expectedCompat);
            Assert.IsFalse(badToken.IsAccepted);
            Assert.AreEqual(HandshakeRejectReason.TokenMismatch, badToken.RejectReason);

            HandshakeResult zeroToken = PeerHandshake.Validate(
                expectedActor,
                expectedActor,
                0ul,
                0ul,
                expectedCompat,
                expectedCompat);
            Assert.IsFalse(zeroToken.IsAccepted);
            Assert.AreEqual(HandshakeRejectReason.TokenMismatch, zeroToken.RejectReason);

            // compat 불일치
            HandshakeResult badCompat = PeerHandshake.Validate(
                expectedActor,
                expectedActor,
                expectedToken,
                expectedToken,
                expectedCompat + 1u,
                expectedCompat);
            Assert.IsFalse(badCompat.IsAccepted);
            Assert.AreEqual(HandshakeRejectReason.CompatMismatch, badCompat.RejectReason);
        }

        /// <summary>
        /// [기능]: 10초 내 파싱 실패가 10회를 초과(11번째)하면 링크 종료 신호(true)를 반환하고, 10초 경과 후에는 윈도가 갱신되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PeerParseErrorWindow_Exceeds10ErrorsWithin10Seconds_TriggersFailed()
        {
            PeerParseErrorWindow window = new PeerParseErrorWindow();

            for (int i = 0; i < 10; i++)
            {
                Assert.IsFalse(window.RecordParseErrorAndCheckExceeded(1.0 + (i * 0.5)));
            }

            // 10초 이내 11번째 오류 -> 초과(true)
            Assert.IsTrue(window.RecordParseErrorAndCheckExceeded(6.0));

            // 10초가 지난 시각(12.0s)에서는 초기 오류들이 만료되어 허용
            Assert.IsFalse(window.RecordParseErrorAndCheckExceeded(12.0));
        }
    }
}
