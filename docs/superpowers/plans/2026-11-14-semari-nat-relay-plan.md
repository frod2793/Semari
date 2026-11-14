# Semari NAT 통과·TURN relay 조사 및 구현 계획

> 계획 전용, 2026-11-14 공식 문서 조회 기준. 구현·계정 작업·배포 승인이 아니다.
> 후속 구현자는 `.agents/AGENTS.md`를 직접 읽고 승인된 Task만 수행한다. writing-plans의 체크리스트를 사용하되 현재 작업에서는 구현·커밋·추가 worker를 실행하지 않는다.

**Goal:** 서로 다른 PC·서로 다른 네트워크에서 WebGL 우선, macOS/Windows Standalone을 함께 지원하면서 로컬 처리 우선, 불가능할 때 Cloudflare TURN으로 연결 범위를 확장한다.

**Architecture:** Photon Realtime은 매칭·시그널링, WebRTC DataChannel은 호스트 권위 게임 전송을 유지한다. 직접 ICE를 먼저 사용하고, 외부 도달성이 확인된 로컬 coturn을 다음 경로로 검토하며, 그 조건을 충족하지 못하면 승인된 Cloudflare TURN credential broker를 사용한다. Photon/Fusion relay로 대체하지 않는다.

**Tech Stack:** 기존 C# RTC 어댑터·WebGL RTCPeerConnection·libdatachannel v0.24.6, 선택적 coturn, 최종 폴백 Cloudflare Realtime TURN + Worker.

**Spec:** `docs/architecture/semari-p2p-design.md` §7·G-RELAY 및 이번 Task의 우선순위. 기존 문서의 Metered 우선/Cloudflare 선정 금지 문구는 이번 사용자 지시의 로컬→Cloudflare 순서와 충돌한다. 이번 문서는 새 제안이며 기존 문서를 수정하거나 G-RELAY를 승인한 것으로 해석하지 않는다.

## 1. 범위·현재 확인 결과

| 항목 | 디스크에서 확인한 사실 / 의미 |
|---|---|
| 실행 루트 | `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot` |
| 하네스 | 루트 `AGENTS.md`·`.agents/AGENTS.md` 직접 읽음. 실제 conf는 `confirmation_status=pending`; 감지된 프로필을 새 아키텍처 승인으로 사용하지 않음 |
| 현재 TURN | `Assets/_Game/Scripts/Composition/SemariRootLifetimeScope.cs:49`에서 `TurnDevCredentialSource.Load(false)`를 주입하므로 STUN only |
| 실제 credential 파일 위치 | `Assets/_Game/Scripts/Adapters/P2P/Link/TurnDevCredentialSource.cs`이다. 요청의 `Rtc/` 아래가 아님 |
| 기본 서버·승인 | `TurnDevCredentialSource`의 `StunOnly()`는 Google STUN 1개. `ParseApproved`는 승인 bool + `freeUsageConfirmed` + 단일 TURN URL/username/credential 모두 요구. 단순히 `Load(true)`로 바꾸면 보안·과금 승인 문제를 해결하지 못함 |
| 재사용할 DTO | `Rtc/RtcPeerConfig.cs`의 `IceServers[]`, `ForceRelay`, `Rtc/RtcIceServer.cs`의 URL/username/credential. 새 공급자 전용 DTO를 Core에 추가하지 않음 |
| 브라우저 | `Browser/BrowserRtcDriver.BuildConfigJson`이 URL별 ICE JSON 생성. `Assets/_Game/Plugins/WebGL/SemariRtc.jslib:676`은 all/relay를 이미 지원; getStats selected pair 판정도 존재 |
| Native | `Native/NativeRtcDriver.CreatePeer` → `LibDataChannelApi.CreatePeerConfiguration`; ForceRelay 전달 있음, `EnableIceTcp=false`. Windows SDK 빌더는 v0.24.6, `USE_NICE=OFF`(libjuice). v0.24.6 공식 문서는 TURN TCP/TLS를 libnice 전용으로 명시하므로 현재 Windows 빌더의 제한망 TLS 경로는 지원된다고 볼 수 없음. 현 macOS 바이너리 backend·TURN/TLS 지원은 미확인 |
| 연결 수명 | `Link/P2PLinkHub.cs`는 trickle candidate·gather done 전달, 연결 attempt 15초 및 최대 3회/초기 총 45초 경계를 가지고 있음. 무작정 수집 완료까지 기다리는 방식으로 교체하지 않음 |
| 기존 검사 | `Tests/EditMode/P2P/{PhotonRoomConfigTests,BrowserRtcContractTests,NativeRtcContractTests,P2PLinkHubTests}.cs`, `AgentScripts/VerifySemariRtcBridge.cjs` 재사용 가능 |
| 그래프 | 기존 `graphify-out/graph.json`을 읽기 전용 조회했으나 RTC 대상 4개 명칭 일치 노드 0건. 그래프를 재생성하지 않고 현 소스로 확인 |

현재 실제 다른 네트워크 성공률은 **unknown**이다. 같은 PC·같은 LAN·Photon 방 입장 성공은 인터넷 ICE 연결 증거가 아니다. 소스의 연결 가능성 평가를 실측 성공률로 바꾸지 않는다.

## 2. STUN only 성공 범위

아래는 RFC 4787의 mapping/filtering 구분과 RFC 8445 ICE에 근거한 조건부 평가다. 흔히 쓰는 cone/symmetric 명칭만으로 성공을 단정하지 않는다. [S1][S2]

| 양측 조건 | 직접 연결 전망 | 실패·주의 조건 |
|---|---|---|
| 공인 IPv4 또는 endpoint-independent mapping(EIM) ↔ EIM | UDP hole punching 성공 가능성이 높음 | UDP 차단·필터·보안 제품·짧은 매핑 수명은 여전히 실패 원인 |
| 주소/포트 제한 filtering ↔ EIM | 양쪽 connectivity check가 허용 구멍을 만들면 가능 | mapping도 상대 주소에 따라 바뀌면 STUN의 srflx만으로 부족 |
| 대칭 NAT(endpoint-dependent mapping) ↔ 공인/개방적 상대 | peer-reflexive 후보로 가능한 조합도 있음 | 대칭 NAT 한쪽이라는 이유만으로 항상 실패라고 단정 금지 |
| 대칭 NAT ↔ 대칭 NAT / 매우 제한적인 상대 | 일반 STUN만으로 안정성 보장 불가, TURN 필요 가능성 큼 | STUN 서버에 보인 포트와 실제 상대에게 향한 포트가 달라짐 |
| CGNAT·이중 NAT·모바일 핫스팟 | NAT 동작에 따라 가능하나 보장 불가 | CGNAT 자체가 항상 대칭 NAT인 것은 아님. 통신사 NAT와 추가 tether NAT·UDP 제한은 실패 위험을 높임 |
| 회사·학교망, UDP 금지 | UDP 기반 직접 ICE 실패 가능성이 큼 | TURN/TLS 443이 도움이 되지만 HTTP 전용 proxy·TLS 검사·목적지 차단이면 이것도 실패 가능 |
| 양쪽 global IPv6 | NAT를 피하는 직접 후보 가능 | 양쪽 IPv6 라우팅·후보 노출·방화벽 허용 필요. 한쪽 IPv4 only면 단순 IPv6 우선으로 해결 안 됨 |

IPv6는 IPv4를 제거하거나 앱에서 무조건 강제하지 않고 ICE 후보로 함께 허용한다. 브라우저의 개인정보 정책·mDNS host 후보, VPN 인터페이스 선택도 관측 대상이다. RFC 8835의 IPv6 지침을 따르되 각 플랫폼 후보/selected pair로 확인한다. [S3]

## 3. 로컬 처리 후보 비교

| 후보 | 실제 해결 범위 | 계정·사용자 부담 | 보안·권장 여부 |
|---|---|---|---|
| A. 호스트 PC/사용자 Mac에 coturn | TURN 서버가 양측에서 인터넷 도달 가능하면 상대의 대칭 NAT·CGNAT도 중계 가능 | 서비스 실행, 호스트 방화벽, 공인 IPv4+라우터 포워딩 또는 공인 IPv6 필요; 항상 켜진 PC/회선 업로드 필요 | 인증·대역폭 제한·패치·TLS 인증서·private peer 목적지 차단 필요. **도달성 조건이 이미 충족될 때 로컬 1순위** |
| B. UPnP IGD/NAT-PMP/PCP 자동 매핑 | 지원 라우터의 인접 NAT에 포트 열기 자동화 | 지원/활성 라우터와 native helper 필요. CGN·이중 NAT의 상위 라우터까지 자동 관통한다는 보장 없음 | 임의 인터넷 공개 위험, lease 회수 필요. **첫 구현에서는 제외**, 수동 매핑보다 자동화 이득이 확인되면 별도 승인 |
| C. relay 없이 ICE 보강 | STUN 장애·DNS 실패·늦은 후보·IPv6 가능한 환경의 실패를 줄임 | 계정·라우터 설정 없음; 클라이언트 변경만 | 최소 변경으로 먼저 수행. 대칭 NAT·UDP 차단의 보편 해법은 아님 |
| D. LAN/VPN·메시 네트워크 | VPN 인터페이스에서 상호 도달하면 직접 통신 가능 | 모든 참가자가 앱/프로필 설치·권한/계정 설정; 일부 VPN은 중앙 relay 사용 | WebGL도 OS VPN은 이용 가능하나 일반 배포 부담 큼. 서버리스 보장 불가, 진단용 |
| E. 서버리스 시그널링/포트 예측/무료 공개 relay | 시그널링 변경은 전송 경로를 만들지 못함; 포트 예측은 NAT별 비결정적 | 공개 relay는 운영자/한도 의존, 예측 방식은 브라우저 소켓 제어 불가 | Photon은 그대로 유지. 무인증 공개 relay, Photon 게임 데이터 우회, 임의 터널 도입은 제외 |

### A. coturn 외부 도달성의 정확한 조건

1. NAT 뒤 서버라면 listener(통상 UDP/TCP 3478, TLS 5349 또는 선택적 443)뿐 아니라 **UDP relay allocation 포트 범위**도 외부에서 내부의 같은 포트로 연결되어야 한다. coturn `external-ip=공인IP/내부IP`, `min-port/max-port`를 실제 매핑과 일치시킨다. listener 3478 하나만 포워딩한 것은 충분하지 않다. [S4]
2. 사용자 Mac이 CGNAT 뒤에 있고 상위 공인 IPv4 매핑을 제어할 수 없으면 일반 공유기 UPnP/포워딩만으로 공인 TURN을 만들 수 없다. 공인 IPv6만 열려도 IPv4-only 참가자의 TURN 접근성까지 해결하지 못한다. 자동 매핑 프로토콜은 지원 NAT에 요청하는 방식이며 외부 도달성 검증을 대체하지 않는다. [S5]
3. **브라우저에서 게임 호스트가 되는 것과 TURN daemon을 호스팅하는 것은 다르다.** WebGL은 RTCPeerConnection으로 게임 호스트가 될 수 있지만 표준 웹 API에는 임의 UDP/TCP listener·UPnP용 UDP multicast 권한이 없다. 별도 native daemon/helper가 필요하다. HTTPS Unity Play 페이지에서 localhost broker 호출은 mixed-content·CORS·브라우저 local-network 권한 문제까지 생기므로 기본 배포안에서 제외한다. [S6]
4. 개발 한정 coturn은 저장소 밖 비밀값과 인증된 TURN REST credential을 사용한다. 공개 서비스는 단기 발급 경로·인증·요청/할당/대역폭 제한·loopback/사설망 목적지 제한·관리 포트 비공개가 필요하다. 게임의 DTLS 암호화는 유지되지만 relay 운영자는 접속 IP·트래픽량을 관측한다. [S4][S7]

### C. relay 없이 먼저 할 최소 보강

| 방법 | 제안 | 한계/검증 |
|---|---|---|
| 다중 STUN | 기존 Google + `stun:stun.cloudflare.com:3478` 2개를 기본 후보로 검토 | 공급자 장애 내성 향상, NAT mapping 문제 해결 아님. 서버 개수와 대기 시간을 무제한 증가시키지 않음 |
| IPv6 | 필터로 IPv6를 버리지 않는지 확인하고 양쪽 global IPv6 selected pair 검증 | browser에 표준 `preferIPv6` 스위치가 있다고 가정하지 않음; Native backend 실제 IPv6 지원 확인 |
| ICE-TCP | 첫 변경은 기존 false 유지, 별도 실험에서 양측 후보 지원 확인 후 채택 여부 판단 | direct ICE-TCP와 **클라이언트→TURN TCP/TLS**는 다름. 브라우저 구현 및 libdatachannel backend별 지원 차이가 있어 TCP flag 하나로 회사망 해결 불가. [S8][S9] |
| 후보 수집 시간 | trickle ICE 유지, candidate 지연·attempt timeout 경합을 계측한 후에만 15초 조정 | `iceCandidatePoolSize`는 사전 수집/지연 개선용이고 NAT 해법 아님. 인증 만료된 TURN 후보 사전 수집 금지. [S6] |

## 4. Cloudflare 폴백: 공식 확인 사실과 승인 경계

| 항목 | 2026-11-14 조회 결과 |
|---|---|
| 무료·요금 | 월 첫 **1,000 GB 무료**, SFU와 TURN이 **공유**. 이후 **$0.05/GB egress**. Workers 등은 별도 과금. TURN 페이지의 SFU 연동 무료 설명은 Semari의 P2P-only TURN 전체 무료를 뜻하지 않음. [S10] |
| 과금 기준 | edge→TURN client 송신 및 인증 후 TURN overhead 포함. 서버↔peer 구간과 client→서버 ingress를 동일하게 합산하는 추정식은 실제 청구 근거가 아님. [S11] |
| 하드캡 | 공식 확인 페이지에서 무과금 hard cap을 확인하지 못함. **1 TB 무료 ≠ 초과 자동 차단**. 계정의 결제 요건·실제 hard cap은 unknown; 조회·가입·결제수단 등록을 이번에 하지 않음 |
| 자격증명 | server-side TURN Key ID/API token으로 `POST https://rtc.live.cloudflare.com/v1/turn/keys/{TURN_KEY_ID}/credentials/generate-ice-servers`, body `{ "ttl": 7200 }` 제안. 사용자별 단기 credential과 `iceServers`를 반환받음. API secret은 클라이언트에 공유 금지. [S12] |
| 수명 | 최대 48시간. 만료 시 잠시 후 연결이 끊기므로 제안 TTL 2시간 안에 끝나는 개발 세션으로 제한; 장시간 승격 시 갱신·ICE restart 설계/검증 필요. [S11][S12] |
| 전송 | UDP 3478/443, TCP 3478/80, TLS TCP 5349/443. 우선 UDP, UDP 차단 실험은 TLS 443. TCP/TLS는 client→TURN 구간이며 TCP relay allocation(RFC6062) 지원을 뜻하지 않음. [S13][S11] |
| IPv6 | client→TURN은 IPv4/IPv6 지원, 할당 relay 주소는 IPv4 only. IPv6-only/NAT64 망까지 무조건 보장하지 않음. [S11] |

무료만 허용하는 기존 G-RELAY를 유지할 경우 **계정에서 초과 과금 불가가 증명되기 전까지 Cloudflare relay도 비활성**이다. 사용자가 유료 위험을 명시 승인하는 경우에만 기존 무료 고정 정책을 개정하고 활성화한다. 발급 중지·TTL·rate limit·사용량 경보는 손실 완화 수단이며 이미 발급된 credential의 트래픽에 대한 금액 hard cap은 아니다. Metered는 이번 우선순위에서 선정하지 않는다.

### 단기 credential broker 최소 설계

```text
정적 WebGL / Standalone
  → HTTPS Worker /turn-credentials (참가 권한 또는 개발 초대권 검증)
  → Worker secret의 TURN API token으로 Cloudflare 발급 API 호출
  ← { iceServers, expiresAt } (Cache-Control: no-store)
  → 허용된 URL 각각을 기존 RtcIceServer[]로 펼침
  → CreatePeer(all), 검증 시에만 ForceRelay=true
게임 데이터: 두 PC 간 직접 또는 TURN; Worker를 게임 데이터 relay로 쓰지 않음
```

1. Worker secret binding에 장기 API token을 저장하고 Key ID·엔드포인트만 비밀 아닌 설정으로 둔다. workers.dev HTTPS를 사용해 별도 도메인 구매를 피한다. Workers Free는 현재 100,000 요청/일·호출당 CPU 10ms이며 TURN 무료 한도와 별개다. 저장·rate-limit 서비스 추가 시 그 요금도 별도 확인한다. [S14][S15]
2. **CORS만으로 인증하지 않는다.** 개발 최소안은 운영자가 허용한 소수 참가자에게 서버가 검증 가능한 만료형 초대권을 배포한다. 초대권은 런타임 메모리로만 전달하고 배포 JS·URL·로그·영구 저장소에 넣지 않는다. Origin allowlist(Unity Play의 실제 실행 iframe origin 포함) + native 요청용 bearer + IP/초대권별 발급 제한을 사용한다. 임의 roomCode/actorId/Photon AppId를 권한 증명으로 믿지 않는다. 실서비스는 서버가 검증한 세션 티켓이 마련될 때까지 공개 발급 금지.
3. Worker는 TTL을 서버에서 고정(7200초 제안), 사용자 지정 TURN 목적지·TTL 거부, 최대 응답 크기 16 KiB, HTTPS timeout 5초·재시도 최대 1회, 월 운영 중지 스위치를 적용한다. 클라이언트에는 URL allowlist·만료 여유 ≥60초·빈 credential 거부·메모리 캐시만 적용한다. 429/5xx/만료/정책 미승인은 STUN-only 또는 기존 연결 실패로 종료하고 임베디드 secret으로 우회하지 않는다.
4. 발급을 앱 시작이나 구성 root에서 blocking 호출하지 않는다. 로비의 peer 생성 전 비동기 준비 단계에서 받고, 방 이탈/수명 종료 시 취소한다. 갱신은 활성 세션의 peer 설정과 결합되므로 `Load(false)`를 단순 대체하지 않는다. 직접 attempt를 먼저 하고 실패 시 새 credential/peer로 relay를 추가한다(기존 총 연결 시간 예산과 대조). 최초부터 TURN을 포함한 all 정책은 직접 후보 우선이나 절대적인 시간 순서를 보장하지 않아 선택적 후속 실험으로 둔다.
5. 장기 API key를 숨겨도 단기 username/credential은 참가자 브라우저 메모리에서 볼 수 있다. 악용 가능성을 TTL·인증·발급 제한으로 줄이며 완전 비밀이라고 보고하지 않는다. 권한 없는 공개 broker로 배포하지 않는다.

## 5. 권장안 1개와 선택 근거

**단계적 직접 연결 우선 → 외부 도달성이 이미 확보되는 로컬 coturn → 그렇지 않으면 승인된 Cloudflare TURN broker**를 권장한다.

로컬-only 개선은 계정/라우터 조작 없이 먼저 수행한다. coturn은 고정된 한 대의 Mac/PC가 공인 도달성·상시 실행을 제공할 때만 적용하고, 일반 플레이어 모두에게 coturn 설치/포워딩을 요구하지 않는다. 로컬 도달성을 확보할 수 없는 CGNAT/회사망이라면 이를 클라이언트 코드로 해결하려고 반복하지 않고 Cloudflare 폴백으로 승격한다. 지금은 주소·계정·비용 증거가 없으므로 어느 relay도 활성화하지 않는다.

불필요한 UPnP helper, VPN 강제 설치, 전송 스택 교체, Core 계약 확장, 새 공급자 추상화는 첫 구현 범위에서 제외한다. 로컬 서비스 실패 때 임의 공개 TURN을 사용하지 않는다.

## 6. 후속 구현 Task (아래는 모두 미실행)

각 Task는 별도 승인 후 구현자가 수행한다. 현재 정확한 수정 allowlist는 이 계획 문서 1개뿐이며 아래 파일은 **미래 후보**이다. 새 Unity 파일의 `.meta`도 해당 Task 승인 allowlist에 명시해야 한다. 예상 시간은 계정/빌드 대기를 제외한 구현자 작업 시간이다.

### Task 1 — 직접 경로 보강·회귀 기준 (2–4시간)

**Files:** 수정 `Assets/_Game/Scripts/Adapters/P2P/Link/TurnDevCredentialSource.cs`; 테스트 `Assets/_Game/Tests/EditMode/P2P/PhotonRoomConfigTests.cs`.

**Interface:** 기존 `Load/ParseApproved`·`RtcPeerConfig` 계약 유지. 기본 ICE 서버 2개, relay 비승인 시 TURN 0개·ForceRelay=false.

- [ ] 승인 false/누락/손상 설정이 모두 STUN-only인지 기존 테스트에 2개 STUN 기대값을 추가한다.
- [ ] `StunOnly`와 승인 분기에서 동일 기본 STUN 목록을 사용하도록 최소 수정한다. Core·씬·UI 변경 없음.
- [ ] 기존 해당 테스트와 같은 루트 컴파일을 승인 범위에서 실행한다. 양쪽 IPv6·일반 NAT는 Task 5에서 실측하고 timeout은 측정 없이 변경하지 않는다.

### Task 2 — 조건부 로컬 coturn 운영 경로 (3–6시간, 도달성 미충족이면 생략)

**Files:** 신규 후보 `AgentScripts/semari-turn-local.conf.example`, 수정 `docs/architecture/semari-p2p-design.md`; 테스트 대상은 Task 1의 credential gate 및 Task 5 forced relay.

**Interface:** 기존 `TurnDevCredentialSource.ParseApproved(true,json)`의 개발 설정 계약을 사용하며 비밀값은 예제/저장소에 포함하지 않는다.

- [ ] 공인 도달성·라우팅·listener와 relay UDP 범위·인증·대역폭/할당 제한·TLS 운영값을 예제로 문서화한다. 설치·라우터 변경은 별도 현재 권한이 있을 때만 수행한다.
- [ ] 외부 PC에서 할당 및 selected relay pair를 확인한다. Mac 내부 localhost 성공만 있으면 실패로 기록한다.
- [ ] WebGL 수동 주입은 기존 비공개 개발 설정 경로만 제한 사용한다. 공개 WebGL용 장기 비밀번호 포함 배포는 금지하고 Task 3의 발급 방식이 마련된 뒤 승격한다.

### Task 3 — Cloudflare credential broker (4–8시간, 비용 정책 승인 후)

**Files:** 신규 후보 `Tools/semari-turn-worker/{src/index.ts,src/index.test.ts,wrangler.jsonc,package.json}`; 문서 `docs/architecture/semari-p2p-design.md` §7/G-RELAY 개정. 기존 서버 도구가 발견되면 그 배치를 우선 재사용하고 승인 파일 목록을 먼저 고정한다.

**Interface:** `POST /turn-credentials`, Authorization bearer, 응답 `{iceServers:[{urls:string[],username?:string,credential?:string}],expiresAt:number}`(Unix 초), no-store; 거부 401/403, 발급 제한 429, 공급자 실패 503. 서버 시계로 만료 판정.

- [ ] 실제 네트워크 호출 없는 테스트로 유효/만료/변조 초대권·무권한·과다발급·상위 API 실패·임의 TTL·응답 secret 유출 부재를 고정한다.
- [ ] 공식 발급 API와 Worker secret만 사용한다. 초대권 검증은 검증된 플랫폼 암호 API를 재사용하며 자체 암호 구현 금지.
- [ ] 해당 테스트 runner와 TypeScript 검사 실행 후 별도 배포 권한으로만 배포한다. 계정 생성·결제·인증은 현재 Task에서 실행하지 않는다.

### Task 4 — WebGL/Native 비동기 구성 연결 (6–12시간)

**Files:** 수정 `Assets/_Game/Scripts/Adapters/P2P/Link/P2PLinkHub.cs`, `Assets/_Game/Scripts/Adapters/Network/Photon/PhotonP2PSessionAdapter.cs`, `Assets/_Game/Scripts/Composition/SemariRootLifetimeScope.cs`; 신규 후보 `Assets/_Game/Scripts/Adapters/P2P/Link/TurnCredentialClient.cs`; 테스트 신규 `Assets/_Game/Tests/EditMode/P2P/TurnCredentialClientTests.cs`, 기존 `P2PLinkHubTests.cs`·`BrowserRtcContractTests.cs`·`NativeRtcContractTests.cs`.

**Interface:** 어댑터 내부 `PrepareAsync(CancellationToken)`이 유효한 `RtcPeerConfig`를 준비하고 peer 생성 전 전달한다. 주입된 HTTP/clock 대체 경계는 기존 비동기 패턴을 확인한 뒤 가장 작은 테스트 seam으로 정한다. Core에 HTTP/RTC DTO를 노출하지 않는다.

- [ ] 다중 URL 펼치기·공급자 allowlist·만료/손상/16KiB 초과·timeout·방 이탈 취소·이전 attempt 응답 무시 테스트를 먼저 고정한다.
- [ ] 직접 attempt 실패 후에만 broker를 호출하고 승인된 relay 설정으로 새 peer를 만든다. 기존 3회/45초와 broker 지연을 포함하는 유한 상태·재시도 예산을 명시한다(제안: 첫 direct 15초, broker 최대 10초, relay attempts가 총 45초를 넘으면 종료). readonly `m_rtcConfig`의 per-attempt 공급 지점을 최소 변경하며 무한 재연결 금지.
- [ ] 기존 `ForceRelay`, serializer, selected-pair 판정을 재사용한다. `SemariRtc.jslib`·`BrowserRtcDriver.cs`·`NativeRtcDriver.cs`·`LibDataChannelApi.cs`는 현재 지원으로 충분하면 변경하지 않는다. 실제 결함이 관측될 때만 해당 파일을 추가 승인한다.
- [ ] Native v0.24.6 공식 문서는 TURN TCP/TLS가 libnice 전용이라고 명시한다. 현재 Windows 빌더는 USE_NICE=OFF이므로 TLS 지원을 기본 완료 조건으로 간주하지 않고 실제 배포 바이너리 backend와 UDP/TCP/TLS URL 지원을 플랫폼별 실측한다. UDP-only backend이면 회사망 TLS 지원 완료로 보고하지 않고 libnice/대체 backend 빌드·라이선스·바이너리 교체를 별도 Task로 재승인한다.
- [ ] 기존 JS bridge 검사 `node AgentScripts/VerifySemariRtcBridge.cjs`, 관련 EditMode 그룹, 같은 프로젝트 Unity CLI 컴파일을 **그때 승인된 범위에서만** 실행한다. `unity list --project-path <physical root>`로 현 명령 schema 확인 후 연결된 Editor 테스트 명령을 선택한다.

### Task 5 — 서로 다른 네트워크 인수 검증 (환경 준비 후 3–6시간)

**Files:** 코드 변경 없음, 승인된 evidence 경로에 플랫폼·시간·입력 revision·selected pair·RTT·결과를 저장. 테스트용 peer/계정/라우터 설정을 자동 변경하지 않는다.

- [ ] 두 실제 PC A/B를 서로 다른 인터넷 회선에 둔다. A=가정 유선/Wi-Fi, B=휴대전화 모바일 데이터 핫스팟(집 Wi-Fi 백홀 해제)으로 검증하며 호스트 역할을 교대한다. 같은 공유기 guest Wi-Fi만으로 다른 NAT라고 판정하지 않는다.
- [ ] 기본 direct, 로컬 coturn 조건부, Cloudflare forced relay를 구분한다. WebGL↔WebGL, WebGL↔macOS, WebGL↔Windows, macOS↔Windows를 최소 조합으로 검사하고 호스트+클라이언트 2명의 3인 연결도 확인한다.
- [ ] 강제 relay는 양측 `ForceRelay=true`로 실행하고 selected pair의 local/remote 중 relay가 실제 선택됨을 양측에서 확인한다. ctrl·state 채널 송수신과 5분 게임 지속·호스트 권위·방 이탈을 확인한다. relay 후보 생성/Photon 입장/Connected 이벤트만으로 통과시키지 않는다.
- [ ] 시험 환경에서 UDP 차단 후 Cloudflare `turns:...:443?transport=tcp`만 허용하여 TLS fallback을 별도로 증명한다. VPN은 다른 egress 재현에 보조 사용하되 대칭 NAT 재현 증거로 삼지 않는다. 대칭 NAT는 통제된 NAT fixture 또는 실제 관측된 mapping/filtering을 기록한 환경에서 별도 시험한다.
- [ ] 비승인·잘못된 credential·만료(시험 TTL)·broker 429/5xx·TURN 도달 불가·사용 중 네트워크 변경은 Failed/재접속 경계와 secret 비노출을 확인한다. RTT direct ≤150ms/relay ≤250ms는 기존 설계의 목표로 측정하고 미달이면 수치와 환경을 남긴다. Cloudflare 대시보드 실제 egress와 비교할 때만 비용 추정을 갱신한다.

## 7. 위험과 사용자 결정 항목

| 결정 항목 | 권장 기본값 / 미결 시 처리 |
|---|---|
| 로컬 운영 부담 | 상시 Mac·공인 도달성·포워딩이 이미 허용될 때만 coturn. 플레이어 설치/라우터 조작 강제 금지 |
| 무료 고정 vs Cloudflare 초과 과금 | 무료 고정 유지. hard cap 증명 또는 명시적인 유료 위험 승인 전 relay 비활성. 예산 알림을 hard cap으로 인정하지 않음 |
| 계정·인증·배포 | 운영자 1명의 Cloudflare 계정, TURN 활성/Key 생성, Worker secret 설정·배포, 실제 과금 조건 확인이 후속 작업에 필요. 일반 참가자 Cloudflare 가입은 불필요. 에이전트가 현재 실행하지 않음 |
| 공개 범위·TTL | 비공개 초대 개발 2시간 TTL 제안. 공개 배포는 서버 검증 세션 권한·악용 제한·갱신 설계가 준비된 뒤 별도 승인 |
| macOS/Windows 제한망 | backend TCP/TLS 미지원이면 UDP 경로만 완료로 기록. 바이너리 교체/SDK 설치·빌드는 별도 승인 |

현재 사용자에게 조작·답변을 요청하지 않았다. 위 항목은 coordinator가 후속 범위 결정에 사용할 목록이다. NAT 직접 연결에는 성공 보장이 없고 TLS 443도 기업 정책 차단을 무력화하지 못한다. relay 이용 시 추가 RTT·TCP head-of-line 지연·회선 업로드 병목·credentials 악용·운영비 위험이 남는다.

## 8. 검증·하네스 준수 기록

- 완료한 것: 사용자 요구 1–4의 NAT 범위·로컬 후보·Cloudflare 공식 정보·권장안/Task/검증/결정 항목을 이 문서로 정리, 관련 현 소스와 공식 URL 직접 확인.
- 수정 범위: 이 계획 문서 1개 신규 생성. 기존 dirty/index는 보존. Rabbit_Rush 접근/변경 없음. 커밋·푸시·계정/API 인증·라우터 설정·설치·배포 없음.
- 컴파일: **N/A(문서 전용)**. Unity identity: **N/A(Editor 비의존)**. Unity/Editor/브라우저 UI/Play 업로드 작업에 접근하지 않음.
- `not_run`: Unity 컴파일·EditMode/PlayMode·JS bridge 실행·하네스 린트·Player 빌드·실제 PC/다른 네트워크 연결·coturn 실행·Cloudflare credential 발급/과금 확인·CI. 문서 정적 대조는 실제 기능 PASS 증거가 아님.
- 핵심 규칙 준수: 실행 루트 하네스 직접 재독, 문서 한정 allowlist, 구현/추가 파견 없음, 공식 HTTP 문서 조회만 수행, 기존 변경 보존. Inspector 할당·func_ 버튼·이벤트 구독 변경은 모두 N/A. 렌더링/최적화 설정은 not_applicable, runtime 성능은 후속 지연 측정 대상으로만 계획.

## 출처 (2026-11-14 조회)

| ID | 공식 출처 / 사용 범위 |
|---|---|
| S1 | https://www.rfc-editor.org/rfc/rfc4787.html — NAT mapping/filtering 용어 |
| S2 | https://www.rfc-editor.org/rfc/rfc8445.html — 후보·connectivity checks·직접/relay ICE |
| S3 | https://www.rfc-editor.org/rfc/rfc8835.pdf — WebRTC transport·IPv6 |
| S4 | https://github.com/coturn/coturn/blob/master/README.turnserver — 외부 IP/포트 매핑·인증·할당/대역폭 제어 |
| S5 | https://www.rfc-editor.org/info/rfc6886/ — NAT-PMP 매핑 경계 |
| S6 | https://www.w3.org/TR/webrtc/ — 브라우저 RTC 설정·ICE 정책·pool |
| S7 | https://www.rfc-editor.org/rfc/rfc8656.pdf — TURN 전송·인증·보안 |
| S8 | https://www.rfc-editor.org/rfc/rfc6544.html — direct ICE-TCP |
| S9 | https://github.com/paullouisageneau/libdatachannel/blob/v0.24.6/DOC.md — 고정 SDK의 ICE backend·TURN 지원 경계 |
| S10 | https://developers.cloudflare.com/realtime/sfu/platform/pricing/ — 월 무료/공유 한도·단가·별도 서비스 과금 |
| S11 | https://developers.cloudflare.com/realtime/turn/faq/ — 청구 경로·최대 TTL·IPv6·allocation·만료 |
| S12 | https://developers.cloudflare.com/realtime/turn/generate-credentials/ — 발급/폐기 API·장기 key 서버 보관 |
| S13 | https://developers.cloudflare.com/realtime/turn/ — UDP/TCP/TLS 주소/포트 |
| S14 | https://developers.cloudflare.com/workers/configuration/secrets/ — secret binding |
| S15 | https://developers.cloudflare.com/workers/platform/pricing/ — Workers Free 및 별도 자원 요금 |
