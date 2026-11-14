#!/usr/bin/env node
/**
 * [기능]: SemariRtc.jslib 브라우저 WebRTC 브리지의 Export 계약, 24B 이벤트 프레이밍,
 *         N2 HeartbeatPayload(30) 20B 골든 벡터 일치, C#/JS 공유 ctrl 시퀀스 카운터,
 *         고정 용량 큐(1024 events / 1 MiB payload) 초과 시 state 드롭·ctrl Failed·Out-of-Band 신호 보존,
 *         과대 수신 패킷 사전 거절, 잘린 Poll 버퍼 소실 방지, visibilitychange 즉시 Heartbeat(visible=0) 및
 *         Close 정리 동작을 로컬 Mock RTCPeerConnection/RTCDataChannel/HEAPU8 환경에서 검증하는 Node 계약 테스트 도구.
 *         주의: 이 도구는 JS 브리지 계약 및 바이트 레이아웃 단위 검증용이며 실제 브라우저 RTCPeerConnection 실접속 증거가 아니다.
 * [작성자]: 윤승종
 */

"use strict";

const assert = require("assert");
const fs = require("fs");
const path = require("path");
const vm = require("vm");

const JSLIB_PATH = path.resolve(
    __dirname,
    "../Assets/_Game/Plugins/WebGL/SemariRtc.jslib"
);

function createMockEnvironment() {
    const heapBuffer = new ArrayBuffer(2 * 1024 * 1024); // 2 MiB HEAP
    const HEAPU8 = new Uint8Array(heapBuffer);

    let fakeNowMs = 100000; // 0x000186A0 (N2 골든 벡터 sentMs와 동일)
    const createdPeers = [];
    const docListeners = {};

    class MockRTCDataChannel {
        constructor(label, options) {
            this.label = label;
            this.options = options || {};
            this.binaryType = "blob";
            this.bufferedAmount = 0;
            this.bufferedAmountLowThreshold = 0;
            this.readyState = "connecting";
            this.sentPackets = [];
            this.closed = false;
            this.onopen = null;
            this.onclose = null;
            this.onerror = null;
            this.onmessage = null;
            this.onbufferedamountlow = null;
        }

        send(data) {
            if (this.readyState !== "open") {
                throw new Error("DataChannel is not open");
            }
            let copy;
            if (data instanceof Uint8Array) {
                copy = new Uint8Array(data.byteLength);
                copy.set(data);
            } else if (data instanceof ArrayBuffer) {
                copy = new Uint8Array(data.slice(0));
            } else {
                throw new Error("Unsupported send type");
            }
            this.sentPackets.push(copy);
        }

        close() {
            this.closed = true;
            this.readyState = "closed";
        }

        triggerOpen() {
            this.readyState = "open";
            if (typeof this.onopen === "function") {
                this.onopen();
            }
        }

        triggerClose() {
            this.readyState = "closed";
            if (typeof this.onclose === "function") {
                this.onclose();
            }
        }

        triggerBufferedLow() {
            if (typeof this.onbufferedamountlow === "function") {
                this.onbufferedamountlow();
            }
        }

        triggerMessage(uint8Bytes) {
            if (typeof this.onmessage === "function") {
                const ab = new ArrayBuffer(uint8Bytes.byteLength);
                new Uint8Array(ab).set(uint8Bytes);
                this.onmessage({ data: ab });
            }
        }
    }

    class MockRTCPeerConnection {
        constructor(config) {
            this.config = config;
            this.connectionState = "new";
            this.iceConnectionState = "new";
            this.iceGatheringState = "new";
            this.localDescription = null;
            this.remoteDescription = null;
            this.addedCandidates = [];
            this.dataChannels = [];
            this.closed = false;
            this.createAnswerCalls = 0;

            // 수동 지연 Promise 테스트 모드 지원
            this.manualSetRemoteMode = false;
            this.pendingSetRemoteResolve = null;
            this.pendingSetRemoteReject = null;

            this.onicecandidate = null;
            this.onicegatheringstatechange = null;
            this.onconnectionstatechange = null;
            this.oniceconnectionstatechange = null;

            createdPeers.push(this);
        }

        createDataChannel(label, options) {
            const dc = new MockRTCDataChannel(label, options);
            this.dataChannels.push(dc);
            return dc;
        }

        createOffer() {
            return Promise.resolve({ type: "offer", sdp: "v=0\r\no=- 1 1 IN IP4 127.0.0.1\r\ns=semari-offer\r\n" });
        }

        createAnswer() {
            this.createAnswerCalls++;
            return Promise.resolve({ type: "answer", sdp: "v=0\r\no=- 2 2 IN IP4 127.0.0.1\r\ns=semari-answer\r\n" });
        }

        setLocalDescription(desc) {
            this.localDescription = desc;
            return Promise.resolve();
        }

        setRemoteDescription(desc) {
            if (this.manualSetRemoteMode) {
                return new Promise((resolve, reject) => {
                    this.pendingSetRemoteResolve = () => {
                        this.remoteDescription = desc;
                        resolve();
                    };
                    this.pendingSetRemoteReject = (err) => {
                        reject(err || new Error("setRemoteDescription rejected"));
                    };
                });
            }
            this.remoteDescription = desc;
            return Promise.resolve();
        }

        addIceCandidate(cand) {
            this.addedCandidates.push(cand);
            return Promise.resolve();
        }

        close() {
            this.closed = true;
            this.connectionState = "closed";
        }
    }

    const mockDocument = {
        visibilityState: "visible",
        hidden: false,
        addEventListener(type, fn) {
            docListeners[type] = fn;
        },
        removeEventListener(type, fn) {
            if (docListeners[type] === fn) {
                delete docListeners[type];
            }
        },
        setVisibility(visible) {
            this.visibilityState = visible ? "visible" : "hidden";
            this.hidden = !visible;
            if (typeof docListeners["visibilitychange"] === "function") {
                docListeners["visibilitychange"]();
            }
        }
    };

    const libraryTarget = {};
    const sandbox = {
        LibraryManager: { library: libraryTarget },
        autoAddDeps: function () {},
        mergeInto: function (target, source) {
            Object.assign(target, source);
            if (source.$semariRtcState) {
                sandbox.semariRtcState = source.$semariRtcState;
            }
        },
        HEAPU8,
        UTF8ToString: function (ptr, len) {
            return Buffer.from(HEAPU8.buffer, HEAPU8.byteOffset + ptr, len).toString("utf8");
        },
        RTCPeerConnection: MockRTCPeerConnection,
        window: { RTCPeerConnection: MockRTCPeerConnection },
        document: mockDocument,
        performance: {
            now: function () {
                return fakeNowMs;
            }
        },
        TextEncoder,
        Buffer,
        ArrayBuffer,
        Uint8Array,
        DataView,
        Promise,
        JSON,
        Math,
        Date,
        Object,
        String,
        setInterval,
        clearInterval
    };

    const code = fs.readFileSync(JSLIB_PATH, "utf8");
    vm.runInNewContext(code, sandbox, { filename: "SemariRtc.jslib" });

    function writeStringToHeap(offset, text) {
        const bytes = Buffer.from(text, "utf8");
        HEAPU8.set(bytes, offset);
        return { ptr: offset, len: bytes.byteLength };
    }

    function writeBytesToHeap(offset, bytes) {
        HEAPU8.set(bytes, offset);
        return { ptr: offset, len: bytes.byteLength };
    }

    function decodeFrameFromHeap(ptr, totalBytes) {
        const view = new DataView(HEAPU8.buffer, HEAPU8.byteOffset + ptr, totalBytes);
        const kind = view.getUint8(0);
        const channel = view.getUint8(1);
        const peerState = view.getUint8(2);
        const isVisible = view.getUint8(3) !== 0;
        const peer = view.getInt32(4, true);
        const payloadLen = view.getInt32(8, true);
        const sdpLen = view.getInt32(12, true);
        const candLen = view.getInt32(16, true);
        const midLen = view.getInt32(20, true);

        let offset = ptr + 24;
        const payload = payloadLen > 0 ? HEAPU8.slice(offset, offset + payloadLen) : null;
        offset += payloadLen;
        const sdp = sdpLen > 0 ? Buffer.from(HEAPU8.subarray(offset, offset + sdpLen)).toString("utf8") : null;
        offset += sdpLen;
        const candidate = candLen > 0 ? Buffer.from(HEAPU8.subarray(offset, offset + candLen)).toString("utf8") : null;
        offset += candLen;
        const mid = midLen > 0 ? Buffer.from(HEAPU8.subarray(offset, offset + midLen)).toString("utf8") : null;

        return {
            kind,
            channel,
            peerState,
            isVisible,
            peer,
            payloadLen,
            sdpLen,
            candLen,
            midLen,
            payload,
            sdp,
            candidate,
            mid
        };
    }

    return {
        lib: libraryTarget,
        state: libraryTarget.$semariRtcState,
        HEAPU8,
        createdPeers,
        mockDocument,
        setFakeNowMs(val) {
            fakeNowMs = val;
        },
        writeStringToHeap,
        writeBytesToHeap,
        decodeFrameFromHeap
    };
}

// 실제 선택 pair만 채택하고 비동기 이전 상태가 캐시를 되살리지 못하는지 검증한다.
async function verifySelectedPairs() {
    const env = createMockEnvironment();
    const lib = env.lib;
    const peer = lib.SemariRtc_CreatePeer(0, 0);
    const pc = env.createdPeers[0];
    let stats = new Map();
    pc.getStats = () => Promise.resolve(stats);
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1, "연결 전 경로는 미관측이어야 한다");
    const pair = { id: "pair", type: "candidate-pair", state: "succeeded", nominated: true,
        localCandidateId: "local", remoteCandidateId: "remote" };
    const local = { id: "local", type: "local-candidate", candidateType: "host" };
    const remote = { id: "remote", type: "remote-candidate", candidateType: "srflx" };
    const transport = { id: "transport", type: "transport", selectedCandidatePairId: "pair" };
    function report(...rows) { stats = new Map(rows.map(row => [row.id, row])); }
    async function refresh() {
        pc.connectionState = "connected";
        pc.onconnectionstatechange();
        await new Promise(resolve => setImmediate(resolve));
    }
    // 후보만 있거나 forceRelay 설정만 있어도 선택 증거가 아니다.
    report({ ...local, candidateType: "relay" }, remote);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1);
    report(transport, pair, local, remote);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), 0, "실제 direct pair");
    report(transport, pair, { ...local, candidateType: "relay" }, remote);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), 1, "로컬 relay 선택");
    report(transport, pair, local, { ...remote, candidateType: "relay" });
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), 1, "원격 relay 선택");
    report(transport, pair, local);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1, "한쪽 후보 누락은 미관측");
    report(transport, pair, local, { ...remote, candidateType: "unknown" });
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1);
    report({ ...transport, selectedCandidatePairId: "missing" }, pair, local, remote);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1, "명시 선택 id 누락을 nominated로 대체 금지");
    // 구형 getStats의 유일 nominated+succeeded pair만 대체 경로로 허용한다.
    report(pair, local, remote);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), 0);
    report(pair, { ...pair, id: "other" }, local, remote);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1, "여러 nominated pair는 모호함");
    report(transport, { ...pair, state: "in-progress" }, local, remote);
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1);
    pc.getStats = () => Promise.reject(new Error("통계 조회 실패"));
    await refresh();
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1);
    let resolveOld;
    pc.getStats = () => new Promise(resolve => { resolveOld = resolve; });
    pc.onconnectionstatechange();
    await Promise.resolve();
    pc.connectionState = "disconnected";
    pc.onconnectionstatechange();
    resolveOld(new Map([transport, pair, local, remote].map(row => [row.id, row])));
    await new Promise(resolve => setImmediate(resolve));
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1, "이전 비동기 결과 부활 금지");
    pc.connectionState = "connected";
    pc.onconnectionstatechange();
    await Promise.resolve();
    lib.SemariRtc_Close(peer);
    resolveOld(new Map([transport, pair, local, remote].map(row => [row.id, row])));
    await new Promise(resolve => setImmediate(resolve));
    assert.strictEqual(lib.SemariRtc_SelectedPairIsRelay(peer), -1, "닫힌 피어 결과 무시");
    console.log("[VerifySemariRtcBridge] selected pair: unknown/direct/local-relay/remote-relay/stale/close 회귀 통과");
}

async function runTests() {
    await verifySelectedPairs();
    const jslibSource = fs.readFileSync(JSLIB_PATH, "utf8");
    // 1. JS -> C# dynCall 미사용 정적 계약 검증
    assert.strictEqual(
        /dynCall|makeDynCall/.test(jslibSource),
        false,
        "SemariRtc.jslib must not use dynCall or makeDynCall"
    );

    const env = createMockEnvironment();
    const { lib, state, createdPeers, mockDocument } = env;
    const pollPtr = 65536;
    const scratchPtr = 16384;

    // 2. Peer 생성 및 negotiated DataChannel(0=ctrl, 1=state), binaryType="arraybuffer" 검증
    const cfgJson = JSON.stringify({
        forceRelay: true,
        iceServers: [{ urls: "stun:stun.l.google.com:19302" }]
    });
    const cfgWritten = env.writeStringToHeap(scratchPtr, cfgJson);
    const peerId = lib.SemariRtc_CreatePeer(cfgWritten.ptr, cfgWritten.len);
    assert.strictEqual(peerId, 1, "First peer handle should be 1");
    assert.strictEqual(createdPeers.length, 1);

    const mockPc = createdPeers[0];
    assert.strictEqual(mockPc.config.iceTransportPolicy, "relay");
    assert.strictEqual(mockPc.dataChannels.length, 2);

    const ctrlDc = mockPc.dataChannels[0];
    const stateDc = mockPc.dataChannels[1];
    assert.strictEqual(ctrlDc.label, "ctrl");
    assert.strictEqual(ctrlDc.options.negotiated, true);
    assert.strictEqual(ctrlDc.options.id, 0);
    assert.strictEqual(ctrlDc.options.ordered, true);
    assert.strictEqual(ctrlDc.binaryType, "arraybuffer");

    assert.strictEqual(stateDc.label, "state");
    assert.strictEqual(stateDc.options.negotiated, true);
    assert.strictEqual(stateDc.options.id, 1);
    assert.strictEqual(stateDc.options.ordered, false);
    assert.strictEqual(stateDc.options.maxRetransmits, 0);
    assert.strictEqual(stateDc.binaryType, "arraybuffer");

    // 3. Offer / Answer / Trickle ICE / IceGatheringDone / PeerState / ChannelOpen / BufferedLow 폴링 검증
    lib.SemariRtc_CreateOffer(peerId);
    await new Promise((r) => setImmediate(r));

    let polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    assert.ok(polledLen > 24, "Expected LocalOffer event");
    let ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 1, "Kind 1 = LocalOffer");
    assert.strictEqual(ev.peer, peerId);
    assert.ok(ev.sdp.includes("semari-offer"));

    const remoteOffer = env.writeStringToHeap(scratchPtr, "v=0\r\ns=remote-offer\r\n");
    lib.SemariRtc_SetRemote(peerId, 0, remoteOffer.ptr, remoteOffer.len);
    lib.SemariRtc_CreateAnswer(peerId);
    await new Promise((r) => setImmediate(r));
    assert.strictEqual(mockPc.remoteDescription.type, "offer");

    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 2, "Kind 2 = LocalAnswer");
    assert.ok(ev.sdp.includes("semari-answer"));

    // Trickle ICE candidate + end-of-candidates
    mockPc.onicecandidate({ candidate: { candidate: "candidate:1 1 UDP 2130706431 127.0.0.1 5000 typ host", sdpMid: "0" } });
    mockPc.onicecandidate({ candidate: null });

    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 3, "Kind 3 = LocalCandidate");
    assert.strictEqual(ev.mid, "0");
    assert.ok(ev.candidate.startsWith("candidate:1"));

    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 4, "Kind 4 = IceGatheringDone");

    // PeerState Connected, ChannelOpen, BufferedLow
    mockPc.connectionState = "connected";
    mockPc.onconnectionstatechange();
    ctrlDc.triggerOpen();
    stateDc.triggerOpen();
    ctrlDc.triggerBufferedLow();

    ev = env.decodeFrameFromHeap(pollPtr, lib.SemariRtc_Poll(pollPtr, 4096, 4096));
    assert.strictEqual(ev.kind, 5, "Kind 5 = PeerState");
    assert.strictEqual(ev.peerState, 2, "PeerState.Connected = 2");

    ev = env.decodeFrameFromHeap(pollPtr, lib.SemariRtc_Poll(pollPtr, 4096, 4096));
    assert.strictEqual(ev.kind, 6, "Kind 6 = ChannelOpen(0)");
    assert.strictEqual(ev.channel, 0);

    ev = env.decodeFrameFromHeap(pollPtr, lib.SemariRtc_Poll(pollPtr, 4096, 4096));
    assert.strictEqual(ev.kind, 6, "Kind 6 = ChannelOpen(1)");
    assert.strictEqual(ev.channel, 1);

    ev = env.decodeFrameFromHeap(pollPtr, lib.SemariRtc_Poll(pollPtr, 4096, 4096));
    assert.strictEqual(ev.kind, 9, "Kind 9 = BufferedLow(0)");

    // 4. 잘린 Poll 버퍼(truncated buffer) 처리 시 이벤트 소실 금지 검증
    const samplePayload = new Uint8Array([0x01, 0x1e, 0x40, 0x30, 0x20, 0x10, 0x00, 0x00, 0x05, 0x00]);
    ctrlDc.triggerMessage(samplePayload);

    // 24B 헤더 + 10B 페이로드 = 34B 필요하지만 cap=16으로 호출 -> -34 반환 및 큐 보존
    const shortCapResult = lib.SemariRtc_Poll(pollPtr, 16, 100);
    assert.strictEqual(shortCapResult, -34, "Insufficient total buffer must return -requiredBytes without popping");

    // maxMessagePayloadCap=4로 호출 -> -34 반환 및 큐 보존
    const shortPayloadCapResult = lib.SemariRtc_Poll(pollPtr, 4096, 4);
    assert.strictEqual(shortPayloadCapResult, -34, "Insufficient caller payloadBuffer must return -requiredBytes without popping");

    // 정상 크기로 재호출 시 소실 없이 정확히 수신
    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    assert.strictEqual(polledLen, 34);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 8, "Kind 8 = Message");
    assert.deepStrictEqual(Array.from(ev.payload), Array.from(samplePayload));

    // 5. N2 HeartbeatPayload(30) 20B 골든 벡터 일치 + JS 최종 시퀀스 단독 소유 + 호출자 원본 불변 +
    //    첫 유효 C# Hello(1)/Welcome(2) 전 epoch=0 임의 Heartbeat 금지 + 일반 바이너리 무변형 검증
    lib.SemariRtc_StartVisibilityWatch();
    lib.SemariRtc_StartJsHeartbeat(peerId, 1000);

    // 5-a. 아직 C# Hello/Welcome 송신 전(hasValidEpoch=false)에는 탭 숨김 전환 시에도 epoch=0 임의 Heartbeat가 절대 전송되지 않아야 함
    mockDocument.setVisibility(false);
    assert.strictEqual(
        ctrlDc.sentPackets.length,
        0,
        "Before first valid C# Hello/Welcome, JS must NEVER send epoch=0 Heartbeat"
    );
    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 10, "Kind 10 = VisibilityChanged(false)");
    assert.strictEqual(ev.isVisible, false);

    mockDocument.setVisibility(true);
    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 10, "Kind 10 = VisibilityChanged(true)");
    assert.strictEqual(ev.isVisible, true);

    // 5-b. 프로토콜 헤더가 없는 일반 바이너리(transport smoke) 송신 시 바이트 변형 없이 그대로 전송되어야 함
    const rawTransportSmoke = new Uint8Array([0xde, 0xad, 0xbe, 0xef, 0x11, 0x22, 0x33, 0x44, 0x99, 0x88, 0x77, 0x66]);
    const writtenSmoke = env.writeBytesToHeap(scratchPtr, rawTransportSmoke);
    assert.strictEqual(lib.SemariRtc_Send(peerId, 0, writtenSmoke.ptr, writtenSmoke.len), 1);
    assert.strictEqual(ctrlDc.sentPackets.length, 1);
    assert.deepStrictEqual(
        Array.from(ctrlDc.sentPackets[0]),
        Array.from(rawTransportSmoke),
        "Non-protocol binary must pass through unmodified without changing seq counters"
    );

    // 5-c. 첫 유효 C# Hello(type=1, 26B, epoch=0x10203040, caller seq=999) 및 추가 제어 메시지 6개를 전송하여
    //      1) 호출자의 HEAPU8[ptr..ptr+len] 원본 버퍼는 절대 변형되지 않는지,
    //      2) 실제 전송 패킷은 JS의 nextCtrlSeq(0..6)로 정규화되는지,
    //      3) Hello의 epoch(0x10203040)가 캡처되어 다음 JS Heartbeat가 seq=7로 송신되는지 검증
    const csharpHello = new Uint8Array(26);
    csharpHello[0] = 0x02; // proto = 2 (WireHeader.CurrentProtocolVersion)
    csharpHello[1] = 0x01; // type = Hello(1)
    csharpHello[2] = 0x40; // epoch = 0x10203040 (LE)
    csharpHello[3] = 0x30;
    csharpHello[4] = 0x20;
    csharpHello[5] = 0x10;
    csharpHello[6] = 0x00; // gen = 0
    csharpHello[7] = 0x00;
    csharpHello[8] = 0xe7; // caller seq = 999 (0x03E7 LE) -> 원본은 유지되고 전송본만 JS seq=0으로 정규화되어야 함
    csharpHello[9] = 0x03;
    csharpHello[10] = 0x02; // actor = 2

    const writtenHello = env.writeBytesToHeap(scratchPtr, csharpHello);
    assert.strictEqual(lib.SemariRtc_Send(peerId, 0, writtenHello.ptr, writtenHello.len), 1);

    // 호출자 HEAPU8 원본 불변 확인 (seq=0x03E7 그대로 유지)
    assert.strictEqual(env.HEAPU8[writtenHello.ptr + 8], 0xe7, "Caller HEAPU8 buffer must not be mutated");
    assert.strictEqual(env.HEAPU8[writtenHello.ptr + 9], 0x03, "Caller HEAPU8 buffer must not be mutated");

    // 실제 전송된 Hello 패킷은 JS seq=0으로 정규화됨
    const sentHello = ctrlDc.sentPackets[1];
    assert.strictEqual(sentHello[8], 0x00, "Sent Hello must have normalized JS seq=0");
    assert.strictEqual(sentHello[9], 0x00);

    // C# 제어 메시지(RequestRestart=25, 10B) 6개 추가 송신 -> JS seq 1..6 할당
    const csharpEmptyCtrl = new Uint8Array([0x02, 25, 0x40, 0x30, 0x20, 0x10, 0x02, 0x00, 0xff, 0xff]);
    const writtenCtrl = env.writeBytesToHeap(scratchPtr + 64, csharpEmptyCtrl);
    for (let s = 1; s <= 6; s++) {
        assert.strictEqual(lib.SemariRtc_Send(peerId, 0, writtenCtrl.ptr, writtenCtrl.len), 1);
        const lastSent = ctrlDc.sentPackets[ctrlDc.sentPackets.length - 1];
        assert.strictEqual(lastSent[8], s, `Expected normalized ctrl seq=${s}`);
        assert.strictEqual(lastSent[9], 0);
    }
    // 원본 버퍼 불변 재확인
    assert.strictEqual(env.HEAPU8[writtenCtrl.ptr + 8], 0xff);
    assert.strictEqual(env.HEAPU8[writtenCtrl.ptr + 9], 0xff);

    // 5-d. 이제 nextCtrlSeq===7 상태에서 탭 숨김(visible=false) 전환 ->
    //      JS Heartbeat가 epoch=0x10203040, gen=0, seq=7, sentMs=0x000186A0, visible=0, source=1(JS), simTick=0으로 즉시 송신되어
    //      N2 WireRoundTripTests.HeartbeatPayload_Type30_GoldenVectorMatchesBrowserJslibLayout 20B 골든 벡터와 바이트 단위 일치!
    env.setFakeNowMs(0x000186a0); // 100000 ms
    mockDocument.setVisibility(false);

    const hbPacket = ctrlDc.sentPackets[ctrlDc.sentPackets.length - 1];
    const expectedN2Golden = [
        // 10B Header: proto=2, type=30, epoch=0x10203040, gen=0, seq=7
        0x02, 30, 0x40, 0x30, 0x20, 0x10, 0x00, 0x00, 0x07, 0x00,
        // 10B Body: sentMs=0x000186A0, visible=0, source=1(JS), simTick=0
        0xa0, 0x86, 0x01, 0x00,
        0x00,
        0x01,
        0x00, 0x00, 0x00, 0x00
    ];
    assert.deepStrictEqual(
        Array.from(hbPacket),
        expectedN2Golden,
        "JS Heartbeat 20B packet must byte-for-byte match N2 HeartbeatPayload golden vector"
    );

    // 그 직후 C#이 다시 ctrl 패킷을 보내면 JS가 seq=8을 부여하여 숨김 탭 복귀 후에도 시퀀스 충돌이 전혀 없음을 검증
    assert.strictEqual(lib.SemariRtc_Send(peerId, 0, writtenCtrl.ptr, writtenCtrl.len), 1);
    const afterHbCtrl = ctrlDc.sentPackets[ctrlDc.sentPackets.length - 1];
    assert.strictEqual(afterHbCtrl[8], 8, "Next C# ctrl packet after JS Heartbeat(seq=7) must be assigned seq=8");
    assert.strictEqual(afterHbCtrl[9], 0);

    // 5-e. 65535 -> 0 wrap-around 단조 회귀 검증 (C# Send -> JS Heartbeat -> C# Send 교차 시 wrap 정상 동작)
    state.peers[peerId].nextCtrlSeq = 65534;
    assert.strictEqual(lib.SemariRtc_Send(peerId, 0, writtenCtrl.ptr, writtenCtrl.len), 1);
    let wrapPkt1 = ctrlDc.sentPackets[ctrlDc.sentPackets.length - 1];
    assert.strictEqual((wrapPkt1[8] | (wrapPkt1[9] << 8)), 65534, "Expected ctrl seq=65534");

    // 탭 숨김 이벤트로 JS Heartbeat 송신 -> seq=65535(0xFFFF) 부여 후 nextCtrlSeq는 0으로 wrap되어야 함
    mockDocument.setVisibility(true);
    lib.SemariRtc_Poll(pollPtr, 4096, 4096); // consume VisibilityChanged(true)
    mockDocument.setVisibility(false);
    let wrapHb = ctrlDc.sentPackets[ctrlDc.sentPackets.length - 1];
    assert.strictEqual(wrapHb[1], 30, "Expected JS Heartbeat(30)");
    assert.strictEqual((wrapHb[8] | (wrapHb[9] << 8)), 65535, "Expected JS Heartbeat seq=65535");

    // 직후 C# ctrl Send -> wrapped seq=0 부여
    assert.strictEqual(lib.SemariRtc_Send(peerId, 0, writtenCtrl.ptr, writtenCtrl.len), 1);
    let wrapPkt2 = ctrlDc.sentPackets[ctrlDc.sentPackets.length - 1];
    assert.strictEqual((wrapPkt2[8] | (wrapPkt2[9] << 8)), 0, "Expected wrapped ctrl seq=0 after 65535");

    // VisibilityChanged(10) 이벤트 Poll 확인
    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 10, "Kind 10 = VisibilityChanged");
    assert.strictEqual(ev.isVisible, false);

    // 6. 지나치게 큰 수신 패킷 사전 거절 검증 (state > 1100B drop, ctrl > 16KiB peer Failed)
    const oversizedState = new Uint8Array(1101);
    stateDc.triggerMessage(oversizedState);
    assert.strictEqual(lib.SemariRtc_Poll(pollPtr, 4096, 4096), 0, "Oversized state packet (>1100B) must be dropped before queueing");

    // 7. 고정 1024 슬롯 + 고정 1 MiB 링 버퍼 포화 시:
    //    - state 드롭
    //    - ctrl 초과 시 해당 피어 Failed + OOB 신호 보존 + 해당 피어의 구(stale) Open/Connected/Message 즉시 폐기(resurrect 방지) 검증
    // 먼저 peerId(1)의 과거 Connected/ChannelOpen/Message 이벤트를 큐 앞부분에 적재하고,
    // 별도 정상 피어 peer2(2)의 이벤트와 섞어 놓은 뒤 peerId(1)에서 ctrl overflow가 발생할 때
    // peerId(1)의 과거 이벤트만 전부 제거되어 Failed 이후 resurrect되지 않는지 확인한다.
    const cfg2Written = env.writeStringToHeap(scratchPtr, cfgJson);
    const peer2 = lib.SemariRtc_CreatePeer(cfg2Written.ptr, cfg2Written.len);
    assert.strictEqual(peer2, 2);
    const mockPc2 = createdPeers[1];
    const ctrlDc2 = mockPc2.dataChannels[0];
    const stateDc2 = mockPc2.dataChannels[1];

    // peer1(1)의 과거 Connected + ChannelOpen 적재 (만약 Failed 뒤 이게 전달되면 피어가 되살아나는 버그 발생)
    mockPc.connectionState = "connecting";
    mockPc.onconnectionstatechange();
    mockPc.connectionState = "connected";
    mockPc.onconnectionstatechange();
    ctrlDc.triggerOpen();

    // peer2(2)의 정상 ChannelOpen 적재 (보존되어야 함)
    ctrlDc2.triggerOpen();
    stateDc2.triggerOpen();

    // 나머지 슬롯을 peer1의 state 메시지로 채워 정확히 1024 슬롯 포화 상태로 만듦
    const validStatePkt = new Uint8Array(38);
    validStatePkt[0] = 2; // proto = 2
    validStatePkt[1] = 40;
    validStatePkt[18] = validStatePkt[26] = validStatePkt[34] = 224; // F/Punch/Crawl held fields, unchanged 38B
    while (state.slotCount < 1024) {
        stateDc.triggerMessage(validStatePkt);
    }
    assert.strictEqual(state.slotCount, 1024, "Ring queue should reach 1024 slots");

    // 1025번째 state 메시지는 피어를 실패시키지 않고 조용히 드롭되어야 함
    stateDc.triggerMessage(validStatePkt);
    assert.strictEqual(state.slotCount, 1024);
    assert.strictEqual(state.failedPeerCount, 0, "Dropping state packet on full queue must not fail peer");

    // 큐가 1024개로 꽉 찬 상태에서 peer1(1)의 ctrl(channel=0) 메시지 도착 ->
    // peer1 Failed 처리 + OOB Failed 등록 + 큐 내 peer1의 과거 Connected/ChannelOpen/Message 전량 폐기!
    ctrlDc.triggerMessage(samplePayload);
    assert.strictEqual(state.failedPeerCount, 1, "Ctrl overflow must register peer1 in bounded OOB failedPeerRing");

    // Poll 1회차: OOB Failed(peer=1, PeerState=4)가 즉시 반환됨
    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 5, "First polled event must be OOB PeerState(5)");
    assert.strictEqual(ev.peer, peerId);
    assert.strictEqual(ev.peerState, 4, "PeerState must be Failed(4)");

    // 이후 큐에 남은 모든 이벤트를 끝까지 Poll했을 때:
    // - peer1(1)의 과거 Connecting/Connected/ChannelOpen/Message는 단 1건도 나오지 않아야 함 (resurrect 원천 차단)
    // - peer2(2)의 정상 ChannelOpen(0, 1) 2건만 정확히 보존되어 나와야 함
    const remainingEvents = [];
    while (true) {
        const len = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
        if (len === 0) {
            break;
        }
        assert.ok(len > 0);
        remainingEvents.push(env.decodeFrameFromHeap(pollPtr, len));
    }
    for (const remEv of remainingEvents) {
        assert.notStrictEqual(remEv.peer, peerId, "Failed peer1 must NEVER have stale Connected/Open/Message events delivered after Failed");
    }
    assert.strictEqual(remainingEvents.length, 2, "Unrelated peer2 events must remain intact");
    assert.strictEqual(remainingEvents[0].peer, peer2);
    assert.strictEqual(remainingEvents[0].kind, 6);
    assert.strictEqual(remainingEvents[1].peer, peer2);
    assert.strictEqual(remainingEvents[1].kind, 6);
    assert.strictEqual(state.slotCount, 0, "All ring slots must be reclaimed");
    assert.strictEqual(state.ringUsedBytes, 0, "All 1 MiB payload ring bytes must be reclaimed");

    // 8. 1 MiB 바이트 링 버퍼 상한(1,048,576 B) 및 wrap-around 재사용 검증
    // peer2의 state 채널로 1000B 패킷을 1020회 적재 (1,020,000 B < 1,048,576 B) 후 Poll하여 링 포인터가 1MiB 경계를 넘어 wrap-around되게 검증
    const pkt1000 = new Uint8Array(1000);
    pkt1000[0] = 0xaa;
    pkt1000[999] = 0x55;
    for (let round = 0; round < 3; round++) {
        for (let i = 0; i < 600; i++) {
            stateDc2.triggerMessage(pkt1000);
        }
        assert.strictEqual(state.slotCount, 600);
        assert.strictEqual(state.ringUsedBytes >= 600000, true);
        for (let i = 0; i < 600; i++) {
            const len = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
            assert.strictEqual(len, 1024);
            const decoded = env.decodeFrameFromHeap(pollPtr, len);
            assert.strictEqual(decoded.payload[0], 0xaa);
            assert.strictEqual(decoded.payload[999], 0x55);
        }
        assert.strictEqual(state.slotCount, 0);
        assert.strictEqual(state.ringUsedBytes, 0);
    }

    // 9. Close 정리 검증
    lib.SemariRtc_Close(peerId);
    lib.SemariRtc_Close(peer2);
    lib.SemariRtc_StopVisibilityWatch();
    assert.strictEqual(state.peers[peerId], undefined, "Closed peer1 must be removed from state.peers");
    assert.strictEqual(state.peers[peer2], undefined, "Closed peer2 must be removed from state.peers");

    // 10. 수동 지연 Promise 기반 SetRemote -> CreateAnswer / AddCandidate 종속성 및 실패·Close 경로 검증
    // 10-a. SetRemote가 아직 resolve되기 전 같은 프레임에 CreateAnswer와 AddCandidate를 호출하면
    //       createAnswer()와 addIceCandidate()가 절대 먼저 실행되지 않고 대기하다가,
    //       SetRemote가 resolve된 후에만 순서대로 실행되어야 함.
    const cfg3Written = env.writeStringToHeap(scratchPtr, cfgJson);
    const peer3 = lib.SemariRtc_CreatePeer(cfg3Written.ptr, cfg3Written.len);
    assert.strictEqual(peer3, 3);
    const mockPc3 = createdPeers[2];
    mockPc3.manualSetRemoteMode = true;

    const offer3Written = env.writeStringToHeap(scratchPtr, "v=0\r\ns=delayed-offer\r\n");
    const cand3Written = env.writeStringToHeap(scratchPtr + 128, "candidate:99 1 UDP 2130706431 127.0.0.1 6000 typ host");
    const mid3Written = env.writeStringToHeap(scratchPtr + 256, "0");

    // 같은 프레임에서 연속 호출: SetRemote -> CreateAnswer -> AddCandidate
    lib.SemariRtc_SetRemote(peer3, 0, offer3Written.ptr, offer3Written.len);
    lib.SemariRtc_CreateAnswer(peer3);
    lib.SemariRtc_AddCandidate(peer3, cand3Written.ptr, cand3Written.len, mid3Written.ptr, mid3Written.len);

    // 마이크로태스크 틱이 지나도 setRemoteDescription이 아직 pending이므로 createAnswer와 addIceCandidate는 0회여야 함
    await new Promise((r) => setImmediate(r));
    assert.strictEqual(mockPc3.remoteDescription, null, "setRemoteDescription is still pending");
    assert.strictEqual(mockPc3.createAnswerCalls, 0, "createAnswer must NOT run before setRemoteDescription resolves");
    assert.strictEqual(mockPc3.addedCandidates.length, 0, "addIceCandidate must NOT run before setRemoteDescription resolves");
    assert.strictEqual(lib.SemariRtc_Poll(pollPtr, 4096, 4096), 0, "No LocalAnswer event before setRemoteDescription resolves");

    // 이제 수동으로 setRemoteDescription을 resolve -> createAnswer 및 addIceCandidate가 체인을 따라 순서대로 실행됨
    assert.strictEqual(typeof mockPc3.pendingSetRemoteResolve, "function");
    mockPc3.pendingSetRemoteResolve();
    await new Promise((r) => setImmediate(r));

    assert.strictEqual(mockPc3.remoteDescription.type, "answer" === "offer" ? "answer" : "offer");
    assert.strictEqual(mockPc3.createAnswerCalls, 1, "createAnswer must run exactly once after setRemoteDescription resolves");
    assert.strictEqual(mockPc3.addedCandidates.length, 1, "addIceCandidate must run after setRemoteDescription resolves");
    assert.strictEqual(mockPc3.addedCandidates[0].sdpMid, "0");

    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 2, "LocalAnswer(2) must be polled after delayed setRemoteDescription resolves");

    // 10-b. SetRemote가 reject(실패)되면 후속 CreateAnswer와 AddCandidate는 절대 실행되지 않고 OOB PeerState(Failed=4)가 발생해야 함
    const cfg4Written = env.writeStringToHeap(scratchPtr, cfgJson);
    const peer4 = lib.SemariRtc_CreatePeer(cfg4Written.ptr, cfg4Written.len);
    assert.strictEqual(peer4, 4);
    const mockPc4 = createdPeers[3];
    mockPc4.manualSetRemoteMode = true;

    const offer4Written = env.writeStringToHeap(scratchPtr, "v=0\r\ns=bad-offer\r\n");
    lib.SemariRtc_SetRemote(peer4, 0, offer4Written.ptr, offer4Written.len);
    lib.SemariRtc_CreateAnswer(peer4);
    lib.SemariRtc_AddCandidate(peer4, cand3Written.ptr, cand3Written.len, mid3Written.ptr, mid3Written.len);

    await new Promise((r) => setImmediate(r));
    mockPc4.pendingSetRemoteReject(new Error("Invalid SDP"));
    await new Promise((r) => setImmediate(r));

    assert.strictEqual(mockPc4.createAnswerCalls, 0, "createAnswer must NOT run when setRemoteDescription rejects");
    assert.strictEqual(mockPc4.addedCandidates.length, 0, "addIceCandidate must NOT run when setRemoteDescription rejects");

    polledLen = lib.SemariRtc_Poll(pollPtr, 4096, 4096);
    ev = env.decodeFrameFromHeap(pollPtr, polledLen);
    assert.strictEqual(ev.kind, 5, "Rejected setRemoteDescription must emit OOB PeerState(5)");
    assert.strictEqual(ev.peer, peer4);
    assert.strictEqual(ev.peerState, 4, "PeerState must be Failed(4)");
    assert.strictEqual(lib.SemariRtc_Poll(pollPtr, 4096, 4096), 0, "No further events after Failed");

    // 10-c. SetRemote pending 도중 ClosePeer가 호출되면 이후 SetRemote가 resolve되어도 후속 CreateAnswer/AddCandidate가 무시되어야 함
    const cfg5Written = env.writeStringToHeap(scratchPtr, cfgJson);
    const peer5 = lib.SemariRtc_CreatePeer(cfg5Written.ptr, cfg5Written.len);
    assert.strictEqual(peer5, 5);
    const mockPc5 = createdPeers[4];
    mockPc5.manualSetRemoteMode = true;

    const offer5Written = env.writeStringToHeap(scratchPtr, "v=0\r\ns=closing-offer\r\n");
    lib.SemariRtc_SetRemote(peer5, 0, offer5Written.ptr, offer5Written.len);
    lib.SemariRtc_CreateAnswer(peer5);
    lib.SemariRtc_AddCandidate(peer5, cand3Written.ptr, cand3Written.len, mid3Written.ptr, mid3Written.len);

    await new Promise((r) => setImmediate(r));
    lib.SemariRtc_Close(peer5);
    mockPc5.pendingSetRemoteResolve();
    await new Promise((r) => setImmediate(r));

    assert.strictEqual(mockPc5.createAnswerCalls, 0, "createAnswer must NOT run if peer was closed while setRemoteDescription was pending");
    assert.strictEqual(mockPc5.addedCandidates.length, 0, "addIceCandidate must NOT run if peer was closed while setRemoteDescription was pending");
    assert.strictEqual(lib.SemariRtc_Poll(pollPtr, 4096, 4096), 0, "Closed peer must emit no events");

    lib.SemariRtc_Close(peer3);
    lib.SemariRtc_Close(peer4);

    console.log("[VerifySemariRtcBridge] PASS: 모든 SemariRtc.jslib 계약 검증(dynCall=0, 24B 프레이밍, N2 20B Heartbeat 골든 벡터, 공유 ctrl seq, 큐 상한/OOB 보존, 잘린 버퍼 보존, 가시성/종료 정리)을 통과했습니다.");
}

runTests().catch((err) => {
    console.error("[VerifySemariRtcBridge] FAIL:", err);
    process.exit(1);
});
