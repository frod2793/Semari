using System;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트 입력 중복 제거·200ms 무입력 정지와 attempt/세대 수명을 연결한다. [작성자]: 윤승종</summary>
    public sealed class HostInputBuffer : IDisposable
    {
        private readonly IGameChannel m_channel;
        private readonly Func<double> m_clock;
        private readonly InputSequencer m_sequencer = new InputSequencer();
        private readonly byte[] m_packet = new byte[InputFrame.PacketTotalByteSize];
        private readonly int[] m_actors = new int[3];
        private readonly bool[] m_isSuspended = new bool[3];
        private LevelPhase m_phase;
        private bool m_isDisposed;

        /// <summary>[기능]: 채널의 입력·준비 경계에 구독한다. [작성자]: 윤승종</summary>
        public HostInputBuffer(IGameChannel channel, Func<double> clock)
        {
            m_channel = channel ?? throw new ArgumentNullException(nameof(channel));
            m_clock = clock ?? throw new ArgumentNullException(nameof(clock));
            m_channel.MessageReceived += OnMessage;
            m_channel.PeerReady += Reset;
        }

        /// <summary>[기능]: 고정된 레벨 슬롯 actor를 입력기에 등록한다. [작성자]: 윤승종</summary>
        public void SetActors(int actor0, int actor1, int actor2)
        {
            m_actors[0] = actor0;
            m_actors[1] = actor1;
            m_actors[2] = actor2;
            ResetAll();
        }

        /// <summary>[기능]: attempt가 바뀐 actor의 시퀀스·누름 카운터·대기 입력만 초기화한다. [작성자]: 윤승종</summary>
        public void Reset(int actor)
        {
            for (int i = 0; i < 3; i++)
            {
                if (m_actors[i] == actor && actor > 0)
                {
                    m_sequencer.RegisterActor(actor);
                    return;
                }
            }
        }

        /// <summary>[기능]: LevelBegin에서 세 actor의 입력 스트림을 초기화한다. [작성자]: 윤승종</summary>
        public void ResetAll()
        {
            m_sequencer.SetActors(m_actors[0], m_actors[1], m_actors[2]);
        }

        /// <summary>[기능]: 레벨 단계에 따라 입력 수락을 제한한다. [작성자]: 윤승종</summary>
        public void SetPhase(LevelPhase phase) { m_phase = phase; }

        /// <summary>[기능]: 링크 불안정 중 대기 입력만 버리며 attempt가 유지되면 시퀀스·카운터를 보존한다. [작성자]: 윤승종</summary>
        public void SetSuspended(int actor, bool isSuspended)
        {
            for (int i = 0; i < 3; i++)
            {
                if (m_actors[i] != actor || m_isSuspended[i] == isSuspended) { continue; }
                m_isSuspended[i] = isSuspended;
                m_sequencer.DiscardPendingInput(actor);
            }
        }

        /// <summary>[기능]: 다음 fixed step 입력을 시퀀스 순으로 반환한다. [작성자]: 윤승종</summary>
        public ProcessedInputStep Read(int actor, double now)
        {
            if (m_isDisposed || m_phase != LevelPhase.Playing || IsSuspended(actor)) { return default; }
            return m_sequencer.DequeueOrGetCurrentStep(actor, now);
        }

        /// <summary>[기능]: actor의 정지 여부를 조회한다. [작성자]: 윤승종</summary>
        private bool IsSuspended(int actor)
        {
            for (int i = 0; i < 3; i++) { if (m_actors[i] == actor) { return m_isSuspended[i]; } }
            return true;
        }

        /// <summary>[기능]: 검증된 채널 메시지를 고정 버퍼로 해석하며 LevelBegin loopback도 같은 경계로 처리한다. [작성자]: 윤승종</summary>
        private void OnMessage(int actor, WireChannel channel, ReadOnlySpan<byte> message)
        {
            if (m_isDisposed || !m_channel.IsHost || !WireHeader.TryRead(message, out WireHeader header)) { return; }
            if (channel == WireChannel.Ctrl)
            {
                if (header.MessageType == WireMessageType.LevelLoad || header.MessageType == WireMessageType.ReturnToRoom)
                {
                    m_phase = LevelPhase.Loading;
                }
                else if (header.MessageType == WireMessageType.LevelBegin && message.Length == 16)
                {
                    ResetAll();
                    m_phase = LevelPhase.Playing;
                }
                return;
            }
            if (header.MessageType != WireMessageType.Input || message.Length != m_packet.Length) { return; }
            message.CopyTo(m_packet);
            var reader = new WireReader(m_packet, WireHeader.ByteSize, InputFrame.PacketBodyByteSize);
            if (InputFrame.TryReadPacketBody(ref reader, out uint seq, out InputFrame a, out InputFrame b, out InputFrame c))
            {
                m_sequencer.ReceiveInputPacket(actor, seq, a, b, c, m_clock(), m_phase, out _);
                if (IsSuspended(actor)) { m_sequencer.DiscardPendingInput(actor); }
            }
        }

        /// <summary>[기능]: 소유 채널 구독을 한 번 해제한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            if (m_isDisposed) { return; }
            m_isDisposed = true;
            m_channel.MessageReceived -= OnMessage;
            m_channel.PeerReady -= Reset;
        }
    }
}
