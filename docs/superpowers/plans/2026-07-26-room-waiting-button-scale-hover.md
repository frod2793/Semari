# Room Waiting Button Scale Hover Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 룸 대기 화면의 세 버튼이 색상 변경 없이 스케일만 트위닝하도록 수정한다.

**Architecture:** 기존 공통 `ButtonHoverEffect`에 기본값 호환이 유지되는 연출 모드를 추가한다. `TitleScene`의 룸 대기 화면 세 버튼만 `ScaleOnly`로 지정해 다른 화면의 버튼 연출에는 영향을 주지 않는다.

**Tech Stack:** Unity 6000.3.19f1, C#, uGUI, DOTween

## Global Constraints

- 대상은 `Leave`, `Ready(Join)`, `Start(Go)` 버튼 세 개다.
- 기본 모드는 기존 스케일·색상 연출을 유지한다.
- `ScaleOnly`는 Unity `Color Tint`, 배경 오버레이, 텍스트 색상 Tween을 사용하지 않는다.
- 호버 배율은 `1.06`, 지속 시간은 `0.12`초다.
- 사용자 요청에 따라 자동 테스트, 하네스 검사, PlayMode, 런타임 시각 검증과 Player Build를 생략한다.
- Unity 스크립트 컴파일 완료 후 Console 컴파일 오류만 확인한다.

---

### Task 1: 룸 대기 버튼에 스케일 전용 호버 적용

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Common/ButtonHoverEffect.cs`
- Modify: `Assets/_Game/Scenes/TitleScene.unity`

**Interfaces:**
- Consumes: 기존 `ButtonHoverEffect`의 포인터·선택 이벤트와 DOTween 수명 관리
- Produces: `ButtonHoverEffectMode.ScaleAndColor`, `ButtonHoverEffectMode.ScaleOnly`

- [ ] **Step 1: 연출 모드 추가**

`ButtonHoverEffectMode` 열거형을 추가한다. `ScaleAndColor = 0`으로 선언해 기존 씬의 미직렬화 상태가 현재 동작을 유지하게 하고, `ScaleOnly = 1`을 추가한다. `ButtonHoverEffect`에는 `m_effectMode` 직렬화 필드를 추가한다.

- [ ] **Step 2: 스케일 전용 분기 구현**

`Awake`에서 버튼의 `transition`을 `None`으로 설정한다. `ScaleAndColor`일 때만 기존 오버레이를 준비하고 라벨을 탐색한다. `RefreshState`, `ApplyImmediate`, `KillTweens`의 스케일 처리는 공통으로 유지하고, 배경·텍스트 색상 처리는 `ScaleAndColor`일 때만 실행한다.

- [ ] **Step 3: 룸 대기 버튼 세 개의 씬 직렬화 값 변경**

`TitleScene`에서 `RoomWaitingPanelView`가 참조하는 `Leave_Button`, `Ready_Button`, 시작 버튼의 `ButtonHoverEffect`에 `m_effectMode: 1`을 저장한다. 다른 `ButtonHoverEffect`에는 값을 추가하지 않는다.

- [ ] **Step 4: 변경 범위 정적 확인**

Run:

```bash
git diff --check -- Assets/_Game/Scripts/06_UI/Common/ButtonHoverEffect.cs Assets/_Game/Scenes/TitleScene.unity
git diff --stat
```

Expected: 공백 오류가 없고 변경 파일이 위 두 파일과 계획 문서로 제한된다.

- [ ] **Step 5: Unity 컴파일 오류 확인**

Unity MCP에서 이 워크트리 프로젝트 인스턴스를 선택하고 스크립트 재컴파일이 끝날 때까지 기다린다. Console의 `Error` 항목을 읽어 새 컴파일 오류가 없는지 확인한다. 테스트와 런타임 검증은 실행하지 않는다.

- [ ] **Step 6: 구현 커밋**

```bash
git add Assets/_Game/Scripts/06_UI/Common/ButtonHoverEffect.cs Assets/_Game/Scenes/TitleScene.unity
git commit -m "수정: 룸 대기 버튼 호버를 스케일 트윈으로 변경"
```
