# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## 0. 먼저 읽을 것

`.agents/AGENTS.md`가 이 저장소의 에이전트 진입점이며, **구현 주체·검증 실행 권한에 관해서는 이 파일보다 우선**합니다. 핵심만 옮기면:

- 사용자가 명시적으로 요청하지 않은 검증(테스트, 빌드, 린트)은 실행하지 않고 `not_run`으로 기록한다. `not_run`을 통과로 해석하지 않는다.
- 구현 전 전체 계획에 대한 사용자 승인을 받는다.
- 확정 프로필은 `.agents/config/project-profile.conf` (`confirmation_status=confirmed`). 이 값이 활성 규칙을 결정한다: `architecture=mvvm`, `dependency_injection=vcontainer`, `async_backend=mixed`, `tween_backend=dotween`, `render_pipeline=urp`, `response_language=ko`. 대상 플랫폼은 WebGL(주 대상)과 Standalone이며 **Android는 대상이 아니다**(2026-11-13 사용자 정정).

`.agents/`는 **git에 추적되지 않습니다**. 워크트리마다 별도 사본이므로 한쪽 프로필을 고쳐도 다른 쪽은 따라오지 않습니다.

## 1. 프로젝트

Unity `6000.3.19f1` + Photon Fusion 2 기반 협동 잠입·탈출 멀티플레이어 게임. URP, VContainer(DI), UniTask, DOTween, Input System(New).

운영 씬은 `Assets/_Game/Scenes/`의 `Bootstrap` → `Lobby` → `Level01`이다. `Bootstrap`을 실행하면 로비로 자동 진입한다. `LevelEntry`는 기존 Fusion 어댑터의 정상 호출을 위한 호환 씬으로 유지한다. 옛 `GameScene`과 `OutGameScene`은 제거했다.

## 2. 명령어

**CLI 빌드·테스트 스크립트는 없습니다.** 테스트와 컴파일 확인은 Unity Editor를 거쳐야 하며, `com.coplaydev.unity-mcp`(MCP for Unity)가 설치되어 있어 Editor 연결로 수행합니다.

### 테스트

Editor 메뉴 `GW_Devpirot/Tests/*` — `Assets/_Game/Scripts/Editor/ProjectTestRunnerMenu.cs`가 TestRunnerApi로 실행하고 결과를 `Temp/GW_Devpirot-PlayMode-TestResults.xml`(NUnit XML)에 씁니다.

| 메뉴 | 대상 |
|---|---|
| Run All PlayMode | `GW_Devpirot.PlayMode.Tests` 전체 |
| Run Network Room Fixture | `NetworkRoomLockAndJoinTest` |
| Run Title Stability Fixture | `TitleSceneStabilityTest` |
| Run Emoji Card Lifecycle Fixture | `InventoryLogicPrecisionTest` |
| Run Feature Asset Contracts | `FeatureAssetContractPlayModeTests` |
| Run Runtime Presentation Fixture | `RuntimePresentationPlayModeTests` |

다른 픽스처 하나만 돌리려면 `RunPlayModeTests("GW_Devpirot.Tests.<FixtureName>")` 형태로 메뉴를 추가합니다(필터는 `groupNames = ^<name>`). EditMode 테스트(`GW_Devpirot.EditMode.Tests`, `Assets/_Game/Tests/EditMode/`)는 이 메뉴가 다루지 않으므로 Test Runner 창에서 실행합니다.

### 정적 검사

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
```

`check-architecture.sh`와 `ci/pre-commit-checks.sh`는 위 스크립트로 `exec` 위임하는 얇은 래퍼일 뿐 별도 검사가 아닙니다. PowerShell 동등 진입점(`.ps1`)은 같은 규칙 ID와 종료 코드를 씁니다.

**기존 부채 베이스라인** (2026-08-17 기준, 새 실패와 구분할 것):

| 등급 | 코드 | 건수 |
|---|---|---|
| 오류 | MVVM001 (View가 Model 직접 참조) | 111 |
| 경고 | DOC001 (XML 헤더 누락) | 1260 |
| 경고 | STYLE001 | 40 |
| 경고 | UNITYNULL001 | 22 |

기타: `bash .agents/tests/run-tests.sh` (하네스 자체 계약 테스트), `bash .agents/scripts/setup/check-agent-tooling.sh --check` (도구 상태, 읽기 전용), `Scripts/Tools/DocHeaderValidator.ps1` (XML 헤더 검증).

### Unity 워크트리 격리

Git linked worktree에서 Unity 작업 시 **워크트리 1 : Unity Editor 1 : MCP 인스턴스 1**을 지킵니다. MCP 도구를 쓰기 전 물리 `projectRoot` exact match, `Name@hash`, `ready_for_tools=true`를 확인하고, 바인딩이 `ready`가 아니면 다른 Editor나 메인 checkout으로 우회하지 말고 중단합니다. 상세는 `.agents/docs/onboarding/unity-worktree-mcp.md`.

## 3. 아키텍처

### 어셈블리와 레이어

`Assets/_Game/Scripts`가 `GW_Devpirot.Main` asmdef 하나이고, 하위 폴더의 숫자 접두사가 레이어 순서입니다.

```
00_Systems     DI 스코프, 씬 수명, 라운드/미션 순수 로직, 오디오, 미니맵 투영
01_Managers    GameManager(1285줄) — 라운드 진행의 서버 권한 중심축
02_Network     NetworkManager(1159줄), 연결 FSM, 세션 정책, 스폰
03_Player      플레이어 행동·물리
04_Items       아이템 DTO/데이터
05_Interfaces  IInteractable, IPickable, IDestructible
05_Projectiles 투척체
06_UI          View + ViewModel (Common / Lobby / InGame / Title / SettingsUI)
08_Props       상호작용 오브젝트
99_Automation  멀티플레이어 자동화 테스트 에이전트
99_Editor      씬 셋업, 미니맵 베이커 등 Editor 도구
```

Editor 전용 코드는 `Scripts/Editor`(`GW_Devpirot.Editor` asmdef)와 `99_Editor` 두 곳에 나뉘어 있습니다. 테스트는 `Assets/_Game/Tests`(PlayMode)와 `Assets/_Game/Tests/EditMode`.

### DI — VContainer 3계층 스코프

여러 파일을 읽어야 파악되는 핵심 구조입니다.

- **`RootLifetimeScope`** (씬을 넘어 유지): `SessionContextService`, `NetworkConnectionStateModel`, `IRoomAccessValidator`, `SplashSessionState`, `IGameAudioService`, `NetworkManager`. 자동화 진입점 `MultiplayerTestAgent`도 여기 등록.
- **`LobbyLifetimeScope`** / **`GameLifetimeScope`**: 씬별 ViewModel과 View. `GameLifetimeScope`는 Root가 없는 상태로 GameScene을 직접 열었을 때를 위해 `RegisterNetworkManagerFallback` / `RegisterAudioServiceFallback`을 갖고 있습니다 — 씬 단독 실행이 가능한 이유입니다.
- **View 등록 규칙**: 반드시 `RegisterComponentInHierarchy<T>()`를 씁니다. `SerializeField`로 View를 직접 참조해 등록하는 방식은 금지되어 있습니다(스코프 파일 주석에 명시).
- **`VContainerNetworkObjectProvider`**: Fusion이 스폰한 `NetworkObject`에도 주입이 걸리게 하는 다리. 네트워크 프리팹이 DI를 받는 경로입니다.

순수 로직은 MonoBehaviour에서 분리되어 EditMode 테스트가 가능합니다 (`RoundObjectiveLogic`, `MissionProgressLogic`, `InGameHUDLogic`, `MinimapProjection`, `RoundClueDistributor`, `PlayerCharacterSelectionLogic` 등). **새 게임 규칙은 이 패턴을 따라 순수 클래스로 빼고 EditMode 테스트를 붙이는 것이 이 저장소의 관행입니다.**

### 네트워크

`NetworkManager`가 Fusion 세션·Runner 조작의 **단일 진입점**입니다. UI는 Runner를 직접 만지지 않고 ViewModel 명령만 호출합니다.

- `NetworkConnectionStateModel`이 10개 상태 FSM을 관리: `Idle → JoiningLobby → Lobby → CreatingRoom → JoiningRoom → RoomWaiting → LoadingGame → InGame → Disconnecting → Recovering`. Runner 생성/시작/종료는 비동기 게이트로 직렬화하고 모든 작업이 `NetworkOperationResult`(성공/실패/취소/중복거절)를 반환합니다.
- 대기실 준비 장벽 — `NetworkPlayerInfo.RoomState`: `Connected → ProfileReady → Ready → SceneLoading → SceneLoaded → Spawned`. 호스트는 전원 `Ready`일 때만 시작할 수 있고, 시작 시 세션 `RoomPhase`를 `LoadingGame`으로 바꿔 신규 참가를 차단합니다.
- 세션 공개 속성: `HostName`, `RoomPhase`, `AllowQuickJoin`, `IsLocked`, `RoomDisplayName`, `RoomVersion`, `TestMode`. **비밀번호 원문·해시는 공개 속성에 저장하지 않습니다** — `IsLocked`만 노출하고 참가 시 호스트가 Connection Token을 검증합니다.

현재 Semari 네트워크 설계는 `docs/architecture/semari-p2p-design.md`와 사용자의 최신 지시를 따릅니다.

## 4. 사양 문서 — 구현의 권위

현재 Semari 게임 규칙은 사용자의 최신 지시와 다음 설계 문서를 기준으로 확인합니다.

- **`docs/superpowers/specs/2026-10-30-semari-game-design.md`** — 현재 Semari 게임 설계.
- **`docs/architecture/semari-p2p-design.md`** — 현재 Semari P2P 네트워크 설계.
- **`docs/superpowers/plans/YYYY-MM-DD-<slug>.md`**, **`docs/superpowers/specs/`** — 작업 단위 계획·설계 문서. 새 기능 작업은 여기에 계획 문서를 남기는 흐름을 따릅니다.
- `.agents/docs/design-docs/`, `exec-plans/`, `product-specs/`에 템플릿이 있습니다.

## 5. 코딩 컨벤션

`README.md`가 원본이고 `.agents/docs/coding-standards/`가 강제 규칙입니다.

- 네이밍: 클래스·메서드·프로퍼티 `PascalCase`, private/internal 필드 `m_` + `camelCase`, 인터페이스 `I` 접두, UI 콜백 `func_` 접두, bool은 `is`/`has`/`can` 시작.
- **모든 클래스·메서드에 XML 헤더** (`xml_documentation_policy=all_methods`):
  ```csharp
  /// <summary>
  /// [기능]: 이 클래스가 수행하는 주요 역할.
  /// [작성자]: 윤승종
  /// </summary>
  ```
  기존 코드를 수정할 때는 `[수정 날짜]`, `[마지막 수정 작성자]`, `[수정 내용]`을 덧붙이는 패턴이 널리 쓰입니다.
- `#region`으로 블록 구분, **리전 이름은 한글** (`#region 내부 필드 (Private Fields)`, `#region 네트워크 콜백 (Network Callbacks)` 등).
- `Debug.Log`는 한글이며 `[ClassName]` 접두를 붙입니다: `Debug.Log($"[NetworkManager] 플레이어가 접속했습니다: {player}");`
- 비동기는 UniTask. **`async void` 금지 → `async UniTaskVoid`.** 트위닝은 DOTween.
- `Update` 루프에서 할당(`new`), 박싱, LINQ 금지 (Zero Allocation).

### 커밋

**`README.md`의 `[태그] 내용` 형식을 따릅니다.** 태그는 대괄호 + PascalCase, 본문은 한글입니다.

```
[Feat] 로비 UI 구현
[Fix] 네트워크 연결 오류 수정
[Refactor] 플레이어 이동 로직 최적화
```

브랜치는 `feature/기능명`.

기존 이력에는 Conventional Commits(`feat:`, `fix:`, `docs:`, `chore:`, `test:`)로 남은 커밋이 많지만, **규칙은 README가 우선입니다.** 이력 형식을 보고 따라가지 마십시오.

## 하네스 준수 (최우선 — 이탈 금지)

- 모든 세션과 서브 에이전트는 세션 시작 시와 각 Task 착수 전에 이 실행 루트의 `.agents/AGENTS.md`를 직접 읽고 적용한다. 읽지 않은 상태로 계획·구현·검증·커밋을 진행하지 않으며, 준수가 불확실하면 다시 읽는다. 완료 보고에는 하네스 핵심 규칙 준수 여부를 명시한다.
- 현재 하네스 운영의 권위는 새 `.agents/AGENTS.md`와 연결 문서이며, 프로필 상태의 권위는 실제 `.agents/config/project-profile.conf`다. 기존 본문의 `confirmed`·Unity 버전·기술 스택 설명은 실제 conf의 현재 상태를 대신하지 않는다. 이번 초기 감지는 `pending` 후보이며, 사용자 확인 없이 확정하거나 새 프로젝트 아키텍처 승인으로 해석하지 않는다.
- Unity 작업은 `.agents/docs/onboarding/unity-cli.md`와 `.agents/docs/onboarding/unity-worktree-cli.md`를 우선 따른다. 기존 본문의 옛 MCP 안내와 현재 없는 `.agents/skills/unity-cli/SKILL.md`·`.agents/skills/unity-pipeline/SKILL.md` 참조 대신 이 현행 CLI·Pipeline 가이드를 운영 진입점으로 사용한다.
- 기존 게임·아키텍처·명명·커밋 규칙과 제품 사양은 보존하며, 이 절은 최신 범용 하네스의 운영 라우팅만 추가한다. 현재 사용자 승인 범위와 검증 권한을 넓히지 않고, 미실행 검증은 `not_run`으로 기록한다.
- 실패 시 `.agents/docs/troubleshooting/README.md`의 색인을 확인하고 해당 양식으로 기록한다. Claude hook의 설정 등록과 실제 강제 동작 증거를 구분하며, 설치만으로 Codex에서 보호 hook이 실행된다고 주장하지 않는다.
