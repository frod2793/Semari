# Semari P2P 구현 보고 — N1 계약 고정 및 N2 Wire·프로토콜 순수 C# 구현

- 작성일: 2026-10-31 · 구현자: Antigravity (Orca worker, N1: `task_56e806763078` / `ctx_253743cee11f`, N2: `task_51bd37cee0c6` / `ctx_53469fee66eb`) · 조율 및 독립 정적 리뷰: Codex 메인
- 근거:
  - 상세 설계: [`docs/architecture/semari-p2p-design.md`](../architecture/semari-p2p-design.md) (§2.4 드라이버 경계, §3.2 기존 계약 호환, §3.4 시그널링, §4 공통 DataChannel wire 포맷, §5.2~§5.4 호스트 P2P 모델·입력·전환, §6.1~§6.3 수명·핸드셰이크·정책표)
  - P2P 실행 계획: [`docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md`](../superpowers/plans/2026-10-31-semari-p2p-implementation.md) (§5.1 N1 계약 고정, §5.2 N2 Wire·프로토콜, §7 수용 조건 `AC-N-02`~`AC-N-18`, §8 검증 계획 `V-N1`)
  - 인게임 실행 계획: [`docs/superpowers/plans/2026-10-30-semari-ingame-implementation.md`](../superpowers/plans/2026-10-30-semari-ingame-implementation.md) (§5.3 T1.0 계약, `D-04`, `AC-P1-10`)
- **현재 상태 (2026-11-01): 구현자 Codex 기본모델 지정 해소, 이번 커밋 문서 정리 진행; 전체 미완료.** 계획 Claude Opus·메인 독립 정적 리뷰를 유지한다. 기본 3인 로비·LevelEntry와 N1·N2(본 보고)·N3a Native 초기·N5a Core는 parent에 반영됐으나 HEAD 이후 미커밋이며 P2P 실플레이 연결은 미완료다. 2026-10-31 parent EditMode `97/97`은 과거 XML·로그 관측으로만 보존한다(import `.meta` 6개 생성으로 최종 `change_id` 권위 미확정, 이번 새 테스트 아님). N3b child 승인본·Native 후속 partial(CS1739 두 곳)·E-N7 등 확정 설계는 parent 코드 미반영이며 N4·N5b·N5c·N6·N7·Native SDK는 미완료다. 2026-10-31 Antigravity quota 중단은 과거 이력이며 현재 구현자 선택 대기는 해소됐다. Goal 도구 상태 변경을 주장하지 않는다. 실접속·relay·혼합 플랫폼·SDK 바이너리·Player Build `not_run`. [현재 parent 체크포인트와 다음 순서](2026-11-01-semari-development-status-and-next-steps.md), [재개 체크포인트](semari-p2p-resume-checkpoint.md) 참조.
- (N1·N2 당시 상태, 보존) N1 계약 고정(14개) 및 N2 Wire(8개)·Protocol(5개)·EditMode 테스트 소스(7개) 구현 · Unity 6000.3.26f1 배치 컴파일(`Semari.Adapters.dll` + `Semari.Tests.EditMode.dll`, `error CS` 0건) 및 메인 독립 정적 리뷰 최종 수용 완료
- 하네스 및 프로필: `.agents/AGENTS.md` 직접 전문 재독 적용, `.agents/config/project-profile.conf` **`confirmation_status=pending` 유지**(무변경). Core 규칙(`architecture-principles`, `naming-and-documentation`, `runtime-performance`, `unity-safety`), 온보딩(`unity-cli`, `unity-worktree-cli`, `agent-tooling`, `parallel-work`), Karpathy Guidelines, `test-driven-development`(테스트 실행 권한 `none`이므로 실행 없이 의미 있는 테스트 소스만 작성) 적용.

---

## 1. 원문 목표 및 N1·N2 승인 범위

- **N1 목표 (완료·수용)**: `2026-10-31-semari-p2p-implementation.md` §5.1의 선행 단계인 **N1 계약 고정**만 수행하여 후속 N2~N6 Task가 소비할 Core 도메인 DTO/열거형, Core 포트 인터페이스, Adapters P2P 드라이버·링크·와이어 계약을 고정하고 배치 컴파일을 검증한다.
- **N2 목표 (금회 구현)**: `2026-10-31-semari-p2p-implementation.md` §5.2의 **N2 Wire·프로토콜(순수 C#)** 전체와 대응하는 EditMode 테스트 소스 7종을 스텁·`NotImplementedException`·불필요한 추상화 없이 정확히 구현하고, `Semari.Tests.EditMode.asmdef`에 `"Semari.Adapters"` 참조 1항목만 추가(예외 E-N3의 N2 필요분)하여 프로덕션 어셈블리와 테스트 어셈블리의 Unity 배치 컴파일(`V-N1`)을 검증한다.
- **범위 경계**:
  - N1 계약(`IRtcDriver`, `IGameChannel`, `WireChannel`, `WireMessageType`, `ILevelFlowPort`, `ILevelStatePort`, `LevelSnapshot` 등)과 기존 `Core`, `Presentation`, `FusionSessionAdapter`, `SemariRunnerCallbacks`, `LobbyWireCodec`, `Semari.Adapters.asmdef`는 전혀 수정하지 않고 그대로 소비·재사용한다.
  - N2 프로덕션 코드는 `UnityEngine`, `Fusion`, Photon SDK, RTC 드라이버 구체 타입을 참조하지 않는 순수 C#으로 작성한다.
  - 사용자 확정 사항(`Photon AppId 아직 없음 — 연결 단계에서 설정`): 외부 계정·크레덴셜이 필요 없는 N2 공통 전송·프로토콜 구현만 수행하며 N3/N4/N5/N6는 구현하지 않는다.

---

## 2. 생성 및 수정 파일 목록 (정확한 허용 범위 대조)

### 2.1 N1 신규 C# 계약 파일 (14개 — 무변경 보존)

| 구분 | 파일 경로 | 주요 선언 | 설계·계획 근거 |
|---|---|---|---|
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/LinkStatus.cs` | `enum LinkStatus : byte { None=0, Connecting=1, Direct=2, Relayed=3, Unstable=4, Failed=5 }` | 설계 §3.2, 계획 §5.1 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/AnimalTraits.cs` | `readonly struct AnimalTraits` | 인게임 계획 §5.3 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/BoxSize.cs` | `enum BoxSize : byte { Small=0, Medium=1, Large=2 }` | 인게임 계획 §5.3·§5.4 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/LevelSnapshot.cs` | `enum LevelPhase : byte`, `enum AbortReason : byte`, `readonly struct LevelSnapshot` | 인게임 계획 §5.3 + 설계 §5.4·§6.3 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/LevelLoadContext.cs` | `readonly struct LevelLoadContext` | 인게임 계획 §3.7·§5.3 |
| Core Ports | `Assets/_Game/Semari/Scripts/Core/Ports/ILevelFlowPort.cs` | `interface ILevelFlowPort` | 설계 §3.2·§5.4, 계획 §5.1 |
| Core Ports | `Assets/_Game/Semari/Scripts/Core/Ports/ILevelStatePort.cs` | `interface ILevelStatePort` | 인게임 계획 §5.3, 계획 §5.1 |
| Adapters P2P Rtc | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcIceServer.cs` | `readonly struct RtcIceServer` | 설계 §2.4·§7.2, 계획 §5.1 |
| Adapters P2P Rtc | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcPeerConfig.cs` | `readonly struct RtcPeerConfig` | 설계 §2.4·§7.2, 계획 §5.1 |
| Adapters P2P Rtc | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcEvent.cs` | `enum RtcSdpKind`, `enum RtcPeerState`, `enum RtcEventKind`, `readonly struct RtcEvent` | 설계 §2.4, 계획 §5.1 |
| Adapters P2P Rtc | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/IRtcDriver.cs` | `interface IRtcDriver : IDisposable` | 설계 §2.4, 계획 §5.1 |
| Adapters P2P Link | `Assets/_Game/Semari/Scripts/Adapters/P2P/Link/IGameChannel.cs` | `delegate void GameMessageHandler`, `interface IGameChannel` | 설계 §6.1, 계획 §5.1 |
| Adapters P2P Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/WireChannel.cs` | `enum WireChannel : byte { Ctrl=0, Control=0, State=1 }` | 설계 §4, 계획 §5.1 |
| Adapters P2P Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/WireMessageType.cs` | `enum WireMessageType : byte` (`1~3`, `10~12`, `20~27`, `30~31`, `40~41`) | 설계 §4 표, 계획 §5.1 |

### 2.2 N2 신규 C# 프로덕션 파일 (13개: Wire 8개 + Protocol 5개)

| 구분 | 파일 경로 | 핵심 구현 및 바이트·정책 명세 | 설계·계획 근거 |
|---|---|---|---|
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/WireWriter.cs` | 고정 `byte[]` 버퍼 기반 LE 쓰기 `struct`, `Remaining` 비교로 정수 오버플로·경계 초과 시 무예외 `false` 및 `Position` 불변 보장 | 설계 §4, 계획 §5.2 |
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/WireReader.cs` | 고정 `byte[]` 버퍼 기반 LE 읽기 `struct`, `count < 0 \|\| count > Remaining` 검사로 `int.MaxValue` 오버플로 우회 차단, 무예외 `false` 및 `Position` 불변 | 설계 §4, 계획 §5.2 |
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/WireHeader.cs` | 10B 공통 헤더(`proto u8=1 \| type u8 \| epoch u32 \| gen u16 \| seq u16`), 정의된 18개 메시지 타입 검증, 빈 제어 패킷(`25`, `26`, `31`) 기록 헬퍼 | 설계 §4, 계획 §5.2 |
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/SequenceNumber.cs` | `u16` 시퀀스 번호 전용: `IsNewer(ushort a, ushort b)` (`d != 0 && d < 32768`, `65535 -> 0` wrap 안전), `ctrl`/`state` 채널별 독립 `u16` 송신 카운터 및 `state` latest-wins·`ctrl` 중복 거절 | 설계 §4, 계획 §5.2 |
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/InputFrame.cs` | **8B** 입력 프레임(`moveX i8 \| moveY i8 \| yaw u16 \| held u8 \| jumpCnt u8 \| interactCnt u8 \| dismountCnt u8`), 이동 벡터 길이 `<= 1` 클램프, `Input(40)` 패킷(10B 헤더 + `inputSeq u32` 4B + 최근 3프레임 24B = **38B**) | 설계 §4·§5.3, 계획 §5.2 |
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/EntityRecord.cs` | 29B 엔티티 레코드(`id u16 \| flags u8 \| pos 3×f32 \| rot 4×i16(/32767) \| vel 3×i16(cm/s)`), `NaN`/`Infinity` 및 `short.MinValue` 송수신 대칭 거절(`IsValid`), `Snapshot(41)` 패킷(최대 24엔티티 = 711B 상한) | 설계 §4, 계획 §5.2 |
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/LevelStateRecord.cs` | **13B 본문**(`phase u8(1) + door u8(1) + keyHolder i32(4) + exitMask u8(1) + retry u16(2) + abort u8(1) + riderOf[3] u8(3) = 13B`, 공통 헤더 10B 포함 **23B**), `LevelSnapshot` 상호 변환 | 설계 §4 표 합산 기준, 계획 §5.2 |
| Wire | `Assets/_Game/Semari/Scripts/Adapters/P2P/Wire/SignalCodec.cs` | `ver u8(1) \| epoch u32 \| attempt u16 \| seq u16 \| token u64 \| midLen u8 \| mid utf8 \| len u16 \| body`, 코드 `101~105`, `token`은 Offer(`101`)만 비영, `mid`는 Candidate(`103`)만 허용, 본문 16 KiB 상한, RFC 3629 무예외 UTF-8 검증(`IsValidUtf8`) | 설계 §3.4, 계획 §5.2 |
| Protocol | `Assets/_Game/Semari/Scripts/Adapters/P2P/Protocol/PeerHandshake.cs` | `Validate(helloActor, signalSender, token, expectedToken, compat, expectedCompat)` → `HandshakeResult`, `Hello(1)`/`Welcome(2)`/`Reject(3)` 패킷 코덱, `PeerParseErrorWindow`(10회/10초 초과 감지) | 설계 §4·§6.2, 계획 §5.2 |
| Protocol | `Assets/_Game/Semari/Scripts/Adapters/P2P/Protocol/LevelLoadBarrier.cs` | 단조 세대 발급(`maxIssued+1`), `committedGen`/`pendingGen` 분리, 3인 고정 배열 `SceneReady` 집계, 호스트(전원 Ready `IsComplete`) vs 클라이언트(`localActor` Ready) `LevelBegin`/`LobbyReturn` 커밋 분리, 20초 타임아웃(시계 주입), 실패 세대 폐기·재사용 금지·`CommittedRetryCount` 불변, `CanAcceptGameData`(`Playing`만) vs `CanAcceptLevelControlData`(`Playing`/`Cleared`/`Aborted`) 분리, `u16` 소진 시 wrap 금지 및 `IsGenerationExhausted` 신호 | 설계 §4·§5.4, 계획 §5.2 |
| Protocol | `Assets/_Game/Semari/Scripts/Adapters/P2P/Protocol/HeartbeatMonitor.cs` | C#/JS `Heartbeat(30)`(10B 본문, 총 20B) 코덱, `visible=0` 및 호스트 `simTick` 2초 정체 시 `HostPaused`, 레벨 전환(`SetRemoteHostSimulating` 상태 변경 시만 `simTick` 기준 초기화·동일 상태 재호출 멱등·`Lost` 타이머 보존), 3초 `Unstable` / 60초 C# 미수신 `Lost`(시계 주입) | 설계 §4·§6.3, 계획 §5.2 |
| Protocol | `Assets/_Game/Semari/Scripts/Adapters/P2P/Protocol/InputSequencer.cs` | actor별 `inputSeq u32` 순서 보장, 최근 3프레임 중복 1회 실행, `+90` 초과 점프 폐기, 초당 60메시지 레이트 리밋, 200ms 무입력 만료 시 미소비 큐 선제 폐기 및 `0` 반환, `u8` 누름 카운터 증가분 기반 프레임당 최대 1회 에지(과장된 `exactly-once` 보장 비주장 명시) | 설계 §5.2·§5.3, 계획 §5.2 |
| Protocol | `Assets/_Game/Semari/Scripts/Adapters/P2P/Protocol/SignalDeduper.cs` | `(attempt, seq)` 고정 링(64) 중복 제거·역순 수락, stale attempt 폐기, 새 attempt 시 이전 링/후보 초기화, 원격 SDP 전 최대 32개 Candidate 버퍼 및 빈 드레인 시 후보 보존, `attempt` `u16(65535)` 소진 시 wrap 금지(`AttemptExhausted`) | 설계 §3.4, 계획 §5.2 |

### 2.3 N2 신규 EditMode 테스트 소스 파일 (7개)

| 파일 경로 | 검증 명세 요약 |
|---|---|
| `Assets/_Game/Semari/Tests/EditMode/P2P/WireRoundTripTests.cs` | 18개 DataChannel 전 메시지 타입(`1~3`, `10~12`, `20~27`, `30~31`, `40~41`)과 `SignalCodec` 5종(`101~105`)의 독립 고정 골든 바이트 리터럴 대조 및 왕복 복원, `WireReader`/`WireWriter` `int.MaxValue`/음수/초과 길이 오버플로 무예외 방어 및 `Position` 불변, `EntityRecord` `short.MinValue`/`NaN` 송수신 대칭 거절, `SignalCodec` `token`/`mid`/16KiB/잘림/잘못된 UTF-8 검증 |
| `Assets/_Game/Semari/Tests/EditMode/P2P/SequenceNumberTests.cs` | `IsNewer` 동일값 `false`, `65535 -> 0` wrap, 반링(`32767` vs `32768`) 경계, `ctrl`/`state` 채널 독립 카운터 및 `state` latest-wins 검증 |
| `Assets/_Game/Semari/Tests/EditMode/P2P/InputSequencerTests.cs` | 최근 3프레임 중복 수신 시 버튼 에지 1회 실행, 4프레임 이상 손실 구간 복수 누름 및 `u8` wrap 시 프레임당 최대 1회 제한, 201ms 경과 시 미소비 3프레임 큐 폐기 및 `0`/버튼 없음 반환, 오래된 seq·`+91` 점프·초당 60메시지 초과 거절 검증 |
| `Assets/_Game/Semari/Tests/EditMode/P2P/PeerHandshakeTests.cs` | `actor`/`signalSender`·`token`·`compat` 일치 시 `Accept`, 개별 불일치 및 `0` 값 `Reject`, `PeerParseErrorWindow` 10초 내 11번째 오류 초과 감지 및 만료 검증 |
| `Assets/_Game/Semari/Tests/EditMode/P2P/LevelLoadBarrierTests.cs` | 호스트 전원(3명) Ready vs 클라이언트 로컬(`localActor`) Ready 커밋 분리 및 미준비 조기 커밋 거절, 중복 `LevelBegin`/`LobbyReturn` 멱등, 20초 타임아웃·`SceneLoadFailed` 시 실패 세대 재사용 금지 및 `CommittedRetryCount` 불변, 시뮬레이션 데이터(`Playing`만) vs 제어 데이터(`Playing`/`Cleared`/`Aborted`) 게이트 분리, `u16(65535)` 소진 시 wrap 금지(`GenerationExhausted`) 검증 |
| `Assets/_Game/Semari/Tests/EditMode/P2P/HeartbeatMonitorTests.cs` | 호스트 `simTick` 2초 정체 시 `HostPaused`(동일 `SetRemoteHostSimulating(true)` 반복 호출에도 정체 타이머 유지) 및 `simTick` 증가 시 `Healthy` 복귀, JS `visible=0` 즉시 `HostPaused` 및 C# 60초 부재 시 `Lost`, 레벨 재로드(`1000 -> Loading -> Playing -> 0,1,2`) 시 `Healthy` 유지 및 `Lost` 타이머 보존 검증 |
| `Assets/_Game/Semari/Tests/EditMode/P2P/SignalDeduperTests.cs` | 동일 attempt 내 역순 수락·중복 거절, stale attempt 거절, 새 attempt 시 초기화, 원격 SDP 전 최대 32개 Candidate 버퍼링 및 33번째 거절, 빈 `Span.Empty` 드레인 호출 시 32개 후보 보존 후 전체 드레인 순서/개수 일치, `attempt` `65535` 소진 시 wrap 금지(`AttemptExhausted`) 검증 |

### 2.4 허용된 기존 파일 수정 및 신규 메타데이터

- `Assets/_Game/Semari/Tests/EditMode/Semari.Tests.EditMode.asmdef`: 예외 `E-N3`의 N2 필요 일부로 `references`에 `"Semari.Adapters"` 한 항목만 추가(기존 참조 및 속성 전부 보존, 프로덕션 `Semari.Adapters.asmdef` 무변경).
- `docs/architecture/semari-p2p-design.md` (§4 세대 구분 1단락): 클리어/중단 이후 다시하기·방 복귀 제어 메시지(`D-04`, `AC-P1-10`)가 `Playing` 전용 게이트에 막히지 않도록, 실시간 시뮬레이션 데이터(`Input`·`Snapshot`)는 `Phase == Playing`에서만 수락하고 레벨 종료/재시작 제어 데이터(`LevelState`·`RequestRestart`·`RequestReturnToRoom`·`ResyncRequest`)는 `Playing`·`Cleared`·`Aborted` 3개 Phase에서 수락한다는 설명 1단락만 명확화(메인 지시 `msg_ae35fd962ec2`).
- 신규 폴더 `.meta` (N2 2개):
  - `Assets/_Game/Semari/Scripts/Adapters/P2P/Protocol.meta`
  - `Assets/_Game/Semari/Tests/EditMode/P2P.meta`
- 신규 스크립트 `.cs.meta` (N2 20개): Wire 8개 + Protocol 5개 + Tests 7개 `.cs.meta` (Unity 6000.3.26f1 배치 임포트로 생성).

---

## 3. 설계 요구·모호성 정정 및 기술적 한계 기록

1. **`LevelStateRecord` 와이어 크기 확정 (설계 합산 13B / 패킷 23B)**:
   - 설계 §4 표의 필드(`phase u8(1) + door u8(1) + keyHolder i32(4) + exitMask u8(1) + retry u16(2) + abort u8(1) + riderOf[3] u8(3)`) 실제 합산은 **13바이트**(공통 헤더 10B 포함 **23바이트**)이므로 추정치 없이 13B/23B로 고정했다(`msg_7f175ae8a623`).
2. **시뮬레이션 데이터 vs 레벨 제어 데이터 Phase 게이트 분리 (계획 모호성 정정)**:
   - 설계 §4 원문의 "일반 레벨 데이터는 `gen == committedGen`만 수락"과 "일반 게임 데이터는 `committedGen && Playing`만"을 모든 제어 메시지에 일괄 적용하면, `LevelPhase.Cleared` 또는 `LevelPhase.Aborted` 상태에서 클라이언트의 다시하기 요청(`RequestRestart`), 방 복귀 요청(`RequestReturnToRoom`), 재동기화(`ResyncRequest`) 및 호스트의 종료 `LevelState` 전파(`D-04`, `AC-P1-10`)가 차단되는 충돌이 발생한다.
   - 이에 따라 `LevelLoadBarrier.CanAcceptGameData(ushort messageGeneration, LevelPhase currentPhase)`는 `Input(40)`·`Snapshot(41)` 시뮬레이션 데이터 전용(`currentPhase == LevelPhase.Playing` 필수, 기본 인자 없음)으로 두고, `LevelLoadBarrier.CanAcceptLevelControlData(ushort messageGeneration, LevelPhase currentPhase)`를 분리하여 동일 `committedGen`(진행 중 `pendingGen` 없음)일 때 `Playing`·`Cleared`·`Aborted` 3개 Phase에서 제어 메시지를 수락하도록 정정했다(`msg_ae35fd962ec2`).
3. **기술적 한계 명시 (과장 금지)**:
   - `InputSequencer`: 비신뢰(`ordered=false, maxRetransmits=0`) `state` 채널에서 최근 3프레임 중복 전송으로 1~2프레임 손실은 복원하지만, 연속 4프레임 이상 손실 구간에 여러 번 눌린 버튼 입력은 `u8` 카운터 증가분(`delta > 0`)을 통해 **프레임당 최대 1회 에지**로만 실행되므로 누름 병합(누락)이나 반영 지연이 발생할 수 있으며 `exactly-once` 전달을 보장하지 않는다.
   - `SignalCodec`: SDP 및 ICE Candidate 문자열의 UTF-8 인코딩/디코딩과 `byte[]` 생성은 매칭·재연결 시점의 저빈도 시그널링 경로에서만 수행되며, 프레임/틱 경로(`InputFrame`, `EntityRecord`, `LevelStateRecord`, `WireHeader`, `WireWriter`, `WireReader`)는 코드상 사전 할당 고정 버퍼 기반 할당 회피·무박싱·비-LINQ 구조로 작성되었다(런타임 GC/성능 실측은 `V-N7` `not_run`으로 구분).
   - `SignalDeduper` 및 `LevelLoadBarrier`: `attempt`와 `levelGeneration` 모두 `u16(1..65535)` 단조 증가만 허용하며 `65535` 소진 시 `0`으로 wrap-around하지 않고 `IsAttemptExhausted` / `IsGenerationExhausted`를 통해 링크/세션 종료 및 방 재매칭을 유도한다.

---

## 4. 컴파일 확인 증거 (V-N1)

- **실행 루트 및 물리 경로**: `normal_checkout` (`main_checkout`, 브랜치 `dev`), `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`
- **Scratch Baseline 경로 (무관 dirty 보존 독립 대조용)**:
  - N2 작업 전 스냅샷: `/Users/woodenshield/.gemini/antigravity-cli/brain/bec79366-c2f3-472a-aaa5-6819fe3876ed/scratch/n2-pre-baseline.json`
  - N1 작업 전 스냅샷: `/Users/woodenshield/.gemini/antigravity-cli/brain/bec79366-c2f3-472a-aaa5-6819fe3876ed/scratch/n1-pre-baseline.json`
- **Editor 의존 여부**: `비의존: 순수 C# Wire·Protocol·EditMode 테스트 파일 추가 및 테스트 asmdef 참조 1줄 추가만 수행하며 scene/prefab/asset/직렬화 표면 변경 없음`
- **Unity 버전 및 Editor 상태**: `6000.3.26f1` (`ProjectSettings/ProjectVersion.txt`), `unity status --format json` 및 프로세스 확인 결과 대상 물리 경로 인스턴스 0건(타 프로젝트 `Rabbit_Rush` Editor 3개만 실행 중, 격리 보존), `background: editor_unavailable`, Pipeline `pid`/`port`/`editor_status` = `N/A`
- **N2 실행 명령**:
  ```bash
  /Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app/Contents/MacOS/Unity \
    -batchmode -nographics -quit \
    -projectPath /Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot \
    -logFile /tmp/semari-p2p-n2-compile.log
  ```
- **N2 실행 결과**:
  - 종료 코드: `0` (`Batchmode quit successfully invoked - shutting down!`, `Exiting batchmode successfully now!`)
  - 프로덕션 및 테스트 어셈블리 컴파일 포함 확인:
    - `[1321/1333 0s] Csc Library/Bee/artifacts/1900b0aE.dag/Semari.Adapters.dll (+2 others)`
    - `[1323/1333 0s] Csc Library/Bee/artifacts/1900b0aE.dag/Semari.Tests.EditMode.dll (+2 others)`
    - `*** Tundra build success (0.95 seconds), 10 items updated, 1333 evaluated`
  - 컴파일 오류/경고: `error CS` **0건**, Semari 관련 `warning CS` **0건**
  - 로그 경로: `/tmp/semari-p2p-n2-compile.log` (N1 컴파일 로그: `/tmp/semari-p2p-n1-compile.log`)

---

## 5. 구현 완료 안내 및 하네스 핵심 규칙 준수

- **Inspector 연결 `func_` 버튼 메서드**: 없음 (`N/A` — N1/N2 순수 C# 계층)
- **새로 할당해야 하는 직렬화 필드**: 없음 (`N/A`)
- **이벤트 구독·해제 위치**: 없음 (`N/A` — N2는 순수 코덱·상태 머신·판정기로 이벤트 구독을 보유하지 않으며, 후속 N4/N5b/N5c에서 구독·해제 쌍 구현)
- **하네스 핵심 규칙 준수 여부**: `.agents/AGENTS.md` 전문 재독, `project-profile.conf`(`pending`) 유지, Unity CLI(`unity status`·배치 컴파일) 우선 실행, Orca 오케스트레이션 채널 통신, 병렬 우선 DAG의 N2 최소 범위 구현, scratch baseline 대비 무관 파일 변경 0건 보존을 모두 준수함.

---

## 6. 미실행 검증 (`not_run`) 및 남은 단계·게이트·위험

### 6.1 미실행 검증 (`not_run`)
- `V-N1` WebGL 타깃 스크립트 컴파일 (`N3b`·`N6` 단계 대상): `not_run`
- `V-N2` EditMode 단위 테스트 실행 (N2 당시 `not_run`) → 이후 parent 초기 통합에서 `Semari.Tests.EditMode` `97/97` 관측(N2 29건 포함, [통합 검증 §4](semari-p2p-integration-verification.md)). pre/post 입력 차이로 최종 `change_id` 권위는 미확정.
- `V-N3` 네이티브 플러그인 바이너리 아키텍처 확인 (`lipo -info` 등): `not_run`
- `V-N4` WebGL `.jslib` 브리지 로컬 브라우저 검증: `not_run`
- `V-N5` 3인 플랫폼 매트릭스 실접속 검증 (`AC-N-01`~`AC-N-18`, `AC-P1-01`~`AC-P1-20`): `not_run`
- `V-N6` TURN 강제 relay 검증: `not_run`
- `V-N7` RTT·지연·스냅숏 크기·대역폭·WebGL FPS 실측: `not_run`
- `V-N8` 브라우저 탭 비활성·링크 단절 재생성 검증: `not_run`
- `V-N9` 하네스 정적 린트(`check-harness.sh`) 및 Player Build / 외부 CI: `not_run`

### 6.2 남은 단계 (N3~N7) 및 선행 게이트
- **후속 구현 단계**:
  - `N3a`: `LibDataChannelApi` + `NativeRtcDriver` + `RtcEventQueue`
  - `N3b`: `SemariRtc.jslib` + `BrowserRtcDriver` + `BrowserVisibility`
  - `N4`: `PhotonRoomConfig` + `PhotonSignaling` + `PhotonP2PSessionAdapter` + `P2PLinkHub` + `TurnDevCredentialSource` (사용자 Photon Realtime AppId 설정 단계 `G-ACC`)
  - `N5a`: Core 레벨 도메인 규칙·카탈로그·Roster·UseCase (`AnimalCatalog`, `LevelRules`, `LevelRoster`, `LevelSessionUseCase`) + EditMode 테스트 소스
  - `N5b`: P2P 레벨 복제 Adapters (`LevelNetSync`, `NetEntity`, `ClientInterpolator`, `AnimalMotor`, `HostInputBuffer`, 상호작용/장치/카메라/입력)
  - `N5c`: `LevelHudViewModel/View` 및 `LobbyViewModel/View` 링크 상태 표시
  - `N6`: Integration Owner 통합 (`SemariRootLifetimeScope`, `SemariLevelLifetimeScope`, 공유 Core 복귀 메서드, 동물 프리팹, `Semari_Level01` 씬·빌더, 예외 E-N1~E-N5)
  - `N7`: 사용자 요청 범위 검증 실행

- **후속 N4/N5b 통합 소비 계약 및 남은 통합 위험**:
  - `LevelLoadBarrier.TryCommitClientLobbyReturn` 소비 계약: 클라이언트는 로컬 `SceneReady` 기록 직후 단독으로 커밋을 호출하지 않고, 호스트가 점유 슬롯 전원의 `SceneReady`를 수집한 뒤 방송하는 확정 `LobbySnapshot`을 수신한 시점에 호출해야 한다(후속 `N4` `PhotonP2PSessionAdapter` 연동 사항).
  - `InputSequencer` 스트림 초기화 및 대량 손실 복구 계약: 입력 스트림의 1-based `inputSeq`(`u32`)와 버튼 누름 카운터(`u8`)는 새 레벨 스트림 시작 및 피어 재연결 시 송신 측과 수신 측(`ResetActor` / `ResetAll`)이 반드시 함께 초기화해야 하며, `+90` 초과 손실/점프 발생 시의 재동기화·복구 연동은 후속 `N4`/`N5b` 통합 단계에서 처리한다.

---

## 7. 메인 독립 정적 리뷰 및 반영 이력

- **N1 메인 독립 정적 리뷰 (최종 수용 완료)**:
  - `ILevelFlowPort.RestartLevelAsync` XML 주석에 실패 시 예정 세대 폐기(번호 재사용 금지) 및 확정 `RetryCount` 불변 유지 명시(`msg_583ee2b4bd6d`) → 반영 및 최종 수용 완료.
- **N2 메인 독립 정적 리뷰 (사전 리뷰 7건 및 추가 지적 반영 · 최종 수용 완료)**:
  1. `WireReader`/`WireWriter` 가변·고정 길이 경계 검사에서 `m_position + count` 정수 오버플로(`int.MaxValue`) 가능성 지적(`msg_4b5753bd7e29`) → 모든 읽기/쓰기 길이 검사를 `count < 0 || count > Remaining` 방식으로 통일하고 `WireRoundTripTests`에 `int.MaxValue`/음수/초과 길이 위치 불변·무예외 명세 추가.
  2. `EntityRecord`의 `short.MinValue` 거절이 `TryRead`에만 있고 `TryWrite`에는 없던 비대칭 지적(`msg_6308467cbcae`) → `EntityRecord.IsValid()`로 `TryWrite`/`TryWriteSnapshotPacket`/`TryRead` 모두 대칭 거절하도록 통일하고 테스트 추가.
  3. `HeartbeatMonitor.SetRemoteHostSimulating`에서 레벨 재로드(`Loading -> Playing`) 시 이전 레벨의 높은 `simTick`(예: 1000) 때문에 새 레벨 `simTick=0`이 2초 후 `HostPaused`로 오판되는 문제 및 동일 상태(`true -> true`) 재호출 시 정체 타이머 리셋 문제 지적(`msg_972d90675ac2`, `msg_85111c82400a`) → 실제 상태 전환(`entry.IsSimulatingLevel != isSimulatingLevel`)일 때만 `HasReceivedCSharpTick`/`LastSimTick`/`LastSimTickAdvanceTimeSeconds`를 초기화(C# `Lost` 타이머 보존)하고 동일 상태 호출은 멱등(no-op)으로 유지하도록 수정 및 테스트 추가.
  4. `LevelLoadBarrier`의 호스트/클라이언트 `LevelBegin`·`LobbyReturn` Ready 조건 구분 지적(`msg_98d69ef94fee`) → 호스트 경로(`TryCommitLevelBegin`, `TryCommitLobbyReturn`)는 점유 슬롯 전원 `IsComplete`를 강제하고, 클라이언트 경로(`TryCommitClientLevelBegin`, `TryCommitClientLobbyReturn`)는 `localActor`의 현재 `pendingGen` 로컬 `SceneReady` 기록을 필수로 요구하도록 분리 및 테스트 추가.
  5. `InputSequencer.DequeueOrGetCurrentStep`에서 200ms 만료 검사가 큐 소비 뒤에 있어 만료 후에도 미소비 프레임이 실행되는 문제 지적(`msg_98d69ef94fee`) → 200ms 만료 검사를 큐 소비보다 먼저 수행하여 만료 시 미소비 큐를 즉시 비우고 `ProcessedInputStep.Zero`를 반환하도록 수정 및 201ms 경과 테스트 추가.
  6. `SignalDeduper.MarkRemoteDescriptionSetAndDrainCandidates`에 빈 `destination`(`Span.Empty`) 전달 시 후보가 지워지는 문제 지적(`msg_98d69ef94fee`) → `destination.Length == 0 || m_candidateCount == 0`일 때 기존 후보를 보존하고 `0`을 반환하도록 수정 및 빈 드레인→전체 드레인 보존 테스트 추가.
  7. 클리어/중단 후 다시하기·방 복귀 제어 메시지(`D-04`, `AC-P1-10`)와 `Playing` 전용 게이트 충돌 정정 및 18개 전 와이어 타입 고정 골든 바이트 리터럴 대조 보완(`msg_ae35fd962ec2`, `msg_d16ef5086a89`, `msg_21283b24ab2d`) → `CanAcceptGameData`(`Playing` 및 `m_isPlaying` 필수, 기본 인자 없음)와 `CanAcceptLevelControlData`(`Playing`·`Cleared`·`Aborted`, 재시작 장벽 실패 `AbortPendingBarrier()`로 `m_isPlaying=false`가 된 `Aborted` 상태에서도 직전 `committedGen != 0`이면 제어 메시지 수락)를 분리, `semari-p2p-design.md` §4 1단락 갱신, `WireRoundTripTests`에 18개 DataChannel 전 타입 및 `SignalCodec` 5종의 고정 골든 바이트 배열 대조 완성.
  8. 최종 검수 결론: N2 프로덕션 코드 13개, EditMode 테스트 소스 7개, `Semari.Tests.EditMode.asmdef` 참조 1항목 추가 및 Unity 6000.3.26f1 배치 컴파일(`error CS` 0, `warning CS` 0, `Tests` RSP 7파일 포함) 결과를 메인이 직접 재검수하여 최종 수용함.
