# Semari 1단계 — 로비 최소 수직 기능 구현 보고

- 작성일: 2026-10-29 · 구현: Claude Opus (Orca worker, task `task_3b960af889e7`) · 독립 정적 리뷰: Main Codex (예정)
- 근거: [`docs/architecture/semari-hexagonal.md`](../architecture/semari-hexagonal.md), [`docs/superpowers/plans/2026-10-29-semari-hexagonal-adoption.md`](../superpowers/plans/2026-10-29-semari-hexagonal-adoption.md) — 사용자 전체 승인 A1~A9 (A9 = 대안 루트 `Assets/_Game/Semari/`)
- 커밋·브랜치·워크트리 생성 없음. Photon 실접속 없음.

## 1. 원문 목표

Hexagonal Clean + MVVM으로 로비 최소 수직 기능 — 방 생성(호스트) / 코드 참가(클라이언트) / 나가기 + 상태·인원 표시. Windows + macOS, Photon Fusion Host/Client, UniTask, VContainer, Presentation 별도 asmdef.

## 2. 생성·수정 파일 (승인 목록 26개 → 새 루트 매핑)

| 구분 | 경로 |
|---|---|
| Core | `Assets/_Game/Semari/Scripts/Core/Semari.Core.asmdef`, `Domain/{SessionPhase,RoomState}.cs`, `Ports/ISessionPort.cs`, `UseCases/{SessionCoordinator,SessionOperationResult,CreateRoomUseCase,JoinRoomUseCase,LeaveSessionUseCase}.cs` |
| Adapters | `Assets/_Game/Semari/Scripts/Adapters/Semari.Adapters.asmdef`, `Network/{SemariRunnerCallbacks,FusionSessionAdapter}.cs` |
| Presentation | `Assets/_Game/Semari/Scripts/Presentation/Semari.Presentation.asmdef`, `Lobby/{LobbyViewModel,LobbyView}.cs` |
| Composition | `Assets/_Game/Semari/Scripts/Composition/Semari.Composition.asmdef`, `{SemariRootLifetimeScope,SemariLobbyLifetimeScope}.cs` |
| Tests | `Assets/_Game/Semari/Tests/EditMode/{Semari.Tests.EditMode.asmdef,FakeSessionPort.cs,SessionCoordinatorTests.cs,SessionUseCaseTests.cs}` |
| Editor 생성 자산 | `Assets/_Game/Semari/Prefabs/SemariRootLifetimeScope.prefab` (guid `3815b6ecf0b9b49f1a89b7e938ed64c1`), `Assets/_Game/Semari/Scenes/Semari_Lobby.unity` |
| 빌더 | `AgentScripts/BuildSemariLobbyScene.cs` (Assets 밖) |
| 수정 (A4) | `Assets/_Game/Data/VContainerSettings.asset` — `RootLifetimeScope` 1줄만 (옛 guid `2677d5ff…` → 새 프리팹) |
| 문서 (최소) | `docs/architecture/semari-hexagonal.md` 상태줄·§2.1 경로·§7 루트 확정, 계획서 상태줄(경로 치환 안내), 이 보고서 |
| `.meta` | 위 파일·신규 폴더 전부 Unity 임포트로 생성 (`Assets/_Game/Semari.meta` 포함). `Assets/_Game/Scripts.meta` 재생성 없음 |

## 3. 수용 조건별 결과

| AC | 결과 | 근거 |
|---|---|---|
| AC1 asmdef 참조 | **충족** | Fusion은 `Semari.Adapters`만 참조. Core `noEngineReferences: true`. Presentation 참조 = Core·UniTask·VContainer·UnityEngine.UI·Unity.TextMeshPro. Fusion DLL은 `isExplicitlyReferenced: 0`(자동 참조)이라 Core·Presentation에 `overrideReferences: true`, `precompiledReferences: []` 적용 — 최종 컴파일의 컴파일러 rsp에서 `Fusion/Assemblies` 참조 수: Core 0 / Presentation 0 / Tests.EditMode 0 / Adapters 5 (수정 전 Core·Presentation 각 6). `using Fusion` 부재가 아니라 실제 의존 명세로 보장 |
| AC2 컴파일 | **충족** | §5 증거: 최종 batch(리뷰 수정 포함) `Tundra build success`·exit 0·`error CS` 0, 상주(batch) Pipeline `compilationFailed=false`·`consoleErrors=0` |
| AC3 테스트 작성 | **충족 (11개)** | `SessionCoordinatorTests` 5 + `SessionUseCaseTests` 6 (계획 9개 + Port 예외 시 게이트 해제 1 + 무효 방 코드 Port 미호출 1) |
| AC4 테스트 통과 | `not_run` | 사용자 미요청 |
| AC5 Play 단일 표시 | `not_run` | 런타임·Photon 실접속 금지 |
| AC6 2인 런타임 | `not_run` | 〃 |
| AC7 범위 밖 변경 없음 | **충족** | §6 git status 대조 |
| AC8 하네스 린트 | `not_run` | 사용자 미요청 |

## 4. 동작과 계획 예시 대비 근본 수정

계획 코드 예시는 계약 참고로만 쓰고, 같은 파일 범위 안에서 다음을 고쳤다 (Main 지시 `msg_cff99c57ac3d` 반영).

1. **Runner identity 검사 (`FusionSessionAdapter`)** — 예시의 `ShutdownAsync`는 await 전에 `m_runner=null`을 하고, `HandleRunnerShutdown`은 무조건 `m_runner=null` + `SessionEnded`를 냈다. 그러면 ① 이전 Runner의 늦은 `OnShutdown`이 새 Runner 참조를 지우고 새 세션을 `ForceOffline`시키며 ② 종료 중 새 Start가 끼어들 수 있다. 수정:
   - 콜백이 발신 `NetworkRunner`를 함께 넘기고(`SemariRunnerCallbacks`), 모든 상태 변경은 `ReferenceEquals(runner, m_runner)`일 때만 한다.
   - `m_runner`는 그 Runner의 시작·종료가 **완전히 끝난 뒤** 소유 작업(`ShutdownRunnerAsync`)이 지운다. 그 전에는 새 Start를 `Failed`로 즉시 안전 거절한다 (덮어쓰기 금지).
   - `SessionEnded`는 성립된 현재 세션(`m_isSessionActive`)이 **외부 요인**으로 끝났을 때만 낸다. 시작 중 실패·자발적 Leave의 `OnShutdown`은 내지 않으므로 Leave 전환 중 `ForceOffline`이 게이트를 풀어 버리는 경합이 없다.
   - 취소된 원작업은 `CleanupLateStartAsync(runner, startTask)`가 **잡아 둔 Runner**로 settle 후 종료한다.
   - `Dispose`: CTS 취소. 시작 대기 중이면 취소 경로가 정리하므로 중복 Shutdown을 하지 않는다.
   - StartGame 동기 예외도 Runner 정리 후 `Failed`.
2. **UseCase 게이트 누수 방지** — Port가 예외를 던지면 예시 코드는 `Connecting/IsTransitioning=true`에 영구 고착. `SessionConnectFlow`(Create/Join 공용, `CreateRoomUseCase.cs` 안)에서 OCE→`Cancelled`, 그 외 예외→`CompleteConnect(false)` 후 rethrow. Leave는 `try/finally CompleteLeave`.
3. **나가기 버튼 잠금** — `TryBeginLeave`는 Phase를 바꾸지 않아 PhaseChanged가 없다. `LobbyViewModel.LeaveAsync`가 UseCase 동기 구간(게이트 통과) 직후 `Publish()`해 Leave 중 버튼을 비활성화.
4. **View 주입 순서** — 예시는 `OnEnable`에서 VM이 null이면 오류 후 영구 미구독. `LobbyView`는 idempotent `Bind/Unbind` + `Construct`에서 `isActiveAndEnabled`면 바인딩. 필수 직렬화 참조 누락은 `[LobbyView]` 오류 로그.
5. **빌더 보존 규칙** — 전역 `AssetDatabase.SaveAssets()` 대신 `SaveAssetIfDirty(settings)`만 사용(무관한 더러운 자산 저장 방지). 저장된 씬만 열려 있으면 새 씬을 additive로 만들어 저장 후 닫고 원래 활성 씬 복귀, 깨끗한 Untitled뿐이면 Single, 변경된 Untitled가 있으면 중단.

6. **(Main 리뷰 반영) 방 코드 검증** — `NormalizeCode`가 공백 입력을 빈 문자열로 만들면 Photon Host가 자동 이름 세션을 만들 수 있었다. `SessionConnectFlow.RunAsync` 진입 시 빈·공백·`MaxRoomCodeLength`(6, A8) 초과 코드를 게이트·Port 호출·상태 변경 전에 `Rejected`. 테스트 `CreateAndJoin_InvalidRoomCode_IsRejectedWithoutPortCall` 추가.
7. **(Main 리뷰 반영) Fusion 참조 경계** — Core·Presentation asmdef `overrideReferences: true` (AC1 참조).

중복 Start/Leave 직렬화: Core `SessionCoordinator` 게이트 (`Phase` + `IsTransitioning`) + Adapter의 Runner 존재 거절의 2단. 취소 토큰은 중복 방지 수단이 아님.

## 5. 컴파일 증거 (명령 전문)

Editor 상태: 시작 시 `background: editor_unavailable` (대상 인스턴스 없음, 다른 2개 Rabbit_Rush Editor 미사용, 만료 identity pid 35589 미사용). `Temp/UnityLockfile`은 소유 PID 없음 — 삭제하지 않고 엔진이 잠금 판정하도록 둠.

1. 배치 컴파일 (Task 1–6 코드 전체, 논리 묶음 1회)
   ```
   /Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -quit \
     -projectPath /Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot -logFile <scratchpad>/compile1.log
   ```
   exit 0, 20:52:15→20:52:26. 로그: `Csc …Semari.Core.dll`, `…Semari.Adapters/Presentation/Composition/Tests.EditMode.dll`, `*** Tundra build success (1.38 seconds), 46 items updated`, `error CS` 0건, Semari 관련 `warning CS` 0건, `Exiting batchmode successfully now!`. 신규 `.meta` 전부 생성.
2. 헤드리스 빌더 1차 시도 (실패, 원인 확정)
   ```
   unity run /Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot --command "script run" --log-file <scratchpad>/builder-dry.log --no-tail --timeout 600 --format json -- --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run --dry_run true
   ```
   exit 6, `Command Not Found: 'script run'`. 원인: 로그 363행에서 요청이 도착했으나 Editor 초기 Refresh(480행) 전이라 Editor 어셈블리 명령이 아직 미등록 (CLI 0.9.1-exp.1 기동 경합). 제품 코드 문제 아님.
3. 방법 변경: 같은 경로·버전 배치 Editor 상주 (`-quit` 없이) → identity 게이트
   - `unity status --format json`: exact match 1개 — port 7802, pid 92794(본 작업이 띄운 batch 프로세스, `ps`로 확인), `6000.3.26f1`, `ready`
   - `unity command editor status --project-path <P> --format json`: `status=ready`, `compiling=false`, `projectPath` exact, `unityVersion 6000.3.26f1`
   - `unity list --project-path <P>`: `script run`·`script recompile`·`console get/status` 존재
   - `unity command script recompile` / `recompile_status` → `up_to_date`; `unity command console status` → `compilationFailed=false`, `consoleErrors=0`, cursor 19
4. 빌더
   ```
   unity command script run --project-path <P> --format json --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run --dry_run true   # diagnostics [] , Compiled successfully
   unity command script run --project-path <P> --format json --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run --timeout 300  # result "ok"
   unity command console get --project-path <P> --since 19   # [BuildSemariLobbyScene] 로비 씬·Root 프리팹 생성 완료 (cursor 20)
   ```
5. 최종: `script recompile`/`recompile_status` → `up_to_date`; `console status` → `compilationFailed=false`, `consoleErrors=0`, `consoleWarnings=4`(URP 레이트레이싱 셰이더·Pipeline 레거시 설정 안내 — 기존, Semari 무관); `console get --level error --tail 50` → 0건.
7. 리뷰 수정 후 최종 배치 컴파일 (Editor 인스턴스 0 확인 후, 같은 명령·로그 `compile2.log`): 20:57:44→20:57:55, exit 0, `Csc` Semari 5개 전부 재빌드, `*** Tundra build success (1.31 seconds), 27 items updated`, `error CS` 0, Semari `warning CS` 0. 빌더는 직렬화 표면 변경이 없어 재실행하지 않음(씬·프리팹 유효).
6. 정리: `unity command quit`은 Edit 모드에서 실패(`DontDestroyOnLoad … PipelineQuitScheduler`)하여, 본 작업이 띄운 pid 92794에만 SIGTERM → 2초 내 종료, exit 0. 저장할 미저장 상태 없음(빌더가 모두 저장). 이후 `unity status`에 GW_Devpirot 인스턴스 0 — Main의 Editor 기동을 막지 않음.

## 6. 보존 확인 (baseline 대조)

시작 baseline: `D 743 / M 19 / ?? 22` (전수 목록 `<scratchpad>/baseline-status.txt`, 이전 D730과 다름을 기록).
종료: `D 743 / M 20 / ?? 26`. 차이는 정확히 `?? docs/implementation/`(이 보고서), `M Assets/_Game/Data/VContainerSettings.asset`, `?? Assets/_Game/Semari/`, `?? Assets/_Game/Semari.meta`, `?? AgentScripts/BuildSemariLobbyScene.cs` (docs 변경은 이미 untracked인 `docs/architecture/`·계획서와 신규 `docs/implementation/` 안). 삭제 파일 복원 없음, 옛 씬·프리팹·애니메이션·Art_2D·`Assets/Scripts`·ProjectSettings·Packages·프로필·하네스 스크립트 무변경. TMP 기본 폰트 `BMJUA_ttf SDF`는 정적(`m_AtlasPopulationMode: 0`)이라 한글 라벨 렌더가 폰트 자산을 수정하지 않음.

## 7. Inspector 연결·수명·구독

- **Inspector 수동 연결 불필요** — 빌더가 `LobbyView` 직렬화 필드 5개를 채움: `m_roomCodeInput`(TMP_InputField `Input_RoomCode`, 6자, 기본 `SEMARI`), `m_createButton`(방 만들기), `m_joinButton`(참가), `m_leaveButton`(나가기), `m_statusText`(`Text_Offline`). 씬 YAML에서 5개 모두 non-zero fileID 확인.
- 씬 구성: `Main Camera`, `EventSystem`(+`InputSystemUIInputModule`, actions는 런타임 `AssignDefaultActions` — `activeInputHandler: 1` 확인), `SemariLobbyLifetimeScope` → 자식 `LobbyCanvas`(Overlay, ScaleWithScreenSize 1920×1080, GraphicRaycaster, `LobbyView`).
- 스코프: Root(`VContainerSettings` 프리팹, DontDestroyOnLoad) = `FusionSessionAdapter`(→`ISessionPort`, IDisposable), `SessionCoordinator`, Create/Join/Leave UseCase — 전부 Singleton, Root 등록만 의존. Lobby = `LobbyViewModel`(Scoped, IDisposable), `LobbyView`(`RegisterComponentInHierarchy`). Root는 Scoped·Level 타입을 참조하지 않음.
- 구독/해제: `LobbyViewModel` 생성자 구독(PhaseChanged·RoomChanged·SessionEnded) ↔ `Dispose`(Lobby 스코프 파괴). `LobbyView` `Bind`(OnEnable 또는 Construct) ↔ `Unbind`(OnDisable) — 버튼 리스너 3 + VM 이벤트 3. Runner 콜백은 Runner와 함께 파괴.
- 버튼 핸들러는 `func_` 접두, `UniTask.Forget()` (async void 없음), 취소는 `destroyCancellationToken`.

## 8. 테스트 소스 (작성만, 실행 `not_run`)

`SessionCoordinatorTests`: `TryBeginConnect_FromOffline_EntersConnecting`, `TryBeginConnect_WhileTransitioning_IsRejected`, `CompleteConnect_SuccessEntersInRoom_FailureReturnsOffline`, `TryBeginLeave_OnlyWhenNotOffline`(나가는 중 재요청 거절 단언 추가), `ForceOffline_ResetsFromAnyState_NoEventWhenAlreadyOffline`.
`SessionUseCaseTests`: `CreateRoom_Success_CallsHostPortOnce_EntersInRoom`, `JoinRoom_WhileConnecting_IsRejectedWithoutPortCall`, `CreateRoom_FailedOrCancelled_ReturnsOffline`(Failed 분기 단언 추가), `LeaveSession_InRoom_ShutsDown_OfflineIsRejected`, `CreateAndJoin_InvalidRoomCode_IsRejectedWithoutPortCall`(신규), `CreateRoom_PortThrows_ClosesGateAndRethrows`(신규).
RED 실행·EditMode 실행은 `not_run` (CS0246 의도적 실패로 RED 대체하지 않음). 실행 명령(요청 시): Test Runner 창 또는 `unity command test run …`(옵션명은 실행 전 `unity command --query "test run"`으로 확인).

## 9. 남은 위험

1. `FusionSessionAdapter`의 Runner identity·지연 완료 정리는 **EditMode로 검증 불가**(Fusion 런타임 의존) — 정적 리뷰와 AC5·AC6 런타임 검증(`not_run`)에 의존.
2. `SessionEnded → ForceOffline` 처리가 Lobby 스코프의 `LobbyViewModel`에 있음(계획대로). 2단계에서 Level 씬만 로드된 상태의 외부 종료는 Coordinator에 반영되지 않으므로 Root 수준 처리기(예: Root EntryPoint)로 옮겨야 함.
3. 외부 종료 시 `m_runner`를 `OnShutdown` 시점에 끊으므로, 직후 새 Start는 이전 Runner GameObject 파괴 완료 전에 새 Runner를 만들 수 있음(이전 Runner 콜백은 identity로 무시됨).
4. 취소된 시작의 정리 중 재시작은 `Failed`로 거절(대기 후 재시도 아님) — 정리 완료 후 다시 누르면 됨.
5. Photon AppId(기존 `PhotonAppSettings` 사용, 값 미출력)·`NetworkProjectConfig` 기본값·Host Mode 실동작은 실접속 금지로 미확인.
6. 상태 문자열 `(호스트)`·버튼 라벨은 한글 — 기본 TMP 폰트(정적 한글) 의존.
7. CLI 0.9.1-exp.1 `unity run --command`의 Editor 명령 기동 경합(§5-2). 재현 시 상주 batch Editor + `unity command` 경로 사용.

## 10. 하네스 준수

- 세션 시작 시 `AGENTS.md`·`.agents/AGENTS.md`·`project-profile.conf` 직접 재독, Core(unity-safety·naming)·Profiles(DI vcontainer·async unitask·layered_clean)·Unity CLI/격리 문서 읽음. Karpathy: 계획 범위·파일만, 추상화 추가 없음(공용 접속 흐름은 기존 계획의 Mapper 자리에 같은 파일 내부 static).
- 검증 권한: 컴파일만 실행. 테스트·PlayMode·린트·빌드·CI·런타임 = `not_run`, 통과로 보고하지 않음.
- 서브에이전트 추가 파견 없음. 커밋·브랜치·워크트리·외부 서비스 쓰기·Photon 실접속 없음. 다른 프로젝트 Editor 2개·만료 identity 미사용. 잠금 파일 미삭제.
- 명명·스타일: PascalCase, `m_` 필드, `func_` UI 콜백, 모든 클래스·메서드 XML(`[작성자]: 윤승종`), 한글 region·`[ClassName]` 한글 로그, Unity Object 명시 null 비교(`?.`/`??` 0건), `async void` 0건, 이벤트 구독 해제 쌍 유지.
