# Semari P2P N4 G-ACC-CODE 및 공유 Core 복귀 — 2026-11-01

작업 `task_4ceb66183ed9` / `ctx_275a94225803`. 원문 목표는 기존 승인 Semari P2P 계획의 **N4 G-ACC-CODE 구현과 공유 Core 복귀 연동**이다. Codex 현재 기본모델·강도의 parent 단일 Integration Owner가 구현하고, 메인은 독립 정적 리뷰한다. N3 수용 후 시작했으며 N5b/N5c/N6/N7 전체 완료로 해석하지 않는다. 53개 요구, WebGL·Windows·macOS 혼합 3인, 브라우저 host, Photon 무료 매칭·시그널 전용, WebRTC P2P 실게임 경로와 조건 확인된 무료 TURN 원칙을 보존한다.

실행 root는 `normal_checkout`, `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, `dev`, HEAD `5b1dc698a4454651601c272ae255b4d8f47d9549`다. `ProjectVersion.txt=6000.3.26f1`, profile `confirmation_status=pending`을 보존했다. Editor 비의존 C#/jslib/asmdef/link.xml 변경이며 scene/prefab/직렬화 asset은 수정하지 않았다. 대상 Editor 없음(`background:editor_unavailable`), 상주 identity/pid/port 및 autotick=N/A다. 매 배치 직전 `unity status`로 다른 프로젝트 Editor 3개를 확인하고 대상 동일 물리 root·설치 6000.3.26f1·timeout 180초·동시 상한 4개를 준수했다. 다른 Editor는 조작하지 않았다. Pipeline 0.9.1-exp.1, updateAvailable=false, 전역 설치·모듈 설치 0.

## 1. 원문 요구 → 파일 → 실제 동작

| 요구 묶음 | 허용 파일 | 구현 동작 |
|---|---|---|
| 독립 Photon Realtime 설정·방 계약 | `Adapters/Network/Photon/PhotonRoomConfig.cs`, `PhotonRoomPolicy.cs`, `Semari.Adapters.asmdef`, `link.xml` | 설치 public SDK 4.1.8.23의 LoadBalancingClient(ClientType=Realtime), 신규 AppSettings, AppIdRealtime·kr·AppVersion 코드 주입. 비추적 외부 JSON/명시 인자 또는 window 전용 브리지만 사용. 미설정·손상은 일반 Failed와 값 없는 한국어 개발 로그. Fusion 자산/AppId 대체 없음. v string, ep/hs/ph int, unsigned epoch bit 보존. 3인·비공개·닫힘·TTL0·EmptyRoomTTL0·Cleanup true·PublishUserId false·BroadcastPropsChangeToAll true. hs=0→local 및 ph=0→1→2→0은 기대 int 값 CAS, 서버 확정 전 성공/개방 없음, 각 5초 제한. 최초 host identity 변경은 종료, Master 승격 없음 |
| signaling 보안·범위 | `PhotonSignaling.cs`, SessionAdapter의 유일 OpRaiseEvent 경계 | 이벤트 101~105만 reliable·상대 1명·무캐시. Sender/현재 방 멤버십/host/epoch/attempt 검증, 기존 SignalCodec·SignalDeduper 재사용. Offer crypto nonzero token, 나머지 token 0. 32 후보 버퍼와 description 적용 요청 이후 drain, 중복·stale 방어. Photon 게임/로비 슬롯 바이트 전송 API 없음 |
| 단일 RTC·게임 채널·백프레셔 | `Adapters/P2P/Link/P2PLinkHub.cs`, `FakeRtcDriver.cs`, `P2PLinkHubTests.cs` | 드라이버 단일 소유·star 원격 최대 2명, 양 채널 open 후 Hello/Welcome/Reject·actor/token/compat 검증, attempt당 PeerReady 1회. 초기 3×15초, half-open 5초, Disconnected 5초 후 최대 2회/20초 회복, Detached 재협상 금지. poll 128·loopback 8 고정 상한, payload 복사·고정 scratch·재진입 차단. 양 빌드 epoch stamp, Native Hub만 seq 증가, Browser는 JS 전체 seq 소유. 수신 epoch/gen/channel/direction/sender/size/seq 검사, state 1100B·32KiB 배압, ctrl 16KiB·256KiB 3초 실패, parse 10회/10초 초과 실패 |
| heartbeat·상태·세대 | 같은 Hub 및 기존 Protocol/Wire 실 API | Root LevelLoadBarrier 한 개만 세대 소유. SnapshotSend 진입 시 drop 전 hostTick 캐시, heartbeat simTick 반영. Load/Begin/Return/LevelState 관측으로 host simulation 상태 추적. PeerReady/LevelBegin에서 Root input sequence 추적 reset, 90 초과 jump 1초 지속 시 재생성(Scoped InputSequencer 참조 없음). 실제 selected pair unknown=Connected7/direct2/relay3, HostPaused6 우선·해제 복원, Unstable 3초/Lost 60초 |
| 실제 세션·로비·씬 전환 | `PhotonP2PSessionAdapter.cs`, 기존 LobbyWireCodec 호출 | ISessionPort/ILobbyPort/ILevelFlowPort/IDisposable 구현. UniTask Update 단일 Service 소유, 취소·구독 해제·중복 종료·stale session fence. Create/Join/Leave/Select/Ready/Start/Restart/Return 코드 구현. Start CAS 확정→로스터 동결→최종 Starting Snapshot→LevelLoad, LevelBegin 커밋 후만 InLevel Snapshot. host LevelBegin Broadcast 후 명시 LocalActor Send 1회, host loopback 재커밋 없음. 레벨 SceneReady는 동물 등록 완료를 아는 Scoped 송신에만 의존; Root fake Ready 없음. 로비 load 완료만 Root Ready 허용. 실패 generation 재사용 0, retry는 성공 커밋 후 증가, 단조 generation 소진 시 종료 |
| Photon 손실·방 복귀·슬롯 | SessionAdapter, RoomPolicy | 커밋 전 이탈, 커밋 후 링크 정상 시 Detached(HostPaused/Unstable도 건강한 링크), TTL0/rejoin0, 게임 actor 보존. Detached host 방 복귀는 전원 종료, Detached client 먼저 제거 후 로비 barrier/CAS/방 개방. host 퇴장 시 종료. P2P 영구 탈락 후 새 Photon 참가 때 기존 Photon 잔존 actor를 로스터에 재삽입하지 않음. 기존 생존 gameActors와 새 참가자만 반영 |
| 공유 Core 복귀 | `Core/Domain/LobbyRoster.cs`, `Core/UseCases/SessionCoordinator.cs`, `SessionStateRelay.cs`, 관련 Core 테스트 3개 | ReturnToLobby는 InLevel에서만 준비 해제·슬롯/동물 보존·revision 증가, 반복 무변경. ReturnToRoom은 InLevel&&!transitioning일 때 InRoom, 멱등. Relay의 Lobby 수신은 ReturnToRoom, 기존 InLevel 자동 진입 유지 |
| 무료 TURN 및 개발 웹 설정 | `TurnDevCredentialSource.cs`, `SemariDevConfig.jslib`, `AgentScripts/VerifySemariDevConfig.cjs` | 사용자 무료 범위 확인과 외부 개발 설정이 모두 있을 때만 TURN. 현재 승인/credentials 없음 → 파일도 읽지 않고 기본 STUN 1개만 사용. 명시 주입된 ICE 설정은 보존. window.SemariDevConfig만 UTF8 복사·상한/작은 버퍼/손상/순환 객체 fail closed. query/hash/storage/StreamingAssets/자격 로그 사용 0 |

`Semari.Adapters.asmdef`에는 E-N3의 PhotonRealtime·Unity.InputSystem 참조만 추가하고 Fusion.Unity는 보존했다. 테스트는 public BCL 정책 API와 SDK 객체 reflection을 사용해 E-N3 밖 테스트 SDK 참조 확장이 필요 없었고, Tests asmdef는 변경하지 않았다. TestDoubles 폴더가 실제 없음을 확인해 메인 ask 수용으로 기존 더블들과 같은 `Tests/EditMode/FakeRtcDriver.cs` 경로를 사용했다. 기존 FusionSessionAdapter·SemariRunnerCallbacks·LobbyWireCodec은 읽기/호출만 했으며 수정하지 않았다.

## 2. 수명·통합 및 메인 리뷰 반영

| 경계 | 결정·근거 |
|---|---|
| Root 수명 | Hub/driver는 Root 객체를 유지한다. ConfigureSession/ResetSession으로 actor·epoch·장벽·sequence·큐만 재설정한다. Leave는 driver를 Dispose하지 않고 최종 Root Dispose에서만 해제한다. 새 RootTick 루프를 더하지 않고 SessionAdapter.ServiceLoop 한 곳이 Service/Hub.Poll/만료를 소유한다 |
| 시작 실패 복구 | ph=1 LevelLoad 실패는 Aborted(LoadFailed)→실패 세대 폐기→새 Lobby barrier→별도 ph1→0 CAS 서버 확정→로스터 Lobby/준비 해제→방 개방이다. 가짜 ph2나 곧바로 오프라인 종료로 대체하지 않았다. ph2 커밋 CAS 중 실패는 recoveryRequested로 직렬화한다 |
| Detached host 속성 | 커밋 후 이미 확정된 동일 host/epoch에 한해 signaling Detached 이후 host membership absence를 허용한다. 최초 미확정 host 부재나 hs/epoch 변경은 여전히 실패한다 |
| N5b 요청 소유 | ctrl RequestRestart25/RequestReturnToRoom26 실행은 Scoped LevelStateBridge 한 곳에 둔다. Root는 해당 요청을 중복 소비하지 않으며 public ILevelFlowPort 호출로 실제 전환한다. 현재 N5b child 파일을 parent에 복사하지 않았다 |
| R1 deadline·재참가 | Photon 초기 접속 20초와 RTC 3×15초 예산을 분리했다. client InitializeTransport부터 45초, 첫 Offer가 없어도 45초 종료다. fake clock으로 실제 Adapter 경계를 회귀 검증했다. 로비 복귀 CurrentLevelLoad는 committed generation을 유지하고 retry를 0으로 노출한다 |

설계 권위는 `docs/architecture/semari-p2p-design.md` 전문과 지정 §3.3/4/6.5/6.6/6.7/7.3, `semari-p2p-n4-design-review.md`, 승인 P2P 구현 계획 E-N2~4/§5.5/§7, 기존 인게임 계획 §5.3이다. Pure Core/Hexagonal Clean+MVVM·UniTask·VContainer 경계 유지, Root→Scoped 참조 0, 생산 stub/항상성공/가짜 네트워크 0이다. 브라우저 seq/heartbeat 골든 바이트는 이전 수용 N3 자산을 수정하지 않았고 실제 Browser driver/JS와 연결할 Hub 경계만 구현했다.

## 3. 실제 RED → GREEN 및 컴파일

원본 로그 root: `/tmp/semari-n4-task_4ceb66183ed9` (CLI JSON·Unity Editor 로그·NUnit XML을 별도 보관). 이는 오프라인 fake RTC/room/policy 검증이며 실제 접속 증거가 아니다.

| 실행 | 실제 결과·원인 |
|---|---|
| `core-red.xml` | 13개 중 신규 복귀 3개 실패. Core 3파일 구현 후 동일 회귀 GREEN |
| `policy-red.xml`, `signaling-red.xml` | 설정/방 정책 8개 실패, 이후 signaling 3개 실패. 실제 구현 후 통과 |
| `hub-red-corrected.xml`, `hub-green.xml` | Hub 신규 5개 실패 후 36/36. 최초 RED 준비의 heartbeat 테스트 인자 2개 누락 CS7036은 테스트 작성 오류로 고치고, 컴파일 실패를 동작 RED로 주장하지 않았다 |
| `lifecycle-red.xml`, `session-first.xml` | 수명/무료 TURN/실패 복구 3개 RED. 실제 SDK 컴파일 후 42개 중 TURN flat JSON 1개 실패: JsonUtility의 누락 nested DTO 빈 객체 생성이 원인. URL 존재로 flat/nested 선택을 고쳐 GREEN |
| `boundary-red.xml`, `boundary-green.xml` | malformed 전환 패킷 유출 및 signaling actor 슬롯 미회수 2개 RED→44/44. 헤더/본문 generation·enum 검증과 RemovePeer 회수 |
| `deadline-red.xml`, `review-green.xml` | 실제 Adapter 20초 deadline이 RTC 예산을 잘라 localActor 0이 된 1개 RED→46/46. InitializeTransport 45초 수정 및 fake clock 경계 검증 |
| `default-context-red.xml`, `roster-red.xml`, `final-green.xml` | 기본 ICE null·로비 retry1 잔존 2개 RED, 실제 SDK 오프라인 Room의 영구탈락 actor 재삽입 1개 RED. 세 수정 후 **49/49, failed/skipped/inconclusive 0**, CLI exit0, Unity C# error/warning 0 |
| `dev-config-red.log` → `dev-config-final.log` | window 전용 UTF8 복사·용량/버퍼 보존·순환 객체 실패 Node 회귀 RED→PASS. `dev-config-syntax.log` node --check exit0 |
| `webgl-csharp-final.log` | .NET SDK8 scratch에 실제 설치 PhotonRealtime/Photon3Unity3D/UniTask/Core/UnityEngine DLL 및 UNITY_WEBGL&&!UNITY_EDITOR 조건으로 C# 보조 컴파일 **0오류·0경고**. scratch 참조 누락(Fusion.Sockets/Unity 모듈)은 참조 경로로 고쳤으며 Unity WebGL Importer/IL2CPP 성공으로 주장하지 않는다. Hub const 조건으로 생긴 CS0162는 native-only #if로 제거 |

최종 필터는 P2PLinkHubTests·PhotonSignalingTests·PhotonRoomConfigTests·PhotonRoomPolicyTests·LobbyRosterTests·SessionCoordinatorTests·SessionStateRelayTests의 **관련 7 fixture만**이다. 기존 무관 97개·전체 suite·PlayMode를 실행하지 않았다. 실제 SDK RoomOptions/신규 AppSettings는 reflection으로 값·분리 객체·Realtime 설정을 검사했고 실제 SDK 연결은 시도하지 않았다.

## 4. 메타·원본 보존·고정 입력

시작 baseline `baseline-manifest.json`은 5,474개 경로 SHA/명시 부재를 보관했다(743개는 시작부터 absent). `baseline-status.z`의 dirty 844개는 이전 N3 결과와 기존 사용자 변경을 포함한다. 원문 전달의 825개는 이전 N3 이전 수치이며 이번 Task 실제 baseline은 844개다. 기존 내용 변화는 허용된 6개(Core 3·기존 테스트 2·Adapters asmdef 1)뿐이며 범위 밖 기존 파일 변경 0이다. 신규 파일은 구현/테스트/검증 스크립트/link.xml 및 이 보고서와 자연 meta다.

Unity batch 자연 생성 meta 15개: Photon 폴더 1, Photon source 4, Hub/Turn 2, FakeRtcDriver 1, P2P 테스트 4, SessionStateRelayTests 1, dev jslib 1, link.xml 1. `.meta`/PluginImporter 수동 생성·child 복사 0. `.jslib.meta` guid 자연 생성만 확인했으며 WebGL Importer 등록은 not_run이다. 최종 로그에서 앱 바깥 `6000.3.26f1/PlaybackEngines/WebGLSupport/UnityEditor.WebGL.Extensions.dll` 등록을 발견했다. 실제 설치 경로에는 WebGLSupport·WindowsStandaloneSupport 등도 있으므로 앱 내부 MacStandaloneSupport만 보고 모듈 미설치로 단정하지 않는다. `IsBuildTargetSupported`는 N4에서 조회하지 않았으므로 `module_support_unknown`이며, 대상 플랫폼 전환/Importer/WebGL Unity 컴파일은 not_run이다. N6에서 실제 지원 API를 읽어 판정할 예정이다. Packages/ProjectSettings/프로필/scene/prefab/서드파티·child 쓰기·설치·Git stage/commit/push/reset/stash/clean 0이다.

최종 meta 안정화 후 메인 ask가 기존 관련 7 fixture 49개를 pre/post 입력 고정 상태로 1회만 재검증하도록 명시 승인했다. 상세 manifest·최종 SHA·index 보존 결과는 아래 최종 증거 절에 기록한다. 보고서는 컴파일 입력에서 제외하며 보고서 수정만으로 통과한 코드 검증을 재실행하지 않는다.

## 5. not_run·남은 위험·후속 작업

`not_run`: Photon 실접속/AppId·계정 조회/로그인, 실제 TURN·무료 서비스 조건/credentials 검증, 실 RTC·Native SDK 호출, Windows 실행·macOS 플레이·WebGL runtime/Importer·IL2CPP·Player Build, 혼합 플랫폼 3인·브라우저 host·강제 relay·성능 측정, 전체 suite/PlayMode/외부 CI. WebGLSupport 외부 설치 경로는 실제 존재하지만 `IsBuildTargetSupported` 미확인으로 `module_support_unknown`이다. WebGL Unity 컴파일/Importer/IL2CPP 타겟 설정·실행은 not_run이며, N6에서 실제 API로 지원 상태를 읽어 판정한다. live 네트워크는 이번 승인 범위 밖이다. 현재 기본은 STUN only이므로 NAT 조건에 따른 실제 접속 불가 가능성은 남는다. 다른 SDK 트랙의 실 Native 증거를 이 Task 자체 실행 증거로 가져오지 않았다.

후속 N5b는 Scoped LevelStateBridge·LevelNetSync의 동물 등록 완료 SceneReady/실 input·snapshot, 요청25/26 단일 소비, PeerReady·LevelBegin reset 연동을 parent에 통합해야 한다. N5c는 LinkStatus/HostPaused 표기·HUD 입력 경계를 연결해야 한다. N6는 안정 Root Hub/driver 및 SessionAdapter를 Composition에 실제 바인딩하고 Scene/Prefab UI·슬롯·로딩 흐름을 승인된 별도 작업으로 연결해야 한다. N7은 허용 환경·credentials가 준비된 뒤 Win/Mac/WebGL 혼합3인·browserhost·relay·실수명/성능과 전체 AC 증거를 수집해야 한다. 이 Task는 해당 후속 구현/실플랫폼 검증을 대신하지 않는다.

하네스 핵심 준수: 파견 후 자기 `.agents/AGENTS.md`/AGENTS/CLAUDE·지정 Core/CLI/도구/병렬/검증 문서 직접 재독, profile pending 유지, 정확 allowlist·단일 구현자·메인 독립 리뷰, 최소변경·m_필드·한국어 로그·작성자 윤승종·생산 메서드 XML, 동일 root/version Unity CLI·Editor 예산 준수, 미실행 증거 정직 표기. Codex 보호 hook 실제 강제 실행은 별도 검증하지 않았고 설치만으로 강제됐다고 주장하지 않는다.

트러블슈팅 기록(보호 `.agents` 경로에는 쓰지 않음):

```yaml
id: 2026-11-01-semari-n4-offline-contracts
status: verified_offline
symptoms: [JsonUtility nested DTO fallback 오선택, malformed transition 유출, SDK 잔존 actor 부활, 초기 Photon deadline이 RTC 예산 절단]
error_signatures: [Expected 2 But was 1, Expected -1 But was 1, Expected 2 But was 0]
root_cause: [누락 nested DTO는 null이 아닐 수 있음, 헤더/본문 검증 경계 부족, 전체 Photon 멤버를 게임 로스터로 재삽입, 서로 다른 단계에 같은 20초 제한 사용]
resolution: [유효 URL로 JSON 선택, 공통 Hub 검증, 생존 gameActors와 신규 참가자만 반영, RTC 진입 시 45초 재설정]
verification: [실제 Unity 관련 회귀 49개, Node 회귀, 조건부 C# 보조 컴파일]
not_run: [실 네트워크, WebGL Importer, IL2CPP, PlayerBuild]
```

## 6. 최종 동결 검증·검수 전달

최종 **`pinned-green.xml` 49/49 PASS**, failed/skipped/inconclusive=0, CLI exit0·동일 Unity 배치 정상 완료, `pinned-green-editor.log`의 C# error/warning 0. 재검증 직전 `pinned-green-status.json`은 타 root Editor 3개이며 대상 상주 Editor 없음이다. 코드 검증이 끝난 후 제품/테스트 입력 추가 수정 0, 이 보고서만 증거 정리했다.

```sh
unity test /Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot --mode EditMode --filter 'Semari.Tests.EditMode.P2P.P2PLinkHubTests;Semari.Tests.EditMode.P2P.PhotonSignalingTests;Semari.Tests.EditMode.P2P.PhotonRoomConfigTests;Semari.Tests.EditMode.P2P.PhotonRoomPolicyTests;Semari.Tests.EditMode.LobbyRosterTests;Semari.Tests.EditMode.SessionCoordinatorTests;Semari.Tests.EditMode.SessionStateRelayTests' --output /tmp/semari-n4-task_4ceb66183ed9/pinned-green.xml --editor-path /Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app --timeout 180 --format json
```

`inputs-before.json`/`inputs-after.json`의 실제 존재 입력 4,302개는 완전히 동일하며 내용 SHA `7e6c999243b09e901dfe6747ad105b07035488b5482354283fb8c76e72bd8bb9`다. 범위는 Assets/**·Packages/**·ProjectSettings/**·Node 검증 스크립트 2개다. 시작 baseline의 관련 명시 absent 727개를 합성한 `effective-inputs-before.json`/`effective-inputs-after.json`은 5,029개 경로로 동일하며 **최종 change_id=`9541e87040f85eab52fad4bef3255f4942e19f0c65de27a0209feb3f5ae293e7`**다. absent는 시작부터 없었고 before의 존재 manifest에도 없는 경로만 합성했다. Git HEAD는 별도 provenance다. 보고서·Library/Temp/로그·scratch는 컴파일 입력에 포함하지 않는다.

`preservation-after.json`: baseline 5,474개 중 기존 허용 6개만 변경, 범위 밖 기존 내용 변경 0, 신규 31개(source/test/script/link/report 16 + 자연 meta 15), 총 변경 37개. 신규 및 변경별 SHA는 `final-files-sha256.json`, 목록은 `final-files.txt`, 기존 tracked 최소 diff는 `final-diff.patch`, 통합 결과는 `final-summary.json`이다. 시작/최종 status 원문도 `baseline-status.z`/`final-status.z`로 보관한다. child worktree 쓰기·N5b/c parent 복사는 수행하지 않았다.

**Git index 바이트는 달라졌다**: 시작 `401c1412cbfade63b80ba2cf9bdbed6f1dc7fce6d396acc855477027a137a38d` → 최종 `37d23352cef7a366367493a35b887350f36d6950573501c3acddbfa68708d7c3`. 시작 대비 `git ls-files --stage`의 mode/blob/stage/path 엔트리는 바이트 동일하다(semantic staged 변경 0). 일반 status의 stat cache/외부 IDE 갱신 가능성은 있으나 원인은 확정하지 않는다. index를 되돌리거나 재작성하지 않았으며 내용 보존과 index 바이트 불변을 구분해 메인에 전달한다.

Node·구문·보조 조건부 컴파일은 각각 `dev-config-final.log`/`dev-config-syntax.log`/`webgl-csharp-final.log` exit0이다. 보조 C#·Node 입력도 고정 Unity 입력과 같은 source이며 이후 변경 없음. 실플랫폼/실서버/Importer/PlayerBuild·후속 N5b/c/N6/N7는 §5의 not_run/후속 그대로다. 메인 독립 정적 검수 ask는 코드·49/49·CS0·pre/post 동일·37개 파일 SHA를 직접 확인하여 N4 코드 범위를 수용했다. 위 모듈 사실 문구를 module_support_unknown으로 정정하는 조건을 이 보고서에 반영했으며 코드/검증 재실행은 하지 않았다. 코드 회귀 PASS를 전체 기능 수용으로 승격하지 않는다.
