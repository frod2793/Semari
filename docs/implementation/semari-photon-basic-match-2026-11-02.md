# Semari 기본 Photon 매칭 환경 (2026-11-02)

## 목표와 승인 경계

원문 목표는 "기본적 포톤 매치 가능 환경 구성"이다. 사용자가 제공하고 Git 포함을 승인한 AppId를 `appIdRealtime` 기본 포함 TextAsset로 제공했다. 외부 명시 개발 설정과 브라우저 주입이 우선하며, 잘못된 명시 설정을 기본값으로 대체하지 않는다. **클라이언트 기본 설정은 구현됐지만 실제 방 생성이 서버에서 거절되어 원문 목표는 미충족이다.** Fusion fallback, TURN credentials의 저장소 포함, 게임 토폴로지·DI·MVVM 변경은 하지 않았다.

## 구현 계획

1. 기존 `Config/Semari/photon-dev.json`의 `appIdRealtime`만 `Assets/_Game/Semari/Resources/SemariPhotonConfig.json`에 복사한다. 값은 로그에 출력하지 않고 `.meta`는 Unity가 생성한다.
2. `PhotonRoomConfig.TryLoad`에서 입력 부재만 Resources fallback으로 연결한다. 공유 reader의 저장소 밖 경계와 TURN 호출 계약을 보존한다.
3. 기존 fixture에 포함 설정 파싱·명시 경로 실패·잘못된 외부 JSON의 회귀 명세를 추가한다. 테스트 실행 권한은 없으므로 `not_run`으로 기록한다.
4. `AgentScripts/VerifySemariPhotonMatch.cs`에 실제 SDK 두 피어의 인증·임시 비공개 방 생성·코드 참가·퇴장과 제품 어댑터 관측 진입점을 만든다. 최대 90초와 finally 정리를 적용한다.
5. 조율자의 독립 정적 검수와 정확한 Unity 6000.3.26f1 CLI 컴파일을 거친다. 허용된 좁은 실 Photon smoke만 실행하고 관측 범위와 한계를 구분한다.

## 선택 근거와 설정 순서

기존 Git 참조 파일을 런타임 경로로 읽으면 Player에 포함되지 않으며 저장소 밖 개발 파일 경계를 바꾸게 된다. 별도 설정 관리자 없이 Unity Resources TextAsset를 Photon loader의 마지막 선택지로 쓰는 승인안을 따른다.

Editor/Standalone은 `explicitFile` → `--semari-photon-config` → 저장소 밖 `~/.semari/photon-dev.json` → 포함 TextAsset 순서다. 명시 파일의 부재·저장소 내부 경로·크기 초과·잘못된 JSON은 실패다. 기본 홈 파일이 실제로 있으면 그 파일의 검증 결과가 최종이며, 부재일 때만 포함 설정을 읽는다. WebGL은 주입 JSON을 먼저 검증하고 미주입일 때 포함 설정을 읽는다. TURN은 기존 저장소 밖/승인 경계를 유지한다.

## 실제 변경과 수용 조건 대조

| 수용 조건 | 실제 변경·결과 |
| --- | --- |
| 기본 포함 Realtime 필드 | `Resources/SemariPhotonConfig.json`에 승인된 Git 참조의 필드 하나만 복사. Git 참조·사용자 홈·포함 자산의 제공 ID 3본 정합은 메인이 확인했다. Dashboard 앱 종류는 `unknown`이다. |
| 명시 설정 우선·오류 실패 | `PhotonRoomConfig.TryLoad`와 reader의 입력 존재 여부 구분. Resources TextAsset는 명시 Unity null 검사 후 부재 시에만 사용한다. TURN 경계와 Fusion fallback 금지를 유지했다. |
| 잘못된 WebGL 주입 실패 | 추가 허용된 bridge는 미주입만 0, null/non-object/array/순환/oversized/직렬화 실패는 음수. 기존 Node 회귀 명세를 보강했다. |
| 기존 구조·최소 변경 | Hexagonal Clean + MVVM, UniTask, VContainer와 Photon 매칭 + P2P 실시간 구조를 유지했다. 제품 `PhotonP2PSessionAdapter`는 변경하지 않았다. Inspector 할당·버튼 연결 추가 없음. |
| 실제 두 피어 매칭 | 실제 SDK 두 피어 인증은 성공했지만 서버가 방 생성을 거절했다. 생성·코드 참가·퇴장·제품 RTC 성공 증거는 없다. |

실제 변경 파일은 아래 10개와 증거 JSON 6개, 허용된 로컬 하네스 실패 사례·색인 2개다.

```text
Assets/_Game/Semari/Scripts/Adapters/Network/Photon/PhotonRoomConfig.cs
Assets/_Game/Semari/Tests/EditMode/P2P/PhotonRoomConfigTests.cs
Assets/_Game/Semari/Resources/SemariPhotonConfig.json
Assets/_Game/Semari/Resources.meta
Assets/_Game/Semari/Resources/SemariPhotonConfig.json.meta
Assets/_Game/Semari/Plugins/WebGL/SemariDevConfig.jslib
AgentScripts/VerifySemariDevConfig.cjs
AgentScripts/VerifySemariPhotonMatch.cs
Config/Semari/README.md
docs/implementation/semari-photon-basic-match-2026-11-02.md
docs/evidence/semari/photon-basic-match-2026-11-02/config-result-v2.json
docs/evidence/semari/photon-basic-match-2026-11-02/sdk-result.json
docs/evidence/semari/photon-basic-match-2026-11-02/sdk-result-v2.json
docs/evidence/semari/photon-basic-match-2026-11-02/sdk-result-v3.json
docs/evidence/semari/photon-basic-match-2026-11-02/sdk-result-v4.json
docs/evidence/semari/photon-basic-match-2026-11-02/validation-manifest.json
.agents/docs/troubleshooting/2026-11-02-photon-realtime-app-plugin-mismatch.md
.agents/docs/troubleshooting/README.md
```

## 컴파일·명령·서버 실측

실행은 메인이 normal checkout의 물리 루트 `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, Unity `6000.3.26f1`에서 정식 백그라운드 `unity run` 경로로 수행했다. worker는 결과 JSON을 직접 읽어 대조했다. 시작 HEAD는 `72c0cd3798091d830c76bfdf3693d28545d851fe`, 시작 clean, 실제 프로필 `pending`을 보존했다. 상주 identity는 미확정이며 타 프로젝트 Editor를 사용하지 않았다.

초기 `editor_status` 별칭 실패 후 현재 Pipeline 명령 그룹을 확인했다. 이어 공백을 포함한 `--command "script run"`은 단일 argv 전달로 Pipeline 400이 발생하여 스크립트가 실행되지 않았다. 패키지가 지원하는 단일 명령 ID `script.run`으로 수정해 성공했다. 설치·패키지 수정·lock 삭제·Editor 종료 없이 호출 방법만 바꾼 재실행이다.

호출 인터페이스는 `unity run <위 물리 루트> --command script.run -- --file AgentScripts/VerifySemariPhotonMatch.cs --entry VerifySemariPhotonMatch.DryRun --timeout 30`, 서버 진단은 entry `VerifySemariPhotonMatch.Run`, 내부 timeout `90`이다. 실제 receipt의 파라미터와 원본·로그 SHA-256은 [manifest](../evidence/semari/photon-basic-match-2026-11-02/validation-manifest.json)에 기록했다. 원본 긴 로그와 5195경로 입력 목록은 scratch에 보존했다.

| 실행·입력 변경 근거 | 실제 관측 | 판정 |
| --- | --- | --- |
| 설정 DryRun, 초기 frozen 입력 | `diagnostics=[]`, compile 1038ms, execute 32ms, 포함 자산·실제 loader·SDK 생성 경로 `succeeded=true`, 네트워크 `not_run` | 설정·컴파일 성공 |
| raw v1, 같은 초기 frozen 입력 | 두 피어 인증 성공, 생성 단계 75015ms 취소, 생성·참가·퇴장 false, cleaned true | 매칭 실패·생성 거절 상세 원인 미수집 |
| raw v2, 숫자 응답 진단 추가 | `227/32752`, 1336ms, 생성 false, cleaned true | `PluginReportedError` 관측 |
| raw v3, 생성/참가 오류 사유 마스킹 추가 | `227/32752`, `Unsupported Plugin: `, 1177ms, cleaned true | 서버 거절 사유 확인 |
| raw v4, 명시 `Plugins=Array.Empty<string>()` 진단 요청 | `227/32751`, `Room is setup with unexpected plugin 'ErrorPlugin' - instead of default (none).`, 1269ms, cleaned true | 플러그인 기대 불일치 실증거 |

모든 저장된 실행 receipt의 외부 CLI success/exit 0과 스크립트 컴파일 success는 **내부 서버 smoke의 `succeeded=false`를 통과로 바꾸지 않는다**. v2/v3/v4의 스크립트 compile 시간은 1103/1000/800ms이며 diagnostics는 모두 빈 배열이었다. Unity C# 오류 0을 확인했으며 별도 기존 서드파티 Metal shader 오류는 수정하거나 C# 실패와 혼합하지 않았다.

초기 import delta는 Unity가 자연 생성한 Resources `.meta` 2개뿐이며 수동 생성하지 않았다. 설정 DryRun 후와 최종 v4 후 메인이 5195경로 drift 0을 확인했고, 중간 진단 입력 갱신에서는 허용된 AgentScript 1파일만 달라졌음을 확인했다. 입력 ID는 초기 `91a51066fd841b5a76cd789f56b2c5aab36a4345286b43a1f2486144a3941232`, v2 `da733916c00d5849dff2c3a1c6e97e179a03ea75a6eb66eef116251f8552b867`, v3 `102dad8321066134703ae274a2f10af5a4b326ea5bb6edbc81bb719bab6f7f79`, v4 `d4e59baa8d8c607fecc9f48f8c3d6531c42224c50f6a8528c7234ca4df11d052`다. 진단 스크립트가 달라지므로 하나의 입력으로 전 단계 PASS를 주장하지 않는다.

`node --check AgentScripts/VerifySemariDevConfig.cjs`와 `node --check < Assets/_Game/Semari/Plugins/WebGL/SemariDevConfig.jslib`, `git diff --check`는 exit 0이었다. Node 회귀 실행과 가림 assert의 별도 DryRun 재실행은 수행하지 않았다.

## 남은 조건·not_run·위험

메인의 값 비출력 로컬 비교에서 제공 ID는 기존 Fusion 자산의 `AppIdFusion`과 같았다. 서버는 `ErrorPlugin` 기대 불일치를 반환했다. Dashboard 비로그인·인증 접근 미확보로 정확한 Dashboard AppType은 `unknown`이다. 이 사실만으로 앱 종류를 Fusion으로 확정하지 않는다. 제품 코드를 바꿔 해결한 것으로 보고하지 않는다.

재개 조건은 정상 Realtime 서버 앱 구성과 유효한 Realtime ID의 확인이다. 조건이 확보되면 기존 loader/실제 SDK 두 피어 생성·코드 참가·퇴장, 이후 제품 `StartHostAsync`/`StartClientAsync` + `NativeRtcDriver` 경로를 같은 정확 루트에서 검증한다. 계정 변경·새 AppId 생성·ID 임의 대체·Fusion backend 재작성·로그인 우회는 수행하지 않았다. 사용자 수동 작업 요구나 질문으로 대체하지 않았다.

`not_run`: Unit/EditMode suite, Node 회귀 suite, 제품 Product smoke(known server precondition failure), Player Build, 하네스 lint, CI, WebGL Player/브라우저 런타임, Windows 기기·혼합 3인, TURN relay, 성능·시각 검증. Editor에서 포함 자산 로드와 실제 홈 설정 loader를 각각 확인한 결과이며, 외부 설정이 없는 Player에서 fallback 분기를 실행한 증거는 아니다.

보안 사고: manifest의 실제 기동 명령을 확인하려고 원본 Unity 로그의 인근 행을 읽는 과정에서 CLI가 삽입한 Hub 인증 토큰이 worker 도구 출력에 노출됐다. 조율자에게 즉시 보고했으며 값은 재기재하지 않았다. 원본 로그는 저장소에 복사하지 않고, 인증 값이 없는 결과 JSON만 바이트 그대로 보존했다. 메인은 본 작업의 scratch 로그 권한을 0600으로 제한했다(내용·해시 불변). 토큰 수명·회수 여부는 `unknown`이며 계정 변경 권한 없이 임의 회전하지 않았다.

하네스 핵심 준수: 직접 규칙 재독, 허용 파일만 변경, 사용자 수동 요구 없음, Orca 조율·독립 검수, 추가 agent/Unity 직접 실행 0, Unity CLI 정확 루트/버전, 무관 source·scene·prefab·profile·서드파티 보존, 미실행 검증 `not_run`, 실패 사례 `collected` 기록. graphify가 만든 본인 cache만 허용된 정확 바이트로 복구했다. index 바이트 stat cache 변화는 보고했고 메인은 semantic cache diff 0을 확인했다. 보안 토큰 도구 출력 사고는 위와 같이 별도 기록하며 무노출로 주장하지 않는다.
