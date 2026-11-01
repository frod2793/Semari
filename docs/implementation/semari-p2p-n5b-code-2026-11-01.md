# Semari N5b 코드 단계 보고 — 2026-11-01

상태: 코드·보조 컴파일·순수 회귀21/21 및 메인 독립 정적 재검수 수용. N5b 전체 완료·parent 통합·Unity 실플레이 수용을 주장하지 않는다.

## 원문 목표·규칙·범위

- Task `task_404289451f34`, Dispatch `ctx_04bcc7fca66d`, 구현자 Codex 현재 기본 모델/강도. 설계자 Claude Opus의 확정 설계 유지, 메인 독립 정적 재검수 수용(Orca ask 답변).
- 실행 루트 `linked_worktree`: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n5a`, branch `frod2793/semari-p2p-n5a`, HEAD `e95fe3ad31c98a0e82ddbdeb02aea967774c6e92`.
- 자기 `AGENTS.md`, `.agents/AGENTS.md`, `CLAUDE.md`, 실제 conf와 Core architecture/naming/runtime/unity-safety/validation, CLI/worktree/parallel/agent-tooling 직접 재독. `confirmation_status=pending` 보존. 사용자 확정 UniTask/VContainer/Hexagonal Clean+MVVM/WebGL-Windows-macOS/브라우저 호스트·3인 요구 유지.
- parent 읽기 전용 `docs/architecture/semari-p2p-design.md` §4~6.7, P2P 구현 계획 §5.6, 인게임 계획 §3·§5.5·D-01~29·AC-P1-01~20을 대조했다. graphify 기존 그래프에는 Semari 노드 0개이므로 실제 소스·권위 문서로 분석했다(그래프 생성/갱신 0).
- 하네스 핵심 규칙 준수: 구현 worker만 자기 child allowlist 수정, Core 원N5a 9파일 변경 0, parent 쓰기 0, scene/prefab/asset/meta 수동 생성 0, git commit/push/restore/reset/stash/clean 0, 외부 서비스·SDK/모듈 설치·계정 접근 0. 한국어 로그·윤승종·m_ 필드·프로덕션 전 메서드 XML 적용.

## 구현과 AC 대조

| 원문 수용 조건 | 이번 코드 연결 | 현재 증거·잔여 |
|---|---|---|
| AC-P1-01~02: 동일 3동물·슬롯 권위·SceneReady 장벽 | LevelNetSync는 최종 LobbySnapshot을 내부 InLevel 복사본으로만 LevelRoster.Load. 호스트/클라이언트 모두 Instantiate, id=100+slot, 씬 id 충돌·누락·24개 초과 fail-closed, 등록 완료 후 Send(hostActor) SceneReady. 호스트도 LocalActor loopback. Awake/DI 순서 게이트·LevelBegin 이전 kinematic/입력 정지 | 순수 frozen-roster 회귀, 정적 검토. 실제 scene import/스폰/장벽 not_run |
| AC-P1-03~07: 역할·밀기·점프·탑승·열쇠·문 | AnimalProfile 물리 수치, AnimalMotor 호스트 clamp/NonAlloc 접지/점프, PushableBox 기본 잠금+CanPush, RiderMount Cat→Hamster 단일 탑승·collider 정지·안전 하차, InteractionResolver 하차>탑승>열쇠>문, KeyItem 볼주머니 표시, KeyDoor 거리·보유자 검증/소모 | 우선순위·Core 권한 회귀. 캡슐 형상·점프 높이·질량 Dog3/Cat1.5/Hamster0.5는 N6 builder 프로필 할당/튜닝 필요, 실물리 not_run |
| AC-P1-08~09: 출구·클리어·첫 퍼즐 협력 역할 | 호스트 FixedUpdate는 이전 Unity 물리 스텝 결과 → 탑승 추종·리스폰 → NonAlloc ExitMask → LevelRules.IsCleared 후 다음 틱 입력. LevelStateRecord에 상태·탑승 저장 | 호스트 권위 코드·Core 규칙 재사용. 레벨 형상/협력 퍼즐·실클리어 not_run |
| AC-P1-10~11: 다시하기·방 복귀 | LevelSessionUseCase 기존 ILevelStatePort 계약 유지. Bridge는 ctrl RequestRestart/Return 송신(로컬도 loopback), 호스트만 Flow 실제 실행, client restart 허용/return 무시, 멤버·Playing/Cleared/Aborted·중복 실행 게이트. Root의 씬 flag·세대/재시도 커밋은 N4 책임 | 순수 요청 권한/loopback 회귀. 실제 reload/방 복귀·실패 UI 결과 not_run |
| AC-P1-12~15: 이탈·낙하·세션 정책 | 호스트 peer-left는 해당 동물 정리·occupied 비트 제거·Aborted(PlayerLeft), 낙하는 탑승 해제·스폰 teleport, host-loss/offline 복귀·late join은 Root/N4 계약 유지 | 정적 코드 범위. 실제 이탈·낙하·오프라인 복귀 not_run |
| AC-P1-16~20: 경계·수명·코딩·보존 | Root 구체/Photon/Fusion 참조 0(신규 파일), Scoped IGameChannel/ILobbyPort/ILevelFlowPort만 소비. ctor/Bind 구독↔Dispose/OnDestroy 해제. Core/Presentation asmdef 변경 0. 신규16 프로덕션+4 테스트, 기존5파일만 허용 변경(R1 추가 승인 N2소스·회귀 포함) | 아래 baseline/index 비교와 보조 컴파일. Unity GC 측정·전체 suite not_run |

## 입력·복제·상태 계약

- HostInputBuffer는 기존 InputSequencer를 재사용한다. 메인 승인에 따라 `Reset(actor)`는 `RegisterActor(existing)`의 내부 Reset, `ResetAll()`은 `SetActors`의 3개 Reset을 이용한다. Reset API의 N2 변경은 없으며, 이후 R1 독립 검수로 DiscardPendingInput 최소 API 추가가 별도 승인되었다. PeerReady는 해당 actor만, LevelBegin(호스트 loopback 포함)은 전원 reset. 입력 중복 1회·200ms 무입력 0·재수립 정지 처리.
- SemariInputCollector는 InputAction 코드 바인딩(WASD/마우스/Space/E/Q), 30Hz 새 프레임+최근3프레임, 렌더마다 누름 카운터 누적. LevelBegin/PeerReady(hs)에서 inputSeq=1/카운터=0. epoch/seq=0 자리표시, Flow.CurrentLevelLoad.Generation 사용. 호스트 로컬도 IGameChannel.Send 경유. ResyncRequest는 상태만 복구하며 입력 reset에 사용하지 않는다.
- 호스트 FixedUpdate 50Hz는 현행 ProjectSettings를 변경하지 않는다. Snapshot 20Hz(0.05초), LevelState 변경 시+1초. Wire 기존 EntityRecord의 quat i16 /32767·vel cm/s 스케일 유지. 최대24 동적·711B, 상한1100B 준수, 분할 0.
- 클라이언트 네트워크 Rigidbody 전부 kinematic. ClientInterpolator는 수신시간 기준8슬롯·100ms 지연·250ms 공백 hold, teleport 즉시 이동/이력 초기화. HostPaused/호스트 Unstable은 입력·호스트 시뮬 정지, 호스트의 개별 불안정 peer는 입력0. 복귀 시 보간 초기화·상태 재동기화.
- LevelLoad가 새 씬 생성 전 전달되면 새 Scoped Bind는 Root가 설정한 CurrentLevelLoad와 최종 ILobbyPort.Current를 이어받아 등록한다. 이 시점까지 Root는 최종 3슬롯을 동결하고 실제 InLevel Stage 발행은 LevelBegin 뒤에만 수행해야 한다.

## 검증 명령·로그·한계

Editor 비의존 파일 작성. child `ProjectVersion.txt=6000.3.19f1`, 설치 조회는 6000.3.26f1 하나뿐. 전용 Editor 없음, `background: editor_unavailable`, pid/port/projectPath instance identity `N/A`.

```sh
unity status --format json
unity editors --installed
unity run /Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n5a --editor-version 6000.3.19f1 --non-interactive --timeout 30 --log-file /tmp/semari-n5b-20261101/unity-compile.log -- -batchmode -nographics -quit
```

실제 오류: `에디터 6000.3.19f1 (Apple Silicon)이(가) 설치되어 있지 않습니다.` 로그 `/tmp/semari-n5b-20261101/unity-entry.txt`. CLI 자체 exitCode는 최초 수집에서 보존하지 못함(출력 수집 shell의 cat exit=0과 구분), Unity 프로세스 기동·컴파일 미실행. 자동설치·버전대체·같은 실패 재시도 0. `not_run: required_editor_unavailable`.

```sh
dotnet run --project /tmp/semari-n5b-20261101/N5b.csproj --no-restore
```

보조 net8 컴파일: 자기 child Core/Wire/Protocol/IGameChannel/신규16파일/신규4테스트 소스, 설치 Unity 6000.3.26f1의 엔진 DLL 메타데이터 및 parent 기존 로컬 UniTask/VContainer/InputSystem/NUnit DLL 참조만 사용(다운로드0). parent 소스/parent 어셈블리로 자기 코드를 대체하지 않는다. 신규 Physics/MonoBehaviour 동작은 실행하지 않았고 real NUnit 어설션을 reflection runner로 실행한 순수 회귀(초기13개, R1 후21개)만 검증했다.

- `red-missing.log`: 구현 부재 컴파일 실패 관측.
- `red-behavior.log`: 요청/우선순위/로스터/입력샘플 미구현 스켈레톤 상태에서 13중6 실패·7통과(완전 TDD 선행 검증은 이6개; 먼저 작성한 HostInputBuffer/Interpolator는 최초 행동 실행에서 통과했으므로 테스트 선행 RED 주장하지 않음).
- `green-first.log`, `green-source.log`: 보조 컴파일 성공, 순수13/13 PASS, FAIL0. MonoBehaviour/Physics/Scene/실제 DataChannel 성공 증거가 아님.
- `red-unstable-reset.log`: 추가 회귀에서 Unstable 복귀 후 inputSeq91→0 거절 재현(14중1실패). `green-unstable-reset.log`: 일시 정지에서 seq/counter reset을 제거하고 대기 입력만 폐기한 뒤 보조14/14 PASS. reset 사건은 PeerReady/LevelBegin만 유지.
- Unity compile/EditMode runner/import/meta/PlayMode/Physics runtime/실접속/3인 크로스플랫폼/브라우저 host/Build/전체 suite/GC profile 모두 `not_run`. child .19 Editor 미설치와 이번 권한 범위 때문. 메인 parent 통합·동일 Unity 검증은 후속 Task.
- 하네스가 참조한 `.agents/docs/troubleshooting/README.md`는 이 child에서 부재다. 파일 생성 권한 밖이므로 이 문서에 위치·원인·해결을 기록한다: 위치=Unity CLI compile 진입, 원인=.19 Editor 부재, 해결=메인 통합 Task에서 승인된 정확 Editor 환경을 준비한 후 명시 root로 재검증.

## Inspector·N6 통합 할당

1. AnimalProfile 3개(이번 asset 생성0): Configure(동물,속도,점프 impulse,질량,캡슐 반경/높이,마운트 offset). D-07 질량 비3:1.5:0.5와 Cat 높은 점프, Cat 보통속도 유지. 세부 실제 수치는 N6 그레이박스와 플레이테스트에서 확정.
2. 동물 prefab: NetEntity.Configure(id,body), AnimalMotor.Configure(profile,entity,capsule,pouchVisual). Cat에는 RiderMount.Configure(carrier). 빌더는 CapsuleCollider 포함 모든 동적 collider를 지정 Rigidbody에 속하게 하고 프리팹 scale=1로 작성. 프로필 캡슐은 바닥 원점 기준 center=height/2.
3. 씬 엔티티: 고정 고유 id(동물100~102와 충돌 금지), NetEntity/Body. PushableBox.Configure(size,entity), KeyItem.Configure(worldVisual,interactionPoint), KeyDoor.Configure(blockers,closedVisual,interactionPoint), ExitZone/RespawnVolume.Configure(BoxCollider). 문·열쇠는 host 상태 복제만, 동적 엔티티라면 NetEntity에 포함.
4. LevelNetSync.Configure(3프리팹,3스폰,sceneEntities,key,door,exit,respawn,camera,input). Scope는 LevelStateBridge를 ILevelStatePort/Scoped로, LevelNetSync/SemariInputCollector를 hierarchy component로 등록/주입. Root는 Scoped 구체타입 참조0. Presentation inspector func_버튼은 이 Task 생성0.

## 보존·동기화·parent 반영 allowlist

기존5376개 tracked/untracked(ignored 생성 캐시 제외) 경로의 파일별 SHA·삭제 상태를 `/tmp/semari-n5b-20261101/baseline.json`에 저장했다. baseline hash `e99981b9c9f3019c6808c80c48b0e4cd30c375b961399e75651ccb0afee7f1fa`, index semantic hash `cd725bef19dded27be4675a6bdc469d71439c3dcfea645084efe06b26d23c25e`. index semantic 비교 일치. 최초 baseline은 Git visible 파일에 한정했으며, 미수정 ignored 보호파일/기존 그래프 등84개는 작업 중 후속 스냅숏 `/tmp/semari-n5b-20261101/supplemental-ignored.json`(SHA `6e6d43ae1441a7b63716b0463f01bc97edd44af9e2e076371c998f43bdc2b231`)으로 별도 기록했다. 후속 스냅숏을 최초 시점 증거로 소급하지 않는다. 기존 파일 변경은 원래3개 및 R1 추가승인2개, 총5개 허용 경로만이며 기존 삭제·기타 dirty 모두 보존.

- child `Semari.Adapters.asmdef`: Unity.InputSystem 참조 추가만. parent 반영 제외(N4 담당).
- child `IGameChannel.cs`: parent 현재 source 그대로 SHA `2826d315af46969fe0f73e852f2eb963d585b0a853a7cad3ec9a7001609450d0`. `LinkStatus.cs`: parent 그대로 SHA `6251c1e6390e7c31f3767b2c156ce56082f17b5844c78835f69b7c4dc5f4d59e`. 두 계약은 parent 반영 제외.
- 착수 시 N2 Wire/Protocol·Core 원N5a9파일 parent byte동일 확인. R1 후 InputSequencer.cs·해당 회귀만 추가 차이. 다른 Core `LobbyRoster/SessionStateRelay/SessionCoordinator`는 parent와 차이가 있으나 child 기존본 보존, 보조 컴파일은 child 기존 소스로 진행. 원N5a 파일 변경0.
- parent 통합 허용은 아래20 신규C# + R1 추가승인 InputSequencer.cs/InputSequencerTests.cs의 정확 diff + 이 보고서만. `.meta`는 수동 생성0, parent 정식 import 후 자연 생성·검토할 것. parent의 N4/Composition/scene/prefab/hotspot 수정은 이번 worker가 수행하지 않는다.

| 신규 파일 | SHA-256 |
|---|---|
| `Assets/_Game/Semari/Scripts/Adapters/Level/AnimalMotor.cs` | `030f1983d924996515a834e9357b8c7440e9e1477be1e42b68bc1c6cf84a4341` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/AnimalProfile.cs` | `fa5f6df51ca5a76903488cd638c9eb86d658133b3789ed3e5080b3e275f7b570` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/ClientInterpolator.cs` | `ec550b8192ec8498cb33d53b70a09e41961ac409f82db5d9491536181df4f91a` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/ExitZone.cs` | `9b09f023d50b4e8814994bc088cfce340b48173e108b018a56fcdda565f17f61` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/HostInputBuffer.cs` | `f0eb37be3e95373501a7cb31f7d51edd2bc052eb5b07390d417c1d86ce624681` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/InteractionResolver.cs` | `68f60cadfdebd7f4aaf068de24b5cf55f3defd18c03ef613bc61d27781f84420` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/KeyDoor.cs` | `aedd44d03ec5342e7c218fb46f7c93ec3bf7816235ea2d7daab17807925aca2b` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/KeyItem.cs` | `28e37f2623b7e83c7250a2fdc79bb872a2b84a3a566c1101720154d5f7860a1f` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/LevelNetSync.cs` | `829fcfc77779068e719f6245116f8c3896e946c0159021db08bf97e80f87d94f` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/LevelStateBridge.cs` | `2ce9d123372de53085daefdac5e41812e094e8533723080224c6ca577b3db2d0` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/LocalFollowCamera.cs` | `0ca2eee2da67c9e932946a06ac2466b07e75bc93a7a12abe7b8efa5b9b611d0a` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/NetEntity.cs` | `cbd6e4aa8da0596849ba42ca9b65cf61b142e658480c08731970576f1ddd4ca0` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/PushableBox.cs` | `42a6b281cdee219fbacd3f8ab3db8a302a756de5e6bc70d777a9108f705b577e` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/RespawnVolume.cs` | `e96185d98145566002aa76ef8d2d94450e2eaf4d1edab28ff43b13280293cec1` |
| `Assets/_Game/Semari/Scripts/Adapters/Level/RiderMount.cs` | `e9fa280c6f7c1925a94c8e309a395081b6f4cf34f84bc42570c82db03a3abcce` |
| `Assets/_Game/Semari/Scripts/Adapters/Input/SemariInputCollector.cs` | `45ca5d422abb0da74bae9aae93a84141ff185a6f72ea1c059f4bd055df13847a` |
| `Assets/_Game/Semari/Tests/EditMode/P2P/HostInputBufferTests.cs` | `f6e2f682777cbe19cefe68a8fe645d0a1000efe6b41d251353f88466c8bf5bc6` |
| `Assets/_Game/Semari/Tests/EditMode/P2P/ClientInterpolatorTests.cs` | `3fc9430f202beee934bf59acd0891c79f9a5c240b191129a3a0f74ac2a4f66d8` |
| `Assets/_Game/Semari/Tests/EditMode/P2P/LevelStateBridgeTests.cs` | `c2885f17d90e1010c313753bb026e39c1041ed69ef1a366e8444c7d90d22a2ed` |
| `Assets/_Game/Semari/Tests/EditMode/P2P/LevelInteractionTests.cs` | `1c20594f5b9483877a46436182ea0324f884d8eaf985a0e926a2e50b64d28c53` |

## 메인 독립 검수와 R1 수정

메인 `ask` 답변으로 R1 중요 지적을 받았다: Unstable에서 입력 seq reset뿐 아니라 수신 패킷 자체 폐기도 비대칭 불안정 시 Scoped seq를 90 이상 뒤처지게 한다. 메인은 child `Scripts/Adapters/P2P/Protocol/InputSequencer.cs`, `Tests/EditMode/P2P/InputSequencerTests.cs` 추가 write를 명시 승인했다.

- `DiscardPendingInput(actor)`는 StepHead/StepCount/LastContinuousStep만 제거하며 LastProcessedSeq·카운터·actor등록·레이트리밋은 보존한다. 기존 timeout clear와 private helper를 공유한다. 미래 시간·Infinity로 timeout 함수를 flush로 사용하는 코드 0.
- HostInputBuffer는 정지 중에도 실제 입력 seq·누름 카운터를 수신하고 대기 입력만 폐기, Read는0. 상태 변경으로 Reset하지 않으며 PeerReady/LevelBegin만 스트림 reset.
- `red-asymmetric.log`: seq90→정지중100..500→복귀501에서 expected501/got0, 15중1실패를 실제 재현. `green-r1.log`: 해당 회귀·복귀 후 정지 중 edge재생0·새edge1회·N2 기존4회귀·새Discard2회귀 포함 총21/21 PASS, compiler warning/error0, 실행 exit0.
- N2 소스 diff는 `/tmp/semari-n5b-20261101/InputSequencer-r1.patch`, 테스트 diff는 `InputSequencerTests-r1.patch`. parent 읽기 원본은 작업 시작 baseline SHA와 같음을 확인했다. R2 명령 소유는 Bridge 한 곳이 ctrl 요청을 수신해 Flow를 실행하도록 메인이 Root/N4에 조율 중이며 후속 통합 계약이다.

| R1 추가 parent 반영 파일 | 착수 baseline SHA | 최종 SHA |
|---|---|---|
| `Assets/_Game/Semari/Scripts/Adapters/P2P/Protocol/InputSequencer.cs` | `d2b0c2d0b663a59b02372da74c6a84ca97e5326ac4bf804b1153d079a7dfd2f0` | `cc9cdcb508d17fef4dcf2835bc0948a73b01c4a03e6edc0d9e4219b5c5949215` |
| `Assets/_Game/Semari/Tests/EditMode/P2P/InputSequencerTests.cs` | `d8df8be840ef2fa730d595381efb60bae12a1fdcf16026326b333aaf8a8c577c` | `38eef28e4df2fb7c6333f55ce8225712e9744842aea313cff3859fee59b078f5` |

메인의 최종 재검수 답변: 코드 단계 수용. 메인은 R1 seq/누름 카운터/rate 보존·정지 중 seq 소비/대기 폐기 및 실제 NUnit21/21 로그를 직접 확인했고, frozen roster·동일 스폰id·등록 후 Ready·Begin 이전 정지·호스트 물리 순서·상호작용·구독 해제·Root 역참조0을 정적으로 대조했다. 부모 통합 허용은 신규20 C# + N2 정확diff2 + 이 보고서만, 계약2 복사·child asmdef·다른Core의 parent 복사0이다. 실제 Unity/물리/씬/53요구 최종 수용은 후속 N6/N7이며 이 수용으로 대체하지 않는다. 추가 코드 변경·통과 회귀 반복 없이 동결한다.

## 최종 보조 증거 고정

`/tmp/semari-n5b-20261101/validation-inputs-r1.json`은 실제 child 소스·테스트·참조 DLL·runner·csproj별 SHA를 고정한다. 입력 수 208, manifest SHA `007312ed84088a6eb87e36a2fe28e1272f6bd0050fc98027084ea40a986dc8b1`, SDK `8.0.424`, define `UNITY_EDITOR`, net8.0. 최종 보조 DLL SHA `b09f56f7c46810ea1ae8e6e1595c0014a2b7e799e6765494f84535003c25ff21`. `green-r1.log` 최종21/21·exit0. warning 억제 옵션 없이 수행했다. `preservation-r1.json`: 기존5개 허용 변경 외0, index semantic 일치, ignored 후속84파일 drift0, 보조 검증 입력 drift0. `static-check.txt`는 신규16파일의 XML 메서드/필드 접두·금지 구체 참조 검토에서 지적0(프로젝트 하네스 전체 suite가 아님).

## 남은 위험

Unity .19 실제 컴파일·플랫폼 빌드·물리·3인 접속 미검증. 현재 보조 컴파일은 엔진 API 시그니처 확인 수준이며 프리팹 참조·고양이 점프/하차/상자 접촉·통로 형상·클리어를 보장하지 않는다. Root가 pending 컨텍스트/최종 로비를 새 Scoped 등록 전에 공개하는 순서와 LevelBegin loopback·PeerReady·세대 gate를 후속 통합에서 실제 확인해야 한다. Return 실패는 현재 void ILevelStatePort의 UI 결과 전달 한계이며 새 계약을 만들지 않았다.
