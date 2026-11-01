# Semari 기본 로비 구현 계획 (3인 슬롯 · 동물 · 준비 · 호스트 시작 · 진입 씬)

- 작성일: 2026-10-29 · 계획자: Claude Opus 5.5 · 구현자: Antigravity(현재 기본 모델·추론 설정) · 정적 리뷰·조율: Codex 메인
- **상태: 계획 완료 — 사용자 전체 승인 완료 (D1–D4 전체 승인). 현재 상태: 기본 로비 구현 · 컴파일 확인 완료 / 런타임 `not_run` (사용자 지시 무시(2026-10-29)에 따라 `EF_jejudoldam SDF.asset` 원본 복구를 생략하고 해당 차이는 승인 예외로 수용하여 복구 대기 종료, 구현 보고: [`docs/implementation/semari-basic-lobby-implementation.md`](../../implementation/semari-basic-lobby-implementation.md) 참조).**
- 설계: [`docs/architecture/semari-basic-lobby.md`](../../architecture/semari-basic-lobby.md) · 흐름: [`semari-basic-lobby-flow.mmd`](../../architecture/semari-basic-lobby-flow.mmd) · 상위: [`semari-hexagonal.md`](../../architecture/semari-hexagonal.md)
- 유지(새 변형 없음): Hexagonal Clean + UI MVVM, asmdef 5개 경계, Windows + macOS, Photon Fusion 2.0.12 Host Mode, UniTask, VContainer, 모듈 루트 `Assets/_Game/Semari/`.
- 동기화: 설계 §3 **D4 권장안 ② ReliableData** 기준. `Semari.Adapters`가 `AssembliesToWeave`에 없으므로 `NetworkBehaviour`·`[Networked]`·RPC를 쓰지 않는다.

## 1. 수용 조건

| AC | 내용 | 확인 수단 |
|---|---|---|
| AC1 | §3 허용 파일만 생성·수정 (폰트 차이 사용자 수용 예외, 나머지 보존 확인 — 기존 사용자 폰트 수정이 HEAD로 되돌려진 baseline SHA 불일치 사실은 보존하되, 사용자 지시 무시(2026-10-29)에 따라 `EF_jejudoldam SDF.asset` 원본 복구를 생략하고 해당 차이는 승인 예외로 수용) | git status 대조 |
| AC2 | asmdef 5개 무변경, Core·Presentation·Tests가 Fusion 미참조(rsp `Fusion/Assemblies` 0) | asmdef diff, 컴파일 rsp |
| AC3 | 배치 컴파일 `error CS` 0, Semari `warning CS` 0, exit 0 | §4-8 명령 로그 |
| AC4 | 빌더 dry_run 진단 0 → 실행 `ok`. `Semari_LevelEntry.unity` 생성, `Semari_Lobby.unity`·Root 프리팹 GUID 유지 재생성, View 직렬화 참조 전부 non-zero | 빌더 결과·씬 YAML |
| AC5 | `EditorBuildSettings.asset`: 기존 3개 항목 순서·값 불변 + Semari 2개 끝에 추가, 재실행 시 중복 없음 (D1 승인 시) | diff |
| AC6 | `NetworkProjectConfig.fusion`·`Assets/ThirdParty/**` 무변경, 새 NetworkObject 프리팹 없음 | diff |
| AC7 | EditMode 테스트 소스 작성(실행 not_run): `LobbyRulesTests` + `LobbyRosterTests` + `LobbyUseCaseTests` (+ 코덱 왕복은 Adapters라 EditMode asmdef 밖 — 작성 안 함) | 소스 |
| AC8–AC11 | 테스트 실행 / 3인 실접속 선택·준비·시작·씬 전환 / 이탈·호스트 종료 복구 / 하네스 린트 | **`not_run`** (미요청) |

## 2. 구현 순서 (단일 구현자 순차. T2·T3는 T1 계약 확정 후 병렬 가능)

### T1 Core (엔진 비의존) + 테스트 소스

1. `Domain/Animal.cs` — `enum Animal : byte { None, Dog, Cat, Hamster }`
2. `Domain/LobbySnapshot.cs` — `LobbyStage`, `LobbySlot`, `LobbySnapshot`(설계 §4; 배열 없는 readonly struct, `GetSlot(int)` switch, `FindSlot(int)`, `static Empty`)
3. `Domain/LobbyRules.cs` — `CanSelect`/`CanSetReady`/`CanStart` 순수 static (범위 밖 인덱스·`-1`은 false)
4. `Domain/LobbyRoster.cs` — 호스트 권위 상태(설계 §4). 내부는 `int[3] m_playerIds`, `Animal[3]`, `bool[3]` 고정 버퍼. 모든 `TryApply*`는 현재 `Snapshot`으로 `LobbyRules`를 통과해야만 변경하고 `Revision++`. `SyncPlayers`는 빈 자리 해제 시 동물·준비도 해제
5. `Ports/ILobbyPort.cs` — 설계 §4 시그니처 그대로
6. `UseCases/SessionCoordinator.cs` 수정 — `TryBeginStartLevel`, `CompleteStartLevel(bool)`, `EnterLevel()` 추가. 기존 메서드 무변경
7. `UseCases/LobbyUseCase.cs` — ctor(`SessionCoordinator`, `ILobbyPort`). private `IsInRoomIdle` = `Phase==InRoom ∧ !IsTransitioning`
   ```csharp
   public SessionOperationResult SelectAnimal(Animal animal)   // !IsInRoomIdle ∨ !CanSelect(Current, 내 슬롯, animal) → Rejected, 아니면 Request + Success(요청 송신)
   public SessionOperationResult SetReady(bool isReady)
   public bool IsLocalHost => m_lobbyPort.LocalPlayerId != LobbySlot.EmptyPlayerId && m_lobbyPort.Current.HostPlayerId == m_lobbyPort.LocalPlayerId;
   public bool CanStart => IsInRoomIdle && IsLocalHost && LobbyRules.CanStart(m_lobbyPort.Current);
   public async UniTask<SessionOperationResult> StartLevelAsync()
   {
       if (!CanStart || !m_coordinator.TryBeginStartLevel()) return SessionOperationResult.Rejected;
       SessionResult result = SessionResult.Failed;
       try { result = await m_lobbyPort.StartLevelAsync(); }
       finally { m_coordinator.CompleteStartLevel(result == SessionResult.Success); }
       return result == SessionResult.Success ? SessionOperationResult.Success : SessionOperationResult.Failed;
   }
   ```
8. `UseCases/SessionStateRelay.cs` — ctor(`SessionCoordinator`, `ISessionPort`, `ILobbyPort`) 구독: `SessionEnded → ForceOffline()`, `LobbyChanged(Stage==InLevel) → EnterLevel()`. `IDisposable`로 해제
9. 테스트(`Tests/EditMode/`): `FakeLobbyPort.cs`; `LobbyRulesTests.cs`(중복 동물 거절 / 준비 중 변경 거절 / 동물 없이 준비 거절 / 2명이면 Start 불가 / 동물 중복이면 Start 불가 / 3명·3종·전원 준비면 Start 가능); `LobbyRosterTests.cs`(SyncPlayers 첫 빈 슬롯 배정·이탈 시 해제 / 거절 시 Revision 불변 / TryBeginStart 조건 미충족 거절 / AbortStart → Lobby); `LobbyUseCaseTests.cs`(Offline에서 Select Rejected·Port 미호출 / 비호스트 Start Rejected / Start 성공 → InLevel / Start 실패 → InRoom·게이트 해제 / Relay SessionEnded → Offline / Relay InLevel 스냅샷 → InLevel). 기존 `FakeSessionPort` 재사용·무변경

### T2 Adapters (Fusion — 위빙 불필요 API만)

1. `Network/LobbyWireCodec.cs` — static. 키 = `ReliableKey.FromInts(LobbyChannel, kind, sequence, 0)` — 송신자별 단조 증가 `sequence`로 동시 전송 키 충돌 방지, 수신 측은 `GetInts`로 `LobbyChannel`만 확인. 메시지: 요청 `[kind 1=Select, animal]`·`[kind 2=Ready, 0|1]`(2바이트), 상태 `[kind 3] + Revision(4) + Stage(1) + HostPlayerId(4) + 슬롯×3 {PlayerId(4), Animal(1), Ready(1)}(18)` = **1 + 9 + 18 = 28바이트 고정**. `TryReadRequest(ArraySegment<byte>, out kind, out value)`, `TryReadSnapshot(ArraySegment<byte>, out LobbySnapshot)`는 길이·타입·enum 범위 불일치 시 false
2. `Network/SemariRunnerCallbacks.cs` 수정 — ctor에 `Action<NetworkRunner, PlayerRef, ReliableKey, ArraySegment<byte>> onReliableData` 추가, `OnReliableDataReceived`에서 전달(나머지 무변경)
3. `Network/FusionSessionAdapter.cs` 수정 — `ILobbyPort` 추가 구현. 새 필드 `LobbyRoster m_roster`(호스트만), `LobbySnapshot m_current`, `int[] m_activeIds = new int[3]`
   - `StartAsync` 성공 직후 호스트면 `m_roster.Reset(runner.LocalPlayer.RawEncoded)` → `HostSyncAndBroadcast(runner)`
   - 기존 `PublishRoomState` 경로(identity 검사 뒤)에서 호스트면 `HostSyncAndBroadcast(runner)` — `ActivePlayers`를 `m_activeIds`에 채워 `SyncPlayers`, 변경 또는 인원 증가 시 브로드캐스트(새 참가자 수신 보장)
   - `HandleReliableData(runner, player, key, data)`: Runner identity·`LobbyChannel` 불일치 무시. **수신 검증**:
     - 호스트(`runner.IsServer`): 요청 kind만 허용. 송신자가 현재 `ActivePlayers` 멤버이고 Roster 슬롯을 점유한 경우만 `TryApplySelect/Ready(player.RawEncoded, …)`(미점유는 `LobbyRules`가 슬롯 -1로 거절). 성공 시 브로드캐스트
     - 클라이언트: 상태 kind만 허용, **송신자가 서버일 때만**(설치본에서 서버 송신 시 `player` 값을 확인해 상수화 — 판별 불가면 추측하지 말고 보고). `Revision > m_current.Revision`일 때만 `SetCurrent`. 시작 대기(`m_isStarting`) 중 도착한 스냅샷도 같은 Runner면 보관
   - **세션별 Revision 초기화**: `StartAsync` 진입 시 `m_current=Empty`(Revision 0), 호스트 `Reset`은 Revision 1부터 시작, 종료 정리 시 다시 `Empty`. 이전 세션 데이터는 Runner identity로 차단
   - `RequestSelectAnimal`/`RequestSetReady`: 활성 세션의 현재 Runner일 때만. 호스트는 직접 `TryApply*`, 클라이언트는 `runner.SendReliableDataToServer(Key, bytes)`
   - `StartLevelAsync()`: `!runner.IsServer ∨ !m_roster.TryBeginStart() → Failed`; 브로드캐스트; **`LoadScene` 호출 직전** `SyncPlayers` 후 3명 점유 재확인(실패 시 Abort); `SceneUtility.GetBuildIndexByScenePath(LevelEntryScenePath)` < 0이면 Abort; `runner.SessionInfo.IsOpen=false`; `await runner.LoadScene(SceneRef.FromIndex(i))`(설치본 `NetworkSceneAsyncOp.GetAwaiter` 존재); 성공 `CompleteStart()`·브로드캐스트·`Success`; 예외·Abort 시 `AbortStart()`·`IsOpen=true`·브로드캐스트·`Failed`
   - **로드 중 이탈 정책**: `LoadScene` 호출 뒤 클라이언트가 나가면 로드는 중단하지 않고(중단 API 없음) 완료 후 `InLevel`로 간다. 슬롯은 `SyncPlayers`로 비워지고 진입 씬은 "빈 자리" + "인원 부족 — 레벨 진행 불가(다음 단계)"를 표시. 호스트 이탈은 세션 종료 → 전원 로비 복귀
   - 세션 종료 정리(`ShutdownRunnerAsync`/`HandleRunnerShutdown`)에서 `m_roster` 리셋, `SetCurrent(LobbySnapshot.Empty)`. 기존 Runner identity 규칙 유지. `LocalPlayerId`는 활성 세션 Runner의 `LocalPlayer.RawEncoded`, 없으면 `LobbySlot.EmptyPlayerId`(0). **Core PlayerId 계약 = `PlayerRef.RawEncoded`(0 = None)** — 슬롯 Sync(`ActivePlayers`→`RawEncoded`), 송신자 검증, 호스트 비교, 코덱 모두 같은 값. `PlayerId`/`AsIndex` 사용 금지
   - 설치본에서 `SessionInfo.IsOpen` setter가 없으면 추측 우회하지 말고 보고(시작 중 참가는 `PlayerCount=3` 만석으로 이미 막힘 — 위험 기록)

### T3 Presentation (Fusion 미참조)

1. `Lobby/LobbyViewModel.cs` 수정 — ctor에 `LobbyUseCase`, `ILobbyPort` 추가, `HandleSessionEnded`·`SessionEnded` 구독 **삭제**(Relay로 이동). 이벤트 추가: `SlotTextChanged(int,string)`, `AnimalButtonChanged(int,bool)`(0=Dog,1=Cat,2=Hamster), `ReadyButtonChanged(bool interactable, string label)`, `StartButtonChanged(bool visible, bool interactable)`, `RoomPanelVisibleChanged(bool)`. 명령: `SelectAnimal(int)`, `ToggleReady()`, `StartLevelAsync()`. 슬롯 문구 `internal static string FormatSlot(in LobbySnapshot, int slot, int localPlayerId)` ("빈 자리" / "강아지 [준비] (호스트)(나)")를 진입 씬과 공유. 거절·실패는 기존 `m_lastError` 경로로 표시
2. `Lobby/LobbyView.cs` 수정 — 직렬화 필드 추가: `m_roomPanel`(GameObject), `m_slotTexts`(TMP_Text[3]), `m_animalButtons`(Button[3]), `m_readyButton`, `m_readyLabel`, `m_startButton`. 기존 `Bind/Unbind` 패턴에 리스너·구독 쌍 추가, 콜백 `func_OnDogClicked`·`func_OnCatClicked`·`func_OnHamsterClicked`·`func_OnReadyClicked`·`func_OnStartClicked`. 누락 검사에 배열 길이 3 포함
3. `LevelEntry/LevelEntryViewModel.cs` 신규 — ctor(`SessionCoordinator`, `ILobbyPort`, `LeaveSessionUseCase`). 이벤트 `SlotTextChanged`, `StatusTextChanged`("레벨 진입 — 게임플레이 미구현"), `ReturnToLobbyRequested`(Phase==Offline 최초 1회). 명령 `LeaveAsync()`. `IDisposable`
4. `LevelEntry/LevelEntryView.cs` 신규 — 필드 `m_slotTexts`(TMP_Text[3]), `m_statusText`, `m_leaveButton`. `ReturnToLobbyRequested` → `SceneManager.LoadScene(LobbySceneName)` 1회 가드

### T4 Composition

1. `SemariRootLifetimeScope.cs` 수정 (직렬화 필드 추가 없음)
   ```csharp
   builder.Register<FusionSessionAdapter>(Lifetime.Singleton).As<ISessionPort, ILobbyPort>();
   builder.Register<LobbyUseCase>(Lifetime.Singleton);
   builder.Register<SessionStateRelay>(Lifetime.Singleton);
   builder.RegisterBuildCallback(resolver => resolver.Resolve<SessionStateRelay>());
   ```
2. `SemariLevelEntryLifetimeScope.cs` 신규 — `LevelEntryViewModel` Scoped, `RegisterComponentInHierarchy<LevelEntryView>()`

### T5 빌더 확장 (`AgentScripts/BuildSemariLobbyScene.cs` 수정)

순서: Root 프리팹(기존) → VContainerSettings(기존) → 로비 씬(기존 UI + `RoomPanel`: 슬롯 텍스트 3·동물 버튼 3·준비·Start) → 진입 씬(Camera·EventSystem·`SemariLevelEntryLifetimeScope`·Canvas·슬롯 3·상태·나가기) → BuildSettings 추가.

- **재실행 보존 정책**: 두 Semari 씬과 Root 프리팹은 **빌더 소유 산출물**(수동 편집 금지). 실행 전 `git status --porcelain -- Assets/_Game/Semari/Scenes Assets/_Game/Semari/Prefabs`가 비어 있지 않으면(커밋 이후 수동 변경) 중단·보고. `SaveAsPrefabAsset`·`SaveScene` 같은 경로 덮어쓰기로 GUID 유지. 열린 씬 보존 규칙(additive/Untitled 중단)과 `SaveAssetIfDirty`만 사용(`AssetDatabase.SaveAssets` 금지)은 기존 그대로.
- BuildSettings: 기존 `EditorBuildSettings.scenes` 배열을 복사해 **경로가 없을 때만** 끝에 추가. 기존 항목 수정·재정렬 금지.

### T6 구현 보고

`docs/implementation/semari-basic-lobby-implementation.md` 신규 — 1단계 보고서 형식(AC별 결과, 명령 전문, baseline 대조, Inspector·구독, `not_run`, 위험, 하네스 준수).

## 3. 정확한 허용 파일 (이 밖은 금지)

| 구분 | 경로 (`S` = `Assets/_Game/Semari/Scripts`) |
|---|---|
| 신규 Core | `S/Core/Domain/{Animal,LobbySnapshot,LobbyRules,LobbyRoster}.cs`, `S/Core/Ports/ILobbyPort.cs`, `S/Core/UseCases/{LobbyUseCase,SessionStateRelay}.cs` |
| 수정 Core | `S/Core/UseCases/SessionCoordinator.cs` |
| Adapters | 신규 `S/Adapters/Network/LobbyWireCodec.cs` · 수정 `SemariRunnerCallbacks.cs`, `FusionSessionAdapter.cs` |
| Presentation | 수정 `S/Presentation/Lobby/{LobbyViewModel,LobbyView}.cs` · 신규 `S/Presentation/LevelEntry/{LevelEntryViewModel,LevelEntryView}.cs` |
| Composition | 수정 `S/Composition/SemariRootLifetimeScope.cs` · 신규 `SemariLevelEntryLifetimeScope.cs` |
| 테스트 소스 | 신규 `Assets/_Game/Semari/Tests/EditMode/{FakeLobbyPort,LobbyRulesTests,LobbyRosterTests,LobbyUseCaseTests}.cs` |
| 빌더·생성 자산 | 수정 `AgentScripts/BuildSemariLobbyScene.cs` · 생성 `Assets/_Game/Semari/Scenes/Semari_LevelEntry.unity` · 재생성 `Semari_Lobby.unity`, `SemariRootLifetimeScope.prefab` · 위 항목의 Unity 생성 `.meta` |
| 설정 (D1 승인 시만) | `ProjectSettings/EditorBuildSettings.asset` (추가 2항목만) |
| 문서 | 신규 `docs/implementation/semari-basic-lobby-implementation.md` |

**금지**: asmdef 5개·`ISessionPort`·`FakeSessionPort`·기존 1단계 테스트 수정, `NetworkProjectConfig.fusion`·`Assets/ThirdParty/**`(위빙 등록 포함, D4 ① 별도 승인 전), 새 NetworkObject 프리팹, 옛 `Assets/_Game/Scenes/*`(특히 Missing Script 위험 `GameScene`)·옛 프리팹·`Art_2D`·삭제 파일 복원, `Packages/**`·다른 `ProjectSettings/**`·`.agents/**`·프로필 conf, Fusion 업그레이드·새 패키지·스캐폴딩, 커밋·push·브랜치·워크트리, Photon 실접속·외부 서비스 쓰기, 다른 2개 프로젝트 Editor 사용, 기존 미커밋 사용자 변경(D743/M19, `ProjectVersion.txt` M 포함) 변경.

## 4. Antigravity 전달 패킷 요약 (하네스 필수 9항목)

1. 목표: §1·설계 §2 (3인 슬롯·동물 중복 방지·준비·호스트 시작·진입 씬, 게임플레이 미구현)
2. 승인 계획: 이 문서 T1–T6 + 사용자 승인 결과(D1–D4)
3. 시작 전 `AGENTS.md`·`.agents/AGENTS.md`·`.agents/config/project-profile.conf`(`pending`, `architecture=layered_clean`) 직접 재독
4. 규칙: Core 엔진 비의존, Presentation Fusion 미참조, VContainer `RegisterComponentInHierarchy`(View SerializeField 등록 금지), UniTask(`async void` 금지, `UniTaskVoid`/`Forget`), 명명 `m_`·`func_`·PascalCase, 모든 클래스·메서드 XML `[기능]/[작성자]: 윤승종`(수정 시 `[수정 날짜]/[마지막 수정 작성자]/[수정 내용]`), 한글 `#region`·`[ClassName]` 한글 로그, Unity Object 명시 null 비교, Update·콜백 핫패스 LINQ 금지, Karpathy(계획 밖 추상화·리팩터링 금지)
5. 허용 파일: §3
6. 금지: §3 금지 목록
7. 허용 검증: **컴파일 확인만**. 테스트·PlayMode·실접속·린트·빌드·CI = `none`(`not_run`)
8. 컴파일 수단 (Editor `의존`: 빌더 실행): 실행 루트 `normal_checkout` `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, `ProjectVersion.txt` = `6000.3.26f1`, 현재 `background: editor_unavailable`.
   ```bash
   # 코드 컴파일 (같은 경로 Editor 인스턴스 0 확인 후)
   /Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -quit \
     -projectPath /Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot -logFile <scratchpad>/compile.log
   # 빌더: 같은 경로·버전 batch Editor 상주(-quit 없이) → unity status --format json 물리 project exact match 1개 →
   # unity command editor status --project-path <P> (ready, compiling=false) → unity list --project-path <P>
   unity command script run --project-path <P> --format json --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run --dry_run true
   unity command script run --project-path <P> --format json --file AgentScripts/BuildSemariLobbyScene.cs --entry BuildSemariLobbyScene.Run --timeout 300
   unity command console status --project-path <P>   # compilationFailed=false, consoleErrors=0
   ```
   Pipeline `pid`·`port`·`version`·`projectPath`는 실행 시 기록. 자기가 띄운 pid만 종료, 잠금 파일 삭제 금지. `unity run --command` 기동 경합(1단계 보고 §5-2) 재현 시 상주 경로 사용.
9. 완료 보고: 변경 파일, AC별 충족 근거, 컴파일 명령·로그·exit, `not_run` 목록, 남은 위험, 하네스 준수 1줄, Inspector 수동 연결 여부(빌더가 전부 채워야 함)

## 5. 남은 결정·위험

- **결정**: D1 BuildSettings 추가(필수 전제, 거부 시 `StartLevelAsync`·진입 씬·T5 진입 씬 제외), D2 호스트 버튼 시작(확정), D3 준비 중 동물 변경 불가(권장), **D4 ReliableData(권장 ②)** — 위빙 등록(①)은 다음 단계 별도 승인.
- **위험 (전부 런타임 미검증)**: ① `SessionInfo.IsOpen` setter·`LoadScene` 예외 형태·서버 송신 시 `player` 값은 설치본 확인 필요 ② ReliableData 순서 보장 여부 미확인 → Revision으로 방어 ③ 시작 중 이탈 시 진입 씬은 빈 자리만 표시(레벨 규칙은 다음 단계) ④ Host Migration 없음 — 호스트 이탈 = 전원 로비 복귀 ⑤ 3인 동작은 3개 인스턴스 실접속이 있어야 확인 가능 — `not_run`.

## 6. 계획자 self-review

- 요구 대조: 3슬롯(`LobbyRoster.SyncPlayers`)·중복 방지(`LobbyRules.CanSelect` 클라이언트+호스트)·준비(`CanSetReady`)·호스트 시작 4조건(`CanStart`+`IsLocalHost`+호스트 `TryBeginStart` 재검증)·빈자리(`FormatSlot`)·실패 복구(설계 §6)·실제 씬 전환(`LoadScene`, 가짜 성공 없음)·핸드오프(`ILobbyPort.Current`)·Root 세션 처리(`SessionStateRelay`) — 누락 없음.
- 코디네이터 지적 반영: Weaver 미등록 확인 → config 수정 없는 ②를 근거와 함께 권장, ①은 결정 D4로 분리. 정적 리뷰 지적(3문서 방식 불일치, 바이트 산술 1+9+18=28, `IsLocalHost`=`LocalPlayerId`↔`HostPlayerId` 비교로 통일, 서버 송신자·활성 멤버 검증, 세션별 Revision 초기화, `ReliableKey` 시퀀스, 로드 중 이탈 정책, PlayerId 계약 = `RawEncoded`(0=빈 자리)) 반영. 3문서 모두 ReliableData만 가리킴(① 언급은 비채택 비교·D4뿐).
- 범위: 새 아키텍처·패키지·스캐폴딩 없음. 새 Port 1개는 실제 Photon 통신 경계에만. 권위 로직을 Core 순수 클래스로 둬 EditMode 테스트 가능(저장소 관행). 기존 `GameScene` 미사용. 게임플레이 미구현을 진입 씬 문구·문서에 명시.
- 확인한 사실(설치본): `AssembliesToWeave`에 `Semari.Adapters` 없음, `SendReliableDataToServer/ToPlayer`·`ReliableKey.FromInts`·`SceneRef.FromIndex`·`NetworkSceneAsyncOp.GetAwaiter`·`SessionInfo.IsOpen`(getter 문서만)·`PlayerRef.RawEncoded`/`FromEncoded` 존재(RawEncoded 0 = None — Core 빈 자리 0과 일치), `EditorBuildSettings`에 Semari 씬 없음, `SessionPhase.InLevel` 기존 정의.
- 리뷰 피드백 (R3): Photon Data Streaming 공식 사양(Host/Client 1:1 토폴로지)에 따라 클라이언트 수신 서버 권위를 규정하고, 미검증 sender 휴리스틱 대신 페이로드 무결성(호스트ID, 슬롯 점유, Stage, 단조 증가 Revision) 검증으로 정정.
- 미확인: 위험 ①·② — 구현자가 설치본으로 확인하고, 다르면 추측하지 않고 보고.
