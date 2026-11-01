# Semari 정식 설계 — Hexagonal(Ports & Adapters) Clean + UI MVVM

> **플랫폼·전송 최신 설계 우선 (2026-10-31 주석)**: 대상 플랫폼(WebGL·Windows·macOS 혼합, 전원 WebGL 방)과 네트워크 전송(Photon 매칭 + 호스트 권위 P2P)에 관한 서술은 이 문서보다 [`semari-cross-platform-networking.md`](semari-cross-platform-networking.md)(사용자 결정 D-X1~D-X3)와 [`semari-p2p-design.md`](semari-p2p-design.md)(추천 상세 설계), 실행 계획 [`2026-10-31-semari-p2p-implementation.md`](../superpowers/plans/2026-10-31-semari-p2p-implementation.md)이 우선한다. 아래 본문의 "Windows + macOS 네이티브", "Fusion Host Mode" 등은 작성 당시 기록이다. **계층·asmdef 경계·DI 수명·MVVM 설계의 권위는 계속 이 문서다.**

- 작성일: 2026-10-29
- 작성 역할: 계획자 (Claude Fable 5.1), 구현 배정: Claude Opus (사용자 배정 지속)
- **상태: 1단계 구현됨(2026-10-29, 승인 A1~A9) — 구현 보고는 [`docs/implementation/semari-lobby-implementation.md`](../implementation/semari-lobby-implementation.md).** 이 문서는 사용자가 "Hexagonal 기반 Clean + UI MVVM" 추천을 승인한 뒤 그 변형을 정식 설계로 채택한 결과이며, 아키텍처 상세 본문의 **권위 문서**다. 구현 계획은 [`docs/superpowers/plans/2026-10-29-semari-hexagonal-adoption.md`](../superpowers/plans/2026-10-29-semari-hexagonal-adoption.md)가 담당한다.
- 이전 문서: [`.agents/reports/semari-architecture-proposal.md`](../../.agents/reports/semari-architecture-proposal.md)(기획 추적·요구사항 ID·Photon 물리 규칙 출처), [`.agents/reports/semari-clean-variant-recommendation.md`](../../.agents/reports/semari-clean-variant-recommendation.md)(변형 비교, 채택됨). 두 문서와 충돌하면 이 문서가 우선한다.
- 다이어그램 원본: [`semari-dependencies.mmd`](semari-dependencies.mmd) · [`semari-network-flow.mmd`](semari-network-flow.mmd) · [`semari-lifetimes.mmd`](semari-lifetimes.mmd). 외부 업로드·CLI 설치 없이 Mermaid 소스만 둔다.

## 0. 확정 / 권장 / 구현 예정 구분

| 구분 | 항목 | 출처 |
|---|---|---|
| **사용자 확정** | 대상 플랫폼 Windows + macOS 네이티브 | 코디네이터 전달 2026-10-29 |
| **사용자 확정** | 네트워크 라이브러리 Photon (설치본 Fusion 2.0.12 + Physics Addon 2.0) | 〃 |
| **사용자 확정** | UniTask, VContainer | 〃 (프로필 conf `async_backend=unitask`, `dependency_injection=vcontainer`) |
| **사용자 확정** | Clean Architecture, Hexagonal 변형 + UI 내부 MVVM | 추천 문서 D-A·D-C 승인 |
| **권장 (이 문서에서 승인 요청)** | Presentation을 별도 asmdef로 분리 (추천 문서 D-B) → **기본안으로 채택 제안** | §2 |
| **권장 (승인 요청)** | Fusion 토폴로지 **Host Mode(Client Host)**, 호스트 단일 State Authority | §5 |
| **권장 (승인 요청)** | 프로필 `architecture=layered_clean` 유지, 그 외 미확정 값과 `confirmation_status=pending` 유지 | §8 |
| **구현 예정 (1단계)** | 로비 최소 수직 기능: 방 만들기(호스트) / 코드 참가(클라이언트) / 나가기 + 인원·상태 표시 | 계획서 |
| **구현 예정 (2단계 이후, 별도 승인)** | 레벨 스코프·동물·물리·역할 게이트·이모지·패스워드·양 OS 빌드 | §9 |
| **하지 않음** | 삭제된 옛 코드 730건 복원, 옛 씬·프리팹·애니메이션 수정, `ProjectSettings`·`Packages` 변경, Host Migration, WebGL | §7 |

## 1. 한 장 요약

안쪽 **Core**(Domain 규칙 + UseCase + Port 인터페이스, asmdef 1개, 엔진 참조 없음)와 바깥쪽 **Adapters**(Photon Fusion·입력·로컬 저장)·**Presentation**(View + ViewModel)·**Composition**(VContainer LifetimeScope만)으로 나눈다. 바깥은 안쪽을 보고 안쪽은 바깥을 모른다. 외부 시스템이 실제로 있는 곳(Photon 세션, Photon 복제 레벨 상태, PlayerPrefs)에만 Port를 둔다. UI는 MVVM이며 **ViewModel은 Port와 UseCase만 보고 Fusion 타입을 보지 않는다** — 이를 asmdef로 강제한다.

이전 메인 제안의 "4계층·asmdef 8개"는 이 3영역 + Composition으로 대체한다. 대응은 §2.3.

## 2. 영역과 asmdef

### 2.1 asmdef (1단계 5개, 2단계 이후 `Semari.Tests.PlayMode`·`Semari.Editor` 추가 가능)

| asmdef | 경로 | `references` (실제 asmdef 이름) | 규칙 |
|---|---|---|---|
| `Semari.Core` | `Assets/_Game/Semari/Scripts/Core/` | `UniTask` | `noEngineReferences: true`, `autoReferenced: false`. `UnityEngine`·Fusion·VContainer 사용 금지. Domain/UseCases/Ports 폴더 |
| `Semari.Adapters` | `Assets/_Game/Semari/Scripts/Adapters/` | `Semari.Core`, `UniTask`, `Fusion.Unity`, `VContainer` (2단계: `Fusion.Addons.Physics`, `Unity.InputSystem`, `Unity.Cinemachine`) | Port 구현, `NetworkBehaviour`, 입력, 저장. Presentation 참조 금지 |
| `Semari.Presentation` | `Assets/_Game/Semari/Scripts/Presentation/` | `Semari.Core`, `UniTask`, `VContainer`, `UnityEngine.UI`, `Unity.TextMeshPro` | View(MonoBehaviour) + ViewModel(순수 C#). **`Semari.Adapters`·`Fusion.*` 참조 금지**. DOTween은 precompiled DLL(자동 참조)이라 references에 적지 않음 |
| `Semari.Composition` | `Assets/_Game/Semari/Scripts/Composition/` | `Semari.Core`, `Semari.Adapters`, `Semari.Presentation`, `UniTask`, `VContainer` | LifetimeScope만. 유일하게 모든 영역을 보는 어셈블리 |
| `Semari.Tests.EditMode` | `Assets/_Game/Semari/Tests/EditMode/` | `Semari.Core`, `UniTask`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner` | `includePlatforms: ["Editor"]`, `defineConstraints: ["UNITY_INCLUDE_TESTS"]`. Adapters·Presentation 참조 금지, Port는 수제 더블 |

참조 이름 근거(실제 파일 확인): `Assets/ThirdParty/UniTask/Runtime/UniTask.asmdef`(name `UniTask`), `Assets/ThirdParty/Photon/Fusion/Runtime/Fusion.Unity.asmdef`(name `Fusion.Unity`), `Assets/Photon/FusionAddons/Physics/Fusion.Addons.Physics.asmdef`, `Library/PackageCache/jp.hadashikick.vcontainer@…/Runtime/VContainer.asmdef`(name `VContainer`), DOTween은 `Assets/ThirdParty/Demigiant/DOTween/DOTween.dll`.

### 2.2 "Core는 엔진 비의존"의 정확한 의미 (설계 결함 교정 ①)

`UniTask.asmdef`는 `noEngineReferences: false`이고 소스가 `UnityEngine`(PlayerLoop)을 직접 쓴다. 따라서 **`Semari.Core`가 UniTask를 참조하는 순간 Core는 "순수 무엔진 .NET 어셈블리"가 아니다.** 이 문서는 다음으로 정의한다.

- Core의 보장: `noEngineReferences: true`로 **Core 자신의 코드**가 `UnityEngine` 타입을 쓸 수 없다. Port 시그니처는 `UniTask`, `UniTask<T>`, `CancellationToken`, Domain DTO만 쓴다.
- Core의 비보장: Unity 밖 `dotnet test`에서 로드되지 않는다. 검증 대상은 **Unity EditMode 테스트**다(UniTask는 EditMode PlayerLoop에서 동작).
- 대안을 쓰지 않는 이유: Port 반환형을 `Task`/`ValueTask`로 바꾸면 모든 Port 구현에서 변환이 생겨 경계가 늘고 `async_backend=unitask` 확정과 어긋난다. Core에서 UniTask를 빼는 변경은 2단계 이후 실제 필요(외부 테스트 러너)가 생길 때만 재검토한다.

### 2.3 이전 4계층 제안과의 대응

| 메인 제안 (asmdef 8개) | 채택안 |
|---|---|
| `Semari.Domain` + `Semari.Application` | `Semari.Core` 하나 (폴더 `Domain/`, `UseCases/`, `Ports/`). 규칙이 커지면 폴더 이동 + asmdef 1개 추가로 분할 가능 |
| `Semari.Infrastructure` | `Semari.Adapters` (`Network/`, `Input/`, `Store/`, `Data/`) |
| `Semari.Presentation` | 동일 (D-B 기본안으로 별도 asmdef 유지) |
| `Semari.Composition` | 동일 |
| `Semari.Editor`, `Semari.Tests.PlayMode` | 1단계 미생성, 필요 시 추가 |
| `Semari.Tests.EditMode` | 동일, 참조는 `Semari.Core`만 |

메인 제안의 §1(요구사항 R1–R11), §7.2(권한 표), §7.3(탑승 불확실성), §8(세션 흐름), §9(플랫폼 제약), §12(D2–D8)는 그대로 유효하며 이 문서가 인용한다.

### 2.4 의존 방향 다이어그램

원본: [`semari-dependencies.mmd`](semari-dependencies.mmd)

```mermaid
flowchart TB
  subgraph Core["Semari.Core  (noEngineReferences: true)"]
    Domain["Domain<br/>SessionPhase · RoomState<br/>(2단계: AnimalStats · RoleGateRule · LevelClearRule)"]
    UseCases["UseCases<br/>SessionCoordinator · CreateRoom · JoinRoom · LeaveSession<br/>(2단계: EvaluateLevelClear · AdvanceLevel)"]
    Ports["Ports<br/>ISessionPort<br/>(2단계: ILevelStatePort · ILocalStorePort)"]
    UseCases --> Domain
    UseCases --> Ports
  end

  subgraph Adapters["Semari.Adapters"]
    Network["Network/<br/>FusionSessionAdapter : ISessionPort<br/>SemariRunnerCallbacks<br/>(2단계: LevelDirector · LevelStateBridge · AnimalController · Props)"]
    Input["Input/ (2단계)<br/>AnimalInputReader → Fusion OnInput"]
    Store["Store/ (2단계)<br/>PlayerPrefsStore : ILocalStorePort"]
  end

  subgraph Presentation["Semari.Presentation  (D-B: 별도 asmdef, 권장 기본안)"]
    VM["LobbyViewModel (순수 C#)"]
    View["LobbyView (MonoBehaviour, UGUI/TMP)"]
    View --> VM
  end

  Composition["Semari.Composition<br/>SemariRootLifetimeScope · SemariLobbyLifetimeScope<br/>(2단계: SemariLevelLifetimeScope · SemariNetworkObjectProvider)"]

  Tests["Semari.Tests.EditMode<br/>FakeSessionPort · SessionCoordinatorTests · UseCase 테스트"]

  UniTask[("UniTask<br/>asmdef noEngineReferences: false")]
  Fusion[("Fusion.Unity<br/>(2단계: Fusion.Addons.Physics)")]
  VContainer[("VContainer")]
  UnityUI[("UnityEngine.UI · Unity.TextMeshPro<br/>DOTween.dll(precompiled, 자동 참조)")]
  InputSystem[("Unity.InputSystem (2단계)")]

  Core --> UniTask
  Adapters --> Core
  Adapters --> UniTask
  Adapters --> Fusion
  Adapters --> VContainer
  Adapters -. 2단계 .-> InputSystem
  Presentation --> Core
  Presentation --> UniTask
  Presentation --> VContainer
  Presentation --> UnityUI
  Composition --> Core
  Composition --> Adapters
  Composition --> Presentation
  Composition --> VContainer
  Tests --> Core
  Tests --> UniTask
  Network -. 구현 .-> Ports
  Store -. 구현 .-> Ports

  Core -. 금지 .-> Adapters
  Core -. 금지 .-> Presentation
  Presentation -. 금지: Fusion 타입 불가 .-> Adapters
  Presentation -. 금지 .-> Fusion
  Adapters -. 금지 .-> Presentation
```

## 3. Port (실제 외부 경계에만)

| Port (Core 선언) | 외부 시스템 | 구현 (Adapters) | 단계 |
|---|---|---|---|
| `ISessionPort` | Photon Fusion 세션·Runner | `FusionSessionAdapter` | **1단계** |
| `ILevelStatePort` | Photon 복제 레벨 상태 | `LevelStateBridge` ← `LevelDirector`(ChangeDetector) | 2단계 |
| `ILocalStorePort` | PlayerPrefs | `PlayerPrefsStore` | 2단계 |

`ISessionPort` 1단계 계약(정확한 시그니처는 계획서 Task 2):
`UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken ct)` · `StartClientAsync(…)` · `UniTask ShutdownAsync()` · `event Action<RoomState> RoomChanged` · `event Action SessionEnded`. Fusion 타입은 시그니처에 나오지 않는다. 입력(Fusion `OnInput` 직결)·이모지 RPC·오디오·트윈에는 Port를 두지 않는다.

## 4. 수명과 비동기

### 4.1 VContainer 스코프 — 앱 수명 / 씬 수명 유스케이스 분리 (설계 결함 교정 ②)

이전 제안은 "UseCase 전부 Root Singleton"으로 적었다. Root(부모) 컨테이너의 Singleton은 자식 씬 스코프의 등록을 해결할 수 없으므로, `ILevelStatePort`(Level Scoped)를 생성자로 받는 UseCase를 Root에 두면 **컨테이너 빌드 시 해결 실패**다. 규칙:

- **Root 등록(Singleton)**: `FusionSessionAdapter`(`ISessionPort`, `IDisposable`), `SessionCoordinator`, 세션 UseCase(`CreateRoom`·`JoinRoom`·`LeaveSession`, 2단계 `SelectAnimal`·`SetReady`·`StartLevel`). 의존은 Root 등록만.
- **Lobby 씬 등록(Scoped)**: `LobbyViewModel`(`IDisposable`), `LobbyView`(`RegisterComponentInHierarchy`).
- **Level 씬 등록(Scoped, 2단계)**: `LevelStateBridge`(`ILevelStatePort`), `EvaluateLevelClearUseCase`·`AdvanceLevelUseCase`(★ Root가 아님), `SemariNetworkObjectProvider`.
- 검사 규칙: **Singleton 생성자는 Scoped 타입을 받지 않는다.** 코드 리뷰 항목으로 고정한다.
- Fusion이 스폰하는 `NetworkObject`는 컨테이너에 등록하지 않고 `SemariNetworkObjectProvider`가 스폰 직후 `InjectGameObject`로 주입한다(2단계). 스폰 객체의 `LifetimeScope.Find` 글로벌 조회는 금지.
- 옛 `GameLifetimeScope`의 Root 부재 Fallback 등록은 계승하지 않는다.

원본: [`semari-lifetimes.mmd`](semari-lifetimes.mmd)

```mermaid
flowchart TB
  subgraph App["앱 수명 — SemariRootLifetimeScope (VContainerSettings.RootLifetimeScope 프리팹, DontDestroyOnLoad)"]
    direction TB
    Adapter["FusionSessionAdapter : ISessionPort, IDisposable<br/>Lifetime.Singleton<br/>Dispose: CTS Cancel+Dispose → 살아있는 Runner Shutdown"]
    Coord["SessionCoordinator<br/>Lifetime.Singleton (상태·진입 게이트)"]
    SessionUC["CreateRoomUseCase · JoinRoomUseCase · LeaveSessionUseCase<br/>Lifetime.Singleton (무상태, Root 의존만 주입)"]
    SessionUC --> Coord
    SessionUC --> Adapter
  end

  subgraph Lobby["씬 수명 — SemariLobbyLifetimeScope (Semari_Lobby.unity, 부모 = Root)"]
    direction TB
    LobbyVM["LobbyViewModel : IDisposable<br/>Lifetime.Scoped<br/>구독: Coord.PhaseChanged, Adapter.RoomChanged → Dispose에서 해제"]
    LobbyView["LobbyView (MonoBehaviour)<br/>RegisterComponentInHierarchy<br/>LifetimeScope 자식 트랜스폼 아래 배치"]
    LobbyView --> LobbyVM
  end

  subgraph Level["씬 수명 — SemariLevelLifetimeScope (2단계, Level_NN.unity, 부모 = Root)"]
    direction TB
    Bridge["LevelStateBridge : ILevelStatePort<br/>Lifetime.Scoped (순수 C#, IsDisposed 플래그)"]
    LevelUC["EvaluateLevelClearUseCase · AdvanceLevelUseCase<br/>Lifetime.Scoped (★ Root가 아님 — Level Port를 받으므로)"]
    Provider["SemariNetworkObjectProvider : INetworkObjectProvider<br/>Lifetime.Scoped → 스폰 직후 InjectGameObject"]
    LevelUC --> Bridge
    Provider --> LevelUC
  end

  subgraph Net["네트워크 수명 — Fusion이 소유 (씬·스코프와 무관)"]
    direction TB
    RunnerGO["NetworkRunner GameObject<br/>Adapter가 생성, DontDestroyOnLoad<br/>Runner.Shutdown()이 GameObject 파괴"]
    NetObjs["NetworkObject (2단계: LevelDirector · Animal · Props)<br/>Fusion Spawn/Despawn, 컨테이너에 등록하지 않음<br/>Despawned()에서 Bridge 참조 해제"]
    RunnerGO --> NetObjs
  end

  LobbyVM --> Coord
  LobbyVM --> Adapter
  Adapter --> RunnerGO
  NetObjs -. 주입만 .-> Provider
  NetObjs -. ChangeDetector → .-> Bridge

  Lobby -. 부모 .-> App
  Level -. 부모 .-> App

  SessionUC -. "금지: Level Scoped Port를 생성자 캡처" .-> Bridge
```

### 4.2 UniTask 취소 — "대기 취소 ≠ 원작업 중단" (설계 결함 교정 ③)

- 모든 async 메서드는 마지막 인자로 `CancellationToken`을 받는다. View는 `MonoBehaviour.destroyCancellationToken`을 넘긴다.
- Fusion `StartGame`은 `Task<StartGameResult>`를 반환한다. **`Task → UniTask` 변환은 `FusionSessionAdapter` 한 곳**이며 `AsUniTask().AttachExternalCancellation(ct)`를 쓴다.
- `AttachExternalCancellation`은 **호출자 대기만 끊고 Fusion 원작업을 중단하지 않는다.** 취소 뒤 늦게 성공한 StartGame이 Runner를 살려 둘 수 있으므로, Adapter가 원 `Task`를 계속 관찰해 완료되면 `Runner.Shutdown()`으로 정리한다(계획서 Task 4 `CleanupLateStartAsync`). 취소 토큰은 중복 Start 방지 수단이 아니다.
- 중복 Start·Leave 방지는 **Core `SessionCoordinator`의 상태 게이트**(`Phase` + `IsTransitioning`)가 담당한다. EditMode로 검증된다.
- `FusionSessionAdapter.Dispose()`: 자기 CTS Cancel+Dispose → 살아 있는 Runner Shutdown. VContainer가 Root 스코프 파괴 시 호출한다.
- `async void` 금지, fire-and-forget은 `UniTaskVoid` + `.Forget()`(UI 버튼 핸들러)만. 타임아웃은 `CancelAfterSlim`. 스레드풀 API 미사용.

## 5. 네트워크 흐름과 토폴로지

### 5.1 흐름 (1단계 실선, 2단계 점선)

원본: [`semari-network-flow.mmd`](semari-network-flow.mmd)

```mermaid
sequenceDiagram
  autonumber
  participant View as LobbyView<br/>(Presentation, MonoBehaviour)
  participant VM as LobbyViewModel<br/>(Presentation, 순수 C#)
  participant UC as CreateRoomUseCase / JoinRoomUseCase<br/>(Core)
  participant Coord as SessionCoordinator<br/>(Core, 상태·진입 게이트)
  participant Port as ISessionPort<br/>(Core 선언)
  participant Adapter as FusionSessionAdapter<br/>(Adapters, Port 구현)
  participant Runner as NetworkRunner<br/>(Fusion, Adapter 소유)
  participant Photon as Photon Cloud

  Note over View,Photon: 1단계 — 방 만들기(호스트) 또는 코드 참가(클라이언트)
  View->>VM: func_OnCreateClicked / func_OnJoinClicked (destroyCancellationToken 전달)
  VM->>UC: ExecuteAsync(roomCode, ct)
  UC->>Coord: TryBeginConnect()
  alt Offline이 아니거나 전환 중
    Coord-->>UC: false
    UC-->>VM: SessionOperationResult.Rejected
  else 게이트 통과 (Offline → Connecting)
    Coord-->>UC: true
    UC->>Port: StartHostAsync / StartClientAsync(roomCode, ct)
    Port->>Adapter: (구현)
    Adapter->>Runner: new GameObject + AddCallbacks + StartGame(StartGameArgs)
    Runner->>Photon: 세션 생성 / 참가 (Task<StartGameResult>)
    Note over Adapter: Task → UniTask 변환은 이 한 곳.<br/>AttachExternalCancellation(ct)는 대기만 끊음.<br/>취소 뒤 늦게 성공한 StartGame은 Adapter가 Shutdown으로 정리.
    Photon-->>Runner: StartGameResult
    Runner-->>Adapter: result
    Adapter-->>UC: SessionResult (Success / Failed / Cancelled)
    UC->>Coord: CompleteConnect(success)
    Coord-->>VM: PhaseChanged(InRoom 또는 Offline)
    UC-->>VM: SessionOperationResult
  end
  VM-->>View: StatusTextChanged / CanConnectChanged

  Note over Runner,View: 참가 인원 변화 (복제 상태 → Port 이벤트 → ViewModel 한 방향)
  Photon-->>Runner: 플레이어 접속/이탈
  Runner->>Adapter: INetworkRunnerCallbacks.OnPlayerJoined / OnPlayerLeft
  Adapter->>Adapter: ActivePlayers 집계 → RoomState DTO
  Adapter-->>VM: ISessionPort.RoomChanged(RoomState)
  VM-->>View: StatusTextChanged("InRoom 2/3")

  Note over Runner,Coord: 세션 종료 (호스트 이탈·연결 끊김·나가기)
  Runner->>Adapter: OnShutdown(reason)
  Adapter-->>Coord: ISessionPort.SessionEnded → ForceOffline()
  Coord-->>VM: PhaseChanged(Offline)

  Note over Runner,VM: 2단계 — 레벨 상태 (이 계획에서 구현하지 않음)
  Runner-->>Adapter: LevelDirector [Networked] 복제 → ChangeDetector
  Adapter-->>VM: LevelStateBridge : ILevelStatePort.Changed(LevelSnapshot)
  Note over VM: ViewModel은 Fusion·NetworkBehaviour를 참조하지 않음 (Presentation asmdef가 Fusion 미참조)
```

### 5.2 토폴로지 — Host Mode는 **권장안** (설계 결함 교정 ④)

사용자 확정은 **Photon 사용**까지다. Host Mode(Client Host)·호스트 단일 State Authority는 계획자 권장이며 근거는 메인 제안 §7.1(공식 선택 가이드: 2–4인·물리 중심 → Client Host, Physics Addon 예측은 Host/Server 전용). 1단계 코드에서 토폴로지가 드러나는 곳은 `FusionSessionAdapter`의 초기 접속 `GameMode.Host` / `GameMode.Client` enum뿐이지만, 이는 예시일 뿐 **Shared↔Host 전환이 enum 교체로 끝난다는 뜻이 아니다.** 전환은 객체별 State Authority 배치(§5.3 표), Physics Addon 예측 가능 여부, `NetworkRigidbody3D`·`NetworkTransform` 동기화 구성, 탑승(R4) 방식 전체를 다시 설계하고 검증해야 하는 토폴로지 재설계다(메인 제안 §9.2, 공식 Shared 문서 "모드 전환은 원활하지 않음"). Core·Presentation은 영향받지 않지만 Adapters는 별도 설계·승인 대상이다. **이 계획 승인이 Host Mode 승인을 포함하는지 승인 항목(계획서 §승인 항목 A3)으로 분리**했으며, 승인 전에는 토폴로지 의존 기능(권한 분기·물리 예측·탑승)을 구현하지 않는다.

### 5.3 PlayerRoot 물리 예측과 Domain 규칙의 경계 (설계 결함 교정 ⑤, 2단계 적용)

| 책임 | 위치 | 내용 |
|---|---|---|
| 입력 예측·재시뮬 | `Adapters/Network/AnimalController`(`NetworkBehaviour`) `FixedUpdateNetwork` + `GetInput` | 각 클라이언트가 자기 동물 이동만 예측. 결정론적 이동 코드는 양쪽에서 동일 실행 |
| 상자 예측·보간 | Fusion Physics Addon(`NetworkRigidbody3D`, `RunnerSimulatePhysics3D`) | 게임 코드는 결과만 소비 |
| 호스트 전용 판정·힘 적용 | `AnimalController` / `PushableBox`의 `HasStateAuthority` 분기 | `AddForce`·`isKinematic`·스폰은 호스트만 |
| **규칙 판정** | `Core/Domain/RoleGateRule.CanPush(AnimalStats, requiredPushStrength)` 등 순수 함수 | 입력은 값, 출력은 bool. Unity·Fusion 타입 없음. EditMode 검증 |

Domain은 "할 수 있는가"만 답하고, "언제·누가 물리에 적용하는가"는 Adapter가 Fusion 권한 규칙으로 결정한다. Domain 함수를 예측 틱에서 호출하는 것은 허용(순수 함수라 재시뮬 안전)하지만, Domain에 틱·권한 개념을 넣지 않는다.

## 6. UI — MVVM (Presentation 내부 패턴)

- View(MonoBehaviour)는 표시·입력·수명만. `[Inject] Construct(ViewModel)`, 버튼 리스너는 `OnEnable`/`OnDisable` 쌍, 콜백 `func_` 접두, fire-and-forget은 `UniTaskVoid`.
- ViewModel(순수 C#, `Lifetime.Scoped`, `IDisposable`)은 UseCase·Port 이벤트만 구독하고 `event Action<T>`로 View에 알린다. Fusion 타입을 보지 않는다 — `Semari.Presentation` asmdef가 `Fusion.*`·`Semari.Adapters`를 참조하지 않으므로 컴파일로 강제된다(D-B 기본안).
- D-B를 생략하면(Presentation을 `Semari.Adapters`에 합침) 이 강제가 사라져 린트 의존이 된다. 그래서 **별도 asmdef를 기본안**으로 두고 승인 항목으로 명시한다.

## 7. 보존·불변 항목 (설계 결함 교정 ⑥)

- 삭제된 옛 코드 730건(`Assets/_Game/Scripts` 422, `Assets/_Game/Tests` 204, `Assets/docs` 등)은 **복원하지 않는다.** 새 Semari 모듈은 승인 A9 대안 루트 `Assets/_Game/Semari/`(`Scripts/`·`Tests/EditMode/`·`Prefabs/`·`Scenes/`) 아래 신규 폴더에만 만든다.
- 옛 씬(`TitleScene`·`OutGameScene`·`GameScene`), 옛 프리팹(`Player*.prefab`, `[NetworkSystem]`, `RootLifetimeScope.prefab` 등), `Art_2D/Animations/**`(애니메이션 클립·override controller), `Assets/Scripts/` 잔재 4파일은 **수정·삭제하지 않는다.** 삭제 여부는 메인 제안 D4로 사용자 결정.
- 모듈 루트는 계획서 승인 A9에서 **대안 `Assets/_Game/Semari/`로 확정**되었다(삭제 경로와 무충돌, `Assets/_Game/Scripts.meta` 재생성 없음). 실제 경로는 [`docs/implementation/semari-lobby-implementation.md`](../implementation/semari-lobby-implementation.md) 참조.
- 1단계가 건드리는 기존 자산은 `Assets/_Game/Data/VContainerSettings.asset`의 `RootLifetimeScope` 참조 1곳뿐이다(옛 프리팹은 스크립트 GUID가 프로젝트에 없어 Missing Script 상태로 확인됨 — 그대로 두면 Root 스코프가 생성되지 않음). 승인 항목 A4.
- `ProjectSettings/**`·`Packages/**`·프로필 conf는 1단계에서 변경하지 않는다.

## 8. 프로필 영향 (제안, 반영은 별도 승인)

`architecture=layered_clean` 유지(프로필 문서가 "레이어 이름은 달라도 되며 의존 방향이 기준"이라 Hexagonal을 이 값으로 표현). `confirmation_status=pending`·`tween_backend=unknown` 등 미확정 값은 그대로 둔다. 1단계 컴파일 확인은 프로필 상태와 무관하게 필수다.

## 9. 단계 분리 (1단계만 이번 계획)

| 단계 | 범위 | 별도 승인 |
|---|---|---|
| **1. 로비 최소 수직 기능** (이번 계획) | asmdef 5개, Core 세션 규칙 + EditMode 테스트, `FusionSessionAdapter`, `LobbyViewModel/View`, Root·Lobby 스코프, `Semari_Lobby.unity` | 이 계획 승인 |
| 2. 레벨 스코프·동물 | `SemariLevelLifetimeScope`, `SemariNetworkObjectProvider`, `LevelDirector`·`LevelStateBridge`·`ILevelStatePort`, `AnimalController`·입력, `AnimalStatsAsset`, 동물 선택·Ready·3명 시작 | 필요 |
| 3. 물리 스파이크 | 강아지+상자, 햄스터 탑승 발판 상속 (메인 제안 §7.3) | 필요 |
| 4. 역할·규칙 | `RoleGateRule`·`LevelClearRule`·Props, `EvaluateLevelClearUseCase` | 필요 |
| 5–7. 레벨 1·이모지·패스워드·양 OS 빌드 | 메인 제안 §10 | 필요 |

## 10. 남은 결정 (이 문서에서 닫히지 않은 것)

메인 제안 D2(초대 방식: 방 코드 권장)·D3(Fusion 2.0.12 유지 권장)·D4(옛 씬·프리팹 삭제)·D5(Photon Voice 1차 제외)·D6(DOTween 확정)·D7(`uwindowcapture` 제거)·D8(실패 조건·레벨 수)는 미결이며 1단계에 영향 없다. 1단계 승인 항목은 계획서 §승인 항목 참조.
