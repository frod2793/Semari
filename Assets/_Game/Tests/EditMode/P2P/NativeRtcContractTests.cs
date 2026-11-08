using System;
using System.Reflection;
using System.Text;
using System.Runtime.InteropServices;
using AOT;
using NUnit.Framework;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Rtc.Native;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class NativeRtcContractTests
    {
        [Test]
        public void NativeStructLayouts_MatchLibDataChannelV0246_64BitCAbiSizesAndFieldOffsets()
        {
            Assert.AreEqual(
                LibDataChannelApi.ExpectedPointerSize64,
                IntPtr.Size,
                "64비트 타깃(Windows x64 / macOS universal) 포인터 크기 검증");

            // 1. rtcConfiguration (56 bytes on 64-bit, include/rtc/rtc.h:187-202)
            Type configType = typeof(LibDataChannelApi.RtcNativeConfiguration);
            Assert.AreEqual(LibDataChannelApi.ExpectedConfigurationSize64, Marshal.SizeOf<LibDataChannelApi.RtcNativeConfiguration>());
            Assert.AreEqual(0, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.IceServers)));
            Assert.AreEqual(8, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.IceServersCount)));
            Assert.AreEqual(16, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.ProxyServer)));
            Assert.AreEqual(24, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.BindAddress)));
            Assert.AreEqual(32, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.CertificateType)));
            Assert.AreEqual(36, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.IceTransportPolicy)));
            Assert.AreEqual(40, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.EnableIceTcp)));
            Assert.AreEqual(41, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.EnableIceUdpMux)));
            Assert.AreEqual(42, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.DisableAutoNegotiation)));
            Assert.AreEqual(43, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.ForceMediaTransport)));
            Assert.AreEqual(44, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.PortRangeBegin)));
            Assert.AreEqual(46, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.PortRangeEnd)));
            Assert.AreEqual(48, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.Mtu)));
            Assert.AreEqual(52, (int)Marshal.OffsetOf(configType, nameof(LibDataChannelApi.RtcNativeConfiguration.MaxMessageSize)));

            // 2. rtcReliability (12 bytes, include/rtc/rtc.h:265-270)
            Type relType = typeof(LibDataChannelApi.RtcNativeReliability);
            Assert.AreEqual(LibDataChannelApi.ExpectedReliabilitySize, Marshal.SizeOf<LibDataChannelApi.RtcNativeReliability>());
            Assert.AreEqual(0, (int)Marshal.OffsetOf(relType, nameof(LibDataChannelApi.RtcNativeReliability.Unordered)));
            Assert.AreEqual(1, (int)Marshal.OffsetOf(relType, nameof(LibDataChannelApi.RtcNativeReliability.Unreliable)));
            Assert.AreEqual(4, (int)Marshal.OffsetOf(relType, nameof(LibDataChannelApi.RtcNativeReliability.MaxPacketLifeTime)));
            Assert.AreEqual(8, (int)Marshal.OffsetOf(relType, nameof(LibDataChannelApi.RtcNativeReliability.MaxRetransmits)));

            // 3. rtcDataChannelInit (32 bytes on 64-bit, include/rtc/rtc.h:272-278)
            Type dcInitType = typeof(LibDataChannelApi.RtcNativeDataChannelInit);
            Assert.AreEqual(LibDataChannelApi.ExpectedDataChannelInitSize64, Marshal.SizeOf<LibDataChannelApi.RtcNativeDataChannelInit>());
            Assert.AreEqual(0, (int)Marshal.OffsetOf(dcInitType, nameof(LibDataChannelApi.RtcNativeDataChannelInit.Reliability)));
            Assert.AreEqual(16, (int)Marshal.OffsetOf(dcInitType, nameof(LibDataChannelApi.RtcNativeDataChannelInit.Protocol)));
            Assert.AreEqual(24, (int)Marshal.OffsetOf(dcInitType, nameof(LibDataChannelApi.RtcNativeDataChannelInit.Negotiated)));
            Assert.AreEqual(25, (int)Marshal.OffsetOf(dcInitType, nameof(LibDataChannelApi.RtcNativeDataChannelInit.ManualStream)));
            Assert.AreEqual(26, (int)Marshal.OffsetOf(dcInitType, nameof(LibDataChannelApi.RtcNativeDataChannelInit.Stream)));

            // 4. rtcSctpSettings (48 bytes, include/rtc/rtc.h:521-534)
            Assert.AreEqual(LibDataChannelApi.ExpectedSctpSettingsSize, Marshal.SizeOf<LibDataChannelApi.RtcNativeSctpSettings>());
        }

        [Test]
        public void NativeEnums_Use4ByteCIntUnderlyingType()
        {
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(LibDataChannelApi.RtcNativeState)));
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(LibDataChannelApi.RtcNativeIceState)));
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(LibDataChannelApi.RtcNativeGatheringState)));
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(LibDataChannelApi.RtcNativeSignalingState)));
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(LibDataChannelApi.RtcNativeLogLevel)));
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(LibDataChannelApi.RtcNativeCertificateType)));
            Assert.AreEqual(typeof(int), Enum.GetUnderlyingType(typeof(LibDataChannelApi.RtcNativeTransportPolicy)));
        }

        [Test]
        public void ChannelInitPresets_MatchCtrlAndStateNegotiatedChannelContract()
        {
            LibDataChannelApi.RtcNativeDataChannelInit ctrlInit = LibDataChannelApi.CreateCtrlChannelInit();
            Assert.IsTrue(ctrlInit.Negotiated);
            Assert.IsTrue(ctrlInit.ManualStream);
            Assert.AreEqual(0, ctrlInit.Stream);
            Assert.IsFalse(ctrlInit.Reliability.Unordered);
            Assert.IsFalse(ctrlInit.Reliability.Unreliable);
            Assert.AreEqual(0u, ctrlInit.Reliability.MaxRetransmits);
            Assert.AreEqual(0u, ctrlInit.Reliability.MaxPacketLifeTime);

            LibDataChannelApi.RtcNativeDataChannelInit stateInit = LibDataChannelApi.CreateStateChannelInit();
            Assert.IsTrue(stateInit.Negotiated);
            Assert.IsTrue(stateInit.ManualStream);
            Assert.AreEqual(1, stateInit.Stream);
            Assert.IsTrue(stateInit.Reliability.Unordered);
            Assert.IsTrue(stateInit.Reliability.Unreliable);
            Assert.AreEqual(0u, stateInit.Reliability.MaxRetransmits);
            Assert.AreEqual(0u, stateInit.Reliability.MaxPacketLifeTime);

            LibDataChannelApi.RtcNativeConfiguration peerCfg = LibDataChannelApi.CreatePeerConfiguration(IntPtr.Zero, 0, forceRelay: true);
            Assert.IsTrue(peerCfg.DisableAutoNegotiation);
            Assert.IsFalse(peerCfg.ForceMediaTransport);
            Assert.AreEqual(LibDataChannelApi.RtcNativeTransportPolicy.Relay, peerCfg.IceTransportPolicy);
        }

        [Test]
        public void CallbackMethodsAndDelegates_HaveCdeclAndMonoPInvokeCallbackAndStaticReadonlyRooting()
        {
            // 모든 콜백 델리게이트가 UnmanagedFunctionPointer(CallingConvention.Cdecl)인지 확인
            Type[] delegateTypes = new Type[]
            {
                typeof(LibDataChannelApi.RtcLogCallback),
                typeof(LibDataChannelApi.RtcDescriptionCallback),
                typeof(LibDataChannelApi.RtcCandidateCallback),
                typeof(LibDataChannelApi.RtcStateChangeCallback),
                typeof(LibDataChannelApi.RtcIceStateChangeCallback),
                typeof(LibDataChannelApi.RtcGatheringStateCallback),
                typeof(LibDataChannelApi.RtcSignalingStateCallback),
                typeof(LibDataChannelApi.RtcDataChannelCallback),
                typeof(LibDataChannelApi.RtcOpenCallback),
                typeof(LibDataChannelApi.RtcClosedCallback),
                typeof(LibDataChannelApi.RtcErrorCallback),
                typeof(LibDataChannelApi.RtcMessageCallback),
                typeof(LibDataChannelApi.RtcBufferedAmountLowCallback),
                typeof(LibDataChannelApi.RtcAvailableCallback)
            };

            for (int i = 0; i < delegateTypes.Length; i++)
            {
                UnmanagedFunctionPointerAttribute attr = delegateTypes[i].GetCustomAttribute<UnmanagedFunctionPointerAttribute>();
                Assert.IsNotNull(attr, $"{delegateTypes[i].Name}에 UnmanagedFunctionPointer 특성이 없습니다.");
                Assert.AreEqual(CallingConvention.Cdecl, attr.CallingConvention);
            }

            // NativeRtcDriver의 모든 정적 콜백 필드가 static readonly로 루팅되어 있고 대상 메서드에 [MonoPInvokeCallback]이 붙어 있는지 검증
            FieldInfo[] staticFields = typeof(NativeRtcDriver).GetFields(BindingFlags.NonPublic | BindingFlags.Static);
            int rootedDelegateCount = 0;
            for (int i = 0; i < staticFields.Length; i++)
            {
                FieldInfo field = staticFields[i];
                if (!typeof(Delegate).IsAssignableFrom(field.FieldType))
                {
                    continue;
                }

                Assert.IsTrue(field.IsInitOnly, $"{field.Name} 델리게이트 필드는 static readonly여야 합니다.");
                Delegate del = field.GetValue(null) as Delegate;
                Assert.IsNotNull(del, $"{field.Name} 델리게이트 인스턴스가 null입니다.");
                Assert.IsTrue(del.Method.IsStatic, $"{del.Method.Name} 콜백 메서드는 static이어야 합니다.");
                MonoPInvokeCallbackAttribute aotAttr = del.Method.GetCustomAttribute<MonoPInvokeCallbackAttribute>();
                Assert.IsNotNull(aotAttr, $"{del.Method.Name}에 [MonoPInvokeCallback] 특성이 없습니다.");
                rootedDelegateCount++;
            }

            Assert.AreEqual(9, rootedDelegateCount);
        }

        [Test]
        public void IceServerUriFormatting_FormatsStunAndTurnCredentialsPerRfc3986()
        {
            RtcIceServer stun = new RtcIceServer("stun:stun.l.google.com:19302");
            Assert.AreEqual("stun:stun.l.google.com:19302", NativeRtcDriver.FormatLibDataChannelIceServerUri(in stun));

            RtcIceServer turn = new RtcIceServer("turn:standard.relay.metered.ca:80?transport=tcp", "user:1", "p@ss/2");
            Assert.AreEqual(
                "turn://user%3A1:p%40ss%2F2@standard.relay.metered.ca:80?transport=tcp",
                NativeRtcDriver.FormatLibDataChannelIceServerUri(in turn));
        }

        [Test]
        public void CreatePeer_WhenNativeDllIsMissing_FailsHonestlyWithoutFakeConnectedEvent()
        {
            using NativeRtcDriver driver = new NativeRtcDriver();
            RtcPeerConfig config = new RtcPeerConfig(
                new RtcIceServer[] { new RtcIceServer("stun:stun.l.google.com:19302") },
                forceRelay: false);

            int peer = driver.CreatePeer(in config);
            // DLL이 배치되지 않은 EditMode 환경에서는 -1을 정직하게 반환하고 가짜 Connected 이벤트를 생성하지 않아야 한다.
            if (peer < 0)
            {
                Assert.AreEqual(-1, peer);
                Assert.AreEqual(0, driver.ActivePeerCount);
                Assert.AreEqual(0, driver.PendingRetiredHandleCount);
                Span<byte> buf = stackalloc byte[64];
                Assert.IsFalse(driver.TryPollEvent(out RtcEvent ev, buf));
                Assert.AreEqual(RtcEventKind.None, ev.Kind);
            }
        }

        [Test]
        public void NativePeerContext_QuiescenceAndNegotiationGuards_EnforceSingleOfferAnswerAndCtrlOverflowFailure()
        {
            RtcEventQueue queue = new RtcEventQueue(4, 64);
            NativeRtcDriver.NativePeerContext context = new NativeRtcDriver.NativePeerContext(1, queue)
            {
                NativeCtrlDcId = 10,
                NativeStateDcId = 11
            };

            // 1. 채널 매핑 검증
            Assert.IsTrue(context.TryResolveLogicalChannel(10, out byte ctrlCh));
            Assert.AreEqual(0, ctrlCh);
            Assert.IsTrue(context.TryResolveLogicalChannel(11, out byte stateCh));
            Assert.AreEqual(1, stateCh);
            Assert.IsFalse(context.TryResolveLogicalChannel(99, out _));

            // 2. 중복 협상 방지: Offer는 1회만 허용, Answer는 원격 Offer 적용 후 1회만 허용
            Assert.IsTrue(context.TryMarkOfferRequested());
            Assert.IsFalse(context.TryMarkOfferRequested());
            Assert.IsFalse(context.TryMarkAnswerRequested(), "원격 Offer 적용 전에는 Answer 요청이 거부되어야 합니다.");
            context.MarkRemoteOfferApplied();
            Assert.IsTrue(context.TryMarkAnswerRequested());
            Assert.IsFalse(context.TryMarkAnswerRequested(), "중복 Answer 요청은 거부되어야 합니다.");

            // 3. ctrl 오버플로 실패 신호 보존 및 1회 소비
            Assert.IsFalse(context.HasPendingCtrlOverflowFailure);
            context.SignalCtrlOverflowFailure();
            Assert.IsTrue(context.HasPendingCtrlOverflowFailure);
            Assert.IsTrue(context.TryConsumeCtrlOverflowFailure());
            Assert.IsFalse(context.HasPendingCtrlOverflowFailure);

            // 4. 콜백 진입/종료 및 Quiescence 후 GCHandle 해제 가능 판정
            Assert.IsFalse(context.IsQuiescentForFree());
            Assert.IsTrue(context.TryEnterCallback());
            Assert.IsTrue(context.TryBeginClose());
            Assert.IsFalse(context.TryBeginClose(), "중복 닫기는 false여야 합니다.");
            Assert.IsFalse(context.TryEnterCallback(), "닫힘 시작 후 새 콜백 진입은 거부되어야 합니다.");

            context.MarkNativeDeleted();
            Assert.IsFalse(context.IsQuiescentForFree(), "in-flight 콜백이 남아 있으면 아직 quiescent가 아닙니다.");

            context.ExitCallback();
            Assert.IsTrue(context.IsQuiescentForFree(), "네이티브 삭제 및 in-flight 콜백 0 도달 시 quiescent여야 합니다.");
        }

        [Test]
        public void TryPollEvent_WhenCtrlOverflowFailureOccurs_ClosesPeerPurgesStaleEventsAndDeliversSingleFailed()
        {
            RtcEventQueue queue = new RtcEventQueue(8, 128);
            int deletedPcId = -1;
            using NativeRtcDriver driver = new NativeRtcDriver(
                queue,
                (pcId, ctrlDcId, stateDcId) =>
                {
                    deletedPcId = pcId;
                    return true;
                });

            NativeRtcDriver.NativePeerContext peer1 = driver.RegisterSyntheticPeerForTest(localPeerHandle: 1, pcId: 500, ctrlDcId: 501, stateDcId: 502);
            driver.RegisterSyntheticPeerForTest(localPeerHandle: 2, pcId: 600, ctrlDcId: 601, stateDcId: 602);

            // peer 1의 이전 Connected/ChannelOpen/Message 이벤트가 큐에 쌓여 있는 상황을 재현
            RtcEvent staleConnected = new RtcEvent(RtcEventKind.PeerState, peer: 1, peerState: RtcPeerState.Connected);
            RtcEvent staleOpen = new RtcEvent(RtcEventKind.ChannelOpen, peer: 1, channel: 0);
            byte[] stalePayload = new byte[] { 0x11, 0x22, 0x33 };
            RtcEvent staleMsg = new RtcEvent(RtcEventKind.Message, peer: 1, channel: 0, payloadLength: stalePayload.Length);
            RtcEvent peer2Connected = new RtcEvent(RtcEventKind.PeerState, peer: 2, peerState: RtcPeerState.Connected);

            Assert.IsTrue(queue.TryEnqueue(in staleConnected, ReadOnlySpan<byte>.Empty));
            Assert.IsTrue(queue.TryEnqueue(in staleOpen, ReadOnlySpan<byte>.Empty));
            Assert.IsTrue(queue.TryEnqueue(in staleMsg, stalePayload));
            Assert.IsTrue(queue.TryEnqueue(in peer2Connected, ReadOnlySpan<byte>.Empty));

            // peer 1에 ctrl overflow 실패 발생
            peer1.SignalCtrlOverflowFailure();

            Span<byte> buf = stackalloc byte[64];

            // 첫 폴링에서 peer 1은 즉시 닫히고(native delete 실행), peer 1의 stale 이벤트 3개는 전부 purge되며,
            // peer 1 Failed가 직접 반환되고 큐에는 peer 2 이벤트만 남아야 한다.
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent firstEv, buf));
            Assert.AreEqual(500, deletedPcId, "ctrl overflow Failed 시 해당 피어의 native 핸들을 닫아야 합니다.");
            Assert.AreEqual(1, driver.ActivePeerCount, "실패한 peer 1은 활성 목록에서 제거되어야 합니다.");
            Assert.AreEqual(1, driver.PendingRetiredHandleCount, "닫힌 peer 1의 GCHandle은 다음 프레임 회수 대기열로 이동해야 합니다.");

            Assert.IsTrue(driver.TryPollEvent(out RtcEvent secondEv, buf));

            // 두 이벤트는 peer 2 Connected와 peer 1 Failed여야 하며, peer 1의 stale Connected/Open/Message는 절대 부활하지 않아야 한다.
            Assert.AreEqual(1, firstEv.Peer);
            Assert.AreEqual(RtcEventKind.PeerState, firstEv.Kind);
            Assert.AreEqual(RtcPeerState.Failed, firstEv.PeerState);

            Assert.AreEqual(2, secondEv.Peer);
            Assert.AreEqual(RtcEventKind.PeerState, secondEv.Kind);
            Assert.AreEqual(RtcPeerState.Connected, secondEv.PeerState);

            // 다음 프레임 폴링 시 추가 stale 이벤트가 없으며, quiescent 상태가 된 peer 1의 GCHandle이 해제되어야 한다.
            Assert.IsFalse(driver.TryPollEvent(out RtcEvent thirdEv, buf));
            Assert.AreEqual(RtcEventKind.None, thirdEv.Kind);
            Assert.AreEqual(0, driver.PendingRetiredHandleCount, "다음 메인 프레임 폴링에서 quiescent GCHandle이 해제되어야 합니다.");
            Assert.IsFalse(peer1.SelfHandle.IsAllocated);
        }

        [Test]
        public void ClosePeer_WhenNativeDeleteFails_PreservesGCHandleToPreventUseAfterFree()
        {
            RtcEventQueue queue = new RtcEventQueue(8, 128);
            // native delete가 실패(false)를 반환하는 시나리오
            using NativeRtcDriver driver = new NativeRtcDriver(
                queue,
                (pcId, ctrlDcId, stateDcId) => false);

            NativeRtcDriver.NativePeerContext peer = driver.RegisterSyntheticPeerForTest(localPeerHandle: 1, pcId: 700, ctrlDcId: 701, stateDcId: 702);

            driver.ClosePeer(1);
            Assert.AreEqual(0, driver.ActivePeerCount);
            Assert.AreEqual(1, driver.PendingRetiredHandleCount);
            Assert.IsTrue(peer.SelfHandle.IsAllocated);

            Span<byte> buf = stackalloc byte[32];
            // Closed 종단 이벤트는 정상 폴링됨
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent closedEv, buf));
            Assert.AreEqual(RtcEventKind.PeerState, closedEv.Kind);
            Assert.AreEqual(RtcPeerState.Closed, closedEv.PeerState);

            // 후속 폴링 프레임이 지나도 native delete가 실패했으므로 MarkNativeDeleted가 설정되지 않아 GCHandle을 해제하지 않고 보존해야 함
            Assert.IsFalse(driver.TryPollEvent(out _, buf));
            Assert.AreEqual(1, driver.PendingRetiredHandleCount);
            Assert.IsTrue(peer.SelfHandle.IsAllocated, "네이티브 삭제 실패 시 늦은 콜백 크래시 방지를 위해 GCHandle을 해제하지 않고 보존해야 합니다.");

            // 테스트 종료 후 누수 방지를 위해 수동 정리
            peer.MarkNativeDeleted();
            Assert.IsFalse(driver.TryPollEvent(out _, buf));
            Assert.AreEqual(0, driver.PendingRetiredHandleCount);
            Assert.IsFalse(peer.SelfHandle.IsAllocated);
        }
        [Test]
        public void Overflow_WhenOtherPeerFillsQueue_DeliversBothFailuresOnceBeforeQueuedTraffic()
        {
            RtcEventQueue queue = new RtcEventQueue(eventCapacity: 2, payloadCapacity: 32);
            using NativeRtcDriver driver = new NativeRtcDriver(queue, (pc, ctrl, state) => true);
            var first = driver.RegisterSyntheticPeerForTest(1);
            var second = driver.RegisterSyntheticPeerForTest(2);
            driver.RegisterSyntheticPeerForTest(3);
            RtcEvent queued = new RtcEvent(RtcEventKind.Message, 3, payloadLength: 1);
            Assert.IsTrue(queue.TryEnqueue(in queued, new byte[] { 7 }));
            Assert.IsTrue(queue.TryEnqueue(in queued, new byte[] { 8 }));
            first.SignalCtrlOverflowFailure();
            second.SignalCtrlOverflowFailure();
            Span<byte> payload = stackalloc byte[8];
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent failed1, payload));
            Assert.AreEqual(RtcPeerState.Failed, failed1.PeerState);
            Assert.AreEqual(RtcEventKind.PeerState, failed1.Kind);
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent failed2, payload));
            Assert.AreEqual(RtcPeerState.Failed, failed2.PeerState);
            Assert.AreEqual(RtcEventKind.PeerState, failed2.Kind);
            Assert.AreNotEqual(failed1.Peer, failed2.Peer);
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent traffic1, payload));
            Assert.AreEqual(3, traffic1.Peer);
            Assert.AreEqual(7, payload[0]);
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent traffic2, payload));
            Assert.AreEqual(3, traffic2.Peer);
            Assert.AreEqual(8, payload[0]);
            Assert.IsFalse(driver.TryPollEvent(out _, payload));
            Assert.IsFalse(first.SelfHandle.IsAllocated);
            Assert.IsFalse(second.SelfHandle.IsAllocated);
        }

        [TestCase("host", "srflx", true, false)]
        [TestCase("relay", "host", true, true)]
        [TestCase("host", "relay", true, true)]
        [TestCase("relay", "unknown", false, false)]
        [TestCase("unknown", "relay", false, false)]
        public void SelectedPair_RequiresBothValidCandidates(string localType, string remoteType, bool observed, bool relay)
        {
            using NativeRtcDriver driver = new NativeRtcDriver(null, (pc, ctrl, state) => true,
                (pc, local, remote) =>
                {
                    byte[] a = Encoding.ASCII.GetBytes("candidate:1 1 UDP 2122260223 192.0.2.1 5000 typ " + localType + "\0");
                    byte[] b = Encoding.ASCII.GetBytes("candidate:2 1 UDP 2122260223 192.0.2.2 5001 typ " + remoteType + "\0");
                    a.CopyTo(local, 0);
                    b.CopyTo(remote, 0);
                    return Math.Max(a.Length, b.Length);
                });
            driver.RegisterSyntheticPeerForTest(1);
            Assert.AreEqual(observed, driver.TryGetSelectedPairIsRelay(1, out bool isRelay));
            Assert.AreEqual(relay, isRelay);
        }

        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 typ host", true)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 typ relay raddr 0.0.0.0 rport 0", true)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 typ relay raddr 0.0.0.0 rport 65536", false)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 typ relay raddr 0.0.0.0 rport -1", false)]
        [TestCase("a=candidate:abc+/ 1 tcp 1 ::1 5000 typ relay tcptype passive", true)]
        [TestCase("candidate:1 0 UDP 1 192.0.2.1 5000 typ host", false)]
        [TestCase("candidate:1 999999999999999 UDP 1 192.0.2.1 5000 typ host", false)]
        [TestCase("candidate:1 1 UDP 999999999999999 192.0.2.1 5000 typ host", false)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 65536 typ host", false)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 0 typ host", false)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 typ host raddr", false)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 typ host typ relay", false)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 typ relayish", false)]
        [TestCase("candidate:1 1 UDP 1 192.0.2.1 5000 type host", false)]
        public void SelectedPair_RejectsMalformedOrTruncatedCandidate(string candidate, bool observed)
        {
            using NativeRtcDriver driver = new NativeRtcDriver(null, (pc, ctrl, state) => true,
                (pc, local, remote) =>
                {
                    byte[] a = Encoding.ASCII.GetBytes(candidate + "\0");
                    byte[] b = Encoding.ASCII.GetBytes("candidate:2 1 UDP 1 192.0.2.2 5001 typ host\0");
                    a.CopyTo(local, 0);
                    b.CopyTo(remote, 0);
                    return Math.Max(a.Length, b.Length);
                });
            driver.RegisterSyntheticPeerForTest(1);
            Assert.AreEqual(observed, driver.TryGetSelectedPairIsRelay(1, out _));
        }

        [TestCase(-3)]
        [TestCase(-4)]
        [TestCase(0)]
        [TestCase(2048)]
        [TestCase(1024)]
        public void SelectedPair_FailedApiOrUnterminatedBuffersStayUnknown(int result)
        {
            using NativeRtcDriver driver = new NativeRtcDriver(null, (pc, ctrl, state) => true,
                (pc, local, remote) => result);
            driver.RegisterSyntheticPeerForTest(1);
            Assert.IsFalse(driver.TryGetSelectedPairIsRelay(1, out bool isRelay));
            Assert.IsFalse(isRelay);
        }

        [Test]
        public void SelectedPair_ClosedDisposedMissingOrThrowingProviderStaysUnknown()
        {
            int calls = 0;
            var driver = new NativeRtcDriver(null, (pc, ctrl, state) => true,
                (pc, local, remote) => { calls++; throw new EntryPointNotFoundException(); });
            driver.RegisterSyntheticPeerForTest(1);
            Assert.IsFalse(driver.TryGetSelectedPairIsRelay(99, out _));
            Assert.AreEqual(0, calls);
            Assert.IsFalse(driver.TryGetSelectedPairIsRelay(1, out _));
            Assert.AreEqual(1, calls);
            driver.ClosePeer(1);
            Assert.IsFalse(driver.TryGetSelectedPairIsRelay(1, out _));
            driver.Dispose();
            driver.Dispose();
            Assert.IsFalse(driver.TryGetSelectedPairIsRelay(1, out _));
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void Dispose_WithInflightCallback_DefersHandleFreeUntilQuiescent()
        {
            var driver = new NativeRtcDriver(null, (pc, ctrl, state) => true);
            var peer = driver.RegisterSyntheticPeerForTest(1);
            Assert.IsTrue(peer.TryEnterCallback());
            driver.Dispose();
            Assert.IsTrue(peer.SelfHandle.IsAllocated);
            Assert.IsFalse(peer.TryEnterCallback());
            peer.ExitCallback();
            Assert.IsFalse(driver.TryPollEvent(out _, Span<byte>.Empty));
            Assert.IsFalse(peer.SelfHandle.IsAllocated);
        }

        [Test]
        public void Overflow_InflightCallbackAfterPurge_CannotResurrectOrRepeatFailed()
        {
            RtcEventQueue queue = new RtcEventQueue(8, 128);
            using var driver = new NativeRtcDriver(queue, (pc, ctrl, state) => true);
            var peer = driver.RegisterSyntheticPeerForTest(1);
            driver.RegisterSyntheticPeerForTest(2);
            Assert.IsTrue(peer.TryEnterCallback());
            peer.SignalCtrlOverflowFailure();
            Span<byte> payload = stackalloc byte[8];
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent first, payload));
            Assert.AreEqual(RtcPeerState.Failed, first.PeerState);
            Assert.IsTrue(peer.SelfHandle.IsAllocated);
            // close 이전 진입한 콜백이 purge 이후 적재하는 순서를 결정적으로 재현한다.
            RtcEvent stale = new RtcEvent(RtcEventKind.PeerState, 1, peerState: RtcPeerState.Connected);
            RtcEvent duplicate = new RtcEvent(RtcEventKind.PeerState, 1, peerState: RtcPeerState.Failed);
            RtcEvent live = new RtcEvent(RtcEventKind.ChannelOpen, 2);
            Assert.IsTrue(queue.TryEnqueue(in stale, ReadOnlySpan<byte>.Empty));
            Assert.IsTrue(queue.TryEnqueue(in duplicate, ReadOnlySpan<byte>.Empty));
            Assert.IsTrue(queue.TryEnqueue(in live, ReadOnlySpan<byte>.Empty));
            peer.ExitCallback();
            Assert.IsTrue(driver.TryPollEvent(out RtcEvent next, payload));
            Assert.AreEqual(2, next.Peer);
            Assert.AreEqual(RtcEventKind.ChannelOpen, next.Kind);
            Assert.IsFalse(driver.TryPollEvent(out _, payload));
            Assert.IsFalse(peer.SelfHandle.IsAllocated);
        }

    }
}
