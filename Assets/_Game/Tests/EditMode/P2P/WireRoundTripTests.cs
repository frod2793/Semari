using System;
using NUnit.Framework;
using Semari.Adapters.Network;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    /// <summary>
    /// [기능]: 공통 DataChannel wire 포맷 18개 전 메시지 타입(1~3, 10~12, 20~27, 30~31, 40~41)과
    ///         SignalCodec 5종(101~105)의 독립 고정 골든 바이트 배열 대조, 왕복 복원,
    ///         WireWriter/WireReader 정수 오버플로 방어, EntityRecord 송수신 대칭 검증 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class WireRoundTripTests
    {
        /// <summary>
        /// [기능]: 10바이트 공통 WireHeader가 고정 골든 바이트 배열과 정확히 일치하고 왕복 복원되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void WireHeader_GoldenVector_MatchesExact10Bytes()
        {
            byte[] buffer = new byte[WireHeader.ByteSize];
            WireWriter writer = new WireWriter(buffer);
            WireHeader header = new WireHeader(
                WireMessageType.LevelState,
                0x11223344u,
                0x0102,
                0xA0B0);

            Assert.IsTrue(header.TryWrite(ref writer));
            Assert.AreEqual(WireHeader.ByteSize, writer.Position);

            byte[] expectedGolden =
            {
                0x02,                   // proto = 2 (WireHeader.CurrentProtocolVersion)
                24,                     // type = LevelState(24)
                0x44, 0x33, 0x22, 0x11, // epoch = 0x11223344 (LE)
                0x02, 0x01,             // gen = 0x0102 (LE)
                0xB0, 0xA0              // seq = 0xA0B0 (LE)
            };
            CollectionAssert.AreEqual(expectedGolden, buffer);

            WireReader reader = new WireReader(buffer);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader decoded));
            Assert.AreEqual(0, reader.Remaining);
            Assert.AreEqual(header, decoded);
        }

        /// <summary>
        /// [기능]: 핸드셰이크 제어 메시지 3종(Hello=1, Welcome=2, Reject=3)의 고정 골든 바이트 리터럴 대조 및 왕복 복원을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void HandshakePackets_Types1To3_GoldenVectorsAndRoundTrip()
        {
            // Type 1: Hello (26B: 10B header + actor i32 + token u64 + compat u32)
            byte[] helloBuf = new byte[PeerHandshake.HelloPacketBytes];
            WireWriter helloWriter = new WireWriter(helloBuf);
            Assert.IsTrue(PeerHandshake.TryWriteHelloPacket(
                ref helloWriter,
                0xAABBCCDDu,
                1,
                2,
                0x0102030405060708ul,
                0x20261031u));

            byte[] expectedHello =
            {
                0x02, 0x01, 0xDD, 0xCC, 0xBB, 0xAA, 0x00, 0x00, 0x01, 0x00, // 10B header (proto=2, type=1, epoch, gen=0, seq=1)
                0x02, 0x00, 0x00, 0x00,                                     // actor = 2 (LE)
                0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01,             // token = 0x0102030405060708 (LE)
                0x31, 0x10, 0x26, 0x20                                      // compat = 0x20261031 (LE)
            };
            CollectionAssert.AreEqual(expectedHello, helloBuf);

            WireReader helloReader = new WireReader(helloBuf);
            Assert.IsTrue(WireHeader.TryRead(ref helloReader, out WireHeader helloHeader));
            Assert.AreEqual(WireMessageType.Hello, helloHeader.MessageType);
            Assert.IsTrue(PeerHandshake.TryReadHelloBody(ref helloReader, out int actor, out ulong token, out uint compat));
            Assert.AreEqual(2, actor);
            Assert.AreEqual(0x0102030405060708ul, token);
            Assert.AreEqual(0x20261031u, compat);

            // Type 2: Welcome (15B: 10B header + slot u8 + hostActor i32)
            byte[] welcomeBuf = new byte[PeerHandshake.WelcomePacketBytes];
            WireWriter welcomeWriter = new WireWriter(welcomeBuf);
            Assert.IsTrue(PeerHandshake.TryWriteWelcomePacket(ref welcomeWriter, 0xAABBCCDDu, 2, 1, 1));

            byte[] expectedWelcome =
            {
                0x02, 0x02, 0xDD, 0xCC, 0xBB, 0xAA, 0x00, 0x00, 0x02, 0x00, // 10B header (proto=2, type=2, epoch, gen=0, seq=2)
                0x01,                                                       // slotIndex = 1
                0x01, 0x00, 0x00, 0x00                                      // hostActor = 1 (LE)
            };
            CollectionAssert.AreEqual(expectedWelcome, welcomeBuf);

            WireReader welcomeReader = new WireReader(welcomeBuf);
            Assert.IsTrue(WireHeader.TryRead(ref welcomeReader, out WireHeader welcomeHeader));
            Assert.AreEqual(WireMessageType.Welcome, welcomeHeader.MessageType);
            Assert.IsTrue(PeerHandshake.TryReadWelcomeBody(ref welcomeReader, out byte slot, out int hostActor));
            Assert.AreEqual(1, slot);
            Assert.AreEqual(1, hostActor);

            // Type 3: Reject (11B: 10B header + reason u8)
            byte[] rejectBuf = new byte[PeerHandshake.RejectPacketBytes];
            WireWriter rejectWriter = new WireWriter(rejectBuf);
            Assert.IsTrue(PeerHandshake.TryWriteRejectPacket(
                ref rejectWriter,
                0xAABBCCDDu,
                3,
                HandshakeRejectReason.TokenMismatch));

            byte[] expectedReject =
            {
                0x02, 0x03, 0xDD, 0xCC, 0xBB, 0xAA, 0x00, 0x00, 0x03, 0x00, // 10B header (proto=2, type=3, epoch, gen=0, seq=3)
                0x02                                                        // reason = TokenMismatch(2)
            };
            CollectionAssert.AreEqual(expectedReject, rejectBuf);

            WireReader rejectReader = new WireReader(rejectBuf);
            Assert.IsTrue(WireHeader.TryRead(ref rejectReader, out WireHeader rejectHeader));
            Assert.AreEqual(WireMessageType.Reject, rejectHeader.MessageType);
            Assert.IsTrue(PeerHandshake.TryReadRejectBody(ref rejectReader, out HandshakeRejectReason reason));
            Assert.AreEqual(HandshakeRejectReason.TokenMismatch, reason);
        }

        /// <summary>
        /// [기능]: 로비 메시지 3종(LobbySelect=10, LobbyReady=11, LobbySnapshot=12)의 고정 골든 바이트 리터럴 대조 및 왕복 복원을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LobbyPackets_Types10To12_GoldenVectorsAndRoundTrip()
        {
            // Type 10: LobbySelect (12B: 10B header + [KindSelect=1, Animal.Cat=2])
            byte[] selectPayload = LobbyWireCodec.EncodeSelectRequest(Animal.Cat);
            byte[] selectPacket = new byte[WireHeader.ByteSize + selectPayload.Length];
            WireWriter selectWriter = new WireWriter(selectPacket);
            Assert.IsTrue(new WireHeader(WireMessageType.LobbySelect, 0x00000064u, 0, 5).TryWrite(ref selectWriter));
            Assert.IsTrue(selectWriter.TryWriteBytes(selectPayload));

            byte[] expectedSelect =
            {
                0x02, 10, 0x64, 0x00, 0x00, 0x00, 0x00, 0x00, 0x05, 0x00, // 10B header
                0x01, 0x02                                                // KindSelect(1), Animal.Cat(2)
            };
            CollectionAssert.AreEqual(expectedSelect, selectPacket);

            WireReader selectReader = new WireReader(selectPacket);
            Assert.IsTrue(WireHeader.TryRead(ref selectReader, out WireHeader parsedSelectHeader));
            Assert.AreEqual(WireMessageType.LobbySelect, parsedSelectHeader.MessageType);
            Assert.IsTrue(selectReader.TryReadSegment(LobbyWireCodec.RequestByteLength, out ArraySegment<byte> selectSeg));
            Assert.IsTrue(LobbyWireCodec.TryReadRequest(selectSeg, out byte selectKind, out byte selectVal));
            Assert.AreEqual(LobbyWireCodec.KindSelect, selectKind);
            Assert.AreEqual((byte)Animal.Cat, selectVal);

            // Type 11: LobbyReady (12B: 10B header + [KindReady=2, isReady=1])
            byte[] readyPayload = LobbyWireCodec.EncodeReadyRequest(true);
            byte[] readyPacket = new byte[WireHeader.ByteSize + readyPayload.Length];
            WireWriter readyWriter = new WireWriter(readyPacket);
            Assert.IsTrue(new WireHeader(WireMessageType.LobbyReady, 0x00000064u, 0, 6).TryWrite(ref readyWriter));
            Assert.IsTrue(readyWriter.TryWriteBytes(readyPayload));

            byte[] expectedReady =
            {
                0x02, 11, 0x64, 0x00, 0x00, 0x00, 0x00, 0x00, 0x06, 0x00, // 10B header
                0x02, 0x01                                                // KindReady(2), Ready=1
            };
            CollectionAssert.AreEqual(expectedReady, readyPacket);

            WireReader readyReader = new WireReader(readyPacket);
            Assert.IsTrue(WireHeader.TryRead(ref readyReader, out WireHeader parsedReadyHeader));
            Assert.AreEqual(WireMessageType.LobbyReady, parsedReadyHeader.MessageType);
            Assert.IsTrue(readyReader.TryReadSegment(LobbyWireCodec.RequestByteLength, out ArraySegment<byte> readySeg));
            Assert.IsTrue(LobbyWireCodec.TryReadRequest(readySeg, out byte readyKind, out byte readyVal));
            Assert.AreEqual(LobbyWireCodec.KindReady, readyKind);
            Assert.AreEqual(1, readyVal);

            // Type 12: LobbySnapshot (38B: 10B header + 28B LobbyWireCodec snapshot)
            LobbySnapshot lobbySnap = new LobbySnapshot(
                3,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, false),
                new LobbySlot(3, Animal.Hamster, true));
            byte[] snapPayload = LobbyWireCodec.EncodeSnapshot(in lobbySnap);
            byte[] snapPacket = new byte[WireHeader.ByteSize + snapPayload.Length];
            WireWriter snapWriter = new WireWriter(snapPacket);
            Assert.IsTrue(new WireHeader(WireMessageType.LobbySnapshot, 0x00000064u, 0, 7).TryWrite(ref snapWriter));
            Assert.IsTrue(snapWriter.TryWriteBytes(snapPayload));

            byte[] expectedSnapshot =
            {
                0x02, 12, 0x64, 0x00, 0x00, 0x00, 0x00, 0x00, 0x07, 0x00, // 10B header
                0x03,                                                     // KindSnapshot = 3
                0x03, 0x00, 0x00, 0x00,                                   // Revision = 3 (LE)
                0x01,                                                     // Stage = Lobby(1)
                0x01, 0x00, 0x00, 0x00,                                   // HostPlayerId = 1 (LE)
                0x01, 0x00, 0x00, 0x00, 0x01, 0x01,                       // Slot0: PlayerId=1, Dog(1), Ready=1
                0x02, 0x00, 0x00, 0x00, 0x02, 0x00,                       // Slot1: PlayerId=2, Cat(2), Ready=0
                0x03, 0x00, 0x00, 0x00, 0x03, 0x01                        // Slot2: PlayerId=3, Hamster(3), Ready=1
            };
            CollectionAssert.AreEqual(expectedSnapshot, snapPacket);

            WireReader snapReader = new WireReader(snapPacket);
            Assert.IsTrue(WireHeader.TryRead(ref snapReader, out WireHeader parsedSnapHeader));
            Assert.AreEqual(WireMessageType.LobbySnapshot, parsedSnapHeader.MessageType);
            Assert.IsTrue(snapReader.TryReadSegment(LobbyWireCodec.SnapshotByteLength, out ArraySegment<byte> snapSeg));
            Assert.IsTrue(LobbyWireCodec.TryReadSnapshot(snapSeg, out LobbySnapshot decodedSnap));
            Assert.AreEqual(lobbySnap, decodedSnap);
        }

        /// <summary>
        /// [기능]: 레벨 전환 및 제어 메시지 8종(20~27, 31)의 고정 골든 바이트 리터럴 대조 및 왕복 복원을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LevelTransitionAndControlPackets_Types20To27And31_GoldenVectorsAndRoundTrip()
        {
            // Type 20: LevelLoad (16B: 10B header + gen u16 + levelId u16 + retry u16)
            byte[] loadBuf = new byte[LevelLoadBarrier.LevelLoadPacketBytes];
            WireWriter writer = new WireWriter(loadBuf);
            Assert.IsTrue(LevelLoadBarrier.TryWriteLevelLoadPacket(ref writer, 0x00000037u, 10, 2, 1, 3));
            byte[] expectedLevelLoad =
            {
                0x02, 20, 0x37, 0x00, 0x00, 0x00, 0x02, 0x00, 0x0A, 0x00, // 10B header (gen=2, seq=10)
                0x02, 0x00,                                               // gen = 2
                0x01, 0x00,                                               // levelId = 1
                0x03, 0x00                                                // retry = 3
            };
            CollectionAssert.AreEqual(expectedLevelLoad, loadBuf);
            WireReader reader = new WireReader(loadBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader loadHeader));
            Assert.AreEqual(WireMessageType.LevelLoad, loadHeader.MessageType);
            Assert.IsTrue(LevelLoadBarrier.TryReadLevelLoadBody(ref reader, out ushort gen, out ushort levelId, out ushort retry));
            Assert.AreEqual(2, gen);
            Assert.AreEqual(1, levelId);
            Assert.AreEqual(3, retry);

            // Type 21: SceneReady (13B: 10B header + gen u16 + scene u8)
            byte[] readyBuf = new byte[LevelLoadBarrier.SceneStatusPacketBytes];
            writer = new WireWriter(readyBuf);
            Assert.IsTrue(LevelLoadBarrier.TryWriteSceneStatusPacket(ref writer, true, 0x00000037u, 11, 2, BarrierSceneKind.Level));
            byte[] expectedSceneReady =
            {
                0x02, 21, 0x37, 0x00, 0x00, 0x00, 0x02, 0x00, 0x0B, 0x00, // 10B header
                0x02, 0x00,                                               // gen = 2
                0x00                                                      // scene = Level(0)
            };
            CollectionAssert.AreEqual(expectedSceneReady, readyBuf);
            reader = new WireReader(readyBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader readyHeader));
            Assert.AreEqual(WireMessageType.SceneReady, readyHeader.MessageType);
            Assert.IsTrue(LevelLoadBarrier.TryReadSceneStatusBody(ref reader, out ushort readyGen, out BarrierSceneKind sceneKind));
            Assert.AreEqual(2, readyGen);
            Assert.AreEqual(BarrierSceneKind.Level, sceneKind);

            // Type 22: SceneLoadFailed (13B: 10B header + gen u16 + scene u8)
            byte[] failedBuf = new byte[LevelLoadBarrier.SceneStatusPacketBytes];
            writer = new WireWriter(failedBuf);
            Assert.IsTrue(LevelLoadBarrier.TryWriteSceneStatusPacket(ref writer, false, 0x00000037u, 12, 2, BarrierSceneKind.Lobby));
            byte[] expectedSceneFailed =
            {
                0x02, 22, 0x37, 0x00, 0x00, 0x00, 0x02, 0x00, 0x0C, 0x00, // 10B header
                0x02, 0x00,                                               // gen = 2
                0x01                                                      // scene = Lobby(1)
            };
            CollectionAssert.AreEqual(expectedSceneFailed, failedBuf);
            reader = new WireReader(failedBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader failedHeader));
            Assert.AreEqual(WireMessageType.SceneLoadFailed, failedHeader.MessageType);
            Assert.IsTrue(LevelLoadBarrier.TryReadSceneStatusBody(ref reader, out ushort failedGen, out BarrierSceneKind failedScene));
            Assert.AreEqual(2, failedGen);
            Assert.AreEqual(BarrierSceneKind.Lobby, failedScene);

            // Type 23: LevelBegin (16B: 10B header + gen u16 + startTick u32)
            byte[] beginBuf = new byte[LevelLoadBarrier.LevelBeginPacketBytes];
            writer = new WireWriter(beginBuf);
            Assert.IsTrue(LevelLoadBarrier.TryWriteLevelBeginPacket(ref writer, 0x00000037u, 13, 2, 0x0001E240u));
            byte[] expectedLevelBegin =
            {
                0x02, 23, 0x37, 0x00, 0x00, 0x00, 0x02, 0x00, 0x0D, 0x00, // 10B header
                0x02, 0x00,                                               // gen = 2
                0x40, 0xE2, 0x01, 0x00                                    // startTick = 123456 (0x0001E240 LE)
            };
            CollectionAssert.AreEqual(expectedLevelBegin, beginBuf);
            reader = new WireReader(beginBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader beginHeader));
            Assert.AreEqual(WireMessageType.LevelBegin, beginHeader.MessageType);
            Assert.IsTrue(LevelLoadBarrier.TryReadLevelBeginBody(ref reader, out ushort beginGen, out uint startTick));
            Assert.AreEqual(2, beginGen);
            Assert.AreEqual(123456u, startTick);

            // Type 25: RequestRestart (10B: header only)
            byte[] reqRestartBuf = new byte[WireHeader.ByteSize];
            writer = new WireWriter(reqRestartBuf);
            Assert.IsTrue(WireHeader.TryWriteEmptyControlPacket(ref writer, WireMessageType.RequestRestart, 0x00000037u, 2, 20));
            byte[] expectedReqRestart =
            {
                0x02, 25, 0x37, 0x00, 0x00, 0x00, 0x02, 0x00, 0x14, 0x00
            };
            CollectionAssert.AreEqual(expectedReqRestart, reqRestartBuf);
            reader = new WireReader(reqRestartBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader reqRestartHeader));
            Assert.AreEqual(WireMessageType.RequestRestart, reqRestartHeader.MessageType);
            Assert.AreEqual(0, reader.Remaining);

            // Type 26: RequestReturnToRoom (10B: header only)
            byte[] reqRtrBuf = new byte[WireHeader.ByteSize];
            writer = new WireWriter(reqRtrBuf);
            Assert.IsTrue(WireHeader.TryWriteEmptyControlPacket(ref writer, WireMessageType.RequestReturnToRoom, 0x00000037u, 2, 21));
            byte[] expectedReqRtr =
            {
                0x02, 26, 0x37, 0x00, 0x00, 0x00, 0x02, 0x00, 0x15, 0x00
            };
            CollectionAssert.AreEqual(expectedReqRtr, reqRtrBuf);
            reader = new WireReader(reqRtrBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader reqRtrHeader));
            Assert.AreEqual(WireMessageType.RequestReturnToRoom, reqRtrHeader.MessageType);
            Assert.AreEqual(0, reader.Remaining);

            // Type 27: ReturnToRoom (14B: 10B header + newRevision i32)
            byte[] rtrBuf = new byte[LevelLoadBarrier.ReturnToRoomPacketBytes];
            writer = new WireWriter(rtrBuf);
            Assert.IsTrue(LevelLoadBarrier.TryWriteReturnToRoomPacket(ref writer, 0x00000037u, 3, 14, 7));
            byte[] expectedRtr =
            {
                0x02, 27, 0x37, 0x00, 0x00, 0x00, 0x03, 0x00, 0x0E, 0x00, // 10B header (gen=3, seq=14)
                0x07, 0x00, 0x00, 0x00                                    // newRevision = 7 (LE)
            };
            CollectionAssert.AreEqual(expectedRtr, rtrBuf);
            reader = new WireReader(rtrBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader rtrHeader));
            Assert.AreEqual(WireMessageType.ReturnToRoom, rtrHeader.MessageType);
            Assert.AreEqual(3, rtrHeader.LevelGeneration);
            Assert.IsTrue(LevelLoadBarrier.TryReadReturnToRoomBody(ref reader, out int newRevision));
            Assert.AreEqual(7, newRevision);

            // Type 31: ResyncRequest (10B: header only)
            byte[] resyncBuf = new byte[WireHeader.ByteSize];
            writer = new WireWriter(resyncBuf);
            Assert.IsTrue(WireHeader.TryWriteEmptyControlPacket(ref writer, WireMessageType.ResyncRequest, 0x00000037u, 2, 22));
            byte[] expectedResync =
            {
                0x02, 31, 0x37, 0x00, 0x00, 0x00, 0x02, 0x00, 0x16, 0x00
            };
            CollectionAssert.AreEqual(expectedResync, resyncBuf);
            reader = new WireReader(resyncBuf);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader resyncHeader));
            Assert.AreEqual(WireMessageType.ResyncRequest, resyncHeader.MessageType);
            Assert.AreEqual(0, reader.Remaining);
        }

        /// <summary>
        /// [기능]: LevelState(24) 본문이 정확히 15바이트(공통 헤더 포함 25바이트, deviceMask 포함) 골든 바이트 배열과 일치하고 왕복 복원되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LevelStateRecord_Type24_GoldenVectorExact15ByteBodyAnd25BytePacket()
        {
            Assert.AreEqual(15, LevelStateRecord.BodyByteSize);
            Assert.AreEqual(25, LevelStateRecord.PacketByteSize);

            LevelStateRecord record = new LevelStateRecord(
                LevelPhase.Playing,
                true,
                2,
                0b0000_0101,
                3,
                AbortReason.None,
                LevelStateRecord.NoRiderSlot,
                2,
                LevelStateRecord.NoRiderSlot,
                0x8005);

            byte[] packet = new byte[LevelStateRecord.PacketByteSize];
            WireWriter writer = new WireWriter(packet);
            Assert.IsTrue(LevelStateRecord.TryWritePacket(ref writer, 0x01020304u, 5, 9, in record));
            Assert.AreEqual(25, writer.Position);

            byte[] expectedGolden =
            {
                // 10B Header
                0x02, 24, 0x04, 0x03, 0x02, 0x01, 0x05, 0x00, 0x09, 0x00,
                // 15B Body: phase(1) + door(1) + keyHolder(4) + exitMask(1) + retry(2) + abort(1) + riderOf[3](3) + deviceMask(2)
                (byte)LevelPhase.Playing,
                0x01,
                0x02, 0x00, 0x00, 0x00,
                0x05,
                0x03, 0x00,
                (byte)AbortReason.None,
                0xFF, 0x02, 0xFF,
                0x05, 0x80
            };
            CollectionAssert.AreEqual(expectedGolden, packet);

            WireReader reader = new WireReader(packet);
            Assert.IsTrue(LevelStateRecord.TryReadPacket(ref reader, out WireHeader header, out LevelStateRecord decoded));
            Assert.AreEqual(WireMessageType.LevelState, header.MessageType);
            Assert.AreEqual(record, decoded);
        }

        /// <summary>
        /// [기능]: 브라우저 .jslib와 공유하는 Heartbeat(30) 20바이트 골든 벡터(10B 헤더 + 10B 본문)가 정확히 일치하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void HeartbeatPayload_Type30_GoldenVectorMatchesBrowserJslibLayout()
        {
            HeartbeatPayload payload = new HeartbeatPayload(
                0x000186A0u, // 100000 ms
                false,
                HeartbeatSource.JavaScript,
                0u);

            byte[] packet = new byte[HeartbeatPayload.PacketByteSize];
            WireWriter writer = new WireWriter(packet);
            Assert.IsTrue(payload.TryWritePacket(ref writer, 0x10203040u, 0, 7));

            byte[] expectedGolden =
            {
                // 10B Header: proto=2, type=30, epoch=0x10203040, gen=0, seq=7
                0x02, 30, 0x40, 0x30, 0x20, 0x10, 0x00, 0x00, 0x07, 0x00,
                // 10B Body: sentMs=0x000186A0, visible=0, source=1(JS), simTick=0
                0xA0, 0x86, 0x01, 0x00,
                0x00,
                0x01,
                0x00, 0x00, 0x00, 0x00
            };
            CollectionAssert.AreEqual(expectedGolden, packet);

            WireReader reader = new WireReader(packet);
            Assert.IsTrue(WireHeader.TryRead(ref reader, out WireHeader header));
            Assert.AreEqual(WireMessageType.Heartbeat, header.MessageType);
            Assert.IsTrue(HeartbeatPayload.TryReadBody(ref reader, out HeartbeatPayload decoded));
            Assert.AreEqual(payload, decoded);
        }

        /// <summary>
        /// [기능]: Input(40, 프레임당 8B, 전체 38B) 및 Snapshot(41, 엔티티당 29B, 1엔티티 44B)의 독립 고정 골든 바이트 리터럴 대조 및 양자화 왕복을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void InputAndSnapshot_Types40And41_GoldenVectorsAndQuantizationRoundTrip()
        {
            Assert.AreEqual(8, InputFrame.ByteSize);
            Assert.AreEqual(38, InputFrame.PacketTotalByteSize);
            Assert.AreEqual(29, EntityRecord.ByteSize);
            Assert.AreEqual(711, EntityRecord.MaxSnapshotMessageBytes);

            // Type 40: Input (38B = 10B header + 4B inputSeq + 3×8B InputFrame)
            InputFrame f0 = new InputFrame(-127, 0, 16384, (byte)InputHeldFlags.Push, 1, 0, 0);
            InputFrame f1 = new InputFrame(0, 127, 32768, (byte)InputHeldFlags.Jump, 2, 1, 0);
            InputFrame f2 = new InputFrame(64, -64, 49152, 0, 2, 1, 1);

            byte[] inputPacket = new byte[InputFrame.PacketTotalByteSize];
            WireWriter inputWriter = new WireWriter(inputPacket);
            Assert.IsTrue(InputFrame.TryWritePacket(ref inputWriter, 0x00000063u, 1, 4, 120u, in f0, in f1, in f2));
            Assert.AreEqual(38, inputWriter.Position);

            byte[] expectedInputGolden =
            {
                // 10B Header: proto=2, type=40, epoch=99(0x63), gen=1, seq=4
                0x02, 40, 0x63, 0x00, 0x00, 0x00, 0x01, 0x00, 0x04, 0x00,
                // inputSeq = 120 (0x00000078 LE)
                0x78, 0x00, 0x00, 0x00,
                // f0 (8B): moveX=-127(0x81), moveY=0, yaw=16384(0x00,0x40), held=8, jump=1, interact=0, dismount=0
                0x81, 0x00, 0x00, 0x40, 0x08, 0x01, 0x00, 0x00,
                // f1 (8B): moveX=0, moveY=127(0x7F), yaw=32768(0x00,0x80), held=1, jump=2, interact=1, dismount=0
                0x00, 0x7F, 0x00, 0x80, 0x01, 0x02, 0x01, 0x00,
                // f2 (8B): moveX=64(0x40), moveY=-64(0xC0), yaw=49152(0x00,0xC0), held=0, jump=2, interact=1, dismount=1
                0x40, 0xC0, 0x00, 0xC0, 0x00, 0x02, 0x01, 0x01
            };
            CollectionAssert.AreEqual(expectedInputGolden, inputPacket);

            WireReader inputReader = new WireReader(inputPacket);
            Assert.IsTrue(WireHeader.TryRead(ref inputReader, out WireHeader inHeader));
            Assert.AreEqual(WireMessageType.Input, inHeader.MessageType);
            Assert.IsTrue(InputFrame.TryReadPacketBody(
                ref inputReader,
                out uint inputSeq,
                out InputFrame rf0,
                out InputFrame rf1,
                out InputFrame rf2));
            Assert.AreEqual(120u, inputSeq);
            Assert.AreEqual(f0, rf0);
            Assert.AreEqual(f1, rf1);
            Assert.AreEqual(f2, rf2);

            // Type 41: Snapshot (44B for 1 entity = 10B header + 4B hostTick + 1B count + 29B EntityRecord)
            // pos = (1.5f = 0x3FC00000, 2.25f = 0x40100000, -3.75f = 0xC0700000)
            // rot = (0f -> 0, 0.7071067f -> 23170 = 0x5A82, 0f -> 0, 0.7071067f -> 23170 = 0x5A82)
            // vel = (1.25f m/s -> 125 cm/s = 0x007D, 0f -> 0, -2.50f m/s -> -250 cm/s = 0xFF06)
            EntityRecord entity = EntityRecord.CreateFromFloats(
                100,
                (byte)(EntityRecordFlags.Grounded | EntityRecordFlags.Teleport), // 0x03
                1.5f,
                2.25f,
                -3.75f,
                0f,
                0.7071067f,
                0f,
                0.7071067f,
                1.25f,
                0f,
                -2.50f);

            EntityRecord[] entities = { entity };
            byte[] snapBuf = new byte[WireHeader.ByteSize + EntityRecord.SnapshotHeaderAfterWireBytes + EntityRecord.ByteSize];
            WireWriter snapWriter = new WireWriter(snapBuf);
            Assert.IsTrue(EntityRecord.TryWriteSnapshotPacket(ref snapWriter, 0x00000063u, 1, 5, 500u, entities));
            Assert.AreEqual(44, snapWriter.Position);

            byte[] expectedSnapshotGolden =
            {
                // 10B Header: proto=2, type=41, epoch=99(0x63), gen=1, seq=5
                0x02, 41, 0x63, 0x00, 0x00, 0x00, 0x01, 0x00, 0x05, 0x00,
                // hostTick = 500 (0x000001F4 LE), count = 1
                0xF4, 0x01, 0x00, 0x00, 0x01,
                // EntityRecord (29B):
                0x64, 0x00,                         // id = 100 (LE)
                0x03,                               // flags = Teleport(1) | Grounded(2) = 3
                0x00, 0x00, 0xC0, 0x3F,             // PosX = 1.5f (LE)
                0x00, 0x00, 0x10, 0x40,             // PosY = 2.25f (LE)
                0x00, 0x00, 0x70, 0xC0,             // PosZ = -3.75f (LE)
                0x00, 0x00,                         // RotX = 0
                0x82, 0x5A,                         // RotY = 23170 (0x5A82 LE)
                0x00, 0x00,                         // RotZ = 0
                0x82, 0x5A,                         // RotW = 23170 (0x5A82 LE)
                0x7D, 0x00,                         // VelX = 125 cm/s (0x007D LE)
                0x00, 0x00,                         // VelY = 0
                0x06, 0xFF                          // VelZ = -250 cm/s (0xFF06 LE)
            };
            CollectionAssert.AreEqual(expectedSnapshotGolden, snapBuf);

            WireReader snapReader = new WireReader(snapBuf);
            Assert.IsTrue(WireHeader.TryRead(ref snapReader, out WireHeader snapHeader));
            Assert.AreEqual(WireMessageType.Snapshot, snapHeader.MessageType);
            EntityRecord[] decodedEntities = new EntityRecord[2];
            Assert.IsTrue(EntityRecord.TryReadSnapshotBody(ref snapReader, decodedEntities, out uint hostTick, out byte count));
            Assert.AreEqual(500u, hostTick);
            Assert.AreEqual(1, count);
            Assert.AreEqual(entity, decodedEntities[0]);

            decodedEntities[0].GetDequantizedVelocity(out float vx, out float vy, out float vz);
            Assert.AreEqual(1.25f, vx, 0.01f);
            Assert.AreEqual(0f, vy, 0.01f);
            Assert.AreEqual(-2.50f, vz, 0.01f);
        }

        /// <summary>
        /// [기능]: EntityRecord에서 short.MinValue(-32768) 또는 NaN/Infinity가 포함된 경우 TryWrite와 TryRead 모두 대칭적으로 false를 반환하고 위치를 변경하지 않는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void EntityRecord_ShortMinValueAndNaN_SymmetricWriteAndReadRejection()
        {
            byte[] buffer = new byte[64];
            WireWriter writer = new WireWriter(buffer);
            Assert.IsTrue(writer.TryWriteByte(0xAA)); // Position = 1

            EntityRecord invalidRot = new EntityRecord(
                100, 0, 1f, 2f, 3f,
                short.MinValue, 0, 0, 32767,
                0, 0, 0);
            Assert.IsFalse(invalidRot.IsValid());
            Assert.IsFalse(invalidRot.TryWrite(ref writer));
            Assert.AreEqual(1, writer.Position);

            EntityRecord invalidVel = new EntityRecord(
                100, 0, 1f, 2f, 3f,
                0, 0, 0, 32767,
                0, short.MinValue, 0);
            Assert.IsFalse(invalidVel.IsValid());
            Assert.IsFalse(invalidVel.TryWrite(ref writer));
            Assert.AreEqual(1, writer.Position);

            EntityRecord invalidNaN = new EntityRecord(
                100, 0, float.NaN, 2f, 3f,
                0, 0, 0, 32767,
                0, 0, 0);
            Assert.IsFalse(invalidNaN.TryWrite(ref writer));
            Assert.AreEqual(1, writer.Position);

            // Snapshot 패킷에서도 무효 레코드 포함 시 헤더를 쓰지 않고 false 반환 및 위치 보존
            EntityRecord[] batchWithInvalid = { invalidRot };
            Assert.IsFalse(EntityRecord.TryWriteSnapshotPacket(ref writer, 1u, 1, 1, 10u, batchWithInvalid));
            Assert.AreEqual(1, writer.Position);

            // 수동으로 바이트 버퍼에 short.MinValue(0x00, 0x80)를 주입했을 때 TryRead도 대칭 거절
            byte[] rawRecord = new byte[EntityRecord.ByteSize];
            WireWriter rawWriter = new WireWriter(rawRecord);
            EntityRecord validTemplate = new EntityRecord(100, 0, 1f, 2f, 3f, 0, 0, 0, 32767, 0, 0, 0);
            Assert.IsTrue(validTemplate.TryWrite(ref rawWriter));
            rawRecord[15] = 0x00;
            rawRecord[16] = 0x80; // RotX = short.MinValue (-32768)

            WireReader reader = new WireReader(rawRecord);
            Assert.IsFalse(EntityRecord.TryRead(ref reader, out _));
        }

        /// <summary>
        /// [기능]: WireReader/WireWriter에서 1바이트 이상 진행 후 int.MaxValue·음수·Remaining 초과 길이를 요청해도 정수 오버플로 예외 없이 false를 반환하고 Position이 유지되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void WireReaderAndWriter_IntMaxValueAndNegativeAndOverflowCount_ReturnFalseWithoutExceptionAndPreservePosition()
        {
            byte[] buffer = { 0x10, 0x20, 0x30, 0x40 };
            WireReader reader = new WireReader(buffer);
            Assert.IsTrue(reader.TryReadByte(out byte first));
            Assert.AreEqual(0x10, first);
            Assert.AreEqual(1, reader.Position);
            Assert.AreEqual(3, reader.Remaining);

            // m_position(1) + int.MaxValue 오버플로 우회 시도 -> 예외 없이 false, Position=1 불변
            Assert.IsFalse(reader.TryReadSpan(int.MaxValue, out ReadOnlySpan<byte> span));
            Assert.AreEqual(0, span.Length);
            Assert.AreEqual(1, reader.Position);

            Assert.IsFalse(reader.TryReadSegment(int.MaxValue, out ArraySegment<byte> seg));
            Assert.IsNull(seg.Array);
            Assert.AreEqual(1, reader.Position);

            // 음수 및 Remaining+1 초과 길이
            Assert.IsFalse(reader.TryReadSpan(-1, out _));
            Assert.IsFalse(reader.TryReadSegment(-5, out _));
            Assert.IsFalse(reader.TryReadSpan(4, out _));
            Assert.IsFalse(reader.TryReadSegment(4, out _));
            Assert.IsFalse(reader.TryReadUInt32(out _));
            Assert.AreEqual(1, reader.Position);

            // WireWriter 경계 및 오버플로 방어 검증
            byte[] outBuf = new byte[4];
            WireWriter writer = new WireWriter(outBuf);
            Assert.IsTrue(writer.TryWriteByte(0xFF));
            Assert.AreEqual(1, writer.Position);
            Assert.AreEqual(3, writer.Remaining);

            Assert.IsFalse(writer.TryWriteBytes(outBuf, 0, 4));
            Assert.IsFalse(writer.TryWriteBytes(outBuf, -1, 1));
            Assert.IsFalse(writer.TryWriteBytes(outBuf, 0, -1));
            Assert.IsFalse(writer.TryWriteBytes(outBuf, 1, int.MaxValue));
            Assert.IsFalse(writer.TryWriteUInt32(0x12345678u));
            Assert.AreEqual(1, writer.Position);
        }

        /// <summary>
        /// [기능]: SignalCodec(101~105)의 고정 골든 바이트 리터럴 대조, 정상 왕복 복원, token(Offer만)·mid(Candidate만)·16KiB 상한·잘림·잘못된 UTF-8 방어를 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SignalCodec_AllEventCodesGoldenVectorsAndMalformedValidation()
        {
            // 101 Offer (고정 골든 벡터 대조: body="v=0" -> 0x76, 0x3D, 0x30)
            SignalMessage offer = SignalMessage.CreateOffer(0x12345678u, 1, 10, 0x0102030405060708ul, "v=0");
            Assert.IsTrue(SignalCodec.TryEncode(in offer, out byte[] offerBytes));
            byte[] expectedOfferGolden =
            {
                0x01,                                           // ver = 1
                0x78, 0x56, 0x34, 0x12,                         // epoch = 0x12345678 (LE)
                0x01, 0x00,                                     // attempt = 1 (LE)
                0x0A, 0x00,                                     // seq = 10 (LE)
                0x08, 0x07, 0x06, 0x05, 0x04, 0x03, 0x02, 0x01, // token = 0x0102030405060708 (LE)
                0x00,                                           // midLen = 0
                0x03, 0x00,                                     // bodyLen = 3 (LE)
                0x76, 0x3D, 0x30                                // "v=0" UTF-8
            };
            CollectionAssert.AreEqual(expectedOfferGolden, offerBytes);
            Assert.IsTrue(SignalCodec.TryDecode(SignalEventCode.Offer, offerBytes, out SignalMessage decodedOffer));
            Assert.AreEqual(offer, decodedOffer);

            // 102 Answer
            SignalMessage answer = SignalMessage.CreateAnswer(0x12345678u, 1, 11, "v=0");
            Assert.IsTrue(SignalCodec.TryEncode(in answer, out byte[] answerBytes));
            byte[] expectedAnswerGolden =
            {
                0x01,
                0x78, 0x56, 0x34, 0x12,
                0x01, 0x00,
                0x0B, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // token = 0
                0x00,                                           // midLen = 0
                0x03, 0x00,                                     // bodyLen = 3
                0x76, 0x3D, 0x30                                // "v=0"
            };
            CollectionAssert.AreEqual(expectedAnswerGolden, answerBytes);
            Assert.IsTrue(SignalCodec.TryDecode(SignalEventCode.Answer, answerBytes, out SignalMessage decodedAnswer));
            Assert.AreEqual(answer, decodedAnswer);

            // 103 Candidate (mid="0" -> 0x30, body="c:1" -> 0x63, 0x3A, 0x31)
            SignalMessage candidate = SignalMessage.CreateCandidate(0x12345678u, 1, 12, "0", "c:1");
            Assert.IsTrue(SignalCodec.TryEncode(in candidate, out byte[] candidateBytes));
            byte[] expectedCandidateGolden =
            {
                0x01,
                0x78, 0x56, 0x34, 0x12,
                0x01, 0x00,
                0x0C, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // token = 0
                0x01,                                           // midLen = 1
                0x30,                                           // mid = "0"
                0x03, 0x00,                                     // bodyLen = 3
                0x63, 0x3A, 0x31                                // body = "c:1"
            };
            CollectionAssert.AreEqual(expectedCandidateGolden, candidateBytes);
            Assert.IsTrue(SignalCodec.TryDecode(SignalEventCode.Candidate, candidateBytes, out SignalMessage decodedCandidate));
            Assert.AreEqual(candidate, decodedCandidate);

            // 104 CandidatesDone (빈 본문, 20B)
            SignalMessage done = SignalMessage.CreateCandidatesDone(0x12345678u, 1, 13);
            Assert.IsTrue(SignalCodec.TryEncode(in done, out byte[] doneBytes));
            byte[] expectedDoneGolden =
            {
                0x01,
                0x78, 0x56, 0x34, 0x12,
                0x01, 0x00,
                0x0D, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x00,
                0x00, 0x00
            };
            CollectionAssert.AreEqual(expectedDoneGolden, doneBytes);
            Assert.IsTrue(SignalCodec.TryDecode(SignalEventCode.CandidatesDone, doneBytes, out SignalMessage decodedDone));
            Assert.AreEqual(done, decodedDone);

            // 105 Abort (1B 사유 코드, 21B)
            SignalMessage abort = SignalMessage.CreateAbort(0x12345678u, 1, 14, 0xFE);
            Assert.IsTrue(SignalCodec.TryEncode(in abort, out byte[] abortBytes));
            byte[] expectedAbortGolden =
            {
                0x01,
                0x78, 0x56, 0x34, 0x12,
                0x01, 0x00,
                0x0E, 0x00,
                0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
                0x00,
                0x01, 0x00,
                0xFE
            };
            CollectionAssert.AreEqual(expectedAbortGolden, abortBytes);
            Assert.IsTrue(SignalCodec.TryDecode(SignalEventCode.Abort, abortBytes, out SignalMessage decodedAbort));
            Assert.AreEqual(abort, decodedAbort);

            // 규칙 위반 1: Offer가 아닌데 token != 0
            SignalMessage answerWithToken = new SignalMessage(1, SignalEventCode.Answer, 1u, 1, 1, 999ul, string.Empty, "v=0", 0);
            Assert.IsFalse(SignalCodec.TryEncode(in answerWithToken, out _));

            // 규칙 위반 2: Candidate가 아닌데 mid != ""
            SignalMessage offerWithMid = new SignalMessage(1, SignalEventCode.Offer, 1u, 1, 1, 999ul, "0", "v=0", 0);
            Assert.IsFalse(SignalCodec.TryEncode(in offerWithMid, out _));

            // 규칙 위반 3: 16KiB(16384B) 상한 초과
            string body16KiB = new string('a', SignalCodec.MaxBodyBytes);
            SignalMessage maxOffer = SignalMessage.CreateOffer(1u, 1, 1, 123ul, body16KiB);
            Assert.IsTrue(SignalCodec.TryEncode(in maxOffer, out _));

            string bodyOver16KiB = new string('a', SignalCodec.MaxBodyBytes + 1);
            SignalMessage overOffer = SignalMessage.CreateOffer(1u, 1, 1, 123ul, bodyOver16KiB);
            Assert.IsFalse(SignalCodec.TryEncode(in overOffer, out _));

            // 규칙 위반 4: 잘린(truncated) 바이트 및 잘못된 UTF-8(surrogate 0xED 0xA0 0x80)
            byte[] truncated = new byte[offerBytes.Length - 1];
            Array.Copy(offerBytes, truncated, truncated.Length);
            Assert.IsFalse(SignalCodec.TryDecode(SignalEventCode.Offer, truncated, out _));

            byte[] invalidUtf8Offer = (byte[])offerBytes.Clone();
            invalidUtf8Offer[invalidUtf8Offer.Length - 3] = 0xED;
            invalidUtf8Offer[invalidUtf8Offer.Length - 2] = 0xA0;
            invalidUtf8Offer[invalidUtf8Offer.Length - 1] = 0x80;
            Assert.IsFalse(SignalCodec.TryDecode(SignalEventCode.Offer, invalidUtf8Offer, out _));
        }
    }
}
