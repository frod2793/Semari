# 인게임 기능 UI 레이아웃 조정 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 영상 기준으로 배치된 인게임 HUD 안에서 기존 기능 UI를 겹침 없이 읽고 조작할 수 있도록 조정한다.

**Architecture:** 기존 `View → ViewModel → Model` 흐름과 단일 `InGameHUDView`를 유지한다. Unity MCP로 씬과 UI 프리팹의 RectTransform·표현 속성만 수정하며 데이터 계약과 첫 등장 DOTween Sequence는 변경하지 않는다.

**Tech Stack:** Unity 6000.3.19f1, uGUI, TextMeshPro, DOTween, VContainer, Unity MCP

## Global Constraints

- `InGameHUDView`의 등장 시작 시각, 지속시간, 오프셋 및 DOTween Sequence를 수정하지 않는다.
- Pause 및 Settings 화면을 수정하지 않는다.
- ViewModel, Model 및 네트워크 권위 규칙을 수정하지 않는다.
- 별도 HUD 또는 별도 Canvas를 추가하지 않는다.
- 테스트, Unity 컴파일 및 Play Mode 검증은 사용자의 별도 요청 전까지 실행하지 않는다.
- 기존 더티 파일과 임시 목업 프리팹을 수정하거나 스테이징하지 않는다.

---

### Task 1: 기능 UI 직렬화 기준선 고정

**Files:**
- Inspect: `Assets/_Game/Scenes/GameScene.unity`
- Inspect: `Assets/_Game/Prefabs/Slot Prefab.prefab`
- Inspect: `Assets/_Game/Resources/UI/BagCapacityIndicator.prefab`

**Interfaces:**
- Consumes: 현재 `InGameHUDView`, `InventoryUI`, `InteractionUI`, `MissionUIView` 직렬화 참조
- Produces: 변경 대상 RectTransform 및 Image/TMP 컴포넌트의 instance ID 목록

- [ ] **Step 1: Unity MCP의 editor state에서 `GameScene` 활성 상태와 편집 가능 상태를 확인한다.**
- [ ] **Step 2: Canvas, InGameHUD, InteractionPanel_text, MissionUIViewPanel, InventoryPanel 계층을 읽는다.**
- [ ] **Step 3: `InGameHUDView` 등장 연출 참조가 연결된 7개 RectTransform을 변경 금지 목록으로 기록한다.**
- [ ] **Step 4: 기능 UI의 자식 RectTransform, TMP, Image와 Raycast 설정만 변경 대상으로 확정한다.**

### Task 2: HUD 동적 텍스트와 최근 이모지 정렬

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Modify only if scene properties are insufficient: `Assets/_Game/Prefabs/UI/EmojiFeedEntry.prefab`

**Interfaces:**
- Consumes: `InGameHUDView.HandleClueChanged`, `HandleWalletChanged`, `HandleClockChanged`, `HandleEmojiFeedChanged`
- Produces: 목업 패널 내부에 정렬된 단서·소지금·시계·최근 이모지 표시

- [ ] **Step 1: ClueText의 여백, 정렬, 자동 크기 제한을 553×162 단서 패널 안에 맞춘다.**
- [ ] **Step 2: WalletText를 159×75 영역 중앙에 두고 `$`+정수 문자열이 잘리지 않게 한다.**
- [ ] **Step 3: ClockText와 DynamicClockMask를 336×144 시계 내부에서 동일 중심에 맞춘다.**
- [ ] **Step 4: EmojiFeedContent와 DynamicEmojiMask를 378×153 내부에 맞추고 동적 엔트리를 최상위 형제로 유지한다.**
- [ ] **Step 5: 변경 후 `m_clueText`, `m_walletText`, `m_clockText`, `m_emojiFeedEntries` 참조가 그대로인지 다시 읽는다.**

### Task 3: 미니맵·가방·크로스헤어 정렬

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Modify only if sizing requires it: `Assets/_Game/Resources/UI/BagCapacityIndicator.prefab`

**Interfaces:**
- Consumes: `HandleMinimapFrameChanged`, `HandleEmojiMapWorldChanged`, `HandleBagChanged`
- Produces: 목업 경계 안의 실제 지도·마커, 독립된 가방 표시, 중앙 크로스헤어

- [ ] **Step 1: MinimapViewport를 311×277 패널 내부에 맞추고 RectMask2D를 유지한다.**
- [ ] **Step 2: MinimapContent, map image, player markers, exit marker, emoji marker 참조를 유지한다.**
- [ ] **Step 3: BagPanel을 좌하단에서 InventoryPanel과 겹치지 않는 위치와 크기로 조정한다.**
- [ ] **Step 4: BagCapacityIndicator의 fill/frame가 BagPanel 내부에서 잘리지 않도록 크기를 맞춘다.**
- [ ] **Step 5: Crosshair의 중심 anchor와 상호작용 상태 Image 참조를 유지한다.**

### Task 4: 핫바 기능 레이어 정렬

**Files:**
- Modify: `Assets/_Game/Prefabs/Slot Prefab.prefab`
- Modify: `Assets/_Game/Scenes/GameScene.unity`
- Modify only if necessary: `Assets/_Game/Scripts/06_UI/InGame/InventorySlotUI.cs`

**Interfaces:**
- Consumes: `InventorySlotUI.UpdateSlot`, `ClearSlot`, `SetSelected`, `InventoryUI.OnSlotClicked`
- Produces: 6개 목업 슬롯 안에 아이콘·수량·선택 표시가 정렬된 클릭 가능한 핫바

- [ ] **Step 1: Slot Prefab의 icon Image를 각 슬라이스 중앙의 안전 영역에 맞춘다.**
- [ ] **Step 2: 수량 TMP를 슬롯 우하단에 배치하고 한 자리·두 자리 수량이 잘리지 않게 한다.**
- [ ] **Step 3: Selectable과 SelectionOverlay가 원본 Sprite 크기를 유지하고 버튼보다 뒤에서 렌더링되게 한다.**
- [ ] **Step 4: Slot Parent의 6개 슬롯이 865×144 영역 안에서 원본 비율로 정렬되는지 직렬화 값으로 확인한다.**
- [ ] **Step 5: Button raycast와 `OnSlotClicked` 연결을 유지한다.**

### Task 5: 상호작용과 미션 UI 배치

**Files:**
- Modify: `Assets/_Game/Scenes/GameScene.unity`

**Interfaces:**
- Consumes: `InteractionUI`의 prompt/hold progress/hold target 바인딩과 `MissionUIView`의 기존 표시 이벤트
- Produces: 핫바를 가리지 않는 상호작용 프롬프트와 HUD 주요 영역을 가리지 않는 미션 패널

- [ ] **Step 1: InteractionPanel_text를 화면 중앙 하단의 핫바 위에 배치한다.**
- [ ] **Step 2: HoldProgressFill과 HoldTargetText를 프롬프트 안에서 겹치지 않게 정렬한다.**
- [ ] **Step 3: InteractionUI CanvasGroup과 자식 Image의 raycast 차단을 비활성 상태로 유지한다.**
- [ ] **Step 4: MissionUIViewPanel을 단서·시계·미니맵과 겹치지 않는 화면 영역에 배치한다.**
- [ ] **Step 5: 비활성 Pause/Settings/Test UI는 수정되지 않았는지 확인한다.**

### Task 6: 저장·정적 검수·작업 커밋

**Files:**
- Modify: 위 작업에서 실제 변경된 파일만

**Interfaces:**
- Consumes: Task 1~5의 씬 및 프리팹 변경
- Produces: 첫 등장 연출을 보존한 기능 UI 조정 커밋

- [ ] **Step 1: Unity MCP로 GameScene과 변경된 프리팹을 저장한다.**
- [ ] **Step 2: MCP AssetDatabase refresh를 compile 요청 없이 실행한다.**
- [ ] **Step 3: diff에서 `InGameHUDView.cs` 등장 연출 영역이 변경되지 않았음을 확인한다.**
- [ ] **Step 4: 서브에이전트가 직렬화 참조, raycast, HUD 중복 및 범위 오염을 읽기 전용으로 검수한다.**
- [ ] **Step 5: 사용자가 요청한 경우에만 컴파일·Play Mode·시각 테스트를 실행한다.**
- [ ] **Step 6: 명시적 allowlist만 스테이징하고 별도 기능 커밋을 생성한다.**
