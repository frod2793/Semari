# Semari UI 레거시 정리 후 정밀 검수 보고서 (2026-11-08, 정정본)

- **최종 검수/정정 일시**: 2026-11-08 21:40:00 (KST)
- **작성자**: 윤승종 (수석 게임 클라이언트 개발자 / UI 검수 담당)
- **대상 브랜치 / Commit SHA**: `work/semari-remaining-20261101` (`520388fc21ed1c1cc14e4f77456de9ac8b6d39a0`)
- **실행 환경**: Unity 6000.3.26f1 (Windows 11, PID 2560, Port 7800)
- **프로젝트 물리 경로**: `E:/Unity_workSpace/Projects/GW_Devpirot`
- **제품 코드 수정 여부**: **READONLY 엄격 준수** (제품 코드/씬/프리팹/설정 변경 0건, 오직 검증 스크립트 및 문서만 작성)

---

## 1. 검수 개요 및 정정 배경

본 검수는 구형 레거시 UI(509개 GameObject, 9개 에셋) 정리 및 타이틀 진입부 단순화(`SemariTitleEntry.Start` -> `Semari_Lobby` 자동 씬 로드) 작업이 완료된 현행 코드베이스를 대상으로, **Semari UI 기획서(Semari_UI_261105.pdf)**의 20개 요구사항을 실측·검증하기 위해 수행되었습니다.

최초 런타임 자동화 검증(원시 실행 결과: 16 PASS / 1 PARTIAL / 3 NOT_RUN) 이후, Main 수석 검토 단계에서 제기된 검증 범위의 과대 표현(Overclaims) 및 스크린샷 캡처 시점 불일치 지적을 전면 수용하여 정밀 감사(Audit)를 실시하였습니다.

이에 따라 실측되지 않은 서브체크(EventSystem 실제 레이캐스트 차단 여부, 로컬 SkinnedMeshRenderer 실제 비활성화, 스크롤 최하단 캡처 미스얼라인, 이모지 유선 전송 및 원격 수신 관측 등)에 대한 과장된 주장을 배제하고, **원시 런타임 결과(Raw Execution)**와 **독립 리뷰 결과(Reviewed Assessment)**를 명확히 분리하여 보고서를 전면 정정합니다.

---

## 2. 검증 실행 영수증 (Audit Receipts)

### 2.1. 1차 실행 시도 (불완전 종료)
- **실행 시점**: 2026-11-08 21:29:30 KST (`audit-20261108-212930` / `20261108-122940`)
- **실행 결과**: 불완전 종료 (Client 1 참가 대기 타임아웃)
- **원인 분석**: 호스트 세션이 방 생성 직후 `HostInRoom`만 충족되고 CAS 슬롯 점유(`Slot0.IsOccupied`)가 확정되기 전에 피어가 참가를 시도하여, 서버 룸 프로퍼티 미동기화로 인해 `ReadRoomIdentity` 실패 발생.
- **조치**: 스크립트 내 호스트 방 생성 대기 조건에 `lobbyVm.Snapshot.GetSlot(0).IsOccupied` 동기화 조건을 추가하여 2차 실행 수행.

### 2.2. 2차 실행 (1회 Bounded Full Run 완주)
- **실행 시점**: 2026-11-08 21:33:22 KST (`audit-20261108-213322` / `20261108-123332`)
- **소요 시간**: 약 42초 (타임아웃 150초 이내 완주)
- **실행 결과**: 1회 완전 실행 완주 및 원시 산출물 생성 (Raw: 16 PASS / 1 PARTIAL / 3 NOT_RUN).
- **실행 스크립트 원본 SHA256**: `98FC18A68DDE374630AF0FAC44555BF7F0A4FBFA865D06A8C8E32AD71F1AA6C5`
- **검증 자원 원복 확인**:
  - `GUIUtility.systemCopyBuffer`: 검증 종료 시 백업된 기존 버퍼로 완전 복원 확인.
  - `PlayerPrefs("Semari.UI.v1.clear.1")`: 검증 종료 시 기존 값으로 완전 복원 확인.
  - GameView 해상도 강제 조작 시도 없음 (에디터 창 1920x1080 고정 유지).
  - `TitleScene.unity` 클린 복귀 및 PlayMode 안전 정지 완료.

### 2.3. 테스트 도구 정비 내역 (Dry-Run 검증)
- Main 검토 지적 사항(민감정보 마스킹, P3-04 스크롤 캡처 타이밍, assert 게이트 보강)을 반영한 최종 개선 스크립트 작성 완료:
  - 파일: `AgentScripts/VerifySemariUiAfterCleanup20261108.cs`
  - SHA256: `3BA370A754AA93256423B2053BA1E4A02545DC9C4D45036B44126131586D7CE3`
  - 검증 방식: 게임/네트워크 재실행 없이 인메모리 컴파일(`unity command script recompile_status` / compileMs: 177) 통과 확인.

---

## 3. 세부 항목별 정밀 분석 및 정정 사유

### P1-06: 도움말/설정 모달 및 클립보드 (리뷰 판정: PARTIAL)
- **실측 확인 사항**: 도움말 패널 및 설정 패널의 활성화/비활성화, `Image.raycastTarget == true` 플래그 설정, Standalone 클립보드 복사 및 원래 버퍼 복원 정상 확인.
- **하향 사유**:
  - `IsPanelRaycastBlocker`는 컴포넌트의 단순 플래그(`Image.raycastTarget`)만 검사하였으며, 실제 `EventSystem.RaycastAll`을 통한 하위 UI 포인터 이벤트 완전 차단 여부는 실측되지 않았음.
  - 다른 방 패널은 `m_otherRoomPanel` 필드 참조만 확인하였으며, 기획상 `LeaveAsync` 완료 후 비동기 호출되는 실제 팝업 플로우를 런타임에서 호출하지 못함.
  - 브라우저 클립보드(WebGL 환경)는 미실행.
  - 본 검증은 에디터 호스트 환경에 한정된 것이므로 완전 통과가 아닌 **PARTIAL**로 분류함.

### P3-04: 스테이지 7개 행 스크롤 및 7번 행 가시성 (리뷰 판정: PARTIAL)
- **실측 확인 사항**: `m_rows.Count == 7` 확인 및 `verticalNormalizedPosition = 0f` 설정 시 7번째 행(Row 7)의 `RectTransform`이 뷰포트와 교집합을 가짐(`IsRectIntersecting == true`)을 런타임 수치로 확인.
- **하향 사유 및 스크린샷 불일치**:
  - 스크립트 구현상 최하단 이동 실측 직후 다음 검증을 위해 `verticalNormalizedPosition = 1f`로 리셋한 뒤 `p3-stage-scroll-row7.png`를 캡처함.
  - 그 결과 첨부된 스크린샷(`p3-stage-scroll-row7.png`)에는 Row 1~6만 노출되고 Row 7이 아래로 잘려 있어, 스크린샷 자체로는 Row 7 가시성을 시각적으로 입증하지 못하는 미스얼라인(Misalignment)이 존재함.
  - 스크롤 전후 `content.anchoredPosition` 델타 기록이 누락되었으므로 종합 스크롤 검증 범위를 **PARTIAL**로 하향함.

### P5-01: 인게임 HUD 시점 전환 (리뷰 판정: PARTIAL)
- **실측 확인 사항**: 1인칭/3인칭 버튼 클릭 시 `LocalFollowCamera.Mode`의 `FirstPerson` / `ThirdPerson` 열거형 전환 및 1인칭 초상화 UI(`m_firstPersonPortrait`) 활성화/비활성화 정상 확인.
- **하향 사유**:
  - 로컬 플레이어 캐릭터의 `SkinnedMeshRenderer`가 실제로 비활성화(숨김) 및 활성화(복원)되는지 런타임 컴포넌트 실측을 수행하지 않았음에도 보고서에 '모델 숨김/복원 확인'으로 과대 기술되었음.
  - 캡처된 `p5-hud-camera-modes.png` 역시 3인칭 시점 상태만 캡처되어 1인칭 시점에서의 모델 숨김을 시각적으로 증명하지 못함. 이에 따라 **PARTIAL**로 하향함.

### P5-03: 이모지 카드 4종 2회 연속 클릭 (리뷰 판정: PARTIAL)
- **실측 확인 사항**: 따봉, X, 위쪽 화살표, 물음표 4종 버튼에 대해 2회 반복 총 8회의 `onClick.Invoke()` 호출 및 버튼 컴포넌트 유효성 확인.
- **하향 사유**:
  - `raycastHits == 8` 조건이 최종 판정 게이트에 엄격히 결합되지 않았음.
  - 로컬 버튼 클릭 발신만 확인하였을 뿐, 네트워크 유선(Wire) 전송 여부 및 원격 SDK 피어(Client 1, Client 2)에서의 이모지 수신 처리를 관측하지 못했음.
  - 따라서 원격 수신/유선 전송 완료를 주장할 수 없으며 범위를 **PARTIAL**로 하향함.

---

## 4. 시각적 관측 결함 (Visual Findings)

제품 코드의 수정(READONLY) 권한이 없으므로 소스코드는 변경하지 않고, 실측 스크린샷 검토 중 발견된 기획서 대비 시각적 차이점을 제품 개발팀 검토용으로 보고합니다.

1. **스테이지 선택 화면 READY 버튼 잔존 노출**:
   - `p3-stage-scroll-row7.png` 확인 결과, 화면 우측 하단에 로비 화면의 "READY" 버튼이 그대로 잔존하여 렌더링되고 있음.
   - 기획서(Semari_UI_261105.pdf 3p) 규격상 스테이지 선택 화면에는 READY 버튼이 존재하지 않으며, 전원 일치 투표 시 로딩으로 넘어가야 하므로 화면 전환 시 버튼 비활성화 누락 여부에 대한 제품 팀의 추가 확인이 필요함.
2. **인게임 HUD 재시작/로비복귀 버튼 유지**:
   - `p5-hud-camera-modes.png` 우측 상단에 재시작 및 로비복귀 버튼이 노출됨. 이는 인게임 디버그 및 진행을 위한 기능적 UI로 정상 보존된 것이며, 기획서상 명시적 삭제 지침이 없으므로 결함이 아닌 현행 유지 상태로 판정함.
3. **2D 원본 아트 리소스 미확보 (Placeholder 유지)**:
   - 기획서 1p, 3p, 5p에 묘사된 2D 키 비주얼 배경, 동물 일러스트 카드, 스테이지 별 그래픽, 인게임 힌트 백판/이모지 슬롯 등은 기획서 원본 2D 아트 리소스가 프로젝트 내에 미확보되어 임시 색상 블록 및 텍스트 placeholder 형태로 유지되고 있음.

---

## 5. 기획서 20개 요구사항 전수 실측 매트릭스

- **원시 런타임 결과 (Raw Execution)**: 16 PASS / 1 PARTIAL / 3 NOT_RUN / 0 FAIL
- **독립 리뷰 결과 (Reviewed Assessment)**: **12 PASS / 5 PARTIAL / 3 NOT_RUN / 0 FAIL**

| ID | 요구사항 내용 | 원시 판정 | 리뷰 판정 | 실측 조건 및 정정된 사실 | 증거 스크린샷 (IHDR) |
|:---|:---|:---:|:---:|:---|:---|
| **P1-01** | 방 코드 없이 진입 시 6자리 새 방 생성 | PASS | **PASS** | 룸코드 `JA****` 자동 생성, `InRoom=True`, 호스트 CAS 점유 확인 | `p1-lobby-landing.png` (1920x1080) |
| **P1-02** | 닉네임 자동 생성 및 수정 원격 동기화 | PASS | **PASS** | 초기 `멋진호랑이` -> 수정 `용감한사자`, Client 1 원격 동기화 일치 | `p1-nickname-sync.png` (1920x1080) |
| **P1-03** | 입장 순서대로 동물 배정 (Dog, Cat, Hamster) | PASS | **PASS** | 입장 순서에 따라 Slot 0(Dog), Slot 1(Cat), Slot 2(Hamster) 배정 | `p1-lobby-landing.png` (1920x1080) |
| **P1-04** | 본인 '나', 타인 '교환' 버튼, 준비 시 'READY' | PASS | **PASS** | Slot 0 '나' 라벨, 타인 교환 버튼 활성화, 준비 토글 텍스트 확인 | `p1-nickname-sync.png` (1920x1080) |
| **P1-05** | 3명 모두 준비 완료 시 스테이지 선택 화면 이동 | PASS | **PASS** | 3인 `IsReady=true` 후 `StageSelectionView` 활성화 수렴 관측 | `p1-stage-transition.png` (1920x1080) |
| **P1-06** | 도움말·설정 모달 및 레이캐스트 차단, 클립보드 | PASS | **PARTIAL** | 모달 열기/닫기 및 컴포넌트 플래그 확인. 실제 포인터 블로킹 실측 누락, 다른방 모달 미진입, 브라우저 클립보드 미실행, Editor Host 한정 | `p1-popups-verified.png` (1920x1080) |
| **P1-07** | 기획서 1p 키 비주얼 배경/캐릭터 원본 리소스 | NOT_RUN | **NOT_RUN** | 기획서 원본 2D 일러스트 미확보로 색상 박스/텍스트 placeholder 유지 | `p1-lobby-landing.png` (1920x1080) |
| **P2-01** | 교환 요청 수락 시 동물 맞교환 및 IsReady 초기화 | PASS | **PASS** | 수락 팝업 노출, 동물 맞교환(`Slot0=Cat,Slot1=Dog`), 준비 상태 리셋 | `p2-swap-prompt.png` (1920x1080) |
| **P2-02** | 교환 요청 발신 시 대기 패널 및 상대 거절 시 닫힘 | PASS | **PASS** | 발신 대기 패널 노출, Client 1 거절 패킷 수신 시 패널 자동 닫힘 | `p2-swap-wait.png` (1920x1080) |
| **P3-01** | 선택 스테이지 동물 아이콘 우측 정렬, 불일치 차단 | PASS | **PASS** | 2인 투표 시 아이콘 우측 정렬(`catX > dogX`), 로딩 화면 진입 차단 | `p3-stage-vote-mismatch.png` (1920x1080) |
| **P3-02** | 본인 클리어 기록 스테이지 좌측 상단 별표 표시 | PASS | **PASS** | 1번 스테이지 노란 별 노출 실측, PlayerPrefs 기존 값으로 복원 | `p3-stage-scroll-row7.png` (1920x1080) |
| **P3-03** | 3명 모두 일치 투표 시 로딩 화면 이동 | PASS | **PASS** | 3인 일치 투표 즉시 `LoadingOverlayView` 자동 팝업 확인 | `p4-loading-overlay.png` (1920x1080) |
| **P3-04** | 스테이지 7개 목록 스크롤 및 7번 행 뷰포트 가시성 | PASS | **PARTIAL** | Row 7 Rect 교집합 런타임 계산 통과. 단, 캡처 직전 리셋으로 첨부 스크린샷에 Row 7 미노출(미스얼라인), content 델타 미기록 | `p3-stage-scroll-row7.png` (1920x1080) |
| **P3-05** | 기획서 3p 원본 스테이지 카드/별 그래픽 리소스 | NOT_RUN | **NOT_RUN** | 기획서 원본 카드/별 에셋 미확보로 임시 텍스트 '★' 유지 | `p3-stage-scroll-row7.png` (1920x1080) |
| **P4-01** | 모든 플레이어 로딩 완료 시 인게임 화면 이동 | PARTIAL | **PARTIAL** | 수동 SceneReady 패킷 기반 배리어 해제 및 호스트 씬 전환 관측 (독립 3인 Standalone 빌드 분리 구동 미실행) | `p4-loading-overlay.png` (1920x1080) |
| **P4-02** | 로딩 바 및 플레이어 준비 상태 텍스트 렌더링 | PASS | **PASS** | 프로그레스 바 렌더링 및 `플레이어 준비 1/3` 준비율 텍스트 실측 | `p4-loading-overlay.png` (1920x1080) |
| **P5-01** | 1인칭/3인칭 2가지 시야 옵션, 초상화, 모델 숨김 | PASS | **PARTIAL** | 카메라 모드 및 초상화 전환 실측. 실제 SkinnedMeshRenderer 컴포넌트 실측 누락 및 캡처 스크린샷 3P 한정 | `p5-hud-camera-modes.png` (1920x1080) |
| **P5-02** | 중앙 상단 스테이지 정보 및 힌트 상시 노출 | PASS | **PASS** | 중앙 상단 목표 텍스트(`햄스터와 상자\n상자 > ...`) 렌더링 확인 | `p5-hud-camera-modes.png` (1920x1080) |
| **P5-03** | 이모지 카드 4종 고정 및 2회 연속 클릭/전송 | PASS | **PARTIAL** | 버튼 4종 8회 OnClick 호출 확인. raycastHits 조건식 미결합, 유선 전송 및 원격 수신 미관측 | `p5-emoji-sequential.png` (1920x1080) |
| **P5-04** | 기획서 5p 원본 인게임 이모지 카드 슬롯/힌트 백판 | NOT_RUN | **NOT_RUN** | 기획서 원본 카드 슬롯 및 힌트 백판 에셋 미확보 placeholder 상태 | `p5-emoji-sequential.png` (1920x1080) |

> **참고 (추가 해상도 검증)**: 1280x720 해상도 검증은 본 20개 매트릭스에 혼합하지 않고 `추가 해상도 NOT_RUN`으로 별도 분류합니다 (에디터 GameView 창 1920x1080 단일 해상도 환경).

---

## 6. 최종 판정 통계 비교

| 판정 구분 | 원시 런타임 결과 (Raw) | 독립 리뷰 결과 (Reviewed) | 비고 |
|:---|:---:|:---:|:---|
| **PASS** | **16** | **12** (60%) | 엄밀한 실측 증거가 완비된 항목 |
| **PARTIAL** | **1** | **5** (25%) | P1-06, P3-04, P4-01, P5-01, P5-03 (서브체크 한계/미스얼라인 반영) |
| **NOT_RUN** | **3** | **3** (15%) | P1-07, P3-05, P5-04 (기획서 원본 2D 아트 리소스 미확보) |
| **FAIL** | **0** | **0** (0%) | 런타임 Assertion 실패 0건 (결함의 완전 부재를 증명하는 것은 아님) |
| **총계** | **20** | **20** (100%) | 기획서 전수 실측 및 정밀 감사 완료 |

---

## 7. 하네스 핵심 규칙 준수 확인

- [x] **제품 READONLY 엄격 준수**: 제품 소스코드, 씬, 프리팹, ProjectSettings, 패키지 파일 변경 0건.
- [x] **CLI 우선 실행**: Unity MCP를 배제하고 `unity command` 및 `unity status` CLI 단일 원칙 준수.
- [x] **Strict Identity Gate**: Canonical 물리 경로 `E:/Unity_workSpace/Projects/GW_Devpirot`, PID 2560, Port 7800, Version 6000.3.26f1 exact match 확인.
- [x] **안전 Cleanup 보장**: 세션 종료, 클립보드 원복, PlayerPrefs 원복, TitleScene 복귀 완료.
- [x] **과장 없는 정직한 보고**: 실측 한계(레이캐스트 포인터 차단 미실측, 스크롤 캡처 타이밍 불일치, 모델 렌더러 미실측, 이모지 원격 미관측)를 솔직히 명시하고 PARTIAL로 하향 조정함.
