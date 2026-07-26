# 라운드 결과 패널 Resources 재구성 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 합성 목업 PNG를 사용하는 기존 결과 패널을 제거하고 `Demo_TemporaryUIAndMockups/Resources`의 개별 리소스로 성공·실패 패널을 조립하며, 화면에 활성화되는 모든 버튼을 기존 네트워크 로비 복귀 경로에 연결한다.

**Architecture:** 기존 `GameManager`와 `RoundResultViewModel`의 종료 상태·로비 요청 흐름은 유지한다. `RoundResultView`는 결과별 배경 선택과 `Back`/`Go` 버튼의 단일 로비 이벤트만 담당하고, 카드·금액·버튼의 실제 배치는 `GameScene`의 `ResultAspectFrame` 아래 독립된 UGUI 오브젝트로 구성한다.

**Tech Stack:** Unity `6000.3.19f1`, C#, Fusion, VContainer, DOTween, UGUI, TextMeshPro, Unity MCP

## Global Constraints

- 작업 위치는 `/Users/woodenshield/Desktop/UNITY/1._Projects/GW_Devpirot/.worktrees/round-result-panels-plan`, 브랜치는 `codex/round-result-panels-plan`이다.
- Unity 대상은 exact `round-result-panels-plan@88e89a8ff5731b90`, 물리 `projectRoot`는 위 worktree 경로, `ready_for_tools=true`여야 한다.
- Unity 씬과 직렬화 참조는 Unity MCP로만 수정하고 씬 YAML을 직접 편집하지 않는다.
- `Mockup_Success.png`와 `Mockup_Arrest.png`는 참고 자료일 뿐 런타임 Sprite로 참조하지 않는다.
- 실제 패널은 `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources` 아래 리소스만 사용한다.
- 성공 배경은 `Background_2.png`, 실패 배경은 `Background_3.png`를 사용한다.
- 성공 화면의 `Back Container.png`와 `Go Container.png` 버튼은 모두 기존 `GameManager.RequestReturnToLobby()`로 연결한다.
- 실패 화면에서는 `Back Container.png` 버튼만 표시하고 같은 로비 복귀 경로를 사용한다.
- 네 번째 전용 카드가 없으므로 `Nickname 3 Container.png`를 네 번째 슬롯에 임시 재사용한다.
- 실제 닉네임·캐릭터·획득 금액 데이터 바인딩, 다음 스테이지 진행, 신규 아트 제작은 범위 밖이다.
- 기존 성공 `2.03초`, 실패 `4.03초` 인트로와 종료 상태 네트워크 입력 차단을 유지한다.
- 관련 없는 dirty 파일은 수정·정리·스테이징하지 않는다.
- 하네스 린트, EditMode·PlayMode 테스트, 런타임·시각 검증, Player Build와 외부 CI는 `not_run`이다. 대상 Unity C# 컴파일과 Console Error 확인만 수행한다.

---

## 파일 구조

### 수정

- `Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs`
  - 성공 화면의 두 버튼을 같은 로비 이벤트에 연결하고 첫 클릭 시 두 버튼을 함께 잠근다.
  - 실패 화면에서는 `Go` 버튼을 숨긴다.
  - 배경 Sprite 필드가 합성 목업이 아닌 성공·실패 배경 리소스를 받도록 의미를 명확히 한다.
- `Assets/_Game/Scenes/GameScene.unity`
  - `ResultAspectFrame` 아래 결과 배경, 4개 카드, 4개 금액, 결과 제목, `Back` 및 `Go` 버튼을 독립 UI로 조립한다.
  - `RoundResultView` 직렬화 참조를 `Resources` Sprite와 실제 Button에 연결한다.

### 유지

- `Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs`
  - 두 버튼이 공유하는 `OnLobbyRequested`를 기존 `GameManager.RequestReturnToLobby()`로 전달하므로 수정하지 않는다.
- `Assets/_Game/Scripts/01_Managers/GameManager.cs`
  - 기존 명시적 로비 복귀와 네트워크 권한 경로를 그대로 사용한다.
- `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
  - `GameState.Ending` 입력 차단을 그대로 유지한다.

## Task 1: 결과 View의 두 버튼 로비 계약 정리

**Files:**

- Modify: `Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs`

**Interfaces:**

- Consumes: `Button m_lobbyButton`, `Button m_nextStageButton`
- Consumes: `TMP_Text m_resultTitle`
- Produces: `public event Action OnLobbyRequested`
- Produces: `public void func_OnLobbyClicked()`
- Preserves: `public void Play(RoundObjectivePhase phase)`

- [ ] **Step 1: 버튼 리스너를 같은 콜백으로 통합**

`BindButtonEvents()`와 `UnbindButtonEvents()`에서 두 버튼 모두 `func_OnLobbyClicked`를 사용한다. 씬의 영구 `OnClick`은 비워 둔다.

```csharp
private void BindButtonEvents()
{
    m_lobbyButton?.onClick.AddListener(func_OnLobbyClicked);
    m_nextStageButton?.onClick.AddListener(func_OnLobbyClicked);
}

private void UnbindButtonEvents()
{
    m_lobbyButton?.onClick.RemoveListener(func_OnLobbyClicked);
    m_nextStageButton?.onClick.RemoveListener(func_OnLobbyClicked);
}
```

- [ ] **Step 2: 최초 클릭에서 두 버튼을 함께 잠금**

기존 `m_hasRequestedLobby` 단일 실행 가드를 유지하고 최초 요청에서 두 버튼 모두 비활성화한다.

```csharp
public void func_OnLobbyClicked()
{
    if (m_hasRequestedLobby)
    {
        return;
    }

    m_hasRequestedLobby = true;
    SetResultButtonsInteractable(false);
    OnLobbyRequested?.Invoke();
}

private void SetResultButtonsInteractable(bool interactable)
{
    if (m_lobbyButton != null)
    {
        m_lobbyButton.interactable = interactable;
    }

    if (m_nextStageButton != null)
    {
        m_nextStageButton.interactable = interactable;
    }
}
```

- [ ] **Step 3: 성공·실패별 버튼 표시 상태 적용**

성공은 두 버튼을 표시하고 모두 활성화한다. 실패는 로비 버튼만 표시·활성화하고 `Go` 버튼을 숨긴다.

```csharp
bool showGoButton = isSuccess;
m_lobbyButton.gameObject.SetActive(true);
m_lobbyButton.interactable = true;
m_nextStageButton.gameObject.SetActive(showGoButton);
m_nextStageButton.interactable = showGoButton;
```

- [ ] **Step 4: 배경 필드 의미를 Resources 배경으로 제한**

기존 성공·실패 Sprite 선택 구조는 유지하되 Tooltip 또는 XML 문서에 각각 `Background_2.png`, `Background_3.png` 전용임을 명시한다. 합성 목업 이름이나 목업 직접 사용을 암시하는 주석은 제거한다.

- [ ] **Step 5: 최종 패널 제목 참조 추가**

인트로 텍스트는 결과 패널 전환 시 비활성화되므로 최종 패널 전용 제목을 직렬화하고 결과 프리셋 적용 시 함께 갱신한다. `ValidateReferences()`에서 필수 참조로 검사한다.

```csharp
[SerializeField] private TMP_Text m_resultTitle;

private void ApplyOutcomeText(bool isSuccess)
{
    string title = isSuccess ? "탈출 성공!" : "GAME OVER...";
    m_outcomeText.text = title;
    m_resultTitle.text = title;
}
```

- [ ] **Step 6: 대상 Unity에서 컴파일 확인**

Unity MCP로 `refresh_unity(scope="all", compile="request", mode="force", wait_for_ready=true)`를 호출하고 `editor/state`가 `isCompiling=false`, `ready_for_tools=true`가 될 때까지 확인한다. `read_console(types=["error"])` 결과는 0건이어야 한다. 테스트, PlayMode와 Build는 실행하지 않는다.

- [ ] **Step 7: 명시적 파일 커밋**

```bash
git add -- Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs
git commit -m "수정: 결과 버튼 로비 복귀 동작 통합"
```

## Task 2: GameScene 결과 패널을 Resources UI로 재구성

**Files:**

- Modify: `Assets/_Game/Scenes/GameScene.unity`

**Interfaces:**

- Consumes: Task 1의 `RoundResultView` 직렬화 필드와 버튼 콜백
- Produces: `ResultAspectFrame/ResultBackground`
- Produces: `ResultAspectFrame/PlayerCards/PlayerCard1..4`
- Produces: `ResultAspectFrame/RewardAmounts/Reward1..4`
- Produces: `ResultAspectFrame/ResultTitle`
- Produces: `ResultAspectFrame/LobbyButton`
- Produces: `ResultAspectFrame/GoButton`

- [ ] **Step 1: Unity MCP 대상 신원 확인**

순서대로 `mcpforunity://custom-tools`, `mcpforunity://instances`, `set_active_instance("round-result-panels-plan@88e89a8ff5731b90")`, `mcpforunity://project/info`, `mcpforunity://editor/state`를 확인한다. exact 신원이 아니거나 `ready_for_tools=false`이면 씬을 수정하지 않는다.

- [ ] **Step 2: 목업 Sprite 참조 제거**

`RoundResultView`의 성공·실패 Sprite에 다음 리소스를 연결한다.

```text
Success: Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Background_2.png
Arrest:  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Background_3.png
```

`ResultBackground` Image는 Aspect Frame 전체를 채우고 Preserve Aspect를 사용한다. `Mockup_Success.png`와 `Mockup_Arrest.png` GUID가 `GameScene.unity`에 남지 않아야 한다.

- [ ] **Step 3: 플레이어 카드 4개를 독립 Image로 배치**

`PlayerCards` RectTransform 아래 4개의 Image를 수평 배치한다. 기준 해상도 `1920x1080`에서 목업의 하단 중앙 영역을 따르되 서로 겹치지 않고 버튼 영역을 침범하지 않게 한다.

```text
PlayerCard1 → Resources/Nickname 1 Container.png
PlayerCard2 → Resources/Nickname 2 Container.png
PlayerCard3 → Resources/Nickname 3 Container.png
PlayerCard4 → Resources/Nickname 3 Container.png (temporary reuse)
```

각 카드는 `preserveAspect=true`, `raycastTarget=false`로 설정한다.

- [ ] **Step 4: 금액 Image 4개를 독립 배치**

각 카드 상단에 `Resources/ingame/$620.png` Image를 하나씩 배치한다. 네 Image 모두 `preserveAspect=true`, `raycastTarget=false`로 설정하고 카드와 함께 이동할 수 있도록 `RewardAmounts` 또는 각 카드 슬롯 하위에 둔다.

- [ ] **Step 5: 결과 제목을 TMP로 배치**

목업에서 이미지를 잘라 쓰지 않는다. `ResultTitle` TMP를 배경 상단 중앙에 배치하고 Task 1의 `m_resultTitle`에 연결한다. 성공에서는 `탈출 성공!`, 실패에서는 `GAME OVER...`를 표시한다.

- [ ] **Step 6: 실제 버튼 Image와 클릭 영역 구성**

기존 투명 히트 영역을 다음 실제 Sprite 버튼으로 교체한다.

```text
LobbyButton targetGraphic → Resources/Back Container.png
GoButton targetGraphic    → Resources/Go Container.png
```

성공에서는 좌하단 `LobbyButton`, 우하단 `GoButton`을 표시한다. 실패에서는 `LobbyButton`만 표시한다. 두 Button의 Persistent `m_OnClick` 목록은 비워 두고 Task 1의 런타임 리스너만 사용한다.

- [ ] **Step 7: 씬 저장과 직렬화 참조 검수**

Unity MCP로 씬을 저장한다. `RoundResultView`의 배경, 결과 CanvasGroup, 레터박스, 두 Button 참조가 모두 유효한지 컴포넌트 리소스로 읽어 확인한다. `RoundResultLayer`는 Canvas의 마지막 sibling을 유지한다.

- [ ] **Step 8: 대상 Unity 컴파일과 Console 확인**

강제 refresh 및 compile 후 `ready_for_tools=true`, Console Error 0건을 확인한다. 테스트, PlayMode, 시각 검증과 Build는 `not_run`으로 둔다.

- [ ] **Step 9: 목업 참조 정적 감사**

```bash
success_guid=$(sed -n 's/^guid: //p' "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Success.png.meta")
arrest_guid=$(sed -n 's/^guid: //p' "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Arrest.png.meta")
rg -n "$success_guid|$arrest_guid" Assets/_Game/Scenes/GameScene.unity
```

Expected: 출력 없음.

- [ ] **Step 10: 명시적 씬 커밋**

```bash
git add -- Assets/_Game/Scenes/GameScene.unity
git commit -m "씬: Resources 기반 결과 패널 재구성"
```

## Task 3: 최종 범위 및 완료 경계 검수

**Files:**

- Review: `Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs`
- Review: `Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs`
- Review: `Assets/_Game/Scripts/01_Managers/GameManager.cs`
- Review: `Assets/_Game/Scripts/02_Network/NetworkManager.cs`
- Review: `Assets/_Game/Scenes/GameScene.unity`

**Interfaces:**

- Verifies: 성공 `Back`/`Go` → `OnLobbyRequested` → `RequestReturnToLobby()`
- Verifies: 실패 `Back` → 동일 로비 경로
- Verifies: `GameState.Ending` 입력 차단

- [ ] **Step 1: 기능 경로 정적 검수**

성공의 두 버튼과 실패의 한 버튼이 모두 같은 단일 실행 가드를 거쳐 로비 요청으로 이어지는지 검토한다. `Go`에 다음 스테이지 API나 직접 SceneManager 호출이 없어야 한다.

- [ ] **Step 2: 변경 범위 검수**

기준 커밋 `3820ad78` 이후 diff가 `RoundResultView.cs`, `GameScene.unity`와 필요한 문서 변경에 한정되는지 확인한다. 기존 dirty 파일은 커밋에서 제외한다.

- [ ] **Step 3: 완료 증거 기록**

다음을 결과 보고에 명시한다.

```text
worktree/branch
구현 커밋 해시
목업 GUID GameScene 참조 0건
Unity instance/projectRoot
Unity Console Error 0건
tests/playmode/visual/build/CI = not_run
제외한 기존 dirty 파일
```
