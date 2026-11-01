# Semari N6 통합 실행 인계 — 승인 계획 내 조립 체크리스트 (2026-11-01)

- 작성자: 윤승종 · 작성 worker: Claude Opus 5.5 계획자(Orca `task_ae8bbc8f1ba1` / `ctx_20ca9949ea9d`) · 후속 실행: Codex Integration Owner(현재 사용자 역할 배정)
- **성격: 문서만.** 이미 승인된 [P2P 실행 계획](../superpowers/plans/2026-10-31-semari-p2p-implementation.md)(이하 "P2P 계획". **링크는 parent `docs/implementation/` 배치 기준**이다. 이 child에는 해당 계획이 없으므로 child에서는 `parent/docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md` 절대 경로로 읽는다) §4 N6 행·§5.7·§3 E-N1~E-N7을 실제 소스 API에 맞춰 **조립 순서·값·체크 항목으로 구체화**한다. 새 아키텍처·새 요구·새 예외·새 API 제안은 없다. 구현·검수 주체를 대체하지 않는다.
- 상태: N6 **미착수**. 이 문서 작성 중 제품 C#·scene·prefab·asset·Packages·ProjectSettings·하네스·Git 변경 0, Unity 실행 0, 테스트 0.
- 실행 루트(이 문서): `linked_worktree` `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n5a`, branch `frod2793/semari-p2p-n5a`, HEAD `e95fe3ad31c98a0e82ddbdeb02aea967774c6e92`, child `ProjectVersion.txt=6000.3.19f1`. Editor 비의존(문서 1개) → 상주 identity·pid·port `N/A`, 컴파일 `N/A`, 테스트·Unity 실행·Build 권한 `none` → 전부 `not_run`.
- 하네스: 자기 `AGENTS.md`·`.agents/AGENTS.md`·`CLAUDE.md`·`.agents/config/project-profile.conf`(`confirmation_status=pending` 그대로) 직접 재독. Core architecture-principles·naming·unity-safety·unity-validation, onboarding parallel-work·agent-tooling·unity-cli·unity-worktree-cli, Karpathy Guidelines·`writing-plans` 적용. 사용자 확정 스택(Hexagonal Clean + MVVM, VContainer, UniTask, WebGL·Windows·macOS 혼합, 브라우저 호스트, 3인) 유지.

> 경로 표기: `parent` = `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`(실제 `ProjectVersion.txt=6000.3.26f1`, branch `dev`, HEAD `5b1dc698a4454651601c272ae255b4d8f47d9549`), `n5a` = 이 child, `n3b` = `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3b`. 상대 경로 `Assets/...`는 각 root 기준.

---

## 0. 원문 목표 고정 (변경 금지)

| 항목 | 원문 근거 | 이 문서에서의 취급 |
|---|---|---|
| N6 = Integration Owner 단독, 공유 핫스팟 단일 소유 | P2P 계획 §4 N6 행 | 순서·allowlist만 구체화 |
| 활성 세션 경로 1개(`PhotonP2PSessionAdapter`), Fusion 등록 0, 보존 파일 무수정 | P2P 계획 §1, §5.7 수용 | Root 등록 형태만 인계 |
| 첫 퍼즐 G-13→G-14→G-15→G-07: 높은 입구 턱 + Dog 대형 상자 + Cat 점프·Hamster 탑승 + Hamster 좁은 통로 깊은 열쇠 + 문 + 출구 3명 | 인게임 계획 §5.7 T1.4 빌더 행, AC-P1-03~09 | 요구 축소 0. 수치는 **제안값**(§5) |
| D-07: 질량 비 Dog 3 : Cat 1.5 : Hamster 0.5, 고양이 점프만 입구 높이 도달, 실제 수치는 그레이박스 튜닝 | 인게임 계획 §7 D-07 | 원문 확정 수치 아님. N6/N7 실물리 검증 전제 |
| AC-P1-01~20, AC-N-01~20, 53요구(G-01~G-30, A-00~A-22) | 인게임 §5.8·§9, P2P 계획 §6·§7 | 삭제·완화 0. 실행 여부만 §7에 표시 |
| 실 SDK·Windows·WebGL·혼합 3인·relay·AppId | P2P 계획 G-SDK·G-ACC·G-RELAY | 미준비분은 `not_run`. 코드 통합 중단 사유 아님 |

---

## 1. 입력 권위와 읽기 시점 SHA

### 1.1 수용 완료 입력 (정적 검수 수용, Unity 미검증)

| 입력 | 위치 | 상태 |
|---|---|---|
| N5b 보고 | `n5a/docs/implementation/semari-p2p-n5b-code-2026-11-01.md` (SHA `35b8f693393b…`) | 메인 code 단계 수용. 20 C#의 SHA는 보고서 표와 이번 재계산이 **전부 일치**(2026-11-01 읽기) |
| N5b R1 diff | `/tmp/semari-n5b-20261101/InputSequencer-r1.patch`, `InputSequencerTests-r1.patch` | parent 현재 `InputSequencer.cs`=`d2b0c2d0…`, `InputSequencerTests.cs`=`d8df8be8…` = N5b 착수 baseline과 동일 → patch 적용 전제 성립 |
| N5c 보고 | `n3b/docs/implementation/semari-p2p-n5c-code-2026-11-01.md` | 메인 code 단계 수용. 대상 4+3 파일 SHA는 보고서 §7과 이번 재계산이 **전부 일치**(2026-11-01 읽기). parent `LobbyView.cs` 현재 = 커밋 `5b1dc698` blob(`83c1ce3e…`) |
| N3 통합 보고 | `parent/docs/implementation/semari-p2p-transport-integration-2026-11-01.md` | parent 반영 완료(Native·Browser·E-N7 계약), 런타임 `not_run` |

### 1.2 진행 중 입력 — **moving, 수용 완료로 확정 금지**

parent N4는 읽기 시점(2026-11-01 19:42 KST 1차, 19:53 재관측) 기준 미커밋·미수용이다. 두 읽기 사이에도 Adapter가 바뀌었다(실제 moving). N6 착수 시 아래 SHA와 다르면 N4 owner의 최신 수용 보고를 기준으로 재대조한다.

| parent 파일 | 읽기 시점 SHA-256 |
|---|---|
| `Assets/_Game/Semari/Scripts/Adapters/Network/Photon/PhotonP2PSessionAdapter.cs` | 19:53 `ddad02c164c1b1a3377eb4469e310da8b2ca4fa5a245dcdf538d100bdfdb475d` (19:42 `791ef5f3…`). 생성자 시그니처·`ServiceLoop`·Dispose 경로는 두 시점 동일 |
| `…/Network/Photon/PhotonRoomConfig.cs` | `c49214a9e28517aead7f3bc717e42526f9adab92bd03d69aa26f853e89953d92` |
| `…/Network/Photon/PhotonRoomPolicy.cs` | `eacc182f607153277a2aed5623cca805ce29008ed20389e7354d0ae6d134d5ce` |
| `…/Network/Photon/PhotonSignaling.cs` | `1032a6a83df6e70d95f62a6f5c89418a7fd0c529da608a5aacb9d0cfe1b93add` |
| `…/Adapters/P2P/Link/P2PLinkHub.cs` | `ae056b78640ead953e6fd71d8f4f89b7483179d42891bf09579fb050d20f4216` |
| `…/Adapters/P2P/Link/TurnDevCredentialSource.cs` | `e0b9633ceaed28110f3ebb479f7fa4ec70ba590977cdafa2da4fdc60d32f17cf` |
| `…/Adapters/P2P/Link/IGameChannel.cs`(N3 반영 계약) | `2826d315af46969fe0f73e852f2eb963d585b0a853a7cad3ec9a7001609450d0` |
| `…/Composition/SemariRootLifetimeScope.cs`(HEAD와 동일, Fusion 등록 상태) | `1f1b9a213334e5d473d1f0f0b6ac9af07a43ae7d40d83df410415615fdbd3833` |
| `AgentScripts/BuildSemariLobbyScene.cs` | `2f501a686ca80d9cdce9e83cb5fb0e9617a103a6be5c4785dec9fecc84464553` |

N4 owner 확정 경계(coordinator 전달, 2026-11-01): Root는 Actor 미정 `P2PLinkHub(driver, clock, rtcConfig)` 1개를 만들고 같은 인스턴스를 `PhotonP2PSessionAdapter(hub, configSource?, clock?, loadScene?)`에 주입한다. `ConfigureSession/ResetSession`이 peer·epoch·seq·Barrier를 정리하고, 실제 드라이버 Dispose는 Root 해제 때 한 번. Root는 Request 25/26을 중복 소비하지 않으며 N5b `LevelStateBridge`가 호스트의 `ILevelFlowPort` 공개 명령을 호출하고, Root는 CAS·씬 플래그·Barrier·로컬 로드 완료를 소유한다. **이 경계는 위 moving 소스의 실제 선언과 일치함을 읽기로 확인했다**(아래 §3).

### 1.3 Native SDK (E-N1)

- parent `Assets/_Game/Semari/Plugins/`에는 현재 `WebGL/` jslib 2개뿐이고 `macOS/`·`Windows/` 바이너리는 아직 **제품 경로에 없다**.
- **macOS: SDK artifact 준비·수용(범위 한정).** SDK worker `task_74f2b7f063e1` 보고 `n3b/docs/implementation/semari-p2p-native-sdk-build-2026-11-01.md`(SHA `de76ab7e…`)·고지 `semari-p2p-native-third-party-notices-2026-11-01.md`(SHA `9dba9ab9…`). 공식 libdatachannel `v0.24.6` + MbedTLS 3.6.5 static, macOS 11.0 universal shared:
  - 정확 경로 `/private/tmp/semari-native-sdk-20261101-task_74f2b7f063e1/artifact/libdatachannel.dylib`, SHA-256 `3c1f5e21e4f50a178e1db7ecb6f92aa7c53afb571c9ae3d65941d063ede67f49`(이번 재계산 일치), `lipo`: `x86_64 arm64`, `otool -D`: `@rpath/libdatachannel.0.dylib`.
  - 메인 수용 범위: macOS universal 빌드 + arm64 C API·C#(.NET) 2peer direct smoke(`main-review-acceptance.txt`). **Unity loader·plugin import·Intel 실행·IL2CPP·서명/notarization은 `not_run`.**
  - N6 E 묶음: 이 파일을 byte 그대로 `Assets/_Game/Semari/Plugins/macOS/libdatachannel.dylib`로 복사(SHA 대조), `THIRD_PARTY_NOTICES.md`는 고지 문서 원문 기준, `.meta`는 Unity import 후 Editor·macOS Standalone 플랫폼만 지정. install-name(`@rpath/…0.dylib`)이 Unity loader에서 해석되는지는 S5에서 확인(`unknown`). artifact가 `/private/tmp`에 있어 OS 정리로 사라질 수 있음 → N6 착수 직후 SHA 확인, 부재 시 `not_run: sdk_artifact_missing`.
- **Windows x64 DLL: 없음.** Windows toolchain·공식 사전 빌드 asset 부재로 빌드·PE 검사 `not_run`(SDK 보고 §5). macOS 파일을 DLL로 이름 바꾸지 않는다. Windows Standalone 런타임 P2P는 `not_run`, C# 컴파일·N6 진행은 계속.

---

## 2. N6 정확 파일 allowlist와 부분 통합 순서

### 2.1 allowlist (이 표 밖 parent 경로 변경 0)

| 묶음 | 경로(parent) | 근거 | 동작 |
|---|---|---|---|
| A. N5b 복사 | `Assets/_Game/Semari/Scripts/Adapters/Level/{AnimalMotor,AnimalProfile,ClientInterpolator,ExitZone,HostInputBuffer,InteractionResolver,KeyDoor,KeyItem,LevelNetSync,LevelStateBridge,LocalFollowCamera,NetEntity,PushableBox,RespawnVolume,RiderMount}.cs`(15) + `Adapters/Input/SemariInputCollector.cs`(1) + `Tests/EditMode/P2P/{HostInputBuffer,ClientInterpolator,LevelStateBridge,LevelInteraction}Tests.cs`(4) | N5b 보고 "신규20" | n5a 파일을 byte 그대로 신규 복사(SHA 표 대조) |
| A'. N5b R1 diff | `Adapters/P2P/Protocol/InputSequencer.cs`, `Tests/EditMode/P2P/InputSequencerTests.cs` | N5b R1 추가 승인 | patch 적용. 결과 SHA가 `cc9cdcb5…`/`38eef28e…`인지 대조. `/tmp` patch가 사라졌으면 **parent 현재 SHA = baseline(`d2b0…`/`d8df…`)일 때만** n5a 최종본 byte 복사로 동치 처리하고 그 사실을 보고 |
| A''. N5b 보고서 | `docs/implementation/semari-p2p-n5b-code-2026-11-01.md` | 동일 | 복사 |
| B. N5c 복사 | `Scripts/Presentation/Level/{LevelHudViewModel,LevelHudView}.cs`, `Scripts/Presentation/Lobby/{LobbyViewModel,LobbyView}.cs`, `Tests/EditMode/{LevelHudViewModelTests,FakeLevelFlowPort,LobbyViewModelTests}.cs`, `docs/implementation/semari-p2p-n5c-code-2026-11-01.md` | N5c 보고 §6 | n3b 파일 byte 복사. parent `LobbyView*.cs`는 HEAD와 동일(clean) 확인 → N5c baseline(커밋 `5b1dc698` blob)과 일치 전제 |
| C. Composition | `Scripts/Composition/SemariRootLifetimeScope.cs`(수정), `Scripts/Composition/SemariLevelLifetimeScope.cs`(신규) | P2P 계획 §5.7 | §3 형태로 등록. `SemariLobbyLifetimeScope.cs` 변경 없음 예상(§5.7) |
| D. asmdef(E-N3) | `Scripts/Adapters/Semari.Adapters.asmdef`, `Tests/EditMode/Semari.Tests.EditMode.asmdef` | E-N3 | Adapters: 읽기 시점 이미 `PhotonRealtime`·`Unity.InputSystem` 포함(N4 moving) → **확인만**. Tests: 현재 `["Semari.Core","Semari.Adapters","UniTask","UnityEngine.TestRunner","UnityEditor.TestRunner"]` → `"Semari.Presentation"` 1개 추가(N5c 테스트용). `VContainer`·`Unity.TextMeshPro`·`UnityEngine.UI` 등 추가 필요 여부는 컴파일 결과로만 판단하고, 필요하면 E-N3 범위 밖이므로 coordinator에 보고 |
| E. 바이너리·importer(E-N1) | `Assets/_Game/Semari/Plugins/{Windows/x86_64/datachannel.dll, macOS/libdatachannel.dylib}` + `.meta` 플랫폼 지정, `Plugins/THIRD_PARTY_NOTICES.md` | E-N1 | macOS dylib: §1.3 수용 artifact를 SHA 대조 후 복사. Windows DLL: 산출물 없음 → `not_run: windows_artifact_absent`. `.meta`(NativePluginImporter)는 Unity import 결과를 기준으로 플랫폼 체크만 조정 |
| F. link.xml(E-N4) | `Assets/_Game/Semari/link.xml` | E-N4 | 읽기 시점 `PhotonWebSocket`·`Photon3Unity3D` preserve 이미 존재 → 확인만 |
| G. 그레이박스 자산 | `Assets/_Game/Semari/Data/Animals/{Dog,Cat,Hamster}Profile.asset`, `Assets/_Game/Semari/Prefabs/Animals/Semari_{Dog,Cat,Hamster}.prefab`, `Assets/_Game/Semari/Scenes/Semari_Level01.unity`, `AgentScripts/BuildSemariLevel01Scene.cs` | P2P 계획 N6 행, 인게임 §5.7 | 빌더 1개가 생성. 자산 텍스트 수동 편집 0 |
| H. BuildSettings(E-N5) | `ProjectSettings/EditorBuildSettings.asset` | E-N5 | `Assets/_Game/Semari/Scenes/Semari_Level01.unity` **끝에 추가만**, 기존 5개(Title·Game·OutGame·Semari_Lobby·Semari_LevelEntry) 순서·값 불변 |
| I. 공유 Core | `Core/Domain/LobbyRoster.cs`, `Core/UseCases/{SessionCoordinator,SessionStateRelay}.cs` | P2P 계획 §5.7 | parent에 이미 `ReturnToLobby()`(LobbyRoster.cs:218)·`ReturnToRoom()`(SessionCoordinator.cs:171) 존재. **변경 필요가 컴파일·회귀로 확인될 때만** 수정, 아니면 0 |
| 자동 생성 | 위 신규 파일의 `.meta` | 하네스 | Unity 정식 import로만 생성. 수동 `.meta`·GUID 복사 0 |

**복사 제외(명시)**: child 계약 사본(`n5a` `IGameChannel.cs`·`LinkStatus.cs`, `n3b` `SessionCoordinator.cs`·`LevelSessionUseCase.cs`·`LinkStatus.cs`), child asmdef 전부, child의 다른 Core(`LobbyRoster`·`SessionStateRelay`·`SessionCoordinator` 차이본), child `.meta`. `Semari_Lobby.unity`·`BuildSemariLobbyScene.cs`도 allowlist 밖 — **로비 빌더를 실행하지 않는다**(그 `Run()`은 Root prefab·VContainerSettings·EditorBuildSettings까지 다시 쓴다).

### 2.2 순서와 근거

충돌 없음 근거: A·A'·B는 서로 다른 경로이며 parent에 없는 신규 파일(A·B 일부) 또는 baseline 일치가 확인된 기존 파일(A'·Lobby 2개)이다. N4 moving 파일(Photon/**·Link/**)은 allowlist에 없다. 공유 핫스팟(C·D·H·I·Scene)은 Integration Owner 1명만 수정한다(parallel-work §공유 핫스팟). Unity 검증 예산 1: Editor 의존 작업은 이 N6 하나뿐이므로 parent 물리 경로의 **Unity 프로세스 1개**(상주 또는 batch)만 사용한다. 다른 checkout 결과는 증거로 쓰지 않는다.

| 단계 | 내용 | Unity | 막힘 시 |
|---|---|---|---|
| S0 | parent `git status`·전체 SHA baseline 저장, §1.2 moving SHA 재대조, N4 owner 수용 상태 확인 | 없음 | moving 변화 → N4 최신 보고로 §3 재확인 |
| S1 | A·A'·A''·B 파일 반영(SHA 대조) | 없음 | SHA 불일치 → 중단·보고 |
| S2 | D Tests asmdef += `Semari.Presentation`, C Root 등록 교체 + Level scope 신규 | 없음 | — |
| S3 | **S1+S2를 한 묶음으로** import·컴파일(V-N1). 이유: N5c `LobbyViewModel` 생성자가 `ILevelFlowPort`를 요구하므로 Root가 Fusion 등록 상태면 컴파일은 되나 로비 scope 해석이 런타임 실패 → 같은 변경분으로 검증 | 1 | `error CS` → 원인 파일 owner(N4/N5b/N5c 원 구현자)에 지적, Planner 수정 0 |
| S4 | `AgentScripts/BuildSemariLevel01Scene.cs` 작성 → `unity command run_script --project-path <parent>`로 G 생성 → H 끝 추가 | 같은 1 | dirty scene 열림 → 빌더가 중단(로비 빌더와 같은 보존 규칙) |
| S5 | E: macOS dylib 반영·import·importer 플랫폼 지정, 같은 Editor에서 loader 해석 로그 확인. Windows DLL `not_run` | 같은 1 | dylib 부재·SHA 불일치 → `not_run`, 코드 통합 계속 |
| S6 | 허용된 회귀 1회(§7.2), 최종 안정 SHA manifest | 같은 1 | 같은 입력 재실행 금지 |

---

## 3. 조립 계약 — Root·Level 스코프

### 3.1 Root (Singleton) — 실제 선언 기준

| 실제 선언 | 조립 시 주의 |
|---|---|
| `P2PLinkHub(IRtcDriver driver, Func<double> clock, RtcPeerConfig config = default)` (Actor 미정 Root 채널) — `P2PLinkHub.cs:98` | 8인자 생성자도 있으므로 VContainer 자동 생성자 선택에 맡기지 말고 **팩토리 등록**. `Barrier`는 Hub가 소유(`ResetSession`이 새 `LevelLoadBarrier` 할당) → `LevelLoadBarrier`를 DI에 따로 등록하지 않음(同一 Barrier) |
| `P2PLinkHub.Dispose()`가 `m_driver.Dispose()` 호출, `m_isDisposed` 가드로 멱등 — `:601-605` | 드라이버를 컨테이너에 별도 IDisposable로 등록하면 이중 Dispose 경로가 생김 → **Hub 팩토리 안에서 `#if`로 생성**해 Hub가 단독 소유 |
| `PhotonP2PSessionAdapter(P2PLinkHub hub, Func<PhotonRoomConfig> configSource = null, Func<double> clock = null, Func<string, CancellationToken, UniTask<bool>> loadScene = null)` — `:70` | 선택 인자 3개는 기본값 사용(설정 로더·실시간 시계·로컬 씬 로드). 팩토리로 같은 Hub 주입 |
| `PhotonP2PSessionAdapter.Dispose()`(19:53 기준 `:790`)가 구독 해제 → `m_hub.ResetSession()` → `m_hub.Dispose()` | 컨테이너가 Hub도 Dispose해도 멱등. 드라이버 Dispose는 결과적으로 1회 |
| `ServiceLoop`(`:114` 시작, `:121-130`): 세션마다 `client.Service()` → `if (!m_isClosing) m_hub.Poll()` → `UniTask.Yield(PlayerLoopTiming.Update, ct)` | Photon 서비스와 Hub Poll의 **단일 소유자는 Adapter**. N6는 별도 `ITickable`·`IStartable`·`RegisterEntryPoint`·MonoBehaviour Update 등록을 **추가하지 않고**, Root·Scoped 어디서도 `Hub.Poll()`을 호출하지 않는다(중복 Poll = 이벤트 이중 처리) |
| `NativeRtcDriver(RtcEventQueue eventQueue = null)`, `BrowserRtcDriver()` | 선택: 설계 §2.4 "`#if UNITY_WEBGL && !UNITY_EDITOR` → Browser, 그 외 → Native" Composition 1곳 |
| `TurnDevCredentialSource.Load(bool confirmed = false, string explicitFile = null)` | G-RELAY 미확정 → `confirmed=false`(STUN만, fail-closed). 승인 전 `true` 전달 0 |

권장 형태(최종 코드는 Integration Owner 작성, 아래는 위 선언과의 대응표일 뿐):

```csharp
// Root: Fusion 등록 1줄을 아래로 교체. 롤백 = 이 커밋 revert(P2P 계획 §1).
builder.Register(resolver => new P2PLinkHub(CreateRtcDriver(), () => Time.realtimeSinceStartupAsDouble, TurnDevCredentialSource.Load()), Lifetime.Singleton)
    .AsSelf().As<IGameChannel>();
builder.Register(resolver => new PhotonP2PSessionAdapter(resolver.Resolve<P2PLinkHub>()), Lifetime.Singleton)
    .As<ISessionPort, ILobbyPort, ILevelFlowPort>();
// CreateRtcDriver(): #if UNITY_WEBGL && !UNITY_EDITOR → new BrowserRtcDriver() / #else → new NativeRtcDriver()
```

- 기존 UseCase 6개·`RegisterBuildCallback(SessionStateRelay)`는 그대로.
- **Root → Scoped 구체 참조 0**: Root 파일은 `Semari.Adapters.Level`·`Semari.Presentation.Level` 타입을 쓰지 않는다(AC-P1-17).
- `unknown`: VContainer가 팩토리 등록 IDisposable을 컨테이너 해제 시 Dispose하는지(버전별 동작) — S6에서 Root 해제 로그로 1회 확인. 확인 불가면 `unknown` 기록.
- `Time.realtimeSinceStartupAsDouble`은 Adapter 기본 시계와 같은 소스(`PhotonP2PSessionAdapter.cs:75`). 다른 시계 도입 0.

### 3.2 Level scope (Scoped, 신규 `SemariLevelLifetimeScope`)

| 등록 | 실제 의존 |
|---|---|
| `Register<LevelStateBridge>(Lifetime.Scoped).AsSelf().As<ILevelStatePort>()` | ctor `(IGameChannel, ILobbyPort, ILevelFlowPort)` = Root. `AsSelf` 필수: `LevelNetSync.Construct`가 구체 `LevelStateBridge`를 받음 |
| `Register<LevelSessionUseCase>(Lifetime.Scoped)` | ctor `(SessionCoordinator, ILevelStatePort, LeaveSessionUseCase)` |
| `Register<LevelHudViewModel>(Lifetime.Scoped)` | ctor `(ILevelStatePort, ILobbyPort, LevelSessionUseCase, SessionCoordinator, ILevelFlowPort)` |
| `RegisterComponentInHierarchy<LevelHudView>()` | `[Inject] Construct(LevelHudViewModel)` |
| `RegisterComponentInHierarchy<LevelNetSync>()` | `[Inject] Construct(IGameChannel, ILobbyPort, ILevelFlowPort, LevelStateBridge)` |
| `RegisterComponentInHierarchy<SemariInputCollector>()` | `[Inject] Construct(IGameChannel, ILobbyPort, ILevelFlowPort)` (N5b 보고 §Inspector 4) |

View 등록은 `RegisterComponentInHierarchy`만 사용(SerializeField 직접 등록 금지 규칙). 씬 GameObject는 `SemariLevelLifetimeScope` 컴포넌트만 붙이고 parent는 VContainerSettings Root(로비 빌더와 같은 방식).

### 3.3 흐름

```mermaid
flowchart TB
  subgraph Root["Root Singleton (DDOL)"]
    DRV["IRtcDriver<br/>#if WEBGL&&!EDITOR Browser / else Native<br/>(Hub 팩토리 안에서 생성, Hub 단독 소유)"]
    HUB["P2PLinkHub<br/>As IGameChannel + AsSelf<br/>Barrier 단일 소유"]
    PH["PhotonP2PSessionAdapter<br/>As ISessionPort, ILobbyPort, ILevelFlowPort"]
    UC["SessionCoordinator · Create/Join/Leave · LobbyUseCase · SessionStateRelay"]
    DRV --> HUB --> PH
  end
  subgraph Lobby["Semari_Lobby Scoped"]
    LVM["LobbyViewModel(+ILevelFlowPort)"] --> LV["LobbyView"]
  end
  subgraph Level["Semari_Level01 Scoped"]
    BR["LevelStateBridge<br/>As ILevelStatePort + AsSelf"]
    LS["LevelSessionUseCase"]
    HVM["LevelHudViewModel"] --> HV["LevelHudView (hierarchy)"]
    NS["LevelNetSync (hierarchy)"]
    IN["SemariInputCollector (hierarchy)"]
    AN["동물 3마리<br/>Object.Instantiate, DI 없음"]
    BR --> LS --> HVM
    NS -->|"3슬롯 고정 → Instantiate → 등록 완료 후 SceneReady"| AN
  end
  HUB -.IGameChannel.-> BR & NS & IN
  PH -.ILobbyPort·ILevelFlowPort.-> LVM & BR & HVM & NS & IN
  UC -.-> LVM & LS & HVM
  PH ==>|"LevelBegin: 원격 Broadcast + Send(LocalActor) loopback 1회"| HUB
  HUB ==>|"MessageReceived(LevelBegin)"| NS
```

체크(정적 리뷰 + S6 로그):

1. 스폰 동물은 `Object.Instantiate`만 사용, `IObjectResolver.Instantiate`·전역 조회 0 (D-24, `LevelNetSync.cs` BeginLoad).
2. 슬롯 3개 고정: `LoadFrozenRoster`가 `Starting`/`InLevel` 스냅숏을 내부 `InLevel` 복사본으로 고정하고 `OccupiedSlotMask == FullSlotMask`일 때만 진행.
3. `SceneReady`는 씬 엔티티 + 동물 3 등록 완료 후 `SendSceneStatus(true)` 1회(`m_isRegistered=true` 이후). Adapter는 로컬 로드 완료만 관측하고 레벨 `SceneReady`는 Scoped 송신만 인정(`PhotonP2PSessionAdapter.cs:289` 주석, 19:53 기준).
4. `LevelBegin`: 호스트 Adapter가 `TryCommitLevelBegin` 성공 시 패킷 작성(19:53 기준 `:320-323`) → 원격 + LocalActor loopback 1회. Hub는 `m_lastInputResetGen`으로 같은 gen 입력 reset 1회(`P2PLinkHub.cs:424`). **Root가 loopback으로 다시 커밋하지 않음**(이중 커밋 0)을 S6 로그로 확인.
5. Request 25/26(`RequestRestart`/`RequestReturnToRoom`)은 `LevelStateBridge`가 수신해 호스트에서 `ILevelFlowPort` 명령 호출. Root의 Photon Adapter는 동일 요청을 중복 소비하지 않음(N4 경계). 중복 작업 최종 거절은 Root 씬 플래그(`m_isSceneTransition`).
6. 루프 단일 소유: `PhotonP2PSessionAdapter.ServiceLoop`만 `client.Service()`+`m_hub.Poll()` 수행. Composition에 Tick·EntryPoint 등록 0, 다른 `Poll()` 호출 0(정적 grep).

---

## 4. 프리팹·데이터·씬 조립 체크리스트 (실제 API)

### 4.1 `AnimalProfile` 3개 — `Data/Animals/{Dog,Cat,Hamster}Profile.asset`

`ScriptableObject.CreateInstance<AnimalProfile>()` → `Configure(Animal animal, float speed, float jumpImpulse, float mass, float radius, float height, Vector3 mountOffset)` → `AssetDatabase.CreateAsset`. `IsValid`는 유효 동물·양의 유한값·`height >= radius*2`·유한 offset을 요구.

| 프로필 | `animal` | `speed` | `jumpImpulse` | `mass` | `radius` | `height` | `mountOffset` |
|---|---|---|---|---|---|---|---|
| Dog | `Animal.Dog` | 3.5 | 9.0 | 3.0 | 0.35 | 0.80 | (0, 0.80, 0) 미사용 |
| Cat | `Animal.Cat` | 3.5 | 8.4 | 1.5 | 0.22 | 0.60 | (0, 0.55, −0.05) |
| Hamster | `Animal.Hamster` | 3.0 | 1.2 | 0.5 | 0.12 | 0.30 | (0, 0.30, 0) 미사용 |

- 질량은 D-07 비 3 : 1.5 : 0.5 그대로. 속도는 D-21 "고양이 보통 속도 + 높은 점프"를 Dog와 같은 값으로 표현한 **제안값**. 점프·캡슐·offset은 §5 검산용 **제안값**이며 원문 수치·실측 확정이 아니다.

### 4.2 동물 프리팹 3개 — `Prefabs/Animals/Semari_{Dog,Cat,Hamster}.prefab`

| 항목 | 값·API |
|---|---|
| Root | 위치 원점, **scale = 1**(N5b 요구). 발 원점: `AnimalMotor.Initialize`가 `capsule.center = up * height/2`, `direction=1`, `radius/height`를 프로필로 덮어씀 → `Body.position`이 발바닥 |
| `Rigidbody` | 1개. `mass`는 `Initialize`가 덮어씀, `constraints=FreezeRotation`도 Initialize가 설정. `linearDamping=0`(점프 검산 전제), `useGravity=true` |
| `CapsuleCollider` | Root에 1개. 모든 동적 collider는 이 Rigidbody에 속해야 함 |
| 시각 메시 | 자식 Capsule primitive의 **Collider 제거**(primitive가 자동 추가). scale `(2r, h/2, 2r)`, localPosition `(0, h/2, 0)` |
| `NetEntity.Configure(ushort id, Rigidbody body)` | 프리팹 id는 0 허용 — 런타임 `RegisterEntity`가 `Initialize(100+slot)`로 덮음 |
| `AnimalMotor.Configure(AnimalProfile profile, NetEntity entity, CapsuleCollider capsule, GameObject pouchVisual = null)` | Hamster만 `pouchVisual` = 자식 구체(collider 없음, 비활성). `SetPouchVisible`이 Hamster일 때만 켬 |
| `RiderMount.Configure(AnimalMotor carrier)` | **Cat 프리팹만**, carrier = 자기 `AnimalMotor`. 누락 시 `LevelNetSync`가 "고양이 탑승 지점이 누락" 실패 |
| `NetworkObject`·Fusion 컴포넌트 | 0 |
| 색(Mint/Coral/Yellow) | 새 Material 자산은 allowlist 밖 → 기본 material 사용, 색 구분은 `unknown`(필요 시 범위 요청) |

### 4.3 씬 `Semari_Level01.unity` 필수 참조

`LevelNetSync.Configure(AnimalMotor[] animalPrefabs, Transform[] spawnPoints, NetEntity[] sceneEntities, KeyItem key, KeyDoor door, ExitZone exit, RespawnVolume respawn, LocalFollowCamera camera, SemariInputCollector input)` — `ValidateSceneReferences` 조건: 프리팹 3개(동물 중복 0), 스폰 3개 non-null, `sceneEntities.Length <= 21`, key·door·exit·respawn `IsConfigured`, camera·input non-null. **스폰 인덱스 = 슬롯 인덱스**(동물별 아님) → 3개 스폰 모두 Dog 반경 기준으로 비워 둔다.

| 오브젝트 | API·설정 |
|---|---|
| 대형 상자 | `Rigidbody` + `BoxCollider` + `NetEntity.Configure(1, body)` + `PushableBox.Configure(BoxSize.Large, entity)`. `sceneEntities = [상자 NetEntity]`. id 1(동물 100~102와 충돌 0) |
| 열쇠 | `KeyItem.Configure(GameObject worldVisual, Transform interactionPoint)`. worldVisual collider 없음(햄스터 진로 막지 않게). NetEntity 불필요(상태는 `LevelStateRecord`) |
| 문 | `KeyDoor.Configure(Collider[] blockers, GameObject closedVisual, Transform interactionPoint)`. blocker = 문 개구부 BoxCollider(비트리거) |
| 출구 | `ExitZone.Configure(BoxCollider volume)` — **`isTrigger=true` 필수**: `Collect`는 `OverlapBoxNonAlloc(..., QueryTriggerInteraction.Ignore)`로 동물 collider를 찾으므로 볼륨이 비트리거면 동물을 막는다 |
| 낙하 | `RespawnVolume.Configure(BoxCollider volume)` — `isTrigger=true`, `Process`는 `Body.position` 포함 여부로 판정 |
| 카메라 | `Main Camera`(tag MainCamera) + `Camera` + `LocalFollowCamera`(기본 offset (0,3,−5)). `Bind(target, input)`은 LevelNetSync가 로컬 동물에 호출 |
| 입력 | 빈 GameObject + `SemariInputCollector`(hierarchy 등록) |
| UI 입력 | `EventSystem` + `InputSystemUIInputModule`(로비 빌더와 동일) |
| 조명 | Directional Light 1 |
| Scope | `SemariLevelLifetimeScope` GameObject |

### 4.4 HUD

`LevelHudView.Initialize(TMP_Text objectiveText, myAnimalText, keyStatusText, doorStatusText, exitCountText, retryCountText, statusText, connectionOverlayText, abortedReasonText, GameObject clearedPanel, GameObject abortedPanel, Button restartButton, Button returnToRoomButton, Button leaveButton)` — TMP 9, 패널 2, 버튼 3. 누락 시 `[LevelHudView]` 오류 후 바인딩 거절.

- Canvas(ScreenSpaceOverlay) + CanvasScaler + GraphicRaycaster.
- View는 패널을 `SetActive`, 버튼을 `interactable`로 제어 → **버튼 3개는 패널 밖 HUD 루트에 배치**(D-04: Playing 중에도 다시하기 가능).
- Inspector persistent listener 추가 0(View가 Bind/Unbind에서 `func_OnRestartClicked`·`func_OnReturnToRoomClicked`·`func_OnLeaveClicked` 등록·해제).

### 4.5 폰트·글리프 (정적 파일 관측, 렌더 미검증)

- parent `TMP Settings.asset`: 기본 폰트 `Assets/_Game/Art_2D/Fonts/BMJUA_ttf SDF.asset`(`m_AtlasPopulationMode: 0` 정적, `m_SourceFontFile: 0`), fallback 0, 기본 sprite `EmojiOne.asset`(16개, U+1F600대 표정·U+263A/2639뿐), `m_enableEmojiSupport: 1`.
- N5c 문자열 전수 대조 결과 한글·`→`는 BMJUA 문자표에 있음. **`📦 U+1F4E6`, `🐈 U+1F408`, `🐹 U+1F439`, `🔑 U+1F511`, `🚪 U+1F6AA`는 BMJUA·EmojiOne 모두 없음** → 목표 힌트(`LevelHudViewModel.cs:129`)가 누락 글리프로 보일 가능성이 높다(S4 후 Game 뷰·`TMP_FontAsset.HasCharacters` 읽기로 확인).
- 보존 방법: 폰트·아틀라스·sprite 원본 수정 0, 새 폰트 0. 확인되면 같은 힌트의 한글 표현 `상자 → 고양이 → 햄스터 → 열쇠 → 출구`(전 글리프 BMJUA 존재 확인)로 바꾸는 것을 **N5c 원 구현자에게 중요 지적으로 전달**(하네스: 중요 지적은 같은 구현자 수정). N6 Owner·Planner가 VM 문자열을 직접 바꾸지 않는다.
- 로비 슬롯 2줄: 기존 로비 빌더의 슬롯 텍스트는 `fontSize 22`, `sizeDelta 600×50`, x −400/0/400. N5c가 한 줄을 추가하므로 높이 초과 가능(`unknown`). `Semari_Lobby.unity`는 allowlist 밖 → 겹침이 보이면 수정하지 말고 범위 요청으로 기록.

---

## 5. 그레이박스 첫 퍼즐 — 검산과 추천 조립값 (제안값, N6/N7 실물리 검증 전제)

### 5.1 점프 높이 공식 (실제 코드 대응)

`AnimalMotor.Apply`: 접지 시 `Body.AddForce(up * JumpImpulse, ForceMode.Impulse)` → `Δv = J/m`, `Initialize`가 `Body.mass = profile.Mass` 설정. 이상 높이 `h = v²/(2g) = J²/(2·m²·g)`. parent `DynamicsManager` `m_Gravity.y = -9.81`, `TimeManager` Fixed Timestep `0.02`(ProjectSettings 무변경). 반암시 오일러 이산 적분으로 실제 정점은 약 `v·dt/2`만큼 낮다(아래 "이산" 열은 dt 0.02 단순 적분 계산값, Unity 실측 아님).

| 동물 | J | m | v = J/m (m/s) | 이상 h (m) | 이산 h (m) |
|---|---|---|---|---|---|
| Dog | 9.0 | 3.0 | 3.00 | 0.459 | 0.429 |
| Cat | 8.4 | 1.5 | 5.60 | 1.598 | 1.543 |
| Hamster | 1.2 | 0.5 | 2.40 | 0.294 | 0.270 |

탑승 중 햄스터는 kinematic·collider 비활성(`SetRiding`)이고 위치만 `Follow`로 추종 → 고양이 질량·점프 불변.

### 5.2 지오메트리 부등식 (h_ledge = 2.65, boxHeight = 1.30, Dog 높이 0.80)

| 조건 | 식 | 이상 | 이산 | 여유(이산) |
|---|---|---|---|---|
| 고양이 바닥 점프 < 턱 | h_cat < h_ledge | 1.598 < 2.65 | 1.543 < 2.65 | 1.11 |
| 고양이 상자 오르기 | h_cat ≥ boxHeight | 1.598 ≥ 1.30 | 1.543 ≥ 1.30 | 0.24 |
| 고양이(상자 위) 턱 도달 | h_ledge ≤ boxHeight + h_cat | 2.65 ≤ 2.898 | 2.65 ≤ 2.843 | 0.19 |
| 강아지 + 상자 < 턱 | boxHeight + h_dog < h_ledge | 1.759 < 2.65 | 1.729 < 2.65 | 0.92 (강아지는 상자에도 못 오름: 0.43 < 1.30) |
| 햄스터 + 상자 < 턱 | boxHeight + h_ham < h_ledge | 1.594 < 2.65 | 1.570 < 2.65 | 1.08 |
| 우회 차단: 고양이가 강아지 등 위 | dogHeight + h_cat < h_ledge | 2.398 < 2.65 | 2.343 < 2.65 | 0.31 |
| 우회 차단: 통로 블록 위로 | h_ledge + 2.0 > h_ledge + h_cat | 4.65 > 4.248 | 4.65 > 4.193 | 0.46 |

- 튜닝 손잡이: 가장 얇은 여유는 "상자 위 → 턱" 0.19 m와 "바닥 → 상자" 0.24 m. 실물리에서 실패하면 **Cat `jumpImpulse`만** 조정하고 위 7행을 다시 계산한다. 캡슐 하단 반구·가장자리 접촉으로 실제 필요 높이가 더 클 수 있음(`unknown`, N7 물리 확인).

### 5.3 좌표·치수 (m, 바닥 상단 y = 0, +z = 진행 방향, 박스는 center/size)

| 요소 | center | size | 메모 |
|---|---|---|---|
| 시작 바닥 | (0, −0.25, 5) | 12 × 0.5 × 18 | x −6..6, z −4..14 |
| 바닥 둘레 턱 | 바닥 가장자리 | 높이 0.5 | 상자 낙하 방지(상자는 RespawnVolume 대상 아님 → 막힘 = 다시하기 D-05). 동물은 넘어도 리스폰 |
| 스폰 S0/S1/S2 | (−1.5, 0.05, −2) / (0, 0.05, −2) / (1.5, 0.05, −2) | — | 회전 identity(+z). 간격 1.5 ≥ Dog 지름 0.7 + 여유 |
| 대형 상자 초기 | (−3.0, 0.65, 2.0) | 1.4 × 1.30 × 1.4 | id 1, 비트리거 BoxCollider |
| 상자 목표 표시 | (0, 0.005, 7.25) | 1.6 × 0.01 × 1.6 | 표시 전용, collider 제거. 상자 앞면이 z 7.95(턱 면 z 8과 0.05 간격) |
| 높은 입구 턱(플랫폼) | (0, 1.325, 11.0) | 6 × 2.65 × 6 | 상단 2.65, z 8..14. z 8..10.2 = 하차·대기 빈 공간(2.2 m) |
| 통로 블록 좌벽 | (−1.625, 3.65, 12.1) | 2.75 × 2.0 × 3.8 | x −3..−0.25, z 10.2..14, 높이 2.0 |
| 통로 블록 우벽 | (1.625, 3.65, 12.1) | 2.75 × 2.0 × 3.8 | x 0.25..3 |
| 통로 지붕 | (0, 3.86, 12.1) | 0.5 × 1.58 × 3.8 | y 3.07..4.65 |
| 통로 끝벽 | (0, 2.86, 13.6) | 0.5 × 0.42 × 0.8 | z 13.2..14 |
| 좁은 통로(빈 공간) | 입구 z 10.2, 끝 z 13.2 | 폭 0.50 × 높이 0.42 × 길이 3.0 | D-09 형상 차단: Cat 높이 0.60 > 0.42(0.18), Hamster 0.30 < 0.42(0.12)·지름 0.24 < 0.50 |
| 열쇠 `interactionPoint` | (0, 2.80, 12.7) | — | 입구 면에서 깊이 2.5. 바깥 고양이 발(최대 z 9.98) 최단 거리 √(2.72²+0.15²) ≈ 2.72 > 1.5(`InteractionResolver.RangeSquared = 2.25`). 정면 직선 통로라 입구에서 보이는 위치(G-12, 시각 확인 N7) |
| 문 개구부 blocker | (6.15, 1.2, 1.0) | 0.3 × 2.4 × 2.0 | 시작 바닥 쪽 x=6 벽의 z 0..2 개구부 |
| 문 `interactionPoint` | (5.4, 0.4, 1.0) | — | 시작 바닥 쪽 1.5 m 이내 |
| 문 벽 조각 | (6.15, 2.0, −0.5) / (6.15, 2.0, 2.5) / 상인방 (6.15, 3.2, 1.0) | 0.3×4×1 / 0.3×4×1 / 0.3×1.6×2 | 높이 4.0 |
| 출구 방 | 바닥 (8, −0.25, 1) 4×0.5×4, 측벽 z=−1·z=3, 뒷벽 x=10, 지붕 y 4..4.3 | 벽 높이 4.0 + 지붕 | 완전 폐쇄 → 문 외 진입 0(상자 위 고양이 2.90 < 4.0) |
| 출구 볼륨(트리거) | (8.15, 1.1, 1.0) | 3.4 × 2.2 × 3.6 | x 6.45..9.85(문 벽 뒤), y 0..2.2. 탑승 햄스터 `Body.position` = 고양이 발 + 0.55 → 포함(ExitZone은 탑승자를 위치 포함으로 별도 판정) |
| 낙하 볼륨(트리거) | (2, −6, 5) | 40 × 4 × 40 | y −8..−4, 바닥과 겹침 0 |

하차 조건 대응(`RiderMount.TryDismount`): 후보는 고양이 기준 좌·우·앞·뒤 `catR + hamR + 0.2 = 0.54 m`, 후보 위 1.5 m에서 3 m 아래로 레이캐스트 → 턱 가장자리 밖 후보는 바닥(2.65 아래)에 닿지 않아 자동 제외, 통로 블록 쪽 후보는 블록 상단이 시작점(발 + 1.5 = 4.15)보다 높아(4.65) 시작점이 collider 내부 → 레이가 블록 아래 턱 상단을 맞히고 착지 캡슐이 벽과 겹쳐 거절(통로 정면 후보만은 햄스터가 통로 안에 착지할 수 있으며 이는 허용 경로). 따라서 **고양이가 턱 위 빈 공간(z 8.6..9.6)에 서야 하차 성공**(N7 확인 항목).

퍼즐 경로(AC-P1-09 "셋 중 누구 하나 없이 클리어 불가" 설계 검토): 상자 이동 = Dog만(`CanPush` Large), 턱 도달 = Cat만(상자 위), 통로·열쇠 = Hamster만(형상·거리), 문 = 열쇠 보유자, 출구 = 3명. 우회 2종(강아지 등 발판·통로 블록 위)은 §5.2 부등식으로 차단.

---

## 6. 구현 완료 후 안내 대상 (N6 Owner가 보고에 채울 항목)

- Inspector 연결 `func_` 메서드: 없음(LevelHudView가 코드에서 등록). 로비는 기존 그대로.
- 새 직렬화 필드 할당: §4.2~4.4 전부 빌더가 `Configure`/`Initialize`로 할당 — 할당 후 non-null 개수 로그.
- 이벤트 구독·해제: `LevelNetSync` Bind↔`OnDestroy`, `LevelStateBridge`·`LevelHudViewModel` ctor↔`Dispose`(Scope 해제), View `Bind/Unbind`.

---

## 7. 검증 인계 (전부 현재 `not_run`)

### 7.1 실행 환경·모듈 판정

- 실행 루트: parent `normal_checkout`, `6000.3.26f1`, 설치 위치 `/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app`. child `.19`는 미설치이므로 child에서 Unity 검증하지 않는다.
- **모듈 관측 주의**: `unity editors --installed` 메타데이터는 `Android, Android SDK & NDK Tools, iOS, OpenJDK, Web, Windows`를 표시하고, `Unity.app/Contents/PlaybackEngines`에는 `MacStandaloneSupport`만 있으나, 같은 버전 상위 `…/6000.3.26f1/PlaybackEngines/`에 `AndroidPlayer`·`iOSSupport`·`WebGLSupport`·`WindowsStandaloneSupport`가 실제 존재한다(N3 보고의 "MacStandaloneSupport뿐" 관측과 경로가 다름). **설치·등록 성공으로 단정하지 않는다.** S3에서 Editor 안 읽기 전용 `BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL)`·`(Standalone, StandaloneWindows64)` 결과로만 판정하고, `false`면 WebGL 스크립트 컴파일·`.jslib` importer 확인은 `not_run: module_unavailable`. 새 설치·경로 수정·심볼릭 링크는 실확인과 별도 권한 없이 실행 0.

### 7.2 컴파일·회귀 (Integration Owner 디스패치의 허용 범위에서만)

| 단계 | 내용 | 증거 |
|---|---|---|
| V-N1 | S3 import(.meta 자연 생성) 후 컴파일. identity 게이트(unity status → `editor_status` exact match) 통과 시 상주, 아니면 `-batchmode -nographics -quit -projectPath <parent>` batch. WebGL은 7.1 `true`일 때만 `-buildTarget WebGL` 스크립트 컴파일 1회 | 명령·exit·로그, `error CS` 0, Semari `warning CS` 0 |
| V2 빌더 | `unity command run_script --project-path <parent>`로 `BuildSemariLevel01Scene` 1회 → `ok`·참조 non-null 수 | 로그 |
| V-N2 선택 회귀 | `Semari.Tests.EditMode.P2P`(Wire·Native·Browser·Queue·Hub·Photon·InputSequencer·N5b 4종) + `Semari.Tests.EditMode`의 Core(AnimalCatalog·LevelRules·LevelRoster·LevelSessionUseCase·LobbyRoster·SessionCoordinator·SessionStateRelay)·N5c(LevelHudViewModel·LobbyViewModel). 선정 이유: S1~S2 변경 영향 어셈블리. 배치 1회 | NUnit XML |
| 고정 | 입력 manifest pre/post SHA·`change_id`. 같은 revision·입력의 통과 검증 재실행 0 | manifest |

### 7.3 AC별 다음 증거 (코드 재연결 후)

| AC | 가능한 증거 경로 | 현재 |
|---|---|---|
| AC-P1-01·02, AC-N-13 | 3인 실접속 또는 다중 피어 PlayMode(인게임 D-26: P2 결정) | `not_run` |
| AC-P1-03·04·06·14 | 허용 시 PlayMode 단일 호스트 물리(상자 밀기 권한·§5.2 점프 부등식·통로 형상·낙하 리스폰) | `not_run` |
| AC-P1-05·07·08 | 같은 PlayMode: 탑승→상자→턱→하차→통로 열쇠(볼주머니)→문→출구 3명 | `not_run` |
| AC-P1-09 | §5.3 경로 검토(정적) + 플레이테스트 | 정적 검토만 이 문서 |
| AC-P1-10~13·15, AC-N-12·19 | Root 씬 플래그·Barrier 회귀(V-N2) + 실접속 | 회귀 `not_run` |
| AC-P1-16·17·18·19·20, AC-N-03·15·18 | 정적 리뷰(Root→Scoped 참조 0, Fusion 등록 0, 구독 쌍, 허용 외 diff 0) + revert 컴파일 1회(AC-N-18) | `not_run` |
| AC-N-01·02·04~11·14·16·17·20 | 실 SDK 바이너리, Windows·macOS·WebGL 빌드, 혼합 3인, 브라우저 호스트, relay, Photon AppId | `not_run`(AppId 미제공·무료 TURN 자격 미확정·SDK 미수령·Player Build 현재 명시 허용 0). **라이브 항목만 not_run이며 코드 N6 진행의 중단 사유가 아니다** |

---

## 8. 미확정·unknown

| 항목 | 상태 |
|---|---|
| N4 최종 수용·선언 동결 | moving(§1.2). 변화 시 §3 재대조 |
| Native SDK | macOS universal dylib 준비·수용(빌드 + arm64 .NET/C API smoke 범위). Unity loader·importer·Intel·IL2CPP·서명 `not_run`, Windows DLL 부재 `not_run`. `/private/tmp` 보존 위치 미확정 |
| VContainer 팩토리 등록 IDisposable 자동 해제 | `unknown`(Hub·Adapter Dispose는 멱등 가드 확인됨) |
| §4.1 점프·캡슐·offset·§5.3 좌표 | 계획자 제안값. 원문 수치·실측 아님 |
| 캡슐 가장자리 접촉으로 필요한 추가 높이 | `unknown` |
| 이모지 5종 렌더 | 정적 문자표상 누락. 실제 렌더 `not_run` |
| 로비 슬롯 2줄 레이아웃 | `unknown`, 로비 씬 수정은 범위 밖 |
| 동물 색 구분 | 새 Material 범위 밖 → `unknown` |
| WebGL·Windows 모듈 실제 지원 | `IsBuildTargetSupported` 읽기 전 `unknown` |
| Test asmdef 추가 참조(`Semari.Presentation` 외) 필요 여부 | 컴파일 전 `unknown`, 필요 시 범위 보고 |

## 9. 자기 리뷰

- placeholder 0(`TBD`·`TODO` 없음). API·타입: §3·§4의 모든 시그니처는 n5a·n3b·parent 실제 파일에서 읽은 선언(행 번호 표기분 포함)과 일치시켰다. 없는 API를 새로 만들지 않았다(권장 등록 코드는 기존 생성자·`Load` 호출만 사용).
- 원문 목표 단계(G-13→G-14→G-15→G-07)·D-07 비율·허용 파일(E-N1~E-N5·N6 행)·실행 환경(WebGL·Windows·macOS)·패턴(Hexagonal + MVVM, VContainer `RegisterComponentInHierarchy`, UniTask) 변경 0.
- 이 문서 외 child·parent 쓰기 0, 하네스·conf·Git 상태 변경 0. 컴파일 `N/A`(문서), 테스트·Unity·Build `not_run`.
