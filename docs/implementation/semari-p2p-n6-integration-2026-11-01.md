# Semari N6 통합 및 허용 N7 검증 — 2026-11-01

Task `task_0f8865bde303`, Dispatch `ctx_e43746aeaed4`, Codex 기본모델·강도 parent 단일 Integration Owner, 메인 독립 정적 검수. 원문 목표는 수용 N3/N4와 N5b/N5c·Opus 인계를 실제 Root DI·Level01·동물 프리팹·HUD·Native SDK에 연결하고 허용된 N7 검증을 수행하는 것이다. 53요구·WebGL/Windows/macOS 혼합3인·브라우저 host·Photon 무료 매칭/시그널 전용·WebRTC 실게임·조건 확인된 무료 TURN 요구를 보존했다. 전체 N7·실플랫폼 수용을 뜻하지 않는다.

## 실제 변경과 구조

| 원문 요구 | 파일 묶음·실제 동작 |
|---|---|
| N5b source 및 R1 | Adapters/Level 15·Adapters/Input 1·P2P 테스트4를 승인 child 보고서 전체 SHA와 대조해 byte 복사. InputSequencer/테스트2는 지정 patch 후 지정 최종 SHA 일치. 정지 중 seq/counter 보존·pending만 폐기, reset은 PeerReady/LevelBegin |
| N5c source·표시 | Presentation Level2/Lobby2·테스트3를 승인 SHA 대조 복사. child 계약/asmdef/meta/Core는 복사하지 않음. 없는 emoji5개를 허용 한글 힌트로만 대체하고 회귀 기대값 수정. 로비 씬 자산은 읽기 전용 |
| Root·Scoped | SemariRootLifetimeScope는 Hub 팩토리에서 Browser/Native 드라이버1개를 만들고 동일 Hub를 AsSelf/IGameChannel, 동일 PhotonP2PSessionAdapter를 ISessionPort/ILobbyPort/ILevelFlowPort로 등록. Turn.Load(false), STUN only. Fusion 등록0, 별도 Barrier/Tick/Poll 등록0. Level scope는 Bridge/UseCase/VM 및 hierarchy View/NetSync/Input의6등록 |
| SDK·importer | 승인 macOS universal dylib 그대로 설치(SHA 3c1f5e21e4f50a178e1db7ecb6f92aa7c53afb571c9ae3d65941d063ede67f49), notices 전문 보존. Unity PluginImporter API로 Editor OS=OSX CPU=AnyCPU 및 StandaloneOSX만 활성, Windows/Any 비활성. 수동 meta/GUID/Importer YAML0 |
| 실제 자산 | BuildSemariLevel01Scene.cs의 정식 script run으로 프로필3·프리팹3·Level01 생성. 질량3:1.5:.5/점프9:8.4:1.2, scale1, Rigidbody·Capsule·NetEntity·Cat RiderMount·Ham pouch, scene entity id1/동물100+slot, exit/respawn trigger. HUD9텍스트·2패널·3버튼 runtime listener. BuildSettings 기존5개 순서/값 보존 끝append1 |
| 공유 계약·문서 | Tests asmdef +=Semari.Presentation만, Adapters의 기존 PhotonRealtime/InputSystem/Fusion.Unity 보존. 공유Core N4 API·link.xml 수정불필요. README/재개/검증/현재상태 및 P2P계획 상단 링크만 최신화; 과거기록·AC53 추적표 삭제0 |

```mermaid
flowchart TB
  D[Browser 또는 Native RTC 1개] --> H[Root Singleton P2PLinkHub / IGameChannel]
  H --> A[PhotonP2PSessionAdapter / 3 Ports]
  A --> U[Root SessionCoordinator / UseCases / Relay]
  H --> B[Scoped LevelStateBridge]
  A --> B
  B --> L[LevelSessionUseCase / HUD VM / HUD View]
  H --> N[LevelNetSync / InputCollector]
  A --> N
  N --> P[동일3슬롯 Instantiate / 등록 후 SceneReady]
```

FrozenRoster는 Starting/InLevel 최종3슬롯을 고정한다. 동물3·scene entity 등록 완료 이후만 SceneReady, Begin 전 kinematic/입력 정지, host LevelBegin Broadcast+LocalActor loopback1회, Root 재커밋0, 요청25/26은 Scoped Bridge 한 곳에서만 Flow 실행한다. 실제 source와 관련 회귀를 대조했으며 라이브 3인 장벽·씬 전환 성공으로 주장하지 않는다. Root→Scoped 구체 참조0, Core 순수C#/Hexagonal Clean+MVVM·UniTask·VContainer 유지.

## 실행 환경과 실제 증거

물리 root `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, normal_checkout dev HEAD `5b1dc698a4454651601c272ae255b4d8f47d9549`, Unity6000.3.26f1. 시작에는 다른 Editor3개만 있어 background였고 정식 open-unity-editor.sh로 parent만 기동했다. exact projectPath/version ready·compiling=false·port7802, autotick 활성. Pipeline0.9.1-exp.1 updateAvailable=false. 설치 명령은 `editor status`, `editor set_auto_tick`, `script run`, `script recompile`, `test run`으로 rename되어 실제 목록을 사용했다. 다른 Editor 무조작·동시4상한·timeout180 준수. `confirmation_status=pending` 유지.

원본 증거 root는 **`/tmp/semari-n6-task_0f8865bde303`**다. CLI envelope success와 내부 result.success/테스트 실패 수를 구분했다.

| 파일 | 실제 결과·한계 |
|---|---|
| editor-identity.json, editor-status-list.json, final-editor-identity.json, recompile.json/final-recompile.json | 동일 root·version·Pipeline identity 및 실제 완료 컴파일. 최종 Editor 로그 별도 보존 |
| inspect.json, webgl-unity-compile.json | 실제 BuildPipeline.IsBuildTargetSupported WebGL=True/Windows=True. Unity PlayerBuildInterface.CompilePlayerScripts WebGL55 assemblies 성공, activeTarget Windows64 불변. PlayerBuild가 아님 |
| native-import.json, native-unity-smoke.json | 실제 Unity loader/PInvoke NativeRtcDriver 2peer Connected2, 양채널open3/3·수신3/3, selected pair direct2, retired handles0, Dispose1. arm64 Editor 실행이며 Intel/Windows/IL2CPP 증거 아님 |
| build-scene-final.json, hud-buttons-fix.json | 정식 빌더 자산3+3+씬/HUD 생성, 메인 지적 버튼 대비 dark BG/white text·라벨240×44 가운데·raycast0·persistent0 보정. 무관 자산 SaveAssets0 |
| physics-smoke-first.json | 저장된 대상 씬만 열린 기본 PhysicsScene, 실제 제품 Apply/Raycast/Overlap 경로: jump .429/1.543/.270m, board/dismount, DogOnly largeBox 실제 이동, key/door, exitMask7. Physics simulationMode finally 복원. 네트워크 성공으로 해석하지 않음 |
| puzzle-geometry-first.json → puzzle-geometry-airmove.json | 실제 Level01 constant-forward 벽마찰로 턱 점프 실패 RED. 상자 앞쪽에서 먼저 상승 후 공중 전진 전략으로 peak2.843m·턱위하차, Cat z9.984 차단/Ham z12.994 통과·깊은 열쇠 획득 PASS. 제품/수치 변경0. 플레이어가 점프 시점 조절을 해야 하며 전체 무인 퍼즐 클리어/사용성 검증은 아님 |
| scene-di-first.json, scene-di-runtime-init.json → scene-di-offline-play.json | EditMode에서는 VContainerSettings가 Application.isPlaying일 때만 활성이라 Root 자동 주입 불가. 실제 PlayMode의 preloaded Root/Scoped 자동 초기화 후 동일Hub/3Ports·6등록·refs3/3/1+6·HUD14·trigger2·glyph·Bridge Dispose 확인. Photon 연결 없이 Core 상태만 준비한 DI 관측이며 실방/3인 스폰 검증 아님. 오프라인 Level01 직접 진입은 정책대로 로비로 전환됨 |
| lobby-layout-readonly.json | 원본 preview 읽기: font22, rect600×50, 2줄 preferred160.4×44.67, 3슬롯 모두 범위 내. 원본 저장0·실 화면 시각 증거와 구분 |
| hint-red-imported.json, related-first.xml | 한글 힌트 변경 후 기존 emoji assert RED. 실제 TestRunner 첫219개 중218PASS/1FAIL: 남은 중복🚪 assertion1개. 전체한글문구 equality 유지·해당 중복 assertion만 제거. 후속 실패1개 재검증은 별도 원본 XML로 기록 |

처음 빌더는 새 Editor 기본 clean untitled(Main Camera/Directional Light)의 additive 생성 제한으로 실패했다. 해당 새 기본 씬만 Single로 시작하며 부분 생성된 이번 프로필/프리팹은 resumeGenerated로 재사용했다(원본 사용자 자산 덮어쓰기0). CLI JSON의 바깥 success=true 안쪽 runtime success=false를 실패로 기록했다. 첫 hint 테스트는 디스크 편집 후 import 전 구 어셈블리 관측이라 최종 증거에서 제외했다. 강제 recompile 후 실제 RED를 확인했다.

## 입력 안정화·보존

baseline-manifest.json 5,507개 경로(명시 absent 포함), baseline-status.z dirty881, index bytes/semantic entries 저장. 이전825 수치는 N3 이전 이력이며 이번 baseline은881이다. child source hash는 copied-source-hashes.json에 고정, child 쓰기0. 자산·신규 C#·폴더 meta는 Unity 자연 생성만, 실제 PluginImporter API만 사용했다.

Physics.simulationMode finally 복원에도 Unity가 DynamicsManager serializedVersion13→24와 기본값을 자동 저장했다. 메인 ask가 현재 자동변경 SHA b909beeaafc0b28d0b93fe01017c5605c644583933e22b94ddd20ecf8d32f1aa·baseline=HEAD SHA b7c9a9dc08b98990109d4346f68745e15e238de400f96c583e53e1c83c743a78를 직접 대조해 이1파일 부작용 회수를 승인했다. 현재 bytes/diff scratch보관→쓰기직전 SHA검증→HEAD bytes가baseline일치 확인→동일바이트 보존 복구→diff0 확인, git restore/reset0. 모든 물리 실험 후1회만 수행했다. dynamics-preservation.json 참조.

최종 input manifest는 Assets/Packages/ProjectSettings·빌더/Node verifier 및 기존 absent를 포함하며, 문서·Library·scratch는 제외한다. 테스트 입력이 바뀐 회귀는 이전 결과와 분리하며 같은 통과218개를 반복하지 않는다. 보호 hook 거부/우회0, 하네스·Packages·무관 ProjectSettings·폰트·원본 Fusion/Photon·Root prefab·VContainerSettings·로비 씬 쓰기0, git stage/commit/push/reset/stash/clean0.

## AC별 변경·증거·미검증

아래는 승인 AC 원문 ID별 증거 범위다. 오프라인 코드/물리 PASS를 실접속 PASS로 승격하지 않았다. 원문53요구 추적표는 인게임 계획 §9를 그대로 보존하며, N6는 P1/네트워크 조립이고 P2~P6·보이스·broker·유료 서비스는 미구현 범위다.

| AC | 이번 근거 | 남은 검증 |
|---|---|---|
| AC-P1-01 | FrozenRoster/3슬롯 조립·DI | 라이브3인/씬전환·전원UI not_run |
| AC-P1-02 | 등록후Ready/Begin 전정지·관련회귀 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-03 | 기본물리 DogOnly 대형상자 이동 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-04 | 점프 높이·실제상자→턱 mounted Cat | 라이브3인/씬전환·전원UI not_run |
| AC-P1-05 | 실제 탑승 점프·턱위하차 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-06 | 실제 통로 Cat차단/Ham통과 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-07 | 실제 깊은열쇠/별도 keydoor 제품API | 라이브3인/씬전환·전원UI not_run |
| AC-P1-08 | 실제 exitMask7·HUD/규칙회귀 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-09 | Opus부등식·실제씬구조·역할물리 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-10 | Root/Bridge·retry 회귀 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-11 | 공유Core 복귀·Barrier·로비VM 회귀 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-12 | Bridge PeerLeft Aborted 코드/회귀 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-13 | 오프라인정책/VM·실제PlayMode DI | 라이브3인/씬전환·전원UI not_run |
| AC-P1-14 | Respawn 제품코드·scene참조 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-15 | MaxPlayers3·closedStart 정책회귀 | 라이브3인/씬전환·전원UI not_run |
| AC-P1-16 | Core/Presentation asmdef 보존 | asmdef 정적 확인 완료·Core noEngineReferences 유지; 추가 실행 불필요 |
| AC-P1-17 | Root→Scoped0·Object.Instantiate | Root→Scoped 구체 참조0/스폰 Object.Instantiate 정적 확인; 라이브3인 스폰 not_run |
| AC-P1-18 | 구독쌍·BridgeDispose·코드리뷰 | 구독쌍/async void0 코드리뷰·BridgeDispose 실관측; 런타임 GC 실측 not_run |
| AC-P1-19 | XML/m_/한글로그·기존코딩스타일 | 이식 source 문서/명명/한글로그와 신규 Composition/Builder 정적 확인; 전체하네스 lint not_run |
| AC-P1-20 | baseline·allowlist·staging 보존 | baseline SHA·allowlist·staged semantic 최종 대조; index bytes drift는 별도 기록 |
| AC-N-01 | 혼합플랫폼 요구 보존 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-02 | 기존golden 회귀·실Native2채널왕복 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-03 | Core/Presentation asmdef 보존 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-04 | Photon signaling101~105만·P2P데이터경로 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-05 | Hello/시그널 위조회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-06 | fake clock3attempt45초회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-07 | TURN조건미확인·STUN only | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-08 | 회복시도/시간주입회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-09 | latecallback/Dispose/attempt 회귀·실Native해제 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-10 | HostPaused 매핑·VM 회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-11 | Resync/상태코드·회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-12 | CAS/단일Flow/중복요청회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-13 | Barrier실패세대/retry/복귀회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-14 | 위AC-P1별 코드·단일호스트물리 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-15 | 구독/Dispose·코드리뷰, GC실측아님 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-16 | 외부설정경계·secret접근0·STUN only | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-17 | Compat/방속성회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-18 | Fusion원본보존·등록교체, Git조작0 | revert 컴파일 not_run(금지 Git 작업) |
| AC-N-19 | Photon손실/Detached정책회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |
| AC-N-20 | 실Native direct관측·Hub/VM상태회귀 | 실Photon/혼합3인/브라우저host/relay·실플랫폼 not_run |

## 남은 작업·위험과 사용 안내

`not_run`: 실제 Photon 계정/AppId/라이브 방·혼합3인·브라우저 host·TURN/relay·Windows 네이티브 DLL/실행·Intel 실행·IL2CPP·PlayerBuild·서명/notarization·RTT/대역폭/GC/fps 측정·전체 프로젝트 suite/외부CI·전체 무인퍼즐 플레이테스트·화면 screenshot. WebGL 스크립트 컴파일은 실제 성공했으나 WebGL Player/브라우저 실행·jslib 링크 성공은 아니다. 현재 STUN only여서 대칭NAT 등에서는 접속 불가 가능성이 남는다. Windows 모듈 true는 SDK DLL 존재를 뜻하지 않는다.

후속 N7은 사용자 환경/AppId/무료TURN 조건이 준비되면 실제 플랫폼 조합·브라우저 host·relay·세대전환/이탈/백그라운드·전원UI 및 조작 사용성/성능을 검증한다. PlayerBuild는 현재 명시 승인0이므로 실행하지 않았다. Windows SDK·Intel·IL2CPP·공개배포는 별도 실제 증거가 필요하다. 상자 앞에서 상승 후 전진하는 점프 여유·무채색 기본 material에 따른 역할 시인성은 실플레이에서 확인할 위험이다.

Inspector func_ 직접 연결은 없다: HUD 3버튼은 View의 Bind/Unbind runtime 등록/해제다. 새필드 프로필/프리팹/LevelNetSync3+3+1+필수6/HUD14는 빌더가 할당한다. LevelNetSync Bind↔OnDestroy, Bridge/VM ctor↔Dispose, Input/Camera/View 수명과 이벤트 해제를 유지했다.

하네스 핵심 준수: 자기root AGENTS/.agents/CLAUDE·지정 Core/Optimization/CLI/도구/병렬 지침 직접 재독, pending 유지, 승인 allowlist·parent 단일 구현자·메인 독립검수, 동일26f1 exactidentity·4Editor/180초예산·CLI만 사용, 부작용1파일 정식승인 보존 회수, 실제 실행/실패/not_run 구분. 보호hook 실제 강제 동작은 별도검증하지 않았다. 계획/승인범위 외 설계·서비스·설정변경0.

## 최종 동결 증거·검수 인계

- 실제 원본 `related-first.xml`: **219개 중218 PASS·1 FAIL**, skipped/inconclusive0. 실패는 승인 한글힌트와 충돌하는 중복 emoji assertion1줄이었다. `related-final.xml`: 해당 exact fullname **1/1 PASS**, failed/skipped/inconclusive0. 전체219를 합성 PASS XML로 바꾸지 않았다. 나머지218을 반복하지 않은 근거는 제품/테스트 입력 차이가 `LevelHudViewModelTests.cs`의 그 중복 assertion 제거1줄뿐이고, 빌더는 테스트 필터 인자만 추가됐기 때문이다(`broad-to-fix-input-delta.json`). 해당 재검증은 메인 ask 신규권한으로1회만 실행했다.
- 최종 UI 회귀 pre/post **5,190개 입력 동일**, change_id **`3b1176e71b757ee178c9a57a1fb0f448fdf5c566b9b80669b3f835205ca26610`** (`inputs-final-pre.json`, `inputs-final-post.json`, 각sha256). 첫 broad 실행 입력은 별도 `inputs-pre.json`에 보존했으며 수정 후 권위로 혼동하지 않는다. 문서는 컴파일 입력에서 제외한다.
- 실제 최종 컴파일 `error CS=0`, **Semari warning CS=0**. Editor 전체 로그의 비Semari 기존 dependency 경고75이벤트(중복 포함, Photon FusionAddons/UniTask 등)는 `csharp-diagnostics.json`에 분리했다. 등록된 명령/스모크 CLI exit0와 내부 result 성공, 테스트 원본 XML 종료 결과를 각각 확인했다.
- 최종 변경 **96파일** = 기존 허용12 + 신규84(자연 meta42 포함). baseline5,507 중 범위 밖 기존 변경0, child source hash drift0, BuildSettings 신규 Level01 블록 제거 후 기존5개 파일바이트 SHA가 baseline과 동일. `.agents`/profile/Packages/폰트/무관자산 원본 보존. 목록·SHA=`final-files.txt`/`final-files-sha256.json`, 원본 diff=`final-diff.patch`, 보존=`preservation-final-post.json`, 통합=`final-summary.json`.
- index byte는 `37d23352cef7a366367493a35b887350f36d6950573501c3acddbfa68708d7c3` → `a805e2d2e21889c08a10fb6ceaae979bff74f494006e72ff7157fdb87500ff30`로 다르다. mode/blob/stage/path 엔트리는 시작과 바이트 동일(staged semantic 변화0)이다. 원인은 확정하지 않으며 index 임의 복구/재작성0이다.

최종 독립검수에는 이 문서·96파일 SHA·12기존diff·원본XML/Unity로그·실물리/DI/Native/WebGL JSON·AC표·not_run·보존 결과를 Orca ask로 전달한다. 메인 수용 전 전체기능 완료나 live플랫폼 PASS를 주장하지 않는다.

메인 후속 검수 반영: AC 표 separator와 AC-P1-16~20의 정적/실행/미실행 범위를 구체화했고, 읽기 전용 범위를 로비 씬 자산으로 명시했다. `material-readonly.json`의 실제 currentRenderPipeline은 UniversalRenderPipelineAsset, Level01 scene renderer23개 shader는 모두 Universal Render Pipeline/Lit·isSupported=True, prefab3도 같은 URP/Lit다. 호환하므로 새 재질·기존 Material·URP설정·자산 추가 수정0이며 실제 화면 렌더 확인은 여전히 not_run이다.

최종 독립 검수 수용: 메인 직접 리뷰와 추가 읽기 전용 검수 `task_f91fcfe31b5d` / `ctx_b7c50d1cc220`에서 새 Critical/Important 지적0, 동결 코드 drift0을 확인해 N6 제품 코드 범위를 수용했다. 추가 검수는 코드/로그 읽기만 수행했고 Unity·실테스트 추가 실행0이며 전체 제품·전체 N7 승인으로 해석하지 않는다. 알려진 벽마찰/점프 타이밍 사용성과 live not_run은 그대로 유지한다.
