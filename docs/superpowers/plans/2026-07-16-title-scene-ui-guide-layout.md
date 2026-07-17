# Title Scene UI Guide Layout Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 제공된 UI 적용 가이드에 맞춰 TitleScene의 기존 로비 기능을 보존하면서 제주돌담 폰트와 신규 스프라이트를 1차 배치한다.

**Architecture:** 네트워크, MVVM, 버튼 이벤트 코드는 수정하지 않는다. `TitleScene.unity`, `RoomList.prefab`, `Player_Text (TMP).prefab`의 uGUI/TMP 직렬화 상태만 변경하고, 가이드에 없는 인벤토리·인게임 이미지는 배치하지 않는다.

**Tech Stack:** Unity 6000.3.16f1, uGUI, TextMeshPro, Unity MCP HTTP

---

### Task 1: 현재 상태와 에셋 확인

**Files:**
- Verify: `Assets/_Game/Scenes/TitleScene.unity`
- Verify: `Assets/_Game/Art_2D/1x/Asset 20-8.png`
- Verify: `Assets/_Game/Art_2D/1x/Asset 21-8.png`
- Verify: `Assets/_Game/Art_2D/1x/Asset 22-8.png`
- Verify: `Assets/_Game/Art_2D/Fonts/EF_jejudoldam SDF.asset`

- [ ] Unity MCP가 `GW_Devpirot`와 `TitleScene`을 가리키는지 확인한다.
- [ ] 기존 임시 오브젝트 `LoadingStateIcon`, `BackIcon`, `PromptIcon`의 참조를 확인한다.
- [ ] 씬과 프리팹의 기존 사용자 변경 범위를 기록한다.

### Task 2: 메인 메뉴 스타일 적용

**Files:**
- Modify: `Assets/_Game/Scenes/TitleScene.unity`

- [ ] `Play_Btn`, `Setting_Btn`, `Exit_Btn` 라벨을 각각 `게임 시작`, `환경설정`, `나가기`로 설정한다.
- [ ] 세 라벨에 `EF_jejudoldam SDF`를 적용하고 기준 크기를 80으로 설정한다.
- [ ] 기본 색상을 흰색, Highlighted/Selected 색상을 `#EE486A`, Pressed 색상을 노란 계열로 설정한다.
- [ ] 버튼 클릭 이벤트와 기존 직렬화 참조가 유지되는지 확인한다.

### Task 3: 버튼·뒤로가기·로딩 교정

**Files:**
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
- Modify: `Assets/_Game/Prefabs/RoomList.prefab`

- [ ] 일반 로비 액션 버튼에 `Asset 22-8` 남색 버튼 박스를 적용한다.
- [ ] 방 목록 닫기, 방 생성 취소, 비밀번호 취소 버튼은 기존 보조 `BackIcon`을 제거하고 `Asset 21-8` 자체를 버튼 그래픽으로 사용한다.
- [ ] `LoadingStateIcon`의 `Asset 25-8`을 `Asset 20-8`로 교체하고 정사각형 비율로 배치한다.
- [ ] `PromptIcon`의 `Asset 24-8` 배치는 유지한다.
- [ ] `RoomList.prefab` 루트에 잘못 적용된 `Asset 22-8` 배경을 제거한다.

### Task 4: 대기실 목록 1차 스타일 정리

**Files:**
- Modify: `Assets/_Game/Prefabs/Player_Text (TMP).prefab`

- [ ] 플레이어 목록 텍스트에 `EF_jejudoldam SDF`를 적용한다.
- [ ] 글자색을 `#1E1C4C`로 설정하고 기존 닉네임·준비 상태 문자열 바인딩을 유지한다.
- [ ] 카드 원본 스프라이트가 없는 상태이므로 플레이어 항목 구조와 View 코드는 변경하지 않는다.

### Task 5: 검증

**Files:**
- Verify: `Assets/_Game/Scenes/TitleScene.unity`
- Verify: `Assets/_Game/Prefabs/RoomList.prefab`
- Verify: `Assets/_Game/Prefabs/Player_Text (TMP).prefab`

- [ ] 각 패널을 임시 활성화해 Game View에서 겹침과 비율을 확인한다.
- [ ] 미리보기 후 TitleScene 초기 활성 상태로 복구하고 저장한다.
- [ ] 스프라이트와 TMP 폰트 GUID 참조를 다시 읽어 확인한다.
- [ ] Unity 콘솔 오류와 경고를 확인한다.
- [ ] `git diff --check`와 변경 파일 범위를 확인한다.
