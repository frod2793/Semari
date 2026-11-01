# Semari P2P 재개 체크포인트 — N3~N7 (2026-11-01 갱신)

> **현재 상태 (2026-11-01 N6 통합):** 수용 N3/N4와 N5b/N5c를 parent Root P2P DI·Level01·동물 프리팹·HUD·macOS Native SDK에 연결했다. 실제 Unity Native2peer·단일호스트 물리·PlayMode DI·WebGL 스크립트 컴파일 증거를 수집했다. 전체 N7/라이브 혼합3인·브라우저host·relay·Windows SDK·PlayerBuild는 미검증이며 과거 PASS를 전체 완료로 승격하지 않는다. [N6 실제 변경·검증·다음 작업](semari-p2p-n6-integration-2026-11-01.md).
>
> 아래 작성·커밋·중단 기록은 이전 시점의 이력으로 보존한다.


- 작성: Claude Opus 5.5 계획자 (Orca `task_840011f8b66b` / `ctx_b80d9c2a4a33`) — **문서 정리 전용, 구현자 교체 아님.** 코드·설정·테스트 변경 0건, 컴파일 `N/A`(문서만), Editor 비의존(pid/port/identity `N/A`).
- 현재 배정(2026-11-01 사용자 지정): **구현 Codex 기본모델**, 설계·계획 Claude Opus, 조율·독립 정적 리뷰 메인. 이번 Codex 작업은 문서 정리만 수행하며 Git stage·commit은 메인이 처리한다. 위 작성자 기록은 2026-10-31 당시 이력이다.
- 하네스: `.agents/AGENTS.md` 직접 재독, `confirmation_status=pending` 유지.
- **현재 상태: 구현자 지정 해소, 이번 커밋 문서 정리 진행; 전체 미완료.** 승인 목표 "목표 설정 해서 마저 진행 및 검증"(N3~N7 전체)은 완료되지 않았다. 과거 문서의 `active` 표기는 Goal 도구의 현재 상태를 확정하지 않으며, 기존 `blocked` 이력을 문서만으로 `active`·`complete`로 바꿨다고 주장하지 않는다.
- 불변 요구: Photon 무료 매칭·시그널링 + 실시간 host 권위 WebRTC P2P + 무료 relay(조건 충족 시) 폴백, WebGL·Windows·macOS 혼합·브라우저 host, Clean Hexagonal + MVVM, UniTask·VContainer. 플랫폼·요구 축소 없음.

## 1. 중단 이력과 현재 작업

- **과거(2026-10-31):** 사용자 지정 Antigravity 계정 `Individual quota reached`로 중단됐고 당시 약 130시간 후 초기화 안내와 대체 구현자 선택 대기가 기록됐다. 현재 남은 대기시간으로 재사용하지 않는다.
- **현재(2026-11-01):** 사용자 "코덱스작업자사용" 지시로 구현자 선택 대기는 해소됐다. 이번 턴은 기존 parent 안정 개발분의 커밋을 우선하며, 새 기능·child 미완성 코드·테스트 수정은 하지 않는다.
- **커밋 기준:** 기본 3인 로비·`Semari_LevelEntry`, N1·N2·N3a 초기·N5a Core는 parent에 있으나 HEAD 이후 미커밋이다. P2P 실플레이 연결은 미완료이며, [개발 상태·다음 단계](2026-11-01-semari-development-status-and-next-steps.md)의 포함·제외 기준을 메인이 리뷰 후 적용한다.

## 2. 레인별 실상태

| 레인 | Task / Dispatch | 위치 | 상태 | 근거 |
|---|---|---|---|---|
| N1·N2 계약·Wire·Protocol | (기존) | parent | 반영·메인 리뷰 수용 | [구현 보고](semari-p2p-implementation.md) |
| N3a Native 초기 (제품 C# 3 + Test 2) | `task_9690c53c2645` | parent | 반영(SHA 100% 일치), 정산 완료 | [N3a](semari-p2p-n3a.md), [통합 검증](semari-p2p-integration-verification.md) |
| N5a Core (4 + Test 5) | `task_a5b57147c4f9` | parent | 반영(SHA 100% 일치), 정산 완료 | [N5a](semari-p2p-n5a.md) |
| 초기 통합 (25 files) | `task_120df61fc736` | parent | 정산 완료, EditMode **97/97** 관측 | [통합 검증 §4](semari-p2p-integration-verification.md) |
| Opus 설계 수정 | `task_8090d64cce2c` | parent docs | 완료 (E-N7 등 확정, **코드 미반영**) | [N4 설계 리뷰](semari-p2p-n4-design-review.md), [설계](../architecture/semari-p2p-design.md) |
| N3b Browser (코드 5 + meta 6) | `task_7bd3bdd961da` / `ctx_439647337fc0` | child `semari-p2p-n3b` | 메인 리뷰 승인, Node mock 회귀 pass(실 RTC 아님), **parent 미반영** | 원 Task 보고 |
| Native 후속 (OOB Failed 직반환 + selected pair helper) | `task_ee136c9c99b1` / `ctx_1e94a941250a` | child `semari-p2p-n3a` | **partial, 최종 보고 없음, unknown.** 원 dispatch 권위 보존 | 아래 §2.1 |
| Integration 후속 | `task_d9490cd2560c` / `ctx_1e074129f41c` | parent | quota 오류 → 메인 `worker-abandon`(lifecycle fence만, process·worktree 삭제 0). **미완료** | Orca Task |
| Native SDK (v0.24.6 universal build + C API smoke) | `task_ba25c0789fff` / `ctx_9ac86ca35bd0` | — | quota 오류로 **미착수** | Orca Task spec |

### 2.1 Native 후속 child의 알려진 결함 (복사 금지)

메인 보조 검증 `dotnet run --no-restore --project …/scratch/test/Semari.Tests.EditMode.csproj` → exit 1:

- `NativeRtcContractTests.cs:294`, `:357` — queue 생성자 named arg `maxEvents`/`payloadRingCapacityBytes`가 실제 `eventCapacity`/`payloadCapacity`와 불일치 → **CS1739 (실제 소스 오류).**
- `:395` `Assert.AreNotEqual` → CS0117은 **scratch NUnit shim 부재** 때문. 실제 NUnit 오류로 해석하지 않는다.
- 원 worker 수정·실 Unity 검증 없음. 미완성 child를 parent로 복사하지 않는다. 기존 parent의 OOB `Failed` 유실 edge는 [통합 검증](semari-p2p-integration-verification.md) 오픈 이슈 3번.

### 2.2 N3b 반영 시 주의

- 승인본만 반영: `.jslib`, `BrowserRtcDriver`, `BrowserVisibility`, verify JS, 문서.
- **`.jslib.meta`는 수동 `PluginImporter`였으므로 parent 복사 금지.** Unity Importer 자연 생성 또는 CLI 설정의 정식 경로로 만든다.

## 3. 재개 순서

1. **이번 parent 체크포인트 커밋**: 문서 정리 → 메인 독립 정적 리뷰 → 메인 Git stage·commit. 전체 목표 완료 커밋이 아니다.
2. **커밋 후 Native child 검수·수정**: CS1739 두 곳, OOB `Failed` 직반환·F6 재리뷰. 원 레인 이력 `task_ee136c9c99b1`을 보존하고, 메인 수용 전 parent 복사 금지.
3. **단일 Integration Owner 통합**: N3b 승인 source·정식 Importer + 브라우저 `getStats` 실제 selected pair + E-N7(`PeerReady`, `HostPaused=6`·`Connected=7`, selected-pair 조회 계약) + epoch/seq 소유·Photon-only loss·`LevelBegin` loopback + 공유 Core 복귀·2회귀. 확정 설계이며 아직 코드 미반영이다. `.meta` 포함 입력 안정화 후 승인 범위 관련 검증 증거를 수집한다.
4. **N4 → N5b/N5c**: Photon Realtime 무료 매칭·시그널링·Hub → 물리 복제·HUD. 선행 통합과 역할별 write scope를 확정한 뒤 진행한다.
5. **N6 → N7**: DI·scene·prefab 통합 → 사용자 요청 범위의 관련 검증. 기존 53개 요구와 WebGL·Windows·macOS·혼합 3인·브라우저 host 요구를 유지한다.

- 별도 빌드 트랙: **Native SDK** — v0.24.6 기존 CMake 번들로 macOS universal + Windows x64 각각 빌드하고 실 C API smoke·P/Invoke를 확인한다. 원 Task `task_ba25c0789fff` 이력은 보존하며, 이번 문서 작업에서 빌드·접속은 하지 않는다.

## 4. 검증 증거와 미실행

**과거 관측 (2026-10-31 parent, 이번 새 실행 아님):**

```bash
unity test '/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot' \
  --mode EditMode \
  --filter 'Semari.Tests.EditMode' \
  --output /tmp/semari-p2p-n3a-n5a-tests.xml \
  --editor-path '/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app' \
  --timeout 240 \
  --format json
```

- XML 97/97 pass (기존 로비 33 + N2 29 + Native 16 + Core 19), `error CS`·`warning CS` 0, 로그 `/tmp/semari-p2p-n3a-n5a-editor.log`.
- 2026-11-01 문서 작업에서 위 XML·로그의 실파일 존재와 집계를 읽어 확인했다. 작업 루트는 `normal_checkout`, 로컬 `ProjectVersion.txt`는 `6000.3.26f1`이나 HEAD는 `6000.3.19f1`이다. ProjectVersion 변경은 이번 커밋 제외이므로 검증 Editor 26과 커밋 환경 19 차이는 재현성 한계로 남는다.
- import로 `.meta` 6개가 생성되어 pre/post 입력이 다름 → 실행 결과는 보존하되 **최종 `change_id` 권위 검증은 미확정**(N6/N7 안정 입력에서 확정 예정). 같은 입력으로 재실행하지 않는다.

**`not_run` (플랫폼 축소 아님):** live 매칭, 강제 relay, 혼합 플랫폼 3인, Windows 실행, WebGL build·runtime, 실 브라우저 RTC, native 바이너리, 하네스 린트, Player Build.

## 5. 미확정 입력 (사용자·외부)

- Photon AppId는 연결 단계(N4)에서 사용자 파일로 제공·설정 예정이며, 이번 작업에서 외부 계정·인증에 접근하지 않는다.
- TURN credential·무료/과금 불가 조건 미확정. 임의 서비스·자격 증명을 선택하지 않는다.
- 사용자 승인: 이번 parent 체크포인트 Git stage·commit은 메인 담당. 이 문서 작업자는 Git 변경·push, global install, 유료 서비스, Player Build를 실행하지 않는다.

## 6. 2분 다음 행동

메인: [2026-11-01 개발 상태](2026-11-01-semari-development-status-and-next-steps.md)의 커밋 포함·제외 기준과 문서 diff를 정적 리뷰한다. 구현자 재질문 없이 이번 체크포인트 커밋을 처리하고, 후속 구현은 §3-2의 Native child 검수·수정부터 별도 진행한다.
