# Semari P2P 초기 통합 검증 보고 — N3a Native RTC 및 N5a Core 레벨 규칙 부모 루트 반영·Unity 6000.3.26f1 검증

> **현재 상태 (2026-11-01 N6 통합):** 수용 N3/N4와 N5b/N5c를 parent Root P2P DI·Level01·동물 프리팹·HUD·macOS Native SDK에 연결했다. 실제 Unity Native2peer·단일호스트 물리·PlayMode DI·WebGL 스크립트 컴파일 증거를 수집했다. 전체 N7/라이브 혼합3인·브라우저host·relay·Windows SDK·PlayerBuild는 미검증이며 과거 PASS를 전체 완료로 승격하지 않는다. [N6 실제 변경·검증·다음 작업](semari-p2p-n6-integration-2026-11-01.md).
>
> 아래 작성·커밋·중단 기록은 이전 시점의 이력으로 보존한다.


- 작성일: 2026-10-31 · 통합 및 검증 수행자: Antigravity (IntegrationOwner 초기 반영, Orca worker `task_120df61fc736` / `ctx_004a45bcf70b`) · 조율 및 독립 정적 리뷰: Codex 메인
- 물리 실행 루트: `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot` (`normal_checkout`, 브랜치 `dev`, `HEAD = e95fe3ad31c98a0e82ddbdeb02aea967774c6e92`)
- 근거 문서:
  - 상세 설계: [`docs/architecture/semari-p2p-design.md`](../architecture/semari-p2p-design.md)
  - P2P 실행 계획: [`docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md`](../superpowers/plans/2026-10-31-semari-p2p-implementation.md) (§4 DAG, §5.3 N3a, §5.6 N5a, §8 `V-N1`·`V-N2`)
  - 선행 N1·N2 구현 보고: [`docs/implementation/semari-p2p-implementation.md`](semari-p2p-implementation.md)
  - N3a 구현 보고: [`docs/implementation/semari-p2p-n3a.md`](semari-p2p-n3a.md)
  - N5a 구현 보고: [`docs/implementation/semari-p2p-n5a.md`](semari-p2p-n5a.md)
- **현재 상태 요약**:
  - 이미 메인 독립 정적 리뷰를 통과한 **N3a 파일 6개**(프로덕션 C# 3개 + EditMode 테스트 C# 2개 + 문서 1개)와 **N5a 파일 19개**(프로덕션 C# 4개 + EditMode 테스트·더블 C# 5개 + 신규 `.meta` 9개 + 문서 1개) 총 **25개 파일**을 바이트 단위 무수정(`SHA-256` 100% 일치)으로 부모 통합 루트(`6000.3.26f1`)에 반영 완료.
  - 부모 통합 루트(`/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`)에서 `unity test` 배치 실행으로 `Semari.Core`, `Semari.Adapters`, `Semari.Presentation`, `Semari.Composition`, `Semari.Tests.EditMode` 전체 재컴파일(`V-N1`: `error CS` **0건**, 전체 및 Semari `warning CS` **0건**)과 `Semari.Tests.EditMode` **97/97 전체 통과**(`V-N2`: 실패 0, 스킵 0)를 확인 완료.
  - **중요 경계**:
    1. 본 보고서의 컴파일·테스트 결과(`97/97`)는 **부모 통합 루트(`6000.3.26f1`)의 초기 통합 실행 결과**이며, `ProjectVersion.txt = 6000.3.19f1`인 분리 child worktree(`semari-p2p-n3a`, `semari-p2p-n5a`) 자체의 Unity 실행 증거(`not_run: version_mismatch`)를 소급 대체하지 않는다.
    2. 이번 `unity test` 실행 중에 N3a 신규 폴더·스크립트 `.meta` 6개가 자연 생성되면서 실행 전(`pre-test-manifest.json`)과 실행 후(`post-test-manifest.json`)의 입력 manifest가 달라졌고, 실행 후 Opus 소유 문서 동시 갱신도 이어졌으므로, [Unity 기능·마일스톤 검증 정책](../.agents/docs/coding-standards/core/unity-validation.md)의 입력 안정화 계약에 따라 **`97/97` 결과는 실제 초기 통합 실행 로그·XML로 보존하되 `post-test-manifest`에 대한 최종 `change_id` 권위 검증 완료로 추론·주장하지 않는다(최종 `change_id` 권위 검증은 미확정 `not_verified` 상태이며, 지금 불필요한 재실행 없이 후속 공유 Core/잔여 레인 반영 및 입력 안정화 이후 N6/N7 전체 관련 테스트 1회 실행에서 안정 입력을 고정해 확정 예정)**.
    3. 메인이 추가 정적 검수(`msg_9771391356f3`)로 확인한 **N3a `NativeRtcDriver.TryPollEvent`의 `ctrl` overflow `Failed` 종단 신호 유실 가능 edge**(타 피어들의 `ctrl` 1024개로 큐가 가득 차고 실패 피어 자신의 큐 항목이 0개일 때 `PurgePeer` 후에도 슬롯이 확보되지 않아 `TryEnqueueTerminalPeerState`가 `false`를 반환하는 경우)는 원작성자 코드 임의 수정 금지 원칙에 따라 본 통합 Task에서 수정하지 않고 **미해결 오픈 이슈**로 기록하며, 후속 Native 원 레인(N3a) 수정 및 회귀 테스트 추가로 처리한다.
    4. 전체 목표인 **N3~N7 완주는 아직 미완료** 상태이며(N3b 리뷰 중, N4·N5b·N5c·N6 본 통합·N7 실접속 미진행), 네이티브 바이너리(`datachannel.dll`, `libdatachannel.dylib`) 및 Photon 계정·TURN 연결은 모두 `not_run`이다.

---

## 1. 실행 루트·Unity Editor 격리 및 Identity 판정

| 항목 | 값 / 상태 | 근거 |
|---|---|---|
| 실행 루트 유형 | `normal_checkout` | `git rev-parse --show-toplevel` = `/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot`, `--git-dir` = `.git`, `--git-common-dir` = `.git`, `--show-superproject-working-tree` = 빈 값 |
| 프로젝트 Unity 버전 | `6000.3.26f1 (de8167e7440c)` | `ProjectSettings/ProjectVersion.txt` |
| 확보된 Unity 앱 경로 | `/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app` | `ProjectVersion.txt`와 버전 exact match |
| Editor 의존 여부 | `비의존: 승인된 N3a/N5a C# 소스·문서 복사 및 스크립트/폴더 .meta 자연 임포트만 수행하며 씬/프리팹/직렬화 자산/ProjectSettings/Packages 무변경` | `.agents/docs/onboarding/unity-worktree-cli.md` 적용 범위 |
| 상주 Editor 상태 | `background: editor_unavailable` | 검증 전 `unity status --format json` 확인 결과 대상 물리 경로 인스턴스 **0건** (타 프로젝트 `Rabbit_Rush` Editor 3개 `pid 13434 / 68341 / 98894`는 격리 보존·미사용). 동시 Unity 프로세스 예산 4 중 1슬롯만 `unity test` 배치 실행에 사용 |
| Pipeline Identity (`pid`/`port`/`editor_status`) | `N/A` | Editor 비의존 백그라운드 CLI 배치 실행 경로 |

### 1.1 분리 Child Worktree 버전 한계와 부모 통합 루트 증거의 구분

- 병렬 구현 레인인 `semari-p2p-n3a`와 `semari-p2p-n5a`는 `HEAD`(`e95fe3ad31c98a0e82ddbdeb02aea967774c6e92`)에서 분기된 `linked_worktree`로, 커밋된 `ProjectSettings/ProjectVersion.txt`가 `6000.3.19f1`이다.
- 반면 사용자의 실제 통합 루트(부모 워크스페이스)는 로컬 수정으로 `6000.3.26f1`을 사용 중이며, 머신에 확보된 Editor 역시 `6000.3.26f1`이다.
- 하네스 규칙(child worktree의 `ProjectSettings` 임의 변경·복사 금지 및 버전 불일치 Editor 실행 금지)에 따라 각 child worktree의 로컬 Unity 검증은 `not_run: version_mismatch`로 유지하고, IntegrationOwner가 승인된 산출물을 부모 통합 루트(`6000.3.26f1`)에 반영한 뒤 실제 통합 환경의 Unity 컴파일(`V-N1`)과 EditMode 테스트(`V-N2`)를 수행하였다.

---

## 2. 반영 파일 목록 및 Source ↔ Parent SHA-256 대조

### 2.1 N3a 반영 파일 (6개: C# 5개 + 문서 1개)

- 원본 루트: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n3a`
- 복사 전 부모 목적지 부재(`dst_exists=False`) 전수 확인 후 복사.

| 구분 | 상대 경로 | 크기 (B) | Source SHA-256 (N3a) | Parent SHA-256 (복사 후) | 일치 |
|---|---|---:|---|---|---|
| 공용 큐 | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcEventQueue.cs` | 21,767 | `5fdc63491d0c799c4044dea97669f273ae1e73c5c35765add155ebd67ea7c06f` | `5fdc63491d0c799c4044dea97669f273ae1e73c5c35765add155ebd67ea7c06f` | 일치 |
| C ABI 선언 | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/LibDataChannelApi.cs` | 29,196 | `0bc74c55eaf016ff1ca325ea97cc2dd47f3af5861271c7654c7861a95cad071b` | `0bc74c55eaf016ff1ca325ea97cc2dd47f3af5861271c7654c7861a95cad071b` | 일치 |
| Native 드라이버 | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/NativeRtcDriver.cs` | 60,721 | `4d724aa4e3048ecc0b25982c8436d0757387696726994aaae35b2e21b711d742` | `4d724aa4e3048ecc0b25982c8436d0757387696726994aaae35b2e21b711d742` | 일치 |
| 계약·ABI 테스트 | `Assets/_Game/Semari/Tests/EditMode/P2P/NativeRtcContractTests.cs` | 20,004 | `45225e229dca1c6eabec5ddc1a87231412a1a22f8ebc1ad39e1fc6d2d8359773` | `45225e229dca1c6eabec5ddc1a87231412a1a22f8ebc1ad39e1fc6d2d8359773` | 일치 |
| 큐 단위 테스트 | `Assets/_Game/Semari/Tests/EditMode/P2P/RtcEventQueueTests.cs` | 10,493 | `7200322bcc1e16063f71a022a8a27e13e3849b2cd52455026dfa051b35a2f0aa` | `7200322bcc1e16063f71a022a8a27e13e3849b2cd52455026dfa051b35a2f0aa` | 일치 |
| N3a 구현 문서 | `docs/implementation/semari-p2p-n3a.md` | 20,044 | `c77672fd6b7af74a6ef9dc57a374055d1d95adadfb66e7c09194a2e6dba324a7` | `c77672fd6b7af74a6ef9dc57a374055d1d95adadfb66e7c09194a2e6dba324a7` | 일치 |

### 2.2 N5a 반영 파일 (19개: C# 9개 + `.meta` 9개 + 문서 1개)

- 원본 루트: `/Users/woodenshield/Desktop/UNITY/Projects/GW_Devpirot/semari-p2p-n5a`
- 복사 전 부모 목적지 부재(`dst_exists=False`) 전수 확인 후 복사.

| 구분 | 상대 경로 | 크기 (B) | Source SHA-256 (N5a) | Parent SHA-256 (복사 후) | 일치 |
|---|---|---:|---|---|---|
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/AnimalCatalog.cs` | 2,717 | `710aaf12ab7bfa4a7cf1cd05fa2d33436d72d0ea92b1cf7c6d4a0f7977cc73b1` | `710aaf12ab7bfa4a7cf1cd05fa2d33436d72d0ea92b1cf7c6d4a0f7977cc73b1` | 일치 |
| Core Domain Meta | `Assets/_Game/Semari/Scripts/Core/Domain/AnimalCatalog.cs.meta` | 60 | `d5c924f6d8b80dee3506e50c09b17b0cc13c876aa9f09dc1aed90be728a71aaf` | `d5c924f6d8b80dee3506e50c09b17b0cc13c876aa9f09dc1aed90be728a71aaf` | 일치 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/LevelRules.cs` | 6,244 | `df635d818f68dbf5607a1d9d49e2edc3b11e5cdd5bfb63ed0ac4f1cf828f3388` | `df635d818f68dbf5607a1d9d49e2edc3b11e5cdd5bfb63ed0ac4f1cf828f3388` | 일치 |
| Core Domain Meta | `Assets/_Game/Semari/Scripts/Core/Domain/LevelRules.cs.meta` | 60 | `a6911a4c0a09097f6120ddb867948ee4dcb728325534242f9b59b0a6ef2c25ba` | `a6911a4c0a09097f6120ddb867948ee4dcb728325534242f9b59b0a6ef2c25ba` | 일치 |
| Core Domain | `Assets/_Game/Semari/Scripts/Core/Domain/LevelRoster.cs` | 3,784 | `ae9299096368c1875b10adc754d084f5aeb7156203e26f74a34067daa261d9ef` | `ae9299096368c1875b10adc754d084f5aeb7156203e26f74a34067daa261d9ef` | 일치 |
| Core Domain Meta | `Assets/_Game/Semari/Scripts/Core/Domain/LevelRoster.cs.meta` | 60 | `abc69d61d0d3027092d8f691dea0c4e0081e2dca72958e621ad6c660cf99cfde` | `abc69d61d0d3027092d8f691dea0c4e0081e2dca72958e621ad6c660cf99cfde` | 일치 |
| Core UseCases | `Assets/_Game/Semari/Scripts/Core/UseCases/LevelSessionUseCase.cs` | 4,618 | `872aedccc6774831b62f7362fe795add839d15f7e5045d08a933d53129b1710a` | `872aedccc6774831b62f7362fe795add839d15f7e5045d08a933d53129b1710a` | 일치 |
| Core UseCases Meta | `Assets/_Game/Semari/Scripts/Core/UseCases/LevelSessionUseCase.cs.meta` | 60 | `bc6722a1980a0b6f4fdba9e6fe2d7d4992fbf471a8f0315209092cd207e645c8` | `bc6722a1980a0b6f4fdba9e6fe2d7d4992fbf471a8f0315209092cd207e645c8` | 일치 |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/AnimalCatalogTests.cs` | 4,337 | `be7f6dae09f82e4a74b10193004a7acf132c8e137321df92752138572f5275ff` | `be7f6dae09f82e4a74b10193004a7acf132c8e137321df92752138572f5275ff` | 일치 |
| EditMode Tests Meta | `Assets/_Game/Semari/Tests/EditMode/AnimalCatalogTests.cs.meta` | 60 | `a5b1c86e504efc2b908b39df81e269d410c19a6e47033a374bccbfea5220d7f8` | `a5b1c86e504efc2b908b39df81e269d410c19a6e47033a374bccbfea5220d7f8` | 일치 |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/LevelRulesTests.cs` | 12,783 | `446df5bfde99278f1cdbb37ab2c205d7c4e3e771f0f8d728105048077c4604be` | `446df5bfde99278f1cdbb37ab2c205d7c4e3e771f0f8d728105048077c4604be` | 일치 |
| EditMode Tests Meta | `Assets/_Game/Semari/Tests/EditMode/LevelRulesTests.cs.meta` | 60 | `0f9a02487f8d0385ba20a147dff05e5f996f976032116d46e21af85b1bcc0287` | `0f9a02487f8d0385ba20a147dff05e5f996f976032116d46e21af85b1bcc0287` | 일치 |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/LevelRosterTests.cs` | 5,619 | `5fb4a286e51d008227f77d7bb7318455319970472b23aac18dd742dd10a0feb1` | `5fb4a286e51d008227f77d7bb7318455319970472b23aac18dd742dd10a0feb1` | 일치 |
| EditMode Tests Meta | `Assets/_Game/Semari/Tests/EditMode/LevelRosterTests.cs.meta` | 60 | `6ff0f5791ca0c23d0374788f73ee1d66796fa2a20d2ac90189f5a53be0b0656a` | `6ff0f5791ca0c23d0374788f73ee1d66796fa2a20d2ac90189f5a53be0b0656a` | 일치 |
| EditMode Tests | `Assets/_Game/Semari/Tests/EditMode/LevelSessionUseCaseTests.cs` | 10,838 | `b6648fea71650c9199f4cea59d84e2e2d9c54b2e47973f6a8f1413c13d8464ca` | `b6648fea71650c9199f4cea59d84e2e2d9c54b2e47973f6a8f1413c13d8464ca` | 일치 |
| EditMode Tests Meta | `Assets/_Game/Semari/Tests/EditMode/LevelSessionUseCaseTests.cs.meta` | 60 | `0809d6ebe46b236f814fa434172e17aece60f4e40a1120578911eb1d2d0e8b4c` | `0809d6ebe46b236f814fa434172e17aece60f4e40a1120578911eb1d2d0e8b4c` | 일치 |
| EditMode Double | `Assets/_Game/Semari/Tests/EditMode/FakeLevelStatePort.cs` | 1,685 | `07b9636c6a492a8b9d722a036217226021211ba003da2e202fc5976ccd8fa7fd` | `07b9636c6a492a8b9d722a036217226021211ba003da2e202fc5976ccd8fa7fd` | 일치 |
| EditMode Double Meta | `Assets/_Game/Semari/Tests/EditMode/FakeLevelStatePort.cs.meta` | 60 | `8505e485e26d877d39f4dd209760e917ef9e0375021f3a69031ffd31f3a4d2b3` | `8505e485e26d877d39f4dd209760e917ef9e0375021f3a69031ffd31f3a4d2b3` | 일치 |
| N5a 구현 문서 | `docs/implementation/semari-p2p-n5a.md` | 21,073 | `5db50984bd20cb2c6002cc1408415c55379fb6a81b82dc204e79291957e79e07` | `5db50984bd20cb2c6002cc1408415c55379fb6a81b82dc204e79291957e79e07` | 일치 |

### 2.3 Unity 6000.3.26f1 임포트로 자연 생성된 신규 `.meta` 파일 (6개)

- N3a child worktree에서는 `.meta`를 수동 생성하지 않았으므로, 부모 통합 루트에서 `unity test`가 기동될 때 아래 폴더 1개 및 스크립트 5개의 `.meta`가 Unity AssetDatabase에 의해 자연 생성되었다(수동 `PluginImporter` 설정 0건).
- 참고로 N5a의 `.cs.meta` 9개는 `fileFormatVersion: 2`와 `guid`만 담은 최소 메타여서, Unity `6000.3.26f1`이 기존 GUID를 그대로 유지한 채 `MonoImporter` 기본 직렬화 필드를 채우지 않고도 정상 임포트·컴파일하여 바이트 변경이 발생하지 않았다.

| 구분 | 상대 경로 | Parent SHA-256 |
|---|---|---|
| 폴더 Meta | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native.meta` | `4b1ddcaa21d32b7fbdf88668b74fa8261ad34c5ee37887373adc369094287849` |
| 스크립트 Meta | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/RtcEventQueue.cs.meta` | `c6ed47e2f88336404fa5729585e9b010b0c5fa3946f50bc4ac9c7653d8233fc7` |
| 스크립트 Meta | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/LibDataChannelApi.cs.meta` | `23da296c0762daa6da8c7425d663bd55e24d5de61627d5294ff113b0eb2e98f3` |
| 스크립트 Meta | `Assets/_Game/Semari/Scripts/Adapters/P2P/Rtc/Native/NativeRtcDriver.cs.meta` | `45863aa5e3c92c96ce8e820a76d1cafdc1d50a7274ce96d6aacffce8af807bf1` |
| 테스트 Meta | `Assets/_Game/Semari/Tests/EditMode/P2P/NativeRtcContractTests.cs.meta` | `606efa7c6e43ff986efddd3e4f580a76096b0f1fa3e8ea3ccffe8c355c62bbd6` |
| 테스트 Meta | `Assets/_Game/Semari/Tests/EditMode/P2P/RtcEventQueueTests.cs.meta` | `e04f8258061822706df128217f2bb82b31b491ae62db2dcc875b53d9be1b270e` |

---

## 3. 입력 안정화 및 전후 Dirty / Manifest Provenance 기록

- **Git `HEAD`**: `e95fe3ad31c98a0e82ddbdeb02aea967774c6e92` (전후 불변)
- **`.git/index` 바이트 SHA-256**: `d36d4d0ab86bde2f277ac139297f303cc6f71ecfd0a4a8ee99ee8014a3eb7500` (전후 불변)
- **기준 Baseline 대조 (`/var/folders/j1/w44qzx8105d01qqnl20tcqkm0000gn/T/semari-p2p-n3-n7-untl_07_/baseline.json`)**:
  - 작업 착수 전 `git status --porcelain=v1 -z --untracked-files=all`로 수집한 960개 항목(`pre-integration-manifest.json`)이 기준 `baseline.json` 960개 항목과 경로·상태·SHA-256 전수 일치(차이 **0건**).
  - `unity test` 실행 직전(`pre-test-manifest.json`)과 실행 직후(`post-test-manifest.json`) 사이에는 N3a 신규 폴더·스크립트 `.meta` 6개가 자연 생성된 것 외에 기존 960개 항목 모두 바이트 변화 **0건**이었다.
- **Opus 동시 소유 문서 4경로 분리 기록 (`opus-concurrent-docs-manifest.json`)**:
  - `unity test` 완료 및 `post-test-manifest.json` 수집 이후, 병렬 문서 소유자인 Opus 레인이 허용된 문서 경로(`docs/architecture/semari-p2p-design.md`, `docs/architecture/semari-p2p-flow.mmd`, `docs/superpowers/plans/2026-10-31-semari-p2p-implementation.md`, `docs/implementation/semari-p2p-implementation.md`)를 동시 갱신하였다.
  - 해당 4경로를 제외한 나머지 956개 기존 사용자/선행 변경 항목과 모든 Unity 컴파일·자산 입력(`Assets/**`, `Packages/**`, `ProjectSettings/**`)은 `post-doc-manifest.json` 시점까지 바이트 변화 **0건**이다.
  - **증거 귀속 및 입력 안정화 미확정(`not_verified`) 경계 명시**:
    1. 이번 `unity test` 실행 중에 N3a 신규 폴더·스크립트 `.meta` 6개가 자연 생성되면서 실행 전(`pre-test-manifest.json`, `f0cc2574...`)과 실행 후(`post-test-manifest.json`, `27598c35...`)의 입력이 달라졌다.
    2. 따라서 검증 정책의 입력 안정화·증거 무효화 계약에 따라 **`97/97` 실행 결과와 로그·XML은 실제 실행 사실로 보존하되, 이를 `post-test-manifest.json`이나 이후 문서 변경이 반영된 revision에 대한 최종 `change_id` 권위 검증 완료로 추론·주장하지 않는다(최종 `change_id` 권위 검증은 아직 미확정 `not_verified` 상태)**.
    3. 지금 불필요한 재실행을 하지 않고, 후속 공유 Core 및 잔여 레인 반영 후 입력(`.meta` 포함)을 먼저 안정화·고정한 상태에서 관련 전체 테스트 1회 실행(N6/N7)으로 최종 안정 입력 기준 권위 증거를 확정한다.
- **단계별 Scratch Manifest 경로 및 해시**:
  - Scratch 디렉터리: `/Users/woodenshield/.gemini/antigravity-cli/brain/b44332c0-432c-4e15-af76-9cd23dc511ad/scratch/`
  1. `pre-integration-manifest.json` (반영 전): `960`개 항목 (`baseline.json`과 차이 0건)
  2. `copied-files-manifest.json` (복사한 25개 파일의 source/parent SHA-256 대조표)
  3. `pre-test-manifest.json` (25개 파일 복사 직후, `unity test` 실행 직전): `985`개 항목 (`960 + 25`), 정규화 Manifest SHA-256 = `f0cc257414b3a48d1ee79fcffbe017203f4422cd9fe0829c3cace5ea07f9596a`
  4. `post-test-manifest.json` (`unity test` 및 AssetDatabase 임포트 직후 — N3a 자연 생성 `.meta` 6개 반영, 기존 960개 항목 변화 0건; pre/post 입력 변화로 인해 최종 `change_id` 권위 검증은 미확정): `991`개 항목, 정규화 Manifest SHA-256 = `27598c35cceeb96e5d7d8b71243f6121a33e8688786cc2427c4fb228a03229d4`
  5. `opus-concurrent-docs-manifest.json` (Opus 동시 소유 문서 4경로의 `baseline`/`post-test`/`post-doc` 해시 분리 기록)
  6. `post-doc-manifest.json` (본 검증 보고서 작성 완료 후 스냅샷): `992`개 항목 (`991 + 본 보고서 1개`, 비-Opus 기존 956개 항목 및 `Assets/**`·`ProjectSettings/**`·`Packages/**` 변화 0건)

---

## 4. 실제 Unity 컴파일(`V-N1`) 및 EditMode 테스트(`V-N2`) 실행 증거

### 4.1 실행 명령 및 종료 상태

```bash
unity test '/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot' \
  --mode EditMode \
  --filter 'Semari.Tests.EditMode' \
  --output /tmp/semari-p2p-n3a-n5a-tests.xml \
  --editor-path '/Users/woodenshield/Desktop/UNITY/Editor/6000.3.26f1/Unity.app' \
  --timeout 240 \
  --format json
```

- **종료 코드**: `0` (`"success": true`, `"errors": []`, `"warnings": []`)
- **보존된 증거 파일 경로 및 SHA-256**:
  - NUnit XML 리포트: `/tmp/semari-p2p-n3a-n5a-tests.xml` (사본: `.../scratch/semari-p2p-n3a-n5a-tests.xml`)
  - CLI JSON 응답: `/tmp/semari-p2p-n3a-n5a-test-cli.json`
  - Unity Editor 전체 로그: `/tmp/semari-p2p-n3a-n5a-editor.log` (사본: `.../scratch/semari-p2p-n3a-n5a-editor.log`)

### 4.2 스크립트 컴파일 검증 (`V-N1`)

- Unity Bee/Tundra 빌드 로그 확인 결과:
  - `[1313/1333 0s] Csc Library/Bee/artifacts/1900b0aE.dag/Semari.Core.dll (+2 others)`
  - `[1317/1333 0s] Csc Library/Bee/artifacts/1900b0aE.dag/Semari.Presentation.dll (+2 others)`
  - `[1318/1333 0s] Csc Library/Bee/artifacts/1900b0aE.dag/Semari.Adapters.dll (+2 others)`
  - `[1325/1333 0s] Csc Library/Bee/artifacts/1900b0aE.dag/Semari.Tests.EditMode.dll (+2 others)`
  - `[1326/1333 0s] Csc Library/Bee/artifacts/1900b0aE.dag/Semari.Composition.dll (+2 others)`
  - `*** Tundra build success (1.40 seconds), 24 items updated, 1333 evaluated`
- `.rsp` 응답 파일(`Library/Bee/artifacts/1900b0aE.dag/Semari.{Core,Adapters,Tests.EditMode}.rsp`) 대조 결과:
  - N5a 신규 Core C# 4개(`AnimalCatalog.cs`, `LevelRoster.cs`, `LevelRules.cs`, `LevelSessionUseCase.cs`)가 `Semari.Core.rsp`에 포함됨.
  - N3a 신규 Adapters C# 3개(`RtcEventQueue.cs`, `LibDataChannelApi.cs`, `NativeRtcDriver.cs`)가 `Semari.Adapters.rsp`에 포함됨.
  - N3a 신규 테스트 2개(`NativeRtcContractTests.cs`, `RtcEventQueueTests.cs`) 및 N5a 신규 테스트·더블 5개(`AnimalCatalogTests.cs`, `FakeLevelStatePort.cs`, `LevelRosterTests.cs`, `LevelRulesTests.cs`, `LevelSessionUseCaseTests.cs`)가 `Semari.Tests.EditMode.rsp`에 포함됨.
- 컴파일 오류 및 경고 분류:
  - `error CS`: **0건**
  - 전체 프로젝트 `warning CS`: **0건**
  - Semari 관련 `warning CS`: **0건**

### 4.3 `Semari.Tests.EditMode` NUnit XML 테스트 결과 (`V-N2`)

- **선정 사유**: N3a(RTC 큐·네이티브 C ABI 계약)와 N5a(Core 레벨 규칙·카탈로그·Roster·UseCase)를 부모 루트에 최초 통합하면서 기존 로비·세션 계약 회귀와 N2 P2P 프로토콜·와이어 계층 상호작용을 한 번에 확인하기 위해 `Semari.Tests.EditMode` 어셈블리 필터만 지정하여 실행(타 제품 테스트 제외).
- **전체 집계**: `total="97"`, `passed="97"`, `failed="0"`, `inconclusive="0"`, `skipped="0"`, `result="Passed"`, `duration="0.0661483"`

| 범주 | 테스트 Fixture (`classname`) | 통과 / 전체 | 실패 | 비고 |
|---|---|---:|---:|---|
| 기존 로비·세션 회귀 | `Semari.Tests.EditMode.LobbyRosterTests` | 5 / 5 | 0 | 기존 로비 슬롯·준비·시작 규칙 |
| 기존 로비·세션 회귀 | `Semari.Tests.EditMode.LobbyRulesTests` | 9 / 9 | 0 | 로비 시작 가능 판정 |
| 기존 로비·세션 회귀 | `Semari.Tests.EditMode.LobbyUseCaseTests` | 8 / 8 | 0 | 로비 유즈케이스 |
| 기존 로비·세션 회귀 | `Semari.Tests.EditMode.SessionCoordinatorTests` | 5 / 5 | 0 | 세션 상태 전이 |
| 기존 로비·세션 회귀 | `Semari.Tests.EditMode.SessionUseCaseTests` | 6 / 6 | 0 | 방 생성·참가·이탈 유즈케이스 |
| N2 P2P Wire·Protocol | `Semari.Tests.EditMode.P2P.WireRoundTripTests` | 10 / 10 | 0 | 18종 DataChannel 메시지 + 5종 SignalCodec 골든 벡터 |
| N2 P2P Wire·Protocol | `Semari.Tests.EditMode.P2P.SequenceNumberTests` | 3 / 3 | 0 | `u16` wrap 및 채널별 시퀀스 |
| N2 P2P Wire·Protocol | `Semari.Tests.EditMode.P2P.InputSequencerTests` | 4 / 4 | 0 | 3프레임 중복 제거·누름 카운터·200ms 만료 |
| N2 P2P Wire·Protocol | `Semari.Tests.EditMode.P2P.PeerHandshakeTests` | 2 / 2 | 0 | Hello/Welcome/Reject 및 파싱 오류 윈도 |
| N2 P2P Wire·Protocol | `Semari.Tests.EditMode.P2P.LevelLoadBarrierTests` | 4 / 4 | 0 | 세대 발급·장벽·Phase 게이트 분리 |
| N2 P2P Wire·Protocol | `Semari.Tests.EditMode.P2P.HeartbeatMonitorTests` | 3 / 3 | 0 | `simTick` 정체·`visible=0`·레벨 전환 |
| N2 P2P Wire·Protocol | `Semari.Tests.EditMode.P2P.SignalDeduperTests` | 3 / 3 | 0 | `(attempt, seq)` 중복 제거·32 후보 버퍼 |
| **N3a Native RTC (신규 통합)** | `Semari.Tests.EditMode.P2P.RtcEventQueueTests` | **7 / 7** | 0 | 1024/1MiB 링 큐, FIFO, `state` 드롭 vs `ctrl` 실패 |
| **N3a Native RTC (신규 통합)** | `Semari.Tests.EditMode.P2P.NativeRtcContractTests` | **9 / 9** | 0 | 64-bit C ABI 구조체 크기/오프셋, DLL 부재 시 정직한 `-1`, quiescence, `GCHandle` 보존 |
| **N5a Core 레벨 (신규 통합)** | `Semari.Tests.EditMode.AnimalCatalogTests` | **5 / 5** | 0 | 동물 3종 등급(`1<2<3`) 및 미정의 열거형 거절 |
| **N5a Core 레벨 (신규 통합)** | `Semari.Tests.EditMode.LevelRulesTests` | **6 / 6** | 0 | 밀기·좁은 통로·탑승·열쇠·문·클리어 판정 |
| **N5a Core 레벨 (신규 통합)** | `Semari.Tests.EditMode.LevelRosterTests` | **3 / 3** | 0 | `InLevel` 3슬롯 배정 및 중복 스폰 방지 |
| **N5a Core 레벨 (신규 통합)** | `Semari.Tests.EditMode.LevelSessionUseCaseTests` | **5 / 5** | 0 | `InLevel` 유휴 게이트, `Restart`/`ReturnToRoom`/`LeaveAsync` |
| **합계** | **18개 Fixture** | **97 / 97** | **0** | **전수 통과** |

---

## 5. 미해결 오픈 위험, `not_run` 목록 및 후속 단계(N3b~N7)

### 5.1 메인 추가 검수 지적: N3a `NativeRtcDriver` `ctrl` Overflow 종단 신호 유실 Edge (미해결 — 후속 N3a 원 레인 수정 예정)

- **원인 (`msg_9771391356f3`)**:
  - `NativeRtcDriver.TryPollEvent`가 `m_eventQueue.TryConsumeCtrlOverflowPeer(out int overflowPeerId)`로 overflow 비트마스크를 소비한 뒤 `CloseAndRemovePeer(overflowPeerId)`와 `m_eventQueue.PurgePeer(overflowPeerId)`를 호출하고 이어서 `m_eventQueue.TryEnqueueTerminalPeerState(overflowPeerId, RtcPeerState.Failed)`를 호출하나 그 반환값(`bool`)을 검사하지 않는다.
  - 만약 **다른 피어들**의 `ctrl` 이벤트 1024개로 이벤트 큐가 가득 찬 상태에서 `overflowPeerId` 피어 자신의 큐 적재 항목이 0개이면, `PurgePeer(overflowPeerId)`를 수행해도 빈 슬롯이 생기지 않아 `TryEnqueueTerminalPeerState`가 `false`를 반환하며 해당 피어의 `PeerState(Failed)` 종단 이벤트가 유실된다.
- **처리 방침**:
  - 본 Task에서는 원작성자 C# 코드 임의 수정 금지 규칙에 따라 `NativeRtcDriver.cs`를 수정하지 않고 원본 해시 그대로 통합·검증하였다.
  - 따라서 현재 `97/97` 통과를 N3a 전 범위 완료로 간주하지 않으며, 후속 N3a 원 레인 수정에서 **한 번의 `TryPollEvent`당 pending overflow 첫 피어 1개만 꺼내 `close`/`purge`한 뒤 큐에 재적재하지 않고 즉시 `out ev`로 `PeerState(Failed)`를 반환**(다음 `TryPollEvent`에서 남은 overflow 피어를 순차 반환)하도록 수정하고 회귀 테스트를 추가할 예정이다.

### 5.2 미실행 검증 (`not_run`) 목록

| 검증 항목 | 상태 | 사유 |
|---|---|---|
| child worktree(`semari-p2p-n3a`, `semari-p2p-n5a`) 로컬 Unity 컴파일·테스트 | `not_run: version_mismatch` | child `ProjectVersion.txt = 6000.3.19f1` vs 확보 Editor `6000.3.26f1` |
| `V-N1` WebGL 타깃 스크립트 컴파일 (`-buildTarget WebGL`) | `not_run` | `N3b`(`BrowserRtcDriver` / `SemariRtc.jslib`) 현재 메인 리뷰 중으로 본 Task 반영 범위 외 |
| `V-N3` 네이티브 플러그인 바이너리(`datachannel.dll`, `libdatachannel.dylib`) 빌드·배치·`lipo -info` 및 실제 P/Invoke 로드 | `not_run` | `E-N1` 후속 범위이며 현재 네이티브 바이너리 미배치 (`CreatePeer_WhenNativeDllIsMissing_FailsHonestlyWithoutFakeConnectedEvent`로 DLL 부재 시 정직한 `-1` 반환만 확인) |
| `V-N4` WebGL `.jslib` 브리지 브라우저 검증 | `not_run` | `N3b` 미반영 및 WebGL 빌드 미요청 |
| `V-N5`~`V-N8` 3인 플랫폼 매트릭스·실접속·TURN relay·탭 비활성·성능 실측 | `not_run` | Photon Realtime AppId(`G-ACC`)·TURN(`G-RELAY`) 미설정, 네이티브 바이너리 부재, `N4`·`N5b`·`N5c`·`N6` 본 통합 미완료 |
| `V-N9` 하네스 정적 린트(`check-harness.sh`) 및 Player Build / 외부 CI | `not_run` | 현재 Task 검증 승인 범위 외 |

---

## 6. 완료 안내 및 하네스 핵심 규칙 준수

- **Inspector에서 연결해야 하는 `func_` 버튼 메서드**: 없음 (`N/A` — N3a/N5a 비-MonoBehaviour 계층)
- **새로 할당해야 하는 직렬화 필드**: 없음 (`N/A`)
- **이벤트 구독·해제 위치**: 없음 (`N/A` — `NativeRtcDriver`는 풀(`TryPollEvent`) 모델 및 `Dispose` 시 네이티브 핸들 정리 구조이며 Unity/C# 이벤트 구독을 추가하지 않음)
- **하네스 핵심 규칙 준수 여부**: `.agents/AGENTS.md` 전문 재독, `.agents/config/project-profile.conf`(`confirmation_status=pending`) 무변경 유지, `unity status --format json` 사전 확인 및 타 프로젝트(`Rabbit_Rush`) Editor 3개 격리 보존, Unity CLI(`unity test`) 단일 원칙 실행, Orca 오케스트레이션 채널 통신, 기준 `baseline.json`(960개) 대비 무관 파일 변경 0건 보존을 모두 준수함.
