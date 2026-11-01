# Semari P2P N4 착수 전 설계 충돌 검토 — TTL·SDK·seq·방 속성·WebGL 설정·G-ACC

- 작성일: 2026-10-31 · 작성: Claude Opus 5.5 (계획자, Orca worker `task_8090d64cce2c` / `ctx_edd36e0ffc9a`) · 구현자: Antigravity(별도 진행, 이 문서는 코드를 바꾸지 않음) · 조율·검토: Orca coordinator
- 하네스: `.agents/AGENTS.md` 전문 직접 재독, `.agents/config/project-profile.conf` `confirmation_status=pending`(무변경, Core·Optimization Base 강제, `layered_clean` 등 Profiles는 참고 — 사용자 확정 스택 Hexagonal Clean + MVVM·UniTask·VContainer는 설계 불변 조건), `parallel-work`·`agent-tooling`·Karpathy Guidelines 적용.
- 작업 성격: **문서만 변경, Editor 비의존**(`pid`/`port`/`projectPath` identity = `N/A`, Unity 컴파일 = `N/A`). 코드·설정·asmdef·계정·git 무변경. 외부 계정 조회·가입·실접속·설치 0, 공식 문서 웹 검색만.
- 사용자 원문 요구(불변): Photon 무료 매칭+시그널링, 실시간은 호스트 권위 WebRTC P2P, WebGL+Windows+macOS 혼합·브라우저 호스트, 무료 relay 허용, Hexagonal Clean+MVVM/UniTask/VContainer, Photon AppId는 "연결 단계에서 설정". Fusion runner·Fusion AppId 대체 금지.

## 1. 변경 파일

| 파일 | 변경 |
|---|---|
| `docs/architecture/semari-p2p-design.md` | 개정 표기, §1 매칭 행, §2.4 선택 경로 관측, §3.1 M-FR 사실·SDK 결정, §3.3 RoomOptions·방 속성·Start·방 폐기, §3.5 주석, §4 stamp·seq 소유, §6.3 Photon 행, 신규 §6.5·§6.6·§6.7·§7.3, §8 |
| `docs/architecture/semari-p2p-flow.mmd` | 방 생성 속성·CAS, 참가 검증, 로스터 동결, `ph` 1→2·2→0, Detached 복귀, Photon-only 분기 |
| `docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md` | 개정 표기, §1 재사용 설치본, §2 G-ACC 분리, §3 E-N2·E-N3·E-N4 보강·E-N7 신설, §5.5·§5.6 연동, §7 AC-N-19·AC-N-20 추가, §9 R-10·R-11 |
| `docs/implementation/semari-p2p-n4-design-review.md` | 이 문서(신규) |

기존 G-01~G-30·A-00~A-22·AC-P1-xx·AC-N-01~18 삭제·축소 없음. 구현 현황(N1·N2 완료, N3~N7 미완) 표기 변경 없음.
작업 전 baseline: `/private/tmp/claude-501/-Users-woodenshield-Desktop-UNITY-Projects-Personal-GW-Devpirot/fa89610f-c613-4345-9598-ed39df2277a1/scratchpad/baseline/`(design `3799ccc2…`, flow `066b5c74…`, plan `4c187600…` sha1).

## 2. 사실 확인 (명령·근거)

| # | 사실 | 증거 |
|---|---|---|
| F-1 | 독립 Photon Realtime 4.1.8.23 설치·추적: `Assets/Photon/PhotonRealtime/Code/PhotonRealtime.asmdef`, `namespace Photon.Realtime`, `public class LoadBalancingClient`, `ClientAppType.Realtime → appSettings.AppIdRealtime` | `git cat-file -e HEAD:Assets/Photon/PhotonRealtime/Code/PhotonRealtime.asmdef`(HEAD 존재, 추가 커밋 `7d612704`), `LoadBalancingClient.cs:292`·`:970`, `changes-realtime.txt` 첫 항목 4.1.8.23. `PhotonVoice.asmdef` references에 `PhotonRealtime`. 워크트리 n3a·n3b·n5a에도 존재 |
| F-2 | **브리프 전제 정정**: "독립 PhotonRealtime asmdef 없음"은 이 실행 루트에서 사실이 아님. 계획 E-N3는 원래부터 `"PhotonRealtime"` 참조를 명시 | 위 + 계획 §3 E-N3 원문 |
| F-3 | `Fusion.Realtime.dll` 2.0.12.1861: `Fusion.Photon.Realtime.LoadBalancingClient`·`LoadBalancingPeer`·`Room`·`RoomOptions`·`RaiseEventOptions`·`IOnEventCallback`·`IInRoomCallbacks`·`IMatchmakingCallbacks`·`IConnectionCallbacks`·`ClientAppType` = **NotPublic**. Public = `AppSettings`(`AppIdRealtime` 필드 public), `PhotonAppSettings`. `InternalsVisibleTo` = `Fusion.Plugin`, `Fusion.Runtime`, `Fusion.Sockets` | scratch 도구 `/private/tmp/claude-501/-Users-woodenshield-Desktop-UNITY-Projects-Personal-GW-Devpirot/fa89610f-c613-4345-9598-ed39df2277a1/scratchpad/meta/Program.cs`(System.Reflection.Metadata, `dotnet run` .NET SDK 8.0.424, 패키지 없음) |
| F-4 | WebGL 소켓: `PhotonWebSocket.asmdef` includePlatforms `WebGL`, `LoadbalancingPeer.cs:104` `Type.GetType("ExitGames.Client.Photon.SocketWebTcp, PhotonWebSocket")` 리플렉션 → link.xml preserve 필요 | 로컬 파일 |
| F-5 | `Photon3Unity3D.dll`은 `Assets/ThirdParty/Photon/PhotonLibs/netstandard2.0/` 1개만(중복 없음) | `find Assets -name "Photon3Unity3D.dll*"` |
| F-6 | Realtime `RoomOptions.PlayerTtl`·`EmptyRoomTtl`·`BroadcastPropsChangeToAll`, `Player/Room.SetCustomProperties(props, expected, webFlags)`, `OpLeaveRoom(bool becomeInactive)`, `ReconnectAndRejoin()` 존재 | `LoadbalancingPeer.cs:1916/1919/2000`, `Player.cs:377`, `LoadBalancingClient.cs:2090/1378` |
| F-7 | N3b 워크트리 `SemariRtc.jslib`가 이미 JS 최종 seq(`nextCtrlSeq`/`nextStateSeq`)·첫 Hello/Welcome epoch 캡처·20 B JS heartbeat(`source=1`, `simTick=0`)를 구현 중 | `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3b/Assets/_Game/Semari/Plugins/WebGL/SemariRtc.jslib` 읽기만 |

공식 근거(웹 검색, 2026-10-31):
- TTL 0 → inactive 없이 즉시 제거, rejoin은 `PlayerTtl != 0` 필요, 권장 ≥ 12 s: https://doc.photonengine.com/realtime/v5/troubleshooting/analyzing-disconnects , https://doc.photonengine.com/realtime/current/troubleshooting/analyzing-disconnects , https://doc.photonengine.com/realtime-core/v1/manual/rooms-and-players
- CAS(`expectedProperties`)는 서버 값 일치 시만 갱신, **신규 키 CAS 초기화 불가**, 실패 콜백 보장 없음: https://doc.photonengine.com/realtime/current/gameplay/custom-properties
- 직렬화 타입표(byte·bool·short·int·long·float·double·string, uint 미기재): https://doc.photonengine.com/realtime/current/reference/serialization-in-photon
- WebGL은 WSS 기본, 비-WebGL WebSocket은 PhotonLibs/WebSocket·asmdef: https://doc.photonengine.com/realtime/current/connection-and-authentication/secure-networks
- SDK 이용 조건: https://www.photonengine.com/terms/licenseterms (조항 상세 미열람 → `unknown`)

## 3. 충돌별 결정과 요구 대응

| # | 충돌 | 결정(문서 반영 위치) | 원문 요구 대응 |
|---|---|---|---|
| 1 | §3.3 TTL 0·`OnPlayerLeftRoom(hs)` 즉시 종료 ↔ §6.3 Photon 끊겨도 계속+재연결 1회 | TTL 0 유지. Photon actor(멤버십)와 P2P 게임 actor(Welcome 바인딩, 레벨 동안 불변) 분리. 명시 퇴장 = close 후 `OpLeaveRoom(false)`. 레벨 커밋 전 Photon 손실 = 이탈. 레벨 커밋 후 Photon 손실 + P2P 정상 멤버 상태(채널 open ∧ ≠Failed/Closed ∧ ≠Lost, **HostPaused·Unstable 포함** — coordinator 지적 반영) = `SignalingDetached`, 재연결·rejoin 시도 없음("재연결 1회" 삭제). Detached 링크 재생성 불가 → 이탈. 방 복귀: 호스트 Detached = 불가(전원 오프라인 로비), 클라이언트 Detached = 그 클라이언트 해제 후 `IsOpen`. TTL > 0 비채택 근거 기록 (설계 §3.3·§6.3·§6.5, flow, AC-N-19, R-10) | Host Migration 없음·호스트 권위·무료 범위(유령 슬롯·추가 CCU 없음) 유지 |
| 2 | SDK 재사용 가능성 | 설치본 독립 Realtime 사용, 다운로드 불필요. Fusion 내장 LBC는 internal이라 불가(리플렉션 우회 금지). E-N3 `PhotonRealtime`만 추가, `Fusion.Realtime.dll` 직접 사용 금지 (설계 §1·§3.1, 계획 §1·E-N3) | Photon 매칭 유지, Fusion runner·AppId 대체 없음 |
| 3 | 공통 send seq 소유 | 빌드당 소유자 1개: Native = Hub, Browser = JS. Hub는 양 빌드에서 scratch 복사·epoch stamp, 수신 검증 후 전달. LocalActor loopback 링. `IRtcDriver`·`IGameChannel` 무변경 (설계 §4·§6.6) | N3b 진행 중 정책과 일치(F-7) |
| 4 | 방 속성 타입·순서 | 생성 시 `v` string, `ep`·`hs`·`ph` int 박싱(`hs=0` 자리표시, `ep` unchecked 비트 보존), 닫힌 생성 → CAS `hs` 0→Local → 서버 확정 콜백 → `IsOpen=true`, `ph` 0→1→2→0 CAS, 5 s 미확정 = Failed, `hs` 불변·늦은 승격 금지 (설계 §3.3, flow) | — |
| 5 | WebGL 설정 | 저장소 밖 dev 서버가 응답 시점에 `window.SemariDevConfig` 주입, 별도 `SemariDevConfig.jslib`가 읽음. querystring·hash·storage·로그·Assets·StreamingAssets·git 금지, 화면에 개발 정보 없음 (설계 §7.3, E-N2·E-N4) | AC-N-16 유지 |
| 6 | G-ACC "N4 착수 불가" ↔ 전체 구현 승인 | G-ACC-CODE(지금: 오프라인 구현·설정 없음 실패·계약 테스트 소스) / G-ACC-LIVE(AppId 후 실접속) 분리, 성공 위장 금지 (계획 §2·§5.5) | "연결 단계에서 설정" 그대로 |
| 7 | (coordinator 후속) epoch stamp·simTick·inputSeq>90·HostPaused 표현·selected pair·SceneReady 순환 | Hub epoch stamp·수신 검증, Snapshot `hostTick` 캐시 → `simTick`, Hub가 `LevelState.phase`·전환 메시지를 직접 관측해 `SetRemoteHostSimulating`, 입력 스트림 수명 = attempt × committedGen — **계층 경계(2차 리뷰 반영)**: Root는 Scoped `InputSequencer`를 호출하지 않고 `IGameChannel.PeerReady(actor)`(E-N7)만 발행, Scoped `HostInputBuffer`·`SemariInputCollector`가 각자 reset, 큰 점프는 Hub가 수신 `Input.inputSeq`를 독립 추적해 1 s 지속 시 재생성 트리거, Tests asmdef += `Semari.Presentation`(E-N3), `LinkStatus` `HostPaused=6`·`Connected=7`, `IRtcDriver.TryGetSelectedPairIsRelay`(E-N7, Integration Owner만), 로스터 동결 + 내부 InLevel 복사본 (설계 §2.4·§6.6·§6.7, 계획 E-N7·§5.5·§5.6, AC-N-20) | 무료 relay 사용 증거·브라우저 호스트 일시정지 표시 요구 충족, 미관측 Direct 가정 금지 |

## 4. 미검증·unknown·not_run

- `not_run`: Unity 컴파일(문서만이라 `N/A`), EditMode/PlayMode 테스트, 하네스 린트, Player Build, Photon 실접속(AppId 없음), WebRTC 연결·relay·getStats·`rtcGetSelectedCandidatePair` 실제 동작, 브라우저 숨김 탭, Photon 끊김 감지 시간.
- `unknown`: Photon License Terms 조항 상세, `rtcGetSelectedCandidatePair` 정확한 시그니처(`v0.24.6` `rtc.h`로 구현 시 확인), CAS 실패가 Realtime 4.1.8.23에서 `OnOperationResponse` 오류로 오는지(설계는 5 s 타임아웃으로 보수 처리), Photon 서버 측 끊김 감지 지연 수치.
- 위험: 레벨 중 호스트 Photon 손실 시 방 복귀 불가(R-10, 수용), E-N7 계약 변경이 N3a/N3b 진행 중 브랜치와 병합 순서 의존(Integration Owner가 먼저 반영 후 원작성자 연동).

## 5. 하네스 준수

`.agents/AGENTS.md` 직접 전문 재독, 프로필 pending 유지, 허용 4개 문서만 수정(코드·asmdef·설정·git·계정 무변경), 오케스트레이션 채널로 결정 사전 검토(`ask` 승인 + 후속 `msg_252edd762b6e`, 정적 리뷰 1차 지적 F4 계층 경계·Tests refs·phase 관측 반영), 병렬 경계 존중(N3b 워크트리 읽기만, 계약 변경은 Integration Owner 지정), 문서 작업이라 트러블슈팅 기록 대상 실패 없음, 검증 미실행 항목은 `not_run`.
