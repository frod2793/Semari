using System;
using System.Runtime.InteropServices;

namespace Semari.Adapters.P2P.Rtc
{
    /// <summary>
    /// [기능]: 네이티브(libdatachannel) 콜백 스레드 및 브라우저(.jslib) 이벤트에서 적재하고
    ///         메인 스레드 Update(TryPollEvent)에서 꺼내는 고정 용량(1024 이벤트, 1 MiB 페이로드 링) 스레드 안전 이벤트 큐.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RtcEventQueue
    {
        #region 상수 (Constants)
        public const int DefaultEventCapacity = 1024;
        public const int DefaultPayloadCapacity = 1024 * 1024; // 1 MiB
        public const byte ChannelCtrl = 0;
        public const byte ChannelState = 1;
        #endregion

        #region 내부 타입 (Internal Types)
        private struct QueuedEntry
        {
            public RtcEvent Event;
            public int PayloadOffset;
        }
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly object m_lock = new object();
        private readonly QueuedEntry[] m_entries;
        private readonly byte[] m_payloadRing;
        private readonly int m_eventCapacity;
        private readonly int m_payloadCapacity;

        private int m_eventHead;
        private int m_eventTail;
        private int m_eventCount;

        private int m_payloadHead;
        private int m_payloadTail;
        private int m_payloadUsedBytes;

        private int m_droppedStateMessageCount;
        private int m_ctrlOverflowCount;
        private bool m_isClosed;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 최대 수용 가능한 이벤트 슬롯 개수.
        /// [작성자]: 윤승종
        /// </summary>
        public int EventCapacity => m_eventCapacity;

        /// <summary>
        /// [기능]: 최대 수용 가능한 바이너리 페이로드 바이트 용량.
        /// [작성자]: 윤승종
        /// </summary>
        public int PayloadCapacity => m_payloadCapacity;

        /// <summary>
        /// [기능]: 현재 큐에 대기 중인 이벤트 개수.
        /// [작성자]: 윤승종
        /// </summary>
        public int Count
        {
            get
            {
                lock (m_lock)
                {
                    return m_eventCount;
                }
            }
        }

        /// <summary>
        /// [기능]: 현재 페이로드 링 버퍼에서 점유 중인 바이트 수(패딩 포함).
        /// [작성자]: 윤승종
        /// </summary>
        public int UsedPayloadBytes
        {
            get
            {
                lock (m_lock)
                {
                    return m_payloadUsedBytes;
                }
            }
        }

        /// <summary>
        /// [기능]: 큐 또는 페이로드 용량 초과로 드롭된 state(채널 1) 메시지 누적 횟수.
        /// [작성자]: 윤승종
        /// </summary>
        public int DroppedStateMessageCount
        {
            get
            {
                lock (m_lock)
                {
                    return m_droppedStateMessageCount;
                }
            }
        }

        /// <summary>
        /// [기능]: 큐 또는 페이로드 용량 초과로 실패 처리된 ctrl(채널 0) 또는 제어 이벤트 누적 횟수.
        /// [작성자]: 윤승종
        /// </summary>
        public int CtrlOverflowCount
        {
            get
            {
                lock (m_lock)
                {
                    return m_ctrlOverflowCount;
                }
            }
        }

        /// <summary>
        /// [기능]: 큐가 종료(Close)되어 신규 이벤트 적재를 거부하는지 여부.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsClosed
        {
            get
            {
                lock (m_lock)
                {
                    return m_isClosed;
                }
            }
        }
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 지정한 이벤트 슬롯 수와 페이로드 링 바이트 용량으로 고정 크기 큐를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public RtcEventQueue(int eventCapacity = DefaultEventCapacity, int payloadCapacity = DefaultPayloadCapacity)
        {
            if (eventCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(eventCapacity), "[RtcEventQueue] 이벤트 용량은 1 이상이어야 합니다.");
            }

            if (payloadCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(payloadCapacity), "[RtcEventQueue] 페이로드 용량은 1 이상이어야 합니다.");
            }

            m_eventCapacity = eventCapacity;
            m_payloadCapacity = payloadCapacity;
            m_entries = new QueuedEntry[eventCapacity];
            m_payloadRing = new byte[payloadCapacity];
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: Span 기반 바이너리 페이로드(또는 빈 페이로드)와 함께 이벤트를 고정 큐에 적재한다.
        ///         초과 시 state(ch=1) 메시지는 드롭하며, ctrl(ch=0) 또는 일반 이벤트 초과는 isCtrlOverflow=true로 알린다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryEnqueue(in RtcEvent ev, ReadOnlySpan<byte> payload, out bool isCtrlOverflow)
        {
            isCtrlOverflow = false;
            if (ev.Kind == RtcEventKind.None || ev.Peer <= 0)
            {
                return false;
            }

            int payloadLength = ev.Kind == RtcEventKind.Message ? payload.Length : 0;
            if (payloadLength < 0 || (ev.Kind == RtcEventKind.Message && ev.PayloadLength != payload.Length))
            {
                return false;
            }

            lock (m_lock)
            {
                if (m_isClosed)
                {
                    return false;
                }

                if (!TryReserveSlotLocked(ev, payloadLength, out int writeOffset, out isCtrlOverflow))
                {
                    return false;
                }

                if (payloadLength > 0)
                {
                    payload.CopyTo(m_payloadRing.AsSpan(writeOffset, payloadLength));
                }

                CommitSlotLocked(in ev, payloadLength, writeOffset);
                return true;
            }
        }

        /// <summary>
        /// [기능]: 오버플로 구분 출력 없이 Span 페이로드와 함께 이벤트를 적재한다(N3a·N3b 공용 간편 오버로드).
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryEnqueue(in RtcEvent ev, ReadOnlySpan<byte> payload)
        {
            return TryEnqueue(in ev, payload, out _);
        }

        /// <summary>
        /// [기능]: 네이티브 콜백의 비관리 포인터(IntPtr)에서 메시지별 byte[] 할당 없이 고정 페이로드 링으로 직접 복사해 적재한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryEnqueueFromIntPtr(
            int peer,
            byte channel,
            IntPtr payloadPtr,
            int payloadLength,
            out bool isCtrlOverflow)
        {
            isCtrlOverflow = false;
            if (peer <= 0 || payloadLength < 0)
            {
                return false;
            }

            if (payloadLength > 0 && payloadPtr == IntPtr.Zero)
            {
                return false;
            }

            RtcEvent ev = new RtcEvent(
                kind: RtcEventKind.Message,
                peer: peer,
                channel: channel,
                payloadLength: payloadLength);

            lock (m_lock)
            {
                if (m_isClosed)
                {
                    return false;
                }

                if (!TryReserveSlotLocked(ev, payloadLength, out int writeOffset, out isCtrlOverflow))
                {
                    return false;
                }

                if (payloadLength > 0)
                {
                    Marshal.Copy(payloadPtr, m_payloadRing, writeOffset, payloadLength);
                }

                CommitSlotLocked(in ev, payloadLength, writeOffset);
                return true;
            }
        }

        /// <summary>
        /// [기능]: 메인 스레드에서 다음 이벤트를 꺼내고, Message 이벤트인 경우 caller 소유 payloadBuffer에 복사한다.
        ///         payloadBuffer 크기가 PayloadLength보다 작으면 이벤트를 소비하지 않고 큐 앞단에 그대로 보존하며 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryDequeue(out RtcEvent ev, Span<byte> payloadBuffer)
        {
            lock (m_lock)
            {
                if (m_eventCount == 0)
                {
                    ev = default;
                    return false;
                }

                QueuedEntry headEntry = m_entries[m_eventHead];
                int payloadLength = headEntry.Event.PayloadLength;

                if (payloadLength > 0)
                {
                    if (payloadBuffer.Length < payloadLength)
                    {
                        ev = default;
                        return false;
                    }

                    ReadOnlySpan<byte> source = new ReadOnlySpan<byte>(m_payloadRing, headEntry.PayloadOffset, payloadLength);
                    source.CopyTo(payloadBuffer.Slice(0, payloadLength));
                    ReleasePayloadLocked(headEntry.PayloadOffset, payloadLength);
                }

                ev = headEntry.Event;
                m_entries[m_eventHead] = default;
                m_eventHead = (m_eventHead + 1) % m_eventCapacity;
                m_eventCount--;

                if (m_eventCount == 0)
                {
                    m_payloadHead = 0;
                    m_payloadTail = 0;
                    m_payloadUsedBytes = 0;
                }

                return true;
            }
        }

        /// <summary>
        /// [기능]: 특정 피어가 이미 닫혔더라도 큐에 피어 상태 종료(PeerState=Closed/Failed) 이벤트를 최우선 보장하기 위해
        ///         필요 시 대기 중인 state(ch=1) 메시지들을 제거하여 슬롯을 확보한 뒤 적재한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryEnqueueTerminalPeerState(int peer, RtcPeerState terminalState)
        {
            if (peer <= 0 || (terminalState != RtcPeerState.Failed && terminalState != RtcPeerState.Closed))
            {
                return false;
            }

            RtcEvent ev = new RtcEvent(
                kind: RtcEventKind.PeerState,
                peer: peer,
                peerState: terminalState);

            lock (m_lock)
            {
                if (m_isClosed)
                {
                    return false;
                }

                if (m_eventCount >= m_eventCapacity)
                {
                    EvictOldestStateMessageLocked();
                }

                if (m_eventCount >= m_eventCapacity)
                {
                    return false;
                }

                CommitSlotLocked(in ev, 0, 0);
                return true;
            }
        }

        /// <summary>
        /// [기능]: 지정한 로컬 peer handle에 속한 대기 중인 이벤트를 모두 큐에서 제거한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PurgePeer(int peer)
        {
            if (peer <= 0)
            {
                return;
            }

            lock (m_lock)
            {
                if (m_eventCount == 0)
                {
                    return;
                }

                RebuildWithoutFilteredEntriesLocked(peer, removeOnlySingleStateMessage: false);
            }
        }

        /// <summary>
        /// [기능]: 큐를 닫고 모든 대기 이벤트와 페이로드 링 상태를 초기화한다. 이후 TryEnqueue는 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Close()
        {
            lock (m_lock)
            {
                m_isClosed = true;
                Array.Clear(m_entries, 0, m_entries.Length);
                m_eventHead = 0;
                m_eventTail = 0;
                m_eventCount = 0;
                m_payloadHead = 0;
                m_payloadTail = 0;
                m_payloadUsedBytes = 0;
            }
        }

        /// <summary>
        /// [기능]: 닫힌 상태를 포함해 큐의 모든 항목과 통계를 초기 상태로 되돌린다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset()
        {
            lock (m_lock)
            {
                m_isClosed = false;
                Array.Clear(m_entries, 0, m_entries.Length);
                m_eventHead = 0;
                m_eventTail = 0;
                m_eventCount = 0;
                m_payloadHead = 0;
                m_payloadTail = 0;
                m_payloadUsedBytes = 0;
                m_droppedStateMessageCount = 0;
                m_ctrlOverflowCount = 0;
            }
        }
        #endregion

        #region 내부 헬퍼 (Private Helpers)
        /// <summary>
        /// [기능]: 락 내부에서 이벤트 슬롯과 연속 페이로드 링 공간을 계산·예약한다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool TryReserveSlotLocked(
            in RtcEvent ev,
            int payloadLength,
            out int writeOffset,
            out bool isCtrlOverflow)
        {
            writeOffset = 0;
            isCtrlOverflow = false;
            bool isStateMessage = ev.Kind == RtcEventKind.Message && ev.Channel == ChannelState;

            if (m_eventCount >= m_eventCapacity)
            {
                RecordOverflowLocked(isStateMessage, out isCtrlOverflow);
                return false;
            }

            if (payloadLength == 0)
            {
                return true;
            }

            if (payloadLength > m_payloadCapacity)
            {
                RecordOverflowLocked(isStateMessage, out isCtrlOverflow);
                return false;
            }

            int availableBytes = m_payloadCapacity - m_payloadUsedBytes;
            if (payloadLength > availableBytes)
            {
                RecordOverflowLocked(isStateMessage, out isCtrlOverflow);
                return false;
            }

            if (m_payloadUsedBytes == 0)
            {
                m_payloadHead = 0;
                m_payloadTail = 0;
            }

            int contiguousToEnd = m_payloadCapacity - m_payloadTail;
            if (payloadLength <= contiguousToEnd)
            {
                writeOffset = m_payloadTail;
                m_payloadTail = (m_payloadTail + payloadLength) % m_payloadCapacity;
                m_payloadUsedBytes += payloadLength;
                return true;
            }

            // 링 끝에 연속 공간이 부족하면 패딩(padding)을 포함해 앞쪽[0..payloadLength)에 연속 배치 가능한지 확인한다.
            int requiredWithWrapPadding = contiguousToEnd + payloadLength;
            if (requiredWithWrapPadding > availableBytes)
            {
                RecordOverflowLocked(isStateMessage, out isCtrlOverflow);
                return false;
            }

            writeOffset = 0;
            m_payloadTail = payloadLength % m_payloadCapacity;
            m_payloadUsedBytes += requiredWithWrapPadding;
            return true;
        }

        /// <summary>
        /// [기능]: 락 내부에서 예약된 슬롯에 이벤트를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CommitSlotLocked(in RtcEvent ev, int payloadLength, int writeOffset)
        {
            RtcEvent storedEvent = payloadLength == ev.PayloadLength
                ? ev
                : new RtcEvent(
                    ev.Kind,
                    ev.Peer,
                    ev.Channel,
                    ev.PeerState,
                    payloadLength,
                    ev.Sdp,
                    ev.Candidate,
                    ev.Mid,
                    ev.IsVisible);

            m_entries[m_eventTail] = new QueuedEntry
            {
                Event = storedEvent,
                PayloadOffset = writeOffset
            };
            m_eventTail = (m_eventTail + 1) % m_eventCapacity;
            m_eventCount++;
        }

        /// <summary>
        /// [기능]: 락 내부에서 디큐된 페이로드 구간의 바이트(앞선 wrap 패딩 포함)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ReleasePayloadLocked(int payloadOffset, int payloadLength)
        {
            int paddingBytes = 0;
            if (payloadOffset != m_payloadHead)
            {
                // wrap으로 인해 m_payloadHead..m_payloadCapacity 구간이 패딩으로 건너뛰어진 경우
                paddingBytes = m_payloadCapacity - m_payloadHead;
            }

            int totalReleased = paddingBytes + payloadLength;
            m_payloadHead = (payloadOffset + payloadLength) % m_payloadCapacity;
            m_payloadUsedBytes -= totalReleased;
            if (m_payloadUsedBytes <= 0)
            {
                m_payloadUsedBytes = 0;
                m_payloadHead = 0;
                m_payloadTail = 0;
            }
        }

        /// <summary>
        /// [기능]: 락 내부에서 state 드롭과 ctrl 오버플로 카운터를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RecordOverflowLocked(bool isStateMessage, out bool isCtrlOverflow)
        {
            if (isStateMessage)
            {
                m_droppedStateMessageCount++;
                isCtrlOverflow = false;
            }
            else
            {
                m_ctrlOverflowCount++;
                isCtrlOverflow = true;
            }
        }

        /// <summary>
        /// [기능]: 종단 상태(Failed/Closed) 적재 슬롯을 확보하기 위해 가장 오래된 state 메시지 1개를 제거한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void EvictOldestStateMessageLocked()
        {
            RebuildWithoutFilteredEntriesLocked(targetPeerToPurge: -1, removeOnlySingleStateMessage: true);
        }

        /// <summary>
        /// [기능]: 피어 제거 또는 state 메시지 1건 축출 시 링 버퍼의 순서와 페이로드 오프셋을 재정렬한다.
        ///         (ClosePeer/오버플로 예외 경로에서만 호출되며 정상 틱 경로에서는 호출되지 않는다.)
        /// [작성자]: 윤승종
        /// </summary>
        private void RebuildWithoutFilteredEntriesLocked(int targetPeerToPurge, bool removeOnlySingleStateMessage)
        {
            int originalCount = m_eventCount;
            if (originalCount == 0)
            {
                return;
            }

            QueuedEntry[] keptEntries = new QueuedEntry[originalCount];
            byte[] compactPayload = new byte[m_payloadCapacity];
            int keptCount = 0;
            int compactOffset = 0;
            bool removedStateOnce = false;

            for (int i = 0; i < originalCount; i++)
            {
                int idx = (m_eventHead + i) % m_eventCapacity;
                QueuedEntry entry = m_entries[idx];

                bool shouldRemove = false;
                if (targetPeerToPurge > 0 && entry.Event.Peer == targetPeerToPurge)
                {
                    shouldRemove = true;
                }
                else if (removeOnlySingleStateMessage &&
                         !removedStateOnce &&
                         entry.Event.Kind == RtcEventKind.Message &&
                         entry.Event.Channel == ChannelState)
                {
                    shouldRemove = true;
                    removedStateOnce = true;
                    m_droppedStateMessageCount++;
                }

                if (shouldRemove)
                {
                    continue;
                }

                int len = entry.Event.PayloadLength;
                int newOffset = 0;
                if (len > 0)
                {
                    newOffset = compactOffset;
                    Buffer.BlockCopy(m_payloadRing, entry.PayloadOffset, compactPayload, newOffset, len);
                    compactOffset += len;
                }

                keptEntries[keptCount++] = new QueuedEntry
                {
                    Event = entry.Event,
                    PayloadOffset = newOffset
                };
            }

            Array.Clear(m_entries, 0, m_entries.Length);
            for (int i = 0; i < keptCount; i++)
            {
                m_entries[i] = keptEntries[i];
            }

            if (compactOffset > 0)
            {
                Buffer.BlockCopy(compactPayload, 0, m_payloadRing, 0, compactOffset);
            }

            m_eventHead = 0;
            m_eventTail = keptCount % m_eventCapacity;
            m_eventCount = keptCount;
            m_payloadHead = 0;
            m_payloadTail = compactOffset % m_payloadCapacity;
            m_payloadUsedBytes = compactOffset;
        }
        #endregion
    }
}
