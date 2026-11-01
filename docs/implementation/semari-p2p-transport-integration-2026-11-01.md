# Semari P2P Native·Browser·E-N7 전송 계약 통합 — 2026-11-01

- 작업: `task_91b5d4d1f57b` / `ctx_f7425da23a1c`, parent 단일 Integration Owner(Codex 현재 기본모델·강도), 메인은 독립 정적 리뷰 담당.
- 원문 목표: 승인된 N3~N7 재개 중 **이 Task는 N3 Native 결함 수정 + 승인 N3b Browser source + E-N7 계약 통합**. N4·N5b/c·N6·N7·Native SDK/실플랫폼 전체 완료를 뜻하지 않는다. 범위 확대·새 설계 없음.
- 실행 루트: `normal_checkout`, `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, 브랜치 `dev`, HEAD `5b1dc698a4454651601c272ae255b4d8f47d9549`. 실제 `ProjectVersion.txt=6000.3.26f1`, `confirmation_status=pending` 유지.
- Editor 비의존 코드 작업, `background:editor_unavailable`; 초기 `unity status`는 다른 Rabbit_Rush Editor 3개뿐이고 대상 인스턴스 없음. 상주 identity/pid/port=N/A, 다른 Editor 무조작. 각 배치는 동일 물리 root·6000.3.26f1, timeout 180초, 동시 Editor 상한 4. 상주 API/autotick은 N/A(배치 테스트 러너 사용). Pipeline `0.9.1-exp.1`, updateAvailable=false.

## 1. 요구 → 허용 파일 → 실제 동작

| 요구 | 실제 파일 | 구현·증거 |
|---|---|---|
| 포화 큐에서도 피어별 Failed 정확히 한 번, 다른 피어 stale/traffic 보존 | `Rtc/Native/NativeRtcDriver.cs`, `NativeRtcContractTests.cs` | pending failure 한 피어를 목록에서 제거·close·purge한 뒤 큐 재적재 없이 직접 반환. 다음 poll에서 다음 피어 처리. close 전에 진입한 callback의 purge 이후 stale/중복 Failed는 폴링 시 활성 목록으로 거르고, 명시 ClosePeer의 Closed 의미는 보존. 2피어 동시 overflow + 제3피어 ctrl 포화 보존, stale Connected/Open/Message 제거 회귀 |
| Dispose·quiescence·역콜백 수명 유지 | 동일 Native 파일·테스트 | 기존 static readonly AOT callback 9개·Cdecl·native delete 성공 + in-flight=0 + 다음 poll 해제 규칙 유지. delete 실패 시 GCHandle 보존, Dispose 중 in-flight callback 및 반복 Dispose 회귀. selected-pair는 managed byte[]의 `[Out]` P/Invoke로 조회하여 child의 수동 unmanaged scratch 할당/해제 코드를 반입하지 않음 |
| 실제 selected pair의 unknown/direct/relay 구분 | `Rtc/IRtcDriver.cs`, `Native/LibDataChannelApi.cs`, `Native/NativeRtcDriver.cs`, `Browser/BrowserRtcDriver.cs`, `Plugins/WebGL/SemariRtc.jslib` | Native C API 실제 선택된 양쪽 후보를 반환값·NUL 종료·유효 토큰/숫자 범위까지 검사. 양쪽 중 하나라도 불명/실패이면 false. Browser `transport.selectedCandidatePairId` 우선, 미지원 시 유일 `nominated && succeeded` pair만 사용. 양쪽 candidateType 필수. 미관측은 Direct로 추정하지 않음 |
| Browser 승인 source·seq·heartbeat 보존 | 신규 `Rtc/Browser/BrowserRtcDriver.cs`, `BrowserVisibility.cs`, `.jslib`, `AgentScripts/VerifySemariRtcBridge.cjs` | 승인 child 4개 source만 반영, source 해시 고정. JS가 모든 채널 seq 단독 소유, 호출자 원본 불변, 첫 Hello/Welcome의 nonzero epoch 이후 20B JS heartbeat. 기존 골든 바이트·65535→0 wrap·큐/바이트링 상한·visibility·지연 SDP/Close 회귀 유지 |
| E-N7 계약 | `Rtc/IRtcDriver.cs`, `Link/IGameChannel.cs`, 실제 `Core/Domain/LinkStatus.cs`, 신규 `BrowserRtcContractTests.cs` | `TryGetSelectedPairIsRelay(int,out bool)`·`PeerReady` 선언 추가. LinkStatus 0~5 고정, HostPaused=6·Connected=7. Welcome 경계 발행·Hub 매핑/소비는 후속 N4 책임이며 이 Task에서 구현했다고 주장하지 않음 |

`RtcEvent.cs`, `RtcEventQueue.cs`, `RtcEventQueueTests.cs`는 읽기/기존 회귀만 수행했고 변경 불필요했다. Core는 Unity/SDK 의존을 추가하지 않았다. Clean Hexagonal + MVVM·UniTask·VContainer 구조, m_ 필드·한국어 로그·작성자 윤승종·production 메서드 XML 문서 규칙을 유지했다. scene/prefab/asset·Packages·ProjectSettings·서드파티·외부 계정·자격증명 설정·Git stage/commit/push는 수행하지 않았다. index 바이트 drift는 아래에 별도로 기록한다.

## 2. 근거와 통합 경계

- 설계 권위: `docs/architecture/semari-p2p-design.md` §2.4·§4·§6.6, `semari-p2p-n4-design-review.md`, 승인 실행 계획의 E-N7·N3a/b. 재개 체크포인트와 2026-11-01 개발 상태 문서를 직접 확인했다.
- Native 원 child `semari-p2p-n3a` / `ctx_1e94a941250a`는 **partial/unverifiable/live 권위 보존**, 읽기만 했다. 검토한 OOB 직접 반환 hunk만 parent에 적용했으며 child 파일 전체·후속 selected parser·테스트를 복사하지 않았다. CS1739 named arguments 두 곳은 child 미완성 테스트를 반입하지 않아 parent에 유입되지 않았다(새 parent 테스트는 `eventCapacity`/`payloadCapacity`).
- Browser 승인 source: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3b`의 4파일. `.meta`는 복사·수동 생성하지 않았다. `child-source-hashes.json`으로 Native 참고 2파일·Browser 4파일의 읽기 전후 안정성을 확인한다.
- Native API 원문: 로컬 보관 `rtc-v0.24.6.h` SHA `ad1e7ed7b0c1c6e3bd7c1404959521a3e654a7bccffeb894a4fa1c82194a520d`, `capi-v0.24.6.cpp` SHA `5e0ad7dbc223f5ec8ddb2f93752b15fb0d941681cce58a2ce275b3078ffa22c5` 직접 확인. [v0.24.6 C API](https://github.com/paullouisageneau/libdatachannel/blob/v0.24.6/src/capi.cpp)의 `rtcGetSelectedCandidatePair`는 양쪽 `copyAndReturn` 오류를 우선 반환하고 성공 시 NUL 포함 길이의 최댓값을 반환한다. 실제 바이너리 호출 증거와 구별한다.
- Browser stats의 비동기 결과는 상태별 generation과 pc 참조·closed 상태를 확인해 stale 결과가 Direct/Relay 캐시를 부활시키지 못한다. Failed/Closed poll 시 C#이 JS context도 정리한다.
- 메인 선행 리뷰: 실제 접속 port는 1..65535, 진단용 related `rport`는 privacy 출력의 0을 별도 허용하는 방향으로 검토. [RFC 8839 §5.1](https://www.rfc-editor.org/rfc/rfc8839.html#section-5.1)의 related-address/port와 실제 선택 주소/port를 구별한다. `rport=0`·음수·65536 회귀로 최종 결과를 확인한다.

## 3. 실제 검증과 로그

로그 root: `/tmp/semari-transport-task_91b5d4d1f57b/` (로컬 실행 증거이며 장기 보존은 보장하지 않음).

| 단계 | 실제 결과 | 파일 |
|---|---|---|
| Native overflow RED | Unity 10건 중 9 pass, 새 포화 큐 회귀 1 fail (`Expected Failed / But was New`), CLI exit 8·Editor exit 2 | `native-red.xml`, `native-red-cli.log`, `native-red-editor.log` |
| Native overflow GREEN + Queue | Unity 17/17 pass, CLI exit 0 | `native-green.xml`, `native-green-cli.log`, `native-green-editor.log` |
| Native selected pair RED | stub의 false 반환에서 32건 중 6 fail·26 pass(유효 direct·relay·호출 경계), CLI exit 8 | `selected-red.xml`, `selected-red-cli.log`, `selected-red-editor.log` |
| Browser 승인 baseline·신규 selected pair RED→GREEN | 승인 baseline pass. 신규 getter 부재 후 unknown stub으로 실제 direct 기대 0/실제 -1 실패를 확인. 구현 후 unknown/direct/local relay/remote relay·누락·unknown type·명시 id 누락·복수 nominated·미완료 pair·조회 reject·늦은 Promise·Close 모두 pass. 기존 heartbeat 골든 바이트 등도 pass | `browser-approved-baseline.log`, `browser-selected-red.log`, `browser-selected-red-behavior.log`, `browser-selected-green.log` |
| 통합 import 실행 | Unity Native/Queue/Browser 48/48 pass, 실패·skip 0, C# 오류/경고 0. 새 Browser 테스트 meta 생성 전 실행이므로 최종 고정 입력 증거로 사용하지 않음 | `integrated-import.xml`, `integrated-import-cli.log`, `integrated-import-editor.log` |

- rport RED: `rport-red.xml` 14건 중 13 pass·1 fail(관련 rport=0의 기대 true/실제 false), CLI exit 8. 관련 rport의 최솟값만 0으로 바꿨으며 실제 접속 port는 1 이상 유지했다. 음수·65536은 거절한다.
- 1차 고정 입력: `final.xml` 52/52 pass·실패/skip 0, CLI exit 0, C# 오류/경고 0. pre/post 4,999개 입력 SHA `b5670aa5c6e2df38083f335aef51963d1b82d19750597e507946138dc1c75d27` 일치. 이후 아래 late callback 수정으로 **이 결과는 최종 제품 입력 증거에서 제외**한다.
- late callback RED: `inflight-red.xml` 1/1 fail (`Expected peer 2 / But was peer 1`), CLI exit 8. close 전에 callback 진입 → OOB Failed/purge → callback의 stale Connected/중복 Failed 적재 → 정상 peer2 이벤트 순서를 결정적으로 재현했다. 메인은 기존 명시 수용조건 내 수정·영향 검증으로 수용했다. 활성 목록에 없는 stale/중복 Failed를 poll에서 걸러내되 기존 ClosePeer의 Closed 종단은 전달하는 최소 수정이다.
- 최종 입력은 `pre-final-v2-manifest.json` 및 아래 최종 결과를 사용한다.

보조 WebGL 조건부 C# 컴파일은 scratch `webgl-compile/WebGlCompile.csproj`에서 .NET 8.0.424·`UNITY_WEBGL` 정의·실제 UnityEngine.CoreModule 참조로 수행한다. 최초 scratch가 facade UnityEngine과 CoreModule을 중복 참조해 `CS0433 MonoPInvokeCallbackAttribute` 9개를 냈으며 제품 오류가 아니다. 중복 참조 제거 후 컴파일 0오류·0경고(`webgl-csharp-compile.log`). `node --check < SemariRtc.jslib` 구문 검사도 수행했다. 보조 컴파일은 Unity WebGL/IL2CPP 빌드를 대체하지 않는다.

## 4. 메타·보존·입력 고정

- 최초 baseline `baseline-manifest.json`은 5,461개 파일의 내용 SHA와 부재, `baseline-status.z`는 기존 dirty 825건, `baseline-index.sha256`은 index 바이트를 보관한다.
- Unity 자연 생성 meta 7개: `Plugins.meta`, `Plugins/WebGL.meta`, `Plugins/WebGL/SemariRtc.jslib.meta`, `Rtc/Browser.meta`, `Browser/BrowserRtcDriver.cs.meta`, `Browser/BrowserVisibility.cs.meta`, `Tests/EditMode/P2P/BrowserRtcContractTests.cs.meta`. 수동 `.jslib.meta`·PluginImporter 복사/생성 없음.
- 설치 Unity의 PlaybackEngines는 `MacStandaloneSupport`뿐이다. 자연 `.jslib.meta`는 guid만 포함한다. **WebGL 전용 Importer/Player 연동은 `not_run: WebGL모듈미설치`**이며 메타 생성만으로 WebGL plugin 등록·빌드 성공을 주장하지 않는다. 메인 ask 수용으로 자연 메타 보존·설치/설정변경 없음·meta 안정화 후 최종 관련 테스트 1회 승인(추가 테스트 건수 증가 허용).
- 최종 manifest 대상은 `Assets/**`, `Packages/**`, `ProjectSettings/**`, Node 검증 스크립트다(기존 삭제/부재 포함). Library/Temp/로그와 이 보고서는 컴파일 입력에서 제외한다. `HEAD`·index hash·전체 baseline 보존 검사와 별도로 최종 pre/post manifest의 내용 SHA·change_id를 대조한다.

- baseline 5,461개 중 내용이 달라진 기존 파일은 허용된 6파일(IRtcDriver, LibDataChannelApi, NativeRtcDriver, IGameChannel, LinkStatus, NativeRtcContractTests)뿐이며 무관 기존 내용 변경은 0. 새 파일은 source/test/script/report 6 + 자연 meta 7 = 13개. child 6파일 hash drift 0.
- **index 바이트 해시는 불변이 아니다**: 시작 `f6b517308d013b8f9ba5005a086f18694abf8a14cc568f9820098013027ef464`, 관측 후 `3625d370123a7dc0c18b92ae2d47e5da4ad8da32c55d208ccc7b0e2acb86b2fb`. baseline과 현재 모두 staged 0, `git diff --cached` 빈 결과로 staging 내용 변화 0을 확인했다. 읽기용 git status의 stat cache 갱신 가능성은 있으나 원인은 확정하지 않는다. index를 원복/재작성하지 않았고 메인에도 이 차이를 알렸다. `preservation.json`에 바이트 변화와 semantic 보존을 구분했다.

## 5. 미실행·남은 위험·후속 작업

`not_run`: 전체 suite·PlayMode·Player Build·외부 CI·실 브라우저 RTC/getStats·Native 바이너리/C API 실호출·WebGL Importer/IL2CPP 연동·Windows·macOS 실접속·혼합 3인·브라우저 host·강제 relay·성능 실측·외부 서비스/계정·SDK 다운로드. 이 Task의 로컬 계약 회귀는 실네트워크/무료 relay 사용 증거가 아니다.

후속은 메인의 N4 검토·구현(Welcome `PeerReady` 발행·selected pair→LinkStatus 매핑·Photon-only loss·epoch/seq 소유 연동·LevelBegin loopback), 공유 Core ReturnToLobby/ReturnToRoom·SessionStateRelay 2회귀, 이어서 N5b/c·N6·N7 및 별도 Native SDK 트랙이다. 기존 53개 요구와 혼합 플랫폼·브라우저 host 요구는 그대로 유지한다.

하네스 핵심 준수: 자기 `.agents/AGENTS.md`·AGENTS·CLAUDE 및 지정 Core/CLI/검증/병렬/도구 문서 직접 재독, pending 보존, 승인 정확 allowlist만 수정, 기존 dirty/index/child 권위 보존, 단일 구현자·메인 독립 리뷰, Unity CLI 동일 root/version·예산·timeout 준수, 미실행 검증 정직 표기. 보호 hook의 Codex 강제 동작은 검증하지 않았으며 설치만으로 강제됐다고 주장하지 않는다.

## 6. 최종 고정 입력 검증·검수 전달

- 최종 Unity: **53/53 pass** = Native 37 + Queue 7 + Browser 9, failed/skipped/inconclusive 0. CLI exit 0·Editor 완료, `error CS`/`warning CS` 0. `final-v2.xml`, `final-v2-cli.log`, `final-v2-editor.log`가 최종 증거다. late callback 회귀가 기존 RED에서 정상 peer2까지 통과하며, 기존 Close 종단/delete 실패/Dispose/quiescence 회귀도 함께 통과했다.
- pre/post 4,999개 입력 manifest 바이트 동일. 최종 **change_id=`dd6f014b07fd6677239cbbf6c7c325774e3b408e015f75b66dba009c4808ccab`** (`pre-final-v2-manifest.json`, `post-final-v2-manifest.json`, 각 `-change.sha256`). 신규 meta 포함 안정 입력이다. `final-summary.json`·`final-file-sha256.json`에 HEAD·최종 파일 SHA·결과를 보관한다.
- Node `node-final.log`·`node-final-exits.json`: 회귀 exit 0. `.jslib` 구문 검사 exit 0. Node 입력(.jslib·검증 스크립트)은 이후 Native late callback 수정에서 변하지 않아 같은 검증을 반복하지 않았다. Native 수정 후 보조 조건부 C# 컴파일은 다시 실행해 `webgl-csharp-final-v2.log` exit 0·0오류·0경고를 확인했다.
- 최종 명령: `unity test '/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot' --mode EditMode --filter 'Semari.Tests.EditMode.P2P.NativeRtcContractTests;Semari.Tests.EditMode.P2P.RtcEventQueueTests;Semari.Tests.EditMode.P2P.BrowserRtcContractTests' --output /tmp/semari-transport-task_91b5d4d1f57b/final-v2.xml --editor-path '/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app' --timeout 180 --format json`.
- 수용 조건별 결과: 포화 Failed 정확1회·2피어 공정성·stale 제거·late callback·정상 타피어 보존·Closed 의미·Dispose/quiescence → Native/Queue 회귀, unknown/direct/relay → Native/Node 회귀, E-N7 enum/이벤트·Browser 프레이밍/visibility → Browser 회귀, heartbeat 골든 바이트·JS 문법 → Node/구문 검사. 실플랫폼 증거는 §5 `not_run` 그대로다. 메인 독립 정적 검수는 Orca `ask`로 이 문서·파일 SHA·로그·남은 위험을 전달한다.

트러블슈팅 관측 기록(보호 경로 `.agents`에는 쓰지 않음):

```yaml
id: 2026-11-01-transport-callback-and-scratch-reference
status: verified
tags: [rtc, overflow, callback, compile]
symptoms: [포화 큐 Failed 유실, purge 뒤 late callback stale 반환, 보조 컴파일 중복 AOT 참조]
error_signatures: [Expected Failed But was New, Expected 2 But was 1, CS0433 MonoPInvokeCallbackAttribute]
```

- 증상·환경: 동일 root/version의 위 RED XML 및 .NET scratch 로그 참조.
- 원인: Native Failed 재적재가 포화 큐에서 실패, 기존 in-flight 콜백은 purge 뒤 이벤트 적재 가능, scratch는 UnityEngine/CoreModule에 같은 AOT 타입을 이중 참조.
- 해결: OOB 직접 Failed 반환 + 활성 피어 필터, scratch CoreModule 단일 참조. rport privacy=0은 실제 접속 포트와 별도 범위로 검증.
- 검증: Native/Queue/Browser 최종 53/53·0 skip, Node·구문·보조 컴파일 exit 0. 실 Native 콜백/SDK·WebGL runtime은 not_run.
- 재발 방지·승격: 관련 결정적 회귀를 이 Task의 테스트에 추가, 일반 하네스 규칙 승격은 하지 않음.
