using System;
using System.Collections.Generic;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 현재 세대에서 호스트가 승인한 이모지를 중복 없이 전달한다. [작성자]: 윤승종</summary>
    public sealed class EmojiChannelAdapter : IEmojiPort, IDisposable
    {
        private readonly IGameChannel m_channel;
        private readonly ILobbyPort m_lobby;
        private readonly ILevelFlowPort m_flow;
        private readonly ILevelStatePort m_level;
        private readonly Dictionary<int, uint> m_requests = new Dictionary<int, uint>();
        private readonly Dictionary<int, uint> m_events = new Dictionary<int, uint>();
        private uint m_sequence;
        private int m_generation;
        private bool m_disposed;
        public event Action<EmojiEvent> Received;
        public EmojiChannelAdapter(IGameChannel channel, ILobbyPort lobby, ILevelFlowPort flow, ILevelStatePort level)
        {
            m_channel = channel;
            m_lobby = lobby;
            m_flow = flow;
            m_level = level;
            m_channel.MessageReceived += OnMessage;
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public void RequestEmoji(EmojiKind kind)
        {
            if (m_disposed || (byte)kind > 3 || m_level.Current.Phase != LevelPhase.Playing || m_lobby.Current.FindSlot(m_channel.LocalActor) < 0)
            {
                return;
            }

            int generation = m_flow.CurrentLevelLoad.Generation;
            if (generation <= 0 || generation > ushort.MaxValue)
            {
                return;
            }

            ResetGeneration(generation);
            if (m_sequence == uint.MaxValue)
            {
                return;
            }

            m_sequence++;
            m_channel.Send(m_lobby.Current.HostPlayerId, WireChannel.Ctrl, EmojiWireCodec.EncodeRequest(0, (ushort)generation, m_sequence, kind));
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnMessage(int actor, WireChannel channel, ReadOnlySpan<byte> bytes)
        {
            if (m_disposed || channel != WireChannel.Ctrl || !WireHeader.TryRead(bytes, out WireHeader header))
            {
                return;
            }

            if (header.MessageType != WireMessageType.EmojiRequest && header.MessageType != WireMessageType.EmojiEvent)
            {
                return;
            }

            int generation = m_flow.CurrentLevelLoad.Generation;
            if (generation <= 0 || header.LevelGeneration != generation || m_level.Current.Phase != LevelPhase.Playing)
            {
                return;
            }

            ResetGeneration(generation);
            if (header.MessageType == WireMessageType.EmojiRequest)
            {
                if (!m_channel.IsHost || m_lobby.Current.FindSlot(actor) < 0 || !EmojiWireCodec.TryReadRequest(bytes, out uint sequence, out EmojiKind kind))
                {
                    return;
                }

                if (!AcceptSequence(m_requests, actor, sequence))
                {
                    return;
                }

                byte[] packet = EmojiWireCodec.EncodeEvent(0, (ushort)generation, actor, sequence, kind);
                m_channel.Broadcast(WireChannel.Ctrl, packet);
                m_channel.Send(m_channel.LocalActor, WireChannel.Ctrl, packet);
            }
            else
            {
                if (actor != m_lobby.Current.HostPlayerId || !EmojiWireCodec.TryReadEvent(bytes, out EmojiEvent value) || m_lobby.Current.FindSlot(value.PlayerId) < 0)
                {
                    return;
                }

                if (!AcceptSequence(m_events, value.PlayerId, value.Sequence))
                {
                    return;
                }

                Received?.Invoke(value);
            }
        }

        /// <summary>[기능]: 플레이어별 마지막 sequence보다 새로운 요청만 승인한다. [작성자]: 윤승종</summary>
        private static bool AcceptSequence(Dictionary<int, uint> values, int actor, uint sequence)
        {
            if (values.TryGetValue(actor, out uint previous) && sequence <= previous)
            {
                return false;
            }
            values[actor] = sequence;
            return true;
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void ResetGeneration(int generation)
        {
            if (m_generation == generation)
            {
                return;
            }

            m_generation = generation;
            m_sequence = 0;
            m_requests.Clear();
            m_events.Clear();
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            if (m_disposed)
            {
                return;
            }

            m_disposed = true;
            m_channel.MessageReceived -= OnMessage;
            Received = null;
            m_requests.Clear();
            m_events.Clear();
        }
    }
}
