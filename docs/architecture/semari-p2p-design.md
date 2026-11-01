# Semari P2P 상세 설계 — Photon 매칭 + 플레이어 호스트 권위 WebRTC DataChannel

- 작성일: 2026-10-31 · 작성: Claude Opus 5.5 (계획자, Orca worker `task_8c13d0f559e6`) · 향후 구현: Antigravity 기본설정(사용자 배정) · 조율·독립 정적 리뷰: Codex 메인
- **상태: 계획자 추천 설계(초안) — 사용자 전체 구현 승인 대기.** 아래 "추천"은 계획자 제안이며 사용자의 새 기술·패키지·서비스 승인이 아니다. 패키지 설치·네이티브 빌드·계정·relay 활성·프로토타입·연결 시도·컴파일·테스트는 하나도 하지 않았다(`not_run`). 문서 작업이므로 컴파일은 `N/A`, Unity identity(pid/port/projectPath/status)도 `N/A`.
- **개정 2026-10-31 (Claude Opus 5.5 계획자, Orca `task_8090d64cce2c`)**: N4 착수 전 설계 충돌 정리 — §1·§2.4·§3.1·§3.3·§3.5·§4·§6.3·§6.5~§6.7(신규)·§7.2·§8만 정정. 근거·명령·미검증 항목은 [`semari-p2p-n4-design-review.md`](../implementation/semari-p2p-n4-design-review.md). 구현 현황은 바꾸지 않는다(N1·N2 완료, N3~N7 진행·미구현, 런타임 `not_run`).
- 실행 계획: [`2026-10-31-semari-p2p-implementation.md`](../superpowers/plans/2026-10-31-semari-p2p-implementation.md) · 흐름도: [`semari-p2p-flow.mmd`](semari-p2p-flow.mmd)
- 상위·관련: 토폴로지 결정 기록 [`semari-cross-platform-networking.md`](semari-cross-platform-networking.md)(D-X1~D-X3), 계층 설계 권위 [`semari-hexagonal.md`](semari-hexagonal.md), 기능·요구 추적 [`2026-10-30-semari-ingame-implementation.md`](../superpowers/plans/2026-10-30-semari-ingame-implementation.md)(G-01~G-30, A-00~A-22, AC-P1-01~20)
- 하네스: `.agents/AGENTS.md` 직접 재독, 프로필 `.agents/config/project-profile.conf` **`confirmation_status=pending` 유지**(이 문서는 conf를 바꾸지 않음). Core `architecture-principles`·`unity-safety`·`naming-and-documentation`, Profile `layered-clean`(참고), `parallel-work`·`agent-tooling`, Karpathy Guidelines 적용.

## 0. 고정 전제 (사용자 확정 — 이 문서가 바꾸지 않음)

| ID | 내용 |
|---|---|
| D-X1 | Photon은 **매칭·방 발견·시그널링만**. 실시간 게임은 방의 플레이어 1명(호스트)이 권위인 P2P. 별도 Dedicated·Fusion Shared·Fusion Host Photon relay로 대체 금지 |
| D-X2 | Photon **무료 범위 우선**, 자동 유료 전환 없음 |
| D-X3 | 직접 P2P 우선, 실패 시 **무료 범위 relay(TURN) 폴백 허용**(연결 성공률 우선). Photon relay 자동 대체 금지 |
| X-01/X-02 | WebGL(PC 브라우저)·Windows·macOS 혼합, **3명 전원 WebGL 방**·**브라우저 호스트** 지원. Standalone 호스트 의무 금지 |
| 스택 | Hexagonal Clean + UI MVVM, UniTask, VContainer, asmdef 경계(`Semari.Core` `noEngineReferences: true`) 유지. Host Migration 없음 |
| 기능 보존 | 3인 모든 기능·역할(강아지·고양이·햄스터), 탑승, 열쇠, 출구, 다시하기(retry), 방 복귀, P2~P6 장치 전부. 이 설계는 요구를 줄이지 않는다 |

## 1. 결론 요약 (구현자가 먼저 읽을 것)

| 영역 | 추천 | 상태 |
|---|---|---|
| 네이티브 P2P SDK | **libdatachannel `v0.24.6`(MPL-2.0) C API + 프로젝트 소유 C# P/Invoke 바인딩** (Win x64 DLL, macOS universal x86_64+arm64 dylib) | 계획자 추천. 네이티브 바이너리 빌드·배포·라이선스 고지 승인 필요(E-N1) |
| 대안(조건부 단기) | `com.unity.webrtc@3.0.0`(Unity Companion License, **deprecated**) — macOS Apple Silicon만 허용할 때 프로토타입 가속용 | 비추천(제품). §2.3 조건 |
| WebGL P2P | 브라우저 `RTCPeerConnection`/`RTCDataChannel`을 쓰는 프로젝트 소유 `.jslib` 브리지 | 새 외부 의존 없음 |
| 공통 | 두 백엔드가 **같은 DataChannel 2개(negotiated id 0/1)와 같은 바이너리 wire 포맷**(§4) | 상호운용 필수 |
| 매칭·시그널링 | **설치본 독립 Photon Realtime `Photon.Realtime.LoadBalancingClient`(`Assets/Photon/PhotonRealtime`, asmdef `PhotonRealtime`, changelog 4.1.8.23, `ClientType=Realtime` → `AppIdRealtime`)** + WebGL WSS(`Assets/ThirdParty/Photon/PhotonLibs/WebSocket`). Fusion 내장 `Fusion.Photon.Realtime.LoadBalancingClient`는 **internal**이라 사용 불가(§3.1) | AppId는 사용자 확정 '연결 단계에서 설정'. 코드는 지금 오프라인 구현(G-ACC-CODE), 실접속은 AppId 후(G-ACC-LIVE) |
| 게임 중 Photon | 연결 유지(시그널링·링크 재수립·방 관리 전용), **게임 패킷 0**(allowlist) | 추천 |
| relay | **Metered Open Relay Free(20 GB/월) 개발 1순위 후보**, 수동 credential·개발 빌드 전용, 하드캡 미확인이면 **fail-closed(relay 비활성)** | 활성은 미승인(G-RELAY) |
| 게임 모델 | host↔client 2개 star, 호스트 단독 물리, 입력 30 Hz·스냅숏 20 Hz·보간 100 ms(제안값) | §5 |
| 활성 경로 | 신규 `PhotonP2PSessionAdapter` 1개만 Root 등록, `FusionSessionAdapter`는 미등록 보존(롤백용) | §6.4 |

## 2. (1) P2P SDK·브라우저 상호운용

### 2.1 근거 사실 (2026-10-31 공식 1차 문서·로컬 확인)

| 사실 | 출처 |
|---|---|
| `com.unity.webrtc` README: "com.unity.webrtc is deprecated" | https://github.com/Unity-Technologies/com.unity.webrtc |
| 최신 안정 `3.0.0`(2025-09-12), 라이선스를 Unity Companion License로 변경, "Update minimum Unity version" | https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/changelog/CHANGELOG.html |
| 3.0 요구사항(영문 현행): Unity **6000.3**, Windows 10 **x64만**, macOS **Apple Silicon**(Intel 미기재), Linux Ubuntu 22.04/24.04, iOS, Android ARM64(IL2CPP). **WebGL 미지원**, UWP·iOS Simulator 미지원 | https://docs.unity3d.com/Packages/com.unity.webrtc@3.0/manual/requirements.html |
| 일문 문서(pre.7 기준)는 Intel+Apple Silicon 표기 — **버전 차이**. 3.0.0의 Intel 지원은 **근거 없음(미확인)** — 영문 현행 문서에 미기재일 뿐 미지원 확정도 아니다. 제품 판단은 '지원 근거 없음'으로 보수 처리 | 메인 확인(2026-10-31) |
| libdatachannel: MPL-2.0, Windows/macOS/Linux 지원, C API 제공, 최신 릴리스 `v0.24.6` | https://github.com/paullouisageneau/libdatachannel , https://github.com/paullouisageneau/libdatachannel/releases , https://libdatachannel.org/pages/reference.html |
| SIPSorcery: BSD-3-Clause + **추가 제한 조항(충돌 시 우선)**, Unity IL2CPP 공식 근거 없음 | https://www.nuget.org/packages/sipsorcery |
| 브라우저 DataChannel 옵션 `ordered`, `maxRetransmits`/`maxPacketLifeTime`(동시 지정 불가), `negotiated`+`id`(0~65534) | https://developer.mozilla.org/en-US/docs/Web/API/RTCPeerConnection/createDataChannel |
| 메시지 크기: `max-message-size` 미지정 시 64 KiB 가정, 작게 유지 권고 | https://developer.mozilla.org/en-US/docs/Web/API/WebRTC_API/Using_data_channels |
| `bufferedAmountLowThreshold`/`bufferedamountlow` | https://developer.mozilla.org/en-US/docs/Web/API/RTCDataChannel/bufferedAmountLowThreshold |
| `iceTransportPolicy: "relay"`는 TURN 후보만 사용 | https://developer.mozilla.org/en-US/docs/Web/API/RTCPeerConnection/RTCPeerConnection |
| 로컬: WebRTC 계열 패키지·플러그인 **미설치**(`Packages/manifest.json`, `Assets/**` 검색) | 로컬 |

### 2.2 비교 (WebGL 쪽은 세 안 모두 같은 `.jslib` 브리지)

| 안 | 네이티브 구현 | 플랫폼·아키텍처 | 라이선스 | Unity 6000.3 근거 | 장점 | 위험 |
|---|---|---|---|---|---|---|
| **N-A. libdatachannel `v0.24.6` (추천)** | C API(`rtcCreatePeerConnection`, `rtcCreateDataChannelEx`, `rtcSendMessage` 등) + C# `[DllImport]` 얇은 바인딩 | Win x64 DLL, macOS universal(x86_64+arm64) dylib — **Intel·Apple Silicon 모두 가능**(빌드 산출 기준) | MPL-2.0(동적 링크, 수정 시 해당 파일 공개·고지). 의존 libjuice·usrsctp·TLS 백엔드 라이선스 고지 필요 | 엔진 독립 네이티브 플러그인 → Unity 버전 의존 낮음. 실제 6000.3 로드 검증 `not_run` | DataChannel 전용 경량, deprecated 아님, 두 아키텍처 | 네이티브 빌드 파이프라인(CMake)·서명·notarization, 콜백 스레드→메인 큐, IL2CPP AOT 콜백 rooting, dylib 배포 |
| N-B. `com.unity.webrtc@3.0.0` (조건부 단기) | UPM 패키지 `Unity.WebRTC` | Win x64, macOS Apple Silicon(Intel은 현행 문서 미기재 → 근거 없음) | Unity Companion License | 요구사항 페이지에 6000.3 명시 | 설치·바인딩 비용 최소, libwebrtc | **deprecated**(유지보수 종료 위험), Intel Mac 지원 근거 없음, 제외, 미디어 포함 대형 바이너리 |
| N-C. SIPSorcery (비추천) | 관리 코드 WebRTC | 이론상 아키텍처 무관 | BSD-3 + 추가 제한 조항 | 근거 없음 | 네이티브 빌드 불필요 | 라이선스 추가 조항 법무 검토, IL2CPP·Mono DTLS/SCTP 미검증 |

**조건부 추천**
1. 기본: **N-A**. 이유 — 제품 요구 macOS(아키텍처 미한정)를 Intel까지 덮을 수 있는(빌드 산출 기준) 비-deprecated 공식 1차 경로, DataChannel만 필요.
2. N-B는 사용자가 "macOS = Apple Silicon만" + "deprecated 수용"을 명시할 때만 T-X4 프로토타입 가속용. 채택해도 wire·드라이버 경계(§2.4)가 같아 N-A로 드라이버 1개만 교체한다.
3. N-C는 라이선스 추가 조항 때문에 채택하지 않는다(법무 확인이 생기면 재검토).
4. 실패 시 승격: N-A 네이티브 빌드가 막히면(서명·notarization·CI 부재) → 사용자 결정으로 N-B 단기 + Intel Mac 지원 미보장 고지. 둘 다 불가 → macOS 출시 보류를 사용자에게 승격(요구 임의 축소 금지).

### 2.3 Apple Silicon / Intel 정리

| 경로 | Apple Silicon | Intel Mac | 판정 |
|---|---|---|---|
| N-A | universal dylib arm64 슬라이스 | x86_64 슬라이스 | 둘 다 지원(산출물 `lipo -info` 확인은 계획 V-N3, `not_run`) |
| N-B 3.0.0 | 영문 현행 문서 지원 | **근거 없음(미확인)** — 영문 현행 미기재, 일문 pre.7 표기는 구버전이라 3.0.0 근거로 쓰지 않음. 지원·미지원 모두 확정하지 않음 | Intel 필요 시 N-B로 보장 불가 |
| WebGL | 브라우저가 처리 | 브라우저가 처리 | 아키텍처 무관 |

Unity Player의 macOS 아키텍처 설정(Intel 64 + Apple Silicon)은 빌드 시 결정(P6, ProjectSettings 예외 E-N6).

### 2.4 드라이버 경계 (Adapters 내부, Core 비노출)

두 백엔드가 실제로 존재하므로 인터페이스 1개는 정당하다(Karpathy: 실제 2번째 구현).

```csharp
// Semari.Adapters.P2P (Adapters 계층 내부). Core·Presentation은 이 타입을 모른다.
internal interface IRtcDriver : IDisposable
{
    int CreatePeer(in RtcPeerConfig config);            // 반환: 로컬 peer handle(>0), 실패 -1
    void SetRemoteDescription(int peer, RtcSdpKind kind, string sdp);
    void AddRemoteCandidate(int peer, string candidate, string mid);
    void CreateOffer(int peer);                          // offerer(호스트)만. 결과 LocalOffer 이벤트
    void CreateAnswer(int peer);                         // answerer(클라이언트), 원격 offer 적용 후. 결과 LocalAnswer 이벤트
    bool Send(int peer, byte channel, ReadOnlySpan<byte> payload); // channel 0=ctrl, 1=state
    int GetBufferedAmount(int peer, byte channel);
    void ClosePeer(int peer);
    bool TryPollEvent(out RtcEvent ev, Span<byte> payloadBuffer); // 메인 스레드 Update에서만 호출
}
```

- `RtcEvent` 종류: `LocalOffer/LocalAnswer(sdp)`, `LocalCandidate(candidate, mid)`, `IceGatheringDone`, `PeerState(New/Connecting/Connected/Disconnected/Failed/Closed)`, `ChannelOpen(ch)`, `ChannelClosed(ch)`, `Message(ch, length)`, `BufferedLow(ch)`.
- **풀(pull) 모델**: 네이티브 콜백(libdatachannel 스레드)·JS 이벤트는 각 백엔드의 **고정 용량 큐**에 적재하고, C#은 메인 스레드에서만 `TryPollEvent`로 꺼낸다. 큐 초과 시 `state` 메시지만 버리고 `ctrl` 초과는 피어 `Failed` 처리(무제한 성장 금지).
- 협상 순서(두 백엔드 공통, 자동 협상 끔): 호스트 `CreatePeer` → 채널 0/1 negotiated 생성 → `CreateOffer` → setLocal → 송신 / 클라이언트 `CreatePeer` → 채널 0/1 생성 → `SetRemoteDescription(offer)` → `CreateAnswer` → setLocal → 송신 → 이후 candidate. libdatachannel은 `rtcConfiguration.disableAutoNegotiation=true` + 명시 `rtcSetLocalDescription`, 채널은 `rtcDataChannelInit`의 `negotiated=true`, `manualStream=true`, `stream=0/1`(필드명은 `v0.24.6` `rtc.h`로 구현 시 확인). 브라우저는 `createOffer/createAnswer`+`setLocalDescription`를 jslib 안에서 수행.
- **회복은 PeerConnection 재생성만 공통 경로로 쓴다**(새 attempt, 새 offer). 네이티브 ICE restart API는 근거를 확인하지 않았으므로 설계에 의존하지 않는다.
- N-A 바인딩: 콜백은 `[AOT.MonoPInvokeCallback]` static 메서드, 델리게이트는 static 필드로 rooting. `user_ptr` = 피어별 컨텍스트의 `GCHandle.ToIntPtr`, **해제는 quiescence 이후**(`rtcDeletePeerConnection` 반환 → 컨텍스트의 in-flight 콜백 카운터 0 → 다음 메인 스레드 프레임에 `GCHandle.Free`). 콜백은 큐 적재만 하고 큐 락 보유 중 libdatachannel API를 호출하지 않는다(교착 방지). C `bool`은 `[MarshalAs(UnmanagedType.I1)]`(1 B). `ClosePeer` 후 늦은 콜백은 컨텍스트 `IsClosed`로 폐기.
- WebGL 브리지 `SemariRtc.jslib`: JS 측 `peers[handle]`·이벤트 큐(ArrayBuffer 복사), C#이 `SemariRtc_Poll(bufPtr, cap)` 호출 시 `HEAPU8`로 복사. `channel.binaryType = "arraybuffer"`. JS→C# 직접 콜백(`dynCall`) 미사용 — 재진입·브라우저 탭 정지 중 호출 문제 회피.
- 활성 드라이버 선택은 Composition 1곳: `#if UNITY_WEBGL && !UNITY_EDITOR` → `BrowserRtcDriver`, 그 외 → `NativeRtcDriver`.
- **선택 경로 관측(개정, E-N7)**: `LinkStatus.Direct/Relayed`를 정확히 판정하려면 실제 선택된 candidate pair가 필요하다(로컬 relay 후보 존재 ≠ relay 선택). `IRtcDriver`에 `bool TryGetSelectedPairIsRelay(int peer, out bool isRelay)` 1개를 추가한다(`false` = 아직 미관측). Native는 `rtcGetSelectedCandidatePair`가 돌려준 local/remote candidate 문자열의 `typ relay` 여부(시그니처는 `v0.24.6` `rtc.h`로 구현 시 확인), Browser는 `Connected` 이후·`PeerState` 변경 시 `getStats()`를 비동기로 돌려 `transport.selectedCandidatePairId`(없으면 `nominated && state=="succeeded"` pair)의 local/remote `candidateType == "relay"`를 피어별로 캐시하고 getter가 캐시를 반환한다. 미관측 상태를 Direct로 가정하지 않는다(§6.6). 계약 변경은 Integration Owner만, 구현 연동은 N3a/N3b 원작성자.

## 3. (2) Photon 매칭·시그널링

### 3.1 경로 비교

| 안 | 내용 | 판정 |
|---|---|---|
| **M-R. Photon Realtime `LoadBalancingClient` (추천)** | 설치본 `Assets/Photon/PhotonRealtime`(asmdef `PhotonRealtime`, Photon Voice가 이미 참조), `Photon3Unity3D.dll`, WebGL용 `PhotonWebSocket.asmdef`(includePlatforms WebGL)+`WebSocket.jslib`. 방=Photon room, 시그널링=`OpRaiseEvent` 대상 지정 | 게임 시뮬과 분리(틱 없음), WebGL WSS 경로 설치본 존재(`LoadbalancingPeer.cs`가 리플렉션으로 `PhotonWebSocket` 탐색 → IL2CPP stripping preserve 확인 필요) |
| M-F. Fusion 로비 유지 | 현 `FusionSessionAdapter`(Host/Client Runner) 유지, 시그널링을 ReliableData로 | WebGL 호스트에 `AllowClientServerModesInWebGL=true`(E-X1) 필요, Fusion Runner가 게임 내내 Photon 경유 틱 트래픽 생성 → "매칭 후 Photon 게임 데이터 0"·브라우저 호스트 탭 정지 시 Fusion 세션 동반 종료와 충돌. **롤백 전용** |
| M-FR. `Fusion.Realtime.dll`(Fusion 내장 Realtime)로 Fusion AppId 사용 | — | Fusion 서버 플러그인이 비-Fusion 방 생성을 허용하는지·약관 근거 없음 → 채택 금지. **추가 사실(2026-10-31 메타데이터 판독)**: `Fusion.Realtime.dll` 2.0.12.1861의 `Fusion.Photon.Realtime.LoadBalancingClient`·`LoadBalancingPeer`·`Room`·`RoomOptions`·`RaiseEventOptions`·`IOnEventCallback`·`IInRoomCallbacks`·`ClientAppType`은 **NotPublic(internal)**, public은 `AppSettings`·`PhotonAppSettings`뿐, `InternalsVisibleTo`는 `Fusion.Plugin`·`Fusion.Runtime`·`Fusion.Sockets`만 → `Semari.Adapters`가 `AppIdRealtime`으로 단독 소유하는 것도 리플렉션 없이 불가. 리플렉션 우회·서드파티 수정 금지 |

**SDK 결정(개정)**: 매칭 요구는 설치본 독립 Realtime(`Assets/Photon/PhotonRealtime`, HEAD `7d612704`에서 추적, `PhotonVoice.asmdef`가 이미 참조)으로 충족된다 — 추가 다운로드·설치 불필요. WebGL은 `PhotonWebSocket.asmdef`(includePlatforms WebGL)의 `SocketWebTcp`를 `LoadbalancingPeer.cs`가 `Type.GetType("ExitGames.Client.Photon.SocketWebTcp, PhotonWebSocket")`로 찾으므로 link.xml preserve(E-N4)가 필요하다. 공식: WebGL 빌드는 WSS 기본(https://doc.photonengine.com/realtime/current/connection-and-authentication/secure-networks). SDK 이용 조건은 Photon License Terms(https://www.photonengine.com/terms/licenseterms) — 로컬 사본 없음, 조항 상세는 `unknown`(사용자 확인 대상).

**계정 사실**: `PhotonAppSettings.asset`에는 `AppIdFusion`·`AppIdChat`·`AppIdVoice` 키만 있고 **`AppIdRealtime` 키가 없다**(값은 조회하지 않음). 계정에 Realtime 앱이 이미 있는지는 **미확인**(존재·부재 모두 추정하지 않음). M-R의 **실접속**은 사용자가 기존 Realtime AppId를 공급하거나 직접 생성한 뒤에만 가능하다(G-ACC-LIVE, 에이전트 가입·생성·조회 금지). 사용자 확정 '연결 단계에서 설정'에 따라 코드 구현·설정 없음 실패 경로·계정 없는 계약 테스트는 지금 진행한다(G-ACC-CODE).

**요금 구분(공식 pricing, 실제 계정 플랜은 미확인)**: Realtime 무료 **20 CCU = 개발·비상용 전용**(CCU는 공식 문서상 하드캡 — 초과 접속 거절. 월 트래픽 한도 초과 시 차단인지 과금인지는 **미확인**). Fusion·Quantum 무료 **100 CCU = 출시 가능하나 Fusion/Quantum 게임 한정**, 계정당 1앱. M-R로 가면 상용 출시 시 Realtime 무료 상용 플랜 근거가 없으므로 **출시 전 플랜 결정 게이트(G-LAUNCH)**. 출처: https://www.photonengine.com/pricing , https://doc.photonengine.com/photon/current/pricing , https://blog.photonengine.com/?p=5466

### 3.2 기존 계약 호환

- `ISessionPort.StartHostAsync(roomCode, ct)` → `OpCreateRoom(roomCode, opts)`, `StartClientAsync` → `OpJoinRoom(roomCode)`. `RoomState(RoomCode, PlayerCount, MaxPlayers, IsHost)` 그대로. `IsHost` = `LocalActorNumber == 방 속성 hs`.
- `ILobbyPort`(`Current`, `LocalPlayerId`, `LobbyChanged`, `RequestSelectAnimal`, `RequestSetReady`, `StartLevelAsync`) 시그니처 불변. `PlayerId` = **Photon ActorNumber**(양수, `LobbySlot.EmptyPlayerId=0`과 충돌 없음).
- 로비 메시지(`LobbyWireCodec` Select/Ready/Snapshot)는 **P2P `ctrl` 채널**로 옮긴다(바이트 포맷 재사용, 채널 헤더만 추가). 효과: P2P 실패를 대기실에서 미리 드러냄(레벨 중 첫 실패 방지). 대기실 표시는 "연결 중/연결됨/relay" 상태 포함.
- `LobbyViewModel`·`LobbyView`·UseCase·`SessionStateRelay`는 변경 없음이 목표. 단, `SessionStateRelay`의 InLevel 자동 진입은 **`AllSceneReady` 이후 생산되는 `Stage==InLevel` 스냅숏**에 묶는다(§6.2).
- Core에 SDP·ICE·Photon·Fusion 타입 유출 금지. 새 Core 타입은 표시용 `LinkStatus` enum과 레벨 흐름 Port `ILevelFlowPort`(`CurrentLevelLoad`·`RestartLevelAsync`·`ReturnToRoomAsync`·`GetLinkStatus`·`LinkStatusChanged`)뿐이다. 인게임 계획이 `ILobbyPort`에 붙이려던 멤버를 별도 Port로 분리해 `ILobbyPort`를 바꾸지 않는다(보존된 `FusionSessionAdapter`가 무수정 컴파일 — 계획 N1).

### 3.3 방 설정

| 항목 | 값(제안) | 이유 |
|---|---|---|
| `AppVersion` | `semari-{protocol}.{content}.{revision}` (코드에서 `AppSettings` 복사본에 설정, 설정 자산 무변경) | 다른 호환 ID끼리 서로 방이 안 보임 = 버전 거절 1차 |
| Region | `FixedRegion = "kr"`(제안, 사용자 확인 대상), 코드 설정 | 같은 방 탐색 보장. 다른 region은 "방 없음" |
| `RoomOptions` | `MaxPlayers=3`, `IsVisible=false`(코드 참가), **생성 시 `IsOpen=false`**(아래 `hs` 확정 후 개방), `PlayerTtl=0`, `EmptyRoomTtl=0`, `CleanupCacheOnLeave=true`, `PublishUserId=false`, `BroadcastPropsChangeToAll=true` | 재참가 슬롯·캐시·유령 슬롯 없음(MaxPlayers 3 = 실제 인원). **TTL 0이면 끊긴 actor는 즉시 제거되고 rejoin 불가**(https://doc.photonengine.com/realtime/v5/troubleshooting/analyzing-disconnects) → Photon 손실 처리는 §6.5 |
| 방 속성 | 생성 옵션 `CustomRoomProperties`에 4개 모두: `v`(호환 ID `string`), `ep`(sessionEpoch u32 난수 ≠ 0을 `unchecked((int)epoch)`로 **`int` 박싱**, 읽기 `(uint)(int)value` — Photon 직렬화 타입표에 uint 없음, 비트 보존), `hs`(**`int` 0 자리표시**), `ph`(**`int`** 0 Lobby/1 Starting/2 InLevel). 숫자 속성은 전부 `int` 박싱으로 고정(byte·short·int 혼용 금지 — CAS 기대값 타입 불일치 방지). 입장 후 호스트만 1회 **CAS `SetCustomProperties({hs:LocalActor}, expected {hs:0})`** → 서버 확정 `OnRoomPropertiesUpdate`(hs 포함) 수신 시에만 `IsOpen=true`. 5 s 내 미확정이면 `LeaveRoom` + `Failed`(CAS 실패 콜백이 보장되지 않으므로 타임아웃 판정) | 공식: CAS로 **신규 키 초기화 불가** → `hs=0` 자리표시 필요(https://doc.photonengine.com/realtime/current/gameplay/custom-properties). 닫힌 방에서 `hs`를 확정하므로 미확정 방에 참가자가 들어오지 않는다. 참가자는 `v` 일치 ∧ `ep is int ≠ 0` ∧ `hs is int > 0` ∧ `hs`가 현재 방 멤버일 때만 남고 아니면 즉시 나감. **`hs` 불변**: 최초 관측 후 값 변경은 프로토콜 위반 → `SessionEnded`. MasterClient 전환·늦은 속성 갱신으로 호스트 승격 금지(No Host Migration) |
| Start | 호스트가 `SetCustomProperties({ph:1}, expected {ph:0})` + `IsOpen=false` (CAS), 서버 확정 후 로스터 동결. 이후 `LevelBegin` 커밋 시 `{ph:2}` expected `{ph:1}`, 방 복귀 커밋 시 `{ph:0}` expected `{ph:2}` → 그 뒤 `IsOpen=true`. 각 CAS는 5 s 미확정 = `Failed` | 중복 Start·늦은 참가 차단 |
| 방 폐기 | 호스트 이탈 감지 → 클라이언트 전원 `SessionEnded` → `LeaveRoom`. **레벨 커밋 전**은 `OnPlayerLeftRoom(hs)` 즉시, **레벨 커밋 후**는 §6.5 Photon-only 판정을 먼저 적용 | Photon이 MasterClient를 재선출해도 무시 |

### 3.4 시그널링 프로토콜 (Photon `OpRaiseEvent`, reliable, `TargetActors=[상대 1명]`, `CachingOption.DoNotCache`)

- 대상 한정: **host↔client 쌍만**. 클라이언트↔클라이언트 시그널 없음. 수신자는 `photonEvent.Sender`(서버가 기록)가 기대 상대(호스트는 방 멤버, 클라이언트는 `hs`)가 아니면 폐기.
- 이벤트 코드: `101 Offer`, `102 Answer`, `103 Candidate`, `104 CandidatesDone`, `105 Abort`. 페이로드 `byte[]`(LE): `ver u8 | epoch u32 | attempt u16 | seq u16 | token u64 | midLen u8 | mid utf8 | len u16 | utf8 본문`. `token`은 **Offer에만** 호스트가 attempt별 암호학적 난수(`RandomNumberGenerator`)로 채우고 나머지 이벤트는 0, 클라이언트는 받은 token을 그 attempt의 `Hello`에 그대로 반환. `mid`는 Candidate에만(나머지 `midLen=0`). 본문 = SDP(Offer/Answer), candidate 문자열(Candidate), 없음(CandidatesDone), 사유 코드 1 B(Abort). 본문 상한 16 KiB.
- 순서: 클라이언트 `JoinRoom` 성공 → 호스트 `OnPlayerEnteredRoom` → 호스트가 **항상 offerer**(glare 없음) → client answer → 양방향 trickle candidate. 원격 description 적용 전 도착한 candidate는 attempt별 버퍼(최대 32개)에 보관 후 적용.
- 중복 제거: `(attempt, seq)` 수신 집합, `attempt`가 현재보다 작으면 폐기(stale). 새 attempt 수신 시 이전 PeerConnection `ClosePeer` 후 재생성.
- 유실·재시도: Photon reliable이지만 연결 타임아웃 기준으로 처리 — attempt당 ICE 연결 한도 **15 s**, 최대 **3 attempt**(새 PeerConnection), 이후 그 클라이언트는 `LinkStatus.Failed` → 호스트가 해당 클라이언트에 `105 Abort` 후 클라이언트는 방 나가기·오류 표시.
- 매칭 후 Photon 데이터 **allowlist**: 이벤트 코드 101~105와 방 속성 `ph` 변경만. 입력·위치·스냅숏·로비 슬롯 데이터를 Photon으로 보내는 코드 경로 0(수용 조건 AC-N-04, 코드 리뷰 + 트래픽 카운터).

### 3.5 게임 중 Photon 연결 — 유지 추천

| 선택 | CCU | 장점 | 단점 |
|---|---|---|---|
| **유지(추천)** | 1인당 1 CCU가 레벨 내내 | 링크 재수립(새 attempt) 재시그널링, 호스트 이탈 2차 감지, 방 복귀 시 `IsOpen` 복구 | 무료 20 CCU에서 동시 6방 상한. 레벨 중 Photon이 끊겨도 TTL 0이라 rejoin하지 않는다(§6.5) |
| 끊기 | 레벨 중 0 | CCU 절약 | 재시그널링 불가 → 일시 끊김이 곧 세션 종료, 방 복귀 시 재매칭 필요 |

## 4. 공통 DataChannel wire 포맷

- 채널(양쪽 모두 `negotiated=true`로 같은 id 생성 → open 순서 무관):

| id | label | 옵션 | 용도 |
|---|---|---|---|
| 0 | `ctrl` | `ordered=true`, 무제한 재전송(reliable) | Hello/Welcome, 로비, LevelState, 세션 전환, 요청, heartbeat |
| 1 | `state` | `ordered=false`, `maxRetransmits=0` | 입력(client→host), 엔티티 스냅숏(host→client) |

- 두 채널 모두 `open`이 된 뒤에만 Hello를 보낸다. 한쪽만 열린 채 5 s → attempt 실패.
- 공통 헤더 10바이트(little-endian, 고정): `proto u8 | type u8 | epoch u32(sessionEpoch 전체) | gen u16(levelGeneration) | seq u16`.
- **헤더 stamp·`seq` 단일 소유(개정)**: Scoped 송신자는 헤더 `epoch=0`·`seq=0` 자리표시로 쓴다. `P2PLinkHub`가 매 `Send`마다 호출자의 읽기 전용 패킷을 피어별 사전 할당 scratch로 복사한 뒤 현재 `sessionEpoch`를 stamp한다(두 빌드 공통). `seq`의 최종 소유자는 **빌드당 1개**: Native 빌드(`!(UNITY_WEBGL && !UNITY_EDITOR)`)는 Hub가 피어·채널별 카운터로 기록하고 `NativeRtcDriver`는 바이트를 바꾸지 않는다. Browser 빌드는 Hub가 `seq`를 쓰지 않고, JS(`SemariRtc.jslib`)가 `IRtcDriver.Send`로 받은 유효 Semari 패킷을 피어별 사전 할당 scratch로 복사해 `nextCtrlSeq`/`nextStateSeq`로 최종 기록한다. JS heartbeat(`gen=0`, `source=1`, `simTick=0`)는 그 피어의 첫 C# `Hello`(클라이언트)/`Welcome`(호스트) 송신에서 epoch를 캡처한 뒤 시작하며 같은 JS 카운터 스트림을 쓴다 → 두 소유자가 서로의 카운터를 덮지 않는다. `IRtcDriver`·`IGameChannel` 계약 무변경.
- `seq`는 채널·송신자별 u16, 비교는 serial 산술 `IsNewer(a,b) = d != 0 && d < 32768` (`d = (ushort)(a - b)`, wrap 안전). `state`는 더 오래된 seq 폐기(latest-wins), `ctrl`은 순서 보장이므로 중복 감지용.
- `epoch`가 현재 세션과 다르면 폐기. `gen`이 현재 레벨 세대와 다르면 레벨 메시지 폐기(로비·세션 메시지는 `gen=0`). **세대 구분**: 피어는 `committedGen`(현재 플레이 중 레벨)과 `pendingGen`(전환 중)을 따로 가진다. 일반 레벨 데이터는 모두 `gen == committedGen`(진행 중 `pendingGen` 없음)일 때만 수락하되, 실시간 시뮬레이션 데이터(Input·Snapshot)는 `Phase == Playing`에서만 수락하고, 종료 상태 동기화·다시하기·방 복귀·재동기화 제어 데이터(`LevelState`·`RequestRestart`·`RequestReturnToRoom`·`ResyncRequest`)는 `Playing`·`Cleared`·`Aborted` 3개 Phase에서 수락한다(D-04·AC-P1-10 보존). 전환 메시지는 예외 — `LevelLoad`·`ReturnToRoom`(H→C)은 `gen > max(committedGen, pendingGen)`이면 수락해 `pendingGen`으로 삼고 같은 gen 재수신은 **멱등 무시**, `LevelBegin`은 **`gen == pendingGen`일 때만** 수락해 `committedGen = pendingGen`(중복 수신 멱등), `SceneReady`·`SceneLoadFailed`(C→H)는 호스트의 `pendingGen`과 같을 때만 수락(중복 멱등). 세대 번호는 단조 발급(`maxIssued+1`)이라 실패·폐기된 번호를 재사용하지 않는다. **u16 소진(65,535) 전 다음 발급이 wrap되면 세션을 종료하고 방 재매칭을 안내**(새 `ep`로 0부터, wrap 비교 금지).
- 직렬화: 프로젝트 소유 `WireWriter/WireReader`(사전 할당 `byte[]`, `BinaryPrimitives`), Newtonsoft·리플렉션·박싱 금지, `Update`/틱 경로 할당 0.
- 크기 예산: `state` 1메시지 **≤ 1,100 B**(분할 없음, 대략 1 UDP 패킷), `ctrl` **≤ 16 KiB**, 어떤 메시지도 64 KiB 미만. 큰 스냅숏은 **분할하지 않고** 엔티티 수를 레벨 설계에서 제한(레벨당 동적 엔티티 ≤ 24 → 헤더 10 + tick 4 + count 1 + 24×29 = 711 B). 초과 레벨은 우선순위 라운드로빈(엔티티별 독립 레코드라 부분 스냅숏 안전).
- 배압: `state` 전송 전 `bufferedAmount > 32 KiB`면 이번 스냅숏 생략. `ctrl` `bufferedAmount > 256 KiB`가 3 s 지속 → 피어 정체로 보고 해당 링크 `Failed` 처리. `bufferedAmountLowThreshold=64 KiB`.

| type | 채널 | 방향 | 본문 |
|---|---|---|---|
| 1 Hello | ctrl | C→H | `actor i32, token u64, compat u32` |
| 2 Welcome / 3 Reject | ctrl | H→C | Welcome: `slot u8, hostActor i32` / Reject: `reason u8` |
| 10~12 Lobby Select/Ready/Snapshot | ctrl | 양방향 | 기존 `LobbyWireCodec` 바이트 그대로 |
| 20 LevelLoad | ctrl | H→C | `gen u16, levelId u16, retry u16` |
| 21 SceneReady / 22 SceneLoadFailed | ctrl | C→H | `gen, scene u8(0=레벨,1=로비)`. SceneReady는 로컬 씬 로드 + **3 동물 엔티티 등록 완료 후**에만 송신 |
| 23 LevelBegin | ctrl | H→C | `gen, startTick u32` |
| 24 LevelState | ctrl | H→C | `phase u8, door u8, keyHolder i32, exitMask u8, retry u16, abort u8, riderOf[3] u8` (변경 시마다 + 1 s 주기) |
| 25 RequestRestart / 26 RequestReturnToRoom | ctrl | C→H | — |
| 27 ReturnToRoom | ctrl | H→C | `newRevision` |
| 30 Heartbeat | ctrl | 양방향 | `sentMs u32, visible u8, source u8(0=C#,1=JS), simTick u32`(호스트 C# heartbeat의 시뮬 tick, 클라이언트·JS는 0) |
| 31 ResyncRequest | ctrl | C→H | — |
| 40 Input | state | C→H | `inputSeq u32`(클라이언트 로컬 단조 번호, 호스트 tick 아님), 최근 3프레임 × `(moveX i8, moveY i8, yaw u16, held u8, jumpCnt u8, interactCnt u8, dismountCnt u8)` = 8 B/프레임 |
| 41 Snapshot | state | H→C | `hostTick u32, count u8, 엔티티 × (id u16, flags u8, pos 3×f32, rot 4×i16, vel 3×i16)` = **29 B/엔티티**(2+1+12+8+6) |

## 5. (4) 게임 호스트 P2P 모델

### 5.1 토폴로지·역할

- star: 호스트 PeerConnection 2개(클라이언트당 1), 클라이언트 1개. 시그널링(Photon)과 런타임(DataChannel) 분리.
- 호스트 = 방 생성자(Standalone 또는 WebGL). 호스트 로컬 입력은 같은 입력 파이프라인에 지연 0으로 들어간다(공정성 차이는 수용, 문서화).

### 5.2 시뮬레이션·전송 수치 (제안값, 실측 `not_run` — 계획 V-N7에서 조정)

| 항목 | 값 | 근거 |
|---|---|---|
| 호스트 물리 | Unity `FixedUpdate` 50 Hz(`fixedDeltaTime 0.02` 현 기본, 변경 시 E-N6) | 상자·탑승 안정성 |
| 네트워크 틱 | 호스트 tick = fixed step 카운터. 클라이언트는 호스트 tick을 맞추지 않고 `inputSeq`만 보냄, 호스트는 수신 순서가 아닌 `inputSeq` 순으로 다음 fixed step에 적용 | 시계 동기화 불필요 |
| 입력 송신 | client→host 30 Hz, 최근 3입력 중복 포함 | `maxRetransmits=0` 손실 보완 |
| 스냅숏 | host→client 20 Hz, 전 동적 엔티티(예산 내) | |
| 클라이언트 보간 | 렌더 시각 = 최신 스냅숏 − 100 ms, 2개 사이 선형/slerp, 250 ms 이상 공백 시 마지막 값 유지 | |
| 지연 가정 | RTT direct ≤ 150 ms, relay ≤ 250 ms에서 조작 가능 목표 | 미측정 |
| 입력 미수신 | 200 ms 넘으면 해당 동물 입력 0(정지) | 탭 비활성·손실 |

### 5.3 권위·검증

- 클라이언트는 **물리를 돌리지 않는다**: 네트워크 엔티티 `Rigidbody.isKinematic=true`, 충돌 판정·상호작용 판정은 호스트만. 클라이언트 콜라이더는 카메라 충돌용으로만 남기고 레이어로 분리하지 않는다(ProjectSettings 무변경, 카메라는 단순 추종).
- 예측 최소안: 물리 예측 없음. 로컬 즉시 피드백은 애니메이션 트리거·사운드만(상태 비권위). D-06 재결정은 V-N7 측정 후.
- 입력 검증(호스트): `Move` 길이 ≤ 1로 clamp, `inputSeq`가 actor별 마지막 처리값 이하이면 폐기(3프레임 중복은 여기서 1회로 정리), 한 메시지가 +90 넘게 건너뛰면 폐기, 초당 입력 메시지 > 60이면 초과 폐기. 버튼 동작은 **누름 카운터(u8 wrap)의 증가분**으로만 해석하고 프레임당 버튼별 최대 1회 실행 → 3프레임 중복 수신에서는 1회로 정리되고, 손실 구간에 누름이 여러 번 있었어도 최대 1회 실행(누락 가능성은 남음 — 정확히 1회를 보장하지 않음, 연속 4프레임 이상 손실 시 누름 자체가 늦게 반영될 수 있음). `Phase != Playing`이면 무시.
- 역할: 슬롯→동물은 `LobbySnapshot(Stage==InLevel)`을 Hello 단계 `actor↔peer` 바인딩으로 확정(§6.3). 동물 능력은 Core `AnimalCatalog`/`LevelRules`(인게임 계획 §5.3) 재사용.

### 5.4 기능 프로토콜 (누락 금지 목록)

| 기능 | 호스트 처리 | 복제 |
|---|---|---|
| 상자 밀기(G-13) | 접촉 동물 `LevelRules.CanPush` ∧ 밀기 입력일 때만 해당 틱 비-kinematic 이동 | 엔티티 스냅숏 |
| 탑승/하차(G-14) | Interact 에지 → `CanBoard` → 햄스터 kinematic·마운트 추종 / Dismount·고양이 Interact로 해제 + 착지 보정 | `LevelState.riderOf[slot]` + 스냅숏 |
| 열쇠(G-15, A-22) | `CanPickUpKey` → `keyHolder=actor`, 월드 표시 숨김 | `LevelState.keyHolder` |
| 문(G-07) | 보유자 Interact → `CanOpenDoor` → `door=1`, 열쇠 소모(D-02/D-03) | `LevelState.door` |
| 출구·클리어 | 틱마다 NonAlloc 오버랩으로 `exitMask` → `IsCleared` → `phase=Cleared` | `LevelState` |
| 낙하 | 스폰 지점 텔레포트·탑승 해제, 실패 아님 | 스냅숏 `flags.teleport`(보간 끊기) |
| 다시하기 | `RequestRestart` → 게이트(씬 작업 중이면 거절) → 새 예정 gen(`maxIssued+1`) → `LevelLoad(gen,retry+1)` → 전원 로컬 씬 재로드·3 동물 등록 → `SceneReady(gen)` 3명(호스트 포함) → `LevelBegin` → 커밋. 20 s 초과·`SceneLoadFailed` → 이미 일부 피어가 씬을 교체했을 수 있으므로 **전원 공통 실패 복귀 = 방 복귀 절차**(아래)로 이동, RetryCount 불변, 실패 gen 재사용 금지 | ctrl |
| 방 복귀 | 호스트 `ReturnToRoom(gen')` → 각자 로컬 로비 씬 로드 → `SceneReady(gen', 로비)` 장벽(20 s) → 호스트가 그때 `LobbyRoster.ReturnToLobby()`(Revision++)·Photon `ph=0`·`IsOpen=true` 커밋 → `LobbySnapshot(Stage=Lobby)` 송신 → 각 피어 `SessionStateRelay`가 `SessionCoordinator.ReturnToRoom()`. 장벽 미응답 피어는 이탈 처리(로비에서 슬롯 해제) | ctrl |
| 이탈 | 클라이언트 이탈 → `phase=Aborted(PlayerLeft)`, 클리어 불가, 호스트 방 복귀 버튼 / 호스트 이탈 → 전원 오프라인 로비 | ctrl·Photon |

- 상태 전환 핸드셰이크: 씬 로드는 Fusion이 아니라 **각 피어의 `SceneManager.LoadSceneAsync`**(로컬). 호스트 `Playing` 조건 = 현재 예정 `gen`의 `SceneReady` 3명 ∧ 3 동물 생성·바인딩 완료. **모든 피어가 같은 3 동물(LobbySnapshot 슬롯 기준, 엔티티 id 100+slot)과 씬 배치 엔티티를 등록한 뒤에만 SceneReady**를 보내며, 등록 중 엔티티 id 충돌은 `SceneLoadFailed`로 거절(인게임 계획 §3.5·§3.7의 세대 카운터를 Fusion 없이 그대로 계승).

## 6. (5) 수명·DI·정책

### 6.1 소유 구조

| 수명 | 타입(신규 제안) | 소유·책임 |
|---|---|---|
| Root Singleton(DDOL) | `PhotonP2PSessionAdapter : ISessionPort, ILobbyPort, ILevelFlowPort, IDisposable` | Photon `LoadBalancingClient`(Service 루프 1곳), 시그널링, `P2PLinkHub` 단일 소유, 로비 권위(`LobbyRoster` 재사용), 세대·재시도 카운터 |
| Root Singleton | `P2PLinkHub` | 드라이버(`IRtcDriver`) 1개, 피어 테이블, 채널 송수신, heartbeat, `IGameChannel` 구현 |
| Root Singleton(인터페이스) | `IGameChannel`(Adapters 내부) | Scoped 소비자가 **구독만** 하는 송수신 창구. Root는 Scoped 타입을 모른다 |
| Level Scoped | `LevelNetSync`(host/client 모드), `LevelStateBridge : ILevelStatePort`, `LevelSessionUseCase`, `LevelHudViewModel`, View | 생성 시 `IGameChannel` 구독, `Dispose`에서 해제. 씬 파괴 = 레벨 네트워크 객체 파괴 |
| 레벨 객체 | 동물·상자·열쇠·문(MonoBehaviour, DI 없음) | `LevelNetSync`가 엔티티 id 테이블로 관리, 스폰은 `LevelNetSync`가 `Instantiate` |

- 금지: Root → Scoped 참조, 스폰 객체의 `LifetimeScope.Find`·전역 static. 모든 비동기는 소유 수명 `CancellationToken`, `async void` 0.

### 6.2 핸드셰이크·세대

1. 시그널링 → ICE → 두 채널 open → 클라이언트 `Hello(actor, token, compat)`.
2. 호스트 검증: `actor == 이 PeerConnection을 시그널링한 photonEvent.Sender` ∧ `token == offer에 실어 보낸 attempt별 64bit 난수` ∧ `compat` 일치 → `Welcome(slot)`. 불일치 → `Reject` + 링크 종료. (SDP의 DTLS fingerprint가 Photon 서버가 기록한 Sender로부터 왔으므로 peer↔actor 위조 방지.)
3. 클라이언트는 호스트 PeerConnection 1개만 가지며 `hs` actor가 보낸 시그널로만 만든다 → 다른 클라이언트의 호스트 사칭 불가.
4. 세대: `sessionEpoch`(방 생성 난수) ⊃ `levelGeneration`(레벨 로드마다 +1, 예정값→커밋/롤백). 모든 레벨 메시지에 `gen` 포함, 불일치 폐기.
5. 재참가 identity: 레벨 중 재참가 없음(Late join 불가 유지). 로비 단계 재참가는 **새 ActorNumber = 새 플레이어**(슬롯 재사용 없음).

### 6.3 정책표

| 상황 | 정책 | 수용 조건 |
|---|---|---|
| 직접 실패 | ICE `all` 정책이라 host/srflx 우선, TURN 설정 시 자동 relay 후보 사용. relay 미설정·실패 → 3 attempt 후 `Failed` 안내 | AC-N-06 |
| relay 실패·한도 초과 | TURN 인증·할당 실패는 ICE 실패로 동일 처리, 로그에 TURN 오류 구분, **Photon relay로 대체하지 않음** | AC-N-07 |
| 링크 `Disconnected` | 5 s 유지 시 호스트가 **PeerConnection 재생성**(attempt+1, 새 offer·token, Photon 재시그널링), 최대 2회, 총 20 s 실패 → 그 클라이언트 이탈 처리. 재수립 동안 그 동물 입력 0, 재수립 후 `ResyncRequest`와 같은 전체 재동기화 | AC-N-08 |
| stale 콜백 | 드라이버 handle·attempt·epoch 3중 확인 후 폐기, `Dispose` 후 이벤트 무시 | AC-N-09 |
| 브라우저 호스트 탭 비활성 | `visibilitychange`를 `.jslib`가 감지 → `Heartbeat(visible=0)` 즉시 송신, **JS `setInterval` 1 s heartbeat**(Unity 루프 정지와 무관). 클라이언트: "호스트 일시정지" 오버레이, 입력 중지. 60 s 동안 C# heartbeat 없음 → 세션 종료(전원 로비). **C# heartbeat가 와도 `simTick`이 2 s 이상 증가하지 않으면 '호스트 시뮬 정지'로 같은 오버레이**(JS 생존·Unity 정지 구분) | X-AC5, AC-N-10 |
| 브라우저 클라이언트 탭 비활성 | 호스트는 시뮬 계속, 그 동물 입력 0. 60 s C# heartbeat 없음 → 이탈 처리(`Aborted`) | AC-N-10 |
| foreground 복귀 | `ResyncRequest` → 호스트가 `LevelState` 즉시 + 다음 스냅숏 전체, 보간 버퍼 초기화 | AC-N-11 |
| heartbeat | C# 1 s, 3 s 미수신 = "불안정" 표시, 60 s = 이탈. 타이머는 `Time.realtimeSinceStartup` 기준 | |
| 네트워크 중단·재접속 | **Photon 끊김만(개정)**: `PlayerTtl=0`이라 rejoin이 불가하므로 재연결을 시도하지 않는다. 레벨 커밋 전은 이탈, 레벨 커밋 후는 P2P 링크가 정상 멤버 상태면 `SignalingDetached`로 게임 계속(재시그널링 불가 표시) — 상세 §6.5. P2P 끊김: 위 재생성 정책 | AC-N-08, AC-N-19 |
| 호스트 이탈 | Host Migration 없음, 전원 `SessionEnded` → 오프라인 로비 | AC-P1-13 |
| 클라이언트 이탈 | `Aborted(PlayerLeft)` | AC-P1-12 |
| 중복 Start·씬 작업 | Adapter 단일 플래그 + Photon `ph` CAS, 거절 시 `Failed` | AC-N-12 |
| 씬 로드 실패·타임아웃 | 20 s, 예정 세대 폐기(번호 재사용 금지), `Aborted(LoadFailed)` 표시 후 전원 방 복귀 절차 | AC-N-13 |

- 브라우저 제약은 **해결 보장 없음**: Unity WebGL 메인 루프는 숨김 탭에서 멈출 수 있고 `Application.runInBackground`가 이를 보장하지 않는다. Chrome 공식 글(2021)은 WebRTC 사용 중 페이지를 intensive timer throttling에서 제외한다고 하나 기본 throttling(초당 1회)은 남고 최신 동작은 미확인(https://developer.chrome.com/blog/timer-throttling-in-chrome-88). 그래서 JS heartbeat는 "탭 살아 있음" 신호일 뿐 게임 진행을 보장하지 않는다.

### 6.4 활성 경로·롤백

- 활성: `SemariRootLifetimeScope`에서 `PhotonP2PSessionAdapter`만 `As<ISessionPort, ILobbyPort, ILevelFlowPort>()`. `FusionSessionAdapter`·`LobbyWireCodec`·`SemariRunnerCallbacks` 파일은 **삭제·수정하지 않고 미등록 보존**.
- 롤백: 통합(N6)·로비 표시(N5c) 커밋을 revert하면 `FusionSessionAdapter` 등록과 현 로비가 복귀(인게임 P2P 기능은 롤백 시 비활성). `ILobbyPort` 무변경이라 보존 파일 수정 불필요. Fusion 위빙 예외 E1·Physics Addon 의존·E-X1은 **P2P 경로에서 불필요**.
- 재사용: `LobbyRoster`·`LobbyRules`·`LobbySnapshot`·`LobbyWireCodec` 바이트 포맷·`SessionCoordinator`·`SessionStateRelay`, 인게임 계획의 Core(`AnimalCatalog`, `LevelRules`, `LevelRoster`, `LevelSnapshot`, `LevelLoadContext`)와 Presentation(`LevelHudViewModel/View`).

### 6.5 Photon 손실·퇴장 정책 (개정 — §3.3 TTL 0과 §6.3 정합)

- **두 identity 구분**: *Photon actor* = 방 멤버십(시그널링·입장 판정·`IsOpen` 인원). *P2P 게임 actor* = Hello/Welcome에서 `sessionEpoch` 안에 바인딩한 ActorNumber·slot. 게임 actor는 해당 레벨(같은 레벨 안의 다시하기 포함) 동안 Photon actor가 방에서 사라져도 **불변**이다(엔티티 id `100+slot`, 입력 바인딩, `LevelState.keyHolder` 유지). `hs`·`ep`는 변하지 않고 Host Migration은 없다.
- **정상 멤버 상태(P2P 증거)**: 그 피어 링크의 `ctrl`·`state`가 open ∧ `PeerState ∉ {Failed, Closed}` ∧ `HeartbeatMonitor` 판정 ≠ `Lost`. `HostPaused`·`Unstable`은 **정상 멤버 상태**다 — 브라우저 호스트 숨김 60 s 허용(§6.3, AC-N-10)과 같은 수명을 쓰며 오버레이·입력 정지는 그대로 유지한다. Photon 손실을 이유로 이 수명보다 일찍 종료하지 않는다.

| 상황 | 처리 |
|---|---|
| 명시 퇴장(UI 나가기·종료) | 떠나는 쪽이 모든 P2P 링크를 `ClosePeer`한 뒤 `OpLeaveRoom(false)`. 상대는 채널 close를 근거로 즉시 이탈 처리(호스트 퇴장 → 전원 `SessionEnded`, 클라이언트 퇴장 → 로비 슬롯 해제 / 레벨 중 `Aborted(PlayerLeft)`) |
| 레벨 커밋 전(로비·Starting·로드 장벽, `ph` 0·1) Photon 손실 | 이탈과 동일. 호스트 손실(`OnPlayerLeftRoom(hs)` 또는 호스트 로컬 `OnDisconnected`) → 전원 `SessionEnded`. 클라이언트 손실 → 로비 슬롯 해제, 로드 장벽 중이면 `SceneLoadFailed`와 같은 공통 실패 복귀(§5.4) |
| 레벨 커밋 후(`Playing`·`Cleared`·`Aborted`) 피어 X의 Photon 손실(`OnPlayerLeftRoom(X)` 또는 로컬 `OnDisconnected`) | X 링크가 정상 멤버 상태면 **`SignalingDetached(X)`** — 게임 계속, Photon 재연결·rejoin 시도 없음, 재시그널링 불가 표시. 정상 멤버 상태가 아니면 이탈 처리 |
| Detached 링크의 이후 손실 | 채널 close·`Failed`·`Lost`(60 s) → 즉시 이탈 처리. `Disconnected` 5 s → PeerConnection 재생성이 재시그널링을 필요로 하므로 **재생성 없이** 이탈 처리. `JumpTooLarge` 지속(§6.6)도 같음 |
| Detached 중 다시하기 | P2P `ctrl`만 쓰므로 허용(`ph`는 2 유지) |
| Detached 중 방 복귀 — 호스트 Detached | `ph`·`IsOpen` 커밋 불가 → **방 복귀 불가**. 호스트가 모든 링크 close 후 오프라인 로비(= 호스트 이탈 경로, 클라이언트 전원 `SessionEnded`, "방에 돌아갈 수 없음" 일반 문구) |
| Detached 중 방 복귀 — 클라이언트 X Detached | 호스트가 방 복귀 장벽 **전에** X 링크 close·`LobbyRoster` 슬롯 해제. X는 오프라인 로비로 가며, 코드로 다시 참가하면 새 ActorNumber = 새 플레이어(§6.2-5). 해제 후에만 `ph` 2→0·`IsOpen=true` → Photon 인원 = 로비 인원(4인 초과 방지) |
| MasterClient 전환 | 항상 무시 |

- `TTL > 0` 재설계는 채택하지 않는다: 얻는 것은 "호스트 Photon 손실 후 방 복귀 유지" 하나이고, 대가는 `LeaveRoom` 기본값 `becomeInactive=true`가 만드는 로비 유령 슬롯(최대 3인 방에서 신규 참가 차단), 고정 `UserId` 관리, rejoin과 P2P 재시그널링 경합이다. 공식 권장 rejoin TTL(≥ 12 s)도 미측정 네트워크에서 보장이 아니다.

### 6.6 `P2PLinkHub` 송수신·상태 계약 (개정 — 계약 파일 무변경 연동)

- **송신**: §4 "헤더 stamp·`seq` 단일 소유". **수신**: Hub가 `epoch`(현재 세션), `gen`(§4 규칙 — Root 소유 `LevelLoadBarrier` 조회), 방향(H→C 전용 type은 `hs`에게서만, C→H 전용 type은 호스트에서만 수락), 발신 actor(피어 바인딩)를 검증한 뒤에만 `MessageReceived`로 전달한다. Scoped 소비자는 이 검증을 반복·추정하지 않는다.
- **LocalActor loopback**: `Send(LocalActor, …)`는 드라이버를 거치지 않고 Hub의 고정 용량 loopback 링에 복사·적재, Hub poll 시작 시 같은 프레임에 `MessageReceived(LocalActor, …)`로 배달(핸들러 재진입 금지, seq 검사 생략). 호스트 자신의 `SceneReady`·호스트 입력이 같은 파이프라인을 타기 위해 필수.
- **호스트 C# heartbeat `simTick`**: Root는 Scoped를 참조하지 않으므로 Hub가 호스트 outbound `Snapshot(41)`의 `hostTick`을 **Send 진입 시점(배압 생략 판정 전)**에 캐시하고, C# heartbeat `simTick`에 그 값을 쓴다. 클라이언트 Hub는 Scoped 호출 없이 수신 `LevelState(24)` 본문 첫 바이트 `phase`와 `LevelBegin(23)`·`LevelLoad(20)`·`ReturnToRoom(27)`을 직접 관측해 `SetRemoteHostSimulating(hs, phase == LevelPhase.Playing(2))`을 호출한다(`LevelBegin` 수신 = Playing 진입, `LevelLoad`·`ReturnToRoom` 수신 = 시뮬 아님) → `Cleared`·`Aborted`·로드 중 `HostPaused` 오판 방지. 호스트 시뮬이 멈추면 Snapshot이 나가지 않아 `simTick`이 정체 → `HostPaused`(의도).
- **입력 스트림 수명 = (link attempt × committedGen) — 계층 경계(개정 2차)**: Root(Hub)는 Scoped `InputSequencer`·입력 수집기를 호출하지 않는다.
  - Hub → Scoped 신호: `IGameChannel`에 `event Action<int> PeerReady`를 추가한다(E-N7). 호스트 Hub는 attempt마다 `Welcome` 송신 직후 `PeerReady(clientActor)`, 클라이언트 Hub는 `Welcome` 수신·검증 직후 `PeerReady(hs)`를 같은 프레임 poll에서 발행한다. Scoped 구독자가 각자 reset: 호스트 `HostInputBuffer`는 `InputSequencer.Reset(actor)`, 클라이언트 `SemariInputCollector`는 `inputSeq=1`·누름 카운터 0. `LevelBegin` 경계 reset은 Scoped가 수신으로 수행: 호스트 Root Adapter는 `LevelBegin`을 `Broadcast`(원격 클라이언트만)한 뒤 같은 패킷을 `Send(LocalActor, Ctrl, packet)` loopback으로 1회 적재하고, 호스트 `LevelNetSync`·`HostInputBuffer`는 이를 `MessageReceived`로 받아 `InputSequencer.ResetAll`·시뮬 시작을 한다(Scoped는 Root 송신을 직접 관측할 수 없음). 호스트 Root Adapter는 loopback 수신으로 세대를 다시 커밋하지 않는다(커밋은 송신 전 1회). 클라이언트는 `LevelBegin` 수신 시 송신 스트림 재시작. Scoped 구독은 생성 시 등록·`Dispose`/`OnDestroy`에서 해제하며, 레벨 씬 생성 전에 발생한 `PeerReady`는 레벨 시작 시 `LevelBegin` reset이 덮으므로 재생 불필요.
  - 정확성: 새 attempt는 새 PeerConnection이라 이전 패킷은 stale handle로, gen 변경은 gen 검사로 폐기된다 → 양쪽 reset 경계가 같은 사건(Welcome·LevelBegin)에 묶여 정확하다.
  - 큰 점프 감지(Root 단독): 호스트 Hub는 수신 `Input(40)`의 `inputSeq`(헤더 뒤 u32 LE, 본문 오프셋 0)를 actor별 `lastSeenInputSeq`로 추적한다(`PeerReady` 발행 시·`LevelBegin` 송신 관측 시 0으로 reset). `inputSeq > lastSeen + InputSequencer.MaxSequenceJump(90)`인 패킷만 계속 도착하고 범위 내 패킷이 1 s 동안 없으면 Hub가 그 링크를 `Disconnected` 동급으로 보고 PeerConnection 재생성(§6.3, 2회·20 s, 성공 시 `PeerReady`로 reset), Detached면 이탈 처리. 범위 내 패킷은 `lastSeen` 갱신. Scoped `InputSequencer`의 거절 결과를 Root로 올리지 않는다(같은 상수·같은 경계라 판정 일치).
  - `ResyncRequest`는 상태 재동기화 전용이며 입력 reset에 쓰지 않는다. wire 무변경.
- **`LinkStatus` 산출(E-N7)**: Core `LinkStatus` 끝에 `HostPaused = 6`, `Connected = 7`(연결됨·경로 미확인)을 추가한다(기존 0~5 값 불변). 연결 후 `TryGetSelectedPairIsRelay`가 `true`를 반환하면 `isRelay ? Relayed : Direct`, 아직 미관측이면 `Connected`. 호스트 actor에 대해 `HostPaused`면 `HostPaused`를 발행하고 해제 시 직전 경로 상태로 복원. `Unstable`(3 s)·`Failed`는 기존 의미. 미관측 경로를 `Direct`로 표시하지 않는다(무료 relay 사용 증거 요구, AC-N-07·AC-N-20).

### 6.7 레벨 로드와 로비 Stage 순환 해소 (개정)

- 순환: `LevelRoster.Load`는 `Stage == InLevel` 스냅숏만 받고, `Stage == InLevel` 스냅숏은 `LevelBegin` 이후에만 생산되며(§3.2), `SceneReady`는 3 동물 등록 후에만 송신된다.
- 해소(계약 변경 없음): 호스트는 Start CAS 확정 후 로스터를 동결(Select/Ready 거절)하고 최종 `LobbySnapshot`을 `LevelLoad` **직전에** `ctrl`(ordered)로 보낸다. `LevelNetSync`는 `LevelLoad` 수신 시점의 최신 스냅숏에서 3 슬롯을 고정하고, **내부 복사본만** `Stage = InLevel`로 만들어 `LevelRoster.Load`(스폰 배정 전용)에 넘긴다. 이 복사본은 로비·`SessionCoordinator`에 발행하지 않는다. 실제 Stage 전이는 `LevelBegin` 이후만이며, 그 전까지 동물은 kinematic·입력 미적용·물리 정지.

## 7. (3) relay(TURN)

### 7.1 후보 (2026-10-31 공식 문서, 메인 조사 포함)

| 후보 | 무료 한도 | 초과·하드캡 | credential | 판정 |
|---|---|---|---|---|
| **Metered Open Relay Free** | **20 GB/월**, 가입 필요, Free는 `standard.relay.metered.ca` 지역만 | 쿼터 차단(Disable) 기능은 Business/Enterprise 전용 → **Free 하드캡 단정 불가**. "서버가 예고 없이 중단될 수 있고 보증 없음" | REST API로 발급. SecretKey는 backend 전용, credential-scoped key는 프론트 가능하나 탈취 시 무료 쿼터 소진. 생성 credential 전파 최대 2분, 만료 즉시 끊김 → 세션보다 긴 TTL로 미리 생성 | **개발 1순위 후보**(조건부) |
| Cloudflare Realtime TURN | FAQ: 1,000 GB 무료 후 $0.05/GB(페이지 간 서술 차이 있음), STUN 무료 무제한 | 하드캡 근거 없음 → 자동 과금 가능 | API 키로 서버 측 생성, TTL ≤ 48 h | 무료 고정 방침상 **후순위**(선정 금지). STUN만 무료 사용 검토 |
| coturn 자체 호스팅 | 소프트웨어 무료 | 공인 IP 서버·회선 비용 발생(0원 아님) | 공유 비밀 HMAC | 실서비스 승격 후보, 지금 범위 밖 |

출처: https://www.metered.ca/tools/openrelay/ , https://www.metered.ca/docs/turnserver-guides/turnserver-regions/ , https://www.metered.ca/docs/turn-rest-api/ , https://www.metered.ca/docs/turn-rest-api/project/index/ , https://www.metered.ca/docs/turnserver-guides/rotating-turn-credentials/ , https://developers.cloudflare.com/realtime/turn/faq/

### 7.2 정책 (fail-closed)

- **relay는 기본 비활성**. 활성 조건(G-RELAY): 사용자가 ① Metered Free 계정 생성(에이전트 가입 금지) ② 결제수단 미등록·초과 시 과금 불가를 계정 화면으로 확인 ③ 개발 전용 사용 승인. 하나라도 미확인이면 STUN만(직접 연결) — 무료 하드캡이 증명되지 않은 서비스를 자동 활성하지 않는다.
- 개발 1단계 credential 경로(무 backend): 사용자가 대시보드에서 **수동 발급한 TURN username/credential(만료 ≥ 7일 권장)**을 저장소 밖 로컬 파일(`~/.semari/turn-dev.json`) 또는 Editor/개발 빌드 실행 인자로만 주입. **WebGL은 파일·실행 인자를 읽을 수 없다(개정)** → §7.3 경로만 사용. `Assets/**`·`StreamingAssets`·git·로그에 기록 금지, 로그는 URL 호스트만 출력. **WebGL 빌드에 넣는 순간 credential은 공개된다** → 개발 WebGL 빌드는 비공개 배포만.
- 실서비스 승격: 무 backend로는 안전한 단기 credential 불가 → credential broker(backend, SecretKey 보관, 방 참가자에게 단기 credential 발급)는 **별도 승인 범위**. 승인 전 출시 빌드는 relay 비활성.
- ICE 구성: `iceServers = [STUN, (승인 시) TURN udp/tcp/tls]`, `iceTransportPolicy="all"` → 직접 우선·relay 폴백이 ICE 우선순위로 자동. 강제 relay 검증은 개발 플래그 `iceTransportPolicy="relay"`(계획 V-N6, `not_run`).
- 예산 공식(제안 추정): relay leg 1개(호스트↔클라이언트 1쌍이 TURN 경유) 초당 바이트 ≈ `20×(S+O) + 30×(I+O) + 1×(H+O) + ctrl`, `S`=스냅숏 711 B(최대), `I`=입력 10+4+3×8=38 B, `H`=heartbeat ~24 B, `O`=메시지당 오버헤드 가정 80 B(IP/UDP/DTLS/SCTP, TURN ChannelData 포함 — 미측정) → ≈ 15.8 + 3.5 + 0.1 KB/s ≈ **19.5 KB/s ≈ 70 MB/시간/leg**. 클라이언트만 relay면 leg 1개, **호스트가 relay면 클라이언트 2명 leg 모두 relay**(×2). 공급자가 송수신을 합산 과금한다고 보수 가정하면 20 GB ≈ relay leg-시간 약 285(호스트 relay 방은 그 절반). 클라이언트 측 바이트 카운터는 **진단용이며 전역 과금 하드캡 증명이 아니다**.

### 7.3 WebGL 개발 설정 주입 경계 (개정 — Photon AppId·TURN 공통)

- 사실: WebGL 플레이어는 `~/.semari/*.json`·실행 인자를 읽을 수 없다. Editor·Standalone만 저장소 밖 파일(`~/.semari/photon-dev.json`, `~/.semari/turn-dev.json`)을 읽는다.
- 경로: 저장소 밖 사용자 소유 로컬 개발 서버(예 `~/.semari/serve-webgl`, 저장소·`AgentScripts/`에 두지 않음)가 WebGL 빌드를 서빙할 때 **응답 시점에만** `index.html`에 `<script>window.SemariDevConfig = {...}</script>`를 주입한다(빌드 산출물·`StreamingAssets`·`Assets/**`에 기록하지 않음). 별도 신규 `Assets/_Game/Semari/Plugins/WebGL/SemariDevConfig.jslib`(N4 소유, `SemariRtc.jslib`와 분리)가 `SemariDevConfig_Read(bufPtr, cap) → len`으로 `window.SemariDevConfig`를 UTF-8 JSON으로 복사하고, `PhotonRoomConfig`·`TurnDevCredentialSource`가 `#if UNITY_WEBGL && !UNITY_EDITOR`에서만 호출한다.
- 금지: querystring·URL hash·`localStorage`·쿠키·로그로 전달하지 않는다. 로그는 "AppId 있음/없음"·TURN 호스트명만. 사용자 화면에는 개발 정보(AppId·경로·서버명)를 표시하지 않고 기존 VM 일반 실패 문구만 쓴다.
- 미설정: `SessionResult.Failed` + `[PhotonRoomConfig]` 한글 개발 로그. 성공 위장·기본 AppId 대체(Fusion AppId 포함) 금지.
- 한계: 브라우저에 전달된 값은 그 페이지 사용자에게 공개된다 → 개발 WebGL 빌드는 비공개 서빙만. 출시용 설정 경로는 G-LAUNCH 범위.

## 8. 위험·미측정·게이트 (요약 — 상세는 계획 §9·§10)

| 구분 | 항목 |
|---|---|
| 런타임 증거 없음 | 3인 혼합·전원 WebGL 접속, NAT 성공률, 지연, 탭 비활성 동작, relay 폴백 — 전부 `not_run` |
| 계정 미확인 | Photon 실제 플랜, Realtime AppId(사용자 확정: 연결 단계에서 설정), Metered 계정·과금 상태, Photon License Terms 조항 상세(`unknown`) |
| 도입 승인 대기 | libdatachannel 네이티브 바이너리·라이선스 고지(E-N1), Photon Realtime AppId·코드 설정(E-N2·G-ACC), asmdef 참조 변경(E-N3), jslib·link.xml(E-N4, `SemariDevConfig.jslib` 포함), `LinkStatus`·`IRtcDriver`·`IGameChannel.PeerReady` 계약 추가(E-N7), EditorBuildSettings(E-N5), Player 설정(E-N6), relay 활성(G-RELAY), 출시 플랜(G-LAUNCH) |
| 기술 위험 | 레벨 중 호스트 Photon 손실 시 방 복귀 불가(§6.5, 설계상 수용), 네이티브 콜백 스레드·IL2CPP AOT, macOS 서명·notarization, Photon WebSocket 리플렉션 stripping, 브라우저 숨김 탭 정지, 호스트 업로드 대역폭(WebGL 호스트) |
