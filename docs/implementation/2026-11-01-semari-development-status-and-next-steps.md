# Semari 현재 parent 개발 체크포인트와 다음 작업 (2026-11-01)

> **현재 상태 (2026-11-01 N6 통합):** 수용 N3/N4와 N5b/N5c를 parent Root P2P DI·Level01·동물 프리팹·HUD·macOS Native SDK에 연결했다. 실제 Unity Native2peer·단일호스트 물리·PlayMode DI·WebGL 스크립트 컴파일 증거를 수집했다. 전체 N7/라이브 혼합3인·브라우저host·relay·Windows SDK·PlayerBuild는 미검증이며 과거 PASS를 전체 완료로 승격하지 않는다. [N6 실제 변경·검증·다음 작업](semari-p2p-n6-integration-2026-11-01.md).
>
> 아래 작성·커밋·중단 기록은 이전 시점의 이력으로 보존한다.


**이번 커밋은 현재 parent까지의 기존 안정 개발분을 보존하는 체크포인트다. P2P 실플레이 연결과 N3~N7 전체는 미완료다.** 사용자 요청 "지금까지개발사항커밋 및 앞으로해야할작업들도같이문서화해커밋등록"을 따르며, 이번 턴에는 새 기능·미완성 child 통합·테스트 수정을 하지 않는다.

- 역할: 2026-11-01 사용자 "코덱스작업자사용"으로 구현자는 **Codex 기본모델**로 지정됐다. 설계·계획 Claude Opus, 메인 조율·독립 정적 리뷰를 유지한다. 이번 Codex 작업자는 문서만 정리하며 Git stage·commit은 사용자 승인을 받은 메인이 처리한다.
- 상태: **구현자 지정 해소, 이번 커밋 문서 정리 진행; 전체 미완료.** 2026-10-31 Antigravity `Individual quota reached` 중단·대체 구현자 선택 대기는 과거 이력이다. Goal 도구의 `blocked` 이력을 문서만으로 `active`·완료로 변경했다고 주장하지 않는다.
- 요구 보존: 기존 G-01~G-30·A-00~A-22 **53개 요구**, WebGL(PC 브라우저)·Windows·macOS 혼합 3인·전원 WebGL 방·브라우저 host, Photon 무료 매칭·시그널링 + 호스트 권위 P2P + 조건 충족 시 무료 relay 폴백, Clean Hexagonal + MVVM·UniTask·VContainer를 축소하지 않는다.

## 1. parent에 반영된 개발분

| 구분 | 현재 parent 범위 | 증거와 한계 |
|---|---|---|
| 기본 로비·LevelEntry | 3인 고정 슬롯, 동물 선택·중복 방지, 준비·호스트 시작, 최소 `Semari_LevelEntry`, 세션 복귀·이탈, Fusion ReliableData 동기화 | [기본 로비 보고](semari-basic-lobby-implementation.md). 소스·씬 존재 및 HEAD 이후 미커밋 상태 확인. P2P 전환 완료나 실접속 성공을 뜻하지 않음 |
| N1·N2 | 계약 14개, Wire 8개·Protocol 5개와 테스트 소스 | [N1·N2 보고](semari-p2p-implementation.md). 기존 parent 통합본 |
| N3a 초기 | `RtcEventQueue`, `LibDataChannelApi`, `NativeRtcDriver`, 테스트 2개 | [N3a 보고](semari-p2p-n3a.md). Native SDK 실연결 미완료, ctrl overflow 위험 잔존 |
| N5a Core | `AnimalCatalog`, `LevelRoster`, `LevelRules`, `LevelSessionUseCase`, 테스트·더블 5개 | [N5a 보고](semari-p2p-n5a.md). 물리 복제·HUD·실플레이 통합 완료 아님 |

확인 기준 HEAD는 `e95fe3ad31c98a0e82ddbdeb02aea967774c6e92`다. 위 기본 3인 로비·LevelEntry 및 P2P 초기 통합분은 이 HEAD 이후의 작업 트리에 있으며, 이 문서는 커밋 생성·등록 완료를 선행 선언하지 않는다.

## 2. 미반영·미완료 및 알려진 위험

| 항목 | 남은 작업·위험 |
|---|---|
| N3b Browser | child 승인본은 parent 미반영. 승인 source만 재검수하고 수동 `.jslib.meta`를 복사하지 않으며 정식 Unity Importer 경로 사용. Node mock 회귀 기록은 실 브라우저 RTC 증거가 아님 |
| Native 후속 child | partial 상태. `NativeRtcContractTests.cs:294`, `:357`의 `maxEvents`·`payloadRingCapacityBytes`가 실제 `eventCapacity`·`payloadCapacity`와 불일치(CS1739 두 곳). parent 복사 금지. scratch NUnit shim의 `Assert.AreNotEqual` 부재(CS0117)는 제품 NUnit 오류로 단정하지 않음 |
| parent Native overflow | 다른 피어의 ctrl 이벤트로 큐가 가득 찬 경우 `Failed` 종단 신호 유실 가능. [통합 검증 §5](semari-p2p-integration-verification.md)의 오픈 이슈이며 기존 97/97로 해결됐다고 주장하지 않음 |
| Opus 확정 설계 | E-N7 `IGameChannel.PeerReady`, `LinkStatus.HostPaused=6`·`Connected=7`, 실제 selected pair 조회·Browser `getStats`, epoch/seq 소유, Photon-only loss, 호스트 `LevelBegin` loopback·공유 Core 복귀는 **설계 확정·parent 코드 미반영**. [설계 리뷰](semari-p2p-n4-design-review.md)·[상세 설계](../architecture/semari-p2p-design.md) 기준 유지 |
| 외부 입력·후속 레인 | N4·N5b·N5c·N6·N7 및 Native SDK 미완료. Photon AppId는 연결 단계 사용자 파일로 제공·설정 예정. 무료 TURN 조건·credentials 미확정이며 서비스·계정을 임의 선택하지 않음 |

## 3. 검증 증거와 재현성 한계

**과거 실제 관측(2026-10-31):** [통합 검증 보고](semari-p2p-integration-verification.md)에 parent Unity `6000.3.26f1` EditMode `Semari.Tests.EditMode` **97/97**(로비 33 + N2 29 + Native 16 + Core 19), `error CS`·`warning CS` 0이 기록돼 있다. 2026-11-01에는 `/tmp/semari-p2p-n3a-n5a-tests.xml`(97 total/passed, failed/skipped 0)과 `/tmp/semari-p2p-n3a-n5a-editor.log`(Tundra 성공, CS 오류·경고 0)의 실파일을 읽어 확인했다. 이는 이번 새 테스트 PASS가 아니다.

당시 import로 `.meta` 6개가 생성돼 pre/post 입력이 달랐으므로 최종 `change_id` 권위는 미확정이다. 동일 입력의 불필요한 재실행은 하지 않으며, 후속 통합 후 `.meta` 포함 입력을 안정화해 승인 범위 관련 검증을 수행한다. `/tmp` 로그·XML은 로컬 관측 경로로서 Git에 포함되지 않으며 장기 보존을 보장하지 않는다.

| 이번 문서 작업 | 확인 결과·실행 경계 |
|---|---|
| 실행 루트·프로필 | `normal_checkout`, 물리 경로 `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, `.agents/config/project-profile.conf`의 `confirmation_status=pending` 유지 |
| Editor·컴파일 | Editor 비의존(문서만). 로컬 `ProjectVersion.txt` `6000.3.26f1`, Editor identity·pid·port `N/A`, 컴파일 `N/A` |
| 재현성 위험 | HEAD의 `ProjectVersion.txt`는 `6000.3.19f1`. ProjectVersion·Packages 변경은 이번 커밋 제외이므로 검증 Editor 26과 커밋 환경 19의 차이가 남음. 커밋 SHA의 동일 환경 검증으로 확대 해석 금지 |
| 허용된 확인 | 하네스·문서·소스/증거 실파일 읽기, 로컬 링크 존재, scope/baseline·정확 diff 정적 검수만. 메인 독립 정적 리뷰 후 커밋 |
| `not_run` | 이번 Unity 신규 실행·컴파일·EditMode/PlayMode·하네스 suite·Player Build·외부 CI, 실제 혼합 플랫폼·relay·실접속·SDK 바이너리/C API·WebGL 브라우저 런타임·성능 실측 |

## 4. 커밋 후 다음 순서와 수용 증거

| 순서 | 작업 | 필요한 수용 증거(이번 미실행) |
|---|---|---|
| 1 | Native child 검수·수정 | CS1739 두 곳 수정, OOB `Failed` 직반환·selected pair helper 검토, 원 레인 변경·회귀 근거와 메인 수용. 미완성 child 복사 금지 |
| 2 | N3b 정식 Importer + `getStats`/E-N7 + 공유 Core 복귀 통합 | 승인 source·계약·epoch/seq·Photon-only loss·`LevelBegin` loopback 반영, `.meta` 포함 입력 고정, 해당 통합 revision의 컴파일·관련 회귀 증거 |
| 3 | N4 Photon Realtime 무료 매칭·시그널링·Hub | G-ACC-CODE: 코드 구현·설정 없음 실패 경로·오프라인 계약 검증은 AppId 없이 진행 가능. G-ACC-LIVE: 실접속 검증만 사용자 AppId 설정 후 세션·룸·시그널링·Hub의 실제 연결 증거로 확인. N5b 물리 복제·N5c HUD는 선행 통합 후 확정 write scope로 진행 |
| 4 | N6 DI·scene·prefab 통합 | N5b/N5c 동작과 생성·복귀·이탈 수명 연결, 직렬화 참조·씬 통합의 해당 revision 증거 |
| 5 | N7 관련 검증 | 승인된 AC-N-01~20·AC-P1-01~20, 53개 요구 추적표와 플랫폼 매트릭스에 실제 결과 매핑. mixed 3인·브라우저 host·relay·성능·빌드 미실행은 `not_run` 유지 |

별도 Native SDK 트랙은 v0.24.6 **macOS universal + Windows x64 각각의 빌드**, 바이너리 아키텍처·실 C API smoke·P/Invoke 증거가 필요하다. 무료 TURN의 과금 불가 조건·credentials를 확인하기 전 실제 relay 성공으로 보고하지 않는다. 상세 재개 이력은 [재개 체크포인트](semari-p2p-resume-checkpoint.md)를 따른다.

## 5. 이번 체크포인트 커밋 포함·제외 기준

| 판정 | 경로·조건 |
|---|---|
| 메인 포함 예정 | `Assets/_Game/Semari/**`, `AgentScripts/BuildSemariLobbyScene.cs`, `README.md`, Semari 관련 `docs/architecture`·`docs/implementation`·`docs/superpowers/plans`·`docs/superpowers/specs`·`docs/references`. 현재 parent 반영분과 문서만 선택 |
| 설정 예외 | `ProjectSettings/EditorBuildSettings.asset` diff는 기존 씬·설정 보존 + `Semari_Lobby`·`Semari_LevelEntry` 두 씬 추가만 직접 확인. 이 범위만 포함 |
| 보존·제외 | 다른 legacy 삭제·아트·`Packages/**`·`ProjectSettings/ProjectVersion.txt`·하네스·`AGENTS.md`·`CLAUDE.md` 등 기존 사용자 변경. reset/restore/stash/정리·무관 asset 재직렬화 금지 |
| child 제외 | Native partial, parent 미반영 N3b/runtime Browser child source, 미검수 후속 코드를 필요성만으로 복사하지 않음 |
| 역할·보고 | Codex 문서 write scope는 README의 Semari 상태·역할, 재개 체크포인트, 기존 보고 상태줄, 실행 계획 맨 위 상태·배정줄, 본 신규 문서의 5개뿐. Git stage·commit은 메인 담당이며 커밋 완료·전체 목표 완료·새 검증 PASS를 이 문서에서 주장하지 않음 |

하네스 핵심 규칙 준수: 자기 루트 `AGENTS.md`·`.agents/AGENTS.md` 직접 재독, pending 보존, 지정 문서만 최소 변경, 코드·설정 무변경, Orca 통신·메인 독립 리뷰, 관련 읽기 병렬·공유 문서 수정 순차, Unity 실행 없음. Inspector 버튼·직렬화 필드·이벤트 연결 변경은 `N/A`다.

다음 행동(메인, 2분): 이 문서의 포함·제외 기준과 문서 diff를 정적 리뷰해 이번 parent 체크포인트 커밋 대상으로 확정한다.
