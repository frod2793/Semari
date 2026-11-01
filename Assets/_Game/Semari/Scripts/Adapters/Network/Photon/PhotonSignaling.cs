using System;
using System.Security.Cryptography;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;

namespace Semari.Adapters.Network.Photon
{
    /// <summary>[기능]: 101~105만 송신하고 방 멤버·역할·epoch·attempt·중복·후보 상한을 검사한다. [작성자]: 윤승종</summary>
    public sealed class PhotonSignaling : IDisposable
    {
        /// <summary>[기능]: 최대 두 상대의 시그널 시도와 수신 중복 상태다. [작성자]: 윤승종</summary>
        private sealed class Peer
        {
            public int Actor;
            public readonly SignalDeduper Deduper = new SignalDeduper();
            public ushort OutgoingAttempt;
            public ushort NextSequence;
            public bool HasOffer;
            public bool HasPendingDone;
            public SignalMessage PendingDone;
        }
        private readonly Peer[] m_peers = new Peer[2];
        private readonly BufferedCandidate[] m_candidates = new BufferedCandidate[32];
        private readonly int m_localActor;
        private readonly int m_hostActor;
        private readonly uint m_epoch;
        private readonly Func<int, bool> m_isMember;
        private readonly Func<byte, int, byte[], bool> m_send;
        private bool m_isDisposed;
        public event Action<int, SignalMessage> Received;
        public event Action<int> Overflowed;

        /// <summary>[기능]: 실제 OpRaiseEvent 경계와 현재 멤버 조회를 주입한다. 게임 송신 API는 제공하지 않는다. [작성자]: 윤승종</summary>
        public PhotonSignaling(int local, int host, uint epoch, Func<int, bool> member, Func<byte, int, byte[], bool> send)
        {
            m_localActor = local; m_hostActor = host; m_epoch = epoch;
            m_isMember = member ?? throw new ArgumentNullException(nameof(member));
            m_send = send ?? throw new ArgumentNullException(nameof(send));
        }

        /// <summary>[기능]: attempt별 Hello 바인딩에 사용할 0 아닌 암호학적 난수를 생성한다. [작성자]: 윤승종</summary>
        public static ulong CreateOfferToken()
        {
            using var rng = RandomNumberGenerator.Create();
            byte[] bytes = new byte[8];
            ulong token;
            do { rng.GetBytes(bytes); token = BitConverter.ToUInt64(bytes, 0); } while (token == 0);
            return token;
        }

        /// <summary>[기능]: 단일 상대에게 검증된 시그널만 직렬화해 reliable/무캐시 전송 경계로 넘긴다. [작성자]: 윤승종</summary>
        public bool Send(int actor, SignalEventCode code, ushort attempt, string body = "", string mid = "", ulong token = 0, byte abort = 0)
        {
            if (m_isDisposed || !IsPair(actor) || !SignalCodec.IsDefinedEventCode(code) || attempt == 0 ||
                (code == SignalEventCode.Offer && m_localActor != m_hostActor) ||
                (code == SignalEventCode.Answer && m_localActor == m_hostActor)) { return false; }
            Peer peer = Find(actor, true);
            if (peer == null || attempt < peer.OutgoingAttempt) { return false; }
            if (attempt != peer.OutgoingAttempt)
            {
                peer.OutgoingAttempt = attempt; peer.NextSequence = 0;
                peer.Deduper.TrySeedAttempt(attempt);
            }
            var message = new SignalMessage(SignalCodec.CurrentVersion, code, m_epoch, attempt,
                peer.NextSequence++, token, mid, body, abort);
            return SignalCodec.TryEncode(in message, out byte[] payload) && m_send((byte)code, actor, payload);
        }

        /// <summary>[기능]: 서버가 기록한 Sender와 세션 identity를 먼저 검사한 뒤 수신을 전달한다. [작성자]: 윤승종</summary>
        public bool Receive(int sender, byte code, byte[] payload)
        {
            if (m_isDisposed || !IsPair(sender) || !SignalCodec.TryDecode((SignalEventCode)code, payload, out SignalMessage message) ||
                message.SessionEpoch != m_epoch ||
                (message.EventCode == SignalEventCode.Offer && m_localActor == m_hostActor) ||
                (message.EventCode == SignalEventCode.Answer && m_localActor != m_hostActor)) { return false; }
            Peer peer = Find(sender, true);
            if (peer == null || (m_localActor == m_hostActor && message.Attempt != peer.OutgoingAttempt)) { return false; }
            if (message.Attempt > peer.Deduper.CurrentAttempt &&
                message.EventCode != SignalEventCode.Offer && message.EventCode != SignalEventCode.Candidate &&
                message.EventCode != SignalEventCode.CandidatesDone) { return false; }
            ushort previous = peer.Deduper.CurrentAttempt;
            SignalAcceptStatus accepted = peer.Deduper.TryAcceptSignal(message.Attempt, message.Sequence);
            if (accepted != SignalAcceptStatus.Accepted && accepted != SignalAcceptStatus.NewAttempt) { return false; }
            if (message.Attempt != previous) { peer.HasOffer = false; peer.HasPendingDone = false; }
            if (message.EventCode == SignalEventCode.Offer)
            {
                if (peer.HasOffer) { return false; }
                peer.HasOffer = true;
            }
            if (message.EventCode == SignalEventCode.Candidate)
            {
                var buffered = peer.Deduper.TryBufferOrAcceptCandidate(message.Attempt, message.Mid, message.Body);
                if (buffered == CandidateBufferStatus.Buffered) { return true; }
                if (buffered != CandidateBufferStatus.ApplyImmediately)
                {
                    if (buffered == CandidateBufferStatus.RejectedOverflow) { Overflowed?.Invoke(sender); }
                    return false;
                }
            }
            if (message.EventCode == SignalEventCode.CandidatesDone && !peer.Deduper.IsRemoteDescriptionSet)
            {
                peer.PendingDone = message; peer.HasPendingDone = true; return true;
            }
            Received?.Invoke(sender, message);
            return true;
        }

        /// <summary>[기능]: 원격 description 적용 요청 뒤 후보를 순서대로 drain한다. Browser의 실제 완료 순서는 jslib Promise가 보장한다. [작성자]: 윤승종</summary>
        public void MarkRemoteDescriptionSet(int actor)
        {
            Peer peer = Find(actor, false);
            if (m_isDisposed || peer == null) { return; }
            int count = peer.Deduper.MarkRemoteDescriptionSetAndDrainCandidates(m_candidates);
            for (int i = 0; i < count; i++)
            {
                BufferedCandidate candidate = m_candidates[i]; m_candidates[i] = default;
                var message = SignalMessage.CreateCandidate(m_epoch, candidate.Attempt, 0, candidate.Mid, candidate.Candidate);
                Received?.Invoke(actor, message);
            }
            if (peer.HasPendingDone)
            {
                peer.HasPendingDone = false; Received?.Invoke(actor, peer.PendingDone);
            }
        }

        /// <summary>[기능]: 호스트↔클라이언트 두 링크만 허용하고 자기 자신/방 밖 actor는 거절한다. [작성자]: 윤승종</summary>
        private bool IsPair(int actor) => actor > 0 && actor != m_localActor && m_isMember(actor) &&
            (m_localActor == m_hostActor || actor == m_hostActor);

        /// <summary>[기능]: 최대 두 피어 슬롯만 할당한다. [작성자]: 윤승종</summary>
        private Peer Find(int actor, bool create)
        {
            for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i]?.Actor == actor) { return m_peers[i]; } }
            if (create)
            {
                for (int i = 0; i < m_peers.Length; i++)
                {
                    if (m_peers[i] == null) { return m_peers[i] = new Peer { Actor = actor }; }
                }
            }
            return null;
        }

        /// <summary>[기능]: 이탈 actor의 제한 슬롯을 비워 로비 재참가를 새 identity로 수용한다. [작성자]: 윤승종</summary>
        public void RemovePeer(int actor)
        {
            for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i]?.Actor == actor) { m_peers[i] = null; return; } }
        }

        /// <summary>[기능]: 수신 구독과 후보 문자열의 세션 참조를 해제한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            m_isDisposed = true; Received = null; Overflowed = null;
            Array.Clear(m_peers, 0, m_peers.Length); Array.Clear(m_candidates, 0, m_candidates.Length);
        }
    }
}
