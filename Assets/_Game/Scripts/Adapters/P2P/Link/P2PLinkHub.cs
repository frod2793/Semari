using System;
using System.Buffers.Binary;
using Semari.Adapters.Network.Photon;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Adapters.P2P.Link
{
    /// <summary>[기능]: 단일 RTC 드라이버와 두 star 링크·수신 검증·고정 loopback·heartbeat를 소유한다. [작성자]: 윤승종</summary>
    public sealed class P2PLinkHub : IGameChannel, IDisposable
    {
        private const int PollBudget = 128;
        private const int LoopbackCapacity = 8;
        /// <summary>[기능]: actor/handle/attempt와 제한된 연결 수명 상태다. [작성자]: 윤승종</summary>
        private sealed class Peer
        {
            public int Actor;
            public byte Slot;
            public int Handle;
            public ushort Attempt;
            public ulong Token;
            public int AttemptsMade;
            public int Recoveries;
            public bool WasReady;
            public bool Ready;
            public bool HelloSent;
            public bool CtrlOpen;
            public bool StateOpen;
            public bool Failed;
            public bool Detached;
            public RtcPeerState State;
            public double AttemptAt;
            public double FirstAttemptAt;
            public double HalfOpenAt = double.NaN;
            public double DisconnectedAt = double.NaN;
            public double RecoveryDeadline = double.NaN;
            public double CtrlBlockedAt = double.NaN;
            public double JumpAt = double.NaN;
            public uint LastInputSequence;
            public LinkStatus Status;
            public readonly SequenceNumber Sequence = new SequenceNumber();
            public readonly PeerParseErrorWindow Errors = new PeerParseErrorWindow();
            public readonly byte[] SendScratch = new byte[WireHeader.MaxControlMessageBytes];
        }
        private readonly IRtcDriver m_driver;
        private int m_hostActor;
        private uint m_epoch;
        private uint m_compat;
        private readonly Func<double> m_clock;
        private readonly RtcPeerConfig m_rtcConfig;
        private readonly Peer[] m_peers = new Peer[2];
        private readonly HeartbeatMonitor m_heartbeats = new HeartbeatMonitor();
        private readonly byte[] m_receive = new byte[WireHeader.MaxControlMessageBytes];
        private readonly byte[] m_control = new byte[64];
        private readonly byte[][] m_loopback = new byte[LoopbackCapacity][];
        private readonly int[] m_loopLengths = new int[LoopbackCapacity];
        private readonly WireChannel[] m_loopChannels = new WireChannel[LoopbackCapacity];
        private int m_sessionStamp;
        private int m_loopHead;
        private int m_loopCount;
        private double m_lastHeartbeatAt;
        private uint m_hostTick;
        private ushort m_lastInputResetGen;
        private LevelPhase m_phase;
        private bool m_isVisible = true;
        private bool m_localDetached;
        private bool m_isDisposed;
        private bool m_isPolling;
        public int LocalActor { get; private set; }
        public bool IsHost => LocalActor > 0 && LocalActor == m_hostActor;
        public LevelLoadBarrier Barrier { get; private set; }
        public event GameMessageHandler MessageReceived;
        public event Action<int> PeerLeft;
        public event Action<int> PeerReady;
        public event Action LinkStatusChanged;
        public event Action<int, ushort, ulong, RtcEvent> LocalSignal;

        /// <summary>[기능]: Root가 소유한 유일한 장벽과 RTC·시계를 주입하고 고정 버퍼를 준비한다. [작성자]: 윤승종</summary>
        public P2PLinkHub(IRtcDriver driver, int local, int host, uint epoch, uint compat,
            LevelLoadBarrier barrier, Func<double> clock, RtcPeerConfig rtcConfig = default)
        {
            m_driver = driver ?? throw new ArgumentNullException(nameof(driver));
            LocalActor = local; m_hostActor = host; m_epoch = epoch; m_compat = compat;
            Barrier = barrier ?? throw new ArgumentNullException(nameof(barrier));
            m_clock = clock ?? throw new ArgumentNullException(nameof(clock));
            m_rtcConfig = rtcConfig.IceServers == null ? TurnDevCredentialSource.Load() : rtcConfig;
            m_lastHeartbeatAt = m_clock();
            for (int i = 0; i < LoopbackCapacity; i++) { m_loopback[i] = new byte[WireHeader.MaxControlMessageBytes]; }
        }

        /// <summary>[기능]: Actor 미정 상태로 DI Root 채널을 먼저 생성한다. [작성자]: 윤승종</summary>
        public P2PLinkHub(IRtcDriver driver, Func<double> clock, RtcPeerConfig config = default)
            : this(driver, 0, 0, 0, 0, new LevelLoadBarrier(), clock, config) { }

        /// <summary>[기능]: 확정된 actor↔slot과 attempt 토큰에만 피어를 생성한다. [작성자]: 윤승종</summary>
        public void AddPeer(int actor, byte slot, ushort attempt = 1, ulong token = 0)
        {
            if (m_isDisposed || actor <= 0 || actor == LocalActor || slot > 2 || attempt == 0 ||
                (!IsHost && actor != m_hostActor)) { return; }
            Peer peer = FindActor(actor);
            if (peer == null)
            {
                for (int i = 0; i < m_peers.Length; i++)
                {
                    if (m_peers[i] == null || m_peers[i].Failed)
                    {
                        peer = new Peer { Actor = actor, Slot = slot, FirstAttemptAt = m_clock() }; m_peers[i] = peer; break;
                    }
                }
            }
            if (peer == null || (peer.Handle > 0 && attempt <= peer.Attempt)) { return; }
            peer.Attempt = attempt;
            peer.Token = token != 0 ? token : PhotonSignaling.CreateOfferToken();
            BeginAttempt(peer);
        }

        /// <summary>[기능]: 검증된 Photon 시그널을 현재 handle/attempt에 적용한다. [작성자]: 윤승종</summary>
        public void ReceiveSignal(int actor, SignalMessage message)
        {
            if (m_isDisposed || message.SessionEpoch != m_epoch) { return; }
            Peer peer = FindActor(actor);
            if (message.EventCode == SignalEventCode.Offer && !IsHost && actor == m_hostActor)
            {
                if (peer != null && message.Attempt <= peer.Attempt) { return; }
                AddPeer(actor, 0, message.Attempt, message.Token);
                peer = FindActor(actor);
                if (peer == null || peer.Handle <= 0) { return; }
                m_driver.SetRemoteDescription(peer.Handle, RtcSdpKind.Offer, message.Body);
                m_driver.CreateAnswer(peer.Handle);
                return;
            }
            if (peer == null || peer.Failed || peer.Attempt != message.Attempt) { return; }
            switch (message.EventCode)
            {
                case SignalEventCode.Answer:
                    if (IsHost) { m_driver.SetRemoteDescription(peer.Handle, RtcSdpKind.Answer, message.Body); }
                    break;
                case SignalEventCode.Candidate: m_driver.AddRemoteCandidate(peer.Handle, message.Body, message.Mid); break;
                case SignalEventCode.CandidatesDone: m_driver.AddRemoteCandidate(peer.Handle, string.Empty, "0"); break;
                case SignalEventCode.Abort: Fail(peer); break;
            }
        }

        /// <summary>[기능]: Native 최종 seq 또는 Browser JS 소유권을 지켜 복사본만 송신한다. [작성자]: 윤승종</summary>
        public bool Send(int actor, WireChannel ch, ReadOnlySpan<byte> bytes)
        {
            if (m_isDisposed || LocalActor <= 0 || m_epoch == 0 || !ValidateShape(ch, bytes, out WireHeader header)) { return false; }
            // 배압으로 생략된 스냅숏도 호스트의 실제 시뮬 진행을 반영한다.
            if (IsHost && header.MessageType == WireMessageType.Snapshot) { m_hostTick = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(10, 4)); }
            ObserveOutgoing(header, bytes);
            if (actor == LocalActor)
            {
                if (m_loopCount == LoopbackCapacity) { return false; }
                int tail = (m_loopHead + m_loopCount) % LoopbackCapacity;
                bytes.CopyTo(m_loopback[tail]);
                BinaryPrimitives.WriteUInt32LittleEndian(m_loopback[tail].AsSpan(2, 4), m_epoch);
                m_loopLengths[tail] = bytes.Length; m_loopChannels[tail] = ch; m_loopCount++;
                return true;
            }
            Peer peer = FindActor(actor);
            if (peer == null || peer.Failed || peer.Handle <= 0 ||
                (!peer.Ready && header.MessageType != WireMessageType.Hello && header.MessageType != WireMessageType.Welcome && header.MessageType != WireMessageType.Reject)) { return false; }
            int buffered = m_driver.GetBufferedAmount(peer.Handle, (byte)ch);
            if (ch == WireChannel.State && buffered > 32 * 1024) { return false; }
            if (ch == WireChannel.Ctrl && buffered > 256 * 1024)
            {
                if (double.IsNaN(peer.CtrlBlockedAt)) { peer.CtrlBlockedAt = m_clock(); }
                return false;
            }
            if (ch == WireChannel.Ctrl) { peer.CtrlBlockedAt = double.NaN; }
            bytes.CopyTo(peer.SendScratch);
            BinaryPrimitives.WriteUInt32LittleEndian(peer.SendScratch.AsSpan(2, 4), m_epoch);
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            BinaryPrimitives.WriteUInt16LittleEndian(peer.SendScratch.AsSpan(8, 2), peer.Sequence.NextSend(ch));
#endif
            return m_driver.Send(peer.Handle, (byte)ch, peer.SendScratch.AsSpan(0, bytes.Length));
        }

        /// <summary>[기능]: 원격 피어에게만 전송한다. LocalActor 전달은 명시 Send로 한 번 수행한다. [작성자]: 윤승종</summary>
        public void Broadcast(WireChannel ch, ReadOnlySpan<byte> bytes)
        {
            for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i] != null && !m_peers[i].Failed) { Send(m_peers[i].Actor, ch, bytes); } }
        }

        /// <summary>[기능]: loopback 시작 시점 수량과 RTC 고정 예산만 소비해 핸들러 재진입을 막는다. [작성자]: 윤승종</summary>
        public void Poll()
        {
            if (m_isDisposed || m_isPolling) { return; }
            m_isPolling = true;
            try
            {
            int stamp = m_sessionStamp;
            int loopBudget = m_loopCount;
            for (int i = 0; i < loopBudget; i++)
            {
                int head = m_loopHead;
                MessageReceived?.Invoke(LocalActor, m_loopChannels[head], m_loopback[head].AsSpan(0, m_loopLengths[head]));
                if (stamp != m_sessionStamp || m_isDisposed) { return; }
                m_loopHead = (head + 1) % LoopbackCapacity; m_loopCount--;
            }
            for (int i = 0; i < PollBudget && m_driver.TryPollEvent(out RtcEvent ev, m_receive); i++)
            {
                if (ev.Kind == RtcEventKind.VisibilityChanged)
                {
                    bool wasVisible = m_isVisible; m_isVisible = ev.IsVisible;
                    if (!wasVisible && m_isVisible && !IsHost) { SendResync(); }
                    continue;
                }
                Peer peer = FindHandle(ev.Peer);
                if (peer == null || peer.Failed) { continue; }
                switch (ev.Kind)
                {
                    case RtcEventKind.LocalOffer:
                    case RtcEventKind.LocalAnswer:
                    case RtcEventKind.LocalCandidate:
                    case RtcEventKind.IceGatheringDone:
                        LocalSignal?.Invoke(peer.Actor, peer.Attempt, peer.Token, ev); break;
                    case RtcEventKind.ChannelOpen:
                        if (ev.Channel == 0) { peer.CtrlOpen = true; } else if (ev.Channel == 1) { peer.StateOpen = true; }
                        if (double.IsNaN(peer.HalfOpenAt)) { peer.HalfOpenAt = m_clock(); }
                        if (peer.CtrlOpen && peer.StateOpen && !IsHost && !peer.HelloSent)
                        {
                            peer.HelloSent = true; var writer = new WireWriter(m_control);
                            PeerHandshake.TryWriteHelloPacket(ref writer, m_epoch, 0, LocalActor, peer.Token, m_compat);
                            Send(peer.Actor, WireChannel.Ctrl, writer.WrittenSpan);
                        }
                        break;
                    case RtcEventKind.Message:
                        if (ev.PayloadLength <= m_receive.Length) { HandleMessage(peer, (WireChannel)ev.Channel, ev.PayloadLength); }
                        break;
                    case RtcEventKind.PeerState:
                        peer.State = ev.PeerState;
                        if (ev.PeerState == RtcPeerState.Disconnected && double.IsNaN(peer.DisconnectedAt))
                        {
                            peer.DisconnectedAt = m_clock();
                            if (peer.WasReady && double.IsNaN(peer.RecoveryDeadline)) { peer.RecoveryDeadline = m_clock() + 20; }
                        }
                        if (ev.PeerState == RtcPeerState.Connected) { peer.DisconnectedAt = double.NaN; }
                        if (ev.PeerState == RtcPeerState.Failed) { Restart(peer); }
                        if (ev.PeerState == RtcPeerState.Closed) { Fail(peer); }
                        break;
                    case RtcEventKind.ChannelClosed: Fail(peer); break;
                }
                if (stamp != m_sessionStamp || m_isDisposed) { return; }
            }
            double now = m_clock();
            for (int i = 0; i < m_peers.Length; i++)
            {
                Peer peer = m_peers[i];
                if (peer == null || peer.Failed) { continue; }
                if (!double.IsNaN(peer.CtrlBlockedAt) && m_driver.GetBufferedAmount(peer.Handle, 0) <= 256 * 1024) { peer.CtrlBlockedAt = double.NaN; }
                if ((!double.IsNaN(peer.RecoveryDeadline) && now >= peer.RecoveryDeadline) ||
                    (!double.IsNaN(peer.CtrlBlockedAt) && now - peer.CtrlBlockedAt >= 3)) { Fail(peer); continue; }
                if ((!double.IsNaN(peer.DisconnectedAt) && now - peer.DisconnectedAt >= 5) ||
                    (!double.IsNaN(peer.JumpAt) && now - peer.JumpAt >= 1)) { Restart(peer); continue; }
                if (!peer.Ready && (now - peer.AttemptAt >= 15 ||
                    (peer.CtrlOpen != peer.StateOpen && now - peer.HalfOpenAt >= 5))) { Restart(peer); }
                if (peer.Ready && m_heartbeats.TryEvaluate(peer.Actor, now, out PeerHeartbeatEvaluation health) && health.IsLost) { Fail(peer); }
                UpdateStatus(peer);
            }
            if (now - m_lastHeartbeatAt >= 1)
            {
                m_lastHeartbeatAt = now;
                for (int i = 0; i < m_peers.Length; i++)
                {
                    Peer peer = m_peers[i]; if (peer == null || !peer.Ready || peer.Failed) { continue; }
                    var heartbeat = new HeartbeatPayload(unchecked((uint)(now * 1000)), m_isVisible, HeartbeatSource.CSharp, IsHost ? m_hostTick : 0);
                    var writer = new WireWriter(m_control); heartbeat.TryWritePacket(ref writer, m_epoch, 0, 0);
                    Send(peer.Actor, WireChannel.Ctrl, writer.WrittenSpan);
                }
            }
            }
            finally { m_isPolling = false; }
        }

        /// <summary>[기능]: 검증·중복 제거·핸드셰이크를 통과한 패킷만 Scoped/Adapter 구독자에게 전달한다. [작성자]: 윤승종</summary>
        private void HandleMessage(Peer peer, WireChannel channel, int length)
        {
            ReadOnlySpan<byte> bytes = m_receive.AsSpan(0, length);
            if (!ValidateShape(channel, bytes, out WireHeader header) || !AllowedDirection(header.MessageType)) { ParseError(peer); return; }
            if (header.SessionEpoch != m_epoch || (!peer.Ready && header.LevelGeneration != 0)) { return; }
            if (!ValidateBody(header, length)) { ParseError(peer); return; }
            if (peer.Ready && !AcceptGeneration(header)) { return; }
            if (header.MessageType == WireMessageType.SceneLoadFailed && Barrier.IsActorReady(peer.Actor)) { ParseError(peer); return; }
            if (!(channel == WireChannel.State ? peer.Sequence.TryAcceptState(header.Sequence) : peer.Sequence.TryAcceptControl(header.Sequence))) { return; }
            var reader = new WireReader(m_receive, WireHeader.ByteSize, length - WireHeader.ByteSize);
            if (!peer.Ready)
            {
                if (!peer.CtrlOpen || !peer.StateOpen) { return; }
                if (IsHost && header.MessageType == WireMessageType.Hello)
                {
                    if (!PeerHandshake.TryReadHelloBody(ref reader, out int actor, out ulong token, out uint compat)) { ParseError(peer); return; }
                    HandshakeResult accepted = PeerHandshake.Validate(actor, peer.Actor, token, peer.Token, compat, m_compat);
                    var writer = new WireWriter(m_control);
                    if (!accepted.IsAccepted)
                    {
                        PeerHandshake.TryWriteRejectPacket(ref writer, m_epoch, 0, accepted.RejectReason);
                        Send(peer.Actor, WireChannel.Ctrl, writer.WrittenSpan); Fail(peer); return;
                    }
                    PeerHandshake.TryWriteWelcomePacket(ref writer, m_epoch, 0, peer.Slot, m_hostActor);
                    if (Send(peer.Actor, WireChannel.Ctrl, writer.WrittenSpan)) { MakeReady(peer); }
                }
                else if (!IsHost && header.MessageType == WireMessageType.Welcome &&
                    PeerHandshake.TryReadWelcomeBody(ref reader, out _, out int host) && host == m_hostActor) { MakeReady(peer); }
                else if (!IsHost && header.MessageType == WireMessageType.Reject) { Fail(peer); }
                return;
            }
            if (header.MessageType == WireMessageType.Hello || header.MessageType == WireMessageType.Welcome || header.MessageType == WireMessageType.Reject) { return; }
            if (header.MessageType == WireMessageType.Heartbeat)
            {
                if (HeartbeatPayload.TryReadBody(ref reader, out HeartbeatPayload heartbeat)) { m_heartbeats.RecordHeartbeat(peer.Actor, in heartbeat, m_clock()); }
                else { ParseError(peer); }
                return;
            }
            if (header.MessageType == WireMessageType.Input)
            {
                uint inputSequence = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(10, 4));
                if (inputSequence <= peer.LastInputSequence) { return; }
                if ((ulong)inputSequence > (ulong)peer.LastInputSequence + 90)
                {
                    if (double.IsNaN(peer.JumpAt)) { peer.JumpAt = m_clock(); }
                    return;
                }
                peer.LastInputSequence = inputSequence; peer.JumpAt = double.NaN;
            }
            ObservePhase(header.MessageType, bytes, peer.Actor);
            MessageReceived?.Invoke(peer.Actor, channel, bytes);
        }

        /// <summary>[기능]: 헤더/본문 세대와 enum·씬 종류를 검사해 Root 거절 패킷이 Scoped로 유출되지 않게 한다. [작성자]: 윤승종</summary>
        private bool ValidateBody(WireHeader header, int length)
        {
            var reader = new WireReader(m_receive, 10, length - 10);
            switch (header.MessageType)
            {
                case WireMessageType.EmojiRequest: return EmojiWireCodec.TryReadRequest(m_receive.AsSpan(0, length), out _, out _);
                case WireMessageType.EmojiEvent: return EmojiWireCodec.TryReadEvent(m_receive.AsSpan(0, length), out _);
                case WireMessageType.Nickname: return LobbyUiWireCodec.TryReadNickname(m_receive.AsSpan(0, length), out _, out _);
                case WireMessageType.SwapRequest: return BinaryPrimitives.ReadUInt32LittleEndian(m_receive.AsSpan(10)) != 0 && BinaryPrimitives.ReadInt32LittleEndian(m_receive.AsSpan(14)) > 0 && BinaryPrimitives.ReadInt32LittleEndian(m_receive.AsSpan(18)) > 0;
                case WireMessageType.SwapReply: return BinaryPrimitives.ReadUInt32LittleEndian(m_receive.AsSpan(10)) != 0 && m_receive[14] <= 1;
                case WireMessageType.StageVote: return BinaryPrimitives.ReadUInt32LittleEndian(m_receive.AsSpan(10)) != 0 && BinaryPrimitives.ReadUInt16LittleEndian(m_receive.AsSpan(14)) != 0;
                case WireMessageType.UiSnapshot: return LobbyUiWireCodec.TryReadSnapshot(m_receive.AsSpan(0, length), out _);
                case WireMessageType.LoadingReadyStatus: return LobbyUiWireCodec.TryReadLoadingStatus(m_receive.AsSpan(0, length), out _, out ushort stageId, out _, out _) && stageId == Barrier.PendingLevelId;
                case WireMessageType.LevelLoad:
                    return LevelLoadBarrier.TryReadLevelLoadBody(ref reader, out ushort loadGen, out _, out _) && loadGen == header.LevelGeneration;
                case WireMessageType.LevelBegin:
                    return LevelLoadBarrier.TryReadLevelBeginBody(ref reader, out ushort beginGen, out _) && beginGen == header.LevelGeneration;
                case WireMessageType.SceneReady:
                case WireMessageType.SceneLoadFailed:
                    return LevelLoadBarrier.TryReadSceneStatusBody(ref reader, out ushort readyGen, out BarrierSceneKind scene) &&
                        readyGen == header.LevelGeneration && scene == Barrier.PendingScene;
                case WireMessageType.LevelState: return LevelStateRecord.TryRead(ref reader, out _);
                case WireMessageType.ReturnToRoom: return LevelLoadBarrier.TryReadReturnToRoomBody(ref reader, out _);
                default: return true;
            }
        }

        /// <summary>[기능]: 위조 방향을 허용하지 않으며 양방향 heartbeat만 예외로 둔다. [작성자]: 윤승종</summary>
        private bool AllowedDirection(WireMessageType type)
        {
            if (type == WireMessageType.Heartbeat) { return true; }
            bool clientToHost = type == WireMessageType.Hello || type == WireMessageType.LobbySelect || type == WireMessageType.LobbyReady ||
                type == WireMessageType.Nickname || type == WireMessageType.SwapRequest || type == WireMessageType.SwapReply || type == WireMessageType.StageVote ||
                type == WireMessageType.EmojiRequest || type == WireMessageType.SceneReady || type == WireMessageType.SceneLoadFailed || type == WireMessageType.RequestRestart ||
                type == WireMessageType.RequestReturnToRoom || type == WireMessageType.ResyncRequest || type == WireMessageType.Input;
            return clientToHost == IsHost;
        }

        /// <summary>[기능]: 메시지 타입별 정확한 채널/크기/본문 길이를 검사한다. [작성자]: 윤승종</summary>
        private static bool ValidateShape(WireChannel channel, ReadOnlySpan<byte> bytes, out WireHeader header)
        {
            header = default;
            if (channel > WireChannel.State || bytes.Length > (channel == WireChannel.State ? 1100 : 16384) || !WireHeader.TryRead(bytes, out header)) { return false; }
            bool state = header.MessageType == WireMessageType.Input || header.MessageType == WireMessageType.Snapshot;
            if (state != (channel == WireChannel.State)) { return false; }
            int expected;
            switch (header.MessageType)
            {
                case WireMessageType.Hello: expected = 26; break;
                case WireMessageType.Welcome: expected = 15; break;
                case WireMessageType.Reject: expected = 11; break;
                case WireMessageType.LobbySelect:
                case WireMessageType.LobbyReady: expected = 12; break;
                case WireMessageType.LobbySnapshot: expected = 38; break;
                case WireMessageType.Nickname: expected = 79; break;
                case WireMessageType.SwapRequest: expected = 22; break;
                case WireMessageType.SwapReply: expected = 15; break;
                case WireMessageType.StageVote: expected = 16; break;
                case WireMessageType.UiSnapshot: expected = 262; break;
                case WireMessageType.LoadingReadyStatus: expected = 16; break;
                case WireMessageType.EmojiRequest: expected = 15; break;
                case WireMessageType.EmojiEvent: expected = 19; break;
                case WireMessageType.LevelLoad:
                case WireMessageType.LevelBegin: expected = 16; break;
                case WireMessageType.SceneReady:
                case WireMessageType.SceneLoadFailed: expected = 13; break;
                case WireMessageType.LevelState: expected = LevelStateRecord.PacketByteSize; break;
                case WireMessageType.ReturnToRoom: expected = 14; break;
                case WireMessageType.Heartbeat: expected = 20; break;
                // Action held bits 5..7 / snapshot flags 3..7 reuse u8 fields; JS bridge keeps identical lengths.
                case WireMessageType.Input: expected = 38; break;
                case WireMessageType.Snapshot:
                    return bytes.Length >= 15 && bytes[14] <= 24 && bytes.Length == 15 + bytes[14] * 29;
                default: expected = 10; break;
            }
            return bytes.Length == expected;
        }

        /// <summary>[기능]: 세션·로비 gen0과 공유 장벽의 예정/확정 세대를 구분한다. [작성자]: 윤승종</summary>
        private bool AcceptGeneration(WireHeader header)
        {
            ushort gen = header.LevelGeneration;
            switch (header.MessageType)
            {
                case WireMessageType.LevelLoad:
                case WireMessageType.ReturnToRoom: return gen > Barrier.MaxIssuedGeneration;
                case WireMessageType.LoadingReadyStatus: return gen != 0 && gen == Barrier.PendingGeneration && Barrier.PendingScene == BarrierSceneKind.Level;
                case WireMessageType.LevelBegin: return gen != 0 && gen == Barrier.PendingGeneration && Barrier.IsActorReady(LocalActor);
                case WireMessageType.SceneReady:
                case WireMessageType.SceneLoadFailed: return gen != 0 && gen == Barrier.PendingGeneration;
                case WireMessageType.Input:
                case WireMessageType.Snapshot:
                case WireMessageType.EmojiRequest:
                case WireMessageType.EmojiEvent: return Barrier.CanAcceptGameData(gen, m_phase);
                case WireMessageType.LevelState:
                case WireMessageType.RequestRestart:
                case WireMessageType.RequestReturnToRoom:
                case WireMessageType.ResyncRequest: return Barrier.CanAcceptLevelControlData(gen, m_phase);
                default: return gen == 0;
            }
        }

        /// <summary>[기능]: 전환 송신과 로컬 SceneReady를 공유 장벽·입력 경계에 반영한다. [작성자]: 윤승종</summary>
        private void ObserveOutgoing(WireHeader header, ReadOnlySpan<byte> bytes)
        {
            if (IsHost && header.MessageType == WireMessageType.LevelState) { m_phase = (LevelPhase)bytes[10]; }
            if (header.MessageType == WireMessageType.SceneReady && header.LevelGeneration == Barrier.PendingGeneration && bytes.Length == 13)
            {
                Barrier.RecordSceneReady(LocalActor, header.LevelGeneration, (BarrierSceneKind)bytes[12]);
            }
            if (header.MessageType == WireMessageType.LevelBegin && header.LevelGeneration != m_lastInputResetGen)
            {
                m_lastInputResetGen = header.LevelGeneration;
                for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i] != null) { m_peers[i].LastInputSequence = 0; m_peers[i].JumpAt = double.NaN; } }
            }
        }

        /// <summary>[기능]: Root가 레벨 상태를 반영한다. 별도 세대 카운터는 소유하지 않는다. [작성자]: 윤승종</summary>
        public void SetLevelPhase(LevelPhase phase) { m_phase = phase; }

        /// <summary>[기능]: 호스트 전환/LevelState를 직접 관측해 Scoped 참조 없이 simTick 정지 오판을 막는다. [작성자]: 윤승종</summary>
        private void ObservePhase(WireMessageType type, ReadOnlySpan<byte> bytes, int actor)
        {
            if (actor != m_hostActor) { return; }
            if (type == WireMessageType.LevelBegin) { m_phase = LevelPhase.Playing; }
            else if (type == WireMessageType.LevelLoad || type == WireMessageType.ReturnToRoom) { m_phase = LevelPhase.Loading; }
            else if (type == WireMessageType.LevelState) { m_phase = (LevelPhase)bytes[10]; }
            m_heartbeats.SetRemoteHostSimulating(actor, m_phase == LevelPhase.Playing, m_clock());
        }

        /// <summary>[기능]: Welcome 경계를 attempt당 한 번 발행하고 새 입력 스트림을 연다. [작성자]: 윤승종</summary>
        private void MakeReady(Peer peer)
        {
            if (peer.Ready || peer.Failed) { return; }
            peer.RecoveryDeadline = double.NaN; peer.Recoveries = 0;
            peer.Ready = true; peer.WasReady = true; peer.LastInputSequence = 0; peer.JumpAt = double.NaN;
            m_heartbeats.RegisterPeer(peer.Actor, peer.Actor == m_hostActor, m_clock(), m_phase == LevelPhase.Playing);
            PeerReady?.Invoke(peer.Actor);
            if (!IsHost && Barrier.CommittedGeneration != 0) { SendResync(); }
            UpdateStatus(peer);
        }

        /// <summary>[기능]: 새 handle에 협상을 시작하고 이전 attempt 이벤트를 단절한다. [작성자]: 윤승종</summary>
        private void BeginAttempt(Peer peer)
        {
            int old = peer.Handle; peer.Handle = 0;
            if (old > 0) { m_driver.ClosePeer(old); }
            peer.Ready = false; peer.HelloSent = false; peer.CtrlOpen = false; peer.StateOpen = false;
            peer.Sequence.Reset(); peer.Errors.Reset(); peer.Failed = false; peer.AttemptsMade++;
            peer.State = RtcPeerState.Connecting; peer.AttemptAt = m_clock();
            peer.HalfOpenAt = double.NaN; peer.DisconnectedAt = double.NaN; peer.JumpAt = double.NaN; peer.CtrlBlockedAt = double.NaN;
            peer.Handle = m_driver.CreatePeer(in m_rtcConfig);
            if (peer.Handle <= 0) { peer.AttemptAt -= 15; }
            else if (IsHost) { m_driver.CreateOffer(peer.Handle); }
            UpdateStatus(peer);
        }

        /// <summary>[기능]: 호스트만 재시그널링하며 초기3회/회복2회20초/Detached 불가를 적용한다. [작성자]: 윤승종</summary>
        private void Restart(Peer peer)
        {
            double now = m_clock();
            if (peer.Failed) { return; }
            if (peer.Detached || m_localDetached) { Fail(peer); return; }
            if (!IsHost)
            {
                if (peer.WasReady && double.IsNaN(peer.DisconnectedAt)) { peer.DisconnectedAt = now; }
                if (peer.WasReady && double.IsNaN(peer.RecoveryDeadline)) { peer.RecoveryDeadline = now + 20; }
                if ((peer.WasReady && (!double.IsNaN(peer.DisconnectedAt) && now - peer.DisconnectedAt >= 20)) ||
                    (!peer.WasReady && now - peer.FirstAttemptAt >= 45)) { Fail(peer); }
                return;
            }
            if (peer.WasReady)
            {
                if (double.IsNaN(peer.RecoveryDeadline)) { peer.RecoveryDeadline = now + 20; }
                if (peer.Recoveries >= 2 || now >= peer.RecoveryDeadline) { Fail(peer); return; }
                peer.Recoveries++;
            }
            else if (peer.AttemptsMade >= 3) { Fail(peer); return; }
            if (peer.Attempt == ushort.MaxValue) { Fail(peer); return; }
            peer.Attempt++; peer.Token = PhotonSignaling.CreateOfferToken(); BeginAttempt(peer);
        }

        /// <summary>[기능]: 영구 이탈을 정확히 한 번 통지한다. [작성자]: 윤승종</summary>
        private void Fail(Peer peer)
        {
            if (peer.Failed) { return; }
            peer.Failed = true; peer.Ready = false;
            int handle = peer.Handle; peer.Handle = 0;
            if (handle > 0) { m_driver.ClosePeer(handle); }
            m_heartbeats.UnregisterPeer(peer.Actor); UpdateStatus(peer); PeerLeft?.Invoke(peer.Actor);
        }

        /// <summary>[기능]: 명시 퇴장/방 복귀 제거도 동일 이탈 경로를 사용한다. [작성자]: 윤승종</summary>
        public void RemovePeer(int actor) { Peer peer = FindActor(actor); if (peer != null) { Fail(peer); } }

        /// <summary>[기능]: 현재 정상 P2P 멤버 증거를 판정한다. HostPaused/Unstable은 제외하지 않는다. [작성자]: 윤승종</summary>
        public bool IsHealthyMember(int actor)
        {
            Peer peer = FindActor(actor);
            return peer != null && peer.Ready && peer.CtrlOpen && peer.StateOpen && !peer.Failed &&
                peer.State != RtcPeerState.Failed && peer.State != RtcPeerState.Closed &&
                m_heartbeats.TryEvaluate(actor, m_clock(), out PeerHeartbeatEvaluation evaluation) && !evaluation.IsLost;
        }

        /// <summary>[기능]: Photon을 잃은 게임 actor의 identity를 유지하고 재생성만 금지한다. [작성자]: 윤승종</summary>
        public void MarkSignalingDetached(int actor)
        {
            if (actor == LocalActor) { m_localDetached = true; for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i] != null) { m_peers[i].Detached = true; } } }
            else { Peer peer = FindActor(actor); if (peer != null) { peer.Detached = true; } }
        }

        /// <summary>[기능]: 방 복귀 정책에 사용할 signaling detach 여부다. [작성자]: 윤승종</summary>
        public bool IsSignalingDetached(int actor) => actor == LocalActor ? m_localDetached : (m_localDetached || FindActor(actor)?.Detached == true);

        /// <summary>[기능]: Root 참조/RTC 드라이버를 유지하고 방 identity/구독 외 세션 상태만 비운다. [작성자]: 윤승종</summary>
        public void ResetSession()
        {
            m_sessionStamp++;
            for (int i = 0; i < m_peers.Length; i++)
            {
                Peer peer = m_peers[i];
                if (peer == null) { continue; }
                if (peer.Handle > 0) { m_driver.ClosePeer(peer.Handle); }
                m_heartbeats.UnregisterPeer(peer.Actor); m_peers[i] = null;
            }
            LocalActor = 0; m_hostActor = 0; m_epoch = 0; m_compat = 0;
            m_loopHead = 0; m_loopCount = 0; m_phase = LevelPhase.None; m_hostTick = 0; m_lastInputResetGen = 0;
            m_localDetached = false; m_lastHeartbeatAt = m_clock(); Barrier = new LevelLoadBarrier();
        }

        /// <summary>[기능]: Join/호스트 확정 후 새 epoch를 동일 Root 채널에 설정한다. [작성자]: 윤승종</summary>
        public void ConfigureSession(int local, int host, uint epoch, uint compat)
        {
            if (local <= 0 || host <= 0 || epoch == 0 || m_isDisposed) { throw new ArgumentException("유효하지 않은 P2P 세션입니다."); }
            ResetSession(); LocalActor = local; m_hostActor = host; m_epoch = epoch; m_compat = compat;
        }

        /// <summary>[기능]: 실제 경로 관측과 heartbeat 우선순위를 표시용 상태로 매핑한다. [작성자]: 윤승종</summary>
        public LinkStatus GetLinkStatus(int actor)
        {
            Peer peer = FindActor(actor); if (peer == null) { return LinkStatus.None; }
            UpdateStatus(peer); return peer.Status;
        }

        /// <summary>[기능]: HostPaused 해제 시 실제 경로 상태를 다시 산출해 복원한다. [작성자]: 윤승종</summary>
        private void UpdateStatus(Peer peer)
        {
            LinkStatus status = peer.Failed ? LinkStatus.Failed : LinkStatus.Connecting;
            if (peer.Ready && !peer.Failed)
            {
                status = m_driver.TryGetSelectedPairIsRelay(peer.Handle, out bool relay) ? (relay ? LinkStatus.Relayed : LinkStatus.Direct) : LinkStatus.Connected;
                if (m_heartbeats.TryEvaluate(peer.Actor, m_clock(), out PeerHeartbeatEvaluation heartbeat))
                {
                    if (heartbeat.IsUnstable) { status = LinkStatus.Unstable; }
                    if (peer.Actor == m_hostActor && heartbeat.IsHostPaused) { status = LinkStatus.HostPaused; }
                    if (heartbeat.IsLost) { status = LinkStatus.Failed; }
                }
            }
            if (peer.Status != status) { peer.Status = status; LinkStatusChanged?.Invoke(); }
        }

        /// <summary>[기능]: 파싱 오류가 10초에 10회를 초과하면 링크를 닫는다. [작성자]: 윤승종</summary>
        private void ParseError(Peer peer) { if (peer.Errors.RecordParseErrorAndCheckExceeded(m_clock())) { Fail(peer); } }

        /// <summary>[기능]: foreground/새 Welcome 뒤 상태 재동기화만 요청한다. 입력 reset 신호로 사용하지 않는다. [작성자]: 윤승종</summary>
        private void SendResync()
        {
            var writer = new WireWriter(m_control);
            WireHeader.TryWriteEmptyControlPacket(ref writer, WireMessageType.ResyncRequest, m_epoch, Barrier.CommittedGeneration, 0);
            Send(m_hostActor, WireChannel.Ctrl, writer.WrittenSpan);
        }

        /// <summary>[기능]: 고정 두 슬롯에서 actor를 찾는다. [작성자]: 윤승종</summary>
        private Peer FindActor(int actor)
        {
            for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i]?.Actor == actor) { return m_peers[i]; } }
            return null;
        }

        /// <summary>[기능]: 현재 handle만 수락해 이전 attempt 콜백을 폐기한다. [작성자]: 윤승종</summary>
        private Peer FindHandle(int handle)
        {
            for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i] != null && handle > 0 && m_peers[i].Handle == handle) { return m_peers[i]; } }
            return null;
        }

        /// <summary>[기능]: 명시 종료에서는 외부 이탈 이벤트 없이 모든 링크와 드라이버를 한 번 정리한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            if (m_isDisposed) { return; } m_isDisposed = true;
            for (int i = 0; i < m_peers.Length; i++) { if (m_peers[i]?.Handle > 0) { m_driver.ClosePeer(m_peers[i].Handle); } }
            m_loopCount = 0; m_driver.Dispose();
            MessageReceived = null; PeerReady = null; PeerLeft = null; LocalSignal = null; LinkStatusChanged = null;
        }
    }
}
