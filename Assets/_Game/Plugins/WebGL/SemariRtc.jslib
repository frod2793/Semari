// SemariRtc.jslib
// [기능]: WebGL 브라우저 RTCPeerConnection + negotiated RTCDataChannel(0=ctrl, 1=state) 및
//         JS→C# pull 폴링 고정 링 큐(고정 1024 이벤트 슬롯 재사용 + 고정 1 MiB Uint8Array 페이로드 링 버퍼, 직접 역방향 콜백 미사용),
//         피어별 고정 bounded OOB Failed/Closed 플래그 + 실패 피어의 구(stale) 큐 이벤트 즉시 무효화(resurrect 방지),
//         피어·채널별 JS 최종 송신 시퀀스 카운터(nextCtrlSeq, nextStateSeq) 단독 소유 및
//         첫 유효 C# Hello(1)/Welcome(2) 송신으로 sessionEpoch 확보 후 시작되는 20B JS Heartbeat 브리지(설계 §2.4·§4·§6.3, 계획 §5.4).
// [작성자]: 윤승종

var LibrarySemariRtc = {
    $semariRtcState: {
        initialized: false,
        nextHandle: 1,
        peers: {},

        // Semari 와이어 프로토콜 버전. C# WireHeader.CurrentProtocolVersion과 반드시 같아야 한다(2026-11-11: 1 → 2, LevelState 25B).
        protocolVersion: 2,

        // 고정 용량 상수 (설계 §2.4, 계획 §5.3·§5.4)
        maxEvents: 1024,
        maxPayloadBytes: 1048576,      // 1 MiB (1,048,576 B)
        maxCtrlMessageBytes: 16384,    // 16 KiB (WireHeader.MaxControlMessageBytes)
        maxStateMessageBytes: 1100,    // 1,100 B (WireHeader.MaxStateMessageBytes)
        maxSdpOrCandidateBytes: 16384, // 16 KiB (SignalCodec.MaxBodyBytes)
        bufferedLowThreshold: 65536,   // 64 KiB (설계 §4)
        pollHeaderBytes: 24,           // 24B 고정 헤더

        // 사전 할당 고정 1024 이벤트 슬롯 링 버퍼 (매 메시지 객체 할당 방지)
        eventSlots: null,
        slotHead: 0,
        slotTail: 0,
        slotCount: 0,

        // 사전 할당 고정 1 MiB Uint8Array 페이로드 링 버퍼 (매 메시지 new Uint8Array 할당 방지)
        payloadRing: null,
        ringRead: 0,
        ringWrite: 0,
        ringUsedBytes: 0,

        // 고정 bounded Out-of-Band 상태 플래그:
        // 1) 가시성 변경 pending 플래그 (단일 boolean/값)
        pendingVisibilityEvent: false,
        pendingVisibilityValue: 1,

        // 2) 피어별 OOB Failed 신호(최대 64개 고정 슬롯 링, 중복 적재 방지)
        maxFailedPeerSignals: 64,
        failedPeerRing: null,
        failedPeerHead: 0,
        failedPeerTail: 0,
        failedPeerCount: 0,

        visibilityWatched: false,
        visibilityHandler: null,
        isVisible: true,

        utf8Encoder: null,

        ensureInitialized: function () {
            if (this.initialized) {
                return;
            }
            this.initialized = true;
            this.utf8Encoder = (typeof TextEncoder === "function") ? new TextEncoder() : null;
            this.payloadRing = new Uint8Array(this.maxPayloadBytes);
            this.eventSlots = new Array(this.maxEvents);
            for (var i = 0; i < this.maxEvents; i++) {
                this.eventSlots[i] = {
                    valid: false,
                    kind: 0,
                    peer: 0,
                    channel: 0,
                    peerState: 0,
                    isVisible: 1,
                    ringOffset: 0,
                    ringOccupiedBytes: 0,
                    payloadLen: 0,
                    sdpLen: 0,
                    candLen: 0,
                    midLen: 0
                };
            }
            this.failedPeerRing = new Int32Array(this.maxFailedPeerSignals);
        },

        // Semari 현재 프로토콜(protocolVersion) 정의 메시지 타입 및 기대 채널/크기 검증
        // 반환: false = 일반 바이너리(현재 Semari 프로토콜 아님, 무변형 통과), true = 유효한 Semari 패킷(JS가 최종 seq 정규화)
        isValidSemariProtoPacket: function (channelId, srcView, len) {
            if (!srcView || len < 10) {
                return false;
            }
            if (srcView[0] !== semariRtcState.protocolVersion) {
                return false;
            }
            var type = srcView[1];
            var epoch = ((srcView[2]) | (srcView[3] << 8) | (srcView[4] << 16) | (srcView[5] << 24)) >>> 0;
            if (epoch === 0) {
                return false;
            }

            if (channelId === 0) {
                switch (type) {
                    case 1:  return len === 26; // Hello
                    case 2:  return len === 15; // Welcome
                    case 3:  return len === 11; // Reject
                    case 10: return len === 12; // LobbySelect
                    case 11: return len === 12; // LobbyReady
                    case 12: return len === 38; // LobbySnapshot
                    case 13: return len === 79; // Nickname
                    case 14: return len === 22; // SwapRequest
                    case 15: return len === 15; // SwapReply
                    case 16: return len === 16; // StageVote
                    case 17: return len === 262; // UiSnapshot
                    case 18: return len === 16; // LoadingReadyStatus
                    case 20: return len === 16; // LevelLoad
                    case 21: return len === 13; // SceneReady
                    case 22: return len === 13; // SceneLoadFailed
                    case 23: return len === 16; // LevelBegin
                    case 24: return len === 25; // LevelState (10 + 15, deviceMask 포함)
                    case 25: return len === 10; // RequestRestart
                    case 26: return len === 10; // RequestReturnToRoom
                    case 27: return len === 14; // ReturnToRoom
                    case 30: return len === 20; // Heartbeat
                    case 31: return len === 10; // ResyncRequest
                    case 42: return len === 15; // EmojiRequest
                    case 43: return len === 19; // EmojiEvent
                    default: return false;
                }
            } else if (channelId === 1) {
                if (type === 40) {
                    // Action held bits 5..7 and snapshot flags 3..7 reuse existing u8 fields (C# ValidateShape).
                    return len === 38; // Input (10 + 4 + 24)
                }
                if (type === 41) {
                    if (len < 15 || len > 711) {
                        return false;
                    }
                    var count = srcView[14];
                    return count <= 24 && len === (15 + count * 29); // Snapshot
                }
                return false;
            }
            return false;
        },

        readUtf8: function (ptr, len) {
            if (!ptr || len <= 0) {
                return "";
            }
            if (typeof UTF8ToString === "function") {
                return UTF8ToString(ptr, len);
            }
            if (typeof Buffer !== "undefined") {
                return Buffer.from(HEAPU8.buffer, HEAPU8.byteOffset + ptr, len).toString("utf8");
            }
            var slice = HEAPU8.subarray(ptr, ptr + len);
            var out = "";
            for (var i = 0; i < slice.length; i++) {
                out += String.fromCharCode(slice[i]);
            }
            return out;
        },

        encodeUtf8: function (str) {
            if (!str || str.length === 0) {
                return new Uint8Array(0);
            }
            if (this.utf8Encoder) {
                return this.utf8Encoder.encode(str);
            }
            if (typeof Buffer !== "undefined") {
                return new Uint8Array(Buffer.from(str, "utf8"));
            }
            var arr = [];
            for (var i = 0; i < str.length; i++) {
                var code = str.charCodeAt(i);
                if (code < 0x80) {
                    arr.push(code);
                } else if (code < 0x800) {
                    arr.push(0xc0 | (code >> 6), 0x80 | (code & 0x3f));
                } else if (code < 0xd800 || code >= 0xe000) {
                    arr.push(0xe0 | (code >> 12), 0x80 | ((code >> 6) & 0x3f), 0x80 | (code & 0x3f));
                } else {
                    i++;
                    code = 0x10000 + (((code & 0x3ff) << 10) | (str.charCodeAt(i) & 0x3ff));
                    arr.push(
                        0xf0 | (code >> 18),
                        0x80 | ((code >> 12) & 0x3f),
                        0x80 | ((code >> 6) & 0x3f),
                        0x80 | (code & 0x3f)
                    );
                }
            }
            return new Uint8Array(arr);
        },

        nowMillisecondsU32: function () {
            if (typeof performance !== "undefined" && typeof performance.now === "function") {
                return (Math.floor(performance.now()) >>> 0);
            }
            return (Date.now() >>> 0);
        },

        detectVisibility: function () {
            if (typeof document !== "undefined" && typeof document.visibilityState === "string") {
                return document.visibilityState !== "hidden";
            }
            if (typeof document !== "undefined" && typeof document.hidden === "boolean") {
                return !document.hidden;
            }
            return true;
        },

        // 특정 피어가 Failed/Close될 때, 일반 이벤트 링에 남아 있던 해당 피어의 과거 이벤트(Open, Connected, Message 등)를
        // 즉시 무효화(valid=false)하여 OOB Failed 전달 이후 과거 이벤트가 피어를 되살리는(resurrect) 현상을 원천 차단한다.
        purgeQueuedEventsForPeer: function (peerId) {
            this.ensureInitialized();
            if (this.slotCount <= 0) {
                return;
            }
            var idx = this.slotHead;
            for (var i = 0; i < this.slotCount; i++) {
                var slot = this.eventSlots[idx];
                if (slot.valid && slot.peer === peerId) {
                    slot.valid = false;
                }
                idx = (idx + 1) % this.maxEvents;
            }
            this.reclaimLeadingInvalidSlots();
        },

        reclaimLeadingInvalidSlots: function () {
            while (this.slotCount > 0) {
                var headSlot = this.eventSlots[this.slotHead];
                if (headSlot.valid) {
                    break;
                }
                if (headSlot.ringOccupiedBytes > 0) {
                    this.ringRead = (this.ringRead + headSlot.ringOccupiedBytes) % this.maxPayloadBytes;
                    this.ringUsedBytes -= headSlot.ringOccupiedBytes;
                    headSlot.ringOccupiedBytes = 0;
                }
                headSlot.payloadLen = 0;
                headSlot.sdpLen = 0;
                headSlot.candLen = 0;
                headSlot.midLen = 0;
                this.slotHead = (this.slotHead + 1) % this.maxEvents;
                this.slotCount--;
            }
            if (this.slotCount === 0) {
                this.slotHead = 0;
                this.slotTail = 0;
                this.ringRead = 0;
                this.ringWrite = 0;
                this.ringUsedBytes = 0;
            }
        },

        enqueueFailedPeerOob: function (peerId) {
            this.ensureInitialized();
            // 이미 OOB 링에 동일 peerId가 대기 중이면 중복 추가 생략
            var idx = this.failedPeerHead;
            for (var i = 0; i < this.failedPeerCount; i++) {
                if (this.failedPeerRing[idx] === peerId) {
                    return;
                }
                idx = (idx + 1) % this.maxFailedPeerSignals;
            }
            if (this.failedPeerCount >= this.maxFailedPeerSignals) {
                this.failedPeerHead = (this.failedPeerHead + 1) % this.maxFailedPeerSignals;
                this.failedPeerCount--;
            }
            this.failedPeerRing[this.failedPeerTail] = peerId;
            this.failedPeerTail = (this.failedPeerTail + 1) % this.maxFailedPeerSignals;
            this.failedPeerCount++;
        },

        failPeerAndPurge: function (peerId) {
            if (peerId <= 0) {
                return;
            }
            this.ensureInitialized();
            // 1. 일반 큐에 남아 있던 해당 피어의 모든 과거 이벤트(Connected/ChannelOpen/Message 등)를 즉시 무효화
            this.purgeQueuedEventsForPeer(peerId);

            // 2. 피어 연결 및 타이머 즉시 정리
            var entry = this.peers[peerId];
            if (entry && !entry.closed) {
                entry.failedSignaled = true;
                this.closePeerInternal(peerId, false);
            }

            // 3. 고정 bounded OOB Failed 신호 큐에 피어 등록
            this.enqueueFailedPeerOob(peerId);
        },

        // 고정 1024 슬롯 및 고정 1 MiB payloadRing에 이벤트 적재 (할당 0)
        enqueueRingEvent: function (
            kind,
            peer,
            channel,
            peerState,
            isVisible,
            payloadView,
            sdpBytes,
            candBytes,
            midBytes
        ) {
            this.ensureInitialized();
            this.reclaimLeadingInvalidSlots();

            if (kind === 10) {
                this.pendingVisibilityEvent = true;
                this.pendingVisibilityValue = isVisible ? 1 : 0;
                return true;
            }

            // 이미 실패·종료된 피어의 늦은 이벤트는 큐에 적재하지 않음
            if (peer > 0) {
                var entry = this.peers[peer];
                if (!entry || entry.closed || entry.failedSignaled) {
                    return false;
                }
            }

            // PeerState.Failed(4) 이벤트는 즉시 해당 피어의 stale 큐를 비우고 OOB Failed로 처리
            if (kind === 5 && peerState === 4 && peer > 0) {
                this.failPeerAndPurge(peer);
                return true;
            }

            var payloadLen = payloadView ? payloadView.byteLength : 0;
            var sdpLen = sdpBytes ? sdpBytes.byteLength : 0;
            var candLen = candBytes ? candBytes.byteLength : 0;
            var midLen = midBytes ? midBytes.byteLength : 0;
            var totalVarBytes = payloadLen + sdpLen + candLen + midLen;

            var tailPadding = 0;
            var writeOffset = this.ringWrite;
            if (totalVarBytes > 0) {
                var contiguousAtEnd = this.maxPayloadBytes - this.ringWrite;
                if (totalVarBytes > contiguousAtEnd) {
                    // 링 끝 공간이 부족하면 wrap-around 패딩을 포함해 용량 검사
                    tailPadding = contiguousAtEnd;
                    writeOffset = 0;
                }
            }

            var requiredRingBytes = tailPadding + totalVarBytes;
            if (this.slotCount >= this.maxEvents || (this.ringUsedBytes + requiredRingBytes) > this.maxPayloadBytes) {
                // 큐 초과 시: state(channel=1) 메시지만 드롭하고, ctrl(channel=0) 또는 시그널링 초과는 해당 피어 Failed 처리
                if (kind === 8 && channel === 1) {
                    return false;
                }
                if (peer > 0) {
                    this.failPeerAndPurge(peer);
                }
                return false;
            }

            if (totalVarBytes > 0) {
                var dst = writeOffset;
                if (payloadLen > 0) {
                    this.payloadRing.set(payloadView, dst);
                    dst += payloadLen;
                }
                if (sdpLen > 0) {
                    this.payloadRing.set(sdpBytes, dst);
                    dst += sdpLen;
                }
                if (candLen > 0) {
                    this.payloadRing.set(candBytes, dst);
                    dst += candLen;
                }
                if (midLen > 0) {
                    this.payloadRing.set(midBytes, dst);
                    dst += midLen;
                }
                this.ringWrite = (writeOffset + totalVarBytes) % this.maxPayloadBytes;
                this.ringUsedBytes += requiredRingBytes;
            }

            var slot = this.eventSlots[this.slotTail];
            slot.valid = true;
            slot.kind = kind | 0;
            slot.peer = peer | 0;
            slot.channel = channel & 0xff;
            slot.peerState = peerState & 0xff;
            slot.isVisible = isVisible ? 1 : 0;
            slot.ringOffset = writeOffset;
            slot.ringOccupiedBytes = requiredRingBytes;
            slot.payloadLen = payloadLen;
            slot.sdpLen = sdpLen;
            slot.candLen = candLen;
            slot.midLen = midLen;

            this.slotTail = (this.slotTail + 1) % this.maxEvents;
            this.slotCount++;
            return true;
        },

        mapPeerState: function (pc) {
            var stateStr = pc.connectionState || pc.iceConnectionState || "new";
            switch (stateStr) {
                case "new":
                    return 0; // RtcPeerState.New
                case "connecting":
                case "checking":
                    return 1; // RtcPeerState.Connecting
                case "connected":
                case "completed":
                    return 2; // RtcPeerState.Connected
                case "disconnected":
                    return 3; // RtcPeerState.Disconnected
                case "failed":
                    return 4; // RtcPeerState.Failed
                case "closed":
                    return 5; // RtcPeerState.Closed
                default:
                    return 0;
            }
        },

        // 실제 선택된 pair만 관측한다. 이전 상태/닫힌 피어의 비동기 결과는 캐시를 되살리지 못한다.
        refreshSelectedPair: function (entry) {
            var generation = ++entry.selectedPairGeneration;
            entry.selectedPairIsRelay = -1;
            if (entry.closed || !entry.pc || this.mapPeerState(entry.pc) !== 2 ||
                typeof entry.pc.getStats !== "function") {
                return;
            }
            var pc = entry.pc;
            Promise.resolve().then(function () {
                return pc.getStats();
            }).then(function (stats) {
                if (entry.closed || entry.pc !== pc || entry.selectedPairGeneration !== generation) {
                    return;
                }
                var selectedId = null;
                var ambiguous = false;
                stats.forEach(function (row) {
                    if (row.type === "transport" && row.selectedCandidatePairId) {
                        if (selectedId !== null && selectedId !== row.selectedCandidatePairId) {
                            ambiguous = true;
                        }
                        selectedId = row.selectedCandidatePairId;
                    }
                });
                var pair = selectedId !== null ? stats.get(selectedId) : null;
                // selectedCandidatePairId 미지원일 때만 유일 nominated+succeeded pair를 허용한다.
                if (selectedId === null) {
                    stats.forEach(function (row) {
                        if (row.type === "candidate-pair" && row.nominated === true && row.state === "succeeded") {
                            if (pair !== null) {
                                ambiguous = true;
                            }
                            pair = row;
                        }
                    });
                }
                if (ambiguous || !pair || pair.type !== "candidate-pair" || pair.state !== "succeeded") {
                    return;
                }
                var local = stats.get(pair.localCandidateId);
                var remote = stats.get(pair.remoteCandidateId);
                var validType = function (candidate) {
                    return candidate && (candidate.candidateType === "host" || candidate.candidateType === "srflx" ||
                        candidate.candidateType === "prflx" || candidate.candidateType === "relay");
                };
                if (!validType(local) || !validType(remote) || local.type !== "local-candidate" || remote.type !== "remote-candidate") {
                    return;
                }
                entry.selectedPairIsRelay = local.candidateType === "relay" || remote.candidateType === "relay" ? 1 : 0;
            }).catch(function () {
                // 조회 실패는 미관측 유지. 이후 상태 이벤트에서 다시 조회한다.
            });
        },

        setupDataChannel: function (entry, dc, channelId) {
            dc.binaryType = "arraybuffer";
            try {
                dc.bufferedAmountLowThreshold = this.bufferedLowThreshold;
            } catch (e) {
            }

            var self = this;
            var peerId = entry.id;

            dc.onopen = function () {
                if (entry.closed || entry.failedSignaled) {
                    return;
                }
                self.enqueueRingEvent(6, peerId, channelId, 2, self.isVisible, null, null, null, null);
            };

            dc.onclose = function () {
                if (entry.closed || entry.failedSignaled) {
                    return;
                }
                self.enqueueRingEvent(7, peerId, channelId, 5, self.isVisible, null, null, null, null);
            };

            dc.onerror = function () {
                if (entry.closed || entry.failedSignaled) {
                    return;
                }
                self.failPeerAndPurge(peerId);
            };

            dc.onbufferedamountlow = function () {
                if (entry.closed || entry.failedSignaled) {
                    return;
                }
                self.enqueueRingEvent(9, peerId, channelId, 2, self.isVisible, null, null, null, null);
            };

            dc.onmessage = function (ev) {
                if (entry.closed || entry.failedSignaled || !ev) {
                    return;
                }
                var data = ev.data;
                var bytesView = null;
                if (data instanceof ArrayBuffer) {
                    bytesView = new Uint8Array(data);
                } else if (ArrayBuffer.isView(data)) {
                    bytesView = new Uint8Array(data.buffer, data.byteOffset, data.byteLength);
                } else {
                    self.failPeerAndPurge(peerId);
                    return;
                }

                var len = bytesView.byteLength;
                if (len <= 0) {
                    return;
                }

                // 큐 적재 전 크기 예산 검사 (설계 §4: state <= 1,100B, ctrl <= 16KiB)
                if (channelId === 1) {
                    if (len > self.maxStateMessageBytes) {
                        return;
                    }
                } else if (channelId === 0) {
                    if (len > self.maxCtrlMessageBytes) {
                        self.failPeerAndPurge(peerId);
                        return;
                    }
                } else {
                    return;
                }

                // 별도 Uint8Array 복사 할당 없이 고정 1 MiB payloadRing에 직접 적재
                self.enqueueRingEvent(8, peerId, channelId, 2, self.isVisible, bytesView, null, null, null);
            };
        },

        // N2 HeartbeatPayload 20바이트 골든 벡터와 100% 동일한 레이아웃을 피어별 사전 할당 버퍼에 기록:
        // Header (10B LE): proto(u8=protocolVersion) | type(u8=30) | epoch(u32 LE) | gen(u16 LE=0) | seq(u16 LE)
        // Body   (10B LE): sentMs(u32 LE) | visible(u8: 0/1) | source(u8=1: JavaScript) | simTick(u32 LE=0)
        buildJsHeartbeatPacketInto: function (targetU8, epoch, seq, sentMs, isVisible) {
            var view = new DataView(targetU8.buffer, targetU8.byteOffset, 20);
            view.setUint8(0, semariRtcState.protocolVersion);// proto = WireHeader.CurrentProtocolVersion
            view.setUint8(1, 30);                         // type = WireMessageType.Heartbeat(30)
            view.setUint32(2, epoch >>> 0, true);         // sessionEpoch (u32 LE)
            view.setUint16(6, 0, true);                   // levelGeneration = 0 (세션/하트비트 메시지는 gen=0 고정)
            view.setUint16(8, seq & 0xffff, true);        // sequence (u16 LE, JS 피어별 카운터에서 발급)
            view.setUint32(10, sentMs >>> 0, true);       // sentMilliseconds (u32 LE)
            view.setUint8(14, isVisible ? 1 : 0);         // isVisible (u8: 1 or 0)
            view.setUint8(15, 1);                         // source = HeartbeatSource.JavaScript(1)
            view.setUint32(16, 0, true);                  // simTick = 0 (설계 §4: JS heartbeat는 항상 0)
        },

        sendJsHeartbeatForPeer: function (entry, isVisibleOverride) {
            if (!entry || entry.closed || !entry.hasValidEpoch || entry.hbEpoch === 0) {
                return false;
            }
            var dc = entry.channels[0];
            if (!dc || dc.readyState !== "open") {
                return false;
            }
            var vis = (typeof isVisibleOverride === "boolean") ? isVisibleOverride : this.isVisible;
            var seq = entry.nextCtrlSeq & 0xffff;
            entry.nextCtrlSeq = (entry.nextCtrlSeq + 1) & 0xffff;
            var sentMs = this.nowMillisecondsU32();
            this.buildJsHeartbeatPacketInto(entry.hbPacketBuf, entry.hbEpoch, seq, sentMs, vis);
            try {
                dc.send(entry.hbPacketBuf);
                return true;
            } catch (e) {
                return false;
            }
        },

        ensurePeerHeartbeatTimerStarted: function (entry) {
            if (!entry || entry.closed || !entry.hasValidEpoch || entry.hbEpoch === 0) {
                return;
            }
            if (entry.hbTimerId !== null) {
                return;
            }
            var intervalMs = entry.hbIntervalMs >= 100 ? entry.hbIntervalMs : 1000;
            entry.heartbeatEnabled = true;
            var self = this;
            entry.hbTimerId = setInterval(function () {
                if (entry.closed || !entry.heartbeatEnabled || !entry.hasValidEpoch) {
                    self.stopPeerHeartbeatTimer(entry);
                    return;
                }
                self.sendJsHeartbeatForPeer(entry, self.isVisible);
            }, intervalMs);
        },

        stopPeerHeartbeatTimer: function (entry) {
            if (!entry) {
                return;
            }
            entry.heartbeatEnabled = false;
            if (entry.hbTimerId !== null) {
                clearInterval(entry.hbTimerId);
                entry.hbTimerId = null;
            }
        },

        closePeerInternal: function (peerId, removeEntry) {
            var entry = this.peers[peerId];
            if (!entry) {
                return;
            }
            entry.closed = true;
            entry.selectedPairGeneration++;
            entry.selectedPairIsRelay = -1;
            this.stopPeerHeartbeatTimer(entry);

            for (var ch = 0; ch <= 1; ch++) {
                var dc = entry.channels[ch];
                if (dc) {
                    dc.onopen = null;
                    dc.onclose = null;
                    dc.onerror = null;
                    dc.onmessage = null;
                    dc.onbufferedamountlow = null;
                    try {
                        dc.close();
                    } catch (e) {
                    }
                    entry.channels[ch] = null;
                }
            }

            if (entry.pc) {
                entry.pc.onicecandidate = null;
                entry.pc.onicegatheringstatechange = null;
                entry.pc.onconnectionstatechange = null;
                entry.pc.oniceconnectionstatechange = null;
                try {
                    entry.pc.close();
                } catch (e) {
                }
                entry.pc = null;
            }
            entry.remoteDescPromise = null;

            if (removeEntry) {
                this.purgeQueuedEventsForPeer(peerId);
                delete this.peers[peerId];
            }
        }
    },

    SemariRtc_CreatePeer: function (configJsonPtr, configJsonLen) {
        semariRtcState.ensureInitialized();

        var RtcCtor = (typeof RTCPeerConnection !== "undefined")
            ? RTCPeerConnection
            : ((typeof window !== "undefined" && window.RTCPeerConnection) ? window.RTCPeerConnection : null);
        if (!RtcCtor) {
            return -1;
        }

        var rtcConfig = { iceServers: [], iceTransportPolicy: "all" };
        if (configJsonPtr && configJsonLen > 0) {
            try {
                var jsonText = semariRtcState.readUtf8(configJsonPtr, configJsonLen);
                var parsed = JSON.parse(jsonText);
                if (parsed && Array.isArray(parsed.iceServers)) {
                    rtcConfig.iceServers = parsed.iceServers;
                }
                if (parsed && parsed.forceRelay === true) {
                    rtcConfig.iceTransportPolicy = "relay";
                }
            } catch (e) {
                return -1;
            }
        }

        var pc = null;
        try {
            pc = new RtcCtor(rtcConfig);
        } catch (e) {
            return -1;
        }

        var handle = semariRtcState.nextHandle++;
        if (handle <= 0 || handle > 0x7fffffff) {
            semariRtcState.nextHandle = 1;
            handle = semariRtcState.nextHandle++;
        }

        var entry = {
            id: handle,
            pc: pc,
            channels: { 0: null, 1: null },
            closed: false,
            failedSignaled: false,
            lastReportedState: -1,
            selectedPairGeneration: 0,
            selectedPairIsRelay: -1,
            iceDoneSignaled: false,
            // 피어별 사전 할당 송신 스크래치 버퍼 (호출자 ReadOnlySpan/HEAPU8 원본 불변 보장)
            ctrlSendScratch: new Uint8Array(semariRtcState.maxCtrlMessageBytes),
            stateSendScratch: new Uint8Array(semariRtcState.maxStateMessageBytes),
            hbPacketBuf: new Uint8Array(20),
            // 피어·채널별 JS 단독 소유 최종 송신 시퀀스 카운터 (0..65535 wrap)
            nextCtrlSeq: 0,
            nextStateSeq: 0,
            // 첫 유효 C# Hello(1)/Welcome(2) 송신에서 확보되는 sessionEpoch
            hasValidEpoch: false,
            hbEpoch: 0,
            hbIntervalMs: 1000,
            heartbeatEnabled: false,
            hbTimerId: null,
            // 피어별 원격 SDP(setRemoteDescription) 적용 완료 Promise:
            // CreateAnswer 및 원격 SDP 이후의 AddCandidate가 반드시 setRemoteDescription 성공 완료 후에만 실행되도록 체이닝한다.
            remoteDescPromise: null
        };

        try {
            var ctrlDc = pc.createDataChannel("ctrl", {
                ordered: true,
                negotiated: true,
                id: 0
            });
            var stateDc = pc.createDataChannel("state", {
                ordered: false,
                maxRetransmits: 0,
                negotiated: true,
                id: 1
            });
            entry.channels[0] = ctrlDc;
            entry.channels[1] = stateDc;
            semariRtcState.setupDataChannel(entry, ctrlDc, 0);
            semariRtcState.setupDataChannel(entry, stateDc, 1);
        } catch (e) {
            try {
                pc.close();
            } catch (ignore) {
            }
            return -1;
        }

        semariRtcState.peers[handle] = entry;

        pc.onicecandidate = function (ev) {
            if (entry.closed || entry.failedSignaled) {
                return;
            }
            if (ev && ev.candidate && ev.candidate.candidate) {
                var candBytes = semariRtcState.encodeUtf8(ev.candidate.candidate);
                var midStr = (ev.candidate.sdpMid !== null && ev.candidate.sdpMid !== undefined)
                    ? String(ev.candidate.sdpMid)
                    : "0";
                var midBytes = semariRtcState.encodeUtf8(midStr);
                if (candBytes.byteLength > semariRtcState.maxSdpOrCandidateBytes || midBytes.byteLength > 255) {
                    semariRtcState.failPeerAndPurge(handle);
                    return;
                }
                semariRtcState.enqueueRingEvent(3, handle, 0, 1, semariRtcState.isVisible, null, null, candBytes, midBytes);
            } else {
                if (!entry.iceDoneSignaled) {
                    entry.iceDoneSignaled = true;
                    semariRtcState.enqueueRingEvent(4, handle, 0, 1, semariRtcState.isVisible, null, null, null, null);
                }
            }
        };

        pc.onicegatheringstatechange = function () {
            if (entry.closed || entry.failedSignaled || !entry.pc) {
                return;
            }
            if (entry.pc.iceGatheringState === "complete" && !entry.iceDoneSignaled) {
                entry.iceDoneSignaled = true;
                semariRtcState.enqueueRingEvent(4, handle, 0, 1, semariRtcState.isVisible, null, null, null, null);
            }
        };

        var reportStateChange = function () {
            if (entry.closed || entry.failedSignaled || !entry.pc) {
                return;
            }
            var mapped = semariRtcState.mapPeerState(entry.pc);
            semariRtcState.refreshSelectedPair(entry);
            if (mapped === entry.lastReportedState) {
                return;
            }
            entry.lastReportedState = mapped;
            semariRtcState.enqueueRingEvent(5, handle, 0, mapped, semariRtcState.isVisible, null, null, null, null);
        };

        pc.onconnectionstatechange = reportStateChange;
        pc.oniceconnectionstatechange = reportStateChange;

        return handle;
    },

    SemariRtc_SetRemote: function (peer, sdpKind, sdpPtr, sdpLen) {
        var entry = semariRtcState.peers[peer];
        if (!entry || entry.closed || entry.failedSignaled || !entry.pc || !sdpPtr || sdpLen <= 0 || sdpLen > semariRtcState.maxSdpOrCandidateBytes) {
            if (entry && !entry.closed) {
                semariRtcState.failPeerAndPurge(peer);
            }
            return;
        }

        var sdp = semariRtcState.readUtf8(sdpPtr, sdpLen);
        var typeStr = (sdpKind === 0) ? "offer" : "answer";

        var basePromise = entry.remoteDescPromise ? entry.remoteDescPromise : Promise.resolve(true);
        entry.remoteDescPromise = basePromise
            .then(function (prevOk) {
                if (prevOk === false || entry.closed || entry.failedSignaled || !entry.pc) {
                    return false;
                }
                return Promise.resolve(entry.pc.setRemoteDescription({ type: typeStr, sdp: sdp }))
                    .then(function () {
                        if (entry.closed || entry.failedSignaled || !entry.pc) {
                            return false;
                        }
                        return true;
                    });
            })
            .catch(function () {
                if (!entry.closed) {
                    semariRtcState.failPeerAndPurge(peer);
                }
                return false;
            });
    },

    SemariRtc_AddCandidate: function (peer, candPtr, candLen, midPtr, midLen) {
        var entry = semariRtcState.peers[peer];
        if (!entry || entry.closed || entry.failedSignaled || !entry.pc) {
            return;
        }

        // 원격 SDP(SetRemote)가 먼저 요청되어야 하며, 그 Promise가 성공적으로 완료(true)된 뒤에만 addIceCandidate를 실행한다.
        if (!entry.remoteDescPromise) {
            semariRtcState.failPeerAndPurge(peer);
            return;
        }

        if (!candPtr || candLen <= 0) {
            entry.remoteDescPromise = entry.remoteDescPromise
                .then(function (remoteOk) {
                    if (!remoteOk || entry.closed || entry.failedSignaled || !entry.pc) {
                        return false;
                    }
                    if (typeof entry.pc.addIceCandidate === "function") {
                        return Promise.resolve(entry.pc.addIceCandidate(null)).then(function () {
                            return !entry.closed && !entry.failedSignaled;
                        });
                    }
                    return true;
                })
                .catch(function () {
                    return !entry.closed && !entry.failedSignaled;
                });
            return;
        }

        if (candLen > semariRtcState.maxSdpOrCandidateBytes || midLen < 0 || midLen > 255) {
            semariRtcState.failPeerAndPurge(peer);
            return;
        }

        var candidate = semariRtcState.readUtf8(candPtr, candLen);
        var sdpMid = (midPtr && midLen > 0) ? semariRtcState.readUtf8(midPtr, midLen) : "0";

        entry.remoteDescPromise = entry.remoteDescPromise
            .then(function (remoteOk) {
                if (!remoteOk || entry.closed || entry.failedSignaled || !entry.pc) {
                    return false;
                }
                return Promise.resolve(entry.pc.addIceCandidate({ candidate: candidate, sdpMid: sdpMid }))
                    .then(function () {
                        if (entry.closed || entry.failedSignaled || !entry.pc) {
                            return false;
                        }
                        return true;
                    });
            })
            .catch(function () {
                if (!entry.closed) {
                    semariRtcState.failPeerAndPurge(peer);
                }
                return false;
            });
    },

    SemariRtc_CreateOffer: function (peer) {
        var entry = semariRtcState.peers[peer];
        if (!entry || entry.closed || entry.failedSignaled || !entry.pc) {
            return;
        }

        var localSdp = "";
        Promise.resolve()
            .then(function () {
                if (entry.closed || entry.failedSignaled || !entry.pc) {
                    return null;
                }
                return entry.pc.createOffer();
            })
            .then(function (offer) {
                if (!offer || entry.closed || entry.failedSignaled || !entry.pc) {
                    return null;
                }
                localSdp = offer.sdp || "";
                return entry.pc.setLocalDescription(offer);
            })
            .then(function () {
                if (entry.closed || entry.failedSignaled || !entry.pc || !localSdp) {
                    return;
                }
                var sdpBytes = semariRtcState.encodeUtf8(localSdp);
                if (sdpBytes.byteLength <= 0 || sdpBytes.byteLength > semariRtcState.maxSdpOrCandidateBytes) {
                    semariRtcState.failPeerAndPurge(peer);
                    return;
                }
                semariRtcState.enqueueRingEvent(1, peer, 0, 1, semariRtcState.isVisible, null, sdpBytes, null, null);
            })
            .catch(function () {
                if (!entry.closed) {
                    semariRtcState.failPeerAndPurge(peer);
                }
            });
    },

    SemariRtc_CreateAnswer: function (peer) {
        var entry = semariRtcState.peers[peer];
        if (!entry || entry.closed || entry.failedSignaled || !entry.pc) {
            return;
        }

        // CreateAnswer는 반드시 선행 SetRemote(Offer)의 setRemoteDescription 성공 완료(true)에 종속된다.
        if (!entry.remoteDescPromise) {
            semariRtcState.failPeerAndPurge(peer);
            return;
        }

        var localSdp = "";
        entry.remoteDescPromise = entry.remoteDescPromise
            .then(function (remoteOk) {
                if (!remoteOk || entry.closed || entry.failedSignaled || !entry.pc) {
                    return false;
                }
                return Promise.resolve(entry.pc.createAnswer())
                    .then(function (answer) {
                        if (!answer || entry.closed || entry.failedSignaled || !entry.pc) {
                            return false;
                        }
                        localSdp = answer.sdp || "";
                        return Promise.resolve(entry.pc.setLocalDescription(answer)).then(function () {
                            if (entry.closed || entry.failedSignaled || !entry.pc || !localSdp) {
                                return false;
                            }
                            var sdpBytes = semariRtcState.encodeUtf8(localSdp);
                            if (sdpBytes.byteLength <= 0 || sdpBytes.byteLength > semariRtcState.maxSdpOrCandidateBytes) {
                                semariRtcState.failPeerAndPurge(peer);
                                return false;
                            }
                            semariRtcState.enqueueRingEvent(2, peer, 0, 1, semariRtcState.isVisible, null, sdpBytes, null, null);
                            return true;
                        });
                    });
            })
            .catch(function () {
                if (!entry.closed) {
                    semariRtcState.failPeerAndPurge(peer);
                }
                return false;
            });
    },

    // SemariRtc_Send(peer, ch, ptr, len) -> int (1=성공, 0=실패)
    // - 호출자 HEAPU8[ptr..ptr+len] 원본 메모리는 절대 수정하지 않고 피어별 사전 할당 송신 스크래치(ctrlSendScratch/stateSendScratch)로 복사한다.
    // - 유효한 Semari 현재 프로토콜 패킷이면 JS가 피어·채널별 단독 소유 카운터(nextCtrlSeq / nextStateSeq)로
    //   복사본의 오프셋 [8..9] sequence(u16 LE)를 정규화하여 C# 송신과 JS 백그라운드 Heartbeat 간 시퀀스 충돌을 원천 차단한다.
    // - Semari 현재 프로토콜 헤더가 없는 일반 바이너리(transport smoke 등)는 바이트 변형 없이 그대로 전송한다.
    // - 첫 유효 C# Hello(type=1) 또는 Welcome(type=2) 송신 시 sessionEpoch(!=0)를 캡처하여 그때부터 JS Heartbeat(gen=0, source=1, simTick=0)를 활성화한다.
    SemariRtc_Send: function (peer, ch, ptr, len) {
        var entry = semariRtcState.peers[peer];
        if (!entry || entry.closed || entry.failedSignaled || !ptr || len <= 0) {
            return 0;
        }

        var channelId = ch & 0xff;
        var scratch = null;
        if (channelId === 0) {
            if (len > semariRtcState.maxCtrlMessageBytes) {
                return 0;
            }
            scratch = entry.ctrlSendScratch;
        } else if (channelId === 1) {
            if (len > semariRtcState.maxStateMessageBytes) {
                return 0;
            }
            scratch = entry.stateSendScratch;
        } else {
            return 0;
        }

        var dc = entry.channels[channelId];
        if (!dc || dc.readyState !== "open") {
            return 0;
        }

        try {
            var srcView = HEAPU8.subarray(ptr, ptr + len);
            var outSlice = scratch.subarray(0, len);
            outSlice.set(srcView);

            if (semariRtcState.isValidSemariProtoPacket(channelId, outSlice, len)) {
                var assignedSeq = 0;
                if (channelId === 0) {
                    assignedSeq = entry.nextCtrlSeq & 0xffff;
                    entry.nextCtrlSeq = (entry.nextCtrlSeq + 1) & 0xffff;

                    var msgType = outSlice[1];
                    // 첫 유효 C# Hello(1) 또는 Welcome(2) 송신에서 sessionEpoch를 확보하고 JS Heartbeat 시작
                    if (msgType === 1 || msgType === 2) {
                        var pktEpoch = ((outSlice[2]) | (outSlice[3] << 8) | (outSlice[4] << 16) | (outSlice[5] << 24)) >>> 0;
                        if (pktEpoch !== 0) {
                            entry.hbEpoch = pktEpoch;
                            entry.hasValidEpoch = true;
                            semariRtcState.ensurePeerHeartbeatTimerStarted(entry);
                        }
                    }
                } else {
                    assignedSeq = entry.nextStateSeq & 0xffff;
                    entry.nextStateSeq = (entry.nextStateSeq + 1) & 0xffff;
                }

                // 복사본(outSlice)의 [8..9] 위치에만 JS 최종 시퀀스 번호(u16 LE) 기록 (원본 ptr 불변)
                outSlice[8] = assignedSeq & 0xff;
                outSlice[9] = (assignedSeq >>> 8) & 0xff;
            }

            dc.send(outSlice);
            return 1;
        } catch (e) {
            return 0;
        }
    },

    // -1=미관측, 0=실제 direct pair, 1=실제 relay pair. 후보 존재로 추정하지 않는다.
    SemariRtc_SelectedPairIsRelay: function (peer) {
        var entry = semariRtcState.peers[peer];
        return !entry || entry.closed || entry.failedSignaled ? -1 : entry.selectedPairIsRelay;
    },

    SemariRtc_Buffered: function (peer, ch) {
        var entry = semariRtcState.peers[peer];
        if (!entry || entry.closed || entry.failedSignaled) {
            return 0;
        }
        var dc = entry.channels[ch & 0xff];
        if (!dc || typeof dc.bufferedAmount !== "number") {
            return 0;
        }
        return dc.bufferedAmount | 0;
    },

    SemariRtc_Close: function (peer) {
        semariRtcState.closePeerInternal(peer, true);
    },

    SemariRtc_StartJsHeartbeat: function (peer, intervalMs) {
        var entry = semariRtcState.peers[peer];
        if (!entry || entry.closed || entry.failedSignaled) {
            return;
        }
        if (!intervalMs || intervalMs <= 0) {
            semariRtcState.stopPeerHeartbeatTimer(entry);
            return;
        }
        entry.hbIntervalMs = intervalMs < 100 ? 100 : intervalMs;
        if (entry.hasValidEpoch && entry.hbEpoch !== 0) {
            semariRtcState.stopPeerHeartbeatTimer(entry);
            semariRtcState.ensurePeerHeartbeatTimerStarted(entry);
        }
    },

    SemariRtc_StopJsHeartbeat: function (peer) {
        var entry = semariRtcState.peers[peer];
        if (!entry) {
            return;
        }
        semariRtcState.stopPeerHeartbeatTimer(entry);
    },

    SemariRtc_StartVisibilityWatch: function () {
        semariRtcState.ensureInitialized();
        if (semariRtcState.visibilityWatched) {
            return;
        }
        semariRtcState.visibilityWatched = true;
        semariRtcState.isVisible = semariRtcState.detectVisibility();

        if (typeof document !== "undefined" && typeof document.addEventListener === "function") {
            semariRtcState.visibilityHandler = function () {
                var nowVisible = semariRtcState.detectVisibility();
                semariRtcState.isVisible = nowVisible;

                // 가시성 변경 이벤트를 고정 bounded OOB 플래그에 기록
                semariRtcState.enqueueRingEvent(10, 0, 0, 0, nowVisible, null, null, null, null);

                // 설계 §6.3: 탭 숨김(visible=0) 전환 시 이미 유효한 sessionEpoch를 확보한 활성 피어에만 즉시 Heartbeat(visible=0) 송신
                if (!nowVisible) {
                    var peerKeys = Object.keys(semariRtcState.peers);
                    for (var i = 0; i < peerKeys.length; i++) {
                        var p = semariRtcState.peers[peerKeys[i]];
                        if (p && !p.closed && !p.failedSignaled && p.hasValidEpoch && p.hbEpoch !== 0) {
                            semariRtcState.sendJsHeartbeatForPeer(p, false);
                        }
                    }
                }
            };
            document.addEventListener("visibilitychange", semariRtcState.visibilityHandler, false);
        }
    },

    SemariRtc_StopVisibilityWatch: function () {
        if (!semariRtcState.visibilityWatched) {
            return;
        }
        if (typeof document !== "undefined" &&
            typeof document.removeEventListener === "function" &&
            semariRtcState.visibilityHandler) {
            document.removeEventListener("visibilitychange", semariRtcState.visibilityHandler, false);
        }
        semariRtcState.visibilityHandler = null;
        semariRtcState.visibilityWatched = false;
    },

    // SemariRtc_Poll(bufPtr, cap, maxMessagePayloadCap) -> int:
    // - 0: 큐가 비어 있음 (또는 잘못된 인자)
    // - < 0 (-requiredBytes): 호출자 버퍼(cap) 또는 Message 페이로드 버퍼(maxMessagePayloadCap)가 부족함.
    //                         큐 헤드 이벤트를 절대 제거(pop)하지 않고 보존하여 잘림 소실을 원천 방지함.
    // - > 0 (totalBytes): 24바이트 고정 헤더 + 가변 본문을 bufPtr에 기록하고 큐에서 1개 이벤트를 pop함.
    //
    // 24B Event Framing (Little-Endian):
    //   [0]      kind (u8: RtcEventKind 1..10)
    //   [1]      channel (u8: 0=ctrl, 1=state)
    //   [2]      peerState (u8: RtcPeerState 0..5)
    //   [3]      isVisible (u8: 0 or 1)
    //   [4..7]   peer (i32 LE)
    //   [8..11]  payloadLen (i32 LE)
    //   [12..15] sdpLen (i32 LE)
    //   [16..19] candidateLen (i32 LE)
    //   [20..23] midLen (i32 LE)
    //   [24..]   payloadBytes || sdpBytes(UTF-8) || candidateBytes(UTF-8) || midBytes(UTF-8)
    SemariRtc_Poll: function (bufPtr, cap, maxMessagePayloadCap) {
        if (!bufPtr || cap <= 0) {
            return 0;
        }
        semariRtcState.ensureInitialized();
        semariRtcState.reclaimLeadingInvalidSlots();

        // 1순위: 고정 bounded OOB Failed 피어 신호 (이미 해당 피어의 구 이벤트는 purge되어 resurrect 불가능)
        if (semariRtcState.failedPeerCount > 0) {
            if (cap < semariRtcState.pollHeaderBytes) {
                return -semariRtcState.pollHeaderBytes;
            }
            var failedPeer = semariRtcState.failedPeerRing[semariRtcState.failedPeerHead];
            semariRtcState.failedPeerHead = (semariRtcState.failedPeerHead + 1) % semariRtcState.maxFailedPeerSignals;
            semariRtcState.failedPeerCount--;

            var failView = new DataView(HEAPU8.buffer, HEAPU8.byteOffset + bufPtr, semariRtcState.pollHeaderBytes);
            failView.setUint8(0, 5); // RtcEventKind.PeerState
            failView.setUint8(1, 0);
            failView.setUint8(2, 4); // RtcPeerState.Failed
            failView.setUint8(3, semariRtcState.isVisible ? 1 : 0);
            failView.setInt32(4, failedPeer | 0, true);
            failView.setInt32(8, 0, true);
            failView.setInt32(12, 0, true);
            failView.setInt32(16, 0, true);
            failView.setInt32(20, 0, true);
            return semariRtcState.pollHeaderBytes;
        }

        // 2순위: 고정 bounded OOB VisibilityChanged 신호
        if (semariRtcState.pendingVisibilityEvent) {
            if (cap < semariRtcState.pollHeaderBytes) {
                return -semariRtcState.pollHeaderBytes;
            }
            semariRtcState.pendingVisibilityEvent = false;
            var visView = new DataView(HEAPU8.buffer, HEAPU8.byteOffset + bufPtr, semariRtcState.pollHeaderBytes);
            visView.setUint8(0, 10); // RtcEventKind.VisibilityChanged
            visView.setUint8(1, 0);
            visView.setUint8(2, 0);
            visView.setUint8(3, semariRtcState.pendingVisibilityValue ? 1 : 0);
            visView.setInt32(4, 0, true);
            visView.setInt32(8, 0, true);
            visView.setInt32(12, 0, true);
            visView.setInt32(16, 0, true);
            visView.setInt32(20, 0, true);
            return semariRtcState.pollHeaderBytes;
        }

        // 3순위: 일반 고정 1024 슬롯 + 1 MiB 링 버퍼 이벤트
        if (semariRtcState.slotCount <= 0) {
            return 0;
        }

        var slot = semariRtcState.eventSlots[semariRtcState.slotHead];
        var payloadLen = slot.payloadLen;
        var sdpLen = slot.sdpLen;
        var candLen = slot.candLen;
        var midLen = slot.midLen;
        var totalVarBytes = payloadLen + sdpLen + candLen + midLen;
        var totalBytes = semariRtcState.pollHeaderBytes + totalVarBytes;

        if (payloadLen > 0 && typeof maxMessagePayloadCap === "number" && maxMessagePayloadCap >= 0 && payloadLen > maxMessagePayloadCap) {
            return -totalBytes;
        }

        if (cap < totalBytes) {
            return -totalBytes;
        }

        var view = new DataView(HEAPU8.buffer, HEAPU8.byteOffset + bufPtr, totalBytes);
        view.setUint8(0, slot.kind & 0xff);
        view.setUint8(1, slot.channel & 0xff);
        view.setUint8(2, slot.peerState & 0xff);
        view.setUint8(3, slot.isVisible ? 1 : 0);
        view.setInt32(4, slot.peer | 0, true);
        view.setInt32(8, payloadLen | 0, true);
        view.setInt32(12, sdpLen | 0, true);
        view.setInt32(16, candLen | 0, true);
        view.setInt32(20, midLen | 0, true);

        if (totalVarBytes > 0) {
            var ringSlice = semariRtcState.payloadRing.subarray(slot.ringOffset, slot.ringOffset + totalVarBytes);
            HEAPU8.set(ringSlice, bufPtr + semariRtcState.pollHeaderBytes);
        }

        // 슬롯 해제 및 링 버퍼 읽기 포인터 전진
        slot.valid = false;
        semariRtcState.reclaimLeadingInvalidSlots();

        return totalBytes;
    }
};

autoAddDeps(LibrarySemariRtc, '$semariRtcState');
mergeInto(LibraryManager.library, LibrarySemariRtc);
