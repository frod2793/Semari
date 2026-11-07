# Semari UI 기획서(261105) 런타임 게임 동작 독립 테스트 최종 실측 및 검토 보고서

- **검증 일시**: 2026-11-08 00:10:21 (KST) (러너 사전조건 결함 수정 후 독립 1회 전체 실행 완료)
- **테스터 역할**: 독립 테스터 (Antigravity Tester, 비구현자)
- **작성자**: 윤승종
- **테스트 대상 프로젝트**: `GW_Devpirot` (`E:\Unity_workSpace\Projects\GW_Devpirot`)
- **Unity Editor 환경**: Unity 6000.3.26f1, PID 49796, Port 7800, State: `ready`, Auto-Tick: `enabled`, 복원 씬: `TitleScene` (`isDirty: false`)
- **러너 스크립트 SHA-256**: `7F8CCC5CBE834D8FE524AFF70CB8AF27016B10E00DA607FD831291CC1E3D390C`
- **실행 래퍼**: `AgentScripts/RunSemariUiRuntimeAudit.ps1` (Identity-Gate, Scene-Gate 및 외부 `try/finally`를 통해 안전성 보강)
- **원시 영수증 기준 소요 시간**: `executeMs`: **18,209ms** (`script-run-raw.json` 기록 원시값)
- **기획서 원문 검토**: `E:/Documents/카카오톡 받은 파일/Semari_UI_261105.pdf` (5페이지 전체 직접 확인)
- **증거 디렉터리**: `docs/evidence/semari/ui-261105-antigravity-2026-11-07/`
- **원시 JSON 증거**: `docs/evidence/semari/ui-261105-antigravity-2026-11-07/runtime-test-results.json`
- **감사 영수증 폴더**: `docs/evidence/semari/ui-261105-antigravity-2026-11-07/audit-receipts-20261108-001015/`
- **모의 검증 영수증**: `docs/evidence/semari/ui-261105-antigravity-2026-11-07/audit-receipts-mock-20261108.json` (5/5 PASS)
- **토폴로지**: Host(Unity Editor PlayMode, Dog) + Client 1(In-process SDK Peer, Cat) + Client 2(In-process SDK Peer, Hamster). Signaling=Photon Realtime(kr), Transport=Native WebRTC Direct P2P Link
- **이전 실행 결과 대체 공지**: 이전 실행(6 PASS / 2 FAIL / 8 PARTIAL / 4 NOT_RUN)은 복구 맞교환(reverse swap) 후 도메인 규칙(`LobbyRoster.TryReplySwap` lines 360-361)에 의해 리셋된 호스트의 `IsReady`를 재설정하지 않았던 **테스트 러너의 사전조건 결함(missing-host-ready prerequisite defect)**으로 판명되어, 본 최종 1회 실측 결과로 전면 대체(Superseded)되었습니다.

---

## 1. 종합 실측 통계 및 커버리지 분류 (True Measurement Summary)

원시 결과 파일([`runtime-test-results.json`](file:///E:/Unity_workSpace/Projects/GW_Devpirot/docs/evidence/semari/ui-261105-antigravity-2026-11-07/runtime-test-results.json))에서 프로그래밍 방식으로 추출된 **러너 실측 상태(Runner Status)**와, 테스트 환경의 제약사항을 반영한 **리뷰 보정 커버리지(Reviewed Coverage)**를 명확히 구분하여 보고합니다:

### A. 러너 원시 실측 통계 (Raw Runner Status)
- **총 요구사항 ID**: 20건
- **PASS (실행된 assert 통과)**: **14건** (P1-01, P1-02, P1-03, P1-04, P1-05, P2-01, P2-02, P3-01, P3-02, P3-03, P3-04, P4-02, P5-01, P5-02)
- **FAIL (assert 불합격)**: **0건** (본 실행의 assert 검사 범위 내에서 실패 미관측)
- **PARTIAL (프로토콜/제약 부분 검증)**: **3건** (P1-06, P4-01, P5-03)
- **NOT_RUN (미실행 / 리소스 미확보)**: **3건** (P1-07, P3-05, P5-04)
- **추가 차원 (해상도 제약)**: 1280x720 캡처는 공식 GameView resize CLI 부재로 미실시(`NOT_RUN`), 실측 1920x1080만 유효 채택 (20개 요구사항 외의 추가 차원 분리).
- **전체 판정 (Overall Success)**: **`false` (PARTIAL 3건 및 NOT_RUN 3건 존재에 따른 엄격한 판정 원칙 준수)**

### B. 리뷰 보정 커버리지 통계 (Reviewed Coverage Classification)
- **PASS**: **12건** (P1-01, P1-03, P1-04, P1-05, P2-01, P2-02, P3-01, P3-02, P3-03, P4-02, P5-01, P5-02)
- **FAIL**: **0건**
- **PARTIAL (한계 보정 포함)**: **5건**
  * **P1-06**: 도움말/설정 팝업 및 블로커 통과, 클립보드 복사는 미측정(not run / unverified)
  * **P1-02**: 초기값 생성 및 원격 동기화 상태는 관측되었으나, 초기/수정 문자열이 동일하여 동적 변경(mutation) 동작이 엄밀히 분리 증명되지 않음
  * **P3-04**: `activeInHierarchy` assert는 통과했으나 실제 뷰포트 마스크 클리핑 노출 및 스크롤 콘텐츠 이동은 미검증
  * **P4-01**: 수동 peer 패킷으로 배리어 해제 관측 (실제 3인 독립 씬 로딩 아님)
  * **P5-03**: 로컬 4종 클릭 통과, 원격 수신자 관점의 이벤트 직접 수신은 미측정
- **NOT_RUN**: **3건** (P1-07, P3-05, P5-04 기획서 원본 그래픽 에셋 미확보)

---

## 2. 실측의 범위 및 테스트 커버리지 한계 (Coverage Limitations)

본 테스트 결과는 실행된 assertion 범위 내에서 실패가 관측되지 않았음(no failures in assertions exercised)을 증명할 뿐이며, 제품의 모든 로직이 결함 없이 완벽함을 보증하는 것은 아닙니다. 다음과 같은 명확한 테스트 환경적 한계가 존재합니다:

1. **테스트 환경 제약**:
   - 1개의 렌더링 Unity Editor(호스트)와 동일 프로세스 메모리 내에서 동작하는 2개의 In-process SDK peer(Client 1, Client 2)로 구성된 환경에서 측정되었습니다.
   - 3개의 독립 실행형 게임 클라이언트(Standalone Player)가 각자 독립된 프로세스에서 렌더링되고 동기화되는 환경이 아닙니다.
2. **독립 게스트 씬/이동 미검증**:
   - 호스트의 씬 전환 및 로컬 플레이어 시점 전환은 검증되었으나, 게스트(Client 1, Client 2)의 실제 씬 렌더링, 위치 동기화 및 물리 이동은 검증되지 않았습니다.
3. **P4-01 프로토콜 배리어 수동 패킷 관측**:
   - Client 1과 Client 2의 SceneReady 신호는 실제 씬 로딩 완료가 아닌 러너의 수동 메서드 호출(`ReportSceneStatus`)을 통해 전달되었으므로 프로토콜 배리어 동작에 한정된 `PARTIAL` 검증입니다.
4. **P1-02 닉네임 수정 동작 검증의 한계**:
   - 본 실행에서 `initialNick`과 `updatedNick`이 둘 다 '용감한사자'로 관측되었습니다. 이는 초기값 생성 및 원격 동기화 상태는 확인되었으나, 다른 문자열에서 '용감한사자'로 실제로 변경되는 동적 수정(mutation) 동작 자체가 엄밀히 분리 증명된 것은 아닙니다.
5. **P3-04 스크롤 뷰포트 클리핑 검토 판정**:
   - 러너의 assert는 `rows[6].gameObject.activeInHierarchy`를 확인하여 7번째 행이 활성 상태임을 검증(PASS)했으나, 이것이 7번째 행이 실제 뷰포트 마스크 영역 내에 시각적으로 노출되었는지, 또는 스크롤 이동이 실제 뷰포트 내부 콘텐츠 위치를 변경시켰는지를 물리적으로 보증하지는 못합니다 (리뷰 관점에서의 클리핑 한계 존재).
6. **미검증 항목 (Pending)**:
   - P1-06 클립보드 실제 복사(미측정), 1280x720 해상도 전환(CLI 미지원), 기획서 원본 그래픽 에셋(P1-07, P3-05, P5-04 미확보), 원격 피어 관점에서의 이모지 이벤트 직접 수신(P5-03)은 검증되지 않았습니다.

---

## 3. 20개 요구사항별 상세 결과표

| 번호 | 요구사항 항목 | 러너 실측 | 리뷰 판정 | 실측 해상도 | 증거 파일 | 실측 내용 및 한계 명시 |
| :--- | :--- | :---: | :---: | :---: | :--- | :--- |
| **P1-01** | 방 코드 없이 진입 시 6자리 새 방 자동 생성 | **PASS** | **PASS** | 1920x1080 | `p1-lobby-1920.png` | 호스트가 6자리 새 방(`SEMARI`, LocalActor=1) 생성 및 Photon InRoom 상태 확인. |
| **P1-02** | 닉네임 자동 생성 및 본인 수정 동기화 | **PASS** | **PARTIAL** | 1920x1080 | `p1-nickname-sync.png` | 닉네임 자동 생성 및 Client 1 원격 세션 스냅샷 동기화 확인. (단, 본 실행에서 초기/수정 텍스트가 동일하여 실제 동적 변경 검증 한계 존재) |
| **P1-03** | 입장 순서대로 동물 캐릭터 자동 배정 | **PASS** | **PASS** | 1920x1080 | `p1-lobby-1920.png` | 동료 2명의 실제 SDK 참가로 3개 슬롯 점유 및 입장 순서대로 Slot0=Dog, Slot1=Cat, Slot2=Hamster 자동 배정 assert 통과. |
| **P1-04** | 본인 동물 '나', 타 플레이어 '교환' 버튼, READY 표시 | **PASS** | **PASS** | 1920x1080 | `p1-nickname-sync.png` | 본인 동물 `[나]` 배지, 타 플레이어 `[교환]` 버튼 노출, 준비 완료 클릭 시 `READY` 배지 노출 assert 통과. |
| **P1-05** | 3인 준비 완료 시 스테이지 선택 화면 전환 | **PASS** | **PASS** | 1920x1080 | `p3-stage-selection-1920.png` | 호스트 및 동료 2명의 3인 전원 준비 완료(`IsReady=true`) 수렴 후, `StageSelectionView` 활성화 및 `LobbyStage.StageSelection` 자동 전환 assert 통과. |
| **P1-06** | 도움말/설정 모달 및 방 코드 표시/복사 | **PARTIAL** | **PARTIAL** | 1920x1080 | `p1-lobby-1920.png` | 도움말/설정 패널 열기/닫기/RaycastTarget 배경 블로커, 방 코드(`SEMARI`) 렌더링 assert 통과. (클립보드 복사는 미측정) |
| **P1-07** | 기획서 1p 원본 그래픽 리소스 적용 | **NOT_RUN** | **NOT_RUN** | 1920x1080 | `p1-lobby-1920.png` | 기획서 1p 원본 상용 일러스트 에셋 미확보 상태로 색상 도형/텍스트 placeholder 유지 (NOT_RUN). |
| **P2-01** | 역할 교환 수신 팝업 및 맞교환 | **PASS** | **PASS** | 1920x1080 | `p2-swap-prompt-1920.png` | Client 1의 실제 교환 신청 수신 시 호스트 `m_swapPanel` 팝업 표시 및 `m_swapAcceptButton`('네') 클릭 시 **Slot0=Cat, Slot1=Dog 맞교환 완료 및 롤백 확인**. |
| **P2-02** | 역할 교환 신청 발신 시 대기 팝업 및 응답 닫힘 | **PASS** | **PASS** | 1920x1080 | `p2-swap-wait-1920.png` | 호스트의 교환 신청 발신 시 `대답을 기다리는 중...` 대기 팝업 표시 및 상대(Client 1)의 `ReplySwap(false)` 거절 응답 수신 시 팝업 닫힘 assert 통과. |
| **P3-01** | 선택 스테이지 동물 아이콘 표시 및 우측 정렬 | **PASS** | **PASS** | 1920x1080 | `p3-stage-selection-1920.png` | 불일치 투표(2인 투표, 1인 미투표) 시 로딩 미진입(True), 1번 스테이지 카드 내 Dog=Active, Cat=Active, Hamster=Inactive 아이콘 노출 및 우측 정렬(`catX > dogX`, True) assert 통과. |
| **P3-02** | 클리어 기록 스테이지 좌측 상단 별표(★) 표시 | **PASS** | **PASS** | 1920x1080 | `p3-stage-selection-1920.png` | 1번 스테이지 클리어 데이터 기록 시 `m_stars[0]` 활성화 및 2번 미클리어 `m_stars[1]` 비활성화 실제 assert 통과 후 PlayerPrefs 안전 원복 완료. |
| **P3-03** | 3인 동일 스테이지 투표 시 로딩 자동 전환 | **PASS** | **PASS** | 1920x1080 | `p4-loading-barrier-1920.png` | Client 2의 1번 스테이지 투표로 3인 만장일치 성립 즉시 로딩 화면(`LoadingOverlayView`) 자동 전환 assert 통과. |
| **P3-04** | 스테이지 전시 7개 목록 생성 및 스크롤 지원 | **PASS** | **PARTIAL** | 1920x1080 | `p3-stage-selection-1920.png` | `ScrollRect` 존재 확인, 7개 스테이지 행(`m_rows.Count == 7`) 생성 확인, 스크롤 이동 시 7번째 행 activeInHierarchy 통과. (단, 실제 뷰포트 마스크 클리핑 및 가시성 변화는 미검증) |
| **P3-05** | 기획서 3p 원본 스테이지 그래픽 적용 | **NOT_RUN** | **NOT_RUN** | 1920x1080 | `p3-stage-selection-1920.png` | 기획서 원본 스테이지 카드/별 그래픽 리소스 미확보 상태 (NOT_RUN). |
| **P4-01** | 로딩 화면 동기화 배리어 (전원 로드 시 인게임) | **PARTIAL** | **PARTIAL** | 1920x1080 | `p4-loading-barrier-1920.png` | 수동 peer 패킷으로 SceneReady 순차 전달 시 호스트 씬 전환(`Semari_Level01`) 및 2인 대기 관측, 3인 완료 후 오버레이 숨김 관측 (수동 peer 패킷 프로토콜 관측이며 독립 3클라이언트 씬 렌더링 아님). |
| **P4-02** | 불투명 로딩 패널, 로딩 바, 준비 현황(N/3) | **PASS** | **PASS** | 1920x1080 | `p4-loading-barrier-1920.png` | 만장일치 투표 직후 불투명 로딩 패널 활성화(`m_panel.activeSelf == true`) 및 준비 상태 텍스트(`플레이어 준비 0/3` 등) 정상 렌더링 assert 통과. |
| **P5-01** | 1인칭 초상 노출, 3인칭 전환 시 초상 숨김 | **PASS** | **PASS** | 1920x1080 | `p5-ingame-firstperson-1920.png`<br>`p5-ingame-thirdperson-1920.png` | 1인칭 버튼 클릭 시 `LocalFollowCamera.Mode == FirstPerson` 및 초상화 노출(`m_firstPersonPortrait.activeSelf == true`), 3인칭 전환 시 `Mode == ThirdPerson` 및 초상화 비노출 assert 통과. |
| **P5-02** | 상단 중앙 스테이지 제목 및 힌트 텍스트 상시 노출 | **PASS** | **PASS** | 1920x1080 | `p5-emoji-received.png` | `LevelHudView` 상단 중앙 스테이지 제목 및 목표 텍스트(`햄스터와 상자: 상자 > 고양이 > 햄스터 > 열쇠 > 출구`)가 상시 노출됨을 실제 assert로 확인. |
| **P5-03** | 이모지 카드 4종 반복 사용 및 P2P 실시간 공유 | **PARTIAL** | **PARTIAL** | 1920x1080 | `p5-emoji-received.png` | 이모지 4종 2회 순차 클릭(총 8회 인터랙션) 정상 동작 확인. 단, 단일 프로세스 환경에서 원격 피어가 이모지 이벤트를 직접 수신한 것을 관측하지 못했으므로 엄격한 규칙에 따라 **PARTIAL** 유지. |
| **P5-04** | 기획서 5p 원본 인게임 카드/힌트 백판 그래픽 | **NOT_RUN** | **NOT_RUN** | 1920x1080 | `p5-emoji-received.png` | 기획서 5p 원본 인게임 UI 그래픽 리소스 미확보 상태 (NOT_RUN). |

---

## 4. 실행 래퍼(`RunSemariUiRuntimeAudit.ps1`) 안전성 강화 및 Mock 검증 보고

재사용 안전성을 확보하기 위해 실행 래퍼 스크립트에 엄격한 안전성 개선을 적용하고 격리된 Mock 검증을 수행하였습니다:

### A. 수술적 안전성 개선 내용
1. **`Invoke-UnityCmd` 오류 감지 엄격화**:
   - `ExpectJson=$true`일 때 stdout이 비어있거나 `ConvertFrom-Json` 실패 시 즉시 예외(`throw`) 발생 (더 이상 경고만 띄우고 성공으로 통과시키지 않음).
   - JSON 결과에서 `success == false` 또는 `errors.Count > 0` 또는 `errorMessage` 존재 시 즉시 예외 발생.
   - 원시 stdout/stderr 및 `$StepName-parsed.json`은 디스크에 온전히 보존.
2. **ProjectVersion 및 Canonical 물리 경로 exact match**:
   - `ProjectSettings/ProjectVersion.txt`에서 버전을 추출하지 못하면 건너뛰지 않고 즉시 예외 발생.
   - `unity status --json`에서 canonical 물리 경로(`E:\Unity_workSpace\Projects\GW_Devpirot`) exact match 필터링 및 단일 인스턴스 검증 (부재 또는 다중 중복 시 즉시 중단).
   - 타겟팅된 `command editor status`의 `projectPath`, `unityVersion` exact match 및 `ready`, `compiling == false`, `playMode == stopped` 필수 필드 검증.
3. **Scene Gate: 단일 씬, Untitled 거부, dirty 거부**:
   - `command scene list_open` 결과 열린 씬이 정확히 1개가 아니면(다중 씬 열림) 변형 전 즉시 거부(`throw`).
   - 열린 씬이 dirty하거나 경로가 비어있거나 untitled이면 변형 전 즉시 거부(`throw`).
   - 단일 clean 씬 경로를 `$originalScenePath`에 저장.
4. **조건부 `finally` 및 복원 실패 마킹**:
   - 게이트를 통과하여 변형이 시작된 경우(`$mutationBegun == true`)에만 PlayMode 중지 및 씬 복원을 수행.
   - 복원 실패가 발생하면 `$cleanupErrors`를 수집하여 래퍼 최종 실행을 명백한 실패로 마킹(`throw`).
   - 에디터 강제 종료는 절대 수행하지 않음.
5. **`set_auto_tick`에 `--json` 추가 및 응답 검증**.

### B. 유한 격리 Mock 검증 결과 (`audit-receipts-mock-20261108.json`)
실제 에디터를 변경하지 않고 독립 모의 테스트를 통해 5개 핵심 안전 로직을 100% 검증 완료하였습니다:
- **Case 1 (Malformed JSON)**: `ExpectJson=$true`에서 유효하지 않은 JSON 수신 시 예외 발생 확인 (PASS).
- **Case 2 (Native exit 0 with JSON success=false)**: 프로세스 정상 종료코드 0이지만 `success: false` 반환 시 예외 발생 확인 (PASS).
- **Case 3 (Wrong target project / version)**: canonical root 또는 unityVersion 불일치 시 게이트 차단 확인 (PASS).
- **Case 4 (Multi-scene or dirty scene)**: 다중 씬 열림 또는 dirty 씬 감지 시 변형 전 즉시 차단(Abort before mutation) 확인 (PASS).
- **Case 5 (Valid clean scene fixture)**: 단일 clean 씬 fixture에서 게이트 정상 통과 및 mutation 플래그 활성화 확인 (PASS).
- *런타임 재실행 여부*: 본 안전성 강화 작업은 정적 코드 개선 및 mock 영수증으로 검증되었으며, 지침에 따라 **실제 런타임 게임 감사는 재실행하지 않았음(Runtime Unexercised)**을 명시합니다.

---

## 5. 실제 3인 게임 클라이언트 검증을 위한 구체적 차기 계획 (Concrete Next-Step Plan)

In-process SDK 피어 한계를 넘어 3개의 독립 실행형 게임 클라이언트 환경에서 UI 동기화를 최종 검증하기 위한 구체적인 검토 계획입니다:

### A. 기존 Development Player 조사 결과
- **조사 결과**: **명시적 부재 (Explicit Absent)**
- **조사 근거**: 프로젝트 작업공간 내 `Builds/` 디렉터리 및 사전 빌드된 `*.exe` 실행 파일 부재, `com.unity.multiplayer.playmode` 미설치.

### B. 사전 빌드 게이트 ([`.agents/docs/coding-standards/core/unity-validation.md`](file:///E:/Unity_workSpace/Projects/GW_Devpirot/.agents/docs/coding-standards/core/unity-validation.md) 제약 준수)
Player Build는 사용자의 별도 명시적 요청이 있을 때만 1회 수행 가능하며, 다음 사전 게이트가 충족되어야 합니다:
> 1. 마일스톤 계획 선언: `milestone_id`, `target_platform`, `build_authority` (`local` 또는 `unity_ci`) 선언 필수.
> 2. `coverage_status=confirmed`: `Assets/_Game` 전체 프로젝트 소유 모듈/상호작용 인벤토리 확정 필수.
> 3. Compile, 전체 Unit 테스트, 전체 Integration 테스트가 모두 `passed`여야 함.
> 4. 자동화 대상, 모듈 결과 또는 상호작용 결과가 `failed`, `missing`, `not_run` 중 하나라도 있으면 Player Build 차단.

- **현재 누락된 전제조건 (Missing Prerequisites)**:
  * 마일스톤 계획 및 `coverage_status=confirmed` 인벤토리 미선언.
  * 전체 Unit/Integration 테스트 자동화 통과 증거 미확보.
  * 사용자의 명시적인 Player Build 실행 권한 부여 부재.
  * **판정**: 현재 시점에서는 사전 빌드 게이트가 충족되지 않았으므로 **"빌드 준비 완료(ready to build)" 상태가 아니며**, 본 작업에서는 빌드를 수행하지 않습니다.

### C. 향후 승인 시 구체적 실행 명세 (Plan Specification)
1. **정확한 CLI 빌드 명령 문법 (CLI Discovery 완료)**:
   ```sh
   unity build --target StandaloneWindows64 --output-path Builds/Semari-Dev-Win64/GW_Devpirot.exe
   ```
2. **실행 토폴로지**:
   - Host: 상주 Unity Editor (PID 49796, Port 7800, PlayMode)
   - Client 1: 독립 실행 파일 `Builds/Semari-Dev-Win64/GW_Devpirot.exe -logfile Logs/player1.log` (고유 PID 1)
   - Client 2: 독립 실행 파일 `Builds/Semari-Dev-Win64/GW_Devpirot.exe -logfile Logs/player2.log` (고유 PID 2)
3. **방 조인 및 통신 경로**:
   - 호스트가 자동 생성한 6자리 방 코드를 커맨드라인 인자 또는 런타임 IPC/클립보드를 통해 Player 1 및 Player 2에 전달하여 InRoom 진입.
4. **영수증 수집 기준 (Evidence Criteria)**:
   - 게스트 관점 씬 로딩 완료 및 `SceneReady` 수신 로그.
   - 플레이어 물리 이동 동기화 수신 영수증.
   - Client 1/2 관점에서의 원격 이모지 수신 이벤트(`EmojiEvent`) 로그 영수증.
   - 독립 카메라 뷰포트 캡처 스크린샷.
5. **프로세스 격리 및 정리 (Cleanup Policy)**:
   - 테스트 시작 시 생성된 Player 프로세스 PID(Client 1, Client 2)만을 추적하여 테스트 종료 시 안전 종료.
   - 상주 Host Editor는 프로세스를 강제 종료하지 않고 PlayMode 종료 및 TitleScene 복원만 수행.

---

## 6. 결론

본 보고서는 러너 원시 실측 상태(14 PASS / 0 FAIL / 3 PARTIAL / 3 NOT_RUN)와 리뷰 보정 커버리지(12 PASS / 0 FAIL / 5 PARTIAL / 3 NOT_RUN)를 명확히 분리하여 객관성을 확보하였습니다.
또한 재사용을 위한 래퍼 스크립트(`RunSemariUiRuntimeAudit.ps1`)의 오류 처리 및 게이트 안전성을 수술적으로 보강하고 5개 mock 테스트를 통해 검증을 마쳤으며, 향후 실제 3인 게임 클라이언트 테스트를 위한 구체적 실행 계획과 사전 빌드 게이트 요건을 명확히 수립하였습니다.
