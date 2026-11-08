using System;
using System.Runtime.InteropServices;
using NUnit.Framework;
using Semari.Adapters.P2P.Rtc;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class RtcEventQueueTests
    {
        [Test]
        public void DefaultCapacities_MatchDesignSpecification_1024EventsAnd1MiBPayload()
        {
            RtcEventQueue queue = new RtcEventQueue();

            Assert.AreEqual(1024, RtcEventQueue.DefaultEventCapacity);
            Assert.AreEqual(1024 * 1024, RtcEventQueue.DefaultPayloadCapacity);
            Assert.AreEqual(1024, queue.EventCapacity);
            Assert.AreEqual(1024 * 1024, queue.PayloadCapacity);
            Assert.AreEqual(0, queue.Count);
            Assert.AreEqual(0, queue.UsedPayloadBytes);
        }

        [Test]
        public void TryEnqueueAndDequeue_PreservesStrictFifoOrderAndPayloads()
        {
            RtcEventQueue queue = new RtcEventQueue(16, 256);

            RtcEvent offerEv = new RtcEvent(RtcEventKind.LocalOffer, peer: 1, sdp: "v=0\r\n");
            Assert.IsTrue(queue.TryEnqueue(in offerEv, ReadOnlySpan<byte>.Empty));

            byte[] msg1 = new byte[] { 0x01, 0x02, 0x03, 0x04 };
            RtcEvent msg1Ev = new RtcEvent(RtcEventKind.Message, peer: 1, channel: 0, payloadLength: msg1.Length);
            Assert.IsTrue(queue.TryEnqueue(in msg1Ev, msg1));

            byte[] msg2 = new byte[] { 0xAA, 0xBB, 0xCC };
            RtcEvent msg2Ev = new RtcEvent(RtcEventKind.Message, peer: 2, channel: 1, payloadLength: msg2.Length);
            Assert.IsTrue(queue.TryEnqueue(in msg2Ev, msg2));

            Assert.AreEqual(3, queue.Count);
            Assert.AreEqual(7, queue.UsedPayloadBytes);

            Span<byte> buf = stackalloc byte[16];

            Assert.IsTrue(queue.TryDequeue(out RtcEvent out0, buf));
            Assert.AreEqual(RtcEventKind.LocalOffer, out0.Kind);
            Assert.AreEqual(1, out0.Peer);
            Assert.AreEqual("v=0\r\n", out0.Sdp);

            Assert.IsTrue(queue.TryDequeue(out RtcEvent out1, buf));
            Assert.AreEqual(RtcEventKind.Message, out1.Kind);
            Assert.AreEqual(1, out1.Peer);
            Assert.AreEqual(0, out1.Channel);
            Assert.AreEqual(4, out1.PayloadLength);
            CollectionAssert.AreEqual(msg1, buf.Slice(0, 4).ToArray());

            Assert.IsTrue(queue.TryDequeue(out RtcEvent out2, buf));
            Assert.AreEqual(RtcEventKind.Message, out2.Kind);
            Assert.AreEqual(2, out2.Peer);
            Assert.AreEqual(1, out2.Channel);
            Assert.AreEqual(3, out2.PayloadLength);
            CollectionAssert.AreEqual(msg2, buf.Slice(0, 3).ToArray());

            Assert.AreEqual(0, queue.Count);
            Assert.AreEqual(0, queue.UsedPayloadBytes);
        }

        [Test]
        public void TryDequeue_WhenCallerBufferTooSmall_PreservesFrontEventAndPayload()
        {
            RtcEventQueue queue = new RtcEventQueue(8, 128);
            byte[] payload = new byte[] { 10, 20, 30, 40, 50, 60 };
            RtcEvent ev = new RtcEvent(RtcEventKind.Message, peer: 3, channel: 0, payloadLength: payload.Length);

            Assert.IsTrue(queue.TryEnqueue(in ev, payload));
            Assert.AreEqual(1, queue.Count);
            Assert.AreEqual(6, queue.UsedPayloadBytes);

            byte[] smallBuf = new byte[5];
            Assert.IsFalse(queue.TryDequeue(out RtcEvent failedEv, smallBuf));
            Assert.AreEqual(RtcEventKind.None, failedEv.Kind);
            Assert.AreEqual(1, queue.Count);
            Assert.AreEqual(6, queue.UsedPayloadBytes);

            byte[] exactBuf = new byte[6];
            Assert.IsTrue(queue.TryDequeue(out RtcEvent okEv, exactBuf));
            Assert.AreEqual(RtcEventKind.Message, okEv.Kind);
            Assert.AreEqual(6, okEv.PayloadLength);
            CollectionAssert.AreEqual(payload, exactBuf);
            Assert.AreEqual(0, queue.Count);
            Assert.AreEqual(0, queue.UsedPayloadBytes);
        }

        [Test]
        public void PayloadRingWrapAround_ContiguousCopyAcrossBoundary_PreservesDataIntegrity()
        {
            // 페이로드 링 32B에서 tail이 끝에 가까워졌을 때 다음 메시지가 [0..len)으로 wrap 패딩 처리되는지 확인
            RtcEventQueue queue = new RtcEventQueue(16, 32);
            byte[] p1 = new byte[20];
            for (int i = 0; i < p1.Length; i++)
            {
                p1[i] = (byte)(i + 1);
            }

            byte[] p2 = new byte[10];
            for (int i = 0; i < p2.Length; i++)
            {
                p2[i] = (byte)(0x80 + i);
            }

            RtcEvent e1 = new RtcEvent(RtcEventKind.Message, peer: 1, channel: 0, payloadLength: p1.Length);
            RtcEvent e2 = new RtcEvent(RtcEventKind.Message, peer: 1, channel: 0, payloadLength: p2.Length);

            Assert.IsTrue(queue.TryEnqueue(in e1, p1));
            Assert.IsTrue(queue.TryEnqueue(in e2, p2));

            byte[] outBuf = new byte[32];
            Assert.IsTrue(queue.TryDequeue(out RtcEvent d1, outBuf));
            Assert.AreEqual(20, d1.PayloadLength);

            // 이제 head=20, tail=30, 남은 끝 공간=2B, 앞 공간=20B
            // 16B 메시지를 넣으면 끝의 2B를 패딩으로 건너뛰고 [0..16)에 연속 배치되어야 함
            byte[] p3 = new byte[16];
            for (int i = 0; i < p3.Length; i++)
            {
                p3[i] = (byte)(0x40 + i);
            }

            RtcEvent e3 = new RtcEvent(RtcEventKind.Message, peer: 1, channel: 1, payloadLength: p3.Length);
            Assert.IsTrue(queue.TryEnqueue(in e3, p3));

            Assert.IsTrue(queue.TryDequeue(out RtcEvent d2, outBuf));
            Assert.AreEqual(10, d2.PayloadLength);
            CollectionAssert.AreEqual(p2, new ReadOnlySpan<byte>(outBuf, 0, 10).ToArray());

            Assert.IsTrue(queue.TryDequeue(out RtcEvent d3, outBuf));
            Assert.AreEqual(16, d3.PayloadLength);
            CollectionAssert.AreEqual(p3, new ReadOnlySpan<byte>(outBuf, 0, 16).ToArray());
            Assert.AreEqual(0, queue.UsedPayloadBytes);
        }

        [Test]
        public void OverflowPolicy_StateChannelDropsWithoutCtrlFlag_CtrlChannelSetsCtrlOverflowFlag()
        {
            RtcEventQueue queue = new RtcEventQueue(eventCapacity: 2, payloadCapacity: 64);

            byte[] sample = new byte[] { 1, 2, 3, 4 };
            RtcEvent first = new RtcEvent(RtcEventKind.Message, peer: 1, channel: RtcEventQueue.ChannelState, payloadLength: sample.Length);
            RtcEvent second = new RtcEvent(RtcEventKind.Message, peer: 1, channel: RtcEventQueue.ChannelCtrl, payloadLength: sample.Length);

            Assert.IsTrue(queue.TryEnqueue(in first, sample, out bool ctrlOverflow0));
            Assert.IsFalse(ctrlOverflow0);
            Assert.IsTrue(queue.TryEnqueue(in second, sample, out bool ctrlOverflow1));
            Assert.IsFalse(ctrlOverflow1);

            // 이벤트 용량(2) 도달 상태에서 state(ch=1) 메시지 초과 → 드롭 카운터만 증가, isCtrlOverflow=false
            RtcEvent overflowState = new RtcEvent(RtcEventKind.Message, peer: 1, channel: RtcEventQueue.ChannelState, payloadLength: sample.Length);
            Assert.IsFalse(queue.TryEnqueue(in overflowState, sample, out bool isStateCtrlOverflow));
            Assert.IsFalse(isStateCtrlOverflow);
            Assert.AreEqual(1, queue.DroppedStateMessageCount);
            Assert.AreEqual(0, queue.CtrlOverflowCount);

            // 이벤트 용량(2) 도달 상태에서 ctrl(ch=0) 메시지 초과 → CtrlOverflowCount 증가 및 isCtrlOverflow=true
            RtcEvent overflowCtrl = new RtcEvent(RtcEventKind.Message, peer: 1, channel: RtcEventQueue.ChannelCtrl, payloadLength: sample.Length);
            Assert.IsFalse(queue.TryEnqueue(in overflowCtrl, sample, out bool isCtrlOverflow));
            Assert.IsTrue(isCtrlOverflow);
            Assert.AreEqual(1, queue.DroppedStateMessageCount);
            Assert.AreEqual(1, queue.CtrlOverflowCount);
        }

        [Test]
        public void TryEnqueueFromIntPtr_CopiesUnmanagedMemoryIntoFixedRingWithoutCorruption()
        {
            RtcEventQueue queue = new RtcEventQueue(8, 128);
            byte[] source = new byte[] { 0xDE, 0xAD, 0xBE, 0xEF, 0x42 };
            IntPtr unmanagedPtr = Marshal.AllocHGlobal(source.Length);
            try
            {
                Marshal.Copy(source, 0, unmanagedPtr, source.Length);
                Assert.IsTrue(queue.TryEnqueueFromIntPtr(peer: 7, channel: 0, unmanagedPtr, source.Length, out bool isCtrlOverflow));
                Assert.IsFalse(isCtrlOverflow);

                // 원본 비관리 메모리를 덮어써도 이미 고정 링에 복사되었으므로 보존되어야 함
                Marshal.WriteByte(unmanagedPtr, 0, 0x00);
            }
            finally
            {
                Marshal.FreeHGlobal(unmanagedPtr);
            }

            byte[] dest = new byte[8];
            Assert.IsTrue(queue.TryDequeue(out RtcEvent ev, dest));
            Assert.AreEqual(RtcEventKind.Message, ev.Kind);
            Assert.AreEqual(7, ev.Peer);
            Assert.AreEqual(0, ev.Channel);
            Assert.AreEqual(5, ev.PayloadLength);
            CollectionAssert.AreEqual(source, new ReadOnlySpan<byte>(dest, 0, 5).ToArray());
        }

        [Test]
        public void PurgePeerAndClose_RespectsLifecycleContract()
        {
            RtcEventQueue queue = new RtcEventQueue(8, 128);
            byte[] p1 = new byte[] { 1, 2 };
            byte[] p2 = new byte[] { 9, 8, 7 };

            RtcEvent evPeer1 = new RtcEvent(RtcEventKind.Message, peer: 1, channel: 0, payloadLength: p1.Length);
            RtcEvent evPeer2 = new RtcEvent(RtcEventKind.Message, peer: 2, channel: 1, payloadLength: p2.Length);

            Assert.IsTrue(queue.TryEnqueue(in evPeer1, p1));
            Assert.IsTrue(queue.TryEnqueue(in evPeer2, p2));

            queue.PurgePeer(1);
            Assert.AreEqual(1, queue.Count);
            Assert.AreEqual(3, queue.UsedPayloadBytes);

            byte[] dest = new byte[8];
            Assert.IsTrue(queue.TryDequeue(out RtcEvent remaining, dest));
            Assert.AreEqual(2, remaining.Peer);
            CollectionAssert.AreEqual(p2, new ReadOnlySpan<byte>(dest, 0, 3).ToArray());

            queue.Close();
            Assert.IsTrue(queue.IsClosed);
            Assert.IsFalse(queue.TryEnqueue(in evPeer2, p2));
        }
    }
}
