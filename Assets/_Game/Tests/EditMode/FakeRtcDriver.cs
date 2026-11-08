using System;
using System.Collections.Generic;
using Semari.Adapters.P2P.Rtc;

namespace Semari.Tests.EditMode
{
    public sealed class FakeRtcDriver : IRtcDriver
    {
        public readonly List<(int Peer, byte Channel, byte[] Bytes)> Sent = new List<(int, byte, byte[])>();
        public readonly List<int> Closed = new List<int>();
        private readonly Queue<(RtcEvent Event, byte[] Payload)> m_events = new Queue<(RtcEvent, byte[])>();
        public int Created;
        public RtcPeerConfig LastConfig;
        public int BufferedState;
        public int BufferedCtrl;
        public bool SelectedObserved;
        public bool SelectedRelay;
        public bool IsDisposed;
        public int CreatePeer(in RtcPeerConfig config) { LastConfig = config; return ++Created; }
        public void SetRemoteDescription(int peer, RtcSdpKind kind, string sdp) { }
        public void AddRemoteCandidate(int peer, string candidate, string mid) { }
        public void CreateOffer(int peer) { }
        public void CreateAnswer(int peer) { }
        public bool Send(int peer, byte channel, ReadOnlySpan<byte> payload) { Sent.Add((peer, channel, payload.ToArray())); return true; }
        public int GetBufferedAmount(int peer, byte channel) => channel == 0 ? BufferedCtrl : BufferedState;
        public bool TryGetSelectedPairIsRelay(int peer, out bool isRelay) { isRelay = SelectedRelay; return SelectedObserved; }
        public void ClosePeer(int peer) { Closed.Add(peer); }
        public bool TryPollEvent(out RtcEvent ev, Span<byte> payload)
        {
            ev = default;
            if (m_events.Count == 0) { return false; }
            var item = m_events.Dequeue(); ev = item.Event;
            if (item.Payload != null) { item.Payload.AsSpan().CopyTo(payload); }
            return true;
        }
        public void Emit(RtcEvent ev, byte[] payload = null) { m_events.Enqueue((ev, payload)); }
        public void Message(int handle, byte[] bytes, byte channel = 0) { Emit(new RtcEvent(RtcEventKind.Message, handle, channel, payloadLength: bytes.Length), bytes); }
        public void Open(int handle) { Emit(new RtcEvent(RtcEventKind.ChannelOpen, handle, 0)); Emit(new RtcEvent(RtcEventKind.ChannelOpen, handle, 1)); }
        public void Dispose() { IsDisposed = true; }
    }
}
