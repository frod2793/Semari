using System;
using System.Buffers.Binary;
using System.Text;
using NUnit.Framework;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Rtc.Browser;
using Semari.Adapters.P2P.Link;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class BrowserRtcContractTests
    {
        [Test]
        public void PollFrame_MessageCopiesOnlyCallerOwnedPayload()
        {
            byte[] frame = new byte[27];
            frame[0] = (byte)RtcEventKind.Message;
            frame[1] = 1;
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), 42);
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(8), 3);
            frame[24] = 7;
            frame[25] = 8;
            frame[26] = 9;
            byte[] payload = new byte[] { 0, 0, 0, 99 };
            Assert.IsTrue(BrowserRtcDriver.TryDecodePolledFrame(frame, payload, out RtcEvent ev));
            Assert.AreEqual(RtcEventKind.Message, ev.Kind);
            Assert.AreEqual(42, ev.Peer);
            Assert.AreEqual(1, ev.Channel);
            Assert.AreEqual(3, ev.PayloadLength);
            CollectionAssert.AreEqual(new byte[] { 7, 8, 9, 99 }, payload);
            frame[24] = 0;
            Assert.AreEqual(7, payload[0]);
        }

        [TestCase(-1)]
        [TestCase(int.MaxValue)]
        public void PollFrame_InvalidLengthsFailWithoutPartialCopy(int length)
        {
            byte[] frame = new byte[24];
            frame[0] = (byte)RtcEventKind.Message;
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(8), length);
            byte[] payload = new byte[] { 99 };
            Assert.IsFalse(BrowserRtcDriver.TryDecodePolledFrame(frame, payload, out _));
            Assert.AreEqual(99, payload[0]);
        }

        [Test]
        public void PollFrame_TruncatedCallerBufferRejectsMessage()
        {
            byte[] frame = new byte[25];
            frame[0] = (byte)RtcEventKind.Message;
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(8), 1);
            Assert.IsFalse(BrowserRtcDriver.TryDecodePolledFrame(frame, Span<byte>.Empty, out _));
            Assert.IsFalse(BrowserRtcDriver.TryDecodePolledFrame(new byte[23], Span<byte>.Empty, out _));
        }

        [Test]
        public void PollFrame_CandidateAndMidDecodeUtf8()
        {
            byte[] candidate = Encoding.UTF8.GetBytes("candidate:한글");
            byte[] mid = Encoding.UTF8.GetBytes("0");
            byte[] frame = new byte[24 + candidate.Length + mid.Length];
            frame[0] = (byte)RtcEventKind.LocalCandidate;
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(16), candidate.Length);
            BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(20), mid.Length);
            candidate.CopyTo(frame, 24);
            mid.CopyTo(frame, 24 + candidate.Length);
            Assert.IsTrue(BrowserRtcDriver.TryDecodePolledFrame(frame, Span<byte>.Empty, out RtcEvent ev));
            Assert.AreEqual("candidate:한글", ev.Candidate);
            Assert.AreEqual("0", ev.Mid);
        }

        [Test]
        public void Visibility_PublishesOnlyChangesAndDisposeClearsSubscribers()
        {
            var visibility = new BrowserVisibility();
            visibility.MarkWatchingStarted();
            int calls = 0;
            visibility.VisibilityChanged += visible => { Assert.IsFalse(visible); calls++; };
            RtcEvent hidden = new RtcEvent(RtcEventKind.VisibilityChanged, 0, isVisible: false);
            Assert.IsTrue(visibility.TryProcessPolledEvent(in hidden, out bool isVisible));
            Assert.IsFalse(isVisible);
            Assert.IsTrue(visibility.TryProcessPolledEvent(in hidden, out _));
            Assert.AreEqual(1, calls);
            visibility.StopAndClearSubscribers();
            RtcEvent shown = new RtcEvent(RtcEventKind.VisibilityChanged, 0);
            visibility.TryProcessPolledEvent(in shown, out _);
            Assert.AreEqual(1, calls);
            Assert.IsFalse(visibility.IsWatching);
        }

        [Test]
        public void ConfigJson_EscapesFakeCredentialsAndKeepsRelayPolicy()
        {
            RtcPeerConfig config = new RtcPeerConfig(new[] { new RtcIceServer("turn:example.invalid", "fake\"user", "fake\\pass\n") }, true);
            Assert.AreEqual("{\"forceRelay\":true,\"iceServers\":[{\"urls\":\"turn:example.invalid\",\"username\":\"fake\\\"user\",\"credential\":\"fake\\\\pass\\n\"}]}",
                BrowserRtcDriver.BuildConfigJson(in config));
        }

        [Test]
        public void UnsupportedOrDisposedDriver_ReportsUnknownAndNoFakeEvents()
        {
            using var driver = new BrowserRtcDriver();
            Assert.IsFalse(driver.IsSupportedPlatform);
            Assert.IsFalse(driver.TryGetSelectedPairIsRelay(1, out bool relay));
            Assert.IsFalse(relay);
            Assert.IsFalse(driver.TryPollEvent(out _, Span<byte>.Empty));
            driver.Dispose();
            driver.Dispose();
            Assert.IsFalse(driver.Send(1, 0, new byte[] { 1 }));
            Assert.IsFalse(driver.TryGetSelectedPairIsRelay(1, out _));
        }

        [Test]
        public void IntegrationContracts_PreserveExistingEnumAndExposeWelcomeBoundary()
        {
            Assert.AreEqual(0, (int)LinkStatus.None);
            Assert.AreEqual(1, (int)LinkStatus.Connecting);
            Assert.AreEqual(2, (int)LinkStatus.Direct);
            Assert.AreEqual(3, (int)LinkStatus.Relayed);
            Assert.AreEqual(4, (int)LinkStatus.Unstable);
            Assert.AreEqual(5, (int)LinkStatus.Failed);
            Assert.AreEqual(6, (int)LinkStatus.HostPaused);
            Assert.AreEqual(7, (int)LinkStatus.Connected);
            Assert.AreEqual(typeof(Action<int>), typeof(IGameChannel).GetEvent("PeerReady").EventHandlerType);
        }
    }
}
