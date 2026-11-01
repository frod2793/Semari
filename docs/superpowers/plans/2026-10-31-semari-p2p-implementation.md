# Semari P2P 실행 계획 — Photon Realtime 매칭 + 호스트 권위 DataChannel로 인게임 P1 완주

> **최신 실행 상태 (2026-11-01):** N3/N4 수용 후 N5b/N5c와 N6 실제 DI·Level01·HUD·macOS SDK를 통합했다. 실제 Unity Native2peer·단일호스트물리·PlayMode DI·WebGL스크립트 컴파일을 확인했으며, 라이브 3인/브라우저host/relay/Windows SDK/PlayerBuild와 전체 N7은 미검증이다. [N6 통합·검증 증거](../../implementation/semari-p2p-n6-integration-2026-11-01.md). 아래 과거 상태·AC·53요구 추적 및 기존 설계는 이력/권위로 보존한다.

- 작성일: 2026-10-31 · 계획자: Claude Opus 5.5 (Orca worker `task_8c13d0f559e6`) · 현재 구현 배정(2026-11-01 사용자 지정): Codex 기본모델 · 조율·독립 정적 리뷰: 메인 (기존 Antigravity 배정·quota 중단은 2026-10-31 이력)
- **상태 (2026-11-01): 구현자 지정 해소, 이번 parent 체크포인트 커밋 문서 정리 진행; 전체 미완료.** 기본 3인 로비·LevelEntry와 N1·N2·N3a 초기·N5a는 parent 반영·HEAD 이후 미커밋이며 P2P 실플레이 연결은 미완료다. 2026-10-31 EditMode `97/97`은 과거 관측일 뿐(import `.meta` 6개 생성으로 최종 `change_id` 권위 미확정), 이번 새 PASS가 아니다. N3b child 승인본·Native 후속 partial(CS1739 두 곳)·E-N7 등 확정 설계는 parent 코드 미반영이며 N4·N5b·N5c·N6·N7·Native SDK는 미완료다. Goal 도구의 `blocked` 이력을 문서만으로 `active`·완료로 바꿨다고 주장하지 않는다. Photon AppId는 연결 단계 사용자 파일로 설정 예정, 무료 TURN 조건·credentials 미확정, 혼합 플랫폼·relay·실접속·SDK 바이너리·Player Build `not_run`. [현재 상태·커밋 기준](../../implementation/2026-11-01-semari-development-status-and-next-steps.md), [재개 순서](../../implementation/semari-p2p-resume-checkpoint.md), [기존 구현 상세](../../implementation/semari-p2p-implementation.md) 참조.
- **개정 2026-10-31 (Claude Opus 5.5 계획자, `task_8090d64cce2c`)**: N4 착수 전 설계 충돌 정리 — §1(재사용 설치본), §2 G-ACC 분리, §3 E-N2~E-N4 보강·E-N7 신설, §5.5·§5.6 연동 계약, §7 AC-N-19·AC-N-20 추가, §9 R-10·R-11. 기존 AC·요구 삭제 없음. 근거 [`semari-p2p-n4-design-review.md`](../../implementation/semari-p2p-n4-design-review.md).
- 설계 권위: [`semari-p2p-design.md`](../../architecture/semari-p2p-design.md)(이하 "설계") · 흐름도 [`semari-p2p-flow.mmd`](../../architecture/semari-p2p-flow.mmd)
- 기능·요구 권위(유지): [`2026-10-30-semari-ingame-implementation.md`](2026-10-30-semari-ingame-implementation.md)(이하 "인게임 계획") — G-01~G-30·A-00~A-22(53건) 추적표 §9, AC-P1-01~20, 결정 D-01~D-29, P2~P6. **이 계획은 인게임 계획 §3~§5의 Fusion 전용 상세만 대체**하고 기능·결정·Phase는 그대로 쓴다.
- 토폴로지 결정 기록: [`semari-cross-platform-networking.md`](../../architecture/semari-cross-platform-networking.md) D-X1~D-X3
- 하네스: `.agents/AGENTS.md` 재독, conf `confirmation_status=pending` 유지, Core·Optimization Base 강제, `layered_clean`·`vcontainer`·`unitask`는 사용자 확정 스택이므로 설계 기준. Karpathy Guidelines, `writing-plans`, `parallel-work`(1 Task = 1 Branch = 1 worktree, 공유 핫스팟 Integration Owner), `agent-tooling`(매 파견 전 사용자 모델 배정 질문).

---

## 0. 범위와 비범위

- 범위: 매칭(Photon Realtime) → P2P 링크(host↔2 clients) → 대기실(로비) → `Semari_Level01` 첫 퍼즐(G-13→G-14→G-15→G-07) → 클리어/다시하기/방 복귀/이탈, WebGL·Windows·macOS 혼합과 전원 WebGL·브라우저 호스트.
- 비범위(별도 승인): credential broker backend, 출시 플랜 전환, P2~P6 기능(인게임 계획 §8 — 전송은 이 계획의 `ctrl`/`state` 메시지 확장으로 수행), 인게임 보이스(D-20).
- 요구 축소 금지: 3인 역할·탑승·열쇠·출구·retry 전부 P1 수용 조건(AC-P1-01~15)으로 유지.

## 1. 활성 경로와 재사용

| 항목 | 결정(추천) |
|---|---|
| 활성 세션 Adapter | 신규 `PhotonP2PSessionAdapter`(Root Singleton) 1개만 `As<ISessionPort, ILobbyPort, ILevelFlowPort>()` 등록 |
| 기존 `FusionSessionAdapter`·`SemariRunnerCallbacks`·`LobbyWireCodec` | **수정·삭제 없이 보존**. `LobbyWireCodec`의 바이트 포맷·상수만 신규 코드가 재사용(호출) |
| 롤백 | N6 통합 커밋과 N5c 로비 표시 커밋을 `git revert` → `SemariRootLifetimeScope`가 `FusionSessionAdapter` 등록으로 복귀, 현 로비 동작. `ILobbyPort`를 바꾸지 않으므로(신규 `ILevelFlowPort` 분리) 보존 파일은 수정 없이 컴파일된다. N2~N5b 신규 파일은 미참조로 남아도 컴파일됨(V-N1에서 롤백 상태 컴파일 1회) |
| 더 이상 필요 없는 예외 | 인게임 계획 E1(`Semari.Adapters` 위빙), E2의 `Fusion.Addons.Physics`, E-X1(`AllowClientServerModesInWebGL`) — P2P 경로에서는 요청하지 않음 |
| 재사용 Core | `LobbyRoster`, `LobbyRules`, `LobbySnapshot`, `SessionCoordinator`, `SessionStateRelay`, `Create/Join/LeaveSession`·`LobbyUseCase`, 인게임 계획 T1.1 Core 전부 |
| 재사용 Presentation | `LobbyView/ViewModel`(링크 상태 표시만 추가), 인게임 계획 T1.3 `LevelHudView/ViewModel` |
| 재사용 설치본 | `Assets/Photon/PhotonRealtime`(독립 Realtime 4.1.8.23, asmdef `PhotonRealtime`, `Photon.Realtime.LoadBalancingClient` public — 추가 다운로드 불필요. `Fusion.Realtime.dll` 내장 LBC는 internal이라 사용 금지), `Assets/ThirdParty/Photon/PhotonLibs/{netstandard2.0/Photon3Unity3D.dll, WebSocket/}`, UniTask, VContainer, Input System |

## 2. 승인 게이트 (구현 착수 전 사용자 답변 필요)

| ID | 질문 | 계획자 추천 | 미승인 시 |
|---|---|---|---|
| G-ALL | 이 계획 전체(Phase·write scope·DAG·예외) 구현 승인 | 승인 | 어떤 파일도 만들지 않음 |
| G-SDK | 네이티브 P2P SDK | libdatachannel `v0.24.6`(설계 §2.2 N-A) | N-B(`com.unity.webrtc@3.0.0`, deprecated, Apple Silicon만) 선택 시 N3a만 교체, G-MAC 필요 |
| G-MAC | macOS 대상 아키텍처 | Intel + Apple Silicon(universal) | Apple Silicon만이면 N-B 허용 |
| G-ACC | 계정의 Realtime 앱 존재 여부 미확인(추정 금지) — 사용자가 기존 Realtime AppId를 공급하거나 없으면 직접 생성(에이전트 가입·생성·조회 금지)하고, AppId를 `PhotonAppSettings`가 아닌 로컬 비추적 설정으로 공급. **사용자 확정: '연결 단계에서 설정' + N3~N7 전체 구현 승인 → 아래 둘로 분리(개정)** | 개발용 Realtime 앱 1개(무료 20 CCU, 비상용) | **G-ACC-CODE(현재 승인, 계정 불필요)**: N4 전체 코드 오프라인 구현, 설정 없음 → `SessionResult.Failed` + 개발 로그 경로, 계정 없는 계약 테스트 소스(방 속성 코덱·CAS 정책·Photon 손실 결정표·설정 파서·seq/epoch stamp·LinkStatus 매핑 순수 클래스). **G-ACC-LIVE(AppId 설정 후)**: Photon 실접속·V-N4·V-N5 — 그 전까지 `not_run`, 연결 성공 주장 금지. 기존 Fusion 로비는 **현행 유지(롤백 상태)일 뿐 제품 P2P 매칭의 대체 경로가 아니다** — Fusion으로 시그널링하는 대체 구현·Fusion AppId 대체는 계획하지 않음 |
| G-RELAY | Metered Open Relay Free 계정·과금 불가 확인·개발 전용 사용 | 확인 후 활성, 미확인이면 STUN만(fail-closed) | relay 없음 — 대칭 NAT 사용자 접속 실패 가능(위험 R-04) |
| G-REGION | Photon 고정 region | `kr` | 사용자 지정 |
| G-LAUNCH | 상용 출시 Photon 플랜·relay backend | P6 전 별도 결정 | 출시 빌드 보류 |
| G-D | 인게임 계획 P1 최소 결정 D-01~D-05, D-09, D-10, D-12, D-13 | 인게임 계획 §7 추천안 | P1 해당 Task 대기 |

## 3. 보호 경로·공유 핫스팟 예외 (지금은 수정하지 않음)

| ID | 파일·대상 | 정확한 변경 | 담당·시점 |
|---|---|---|---|
| E-N1 | `Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll`, `Assets/_Game/Semari/Plugins/macOS/libdatachannel.dylib`(universal) + `.meta`(플랫폼 지정), `Assets/_Game/Semari/Plugins/THIRD_PARTY_NOTICES.md` | libdatachannel `v0.24.6` 공식 소스를 CMake로 빌드한 산출물 추가(빌드 옵션: `NO_MEDIA=ON`, `NO_WEBSOCKET=ON`, TLS 백엔드는 빌드 시 기록). MPL-2.0·libjuice·usrsctp·TLS 고지 | Integration Owner, G-SDK 후. 소스 다운로드·빌드는 그때 승인 범위에서만 |
| E-N2 | 코드 설정(자산 무변경) | `Photon.Realtime.AppSettings` 신규 인스턴스(`ClientType=Realtime`)에 `AppIdRealtime`(Editor·Standalone: 로컬 비추적 `~/.semari/photon-dev.json` 또는 실행 인자 / WebGL: 설계 §7.3 `window.SemariDevConfig` 주입), `AppVersion`, `FixedRegion` 주입. `Assets/**/PhotonAppSettings.asset` 미수정 | N4 구현자, G-ACC-CODE(지금) |
| E-N3 | `Assets/_Game/Semari/Scripts/Adapters/Semari.Adapters.asmdef`, `Assets/_Game/Semari/Tests/EditMode/Semari.Tests.EditMode.asmdef` | Adapters `references` += `"PhotonRealtime"`(= 설치본 `Assets/Photon/PhotonRealtime/Code/PhotonRealtime.asmdef`, 개정: 이 이름 외 Photon asmdef 추가 금지, `Fusion.Realtime.dll` 직접 사용 금지), `"Unity.InputSystem"`(설치본 이름 재확인), `"Fusion.Unity"` 유지(롤백). Tests += `"Semari.Adapters"`, `"Semari.Presentation"`(개정 2차: N5c ViewModel 테스트용) | Integration Owner, N2·N4 전 |
| E-N4 | `Assets/_Game/Semari/Plugins/WebGL/SemariRtc.jslib`, `Assets/_Game/Semari/Plugins/WebGL/SemariDevConfig.jslib`(개정, N4 소유), `Assets/_Game/Semari/link.xml` | 신규 jslib 2개(`SemariDevConfig_Read(bufPtr, cap) → len`, 설계 §7.3). link.xml에 `PhotonWebSocket`·`Photon3Unity3D` 리플렉션 대상 preserve(`LoadbalancingPeer.cs` 리플렉션 탐색) | N3b 작성, Integration Owner 반영 |
| E-N5 | `ProjectSettings/EditorBuildSettings.asset` | `Assets/_Game/Semari/Scenes/Semari_Level01.unity` **끝에 추가만**(기존 5개 불변). 로컬 `SceneManager.LoadSceneAsync`에 필요 | Integration Owner, N6 |
| E-N7 | `Assets/_Game/Semari/Scripts/Core/Domain/LinkStatus.cs`, `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/IRtcDriver.cs`, `Assets/_Game/Semari/Scripts/Adapters/P2P/Link/IGameChannel.cs` (N1 계약, 개정) | `LinkStatus` 끝에 `HostPaused = 6`, `Connected = 7` 추가(0~5 불변). `IRtcDriver`에 `bool TryGetSelectedPairIsRelay(int peer, out bool isRelay)` 추가(`false` = 미관측). `IGameChannel`에 `event Action<int> PeerReady` 추가(attempt별 Welcome 경계, 입력 스트림 reset 신호). 설계 §2.4·§6.6 | **Integration Owner만** 계약 수정, 이후 N3a/N3b 원작성자가 구현 연동, N4가 매핑. 필수 테스트 소스: enum 값 고정, Hub 매핑(HostPaused→6→직전 상태 복원, 미관측→7, 관측 relay→3/direct→2), `PeerReady` 발행 시점(호스트 Welcome 송신 직후·클라이언트 Welcome 검증 직후, attempt마다 1회), Hub 큰 점프 추적(1 s 지속 → 재생성 트리거, 범위 내 패킷이면 미트리거), Hub phase 관측(`LevelState.phase`·`LevelBegin`·`LevelLoad`·`ReturnToRoom` → `SetRemoteHostSimulating`) |
| E-N6 | `ProjectSettings/ProjectSettings.asset` | (P6/빌드 시) macOS Architecture = Intel+Apple Silicon, WebGL `runInBackground=true`(보장 아님, 설계 §6.3). 지금 미변경 | Integration Owner, 빌드 요청 시 |

## 4. Phase·Task DAG

```text
G-ALL·G-SDK·G-ACC ─> N1 계약 고정 ─┬─> N2 Wire·프로토콜(순수) ───────────┐
                                   ├─> N3a Native 드라이버(libdatachannel) ─┤
                                   ├─> N3b Browser 드라이버(.jslib) ────────┤
                                   ├─> N5a Core 레벨 규칙(인게임 T1.1) ─────┤
                                   └─> N5c Presentation(T1.3 + 링크 표시) ─┤
                     N2 ─> N4 매칭·시그널링·LinkHub ──────────────────────┤
                     N2,N5a ─> N5b 레벨 복제 Adapters ─────────────────────┤
                                                                           └─> N6 통합(Integration Owner) ─> N7 검증(사용자 요청 시)
```

| Task | 담당 | write scope | depends_on | 병렬 근거 / 순차 근거 |
|---|---|---|---|---|
| N1 | 구현자 1명 | §5.1 계약 파일만 | 게이트 | 모든 Task가 소비 → 순차 |
| N2 | 구현자 A | `Scripts/Adapters/P2P/Wire/**`, `Adapters/P2P/Protocol/**`, `Tests/EditMode/P2P/**` | N1 | 순수 C#, Editor 불필요 |
| N3a | 구현자 B | `Scripts/Adapters/P2P/Rtc/Native/**` | N1 | 바이너리(E-N1)는 Owner가 넣음. 코드만 |
| N3b | 구현자 C | `Scripts/Adapters/P2P/Rtc/Browser/**`, `Plugins/WebGL/SemariRtc.jslib`(신규 파일 소유) | N1 | JS·C# 경계 독립 |
| N4 | 구현자 A(N2 후) | `Scripts/Adapters/Network/Photon/**`, `Adapters/P2P/Link/**` | N1, N2 | 기존 `Adapters/Network/*.cs` 미수정 |
| N5a | 구현자 D | 인게임 계획 §5.4 Core 파일·테스트 + `Core/Domain/LinkStatus.cs` 본문 | N1 | Core 순수 |
| N5b | 구현자 B(N3a 후) 또는 E | `Scripts/Adapters/Level/**`, `Adapters/Input/**`, `Data/Animals/**` | N1, N2, N5a | Fusion 미사용, 씬 없음 |
| N5c | 구현자 C(N3b 후) | `Scripts/Presentation/Level/**`, `Presentation/Lobby/LobbyViewModel.cs`·`LobbyView.cs`(링크 표시 추가만) | N1 | Presentation 단독 |
| N6 | Integration Owner | `Composition/**`, asmdef 2개(E-N3), `Plugins/**` 바이너리·meta(E-N1), `link.xml`(E-N4), `Prefabs/Animals/**`, `Scenes/Semari_Level01.unity`, `AgentScripts/BuildSemariLevel01Scene.cs`, `EditorBuildSettings`(E-N5), 공유 Core `LobbyRoster.cs`·`SessionCoordinator.cs`·`SessionStateRelay.cs`·`Composition` 등록 | 전부 | 공유 핫스팟 단일 소유 |
| N7 | 검증 실행자 | 증거만 | N6 + 사용자 검증 요청 | — |

- Unity 예산: Editor가 필요한 것은 N6(빌더·프리팹·meta)뿐 → 동시 Unity 0~1. N2~N5는 파일 수준 작성, 컴파일 확인은 각 Task 끝에 동일 물리 경로 Unity CLI 배치 컴파일(V-N1, 하네스 Editor 비의존 경로).
- 브랜치·worktree 생성은 사용자 승인 후 메인이 수행(이 문서 단계에서는 하지 않음). 파견마다 모델 배정 질문.

## 5. Task 상세

### 5.1 N1 계약 고정 (인터페이스·enum·DTO 선언과 XML 헤더만. 구현 본문은 소비 Task가 작성)

| 파일(신규/수정) | 계약 |
|---|---|
| `Core/Domain/LinkStatus.cs`(신규) | `enum LinkStatus : byte { None, Connecting, Direct, Relayed, Unstable, Failed }` — 표시용, SDP·ICE 정보 없음 |
| `Core/Ports/ILevelFlowPort.cs`(신규) | `LevelLoadContext CurrentLevelLoad { get; }`, `UniTask<SessionResult> RestartLevelAsync();`, `UniTask<SessionResult> ReturnToRoomAsync();`, `LinkStatus GetLinkStatus(int playerId);`, `event Action LinkStatusChanged;` — 인게임 계획 §5.3이 `ILobbyPort`에 추가하려던 3개를 **별도 Port로 분리**. `ILobbyPort`·`ISessionPort`는 무변경이라 보존된 `FusionSessionAdapter`가 수정 없이 계속 컴파일된다 |
| `Core/Ports/ILevelStatePort.cs`, `Core/Domain/LevelLoadContext.cs` 외 인게임 T1.0 목록 | 인게임 계획 §5.3 그대로 |
| `Adapters/P2P/Rtc/IRtcDriver.cs`, `RtcEvent.cs`, `RtcPeerConfig.cs`, `RtcIceServer.cs` | 설계 §2.4. `RtcPeerConfig { RtcIceServer[] IceServers; bool ForceRelay; }`, `RtcIceServer { string Url; string Username; string Credential; }`(credential은 로그 금지) |
| `Adapters/P2P/Link/IGameChannel.cs` | `bool IsHost {get;}`, `int LocalActor {get;}`, `bool Send(int actor, WireChannel ch, ReadOnlySpan<byte> msg)`, `void Broadcast(WireChannel ch, ReadOnlySpan<byte> msg)`, `event GameMessageHandler MessageReceived` (`delegate void GameMessageHandler(int fromActor, WireChannel ch, ReadOnlySpan<byte> msg)` — 콜백 내 버퍼 보관 금지), `event Action<int> PeerLeft` |
| `Adapters/P2P/Wire/WireMessageType.cs`, `WireChannel.cs` | 설계 §4 표의 type 값·채널 id 고정 |

수용: 계약 파일이 Core·Presentation에 SDK 타입을 노출하지 않음, 컴파일(V-N1).

### 5.2 N2 Wire·프로토콜 (순수 C#, Adapters 계층, `UnityEngine` 미사용)

| 파일 | 책임 | 생산 → 소비 |
|---|---|---|
| `Wire/WireHeader.cs` | 10 B 헤더(`epoch u32` 전체) read/write, `proto=1` | 모든 메시지 |
| `Wire/WireWriter.cs`, `WireReader.cs` | 고정 `byte[]` 위 LE 쓰기/읽기(`BinaryPrimitives`), 경계 초과 시 `false` 반환(예외·할당 없음) | N4·N5b |
| `Wire/SequenceNumber.cs` | `IsNewer(ushort a, ushort b)`, 채널별 송신 카운터 | N4·N5b |
| `Wire/InputFrame.cs`, `EntityRecord.cs`, `LevelStateRecord.cs` | 설계 §4 레이아웃: `InputFrame` 8 B(누름 카운터 3개 포함), `EntityRecord` 29 B, 양자화(rot `i16`×4 /32767, vel `i16` ×100 = cm/s) | N5b |
| `Wire/SignalCodec.cs` | Photon 시그널 페이로드(설계 §3.4: `ver|epoch|attempt|seq|token u64|midLen|mid|len|본문`) | N4 |
| `Protocol/PeerHandshake.cs` | `Validate(helloActor, signalSender, token, expectedToken, compat, expectedCompat) → HandshakeResult(Accept/Reject reason)` | N4 |
| `Protocol/LevelLoadBarrier.cs` | 단조 gen 발급(`maxIssued+1`, 실패 번호 재사용 금지)·`SceneReady(actor, gen, scene)` 집계·`IsComplete(occupiedMask)`·타임아웃(시간 주입)·커밋/폐기. 레벨 로드와 방 복귀(로비 씬) 장벽 공용 | N4·N5b |
| `Protocol/HeartbeatMonitor.cs` | 피어별 마지막 C#/JS heartbeat 시각·호스트 `simTick`, `Unstable(3 s)`·`Lost(60 s)`·`HostPaused(visible=0 또는 simTick 2 s 정체)` 판정 | N4 |
| `Protocol/InputSequencer.cs` | actor별 마지막 `inputSeq`·누름 카운터, 3프레임 중복 1회 적용, 큰 점프 폐기, 카운터 증가분 → 버튼 에지(프레임당 버튼별 최대 1회) | N5b |
| `Protocol/SignalDeduper.cs` | `(attempt, seq)` 수신 집합(고정 크기 링), stale attempt 폐기, 원격 SDP 전 candidate 버퍼(최대 32) | N4 |

테스트 소스 `Tests/EditMode/P2P/`: `WireRoundTripTests`(모든 type golden 바이트 배열 — **브라우저 jslib와 공유할 기준 벡터**), `SequenceNumberTests`(65535→0 wrap, 동일값 false), `InputSequencerTests`(중복 3프레임 → 실행 1회, 손실 후 카운터 증가분은 최대 1회, 오래된 seq 폐기), `PeerHandshakeTests`(actor 불일치·token 불일치·compat 불일치 Reject), `LevelLoadBarrierTests`(이전 gen·미점유 actor 무시, 3명 완료, 타임아웃 후 다음 발급 gen이 실패 gen과 다름, 로비 장벽, `LevelBegin`은 pendingGen과 같을 때만 커밋·중복 멱등, committedGen 외 일반 데이터 폐기, u16 소진 시 재매칭 신호), `HeartbeatMonitorTests`(simTick 정체 → HostPaused), `SignalDeduperTests`(중복·역순·stale).
실패 처리: 파싱 실패 메시지는 폐기 + 피어별 오류 카운터, 10회/10 s 초과 시 링크 `Failed`(악성·버전 불일치 방어).

### 5.3 N3a Native 드라이버 (libdatachannel)

| 파일 | 책임 |
|---|---|
| `Rtc/Native/LibDataChannelApi.cs` | `[DllImport("datachannel")]` C API 선언(피어·채널 생성, description/candidate, send, buffered amount, 콜백 등록, 종료). 함수 이름·시그니처는 `v0.24.6` 헤더(`rtc/rtc.h`)로 구현 시 확정 |
| `Rtc/Native/NativeRtcDriver.cs` | `IRtcDriver` 구현. `disableAutoNegotiation=true` + 명시 offer/answer 순서(설계 §2.4), 채널은 `rtcCreateDataChannelEx`·`rtcDataChannelInit{negotiated=true, manualStream=true, stream=0/1}`, `ctrl` reliable ordered, `state` unordered `maxRetransmits=0`. 콜백은 `[AOT.MonoPInvokeCallback]` static + static 델리게이트 rooting, `user_ptr` = 피어별 `GCHandle`(quiescence 후 `Free`), C `bool`은 `MarshalAs(I1)`, 큐 락 보유 중 네이티브 호출 금지. 회복은 PeerConnection 재생성만 |
| `Rtc/RtcEventQueue.cs`(N3a·N3b 공용, N3a 소유) | 고정 용량(이벤트 1024, 페이로드 링 1 MiB) lock 큐. 초과 정책 설계 §2.4 |

수용: 콜백 스레드에서 Unity API 호출 0, `Dispose` 시 모든 peer close 후 `rtcCleanup` 1회, close 이후 콜백 무시. 검증: V-N1, V-N3(바이너리 아키텍처), V-N5.

### 5.4 N3b Browser 드라이버

| 파일 | 책임 |
|---|---|
| `Plugins/WebGL/SemariRtc.jslib` | `SemariRtc_CreatePeer(configJsonPtr)`, `_SetRemote`, `_AddCandidate`, `_CreateOffer`, `_CreateAnswer`, `_Send(peer, ch, ptr, len)`, `_Buffered(peer, ch)`, `_Close(peer)`, `_Poll(bufPtr, cap) → len`, `_StartVisibilityWatch()`, `_StartJsHeartbeat(peer, intervalMs)`. `negotiated:true, id:0/1`, `binaryType="arraybuffer"`. JS heartbeat 메시지는 N2 golden 벡터와 같은 바이트로 생성 |
| `Rtc/Browser/BrowserRtcDriver.cs` | `[DllImport("__Internal")]` 선언, `IRtcDriver` 구현, `#if UNITY_WEBGL && !UNITY_EDITOR` |
| `Rtc/Browser/BrowserVisibility.cs` | 가시성 이벤트를 `RtcEvent`로 전달(Poll) |

수용: JS→C# `dynCall` 0, 이벤트 큐 상한, `visibilitychange` 즉시 heartbeat(visible=0). 검증: V-N4.

### 5.5 N4 매칭·시그널링·링크 허브

| 파일 | 책임 | 계약 |
|---|---|---|
| `Network/Photon/PhotonRoomConfig.cs` | 호환 ID 문자열·`AppVersion`·`FixedRegion`·`RoomOptions`(설계 §3.3, `BroadcastPropsChangeToAll=true`), 방 속성 코덱(`v` string, `ep`·`hs`·`ph` `int` 박싱, `ep` `unchecked` 비트 보존), 설정 로더(Editor·Standalone 파일·인자 / WebGL `SemariDevConfig.jslib`, 없으면 `Failed` + 개발 로그, 화면에는 일반 문구) | E-N2, 설계 §7.3 |
| `Network/Photon/PhotonSignaling.cs` | `OpRaiseEvent` 101~105 송신(대상 1명, reliable, 캐시 없음), `IOnEventCallback` 수신 → `SignalCodec`·`SignalDeduper` → `P2PLinkHub` | allowlist 외 이벤트 송신 API 없음 |
| `Network/Photon/PhotonP2PSessionAdapter.cs` | `ISessionPort`·`ILobbyPort`·`ILevelFlowPort` 구현. `Photon.Realtime.LoadBalancingClient` 단독 소유(개정: 생성 시 `hs=0`·`ph=0` 자리표시 → CAS `hs` 0→Local → 서버 확정 후 `IsOpen=true`, `ph` 0→1→2→0 CAS, 각 5 s 미확정 = `Failed`, `hs` 최초 관측 후 변경 = `SessionEnded`, Photon 손실 단계 분리 = 설계 §6.5, Start 후 로스터 동결·최종 `LobbySnapshot`을 `LevelLoad` 직전 송신 = 설계 §6.7), `Service()`는 PlayerLoop 1곳(UniTask `PlayerLoopTiming.Update`). Create/Join/Leave(닫힌 방 생성 → `hs` 설정·`OnRoomPropertiesUpdate` 확정 → `IsOpen=true`, 참가자는 `hs`·`ep` 누락 시 나감), `ph` CAS, 레벨 세대 u16 소진 시 세션 종료·재매칭 안내, 로비 권위(`LobbyRoster`)를 `ctrl`로 동기화, `StartLevelAsync`/`RestartLevelAsync`/`ReturnToRoomAsync`(공용 씬 작업 플래그 + `LevelLoadBarrier`), 호스트 이탈 → `SessionEnded` | 기존 Port 시그니처 유지 |
| `P2P/Link/P2PLinkHub.cs` | (개정, 설계 §4·§6.6) 송신 scratch 복사·epoch stamp·Native 전용 seq 발급(Browser는 JS), 수신 epoch·gen·방향·발신자 검증 후 전달, LocalActor loopback 링, Snapshot `hostTick` 캐시 → C# heartbeat `simTick`, `PeerReady` 발행(Welcome 경계, Scoped가 reset), 수신 `Input.inputSeq` 큰 점프 Root 단독 추적(1 s 지속 → 재생성), 수신 `LevelState.phase`·전환 메시지 관측 → `SetRemoteHostSimulating`, `LinkStatus` 매핑(E-N7), Detached 판정(정상 멤버 상태 = 채널 open ∧ ≠Failed/Closed ∧ ≠Lost). `IRtcDriver` 단일 소유, 피어 테이블(actor↔handle↔attempt), 3 attempt·15 s, 단절 회복 = PeerConnection 재생성 2회·20 s(ICE restart API 미사용), 핸드셰이크(`PeerHandshake`), heartbeat(`HeartbeatMonitor`), 배압, `IGameChannel` 구현, `LinkStatus` 산출 | 설계 §6 |
| `P2P/Link/TurnDevCredentialSource.cs` | G-RELAY 승인 + 로컬 파일 존재 시에만 TURN 반환, 아니면 STUN만. credential 로그 금지 | 설계 §7.2 |

수용: AC-N-04~09, AC-N-12, AC-N-16, AC-N-17, AC-N-19, AC-N-20. 계약 테스트 소스(계정 불필요, 실행은 사용자 요청 시): 방 속성 코덱 왕복(`ep` 0xFFFFFFFF 비트 보존), CAS 순서·5 s 타임아웃, Photon 손실 결정표(설계 §6.5 행 전부), 설정 파서(없음·손상·필드 누락 → `Failed`), Hub stamp·seq 소유(Native만 기록), loopback, `LinkStatus` 매핑. 실패 처리: Photon 연결 실패·방 없음·가득 참 → `SessionResult.Failed`(기존 VM 문구 재사용), P2P 3 attempt 실패 → 방 나가기 + `LinkStatus.Failed` 표시.

### 5.6 N5a Core / N5b 레벨 복제 Adapters / N5c Presentation

- **N5a**: 인게임 계획 §5.4 표 전부(`AnimalTraits`·`AnimalCatalog`·`BoxSize`·`LevelSnapshot`·`LevelLoadContext`·`LevelRules`·`LevelRoster`·`ILevelStatePort`·`LevelSessionUseCase` + 테스트 6종) 그대로. 변경점 없음(Fusion 비의존이었음).
- **N5b** (인게임 계획 §5.5의 Fusion 파일을 아래로 대체):

| 신규 파일 | 대체 대상(인게임 §5.5) | 책임 |
|---|---|---|
| `Level/LevelNetSync.cs` | `SemariLevelDirector` | 씬 배치 MonoBehaviour, **호스트·클라이언트 모두** `LobbySnapshot` 슬롯으로 같은 3 동물을 `Instantiate`(엔티티 id 100+slot)하고 씬 배치 엔티티와 함께 등록 완료 후에만 `SceneReady`(id 충돌 → `SceneLoadFailed`), `[Inject] Construct(IGameChannel, ILobbyPort, ILevelFlowPort, LevelStateBridge)`, 주입 후 1회 `Bind`. 호스트: `LevelRoster.Load` → 동물 `Instantiate`·엔티티 id 부여, 틱 처리(입력 적용 → 물리는 Unity → `ExitZone` 집계 → `LevelRules.IsCleared`), 20 Hz 스냅숏·`LevelState` 송신. 클라이언트: 수신 적용, `SceneReady` 송신. `OnDestroy`에서 구독 해제 |
| `Level/NetEntity.cs` | `NetworkObject`+`NetworkRigidbody3D` | 엔티티 id(씬 배치는 빌더가 고정 id 부여, 동물은 100+slot), 호스트 `Rigidbody` / 클라이언트 kinematic + `ClientInterpolator` |
| `Level/ClientInterpolator.cs` | Fusion 보간 | 링 버퍼 8, 수신 시각 기준 100 ms 지연 보간(호스트 tick 시계 동기화 없음), teleport 플래그 시 즉시 이동 |
| `Level/AnimalMotor.cs` | `AnimalController` | 호스트에서 `InputFrame` 적용(clamp·에지 검출), 접지(NonAlloc), 점프 |
| `Level/HostInputBuffer.cs` | `GetInput` | `InputSequencer`(N2)로 actor별 `inputSeq` 순 적용, 200 ms 무입력 시 0 |
| `Level/InteractionResolver.cs`, `PushableBox.cs`, `RiderMount.cs`, `KeyItem.cs`, `KeyDoor.cs`, `ExitZone.cs`, `RespawnVolume.cs` | 동명 Fusion 버전 | 같은 규칙, `[Networked]` 대신 호스트 필드 → `LevelStateRecord` |
| `Level/LevelStateBridge.cs`, `LocalFollowCamera.cs`, `Level/AnimalProfile.cs`, `Input/SemariInputCollector.cs` | 동명 | `LevelStateBridge`는 RPC 대신 `ctrl` `RequestRestart/ReturnToRoom` 송신. 입력 수집은 30 Hz `InputFrame` 생성 |

- **N5b 연동(개정)**: `LevelNetSync`는 설계 §6.7대로 `LevelLoad` 수신 시점 최신 스냅숏의 3 슬롯을 고정하고 내부 `Stage=InLevel` 복사본으로만 `LevelRoster.Load`, `LevelBegin` 전 물리·입력 정지. Scoped 송신은 헤더 `epoch=0`·`seq=0` 자리표시(Hub stamp), 수신 검증은 Hub가 이미 수행(설계 §6.6). 입력 reset은 Scoped가 수행: `HostInputBuffer`는 `IGameChannel.PeerReady(actor)` 구독 → `InputSequencer.Reset(actor)`, 호스트 Root가 `LevelBegin`을 원격 `Broadcast` 후 `Send(LocalActor)` loopback 1회 적재 → `MessageReceived`로 받은 `LevelBegin`에서 `ResetAll`·시뮬 시작(Root는 loopback으로 중복 커밋하지 않음); `SemariInputCollector`는 `PeerReady(hs)`·`LevelBegin` 수신 시 `inputSeq=1`·누름 카운터 0. 구독은 생성 시·해제는 `Dispose`/`OnDestroy`(설계 §6.6).
- **N5c**: 인게임 계획 §5.6 `LevelHudViewModel/View` 그대로 + "호스트 일시정지"(`LinkStatus.HostPaused`, E-N7)·"연결 불안정" 오버레이 이벤트(`LinkStatusChanged` 구독), `Connected`는 "연결됨"으로만 표시(경로 미확인). `LobbyViewModel` 생성자에 `ILevelFlowPort` 추가, 슬롯별 `LinkStatus` 표시 이벤트 추가, `LobbyView` 텍스트 1줄.

### 5.7 N6 통합 (Integration Owner)

| 파일 | 변경 |
|---|---|
| `Composition/SemariRootLifetimeScope.cs` | Fusion 등록 삭제(롤백은 커밋 revert), `PhotonP2PSessionAdapter`를 `As<ISessionPort, ILobbyPort, ILevelFlowPort>()`, `P2PLinkHub`(Singleton, `As<IGameChannel>`), 드라이버 선택 `#if`(설계 §2.4), `TurnDevCredentialSource` |
| `Composition/SemariLobbyLifetimeScope.cs` | 변경 없음 예상(`LobbyViewModel`이 받는 `ILevelFlowPort`는 Root에서 해석) |
| `Composition/SemariLevelLifetimeScope.cs`(신규) | `LevelStateBridge`(Scoped, `As<ILevelStatePort>`), `LevelSessionUseCase`, `LevelHudViewModel`, `RegisterComponentInHierarchy<LevelHudView>()`, `RegisterComponentInHierarchy<LevelNetSync>()` |
| 공유 Core 본문 | `LobbyRoster.ReturnToLobby`, `SessionCoordinator.ReturnToRoom`, `SessionStateRelay`: `Stage==InLevel` 스냅숏은 **호스트가 `LevelBegin` 직후에만 생산**(AllSceneReady 이후)하므로 자동 진입 경로 불변 |
| `Prefabs/Animals/Semari_{Dog,Cat,Hamster}.prefab` | `Rigidbody`+`CapsuleCollider`+`NetEntity`+`AnimalMotor`(+고양이 `RiderMount`), NetworkObject 없음 |
| `Scenes/Semari_Level01.unity` + `AgentScripts/BuildSemariLevel01Scene.cs` | 인게임 계획 §5.7 지오메트리 그대로, 엔티티 id 고정 부여, `LevelNetSync`·`SemariLevelLifetimeScope`·HUD |
| E-N1·E-N3·E-N4·E-N5 | §3 |

수용: Root가 Scoped 타입 미참조, Fusion 등록 0(활성 경로 1개), `git status`로 허용 외 변경 0.

## 6. 인게임 계획 §3~§5 대체 대응표 (53요구 추적 유지)

| 인게임 계획 항목 | Fusion 전제 | 이 계획의 대체 | 영향 받는 AC |
|---|---|---|---|
| §3.1 권한(StateAuthority/InputAuthority) | `[Networked]`, `GetInput` | 호스트 권위 + `InputFrame`(state) + `LevelStateRecord`(ctrl) | AC-P1-02~08 |
| §3.2 수명 | Runner DDOL | `PhotonP2PSessionAdapter`·`P2PLinkHub` Root, `LevelNetSync` Scoped | AC-P1-17 |
| §3.3 주입·`Spawned` 순서 | 두 플래그 핸드셰이크 | 주입 1회 Bind(Fusion `Spawned` 없음) | AC-P1-17 |
| §3.5 Late join/이탈/재시작/로드 실패 | `OnPlayerLeft`, `runner.LoadScene` | Photon `IsOpen`·`ph`, `PeerLeft`, 로컬 씬 로드 + `LevelLoadBarrier` | AC-P1-10~15 |
| §3.6 방 복귀 | Fusion `LoadScene(Lobby)` | `ReturnToRoom(gen')`(ctrl) + 각자 로컬 로비 로드 + `LevelLoadBarrier` 로비 장벽 → 성공 시에만 `LobbyRoster.ReturnToLobby`·`ph=0`·`IsOpen=true` 커밋 → `LobbySnapshot(Stage=Lobby)` → `SessionCoordinator.ReturnToRoom()`. 레벨 로드 실패의 공통 복귀 경로로도 사용 | AC-P1-11, AC-N-13 |
| §3.7 세대 카운터 | `[Networked] LoadGeneration` | `LevelLoadBarrier` 예정/커밋/롤백, wire `gen` | AC-P1-02, 10 |
| §5.5 Fusion Adapters | `NetworkBehaviour` | §5.6 N5b 표 | AC-P1-03~09 |
| §5.9 V4 위빙 | 필요 | 불필요(삭제) | — |
| §6 E1·E2(Physics)·E-X1 | 필요 | 불필요, E-N1~E-N6로 대체 | — |
| §9 추적표 G-01~G-30, A-00~A-22 | — | **변경 없음**. 전송만 바뀌고 Phase·파일 역할·AC 연결 유지. G-02는 이 계획 AC-N-01로 강화 | 전부 |

## 7. 수용 조건 (전부 `not_run`)

| AC | 조건 | 설계 근거 |
|---|---|---|
| AC-N-01 | 조합 **WebGL×3(브라우저 호스트)**, WebGL×2+Windows, WebGL×2+macOS(Intel·Apple Silicon 각 1회), WebGL+Windows+macOS(호스트를 각 플랫폼으로 순환)에서 방 생성·코드 참가·동물 선택·준비·Start | X-01, X-02 |
| AC-N-02 | native↔browser가 같은 golden 바이트를 송수신(EditMode 벡터 + 실접속 로그 대조) | §4 |
| AC-N-03 | `Semari.Core`·`Semari.Presentation` asmdef에 Photon·Fusion·RTC 참조 0, Core `noEngineReferences: true`, Core에 SDP·ICE 문자열 타입 0 | §3.2 |
| AC-N-04 | Start 이후 Photon 송신 이벤트는 101~105·방 속성 `ph`만(코드 리뷰 + 이벤트 코드 카운터 로그). 입력·위치·스냅숏 Photon 전송 0 | §3.4 |
| AC-N-05 | 위조 Hello(actor·token·compat 불일치) → Reject, 링크 종료. 클라이언트는 `hs` 외 시그널 무시 | §6.2 |
| AC-N-06 | 직접 연결 불가 + relay 비활성 → 3 attempt(≤ 45 s) 후 "P2P 연결 실패" 안내, 예외 로그 0 | §6.3 |
| AC-N-07 | G-RELAY 승인 시 `ForceRelay` 개발 플래그로 relay 경유 연결 성공, `LinkStatus.Relayed` 표시. TURN 실패 시 Photon relay 경로 0 | §7 |
| AC-N-08 | 링크 일시 단절(네트워크 off 10 s) → PeerConnection 재생성(새 attempt) 성공·전체 재동기화 후 게임 계속, 20 s 초과 → 해당 클라이언트 이탈 처리 | §6.3 |
| AC-N-09 | close·attempt 교체 후 늦은 이벤트로 상태 변화 0(로그로 확인) | §6.3 |
| AC-N-10 | 브라우저 호스트 탭 30 s 비활성 → 클라이언트 "호스트 일시정지" 표시(`visible=0` 또는 `simTick` 2 s 정체), 복귀 후 재개. 60 s 초과 → 전원 로비. 클라이언트 탭 비활성 60 s 초과 → `Aborted` | X-AC5 |
| AC-N-11 | foreground 복귀 1 s 이내 `LevelState`·스냅숏 재동기화 | §6.3 |
| AC-N-12 | Start·Restart·ReturnToRoom 중복 요청 거절, 동시 Start(CAS) 1회만 성공 | §3.3 |
| AC-N-13 | 클라이언트 씬 로드 실패·20 s 타임아웃·엔티티 id 충돌 → 예정 세대 폐기(번호 재사용 0) + `Aborted(LoadFailed)` 표시 → 전원 방 복귀 장벽 → 로비, RetryCount 불변. 방 복귀 장벽 미응답 피어는 이탈 처리 | 설계 §5.4 |
| AC-N-14 | 인게임 계획 AC-P1-01~15를 P2P 경로로 전부 충족(탑승·열쇠·문·출구·retry·방 복귀·이탈·낙하·Late join 불가) | 인게임 §5.8 |
| AC-N-15 | 틱·`Update` 경로 할당 0, `async void` 0, 구독/해제 쌍, Unity Object `?.` 0, XML 헤더·`m_`·`func_`·한글 리전·`[ClassName]` 한글 로그 | Core 규칙 |
| AC-N-16 | AppId·TURN credential이 `Assets/**`·git·로그·StreamingAssets에 0 | §7.2 |
| AC-N-17 | 호환 ID 불일치 클라이언트: 다른 `AppVersion`이면 방 미발견, 같은 AppVersion·다른 Hello compat면 Reject | §3.3 |
| AC-N-18 | N6·N5c 커밋 revert 상태에서 컴파일 성공, `FusionSessionAdapter` 무수정, 현 로비 동작 경로 유지 | §1 |
| AC-N-19 | (개정) 레벨 커밋 후 Photon만 손실: P2P 정상 멤버 상태(HostPaused·Unstable 포함)면 게임 계속·게임 actor 불변·재연결/rejoin 시도 0, 다시하기 가능. 호스트 Detached 방 복귀 → 전원 오프라인 로비, 클라이언트 Detached 방 복귀 → 그 클라이언트만 슬롯 해제 후 `IsOpen=true`(Photon 인원 = 로비 인원). 레벨 커밋 전 Photon 손실 = 이탈 | 설계 §6.5 |
| AC-N-20 | (개정) `LinkStatus.Direct/Relayed`는 실제 선택 candidate pair 관측으로만 표시, 미관측은 `Connected`. 호스트 일시정지는 `HostPaused`로 표시되고 해제 시 직전 상태 복원 | 설계 §2.4·§6.6 |

## 8. 검증 계획 (실행은 사용자 요청 시에만 — 현재 전부 `not_run`)

| 단계 | 내용 | 증거 |
|---|---|---|
| V-N1 컴파일(구현 필수) | 각 Task 끝, `.agents/docs/onboarding/unity-cli.md` Editor 비의존 절차: ① 이 실행 루트 전용 상주 Editor가 identity 게이트(`unity status --format json` 물리 `project` exact match → `unity command editor_status --project-path <물리 절대 경로>` `status=ready`·`compiling=false`)를 통과하면 `unity command recompile --project-path <물리 절대 경로>` → `recompile_status` → `console`, ② 없으면 `ProjectVersion.txt`(6000.3.26f1) Editor 실행파일로 `-batchmode -nographics -quit -projectPath <물리 절대 경로> -logFile <경로>`, ③ 둘 다 불가면 `not_run`. WebGL 전용 코드(N3b·N6)는 같은 경로에 `-buildTarget WebGL` 스크립트 컴파일 1회 | 명령·exit·로그, `error CS` 0, Semari `warning CS` 0 |
| V-N2 EditMode | 하네스 "변경 관련 그룹만" 원칙: N2 변경 시 `Semari.Tests.EditMode`의 `P2P` 네임스페이스 그룹, N5a 변경 시 `AnimalCatalogTests`·`LevelRulesTests`·`LevelRosterTests`·`LevelSessionUseCaseTests`·`LobbyRosterReturnTests`·`SessionCoordinatorReturnTests`, N6 공유 Core 변경 시 기존 로비 테스트 포함 어셈블리 전체 1회. 실행 수단: 상주 Editor `unity command run_tests --project-path <물리 절대 경로>`(→ `test_status`) 또는 사용자 요청 시 `unity test` | NUnit XML·선정 이유 |
| V-N3 네이티브 산출물 | `lipo -info libdatachannel.dylib`(x86_64 arm64), DLL PE x64, 코드 서명·notarization 계획 기록 | 명령 로그 |
| V-N4 WebGL 브리지 | 개발 WebGL 빌드 + 로컬 HTTPS 서빙, 브라우저 2탭 링크·golden 메시지 | 콘솔 로그 |
| V-N5 3인 매트릭스 | AC-N-01 조합 × AC-N-14 시나리오 | 체크리스트·영상 |
| V-N6 강제 relay | `ForceRelay=true`(G-RELAY 후) | `LinkStatus.Relayed`, 사용량 대시보드 수치 |
| V-N7 측정 | RTT·입력→화면 지연·스냅숏 크기·대역폭(호스트 업로드 포함)·WebGL fps → §설계 5.2 제안값 조정, D-06 재결정 | 수치 표 |
| V-N8 탭·단절 | AC-N-08·10·11 | 로그 |
| V-N9 하네스 린트 | `bash .agents/scripts/lint/check-harness.sh --project-root .`, 기존 부채와 신규 구분 | 결과 |

## 9. 위험·미측정

| ID | 위험 | 영향 | 완화·승격 |
|---|---|---|---|
| R-01 | libdatachannel 네이티브 빌드·서명·notarization 경험 부재 | N3a·macOS 지연 | V-N3 조기 실행, 막히면 G-SDK 재결정(N-B 단기 + Intel 제외는 사용자 결정) |
| R-02 | IL2CPP AOT 콜백·스레드 경합 | 크래시 | static 콜백·풀 모델·handle 사전, Standalone Mono 우선 |
| R-03 | Photon WebSocket 리플렉션 stripping | WebGL 매칭 실패 | link.xml(E-N4), V-N4 |
| R-04 | relay 비활성 상태의 대칭 NAT·기업망 | 일부 사용자 접속 불가 | 명확 안내, G-RELAY, 출시 전 broker(G-LAUNCH) |
| R-05 | 브라우저 숨김 탭에서 Unity 루프 정지 | 브라우저 호스트 방 정지 | 설계 §6.3 정책(해결 보장 아님), 사용자 안내 문구 |
| R-06 | WebGL 호스트 업로드 대역폭(클라이언트 2명 × ~20 KB/s) | 저속 회선 지연 | 스냅숏 예산 고정, V-N7 측정 |
| R-07 | Realtime 무료 20 CCU는 비상용 | 출시 불가 | G-LAUNCH |
| R-08 | Metered Free 하드캡·지속성 미보장 | 개발 중 중단 | fail-closed, 대체 후보 coturn은 비용 승인 범위 |
| R-10 | (개정) 레벨 중 호스트 Photon 손실 시 TTL 0이라 방 복귀 불가 | 레벨 종료 후 전원 오프라인 로비 | 설계 §6.5로 수용·안내, TTL > 0은 유령 슬롯 대가로 비채택. 실측 `not_run` |
| R-11 | (개정) Photon License Terms 조항 로컬 사본 없음 | 출시 법무 | 사용자 확인(`unknown`), G-LAUNCH 전 |
| R-09 | 계획 수치(30/20 Hz, 100 ms, 15 s, 60 s) 미측정 | 조작감·오판 | V-N7 후 조정, 상수는 한 파일(`PhotonRoomConfig`·`LevelNetSync` 상수 리전)에 모음 |

## 10. 완료 보고 형식 (구현자)

변경 파일 목록, Task별 원문 목표·AC 대조, 허용 write scope 대비 실제 diff, V-N1 결과(명령·exit·로그), `not_run` 목록, 하네스 준수 한 줄(CLI 우선·오케스트레이션 채널·병렬 계획·트러블슈팅 기록), Inspector 연결 `func_` 메서드, 새 직렬화 필드, 이벤트 구독·해제 위치, 남은 위험.

승인 전에는 어떤 제품 코드·씬·프리팹·설정·패키지·바이너리도 변경하지 않는다.
