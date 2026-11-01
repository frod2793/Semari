# Semari N7 정적 레벨·오프라인 로비 시각 증거 — 2026-11-01

Task `task_d1d941d0dac8`, Dispatch `ctx_a4a73b9e27f9`. Codex 현재 기본 모델·강도를 유지한 단일 증거 작성자이며 메인은 독립 검수자다. 승인 범위는 **기존 제품 입력을 보존한 정지 Level01 렌더와 오프라인 Lobby Overlay UI 캡처**뿐이다. 제품 직접 수정·새 서브 에이전트·같은 입력의 기존 검증 재실행은 0회다. Photon 무료 매칭/시그널링·host 권위 P2P·Clean Hexagonal+MVVM/UniTask/VContainer·WebGL/Windows/macOS 혼합 3인과 브라우저 host 요구 및 원문 AC는 유지한다. 전체 N7 수용 보고가 아니다.

## 실행 환경·원본 입력

| 항목 | 직접 확인한 근거 |
|---|---|
| 물리 root | `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, `normal_checkout`, dev HEAD `5b1dc698a4454651601c272ae255b4d8f47d9549` |
| Editor 의존 identity | Unity `6000.3.26f1`, PID `20909`, port `7802`; status 단일 exact project 및 editor status 동일 projectPath·version·ready·compiling=false·stopped. Play 관측에서만 playing. 다른 Rabbit_Rush Editor 3개 무조작·새 Editor 0 |
| Pipeline·프로필 | 설치 `0.9.1-exp.1`, updateAvailable=false. 명령 목록 직접 조회 후 실제 rename인 `editor status`, `editor set_auto_tick`, `scene list_open/open`, `editor.playmode start/stop`, `capture game_view` 사용. auto-tick 이미 true, interval16ms 유지. profile `confirmation_status=pending` 보존 |
| 원문 권위 | [P2P 계획](../superpowers/plans/2026-10-31-semari-p2p-implementation.md) N7/§7 AC 및 [N6 통합 보고](semari-p2p-n6-integration-2026-11-01.md). N6 문서 SHA `e4fd7de04f28bfea2d0815183c4279f40645cdce5a921932b8e1cd2faa5c7e68` 동일 |
| 동결 입력 | `/tmp/semari-n6-task_0f8865bde303/inputs-final-post.json` 5,190경로 및 `final-files-sha256.json` 96파일을 시작·종료에 직접 해시 대조해 drift0. N6 입력 change_id `3b1176e71b757ee178c9a57a1fb0f448fdf5c566b9b80669b3f835205ca26610`의 파일 집합 동일; 기존 테스트를 다시 실행하거나 새 PASS로 만들지 않음 |

원본 CLI 로그·긴 manifest·index/status·실행 도우미는 `/tmp/semari-n7-visual-task_d1d941d0dac8/`에 둔다. 영구 메타데이터는 [capture-receipts.json](../evidence/semari/n7-offline-visual-2026-11-01/capture-receipts.json), [manifest-before.json](../evidence/semari/n7-offline-visual-2026-11-01/manifest-before.json), [manifest-after.json](../evidence/semari/n7-offline-visual-2026-11-01/manifest-after.json), [sha256.json](../evidence/semari/n7-offline-visual-2026-11-01/sha256.json)에 연결했다. manifest 요약은 scratch의 원본 경로와 SHA를 고정하며 긴 목록은 중복 저장하지 않는다. scratch가 소실되면 전수 원본 목록 재현 증거는 사용할 수 없으므로 해당 디렉터리를 보존한다.

## 실제 PNG·관측 범위

| 원본 파일 | 실행·결과 | 실제 화면과 한계 |
|---|---|---|
| [level-camera.png](../evidence/semari/n7-offline-visual-2026-11-01/level-camera.png) | 2026-11-01 11:44:00~05 UTC. 정지 `Semari_Level01`, `capture game_view --source camera --width 1600 --height 900`; 1600×900, 198,486bytes. SHA `4a34d30097656b7c29882a0a7ccec39c9dffde34e346602832bbbf1e6acd8369` | 실제 Main Camera 출력. 회색 바닥·경계·상자·중앙 높은 턱과 위쪽 구조/작은 통로 입구·우측 출구 구조가 렌더되며 핑크 재질 누락은 보이지 않음. 문 개별 면과 통로 깊이는 가림/낮은 대비로 판독 제한. 움직임·충돌·동물 스폰·HUD·통로 통과 증거가 아님 |
| [lobby-runtime-screen.png](../evidence/semari/n7-offline-visual-2026-11-01/lobby-runtime-screen.png) | 2026-11-01 11:45:56~57 UTC. 저장된 `Semari_Lobby`를 clean 상태에서 열고 자신이 시작한 PlayMode에서 `capture game_view --source screen`; 1280×720, 16,329bytes. SHA `4bf16178721853723f09b642d5fef658efdcb5936be9623dd6ea9103816f58c1` | 실제 GameView render target의 Overlay UI. 어두운 배경 중앙에 흰 입력란, 방 만들기/참가/나가기 버튼, `Offline` 표시가 보임. UI가 화면에 작게 배치되어 글자 세부·대비 판독에는 한계가 있음. 입력·Create/Join/외부 접속 클릭0. 3인 슬롯 활성·실방·연결 성공 증거가 아님 |

세 PNG는 `view_image`로 원본을 직접 확인했다. CLI exit0·envelope success=true·내부 결과 객체·실파일 존재·PNG signature/IHDR 크기·바이트 수를 구분해 확인했다. camera 결과는 Overlay UI 증거로 사용하지 않는다. 설치된 공식 `Library/PackageCache/com.unity.pipeline@363b8bb9e91d/Documentation~/commands/capture.md`도 PlayMode source=screen만 Overlay UI를 포함한다고 명시한다. 로비 첫 status의 frameCount=1/playerLoopTicking=false는 진입 직후 관측이며 종료 전 status에서는 frameCount=9148/playerLoopTicking=true였다. 캡처만으로 성능을 판정하지 않는다.

### 메인 검수 보완: GameView 원본 비율 진단

메인이 첫 로비 PNG의 글자 세로 압축을 지적했고, 설치 CaptureCommands.cs:226~285에서 GameView renderTarget을 요청 크기로 Graphics.Blit하는 경로를 확인했다. 이에 **읽기 전용 target/Screen/Canvas inspect 및 비율이 다른 경우에만 원본 비율 추가 1장**을 Orca ask 응답으로 승인했다. 같은 성공 검증 재실행이 아니라 캡처 리사이즈 왜곡이라는 새 원인과 출력 방법 변경에 대한 보완이다. identity/clean gate부터 다시 확인했으며 product·Shader·Canvas·Camera 변경0이다.

2026-11-01 11:51:53 UTC `script eval`의 짧은 읽기 전용 inspect(`native-target-inspect.json`)는 다음을 반환했다: lookupSucceeded=true, 실제 GameView target **470×432**, GetGameViewTargetSize=(470,432), Screen.width/height=848×958, LobbyCanvas ScreenSpaceOverlay, scaleFactor=0.244791687, pixelRect=470×432, Canvas rect=1920×1764.77. 현재 관측에서는 target 비율1.08796과 요청 출력16:9의 불일치가 확인됐다. 첫 1280×720 PNG의 형태 왜곡도 후속 관측과 정적 Blit 경로에 근거해 캡처 리사이즈 비율 때문일 가능성이 있다. 최초 캡처 시점의 크기와 원인을 직접 측정한 것은 아니므로 최초 왜곡 원인이나 제품 UI 결함으로 확정하지 않는다. 최초 캡처 당시 target 크기를 직접 기록하지 않았으므로 당시도 정확히470×432였다고 소급 확정하지 않는다.

추가 원본 [lobby-runtime-screen-native.png](../evidence/semari/n7-offline-visual-2026-11-01/lobby-runtime-screen-native.png): 2026-11-01 11:52:05~06 UTC, `capture game_view --source screen --width 470 --height 432`, save_path 없이 inline decode, **470×432·4,966bytes**, SHA `d9065a34c914a750c62da2832ab5a0bf230bc41a1838ff4711263e972ca87362`. 원본을 직접 열어 `SEMARI`, `방 만들기`, `참가`, `나가기`, `Offline` 표시를 식별했다. 비율을 유지해 세로 압축이 해소됐지만 원본 GameView 자체가 작아 UI도 작다. 글꼴 품질·큰 해상도 UI 가독성의 완전한 수용 증거로 확대하지 않는다. 첫2PNG와 로그는 그대로 보존했다. inspect와 추가 캡처 뒤 자신의 PlayMode만 종료하고 Level01 단일 clean active·ready/stopped를 다시 복원했다. 원본 입력·index 최종 대조는 이 추가 관측 후 결과다.

## 원문 AC 연결·수용 한계

| 원문 목표·AC | 이번 추가 근거 | 계속 미충족인 실검증 |
|---|---|---|
| N7 시각 관측 / AC-N-14 → AC-P1-03~09 | 생성된 레벨 바닥·상자·턱·통로/출구 구조와 기본 재질을 정지 카메라로 관측 | 조작 사용성·문/열쇠 동작·동물 역할·동시 3인 플레이·퍼즐 완료는 `not_run` |
| AC-N-14 → AC-P1-01·11·13 / 로비 | 오프라인 로비 초기화면의 실제 Overlay UI 관측 | 3인 슬롯 활성·방 복귀·동물 선택·준비/Start는 `not_run` |
| AC-N-01·02·04~13·17·19·20 | 요구·토폴로지·기존 N6 증거의 경계를 그대로 보존 | 실 Photon·native/browser 실접속·혼합3인·browser host·relay·탭/단절·세대 전환·Direct/Relayed·HostPaused UI는 `not_run` |
| AC-N-16 / AC-P1-20 | 설정 파일 존재 여부만 확인: `~/.semari/photon-dev.json`, `turn-dev.json` absent. 자격 증명 읽기/조회/생성0. 원본 입력·index·씬 상태 보존 | secret 전수 검사 새 실행0. 기존 증거를 새 실행 PASS로 승격하지 않음 |
| N6 기존219 회귀·Native·물리·DI·WebGL script compile | 이미 수용된 증거는 반복0, 입력 해시 동일만 확인 | C# 변경0 → 이번 컴파일 `N/A`; recompile/unit/native/physics/DI/PlayerBuild/CI 실행0 |

## 상태 복원·파일 보존

시작/끝 모두 `Semari_Level01` 단일 open·active·loaded·isDirty=false, rootCount36, Editor ready·compiling=false·playMode=stopped다. 로비도 open 직후와 PlayMode 종료 후 isDirty=false였으며 자산 저장 명령 없이 원래 저장 씬을 다시 열었다. 카메라/Transform·SceneView 프레이밍 변경0, SaveAssets/씬 저장0. 읽기 전용 Git 조회에는 `GIT_OPTIONAL_LOCKS=0`을 사용했다. 원본 전체 manifest는 tracked/untracked(--exclude-standard)와 N6 입력의 합집합 5,672경로이며 ignored Library/Temp/Logs 등은 제외했다. 최종 manifest는 자기 증거 출력 8파일을 제외해 자기 참조를 피하고 기존 원본 범위와 예상 밖 신규 경로를 전수 대조한다. 자기 출력은 sha256.json과 exact allowlist 별도 대조로 검증한다. 시작 파일의 SHA 변경0·원본 96파일 drift0·5190 입력 drift0이다. index semantic 엔트리는 동일하며 index byte SHA는 시작/끝 `a805e2d2e21889c08a10fb6ceaae979bff74f494006e72ff7157fdb87500ff30`로 동일하다. 제품·기존 문서·하네스·Packages·ProjectSettings·폰트·3rdparty·RootPrefab·VContainerSettings·BuildSettings의 최종 diff 추가0이다. Git stage/commit/reset/restore/stash/clean0.

### 경로 해석 부작용과 승인된 회수

- 증상/환경: 첫 `capture game_view --save_path docs/evidence/.../level-camera.png`는 공식 파라미터의 project-relative 설명과 달리 `Assets/docs/evidence/...`로 저장하고 AssetDatabase.Refresh를 실행했다.
- 원인: 설치 CaptureCommands.cs의 WriteIfRequested가 authoring 경로 해석기 `ProjectPaths.Resolve`를 사용한다. CLI 자체는 exit0/success=true였으나 반환 savedPath가 허용 범위 밖이어서 보존 성공으로 인정하지 않았다.
- 조치: 정확 생성 5파일(PNG·PNG.meta·n7폴더.meta·semari.meta·evidence.meta)의 시작 absent/현재SHA를 scratch에 기록하고 Orca ask로 회수 승인을 받았다. 시작부터 존재했던 `Assets/docs.meta`는 SHA `aee8580d30296273fe88d5a21a2e0db776a46d89655ce7ca3dfaffd118437d91`로 동일하며 회수 대상에서 제외했다. 질문 초안의 docs.meta 신규 표기는 즉시 정정했고 실제 회수 전 승인에도 반영했다.
- 검증: 쓰기 직전 5파일 현재SHA 대조→scratch byte백업→허용 docs PNG에 동일 바이트 복사/SHA 일치→정확5파일만 회수→새 빈 하위 폴더만 rmdir. 기존 Assets/docs·docs.meta는 보존했고 원본5190 입력·96파일이 시작/종료 동일하다. 후속 screen 캡처는 save_path 없이 inline 원본을 scratch JSON으로 받아 base64 decode만 수행해 허용 PNG로 기록했다. 이미지 편집·카메라 출력의 UI 대체0.
- 기록/승격: scratch `capture-path-side-effect.json`, `side-effect-recovery.json`, 원본 CLI 로그 및 영구 capture receipts에 보존했다. 승인된 복구 결과 확인이며 하네스/패키지 수정·규칙 승격0. 일시적으로 Assets에 생성된 부작용이 있었으므로 전체 실행 동안 제품 경로 쓰기0으로 표현하지 않는다; 승인 회수 후 최종 제품 입력 변화0이다.

## not_run·위험·재개 조건

`not_run`: 3인 슬롯 활성, LevelHUD 플레이 중 화면, 실 Photon, 혼합3인, 브라우저 host, TURN relay, Windows DLL/실행·Intel·IL2CPP·PlayerBuild/브라우저 배포·성능/RTT/GC/fps·서명/notarization·기존 전체/회귀 suite 재실행·CI. 무료 TURN의 실제 사용 조건/제한·지속성은 확인하지 않았고 STUN only의 대칭 NAT 접속 위험은 남는다. Windows 도구·원격 호스트·VM·가짜3인·항상성공 네트워크·생산 fake 경로를 사용하지 않았다. 무채색 구조와 작은 로비 UI는 이번 원본 관측 한계이며 제품 수정은 수행하지 않았다.

사용자 최신 확정 입력(메인 Orca 전달 `msg_469d363551ed`, 2026-11-01 11:49:23 UTC): **Windows SDK 빌드·실행 장비는 아직 없어 준비가 필요하다.** 메인은 Orca Windows 연결0·로컬 Windows 툴체인0 관측을 함께 전달했다. 이는 사용자/메인 전달 근거이며 이 작성자가 Windows 장비나 도구를 별도 조회한 증거가 아니다. Windows SDK 빌드/실행은 계속 `not_run`이고 새 장비·컴파일러·에뮬레이터 설치0이다. AppId/무료 TURN absent 최초 확인은 반복하지 않았다.

재개 위치는 P2P 계획 N7/§7 `AC-N-01`, `AC-N-07`, `AC-N-14` 및 N6 보고의 미실행 목록이다. 실제 AppId를 소유자가 안전한 로컬 경로로 준비하고 무료 TURN 조건과 G-RELAY 승인을 확정하며 Windows 빌드/실행 장비를 확보한 뒤, 별도 승인된 실플랫폼 검증에서 exact Editor·동결 입력을 다시 확인해 시작한다. 키를 요청하거나 읽는 작업은 이번 범위가 아니다. 이번 시각 관측 결과로 전체 AC 완료 기준을 축소하지 않는다.

### 소유자가 준비할 AppId: 문서 안내만, 이번 실행 0

1. 소유자가 [Photon 공식 AppId 준비 안내](https://doc.photonengine.com/realtime/v5/getting-started/obtain-your-app-id)에 따라 Photon Dashboard에서 **Realtime 유형** AppId를 준비한다. 다른 SDK 유형의 AppId로 대체하지 않는다.
2. 소유자가 저장소 밖 `~/.semari/photon-dev.json`에 아래 형식으로 직접 저장한다. 이번 에이전트는 계정 접속·생성·설정 파일 작성·실제 키 읽기/기록을 수행하지 않았다.
3. 채팅에는 AppId 값 대신 파일 경로만 알린다. 실제 접속은 별도 승인된 N7 실플랫폼 단계에서 시작한다.

```json
{"appIdRealtime":"<소유자의 Realtime AppId>"}
```

현재 소스 `Assets/_Game/Semari/Scripts/Adapters/Network/Photon/PhotonRoomConfig.cs:36`의 TryParse는 Guid.TryParse 성공 및 Guid.Empty가 아닌 값을 요구한다. 같은 파일:120의 ReadDevelopmentText는 Editor/Standalone에서 저장소 밖 홈 `.semari/photon-dev.json`을 기본 경로로 사용하며 저장소 안 경로·부재·16KB 초과를 거절한다. 파일 예시는 키 필드 형식만 나타내며 예시 문자열 자체는 유효 AppId가 아니다. `FixedRegion="kr"`, `AppVersion="semari-1.1.1"`은 소스 고정 값이므로 로컬 JSON에 region/AppVersion 추가 설정을 만들지 않는다. 이 소스 대조는 직접 읽기만 수행했고 설정 파싱이나 접속을 새로 실행하지 않았다. WebGL은 동일 소스의 별도 개발 설정 브리지 경로를 사용하므로 이 로컬 파일 안내가 브라우저 실접속 준비 완료를 뜻하지 않는다.

공개 근거는 메인이 2026-11-01 확인해 Orca로 전달한 [Photon AppId 안내](https://doc.photonengine.com/realtime/v5/getting-started/obtain-your-app-id)와 [Realtime 가격표](https://www.photonengine.com/realtime/pricing)다. 메인 전달 범위는 개발 전용 무료20CCU·월60GB·CCU burst 없음이며 이 작성자의 계정/요금제 직접 조회 증거가 아니다. 유료 전환0, 상용/출시 권한의 최종 확정이나 무료 TURN 조건 수용으로 확대하지 않는다. 현재 `SemariRootLifetimeScope.cs:44`는 `TurnDevCredentialSource.Load(false)`이므로 TURN 파일만 추가해도 활성화되지 않는다. 무료 조건·credentials 확인과 별도 G-RELAY 승인 전에는 기존 STUN only를 유지한다.

하네스 핵심 준수: 자기 root AGENTS/.agents/CLAUDE·실제 pending profile·Core UnitySafety/Validation·현행 CLI/worktree/parallel/agent-tooling·Karpathy/verification-before-completion을 직접 확인했다. CLAUDE 마지막 절의 현행 `.agents/docs/onboarding/unity-cli.md`와 설치 PackageCache 공식 문서를 사용했고 없는 .skills/unity 참조를 설치하지 않았다. 공유 Editor 순차 관측·새subagent0·Orca 단일 통신·메인 독립검수·허용 시각/보존 검증만 적용했다. 보호 hook의 실제 강제 동작은 `not_run`이며 우회0이다. Inspector func_ 연결·새 직렬화 필드·이벤트 구독/해제 변경은 모두 `N/A`다.
