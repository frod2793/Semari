# Semari 진행 상황과 다음 작업 — 2026-11-01

**현재: N3·N4·N5b/c·N6 코드 통합 및 독립 검수 완료, N7은 정적 레벨·오프라인 로비 시각 관측만 추가했다. 실플랫폼 멀티플레이 목표는 미완료이며 기존 전체 goal은 `blocked`다.** 이번 사용자 요청 “진행 상황 커밋및 해야 될것 문서작성해서 커밋 푸시”는 체크포인트 저장 요청이다. AppId·Windows 환경 제공이나 전체 기능 수용을 뜻하지 않는다.

## 1. 이번 체크포인트에 들어갈 변경

기준은 `dev` HEAD **`5b1dc698a4454651601c272ae255b4d8f47d9549` 이후 제품 변경과 이 문서**다. 최종 커밋은 작성 시점에 생성 전이며 푸시 완료를 주장하지 않는다. 메인이 독립 검수 후 정확 파일만 선택해 stage·commit하고, 사용자 지정 대상 `origin/dev`로 푸시한다. 생성 후 이 문서 포함 커밋은 `git log -1 -- docs/implementation/2026-11-01-semari-progress-and-next-tasks.md`로 확인한다.

| 단계 | 개발된 것 | 상태·상세 근거 |
|---|---|---|
| N3 Native·Browser | 포화 큐 Failed 유실·late callback·해제 수명 수정, Browser DataChannel/visibility/heartbeat, 실제 selected pair 조회와 E-N7 계약(HostPaused/Connected·PeerReady) | **코드 통합·검수 완료**. [전송 통합](semari-p2p-transport-integration-2026-11-01.md) |
| N4 매칭·링크 | 독립 Photon Realtime 설정·시그널링101~105, CAS 서버 확정·TTL0·호스트 고정, 단일 P2PLinkHub, Photon 손실/Detached·방 복귀 정책, 공유 Core 복귀 | **코드 통합·검수 완료**. 오프라인 정책/계약 검증이며 실Photon 아님. [N4](semari-p2p-n4-code-2026-11-01.md) |
| N5b/c 물리·복제·표시 | 호스트 권위 물리·input/snapshot·클라이언트 보간·동물 역할·상호작용, 불안정 중 seq 보존, HUD/로비 링크 표시·재시작/복귀 요청 | **코드 통합·검수 완료**. child 보조 실행과 parent Unity 결과 구분. [N5b](semari-p2p-n5b-code-2026-11-01.md) · [N5c](semari-p2p-n5c-code-2026-11-01.md) |
| N6 조립·자산·SDK | Root DI의 동일 Hub/3 Ports·Scoped 연결, Level01·동물 프리팹3·프로필3·HUD, BuildSettings 끝 append, macOS universal SDK와 법적 고지 | **코드·자산 통합·검수 완료**. [N6](semari-p2p-n6-integration-2026-11-01.md) · [SDK 빌드](semari-p2p-native-sdk-build-2026-11-01.md) · [제3자 고지](semari-p2p-native-third-party-notices-2026-11-01.md) |
| N7 증거·문서 | 정지 Level01 Camera와 오프라인 Lobby Screen **원본 PNG 3장**, 캡처 영수증·해시, 기존 diagrams·설계/구현 문서 | **오프라인 관측 부분만**, 실플랫폼 미완료. [N7 시각 보고](semari-p2p-n7-offline-visual-2026-11-01.md) |

Clean Hexagonal(Ports & Adapters)+MVVM·UniTask·VContainer를 유지한다. Photon은 무료 범위 매칭·시그널링, 실제 게임 데이터는 WebRTC 호스트 권위 P2P다. **WebGL·Windows·macOS 혼합 3인, 전원 WebGL 방과 browser host** 목표를 유지한다. 기존 Fusion 게임 및 보존 어댑터는 별도 경로다. 구조/요구 권위는 [Hexagonal](../architecture/semari-hexagonal.md), [토폴로지 결정](../architecture/semari-cross-platform-networking.md), [P2P 설계](../architecture/semari-p2p-design.md), [실행 계획·AC](../superpowers/plans/2026-10-31-semari-p2p-implementation.md)이며, 문서 내 과거 단계별 상태는 당시 기록으로 읽는다. [P2P 흐름도](../architecture/semari-p2p-flow.mmd)와 [의존도](../architecture/semari-dependencies.mmd)도 함께 보존한다.

## 2. 실제 검증 기록과 증거 한계

아래는 **각 Task 당시 실행한 원본 결과**의 정리다. 이번 문서 작성에서 Unity/테스트를 재실행하거나 과거 결과를 새 PASS로 승격하지 않았다. Task 보고서는 해당 작업의 관측 범위이며 전체 제품 수용서가 아니다.

| 구분 | 실제 기록 | 원본·해석 범위 |
|---|---|---|
| N3 관련 Unity | **53/53 pass**, 실패/skip/inconclusive0 | `/tmp/semari-transport-task_91b5d4d1f57b/final-v2.xml`; 당시 change_id `dd6f014b07fd6677239cbbf6c7c325774e3b408e015f75b66dba009c4808ccab`. [전송 보고 §6](semari-p2p-transport-integration-2026-11-01.md#6-최종-고정-입력-검증검수-전달) |
| N4 관련 Unity | **49/49 pass**, 실패/skip/inconclusive0 | `/tmp/semari-n4-task_4ceb66183ed9/pinned-green.xml`; 당시 change_id `9541e87040f85eab52fad4bef3255f4942e19f0c65de27a0209feb3f5ae293e7`. fake RTC/room/policy 회귀. [N4 §6](semari-p2p-n4-code-2026-11-01.md#6-최종-동결-검증검수-전달) |
| N5b/c child 보조 | N5b 순수 회귀21/21, N5c VM29/29 | 로컬 .NET·실제 NUnit/DLL을 쓴 보조 실행. child의 요구 Editor 부재로 해당 Unity 검증은 `not_run`; 이후 parent N6 통합 증거와 구분 |
| N6 최종 관련 회귀 | **219개 중218 pass·기존 emoji 기대 assertion1 fail → 해당1줄 수정 후 별도1/1 pass** | `/tmp/semari-n6-task_0f8865bde303/related-first.xml`와 `related-final.xml`. 두 실행이며 **219/219 단일 XML PASS가 아니다**. 통과218개 반복0; `broad-to-fix-input-delta.json`에 변경 근거 |
| N6 실제 컴파일 | Unity **6000.3.26f1**, C# error0·Semari warning0 | 같은 scratch의 `final-recompile.json`, Editor 원본 로그, `csharp-diagnostics.json`. 비Semari 기존 의존성 warning **75이벤트(중복 포함)**는 별도 기록이며 전체 warning0 주장 아님 |
| Native 실호출 | 실제 Unity Native **2peer Connected2**, ctrl/state 양채널 open·수신3/3, selected pair direct2·retired handles0 | `native-unity-smoke.json`. arm64 Editor loader/PInvoke 관측이며 Windows·Intel·IL2CPP 실행 증거 아님 |
| 물리·퍼즐 | 제품 Physics/API의 상자 밀기·탑승/하차·열쇠/문·exitMask7, 실제 상자→턱 **Cat peak2.843m**, Cat 통로 차단·Hamster 통과/깊은 열쇠 획득 | `physics-smoke-first.json`, `puzzle-geometry-first.json` → `puzzle-geometry-airmove.json`. 일정 전진 전략은 벽마찰로 실패, 먼저 상승 후 공중 전진으로 관측. 전체 무인 퍼즐 클리어·조작 사용성 완료 아님 |
| PlayMode DI | preloaded Root/Scoped 초기화·동일 Hub/3 Ports·참조/구독 해제 관측 | `scene-di-offline-play.json`. **Photon 연결 없이 Core 상태만 준비**한 DI 관측이며 실방·라이브3인 스폰 증거 아님 |
| WebGL | Unity `CompilePlayerScripts` **55 assemblies** 성공 | `webgl-unity-compile.json`. Player Build·브라우저 실행·jslib 링크·IL2CPP 성공 아님 |
| N7 시각 | Camera1600×900, Screen1280×720, 원본 비율 Screen470×432 | [원본3PNG·영구 영수증](semari-p2p-n7-offline-visual-2026-11-01.md#실제-png관측-범위). 실제 작은 Editor GameView의 가독성 한계가 남으며 Camera는 Overlay UI 증거로 쓰지 않음 |

N6 최종 제품 입력은 `/tmp/semari-n6-task_0f8865bde303/inputs-final-post.json` **5,190경로**, change_id **`3b1176e71b757ee178c9a57a1fb0f448fdf5c566b9b80669b3f835205ca26610`**다. N7은 이를 보존한 채 시각 증거를 추가했다. 원본 XML·로그·긴 입력 목록은 scratch를 보존해야 재확인할 수 있다. [N6 최종 동결 증거](semari-p2p-n6-integration-2026-11-01.md#최종-동결-증거검수-인계), [N7 영구 capture receipts](../evidence/semari/n7-offline-visual-2026-11-01/capture-receipts.json), [시각 SHA](../evidence/semari/n7-offline-visual-2026-11-01/sha256.json)에 상세 근거가 있다.

## 3. 다음 작업 — 준비되는 입력부터 재개

| 순서·담당 | 재개 조건 | 첫 실행 범위·남은 수용 조건 |
|---|---|---|
| 1. 소유자: Realtime 설정 | 기존 확인에서 `~/.semari/photon-dev.json` 부재. 소유자가 **Realtime 유형 AppId**를 저장소 밖 로컬 파일에 준비하고 채팅에는 **경로만** 전달 | 별도 승인된 N7 실접속에서 exact Editor/동결 입력 확인 후 매칭→시그널링→직접 링크·3인 로비/시작 장벽부터 관측(AC-N-01/04/14). WebGL 설정 브리지 준비도 별도 필요. 이번 문서에서 계정 조회·키 읽기/작성0 |
| 2. 소유자/메인: 무료 TURN | 무료 조건·한도·지속성, credentials와 **G-RELAY** 확정 | 현재 Root의 `TurnDevCredentialSource.Load(false)`로 **STUN only** 유지. 파일만 추가해도 TURN 활성화되지 않음. 승인된 후 강제 relay·실 selected pair/Direct·Relayed 표시부터 검증(AC-N-07/20). 유료 전환·새 정책 예외 임의 추가0 |
| 3. 소유자: Windows 환경 | **사용자가 Windows SDK 빌드·실행 장비가 아직 없다고 확정**. 장비 준비 필요 | 환경과 명시 실행 권한 확보 후 Windows DLL 빌드/실행부터 증거 수집. macOS universal 바이너리 존재는 Intel 실행 증거가 아니며 Intel·IL2CPP·서명/notarization도 미검증 |
| 4. 메인: Player Build 게이트 | 현재 요청은 커밋·문서·푸시. Player Build **명시 실행 권한 및 하네스 prebuild 게이트** 필요 | 승인된 동일 변경·환경의 빌드를 정식 CLI/Pipeline으로 수행. 플랫폼 지원 API/WebGL 스크립트 컴파일 결과를 Player Build로 대체하지 않음 |
| 5. N7 실플랫폼 검증자 | 플랫폼별 Player·설정·장비와 해당 검증 승인 준비 | WebGL/Win/mac 혼합3인·전원WebGL·browser host, direct/relay, 탭 백그라운드·단절·restart/return·세대 전환·전원 HUD/협력 퍼즐, 지연·대역폭·GC·fps 측정. 실행 계획의 전체 AC 기준 유지 |

재개 지시 예: **“Realtime 로컬 설정 경로 `<저장소 밖 경로>` 준비됨; N7 실접속 허용 범위는 `<범위>`”**. 값을 채팅에 붙이지 않는다. Windows가 준비되기 전에는 승인된 가용 플랫폼 관측만 먼저 진행할 수 있으며 Windows 포함 혼합3인 수용은 계속 미완료다. 재개 위치는 [N7 보고의 조건](semari-p2p-n7-offline-visual-2026-11-01.md#not_run위험재개-조건)과 [P2P 실행 계획 §7](../superpowers/plans/2026-10-31-semari-p2p-implementation.md)이다. 문서 작성/체크포인트만으로 기존 전체 goal 상태를 변경하지 않는다.

알려진 위험: 벽마찰과 점프 타이밍 조작 여유, 무채색 레벨의 역할/구조 시인성, 작은 로비 UI 가독성, STUN only의 대칭 NAT 접속 실패 가능성. 수정·튜닝을 이 문서 작업에 추가하지 않았다. **P2~P6 제품 기능·인게임 보이스·credential broker는 별도 미구현 범위**이며 [인게임 계획](../superpowers/plans/2026-10-30-semari-ingame-implementation.md)의 요구53건과 기존 승인 경계를 유지한다.

## 4. 이번 문서 작업의 범위와 보존

- 변경은 이 신규 문서와 `README.md`의 현재 Semari 상태/링크 최소 정정 **2파일만**. 기존 게임 설명·규칙·과거 보고서·커밋 메시지 규칙은 보존한다.
- 문서 구현자는 작성만, 메인은 독립 검수·정확 선택 stage·commit·`origin/dev` push 담당이다. 메인이 동결한 후보 union160파일(`/tmp/semari-progress-commit-candidates.json`) 중 이 두 문서 밖 제품/증거는 쓰기 대상이 아니다.
- 무관 사용자 dirty(초기 N3 이전 약825개, 이후 개발 산출물 포함 개수는 시점별 증가)·기존 삭제분·index semantic을 보존한다. 하네스와 기존 무관 삭제분은 커밋 선택에서 제외한다. 이 문서 작업 시작 실제 dirty는985개이며 전체를 stage하지 않는다.
- 하네스 핵심 준수: 자기 root AGENTS/.agents/CLAUDE·실제 `pending` profile 직접 읽기, 역할 분리·정확 allowlist·Orca 단일 통신·추가 agent0·보호 hook 우회0. Editor 비의존 Markdown 작업으로 identity/pid/port 및 컴파일 **N/A**, Inspector/직렬화/이벤트 변경 **N/A**다.
- 이번 허용 검증은 원본 내용 대조·Markdown 링크 대상 존재·2파일 diff·SHA/index 보존 확인이다. **`not_run`: Unity 실행/재컴파일·테스트 재실행·하네스 lint·CI·Player Build·계정/외부 서비스 조회·설치·worker의 Git stage/commit/push.** hook 실제 강제 동작도 검증하지 않았다.


---

## 5. Windows x64 Native SDK 재현 빌드 및 연결 추가 (2026-11-01)

- 작업: `task_a92b5022a5d4` / `ctx_1186255e60ad` -> `task_9673eadff897` / `ctx_8423d4a98545`
- 결과 요약:
  - libdatachannel v0.24.6 (`6b1e2e620f1e37f0eafeee702eaea0043cb305fd`) 및 MbedTLS 3.6.5 (`e185d7fd85499c8ce5ca2a54f5cf8fe7dbe3f8df`) 공식 소스를 fresh scratch에서 standalone x64 Release /MD로 재현 빌드 성공.
  - PE machine x64 (8664), 44개 CAPI export 심볼 전수 일치, 정적 TLS/juice/usrsctp 링크(외부 동적 의존 0), C bool 1바이트 및 4개 구조체 크기(56/12/32/48)·35개 오프셋(총 39항목) ABI static_assert 정적 검증 완료.
  - 산출물 `datachannel.dll` (1,957,888 바이트, SHA256: `EB85A2067416CF503E4BDFE22E97E3DBB298AF4F1F50E057BFC2543443B92E74`)을 `Assets/_Game/Semari/Plugins/Windows/x86_64/datachannel.dll`로 배치 완료.
  - 승인된 복구 후 정확한 프로젝트 경로의 Editor PID 39376, 포트 7800, Unity 6000.3.26f1에서 실제 PluginImporter 적용과 getter 검증을 통과했다. Any=false, Windows Editor x86_64와 Win64 x86_64는 활성화, Win32/OSX/Linux/WebGL/Android/iOS는 비활성화됐다. 적용 후 recompile 요청은 `up_to_date`, failed=false/errors=[]를 반환했으며 새 클린 컴파일은 실행되지 않았다. 시작 로그에는 스크립트 컴파일과 Tundra success가 기록됐고 DLL 해시와 meta GUID는 유지됐다. 런타임 로딩과 N7 실플랫폼 검증은 `not_run`이며 [Windows SDK 보고서](semari-p2p-windows-sdk-build-2026-11-01.md)에 상세 증거가 있다.
