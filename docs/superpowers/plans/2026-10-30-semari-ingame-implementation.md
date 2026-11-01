# Semari 인게임 구현 계획 — 로비 이후부터 첫 퍼즐·재시작·클리어/실패, 그리고 전체 사양 로드맵

- 작성일: 2026-10-30 · 계획자: Claude Opus 5.5 (Orca worker `task_50565c9ae91e`, 사용자 상시 배정 "계획자 오푸스 / 구현자 안티그래비티") · 조율·독립 정적 리뷰: Codex 메인
- **상태: 계획(초안) — 사용자 전체 승인 대기. 이 문서의 어떤 코드·파일도 아직 만들어지지 않았다. 구현·컴파일·테스트·실접속 검증은 하나도 수행하지 않았다.**
- 근거 자료(독립 정리, 합치지 않음):
  - 기획서 [`2026-10-30-semari-game-design.md`](../specs/2026-10-30-semari-game-design.md) (`G-01`~`G-30`, 원본 `Semari_261029.pdf`)
  - 능력·장치 [`2026-10-30-semari-character-abilities-devices.md`](../specs/2026-10-30-semari-character-abilities-devices.md) (`A-00`~`A-22`, 원본 `Semari - 캐릭터 능력 및 인게임 장치_1027.pdf`)
  - 원본 보관·우선순위 [`docs/references/semari/README.md`](../../references/semari/README.md)
- 상위 설계(변경하지 않음): [`semari-hexagonal.md`](../../architecture/semari-hexagonal.md)(권위), [`semari-basic-lobby.md`](../../architecture/semari-basic-lobby.md), 구현 보고 [`semari-basic-lobby-implementation.md`](../../implementation/semari-basic-lobby-implementation.md)
- 흐름도: [`docs/architecture/semari-ingame-flow.mmd`](../../architecture/semari-ingame-flow.mmd)
- **크로스 플랫폼 갱신(2026-10-30, worker `task_4de126f73ce9`)**: 최신 사용자 지시(WebGL + Standalone 혼합, 전원 WebGL 방 지원). **토폴로지 사용자 결정(2026-10-30, worker `task_dd7382b8d0ad`)**: "서버 는 직접 구현 임 호스트 방식으로", "포톤은 일단 무료 범위에서 사용", 정정 지시 "매칭은 포톤 실시간 플레이는 p2p" → D-X1 Photon 매칭 + 플레이어 호스트 권위 별도 P2P(Standalone·WebGL 모두 호스트 가능), D-X2 Photon 무료 범위 우선 확정, D-X3 직접 P2P 우선 + 실패 시 무료 범위 relay 폴백 허용 확정(relay 서비스·한도·약관 미선정). 근거: [`semari-cross-platform-networking.md`](../../architecture/semari-cross-platform-networking.md). §3~§5의 Fusion 전용 상세(`NetworkBehaviour`·`GetInput`·`NetworkRigidbody3D` 등)는 P2P 전송에 그대로 재사용할 수 없어 **재검토 보류 초안**이다.
- **P2P 상세 계획 갱신(2026-10-31, worker `task_8c13d0f559e6`)**: §3~§5의 Fusion 전용 상세(재검토 보류 초안)를 대체하는 **전송·복제·수명 실행 계획의 권위는 [`2026-10-31-semari-p2p-implementation.md`](2026-10-31-semari-p2p-implementation.md)**, 설계는 [`semari-p2p-design.md`](../../architecture/semari-p2p-design.md)다. 이 문서의 기능 범위·결정 D-01~D-29·Phase P1~P6·수용 조건 AC-P1-01~20·§9 요구 추적표(G-01~G-30, A-00~A-22, 53건)는 그대로 권위로 유지하며, 새 계획 §6이 Fusion 항목별 대체 대응을 기록한다.
- 적용 하네스: `.agents/AGENTS.md`, 프로필 `.agents/config/project-profile.conf`(**`confirmation_status=pending` 유지** — Core·Optimization Base 강제, `layered_clean`·`vcontainer`·`unitask` 프로필은 참고이나 사용자 확정 스택이므로 설계 기준으로 따름), Core `architecture-principles`·`unity-safety`, Profiles `layered-clean`·`dependency-injection`·`async`, `onboarding/parallel-work.md`·`agent-tooling.md`.

---

## 0. 고정 사항 (이 계획이 바꾸지 않는 것)

| 구분 | 내용 |
|---|---|
| 사용자 확정 | **WebGL(PC 브라우저) · Windows · macOS 크로스 멀티플레이**(X-01), **전원 WebGL 방 지원**(X-02, Standalone 호스트 의무 금지), Photon 매칭 유지(X-03 — 현 Fusion 로비는 구현 사실, 구체 매칭 SDK 미정), UniTask, VContainer, Hexagonal(Ports & Adapters) Clean + UI MVVM, 모듈 루트 `Assets/_Game/Semari` |
| 사용자 확정(토폴로지) | **D-X1 Photon 매칭 + 별도 P2P 실시간 플레이**: Photon은 방 생성·참가·발견, 실시간 게임은 플레이어 1명(호스트)이 게임·서버 로직 권위를 직접 구현하는 P2P. Standalone·WebGL 모두 호스트 가능(WebGL 호스트 필수 허용). Fusion Host의 Photon relay로 대체하지 않음. **D-X2 Photon 무료 범위 우선**(현재 앱 실제 플랜, Realtime 단독 시 적용 플랜 확인 `not_run`) |
| 미결정 | relay 서비스·무료 한도·약관 선정(D-X3 폴백 허용은 확정, Photon 게임 relay 자동 대체 없음), P2P 전송 기술(WebRTC DataChannel 후보 — `com.unity.webrtc`는 WebGL 미지원), 로비 매칭 경로(Fusion 유지 vs Photon Realtime), 브라우저 호스트 안정성 정책, 무료 한도 측정. 현 로비의 `GameMode.Host/Client`는 구현 사실 |
| 원문 사실, 별도 결정 | 초대 링크(G-24) — 이번 지시 범위 밖, 방 참가는 현행 방 코드 유지 |
| 배제 (G-26~G-28) | 파밍·재화·성장·금고·제한 시간 탈출·무작위 정보. 옛 `docs/GameRules.md`와 옛 `GameScene`/`GW_Devpirot.Main` 코드를 Semari에 재적용·재사용하지 않음 |
| 유지 (G-29, G-30) | 이모지 카드(보유·사용 무제한, 소소한 재미), "소통 없이 클리어"는 선택 챌린지 |
| 3D | 게임은 3D 물리 퍼즐(G-12 "3D 공간을 2D로 단순화한 예시", A-00 표지). 2D 게임으로 바꾸지 않음 |
| 설치본 | Fusion `2.0.12 Stable 1861`(`Assets/ThirdParty/Photon/Fusion/build_info.txt`), Physics Addon(`Assets/Photon/FusionAddons/Physics/physics_build_info.txt` = `2.0.4 1038`, asmdef `Fusion.Addons.Physics`), Input System(`Library/PackageCache/com.unity.inputsystem@…`), Cinemachine(`com.unity.cinemachine@…`). **새 패키지·업그레이드·Host Migration 추가 없음**. WebGL 빌드 타깃은 제품 범위에 들어왔으나 `AllowClientServerModesInWebGL` 변경은 §6 조건부 예외 E-X1 승인 후로만(지금 미변경). P2P 전송 SDK 도입은 별도 승인 필요(지금 설치 없음) |
| 보호 | `Assets/ThirdParty/**`, `ProjectSettings/**`, `Packages/**`, `.agents/**`, 옛 씬·프리팹·폰트는 이 계획 문서 작업에서 수정하지 않음. 향후 필수 변경은 §6 예외 목록으로만 요청 |

## 1. 현재 구현 기준선 (실제 파일 확인, 2026-10-30)

### 1.1 있는 것

| 영역 | 파일 | 내용 |
|---|---|---|
| asmdef 5개 | `Semari.Core`(refs `UniTask`, `noEngineReferences: true`) · `Semari.Adapters`(`Semari.Core`, `UniTask`, `Fusion.Unity`, `VContainer`) · `Semari.Presentation`(`Semari.Core`, `UniTask`, `VContainer`, `UnityEngine.UI`, `Unity.TextMeshPro`, `overrideReferences: true`) · `Semari.Composition` · `Semari.Tests.EditMode`(`Semari.Core`만) | 경계는 asmdef로 강제됨 |
| Core | `Domain/{Animal, LobbySnapshot, LobbyRules, LobbyRoster, RoomState, SessionPhase}`, `Ports/{ISessionPort, ILobbyPort}`, `UseCases/{SessionCoordinator, Create/Join/LeaveSession, LobbyUseCase, SessionStateRelay, SessionOperationResult}` | `SessionPhase` = Offline/Connecting/InRoom/InLevel. `LobbyStage` = None/Lobby/Starting/InLevel |
| Adapters | `Network/FusionSessionAdapter.cs`(568줄, `ISessionPort`+`ILobbyPort`, Runner 단독 소유, `CreateRunner()`가 `NetworkRunner`+`NetworkSceneManagerDefault`만 붙임, `StartGameArgs`에 `ObjectProvider` 미지정, `StartLevelAsync`가 `Semari_LevelEntry`를 `runner.LoadScene(SceneRef.FromIndex)`로 로드), `LobbyWireCodec.cs`, `SemariRunnerCallbacks.cs`(`OnInput` 빈 구현) | ReliableData 동기화, 위빙 없음 |
| Presentation | `Lobby/{LobbyView, LobbyViewModel}`, `LevelEntry/{LevelEntryView, LevelEntryViewModel}` | LevelEntry = 슬롯→동물 표시 + 나가기, "게임플레이 미구현" 문구 |
| Composition | `SemariRootLifetimeScope`(Adapter `As<ISessionPort, ILobbyPort>`, 세션 UseCase Singleton, Relay BuildCallback), `SemariLobbyLifetimeScope`, `SemariLevelEntryLifetimeScope` | |
| 씬·빌더 | `Scenes/Semari_Lobby.unity`, `Scenes/Semari_LevelEntry.unity`, `Prefabs/SemariRootLifetimeScope.prefab`, `AgentScripts/BuildSemariLobbyScene.cs` | `EditorBuildSettings`: Title, Game, OutGame, Semari_Lobby, Semari_LevelEntry (5개) |
| 테스트 소스 | `Tests/EditMode/` 6개 테스트 파일 + 더블 2개 | **실행 이력 `not_run`** |

### 1.2 없는 것 (이 계획의 대상)

동물 스폰·조작·카메라, 물리 동기화, 상자·통로·열쇠·문·출구, 탑승, 클리어·실패·재시작, 인게임 HUD, 이모지·몸짓, 스테이지 패스워드, 모든 장치(G-17~G-22, A-12~A-22), 레벨 콘텐츠, 아트, WebGL·Windows·macOS 빌드와 혼합 플랫폼·전원 WebGL 방 검증(토폴로지는 Photon 매칭 + P2P 확정, 전송·relay 검증은 P0-X).

### 1.3 상태 구분 (혼동 금지)

| 항목 | 상태 |
|---|---|
| 기본 로비(3슬롯·동물 중복 방지·준비·호스트 시작·LevelEntry 표시·나가기) | 구현 + 배치 컴파일 확인됨(구현 보고서 AC3) |
| 기본 로비 EditMode 테스트 실행 | `not_run` |
| 3인 Photon 실접속 | `not_run` — **미검증**. 인게임 계획은 로비가 실접속에서 동작한다고 가정하지 않으며 P1 검증 항목에 로비 경로를 포함 |
| 인게임 | 미구현 |

### 1.4 기존 자산 평가 — 무엇을 레벨에 연결하나

| 자산 | 판단 |
|---|---|
| `Semari_LevelEntry` 씬 + VM/View/Scope | **레벨로 쓰지 않는다.** 표시 전용 핸드오프였음. P1에서 `StartLevelAsync`의 대상 씬을 새 `Semari_Level01`로 바꾸고, LevelEntry 파일은 삭제하지 않고 BuildSettings에 남긴다(삭제는 별도 사용자 결정 D-11) |
| 옛 `Assets/_Game/Scenes/GameScene.unity`·옛 Player 프리팹·`GW_Devpirot.Main` | **재사용 금지.** 스크립트 대량 삭제(D 743)로 Missing Script 위험, 옛 규칙(G-26~28)과 결합 |
| `ILobbyPort.Current`(Stage=InLevel 스냅샷) | **재사용.** 플레이어→동물 배정의 유일한 입력. Root Singleton Adapter가 씬을 넘어 유지 |
| `SessionStateRelay`(호스트 종료 → `ForceOffline`) | 재사용. 레벨 씬 VM도 같은 방식으로 로비 복귀 |
| `BuildSemariLobbyScene` 빌더 패턴(file-backed, GUID 유지) | 재사용. 새 `AgentScripts/BuildSemariLevel01Scene.cs` |
| `NetworkProjectConfig.fusion` `AssembliesToWeave` | 현재 `Fusion.Unity, Assembly-CSharp(-firstpass), Fusion.Addons.Physics, Fusion.Addons.FSM, GW_Devpirot.Main, PhotonVoice.Fusion` — **`Semari.Adapters` 없음.** 로비는 ReliableData만 써서 불필요했지만 인게임 `NetworkBehaviour`·`[Networked]`·`[Rpc]`·`NetworkRigidbody3D` 파생에는 **필수** → §6 E1 |

## 2. 전개 옵션 비교와 추천

| 옵션 | 내용 | 장점 | 단점 |
|---|---|---|---|
| **A. 첫 3인 수직 기능 → 단계별 확장 (추천)** | 기획서 p.6–7 레벨 1 퍼즐 하나를 로비→스폰→퍼즐→클리어/재시작까지 네트워크로 완주한 뒤 장치·소통·콘텐츠를 순서대로 추가 | 가장 불확실한 것(Host 물리 동기화, 탑승, 위빙·스폰·주입 순서)을 첫 단계에서 검증. 모든 확장이 검증된 레벨 루프 위에 얹힘. G-08/G-16 "모두 필요" 수용 조건을 바로 시험 | 장치 다양성이 늦게 보임 |
| B. 장치 라이브러리 수평 구축 → 레벨 조립 | 상자·발판·시소·벽 등 20여 장치를 먼저 만들고 마지막에 레벨·루프 연결 | 장치 단위 병렬도 높음 | 레벨 루프·스폰·재시작이 마지막까지 미검증. 물리 권한 모델이 틀리면 전 장치 재작업 |
| C. 오프라인 1인(동물 전환) 프로토타입 → 네트워크화 | 로컬에서 동물을 바꿔 가며 퍼즐 감각 확인 후 Fusion 이식 | 퍼즐 감각 빠름 | 네트워크 모드와 무관하게 Adapter를 두 번 작성. 권한·예측 버그를 늦게 발견 |

**추천: A.** 새 아키텍처 변형은 제안하지 않는다(기존 Hexagonal + MVVM + asmdef 경계 그대로).

## 3. 런타임 모델 (전 Phase 공통)

> **2026-10-31: 이 절~§5의 Fusion 상세는 [`2026-10-31-semari-p2p-implementation.md`](2026-10-31-semari-p2p-implementation.md)(N1~N7)로 대체되었다. 아래 원문은 이력·대응 근거로 보존한다.** 
>
> **재검토 보류 초안 — Fusion 전송 전제.** 토폴로지는 D-X1(Photon 매칭 + 플레이어 호스트 권위 P2P)로 확정되었다. "호스트 1명이 권위"라는 원칙은 유지되지만, §3~§5의 Fusion 전용 상세(`NetworkBehaviour`·`[Networked]`·`[Rpc]`·`GetInput`·`StateAuthority`·`NetworkRigidbody3D`·`OnPlayerLeft`)는 전송만 바꿔 재사용할 수 없으므로 P0-X T-X3 복제 설계 후 재작성한다. 착수는 **제품 전체 구현 승인**과 **P0-X 사전 기술검증** 이후다(현재 모두 대기·`not_run`). 호스트 종료는 §3.5 전원 복귀 정책을 유지하며 Host Migration은 추가하지 않는다. Core 규칙(`LevelRules` 등)·수명·UniTask·이벤트 원칙은 유효하다. 근거: [`semari-cross-platform-networking.md`](../../architecture/semari-cross-platform-networking.md) §3.1·§4·§5.

### 3.1 권한과 동기화

| 대상 | State Authority | Input Authority | 동기화 |
|---|---|---|---|
| 레벨 상태(`SemariLevelDirector`, 씬 배치 NetworkObject) | 호스트 | 없음 | `[Networked]` 속성 → `ChangeDetector` → `LevelStateBridge` → ViewModel |
| 동물 3마리(프리팹 스폰) | 호스트 | 각 플레이어(`PlayerRef.FromEncoded(PlayerId)`) | `NetworkRigidbody3D` + 입력(`SemariNetworkInput : INetworkInput`) |
| 상자·문·열쇠·장치(씬 배치) | 호스트 | 없음 | `NetworkRigidbody3D`(움직이는 것) / `[Networked]` 상태 |
| 이모지 표시(P3) | 호스트 중계 | 보낸 플레이어 | `[Rpc]` |

- **물리는 호스트 단독 시뮬레이션**(`RunnerSimulatePhysics3D`를 Runner GameObject에 부착, 클라이언트 `ClientPhysicsSimulation = Disabled`, 보간 표시)으로 시작한다. 클라이언트 예측은 P1 측정 결과(입력 지연 체감)로 D-06에서 재결정. Physics Addon 설치본의 `ClientPhysicsSimulation` 옵션(`RunnerSimulatePhysicsBaseT.cs`)을 쓰며 SDK 소스는 수정하지 않는다.
- **권한 검증은 호스트에서**: 모든 상호작용(밀기·탑승·열쇠 줍기·문 열기·재시작 요청)은 입력 버튼 또는 RPC로 "요청"만 오고, 호스트가 Core 규칙(`LevelRules`)으로 재검증한 뒤 상태를 바꾼다. 클라이언트 측 판정은 버튼 표시용으로만 같은 Core 함수를 호출한다(로비의 `LobbyRules` 패턴과 동일).
- 플레이어 3명 각 1동물: 스폰 입력은 `ILobbyPort.Current`의 3슬롯(`PlayerId`, `Animal`). 호스트 `SemariLevelDirector.Spawned()`에서 슬롯마다 1회 스폰, 동일 `PlayerId` 중복 스폰 금지(Core `LevelRoster.TryAssign`), `runner.SetPlayerObject(player, obj)`로 연결.

### 3.2 수명

| 수명 | 소유자 | 예 |
|---|---|---|
| 앱(Root, `DontDestroyOnLoad`) | `SemariRootLifetimeScope` | `FusionSessionAdapter`(Runner 단일 소유·재사용), `SessionCoordinator`, `SessionStateRelay`, 세션·로비 UseCase |
| 세션 | `FusionSessionAdapter` | `NetworkRunner` GameObject(DDOL) — 로비→레벨→재시작→방 복귀 동안 **같은 Runner 재사용**, 세션 종료 시에만 Shutdown |
| 씬(레벨) | `SemariLevelLifetimeScope`(부모 Root) | `LevelStateBridge`(Scoped), `LevelSessionUseCase`(Scoped), `LevelHudViewModel`(Scoped), View(`RegisterComponentInHierarchy`), `SemariLevelDirector`(`RegisterComponentInHierarchy`, 주입만) |
| 네트워크 객체 | Fusion | 동물·상자·문 등. 컨테이너에 등록하지 않음. `Despawned()`에서 Bridge·이벤트 참조 해제 |

규칙(상위 문서 §4.1 계승): **Root Singleton 생성자는 Scoped 타입을 받지 않는다.** 레벨 Port를 받는 UseCase는 Level 스코프에 둔다.

### 3.3 VContainer 주입과 Fusion `Spawned` 순서

- 씬 배치 `SemariLevelDirector`는 레벨 스코프의 `RegisterComponentInHierarchy`로 `[Inject] Construct(LevelStateBridge, ILobbyPort)`를 받는다. Fusion 씬 객체의 `Spawned()`와 스코프 `Awake` 주입의 선후를 가정하지 않고 **두 플래그 핸드셰이크**(`m_isInjected`, `m_isSpawned`)가 모두 참이 된 첫 시점에 `BindIfReady()`를 1회 실행한다.
- 스폰되는 동물·이모지 객체는 **DI가 필요 없도록 설계**한다(입력은 Fusion `GetInput`, 규칙은 static Core 함수, 표시 데이터는 `AnimalProfile` 직렬화 참조). 따라서 상위 문서가 예고한 `SemariNetworkObjectProvider`(`StartGameArgs.ObjectProvider` 주입)는 **P1에서 만들지 않는다.** 실제로 스폰 객체가 컨테이너 서비스를 요구하는 첫 시점에 결정 D-24로 다시 연다(설치본에 `INetworkObjectProvider`·`NetworkObjectProviderDefault`·`StartGameArgs.ObjectProvider` 존재 확인).
- 금지: 스폰 객체의 `LifetimeScope.Find`·전역 static 조회, Singleton.

### 3.4 UniTask·이벤트

- 씬 로드(`runner.LoadScene`)·Runner 조작은 `FusionSessionAdapter` 한 곳에서만 수행(Task→UniTask 변환 1곳 원칙 유지). 재시작·방 복귀도 이 Adapter의 새 메서드로 노출한다.
- View → VM 비동기 호출은 `MonoBehaviour.destroyCancellationToken`, fire-and-forget은 `UniTaskVoid` + `.Forget()` + try/catch 로그. `async void` 금지. 씬 로드는 중단하지 않으므로 대기 취소만(로비 `StartLevelAsync`와 동일 정책).
- 구독/해제 쌍: VM은 생성자 구독 → `Dispose` 해제, View는 `OnEnable`/`OnDisable`, NetworkBehaviour는 `Spawned`/`Despawned`.
- `FixedUpdateNetwork`·`Render`·`Update`에서 할당·LINQ·박싱 금지. 접촉 판정은 사전 할당 버퍼(`Physics.OverlapSphereNonAlloc` 등).

### 3.5 정책: Late Join / Disconnect / Reset / SceneLoad 실패

| 상황 | 정책 (P1 구현 대상) |
|---|---|
| Late join | 레벨 중 참가 불가. 시작 시 `SessionInfo.IsOpen=false`(현행), `PlayerCount=3`. 방 복귀 시에만 `IsOpen=true` |
| 클라이언트 이탈(레벨 중) | 호스트 `OnPlayerLeft` → 해당 동물 Despawn, `LevelPhase=Aborted`(사유 "인원 부족"). 남은 사람에게 "방으로 돌아가기" 표시. 호스트가 누르면 §3.6 방 복귀 |
| 호스트 이탈·연결 끊김 | Host Migration 없음. 기존 `SessionEnded` → `SessionStateRelay.ForceOffline` → 레벨 HUD VM이 `ReturnToLobbyRequested` → View가 `Semari_Lobby` 로컬 로드(현행 LevelEntry와 동일) |
| 재시작(Reset) | 호스트가 **같은 레벨 씬을 Fusion `LoadScene`으로 다시 로드**한다(씬 배치 객체·동물 스폰 전부 초기화, 개별 리셋 코드 없음). 재시작 중 중복 요청은 Adapter의 진행 플래그로 거절. 씬 재로드로 Director의 `[Networked]` 값이 모두 초기화되므로 **재시작 횟수와 로드 세대는 세션 수명 Adapter가 소유**한다(§3.7) |
| 낙하(맵 밖) | 실패가 아님. 호스트가 해당 동물을 자기 스폰 지점으로 텔레포트(탑승 중이면 탑승 해제) |
| SceneLoad 실패(호스트) | 빌드 인덱스 없음·예외 → 시작이면 기존 `FailStart`(로비 유지, `IsOpen` 복구), 재시작·방 복귀면 `LevelPhase` 유지 + 오류 표시 + 경고 로그 |
| SceneLoad 실패·지연(클라이언트) | 호스트의 3마리 스폰·`SetPlayerObject`는 클라이언트 씬 로드 완료의 증거가 아니다. **Loading → Playing 조건 = 현재 로드 세대(§3.7)에 대해 연결된 3명 각각의 scene-ready 신호 수신 ∧ 3마리 스폰·배정 완료.** 각 클라이언트는 자기 쪽 레벨 씬 로드 완료 시점(후보: `INetworkRunnerCallbacks.OnSceneLoadDone`, 또는 클라이언트에서 Director `Spawned()` 후 — 설치본 동작 확인 후 하나 선택)에 `RPC_ReportSceneReady(generation)`(Sources=All → StateAuthority)를 보낸다. 호스트는 `generation ≠ 현재 세대`인 신호와 미점유 플레이어의 신호를 무시한다(늦은·이전 로드 신호 차단). 신호를 다 받기 전에는 `Loading` 유지·입력 무시. 미도착 대기 한도는 D-12 결정 후 |
| 세션 종료 중 비동기 | Adapter Runner identity 비교(현행 `ReferenceEquals(m_runner, runner)`)로 늦은 완료를 버림 |

### 3.6 방 복귀(레벨 → 로비 방)

`ILobbyPort.ReturnToRoomAsync()`(호스트 전용, 신규) — **성공 확정 후 커밋** 계약:

1. 게이트: 호스트 ∧ 세션 활성 ∧ 다른 씬 작업(시작·재시작·복귀) 진행 중 아님 → Adapter 진행 플래그 `m_sceneOpInFlight=true`. 중복 요청은 `Failed`(경고 로그). 이 동안 `LobbyStage`는 **InLevel 그대로**, `IsOpen=false` 그대로.
2. `await runner.LoadScene(Semari_Lobby)`.
3. 성공(Runner identity 일치 ∧ 세션 활성) → 그때만 `LobbyRoster.ReturnToLobby()`(Stage InLevel→Lobby, 준비 해제, 동물·슬롯 유지, Revision++) → 스냅샷 브로드캐스트 → `IsOpen=true` → 로드 세대 증가·재시작 횟수 0(§3.7).
4. 실패(예외·identity 불일치) → 상태 무변경: Stage InLevel·`IsOpen=false` 유지, 레벨 씬에 남아 있으면 `LevelPhase` 유지 + 오류 표시. 플래그 해제.
5. 클라이언트: 로비 씬이 먼저 로드되고 스냅샷이 나중에 올 수 있으므로 로비 View는 `Stage==InLevel` 스냅샷을 받는 동안 "방으로 돌아가는 중" 표시 후 `Stage==Lobby` 수신 시 방 패널을 연다. `LobbyChanged(Stage==Lobby)` 수신 시 `SessionStateRelay`가 `SessionCoordinator.ReturnToRoom()`(InLevel→InRoom, 신규) 호출.

로비 씬이 네트워크 씬으로 로드되는 것은 처음이므로 P1 검증 항목에 포함(현재 로비 씬은 로컬 로드만 검증됨).

### 3.7 세션 수명 카운터 — 로드 세대와 재시작 횟수

씬 재로드는 씬 배치 NetworkObject(Director 포함)의 `[Networked]` 상태를 초기화하므로, 씬을 넘어 유지할 값은 Root Singleton `FusionSessionAdapter`가 소유한다.

**채택 방식: 예정값(pending) 보존 → `Spawned()`가 예정값을 읽음 → 성공 시 커밋 / 실패 시 롤백.** 새 Director의 `Spawned()`는 `await runner.LoadScene(...)` 완료 **전에** 실행될 수 있으므로, Adapter는 `LoadScene` 호출 직전에 예정값을 만들어 두고 `CurrentLevelLoad`가 씬 작업 진행 중에는 예정값을 반환한다.

| 단계 | Adapter 동작 (`m_committed`, `m_pending`: `LevelLoadContext`) |
|---|---|
| ① `LoadScene` 호출 직전 | `m_pending = { Generation = m_committed.Generation + 1, RetryCount = (재시작이면 m_committed.RetryCount + 1, 레벨 시작이면 0) }`, `m_hasPending = true` (공용 씬 작업 진행 플래그와 같은 구간) |
| ② 진행 중 | `CurrentLevelLoad` = `m_hasPending ? m_pending : m_committed`. 새 Director `Spawned()`는 이 값을 `[Networked] LoadGeneration`·`RetryCount`에 복사 — **await 완료 전이어도 예정값을 읽으므로 이전 수치를 복사하지 않음** |
| ③ 성공(Runner identity 일치 ∧ 세션 활성) | `m_committed = m_pending`, `m_hasPending = false` |
| ④ 실패(예외·identity 불일치) | `m_hasPending = false`로 예정값 폐기(롤백), `m_committed` 불변. 기존 레벨 씬이 남아 있으면 그 Director는 이전 확정값을 이미 가지고 있음. 실패 전에 새 Director가 예정값을 복사했더라도 그 씬은 다음 `LoadScene`으로 교체되며, 그 시점의 새 예정값이 다시 복사됨 |

| 값 | 0으로 초기화 | 전달 |
|---|---|---|
| `LoadGeneration` | 새 세션 시작, 세션 종료 | Director `[Networked] LoadGeneration` → 클라이언트는 이 값을 scene-ready 신호에 담아 회신 |
| `RetryCount` | 레벨 시작 예정값(①), 방 복귀 성공 시 커밋값, 세션 종료 | Director `[Networked] RetryCount` → `LevelSnapshot.RetryCount` |

방 복귀(§3.6)도 같은 ①~④를 따른다(예정값 `{Generation+1, RetryCount=0}`, 성공 시에만 커밋). 실패한 재시작은 `RetryCount`를 올리지 않는다. 클라이언트 Adapter의 값은 사용하지 않는다(호스트 값만 권위).

## 4. Phase 로드맵 (전체 사양 커버)

| Phase | 이름 | 범위 요약 | 선행 | 완료 기준(요약) |
|---|---|---|---|---|
| **P0-X** | Photon 매칭 + P2P 기술검증 (모드 선택 아님 — D-X1·D-X2·D-X3 확정) | T-X1 P2P 전송 호환(native SDK·WebGL `.jslib` 브리지), T-X2 매칭·시그널링 경로, T-X3 호스트 권위 복제 설계, T-X4 WebGL 호스트 포함 혼합 플랫폼 프로토타입, T-X5 탭 제약·무료 예산 실측, 조건부 E-X1(실행은 사용자 요청 시) | — | [크로스 플랫폼 문서](../../architecture/semari-cross-platform-networking.md) §6 측정·정책 기록. 이후 §3~§5 재작성 |
| **P0** | 계약·예외 확정 | §7 결정 D-01~D-13 답변, §6 예외 E1~E3 승인, Integration Owner 지정 | P0-X | 결정표에 답이 기록되고 예외 승인됨 |
| **P1** | 첫 3인 수직 기능 (레벨 1) | 스폰·이동·점프·카메라·상자 밀기·좁은 통로·탑승·열쇠·문·출구·클리어·재시작·방 복귀·이탈 처리 | P0 | §5 수용 조건 AC-P1-01~20 |
| P2 | 레벨 루프 확장 | 레벨 카탈로그(복수 레벨), 클리어 → 다음 레벨, 스테이지 패스워드(G-25) | P1 | §8.P2 |
| P3 | 소통 | 이모지 카드(G-29), 몸짓(G-06), 소통 없이 클리어 챌린지 표시(G-30). 인게임 보이스는 범위 아님(D-20) | P1 (P2와 병렬 가능) | §8.P3 |
| P4 | 무게·스위치 장치 | 상자 크기(G-17, A-12), 발판(G-20, A-14), 시소 두 응용(G-18, A-15), 버튼(A-13), 동시 조작 스위치(A-17), 트램폴린(G-22) | P1 | §8.P4 |
| P5 | 능력 전용 장치 | 파괴 가능한 벽(A-04, A-16), 유리/부서지는 바닥(G-21, A-08, A-20), 도르래 엘리베이터(A-18), 쳇바퀴 발전기(A-19), 선풍기(G-19), 어두운 구역·야간 시야(A-07, A-21), 볼주머니 아이템·배터리(A-22) | P4 (발판·문 출력 재사용) | §8.P5 |
| P6 | 콘텐츠·아트·출시 빌드 | 장치를 조합한 레벨 2~N(G-08/G-16 협력 필수 검사), 아트 스타일(G-23)·동물 무늬(G-11), WebGL/Windows/macOS 빌드, 혼합 플랫폼 3대 실기 플레이테스트 | P2~P5 | §8.P6 |

## 5. P1 — 첫 3인 수직 기능 (재검토 보류 초안 — Fusion 전송 전제, P0-X T-X3 후 재작성, 전체 구현 승인 대기)

> 2026-10-31: P1의 Core(§5.4)·Presentation(§5.6)·수용 조건(§5.8)은 유지된다. Fusion 전제 Task·파일(§5.2 DAG, §5.3 `ILobbyPort` 추가분 → 새 `ILevelFlowPort`, §5.5 Adapters, §5.7 통합, §5.9 V4 위빙)은 [`2026-10-31-semari-p2p-implementation.md`](2026-10-31-semari-p2p-implementation.md) §4~§6이 대체한다.

### 5.1 목표와 비목표

- 목표: 로비에서 시작한 3명이 `Semari_Level01`에서 각자 동물을 조작해 **G-13 → G-14 → G-15 → G-07** 연쇄를 수행하고, 클리어 화면에서 **다시하기 / 방으로 돌아가기**를 할 수 있다. 이탈·호스트 종료·재시작이 정책(§3.5)대로 동작한다.
- 비목표(P1에서 하지 않음): 장치 P4/P5, 이모지·몸짓, 패스워드, 복수 레벨, 최종 아트(그레이박스 + 동물별 단색 구분), 클라이언트 물리 예측, Host Migration, 사운드.

### 5.2 Task 분해·의존 (DAG)

```text
P0 결정·예외 ─┬─> T1.0 계약 고정(Core 시그니처) ─┬─> T1.1 Core 규칙 + EditMode 테스트 소스   ─┐
              │                                  ├─> T1.3 Presentation Level HUD              ─┤
              └─> E1/E2 (Integration Owner) ────┴─> T1.2 Adapters 레벨 객체·입력·프로필 ─────┤
                                                                                               └─> T1.4 통합(Adapter 수정·Scope·프리팹·씬 빌더·BuildSettings E3) ─> T1.5 검증(사용자 요청 시)
```

| Task | 담당 | write scope | depends_on | 병렬 근거 |
|---|---|---|---|---|
| T1.0 | 구현자(1명) | `Core/Domain/*` 신규 타입 시그니처, `Core/Ports/ILevelStatePort.cs`, `ILobbyPort` 추가 메서드 선언 | P0 | 모든 Task가 소비하는 계약 → 순차 |
| T1.1 | 구현자 A | `Assets/_Game/Semari/Scripts/Core/**`(T1.0 파일 본문), `Assets/_Game/Semari/Tests/EditMode/**` | T1.0 | 순수 코드, Editor 불필요 → T1.2·T1.3과 병렬 |
| T1.2 | 구현자 B | `Assets/_Game/Semari/Scripts/Adapters/Level/**`, `Adapters/Input/**`, `Assets/_Game/Semari/Data/Animals/**` | T1.0, E1, E2 | 위빙·asmdef 필요. Adapter 수정(`FusionSessionAdapter`)은 제외 |
| T1.3 | 구현자 C | `Assets/_Game/Semari/Scripts/Presentation/Level/**` | T1.0 | Fusion 미참조, 순수 코드 → 병렬 |
| T1.4 | Integration Owner | `Adapters/Network/{FusionSessionAdapter, SemariRunnerCallbacks}.cs`, `Composition/**`, `Prefabs/Animals/**`, `Scenes/Semari_Level01.unity`, `AgentScripts/BuildSemariLevel01Scene.cs`, `ProjectSettings/EditorBuildSettings.asset`(E3), `Assets/_Game/Semari/Scripts/Core/Domain/LobbyRoster.cs`·`Core/UseCases/{SessionCoordinator, SessionStateRelay}.cs`(로비 공유 핫스팟) | T1.1, T1.2, T1.3 | 공유 핫스팟(세션 Adapter·Composition Root·씬·ProjectSettings) → 단일 소유 순차 |
| T1.5 | 검증 실행자 | 산출 증거만 | T1.4 + 사용자 검증 요청 | — |

- Unity 예산: 현재 단일 checkout·Unity 1개 예산. Editor가 필요한 작업은 T1.2의 `AnimalProfile` 에셋 생성과 T1.4 빌더·프리팹뿐이므로 **Editor 작업을 T1.4로 모으고** T1.2는 코드만 작성(에셋은 T1.4 빌더가 생성)해 Editor 동시 실행 0~1을 유지한다.
- 병렬 실행 시 `parallel-work.md`의 `1 Task = 1 Branch = 1 linked worktree`, ASCII 경로, `.agents` 보호 동기화 절차를 따른다. 브랜치·worktree 생성은 사용자 승인 후 메인이 수행한다(이 계획 작성 단계에서는 하지 않음).

### 5.3 T1.0 계약 (주요 interface 예시 — 구현 시 확정)

```csharp
// Core/Domain/AnimalTraits.cs — 상대 등급만. 미터·질량 같은 물리 수치는 Adapters의 AnimalProfile(에셋)이 소유.
public readonly struct AnimalTraits
{
    public readonly Animal Animal;
    public readonly int WeightTier;      // 제안값: Hamster 1, Cat 2, Dog 3 (원문 상대 서술 G-05 근거, 수치 아님)
    public readonly int PushTier;        // 제안값: Hamster 1, Cat 2, Dog 3
    public readonly bool CanEnterNarrowGap; // Hamster만 true (G-12, A-10) — 실제 차단은 형상(D-09), 이 값은 UI 힌트·검증용
    public readonly bool CanCarryRider;  // Cat만 true (G-14)
    public readonly bool CanRide;        // Hamster만 true (G-14)
}
public static class AnimalCatalog { public static AnimalTraits Get(Animal animal); }

// Core/Domain/LevelSnapshot.cs
public enum LevelPhase : byte { None, Loading, Playing, Cleared, Aborted, Restarting }
public readonly struct LevelSnapshot
{
    public readonly LevelPhase Phase;
    public readonly bool IsDoorOpen;
    public readonly int KeyHolderPlayerId;   // 0 = 바닥/없음, -1 = 사용됨(문에 소모, D-02 결정 시)
    public readonly byte ExitMask;           // 슬롯 비트(0..2)
    public readonly int RetryCount;
    public readonly AbortReason AbortReason; // None, PlayerLeft
}

// Core/Domain/LevelRules.cs — 호스트 권위 검증과 클라이언트 표시가 같은 함수를 쓴다.
public static class LevelRules
{
    public static bool CanPush(in AnimalTraits pusher, BoxSize size);            // D-08
    public static bool CanBoard(in AnimalTraits carrier, in AnimalTraits rider, bool riderHasRider, bool carrierHasRider); // D-01
    public static bool CanPickUpKey(in AnimalTraits animal, bool alreadyHolding); // D-02
    public static bool CanOpenDoor(in LevelSnapshot s, int requesterPlayerId);    // 열쇠 보유자만
    public static bool IsCleared(in LevelSnapshot s, int occupiedSlotMask);       // 문 열림 ∧ 출구 마스크 == 점유 마스크(3명)
}

// Core/Domain/LevelRoster.cs — LobbySnapshot(InLevel) → 슬롯별 스폰 계획. 중복 스폰 방지.
public sealed class LevelRoster
{
    public void Load(in LobbySnapshot lobby);           // Stage==InLevel 아니면 무시
    public bool TryAssign(int playerId, out Animal animal, out int slot);
    public int OccupiedSlotMask { get; }
}

// Core/Ports/ILevelStatePort.cs — Fusion 타입 없음. 구현은 Adapters/Level/LevelStateBridge.
public interface ILevelStatePort
{
    LevelSnapshot Current { get; }
    event Action<LevelSnapshot> Changed;
    void RequestRestart();        // 누구나(D-04). 호스트가 재검증
    void RequestReturnToRoom();   // 호스트만 실행, 클라이언트 요청은 무시(D-12)
}

// Core/Domain/LevelLoadContext.cs — 세션 수명 카운터(§3.7)
public readonly struct LevelLoadContext { public readonly int Generation; public readonly int RetryCount; }

// Core/Ports/ILobbyPort.cs — 추가(호스트 전용, Runner 조작은 Adapter 한 곳)
LevelLoadContext CurrentLevelLoad { get; }   // 호스트 값만 권위. 씬 작업 진행 중엔 예정값, 아니면 확정값(§3.7)
UniTask<SessionResult> RestartLevelAsync();  // 예정값 RetryCount+1 → 성공 시 커밋, 실패 시 롤백
UniTask<SessionResult> ReturnToRoomAsync();  // 성공 확정 후 LobbyStage·IsOpen 커밋(§3.6)

// Core/UseCases/SessionCoordinator.cs — 추가
public void ReturnToRoom();   // InLevel ∧ !전환 중 → InRoom (멱등)

// Core/Domain/LobbyRoster.cs — 추가
public bool ReturnToLobby();  // Stage InLevel → Lobby, 전원 IsReady=false, 동물·슬롯 유지, Revision++
```

### 5.4 T1.1 Core (Editor 비의존)

| 파일 | 책임 |
|---|---|
| `Assets/_Game/Semari/Scripts/Core/Domain/AnimalTraits.cs`, `AnimalCatalog.cs` | 상대 능력 표 (§5.3) |
| `Core/Domain/BoxSize.cs` | `Small, Medium, Large` (P1 레벨 1은 Large 1개만 사용) |
| `Core/Domain/LevelSnapshot.cs`, `LevelPhase`, `AbortReason` | 레벨 공유 상태 DTO |
| `Core/Domain/LevelLoadContext.cs` | 로드 세대·재시작 횟수 DTO(§3.7) |
| `Core/Domain/LevelRules.cs` | 규칙 순수 함수 |
| `Core/Domain/LevelRoster.cs` | 스폰 배정 |
| `Core/Ports/ILevelStatePort.cs` | 레벨 Port |
| `Core/UseCases/LevelSessionUseCase.cs` | VM 명령 진입점: `Restart()`, `ReturnToRoom()`, `Leave()`(기존 `LeaveSessionUseCase` 위임). `SessionCoordinator.Phase == InLevel` 게이트. Level 스코프 Scoped |
| 테스트: `Tests/EditMode/{AnimalCatalogTests, LevelRulesTests, LevelRosterTests, LevelSessionUseCaseTests, LobbyRosterReturnTests, SessionCoordinatorReturnTests}.cs`, 더블 `FakeLevelStatePort.cs` | 아래 테스트 명세 |

테스트 명세(소스 작성, 실행은 사용자 요청 시):
- `CanPush`: Dog·Large=true, Cat·Large=false, Hamster·Large=false (G-16 "강아지 없이는 상자를 옮길 수 없다").
- `CanBoard`: Cat+Hamster=true, Dog+Hamster=false, Cat+Cat=false, 이미 탑승 중=false.
- `IsCleared`: 문 닫힘 ∧ 3명 출구=false, 문 열림 ∧ 2명=false, 문 열림 ∧ 3명=true, 점유 2명(이탈 후)인데 2명 출구=false(Aborted 상태에서는 클리어 불가).
- `LevelRoster`: 같은 `PlayerId` 두 번 `TryAssign` → 두 번째 false, Stage≠InLevel 스냅샷 무시.
- `LobbyRoster.ReturnToLobby`: InLevel이 아니면 false·Revision 불변, 성공 시 준비 전원 해제·동물 유지.
- `SessionCoordinator.ReturnToRoom`: InLevel→InRoom, 전환 중이면 무시, 두 번 호출 멱등.

### 5.5 T1.2 Adapters (코드만, 위빙 필요)

| 파일 | 책임 | 계약(소비 → 생산) |
|---|---|---|
| `Adapters/Network/SemariNetworkInput.cs` | `struct SemariNetworkInput : INetworkInput { Vector2 Move; float CameraYaw; NetworkButtons Buttons; }`, `enum SemariButton { Jump, Interact, Dismount }` | 입력 수집기 → `GetInput` |
| `Adapters/Input/SemariInputCollector.cs` | Input System `InputAction`을 코드로 생성(기본 바인딩 = D-10 제안값), `Enable/Disable`, `Fill(ref SemariNetworkInput)`. `*.inputactions` 공유 자산 미사용 | 키보드·마우스 → `SemariNetworkInput` |
| `Adapters/Level/AnimalProfile.cs` | `ScriptableObject`: 이동 속도, 점프 임펄스, 질량, 캡슐 반경·높이, 탑승 마운트 오프셋. **값은 플레이테스트 튜닝 대상(원문 수치 아님)** | 동물 프리팹이 직렬화 참조 |
| `Adapters/Level/AnimalController.cs` | `NetworkBehaviour`. `[Networked] Animal`, `[Networked] int OwnerPlayerId`. 호스트 `FixedUpdateNetwork`에서 `GetInput` → 힘/속도 적용, 접지 판정(NonAlloc), 점프. 상호작용 버튼의 **상승 에지**만 처리(`NetworkButtons.GetPressed`) → `InteractionResolver`에 위임 | 입력 → 물리 |
| `Adapters/Level/InteractionResolver.cs` | 순수 C#(Adapters). 근처 후보(상자/열쇠/문/탑승 대상) 선택 우선순위 고정: 하차 > 탑승 > 열쇠 > 문 | 호스트만 호출 |
| `Adapters/Level/PushableBox.cs` | `NetworkBehaviour` + `Rigidbody` + `NetworkRigidbody3D`. `[SerializeField] BoxSize`. 기본 `isKinematic` 잠금, 접촉 중인 동물이 `LevelRules.CanPush` 통과하고 미는 방향 입력이 있을 때만 호스트가 해당 틱 이동 허용. 위에 올라설 수 있음(G-13 "고양이가 올라설 위치") | `AnimalController` 접촉 → 상자 이동 |
| `Adapters/Level/RiderMount.cs` | 고양이 프리팹 부착. `[Networked] NetworkBehaviourId Rider`. 호스트: 탑승 시 햄스터 `Rigidbody.isKinematic=true` + 매 틱 마운트 지점 추종, 하차 시 복원 + 착지 위치 보정. 고양이 점프에 햄스터가 따라감(G-14). 연쇄 불가 | D-01 |
| `Adapters/Level/KeyItem.cs` | `[Networked] int HolderPlayerId`. 줍기: `LevelRules.CanPickUpKey`. 보유 중 월드 표시 숨김(햄스터는 볼주머니 표현 = 볼 부풀림 프록시 G-05/A-22) | D-02 |
| `Adapters/Level/KeyDoor.cs` | `[Networked] bool IsOpen`. 열쇠 보유자가 범위 내 Interact → `CanOpenDoor` → 개방(열쇠 소모, D-02/D-03) | → Director 상태 |
| `Adapters/Level/ExitZone.cs` | 트리거 안 동물 슬롯 비트를 호스트가 집계(`OnTriggerEnter/Exit` 대신 틱마다 NonAlloc 오버랩 — 재시뮬·텔레포트 안전) | → Director `ExitMask` |
| `Adapters/Level/RespawnVolume.cs` | 맵 아래 볼륨. 호스트가 진입 동물을 스폰 지점으로 텔레포트, 탑승 해제 | §3.5 낙하 |
| `Adapters/Level/SemariLevelDirector.cs` | 씬 배치 `NetworkBehaviour`. `[Networked]` Phase/IsDoorOpen/KeyHolder/ExitMask/RetryCount/AbortReason/LoadGeneration/SceneReadyMask. 호스트 `Spawned()`: `ILobbyPort.CurrentLevelLoad`를 `LoadGeneration`·`RetryCount`로 복사(§3.7) → `LevelRoster.Load(ILobbyPort.Current)` → 슬롯마다 동물 스폰(`Runner.Spawn(prefab, spawnPoint, inputAuthority: PlayerRef.FromEncoded(id))`, `SetPlayerObject`). 클라이언트: 로드 완료 시 `RPC_ReportSceneReady(LoadGeneration)`. 호스트: 세대 일치·점유 플레이어 신호만 `SceneReadyMask`에 반영, **`SceneReadyMask == 점유 마스크` ∧ 3마리 스폰·배정 완료**일 때만 `Playing`(§3.5). 틱마다 `LevelRules.IsCleared` → `Cleared`. `OnPlayerLeft` 수신 시 `Aborted`. RPC `RPC_RequestRestart`(All→StateAuthority), `RPC_RequestReturnToRoom`. `Render`에서 `ChangeDetector`로 변경 감지 → `LevelStateBridge.Publish(snapshot)`. `[Inject] Construct(LevelStateBridge, ILobbyPort)` + 핸드셰이크(§3.3) | 생산: `LevelSnapshot` |
| `Adapters/Level/LevelStateBridge.cs` | 순수 C#, `ILevelStatePort`, Scoped. `Publish`는 값이 바뀐 경우만 `Changed`. `RequestRestart/ReturnToRoom` → 바인딩된 Director RPC 호출(미바인딩이면 경고 후 무시). `IsDisposed` 플래그 | Port 구현 |
| `Adapters/Level/LocalFollowCamera.cs` | 로컬 `HasInputAuthority` 동물을 따라가는 3인칭 카메라(Cinemachine 사용 여부는 D-25. 기본안: 의존 추가 없는 단순 추종) | 표시 전용 |

### 5.6 T1.3 Presentation (Fusion 미참조)

| 파일 | 책임 |
|---|---|
| `Presentation/Level/LevelHudViewModel.cs` | 생성자 주입 `ILevelStatePort`, `ILobbyPort`, `LevelSessionUseCase`, `SessionCoordinator`. 이벤트: `ObjectiveTextChanged`(공통 힌트 📦→🐈→🐹→🔑→🚪, G-12), `MyAnimalChanged`, `KeyStatusChanged`, `DoorStatusChanged`, `ExitCountChanged(x/3)`, `ClearedPanelVisibleChanged`, `AbortedPanelVisibleChanged(reason)`, `CanReturnToRoomChanged`(호스트만), `ReturnToLobbyRequested`(세션 종료). `Dispose`에서 전부 해제 |
| `Presentation/Level/LevelHudView.cs` | UGUI/TMP. 버튼 `func_OnRestartClicked`, `func_OnReturnToRoomClicked`, `func_OnLeaveClicked`. 리스너 `OnEnable/OnDisable`. 세션 종료 시 `SceneManager.LoadScene("Semari_Lobby")`(LevelEntryView와 동일) |

### 5.7 T1.4 통합 (Integration Owner, 공유 핫스팟)

| 파일 | 변경 |
|---|---|
| `Adapters/Network/FusionSessionAdapter.cs` | ① `CreateRunner()`에 `RunnerSimulatePhysics3D` 부착(클라이언트 `ClientPhysicsSimulation.Disabled`), `runner.ProvideInput = true` ② 레벨 씬 경로 상수를 `Semari_Level01`로 교체(LevelEntry 상수는 보존 주석) ③ `RestartLevelAsync`·`ReturnToRoomAsync` 구현(공용 씬 작업 진행 플래그로 중복 차단, Runner identity 확인, 성공 확정 후에만 상태 커밋, 실패 시 상태 무변경·로그·`Failed` — §3.6) ③-1 `LoadGeneration`·`RetryCount` 확정값/예정값 소유, `LoadScene` 직전 예정값 생성·성공 커밋·실패 롤백(§3.7), `CurrentLevelLoad` 노출 ④ `OnInput` 위임 연결 |
| `Adapters/Network/SemariRunnerCallbacks.cs` | `OnInput` → `SemariInputCollector.Fill` → `input.Set(data)` 위임, `OnPlayerLeft`는 기존 경로 유지(Director는 자체 `PlayerLeft` 처리 — `IPlayerLeft` 구현) |
| `Core/Domain/LobbyRoster.cs`, `Core/UseCases/{SessionCoordinator, SessionStateRelay}.cs` | `ReturnToLobby`, `ReturnToRoom`, Relay가 `LobbyChanged(Stage==Lobby ∧ Phase==InLevel)` → `ReturnToRoom()` (T1.1에서 테스트 작성, 본문은 공유 파일이라 T1.4가 반영 — T1.1과 같은 구현자가 맡으면 T1.1로 이동 가능) |
| `Composition/SemariLevelLifetimeScope.cs`(신규) | `Register<LevelStateBridge>(Scoped).AsSelf().As<ILevelStatePort>()`, `Register<LevelSessionUseCase>(Scoped)`, `Register<LevelHudViewModel>(Scoped)`, `RegisterComponentInHierarchy<LevelHudView>()`, `RegisterComponentInHierarchy<SemariLevelDirector>()` |
| `Composition/SemariRootLifetimeScope.cs` | 변경 없음 예상(입력 수집기는 Adapter 내부 소유). 필요해지면 사유 기록 |
| `Prefabs/Animals/Semari_{Dog,Cat,Hamster}.prefab`(신규) | `NetworkObject` + `Rigidbody` + `NetworkRigidbody3D` + `CapsuleCollider` + `AnimalController` (+ 고양이 `RiderMount`). 그레이박스 메시, 동물별 색(Mint/Coral/Yellow, G-23 팔레트 이름만 차용) |
| `Data/Animals/{Dog,Cat,Hamster}Profile.asset`(신규) | 제안 초기값(§7 D-07 표), 튜닝 대상 |
| `Scenes/Semari_Level01.unity`(신규) + `AgentScripts/BuildSemariLevel01Scene.cs`(신규 빌더) | 3D 그레이박스: 시작 바닥(스폰 3), 대형 상자 1, 상자 목표 위치 표시, 높은 입구 턱(고양이가 상자 위에서만 닿는 높이), 햄스터만 들어가는 좁은 통로(형상 차단 D-09), 통로 안 열쇠(입구에서 보이는 위치, G-12 안내), 출구 문 + 출구 영역, 바닥 출구까지 연결, 낙하 볼륨, `SemariLevelDirector`, `SemariLevelLifetimeScope`, HUD Canvas. GUID 유지 재생성 |
| `ProjectSettings/EditorBuildSettings.asset` | E3: `Semari_Level01` **끝에 추가만** |

### 5.8 P1 수용 조건

| AC | 조건 | 근거 |
|---|---|---|
| AC-P1-01 | 호스트 Start → 3명 모두 `Semari_Level01` 로드, 각자 로비에서 고른 동물 1마리만 조작 | G-04, G-24 |
| AC-P1-02 | 동물 3마리가 호스트 State Authority로 스폰되고, 각 플레이어가 Input Authority. 중복 스폰 0. `Playing` 진입은 현재 로드 세대의 3명 scene-ready 신호 수신 후에만(이전 세대·미점유 신호 무시) | §3.1, §3.5 |
| AC-P1-03 | 강아지만 대형 상자를 밀 수 있다(고양이·햄스터 밀기 입력 시 상자 정지) | G-12, G-16, A-02 |
| AC-P1-04 | 고양이는 바닥에서 입구 턱에 닿지 않고 상자 위에서만 닿는다. 강아지·햄스터는 상자 위에서도 닿지 않는다 | G-14, G-16, A-06 |
| AC-P1-05 | 햄스터가 고양이에 탑승 → 고양이가 상자 위·입구로 점프 → 고양이가 내려주기(또는 햄스터 하차) | G-14 (방식 D-01) |
| AC-P1-06 | 좁은 통로는 햄스터만 진입 가능(형상) | G-12, G-16, A-10 |
| AC-P1-07 | 햄스터가 열쇠를 획득(볼주머니 표시), 하강 후 열쇠로 문을 연다(D-02/D-03 결정대로) | G-07, G-15, A-22 |
| AC-P1-08 | 문 열림 ∧ 3마리 출구 영역 → 전원 화면에 클리어 패널 | G-07, G-12 |
| AC-P1-09 | 강아지·고양이·햄스터 중 누구 하나 없이 클리어하는 경로가 없다(레벨 설계 검토 체크리스트 + 플레이테스트) | G-08, G-16 |
| AC-P1-10 | 다시하기: 누구나 요청 → 호스트가 같은 씬 재로드 → 초기 배치·동일 동물로 재시작. RetryCount는 Adapter가 보존해 성공한 재시작마다 +1(씬 재로드로 0이 되지 않음). 새 Director는 `LoadScene` await 완료 전에도 예정값(+1)을 표시하고, 실패한 재시작은 예정값 롤백으로 확정값 불변, 진행 중 중복 요청 거절 | G-21(리트라이), D-04, §3.7 |
| AC-P1-11 | 방으로 돌아가기(호스트): 로드 성공 후에만 전원 로비 방 화면, 동물 유지·준비 해제, `IsOpen=true`. 로드 실패 시 Stage InLevel·`IsOpen=false`·`LevelPhase` 유지, 중복 요청 거절 | §3.6 |
| AC-P1-12 | 레벨 중 클라이언트 이탈 → `Aborted`("인원 부족"), 클리어 불가, 호스트에게 방 복귀 버튼 | §3.5 |
| AC-P1-13 | 호스트 종료 → 클라이언트는 로비 씬 오프라인으로 복귀, 예외 로그 0 | §3.5 |
| AC-P1-14 | 낙하 시 스폰 지점 복귀, 실패 판정 없음, 제한 시간 없음 | G-27, D-05 |
| AC-P1-15 | 레벨 중 4번째 참가 불가 | §3.5 |
| AC-P1-16 | Core·Presentation asmdef는 Fusion 미참조 유지, Core `noEngineReferences: true` 유지 | 상위 설계 |
| AC-P1-17 | Root Singleton 생성자가 Scoped 타입을 받지 않음, 스폰 객체 전역 조회 0 | §3.2 |
| AC-P1-18 | 모든 구독 해제 쌍, `async void` 0, `FixedUpdateNetwork`/`Update` 할당 0(코드 리뷰) | §3.4 |
| AC-P1-19 | 신규 C# 전부 XML 헤더·`m_`·`func_`·한글 리전·`[ClassName]` 한글 로그 | 코딩 규칙 |
| AC-P1-20 | 허용 파일 외 변경 0, 기존 dirty 상태 보존 | 하네스 |

### 5.9 P1 검증 계획 (실행은 사용자 요청 시에만 — 현재 전부 `not_run`)

| 단계 | 내용 | 증거 |
|---|---|---|
| V1 컴파일(필수, 구현자) | 동일 물리 경로 Unity CLI 배치 컴파일 또는 상주 Editor `unity command`(identity exact match) | `error CS` 0, Semari `warning CS` 0, exit 0 |
| V2 빌더 | 프로젝트 표준 `unity command run_script`(`--project-path <물리 경로>`, `AgentScripts/BuildSemariLevel01Scene.cs`)로 dry run → 실행 `ok`, View 직렬화 참조 non-zero 확인. 이 계획 단계에서는 실행하지 않음 | 명령 로그 |
| V3 EditMode | `Semari.Tests.EditMode` 전체(기존 + P1 신규) | NUnit XML |
| V4 위빙 확인 | Editor 로그에 `Semari.Adapters` 위빙 처리 흔적, `[Networked]` 접근 시 예외 없음 | 로그 |
| V5 3인 실접속 | 플랫폼 조합(크로스 플랫폼 문서 §6.1의 4조합) 개발 빌드 또는 Editor + 빌드 2개로 로비→AC-P1-01~15 시나리오. 지연 체감 기록(D-06 재결정 근거) | 체크리스트 + 영상/로그 |
| V6 경계 회귀 | 로비 기존 동작(슬롯·중복·준비·시작), 방 복귀 후 재시작, 연속 3회 재시작, 재시작 중 이탈, 클리어 직후 호스트 종료 | 체크리스트 |
| V7 하네스 린트 | `bash .agents/scripts/lint/check-harness.sh --project-root .` (요청 시) | 결과 + 기존 부채와 신규 구분 |

PlayMode 자동화(다중 피어)는 Fusion 다중 피어 구성 비용이 커서 P1에서는 수동 V5로 둔다. 자동화는 P2 결정 D-26.

## 6. 보호 경로 예외 요청 (이번에는 수정하지 않음)

> 2026-10-31: P2P 경로에서는 E1(위빙)·E2의 `Fusion.Addons.Physics`·E-X1이 불필요하다. E3(EditorBuildSettings)는 새 계획 E-N5로 이어지며, 새 예외 E-N1~E-N6은 [`2026-10-31-semari-p2p-implementation.md`](2026-10-31-semari-p2p-implementation.md) §3에 있다.

| ID | 파일 | 정확한 변경 | 이유 | 담당·시점 |
|---|---|---|---|---|
| E1 | `Assets/ThirdParty/Photon/Fusion/Resources/NetworkProjectConfig.fusion` | `AssembliesToWeave` 배열에 `"Semari.Adapters"` 1줄 추가. Fusion 프리팹 등록 테이블이 같은 파일에 재생성되면 그 변경도 이 예외에 포함(설치본 동작을 구현 시 확인·기록) | `NetworkBehaviour`·`[Networked]`·`[Rpc]` 위빙 필수. SDK 소스가 아닌 프로젝트 설정 자산이지만 `ThirdParty`·`exclude_root` 경로 | Integration Owner, P0 승인 → T1.2 전 |
| E2 | `Assets/_Game/Semari/Scripts/Adapters/Semari.Adapters.asmdef` | `references`에 `"Fusion.Addons.Physics"`, `"Unity.InputSystem"` 추가(이름은 설치본 asmdef 이름으로 재확인) | `NetworkRigidbody3D`·`RunnerSimulatePhysics3D`, 코드 정의 InputAction | Integration Owner, T1.2 전 |
| E3 | `ProjectSettings/EditorBuildSettings.asset` | `Assets/_Game/Semari/Scenes/Semari_Level01.unity` 끝에 추가(기존 5개 순서·값 불변) | Fusion `LoadScene`은 빌드 인덱스 필요 | Integration Owner, T1.4 |
| E-X1 | `Assets/ThirdParty/Photon/Fusion/Resources/NetworkProjectConfig.fusion` | (조건부) `AllowClientServerModesInWebGL: false` → `true`(WebGL Host/Client 허용). WebGL에서 Fusion Host/Client(현 로비 등)를 계속 쓸 때만 필요. E1의 위빙·프리팹 참조 변경과 별개 항목 | X-02 전원 WebGL 방 + 로비 매칭 경로 결정(T-X2) | Integration Owner, P0-X 승인 후(지금 미변경) |
| (예비) E4 | `ProjectSettings/TagManager.asset`·`DynamicsManager.asset` | 레이어 추가 | D-09에서 형상 차단 대신 레이어 차단을 고르면 필요. 기본안은 불필요 | 결정 시 |
| (예비) E5 | `Packages/manifest.json` | 없음 | P1~P6 모두 설치본으로 충분. 새 패키지가 필요해지면 별도 요청 | — |

## 7. 미확정 결정표 (원문 미정 — 추천안은 계획자 제안이며 원문 확정이 아님)

| ID | 질문 | 추천안 | 대안 | 영향 | 확정 시점 |
|---|---|---|---|---|---|
| D-01 | 고양이–햄스터 탑승 방식·입력 (U-G2) | 햄스터가 고양이 근처에서 Interact → 고양이 등 마운트 지점에 고정(호스트 kinematic 추종). 하차 = 고양이 Interact("내려준다" G-14) 또는 햄스터 Dismount | ① 고양이가 Interact로 햄스터를 집어 올림 ② 고정 없이 물리로 등 위에 서기(Human: Fall Flat식) | `RiderMount` 구조, AC-P1-05. ②는 네트워크 물리 불안정 위험 큼 | P0 |
| D-02 | 열쇠 운반 주체 (U-G3) | 어느 동물이나 1개 운반, 햄스터는 볼주머니 표현 | 햄스터 전용 | `CanPickUpKey`, 레벨 설계 자유도 | P0 |
| D-03 | 문 = 출구? 개방 동작 (U-G3, U-G4) | 출구 문 1개, 열쇠 보유자가 문 앞 Interact → 개방·열쇠 소모, 문 뒤 출구 영역에 3마리 | 열쇠 접촉만으로 자동 개방 | `KeyDoor`, AC-P1-07/08 | P0 |
| D-04 | 리트라이 범위·권한 (U-G1) | 레벨 공통 다시하기, 누구나 요청 즉시 실행(Playing/Cleared/Aborted에서) | 호스트만 / 투표 | AC-P1-10 | P0 |
| D-05 | 실패 조건 (U-G9) | 실패 판정 없음. 낙하 = 스폰 복귀, 막힘 = 다시하기. 제한 시간 없음(G-27) | 유리 바닥 파괴 시 레벨 실패 | Director 상태 수 | P0 |
| D-06 | 물리 예측 | P1은 호스트 단독 시뮬 + 클라이언트 보간. V5 지연 측정 후 재결정 | 클라이언트 `SimulateForward` 예측 | 체감·복잡도 | P0(잠정) → P1 V5 후 |
| D-07 | 동물 물리 초기값 | `AnimalProfile` 제안 초기값: 질량 비 Dog 3 : Cat 1.5 : Hamster 0.5, 고양이 점프만 입구 높이 도달. 실제 수치는 그레이박스 튜닝 | — | 레벨 지오메트리 | P1 중 튜닝, P6 확정 |
| D-08 | 상자 크기별 밀기 (U-G5) | 소형: 전원, 중형: 고양이·강아지, 대형: 강아지 | 소형·중형 모두 전원 | `CanPush`, P4 | P1은 대형만 사용, P4 전 확정 |
| D-09 | 좁은 통로 차단 방식 | 형상(입구 높이 < 고양이 캡슐 높이, > 햄스터) — ProjectSettings 무변경 | 물리 레이어(E4) | AC-P1-06 | P0 |
| D-10 | 키 바인딩 (원문 없음) | WASD 이동, 마우스 시점, Space 점프, E 상호작용, Q 하차, 숫자키 이모지(P3) | 사용자 지정 | 입력 수집기 | P0 |
| D-11 | `Semari_LevelEntry` 처분 | 흐름에서 제외, 파일·BuildSettings 항목 보존 | 삭제(별도 승인) | 빌드 크기 미미 | P1 완료 후 |
| D-12 | 레벨 중 이탈 처리 (§3.5) | `Aborted` + 호스트 방 복귀 버튼. 클라이언트 로드 미도착 대기 한도는 V5 측정 후 | 남은 2명으로 계속 | AC-P1-12 | P0 |
| D-13 | 클리어 후 이동 (U-G10) | P1: 다시하기 / 방으로. P2: 다음 레벨 추가 | 자동 다음 레벨 | HUD | P0 |
| D-14 | 스테이지 패스워드 (U-G7) | 클리어 화면에 레벨 패스워드 표시, 방(로비) 화면에서 호스트가 입력하면 해당 레벨부터 시작. 비밀 아님(로컬 표). **방 비밀번호와 별개** | 저장 데이터 기반 해금 | P2 | P2 전 |
| D-15 | 이모지 카드 목록·표시 (U-G8) | 6장 제안(👍, ❌, ❓, ⬆️ 여기로, ⏳ 기다려, 😂), 동물 머리 위 말풍선 3초, 무제한 | 원문 확정 대기 | P3 | P3 전 |
| D-16 | 몸짓 (U-G8) | 동물 공통 3종(손 흔들기·점프 신호·가리키기) 애니메이션 트리거 | 이모지로 대체 | P3 | P3 전 |
| D-17 | 유리 바닥 ↔ 부서지는 바닥 (U-A2) | 하나의 `BreakableFloor`(무게 등급 임계값 파라미터, 붕괴 후 다시하기로만 복구). "유리" 외형·"무너지는 판" 외형은 변형 | 별개 장치 2개 | P5 | P5 전 |
| D-18 | 시소 구현 | 호스트 물리 `HingeJoint` + 무게 등급 보조 판정. 응용 2가지(햄스터 사출 G-18, 상자로 강아지 상승 A-15) 둘 다 레벨 시험 | 스크립트 애니메이션 | P4 | P4 전 |
| D-19 | 야간 시야 (U-A8) | 어두운 구역 볼륨 + 숨김 장치는 **고양이 클라이언트에서만 렌더**(상태는 공유, 표시만 로컬). 상시 발동 | 토글 능력 | P5 | P5 전 |
| D-20 | 보이스 | 원문(G-30)은 음성 소통을 배제하지 않을 뿐 인게임 보이스 구현 요구는 없음(원문 미정). **추가 구현 범위 아님** — 플레이어가 외부 수단으로 대화하는 것을 전제로 하고 Photon Voice 추가·계정 서비스는 하지 않음. 사용자가 원하면 별도 요청 | 인게임 Photon Voice(별도 범위·승인) | 없음(현 범위) | 사용자 요청 시 |
| D-21 | 고양이 속도 (U-G11/U-A10) | "보통 속도 + 높은 점프"(기획서 우선, README §3) | 빠른 이동 | `AnimalProfile` | P1 튜닝 |
| D-22 | 장치 수치(발판 무게, 동시 스위치 허용 시간, 쳇바퀴 유지 시간, 도르래 유지) (U-A1, U-A5~A7) | 무게는 등급 임계값(발판: ≥ Cat 등급, G-20 햄스터 제외), 동시 허용 0.5초, 쳇바퀴 감쇠 5초, 도르래는 당기는 동안만 상승 — **모두 제안값** | — | P4/P5 | 각 Phase 전 |
| D-23 | 레벨 수·순서 (U-G10) | P6 시작 전 기획 확정. 계획 기본 5레벨(장치 군별) | — | P6 | P5 완료 시 |
| D-24 | 스폰 객체 DI(`ObjectProvider`) | 필요 시점까지 만들지 않음 | 지금 Root Provider 추가 | 상위 설계 §4.1 예고와 차이 | 필요 발생 시 |
| D-25 | 카메라 | 의존 없는 단순 3인칭 추종 | Cinemachine(설치됨, asmdef 참조 추가 필요) | E2 범위 | P1 |
| D-26 | 멀티피어 PlayMode 자동화 | P2에서 비용 조사 후 결정 | 수동 유지 | 회귀 비용 | P2 |
| D-27 | 버튼 동작 (U-A4) | 누르는 동안 활성 + 토글형 변형 파라미터, "계패"는 "개폐"로 해석(확인 필요) | — | P4 | P4 전 |
| D-28 | 파괴 입력 (U-A3) | 강아지 돌진(달리기 중 접촉 속도 임계) 시 파괴 | Interact | P5 | P5 전 |
| D-29 | 볼주머니 용량·배터리 용도 (U-A9) | 1개, Dismount 키로 뱉기. 배터리 = 전원 소켓 장치에 넣으면 일정 시간 전원(쳇바퀴와 같은 "전원" 출력) | — | P5 | P5 전 |

**P1 착수에 필요한 최소 답변**: D-01, D-02, D-03, D-04, D-05, D-09, D-10, D-12, D-13 + 예외 E1~E3 승인. 나머지는 해당 Phase 전까지.

## 8. P2~P6 상세

### P2 레벨 루프 확장

| 항목 | 파일 | 완료 기준 |
|---|---|---|
| 레벨 카탈로그 | `Core/Domain/LevelId.cs`, `LevelCatalog.cs`(순서·패스워드 표, 순수 C#), `Adapters/Level/LevelSceneTable.cs`(LevelId → 씬 경로, 빌드 인덱스 조회는 Adapter) | 레벨 2개 이상 순서 이동 EditMode 테스트 |
| 다음 레벨 | `ILobbyPort.StartLevelAsync(LevelId)` 오버로드, `LobbySnapshot`에 `LevelId` 필드(와이어 포맷 버전 증가 — `LobbyWireCodec` 길이 변경, 구버전 거절) | 클리어 → 호스트 "다음 레벨" → 전원 이동 |
| 스테이지 패스워드(G-25) | `Core/Domain/StagePassword.cs`(검증), `LobbyViewModel/View` 패스워드 입력 필드(호스트만), 클리어 패널 패스워드 표시 | 패스워드 입력 → 해당 레벨 시작, 틀린 값 거절. 방 비밀번호 기능과 이름·UI 분리 |
| BuildSettings | E3와 같은 방식 레벨별 추가 | 예외 재요청 |

### P3 소통

| 항목 | 파일 | 완료 기준 |
|---|---|---|
| 이모지 카드(G-29, G-10) | `Core/Domain/EmojiCard.cs`(목록), `Adapters/Level/EmojiEmitter.cs`(`[Rpc]` All, 쿨다운 없음·보유 제한 없음), `Presentation/Level/EmojiBarView/ViewModel` | 3명 모두 상대 머리 위 표시, 개수·횟수 제한 없음 |
| 몸짓(G-06) | `AnimalController` 제스처 트리거 `[Networked]` 또는 RPC, 애니메이터(아트 P6 전 임시) | 3명에게 동일 재생 |
| 소통 없이 클리어(G-30) | `Core/Domain/ChallengeFlags.cs`, 클리어 패널에 "이모지 미사용 클리어" 배지(사용 횟수 집계는 호스트) | 이모지 0회 클리어 시 배지 |
| 보이스 | 구현 없음 — 원문에 인게임 보이스 요구 없음(D-20) | 보이스 관련 코드·패키지 변경 0 |

### P4 무게·스위치 장치 (공통 출력: `IDeviceOutput` 없음 — 장치는 `[Networked] bool IsActive`를 노출하고 문·플랫폼이 직렬화 참조로 읽는다. 추상화는 실제 2번째 소비자가 생길 때만)

| 장치 | 파일 | 완료 기준 |
|---|---|---|
| 상자 크기(G-17, A-12) | `PushableBox` `BoxSize` 3종 프리팹, `CanPush` D-08 | 소·중·대 밀기 권한 테스트, 상자 위 등반, 발판 하중 연계 |
| 발판(G-20, A-14) | `Adapters/Level/Devices/PressurePlate.cs`, `LevelRules.IsPlateActive(totalWeightTier, threshold)` | 햄스터 단독 미작동, 강아지·상자 작동, 상자로 유지 |
| 시소(G-18, A-15) | `Devices/Seesaw.cs` | 응용 2가지 각각 레벨 그레이박스에서 재현 |
| 버튼(A-13) | `Devices/PushButton.cs` | ON/OFF·문 연동, D-27 |
| 동시 조작 스위치(A-17) | `Devices/SimultaneousSwitchGroup.cs`, `LevelRules.AreAllActiveWithin(...)` | 분산 발판 전부 허용 시간 내 → 문 개방 |
| 트램폴린(G-22) | `Devices/Trampoline.cs` | 동시 착지 시 추가 높이(타이밍 판정 D-22), 장난감으로 단독 사용 가능 |
| 출력 대상 | `Devices/PoweredDoor.cs`, `MovingPlatform.cs` | 장치 입력 → 문·플랫폼 |

### P5 능력 전용 장치

| 장치 | 파일 | 완료 기준 |
|---|---|---|
| 파괴 가능한 벽(A-04, A-16) | `Devices/BreakableWall.cs`(`[Networked] IsBroken`), D-28 | 강아지만 파괴, 뒤 경로 노출, 다시하기로 복구 |
| 유리/부서지는 바닥(G-21, A-08, A-20) | `Devices/BreakableFloor.cs`, D-17 | 강아지 진입 시 붕괴, 고양이·햄스터 통과, 경로 분리, 다시하기 복구 |
| 도르래 엘리베이터(A-18) | `Devices/PulleyElevator.cs` | 강아지가 줄 상호작용 중 플랫폼 상승, 고양이·햄스터 탑승 이동 |
| 쳇바퀴 발전기(A-19) | `Devices/HamsterWheelGenerator.cs`, `LevelRules.PowerAfter(...)` | 햄스터만 발전, 유지·감쇠, 문·장치 전원 |
| 선풍기(G-19) | `Devices/Fan.cs`(바람 영역 힘, 질량 등급 기준) | 햄스터·가벼운 물체 밀림, 고양이/강아지가 막으면 뒤쪽 이동 가능 |
| 어두운 구역·야간 시야(A-07, A-21) | `Adapters/Level/DarkZone.cs`, `Presentation`이 아닌 로컬 렌더 Adapter `NightVisionRenderer.cs`(URP 볼륨·라이트, 렌더링 최적화 문서 확인) | 고양이 화면에서만 숨김 장치 보임 |
| 볼주머니 아이템(A-11, A-22) | `KeyItem` 일반화 → `PouchItem`(열쇠·배터리), `Devices/BatterySocket.cs`, D-29 | 햄스터만 통로 안 물건 조달, 배터리로 장치 전원 |

### P6 콘텐츠·아트·빌드

| 항목 | 완료 기준 |
|---|---|
| 레벨 2~N | 각 레벨 문서(`docs/superpowers/specs/` 레벨 시트, 별도 승인)와 "동물 하나 빼면 불가" 체크(G-08, G-16), 장치 전부 최소 1회 사용 |
| 아트(G-23, G-11) | 로우폴리 2등신 동물 3종 + 동물별 무늬, Mint/Coral/Yellow/Outline, 윤곽선·접지 그림자. URP 렌더링 최적화 문서 기준 측정 |
| 빌드 | WebGL·Windows·macOS Player Build 각 1회(사전 게이트 통과 변경분, 사용자 요청 시), 3대 실기 플레이테스트를 전원 WebGL·혼합 4조합으로([크로스 플랫폼 문서](../../architecture/semari-cross-platform-networking.md) §6.1 X-AC1~X-AC7) |

## 9. 요구 추적표 (전 원문 기능)

`P1/T1.x` = §5, `P2~P6` = §8. 수용 조건 열의 AC는 §5.8, 나머지는 §8 완료 기준.

| REQ | PDF p. | 기존 현황 | 계획 Phase/Task · 주요 파일 | 수용 조건 |
|---|---|---|---|---|
| G-01 | 기획 1 | 3인 로비 구현 | 전 Phase | 3인 협동 물리 퍼즐 완주(AC-P1-08) |
| G-02 | 기획 1,3,10 | 사용자 확정 WebGL + Windows + macOS 크로스 멀티플레이, 전원 WebGL 방 지원 | P0-X 매칭 + P2P 검증 → P6 빌드 | WebGL·Windows·macOS 빌드 + 혼합·전원 WebGL 방 검증([크로스 플랫폼 문서](../../architecture/semari-cross-platform-networking.md) §6.1) |
| G-03 | 기획 1 | — | P6 레벨 길이 | 짧은 세션 레벨(정성) |
| G-04 | 기획 2 | 로비 3슬롯·중복 방지 | P1/T1.2 `SemariLevelDirector` 스폰 | AC-P1-01, 02 |
| G-05 | 기획 2,5 | `Animal` enum만 | P1/T1.1 `AnimalCatalog`, T1.2 `AnimalProfile` | AC-P1-03~06, D-21 |
| G-06 | 기획 2 | 없음 | P3 몸짓 | §8.P3 |
| G-07 | 기획 2 | 없음 | P1 `KeyItem`·`KeyDoor`·`ExitZone`·`LevelRules.IsCleared` | AC-P1-07, 08 |
| G-08 | 기획 3,7 | — | P1 레벨 설계, P6 레벨 체크 | AC-P1-09, §8.P6 |
| G-09 | 기획 3 | — | P1 그레이박스 가독성, P6 아트 | 플레이테스트 정성 |
| G-10 | 기획 4 | — | 원칙: 단순 조작(D-10), 기능이 보이는 오브젝트 | P1·P4 리뷰 |
| G-11 | 기획 5 | — | P6 무늬 | §8.P6 |
| G-12 | 기획 6 | 없음 | P1 `Semari_Level01` 빌더, HUD 힌트 열 | AC-P1-03~08 |
| G-13 | 기획 7 | 없음 | P1 `PushableBox` | AC-P1-03 |
| G-14 | 기획 7 | 없음 | P1 `RiderMount` (D-01) | AC-P1-04, 05 |
| G-15 | 기획 7 | 없음 | P1 `KeyItem`, 좁은 통로 | AC-P1-06, 07 |
| G-16 | 기획 7 | — | P1 `LevelRules` + 레벨 형상 | AC-P1-03, 04, 06, 09 |
| G-17 | 기획 8 | — | P1 대형만, P4 3종 | AC-P1-03, §8.P4 |
| G-18 | 기획 8 | — | P4 `Seesaw`(햄스터 사출) | §8.P4 |
| G-19 | 기획 8 | — | P5 `Fan` | §8.P5 |
| G-20 | 기획 8 | — | P4 `PressurePlate` | §8.P4 |
| G-21 | 기획 8 | — | P1 다시하기, P5 `BreakableFloor` | AC-P1-10, §8.P5 |
| G-22 | 기획 8 | — | P4 `Trampoline` | §8.P4 |
| G-23 | 기획 9 | — | P1 팔레트 이름 색, P6 아트 | §8.P6 |
| G-24 | 기획 10 | 선착순 선택·준비·호스트 시작 구현(웹·링크는 미적용) | P1 레벨 시작 연결 | AC-P1-01 |
| G-25 | 기획 10 | — | P2 스테이지 패스워드 (D-14) | §8.P2 |
| G-26 | 기획 11 | 옛 코드 삭제 상태 | 전 Phase 배제 | 파밍·재화·성장 코드 0 |
| G-27 | 기획 11 | — | P1 제한 시간 없음 | AC-P1-14 |
| G-28 | 기획 11 | — | P1 능력 기반 역할 | AC-P1-03~06 |
| G-29 | 기획 11, 4 | — | P3 이모지 | §8.P3 |
| G-30 | 기획 11 | — | P3 챌린지 배지, D-20 | §8.P3 |
| A-00 | 능력 1 | — | 3D 근거 | §0 |
| A-01 | 능력 2 | — | P1 `AnimalCatalog` Dog | AC-P1-03 |
| A-02 | 능력 2 | — | P1 `PushableBox` Large | AC-P1-03 |
| A-03 | 능력 2 | — | P4 `PressurePlate` | §8.P4 |
| A-04 | 능력 2 | — | P5 `BreakableWall` (D-28) | §8.P5 |
| A-05 | 능력 3 | — | P1 `AnimalProfile` Cat (D-21) | AC-P1-04 |
| A-06 | 능력 3 | — | P1 점프 높이 형상 | AC-P1-04 |
| A-07 | 능력 3 | — | P5 `DarkZone` | §8.P5 |
| A-08 | 능력 3 | — | P5 `BreakableFloor` | §8.P5 |
| A-09 | 능력 4 | — | P1 Hamster | AC-P1-06 |
| A-10 | 능력 4 | — | P1 좁은 통로(D-09) | AC-P1-06 |
| A-11 | 능력 4 | — | P1 열쇠 볼주머니 표현, P5 `PouchItem` | AC-P1-07, §8.P5 |
| A-12 | 능력 5 | — | P1 등반·밀기, P4 하중 연계 | AC-P1-03/04, §8.P4 |
| A-13 | 능력 6 | — | P4 `PushButton` (D-27) | §8.P4 |
| A-14 | 능력 7 | — | P4 `PressurePlate` | §8.P4 |
| A-15 | 능력 8 | — | P4 `Seesaw`(상자로 강아지 상승) | §8.P4 |
| A-16 | 능력 9 | — | P5 `BreakableWall` | §8.P5 |
| A-17 | 능력 10 | — | P4 `SimultaneousSwitchGroup` | §8.P4 |
| A-18 | 능력 11 | — | P5 `PulleyElevator` | §8.P5 |
| A-19 | 능력 12 | — | P5 `HamsterWheelGenerator` | §8.P5 |
| A-20 | 능력 13 | — | P5 `BreakableFloor` (D-17) | §8.P5 |
| A-21 | 능력 14 | — | P5 `NightVisionRenderer` (D-19) | §8.P5 |
| A-22 | 능력 15 | — | P1 열쇠, P5 배터리 (D-29) | AC-P1-07, §8.P5 |

커버리지: G-01~G-30(30건), A-00~A-22(23건) 전부 Phase·파일·수용 조건에 연결됨.

## 10. 남은 위험

| 위험 | 영향 | 완화 |
|---|---|---|
| 기본 로비 3인 실접속 미검증 | P1 전체가 로비 경로에 의존 | V5 첫 단계에서 로비부터 확인, 결함은 별도 수정 Task |
| 호스트 단독 물리의 입력 지연 | 조작감 저하(특히 점프 타이밍 G-22) | D-06 측정 후 예측 도입 |
| 탑승 물리 불안정(kinematic 추종 중 충돌) | AC-P1-05 실패 | 탑승 중 햄스터 콜라이더 비활성 + 하차 위치 보정, 대안 D-01 |
| 위빙 등록이 `ThirdParty` 경로 | 보호 경로 변경 필요 | E1 단일 예외, Integration Owner |
| 로비 씬의 첫 네트워크 로드(방 복귀) | 로비 View 초기화 경로 미검증, 스냅샷보다 씬이 먼저 도착 | §3.6 "돌아가는 중" 표시, V6 시나리오 |
| 클라이언트 scene-ready 신호 시점 | 콜백 선택에 따라 Director 바인딩 전 신호 유실 가능 | §3.5 세대 기반 신호, 설치본 확인 후 콜백 확정, 미도착 한도 D-12 |
| Fusion 씬 객체 `Spawned`와 주입 순서 | Director 바인딩 누락 | §3.3 핸드셰이크 |
| 원문 미정 다수 | 재작업 | P0 최소 답변 목록, 제안값 명시 |
| P2P 전송·Fusion netcode 대체(D-X1) | `com.unity.webrtc` WebGL 미지원 → 플랫폼별 전송 이원화, Fusion 인게임 상세 재사용 불가로 §3~§5 재작성 | P0-X T-X1·T-X3 |
| WebGL 호스트 탭 비활성 | WebGL 호스트 탭 비활성 시 방 전체 정지 | P0-X T-X5 정책(감지·resume·timeout은 제안, 미확정), 호스트 종료는 §3.5 전원 복귀 |
| NAT 실패(D-X3 relay 폴백 확정) | relay도 실패·무료 한도 소진 시 참가 불가, relay 서비스 미선정 | P0-X T-X5 relay 후보·한도 비교, X-AC8. 실패 안내는 제안·미확정 |
| Photon 무료 한도(D-X2) | CCU·traffic 초과 가능, 현재 앱 실제 플랜·Realtime 단독 시 100 CCU 적용 미확인 | P0-X T-X5 실측·보수 운영 제안, 초과 시 자동 유료 전환 없이 사용자 결정 |

## 11. 승인 요청 항목

0-1. (2026-10-31) P2P 상세 계획 [`2026-10-31-semari-p2p-implementation.md`](2026-10-31-semari-p2p-implementation.md) §2 게이트(G-ALL·G-SDK·G-MAC·G-ACC·G-RELAY·G-REGION·G-LAUNCH·G-D) 답변
0. P0-X: relay 서비스·무료 한도 선정, P2P 전송 호환·시그널링·복제 설계·탭 제약·무료 예산 검증 계획과 조건부 E-X1([크로스 플랫폼 문서](../../architecture/semari-cross-platform-networking.md)) — D-X1(Photon 매칭 + P2P)·D-X2 무료 우선·D-X3 직접 우선 + 무료 relay 폴백은 확정됨
1. 전개 옵션 A(첫 3인 수직 기능부터) 채택
2. P1 범위·Task 분해·write scope·DAG(§5)
3. 예외 E1~E3(§6) 승인과 Integration Owner 지정
4. P1 착수용 결정 D-01, D-02, D-03, D-04, D-05, D-09, D-10, D-12, D-13 답변(추천안 수용 여부)
5. P1 검증 범위(V1은 구현 필수, V2~V7 중 실행할 항목)

승인 전에는 어떤 제품 코드·씬·프리팹·설정도 변경하지 않는다.
