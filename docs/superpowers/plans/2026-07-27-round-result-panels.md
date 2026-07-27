# 인게임 라운드 결과 연출 및 결과 패널 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 탈출 성공 또는 체포 확정 시 제공된 영상과 같은 인게임 오버레이 연출을 재생하고 성공·실패 목업 결과 패널로 전환한다.

**Architecture:** `GameManager`가 네트워크 권한과 종료 상태를 소유하고, `RoundResultViewModel`이 복제된 결과 이벤트를 한 번만 UI 상태로 변환하며, `RoundResultView`가 DOTween 표시만 담당한다. 결과 UI는 `GameScene`의 최상위 Canvas 레이어로 배치하고 합성 목업 PNG와 투명 버튼 클릭 영역을 사용한다.

**Tech Stack:** Unity `6000.3.19f1`, C#, Fusion `NetworkBehaviour/Rpc`, VContainer, DOTween, UGUI, TextMeshPro

## Global Constraints

- 구현은 메인 체크아웃과 분리한 linked worktree에서 수행한다.
- 구현 전 해당 물리 worktree를 Unity `6000.3.19f1` 전용 Editor로 열고 `mcpforunity://custom-tools` → `mcpforunity://instances` → exact `Name@hash` 선택 → `project/info`의 물리 `projectRoot` exact match → `editor/state.ready_for_tools=true`를 확인한다.
- Unity 씬과 직렬화 참조는 대상 worktree의 Unity Editor/MCP로 수정한다. 씬 YAML을 직접 편집하지 않는다.
- 정상 MCP endpoint와 port는 충돌이 확인되지 않으면 변경하지 않는다.
- 프로젝트 소유 범위 `Assets/_Game`만 변경하며 `Assets/Plugins`, `Assets/ThirdParty`, 패키지와 관련 없는 사용자 변경은 건드리지 않는다.
- private 필드는 `m_`, Unity 버튼 콜백은 `func_` 접두사를 사용하고 모든 메서드에 프로젝트 형식의 XML 문서를 작성한다.
- MP4는 연출 참고 자료이며 `VideoPlayer`로 재생하지 않는다.
- 성공 전체 연출 기본값은 `2.03초`, 실패는 `4.03초`다.
- 결과 패널은 `1920x1080` 비율을 보존하고 남는 화면은 검은색 레터박스로 처리한다.
- `Next Stage`는 성공 화면에서 보이되 비활성 상태로 둔다.
- 동적 플레이어 카드, 사운드, 진동, 파티클과 관련 없는 리팩터링은 범위 밖이다.
- 사용자가 별도로 요청하지 않은 하네스 린트, EditMode·PlayMode 테스트, 런타임·시각 검증, Player Build 및 외부 CI는 `not_run`이다.

---

## 파일 구조

### 생성

- `Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs`
  - 직렬화 참조, 결과별 타이밍 프리셋, DOTween 시퀀스와 버튼 이벤트를 담당한다.
- `Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs`
  - `GameManager` 결과 이벤트 구독, 중복 방지, View 호출과 로비 요청 전달을 담당한다.
- 위 C# 파일의 Unity `.meta`
  - 대상 Editor가 import하여 생성한 파일만 사용한다.

### 수정

- `Assets/_Game/Scripts/01_Managers/GameManager.cs`
  - 자동 로비 복귀를 제거하고 명시적 로비 요청 RPC를 추가한다.
- `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`
  - 결과 View와 ViewModel을 VContainer에 등록한다.
- `Assets/_Game/Scenes/GameScene.unity`
  - `RoundResultLayer` 계층, UI 컴포넌트, 이미지와 버튼 참조를 배치한다.
- 필요 시 목업 PNG의 기존 `.meta`
  - `Mockup_Success.png`, `Mockup_Arrest.png`를 UGUI Sprite로 사용할 수 없는 경우에만 Texture Type을 `Sprite (2D and UI)`로 변경한다.

## Task 1: 종료 상태를 명시적 결과 대기 상태로 변경

**Files:**

- Modify: `Assets/_Game/Scripts/01_Managers/GameManager.cs`

**Interfaces:**

- Produces: `public void RequestReturnToLobby()`
- Produces: `[Rpc(RpcSources.All, RpcTargets.StateAuthority)] private void RpcRequestReturnToLobby()`
- Consumes: 기존 `ReturnToLobby()`, `LobbyReturnRequestState`, `NetworkManager.LoadGameScene(int)`

- [ ] **Step 1: 자동 복귀 타이머 의존성 제거**

`EndGame(RoundObjectivePhase outcome)`에서 `StateTimer`를 종료 연출 시간으로 만들지 말고 `TickTimer.None`으로 설정한다. 종료 연출 길이는 UI 책임으로 이동하므로 `m_endingDuration` 필드와 Tooltip을 제거한다.

```csharp
CurrentState = nextState;
ObjectivePhase = outcome;
StateTimer = TickTimer.None;
GameMinuteTimer = TickTimer.None;
```

- [ ] **Step 2: Ending 자동 복귀 분기 제거**

`UpdateGameState()`의 `GameState.Ending`은 자동 `ReturnToLobby()`를 호출하지 않는 종착 상태로 만든다.

```csharp
case GameState.Ending:
    break;
```

- [ ] **Step 3: 로컬 UI가 호출할 공개 요청 진입점 추가**

모든 피어에서 같은 API를 호출하되 서버는 직접 처리하고 클라이언트는 State Authority RPC를 전송한다. `CurrentState != GameState.Ending`이면 거절한다.

```csharp
public void RequestReturnToLobby()
{
    if (Runner == null || !Runner.IsRunning || CurrentState != GameState.Ending)
    {
        return;
    }

    if (Runner.IsServer)
    {
        ReturnToLobby();
        return;
    }

    RpcRequestReturnToLobby();
}

[Rpc(RpcSources.All, RpcTargets.StateAuthority)]
private void RpcRequestReturnToLobby()
{
    if (CurrentState == GameState.Ending)
    {
        ReturnToLobby();
    }
}
```

RPC 호출이 현재 Fusion 코드 생성 규칙에서 `RpcSources.All`을 허용하지 않으면 임의 우회하지 않는다. 대상 Unity Console의 정확한 오류를 보고하고, 프로젝트의 입력 권한 보유 `NetworkObject`를 통한 요청 구조를 별도 설계 대상으로 올린다.

- [ ] **Step 4: 재시도 정책 유지**

기존 `ReturnToLobby()`와 `LobbyReturnRequestState`의 최대 5회 제한을 유지한다. 첫 명시적 요청 실패 후 기존 `m_lobbyReturnRetryTimer`를 활용하려면 `Ending` 분기에서 “요청이 한 번 시작된 경우에만” 재시도해야 한다. 이를 위해 `LobbyReturnRequestState.AttemptCount > 0` 조건을 추가한다.

```csharp
case GameState.Ending:
    if (m_lobbyReturnRequestState.AttemptCount > 0
        && !m_lobbyReturnRequestState.HasAcceptedRequest
        && m_lobbyReturnRequestState.CanAttempt
        && m_lobbyReturnRetryTimer.ExpiredOrNotRunning(Runner))
    {
        ReturnToLobby();
    }
    break;
```

- [ ] **Step 5: Unity import와 C# 컴파일 확인**

대상 worktree Editor가 컴파일을 마칠 때까지 `editor/state.isCompiling`을 확인하고 Console의 `Error`를 조회한다. 오류가 있으면 이 Task 변경에서 발생한 컴파일 오류만 수정한다. 테스트와 런타임 검증은 실행하지 않는다.

- [ ] **Step 6: Task 단위 커밋**

```bash
git add -- Assets/_Game/Scripts/01_Managers/GameManager.cs
git commit -m "기능: 결과 화면 대기와 로비 요청 추가"
```

## Task 2: 결과 ViewModel과 중복 실행 방지 추가

**Files:**

- Create: `Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs`
- Create: `Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs.meta`

**Interfaces:**

- Constructor: `RoundResultViewModel(GameManager gameManager, RoundResultView view)`
- Implements: `VContainer.Unity.IStartable`, `System.IDisposable`
- Consumes: `GameManager.ObjectivePhase`, `GameManager.OnObjectivePhaseChanged`, `GameManager.RequestReturnToLobby()`
- Consumes: `RoundResultView.Play(RoundObjectivePhase)`, `RoundResultView.OnLobbyRequested`

- [ ] **Step 1: ViewModel 생명주기 작성**

`Start()`에서 View 버튼과 `OnObjectivePhaseChanged`를 구독하고, 진입 시 이미 terminal phase이면 즉시 처리한다. `Dispose()`에서 양쪽 구독을 해제한다.

```csharp
public sealed class RoundResultViewModel : IStartable, IDisposable
{
    private readonly GameManager m_gameManager;
    private readonly RoundResultView m_view;
    private bool m_hasStartedResult;

    public void Start()
    {
        m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
        m_view.OnLobbyRequested += HandleLobbyRequested;
        HandleObjectivePhaseChanged(m_gameManager.ObjectivePhase);
    }

    public void Dispose()
    {
        m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
        m_view.OnLobbyRequested -= HandleLobbyRequested;
    }
}
```

- [ ] **Step 2: terminal phase를 한 번만 View로 전달**

```csharp
private void HandleObjectivePhaseChanged(RoundObjectivePhase phase)
{
    if (m_hasStartedResult || !RoundObjectiveTransition.IsTerminal(phase))
    {
        return;
    }

    m_hasStartedResult = true;
    m_view.Play(phase);
}
```

- [ ] **Step 3: 로비 요청 전달**

```csharp
private void HandleLobbyRequested()
{
    m_gameManager.RequestReturnToLobby();
}
```

- [ ] **Step 4: Unity import와 C# 컴파일 확인**

대상 Editor가 `.meta`를 생성하고 컴파일을 마친 뒤 Console `Error`가 없는지 확인한다. 테스트는 `not_run`이다.

- [ ] **Step 5: Task 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs \
  Assets/_Game/Scripts/06_UI/InGame/RoundResultViewModel.cs.meta
git commit -m "기능: 라운드 결과 UI 상태 연결"
```

## Task 3: 영상 기준 DOTween 결과 View 추가

**Files:**

- Create: `Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs`
- Create: `Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs.meta`

**Interfaces:**

- Produces: `public event Action OnLobbyRequested`
- Produces: `public void Play(RoundObjectivePhase phase)`
- Unity callback: `public void func_OnLobbyClicked()`
- Consumes: `RoundObjectivePhase.Cleared`, `RoundObjectivePhase.Arrested`

- [ ] **Step 1: 결과별 직렬화 설정 정의**

`RoundResultAnimationSettings`를 `[Serializable]` 중첩 구조체로 두고 다음 필드를 가진다.

```csharp
[Serializable]
private struct RoundResultAnimationSettings
{
    [Min(0f)] public float OverlayFadeDuration;
    [Min(0f)] public float TextEnterDuration;
    [Min(0f)] public float HoldDuration;
    [Range(0f, 1f)] public float OverlayAlpha;
    [Min(0.01f)] public float StartScale;
    public Ease TextEnterEase;
}
```

성공과 실패 설정은 별도 SerializeField로 보유하며 세 지속 시간의 합이 각각 `2.03초`, `4.03초`가 되게 씬에서 입력한다.

- [ ] **Step 2: UI 참조와 초기 상태 작성**

필수 참조:

```csharp
[SerializeField] private CanvasGroup m_layerCanvasGroup;
[SerializeField] private Image m_dimmedBackground;
[SerializeField] private CanvasGroup m_introCanvasGroup;
[SerializeField] private RectTransform m_outcomeTextRect;
[SerializeField] private TMP_Text m_outcomeText;
[SerializeField] private CanvasGroup m_resultCanvasGroup;
[SerializeField] private Image m_resultBackground;
[SerializeField] private Sprite m_successSprite;
[SerializeField] private Sprite m_arrestSprite;
[SerializeField] private Button m_lobbyButton;
[SerializeField] private Button m_nextStageButton;
```

`Awake()`에서 레이어 alpha, raycast, interactable과 패널 alpha를 초기화하고 버튼 리스너를 연결한다. `OnDestroy()`에서 리스너와 실행 중인 `Sequence`를 정리한다.

- [ ] **Step 3: 결과별 표시 상태 결정**

성공은 노란색 `탈출 성공!`, 성공 Sprite, `Next Stage` 표시·비활성을 적용한다. 실패는 흰색 `GAME OVER...`, 체포 Sprite, `Next Stage` 오브젝트 숨김을 적용한다.

- [ ] **Step 4: 영상 순서의 DOTween Sequence 작성**

`Play()`는 최초 호출만 허용하고 다음 순서를 구성한다.

```csharp
m_sequence = DOTween.Sequence().SetUpdate(true);
m_sequence
    .Append(m_dimmedBackground.DOFade(settings.OverlayAlpha, settings.OverlayFadeDuration))
    .Join(m_introCanvasGroup.DOFade(1f, settings.TextEnterDuration))
    .Join(m_outcomeTextRect.DOScale(1f, settings.TextEnterDuration).SetEase(settings.TextEnterEase))
    .AppendInterval(settings.HoldDuration)
    .AppendCallback(ShowResultPanel);
```

Intro 동안 기존 카메라와 HUD를 끄지 않는다. `RoundResultLayer`의 raycast는 판정 직후 활성화한다. `ShowResultPanel()`은 Intro만 숨기고 검은 레터박스와 결과 PNG를 즉시 또는 짧은 `0.15초` 페이드로 표시한다. 이 `0.15초`는 MP4 길이 밖의 패널 연결 시간이다.

- [ ] **Step 5: 로비 버튼 중복 입력 방지**

`func_OnLobbyClicked()`은 버튼을 즉시 비활성화하고 `OnLobbyRequested`를 한 번만 발생시킨다. `Next Stage`에는 리스너를 연결하지 않는다.

- [ ] **Step 6: 필수 참조 실패 안전 처리**

`Play()` 시작 전 필수 참조와 결과 Sprite를 검사한다. 누락 시 `Debug.LogError` 후 레이어의 raycast 차단을 해제하고 시퀀스를 시작하지 않는다.

- [ ] **Step 7: Unity import와 C# 컴파일 확인**

대상 Editor import 후 Console `Error`가 없는지 확인한다. 테스트와 시각 검증은 실행하지 않는다.

- [ ] **Step 8: Task 단위 커밋**

```bash
git add -- \
  Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs \
  Assets/_Game/Scripts/06_UI/InGame/RoundResultView.cs.meta
git commit -m "기능: 영상 기준 결과 패널 연출 추가"
```

## Task 4: VContainer 등록

**Files:**

- Modify: `Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs`

**Interfaces:**

- Consumes: `RoundResultView`
- Produces: scoped entry point `RoundResultViewModel`

- [ ] **Step 1: View와 ViewModel 등록**

기존 UI 등록 구역에 다음을 추가한다.

```csharp
builder.RegisterComponentInHierarchy<RoundResultView>().AsSelf();
builder.RegisterEntryPoint<RoundResultViewModel>().AsSelf();
```

`RoundResultViewModel`은 `IStartable`과 `IDisposable`을 VContainer 생명주기로 실행한다. `InGameUIView`에 결과 기능을 추가로 결합하지 않는다.

- [ ] **Step 2: Unity C# 컴파일 확인**

대상 Editor의 domain reload 종료와 Console `Error`를 확인한다.

- [ ] **Step 3: Task 단위 커밋**

```bash
git add -- Assets/_Game/Scripts/00_Systems/GameLifetimeScope.cs
git commit -m "설정: 라운드 결과 UI 의존성 등록"
```

## Task 5: 목업 Sprite import와 GameScene UI 배치

**Files:**

- Modify if required: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Success.png.meta`
- Modify if required: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Arrest.png.meta`
- Modify: `Assets/_Game/Scenes/GameScene.unity`

**Interfaces:**

- Consumes: `RoundResultView`의 모든 SerializeField
- Consumes: `Mockup_Success.png`, `Mockup_Arrest.png`

- [ ] **Step 1: Sprite import 상태 확인**

Unity Inspector/MCP로 두 PNG가 UGUI `Image.sprite`에 할당 가능한지 확인한다. 불가능할 때만 Texture Type을 `Sprite (2D and UI)`, Sprite Mode를 `Single`로 바꾸고 Apply한다. 원본 PNG는 수정하지 않는다.

- [ ] **Step 2: `RoundResultLayer` 생성**

기존 최상위 Canvas 아래 마지막 sibling으로 설계 문서의 계층을 만든다. 전체 Stretch, 초기 비표시, `CanvasGroup.blocksRaycasts=false`, `interactable=false`로 설정한다. `LetterboxBackground`는 불투명 검정으로 전체 Stretch한다.

- [ ] **Step 3: Intro Panel 배치**

- `DimmedBackground`: 검정 Image, 전체 Stretch, 초기 alpha `0`
- `OutcomeText`: TMP, 중앙 anchor/pivot, 중앙 정렬
- 성공 색상: 목업 영상의 노란색
- 실패 색상: 흰색
- 초기 Text alpha `0`, scale은 성공·실패 설정의 `StartScale` 적용 대상

- [ ] **Step 4: 결과 Aspect Frame 배치**

`AspectRatioFitter`를 `Fit In Parent`, `Aspect Ratio=1.7777778`로 설정한다. `ResultBackground`를 전체 Stretch하고 Preserve Aspect를 활성화한다.

- [ ] **Step 5: 투명 버튼 영역 배치**

목업의 `1920x1080` 픽셀 좌표를 기준으로 RectTransform을 맞춘다.

- 성공 `LOBBY`: 좌측 하단 버튼 영역
- 성공 `Next Stage`: 우측 하단 버튼 영역, `interactable=false`
- 실패 `LOBBY`: 실패 목업의 버튼 영역

동일 버튼 오브젝트를 성공/실패 이미지에 재사용할 수 없다면 View에 성공·실패별 Lobby RectTransform을 두는 방향으로 최소 확장한다. 화면 좌표를 임의 추정하지 말고 Unity Game View에 목업을 표시한 뒤 버튼 사각형 경계에 맞춘다.

- [ ] **Step 6: `RoundResultView` 직렬화 참조 연결**

두 Sprite, CanvasGroup, Image, TMP, RectTransform과 Button을 모두 연결한다. 성공 지속 시간 합계 `2.03`, 실패 합계 `4.03`, 결과 패널 연결 페이드 `0.15`를 입력한다.

- [ ] **Step 7: 씬 저장과 import 완료 확인**

대상 Unity Editor에서 `GameScene`을 저장한다. Console `Error`가 없는지 확인하고, 다른 씬이나 Prefab이 함께 변경되지 않았는지 `git status --short`로 확인한다. PlayMode와 시각 비교는 실행하지 않는다.

- [ ] **Step 8: Task 단위 커밋**

실제로 변경된 allowlist만 추가한다.

```bash
git add -- \
  Assets/_Game/Scenes/GameScene.unity \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Success.png.meta \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Mockup_Arrest.png.meta
git commit -m "씬: 라운드 결과 패널 배치"
```

PNG `.meta`가 바뀌지 않았다면 두 `.meta` 경로는 `git add`에서 제외한다.

## Task 6: 구현 정적 리뷰와 컴파일 경계 확인

**Files:**

- Review: Task 1~5의 모든 변경 파일

- [ ] **Step 1: 구현 서브 에이전트 완료 보고 확인**

보고에는 물리 worktree 경로, Unity `Name@hash`, exact `projectRoot`, `ready_for_tools`, 변경 파일, 구현 요약, Console 컴파일 결과, `not_run`, 남은 위험이 포함되어야 한다.

- [ ] **Step 2: 메인 에이전트 독립 정적 리뷰**

다음을 실제 diff와 씬 직렬화 상태로 확인한다.

- 결과 이벤트가 중복 재생되지 않는가
- 성공과 실패 타이밍이 독립적인가
- Intro 동안 카메라/HUD가 유지되는가
- 자동 로비 복귀가 제거되고 명시적 요청만 남았는가
- 클라이언트 요청이 State Authority에서만 씬 전환을 수행하는가
- 로비 실패 재시도가 사용자 첫 요청 이전에는 시작되지 않는가
- View 파괴 시 Tween과 이벤트가 정리되는가
- Next Stage가 실행 경로 없이 비활성인가
- 결과 UI가 기존 UI 최상단이며 초기 입력을 막지 않는가
- 관련 없는 파일이 변경되지 않았는가

- [ ] **Step 3: 중요 지적을 같은 구현 서브 에이전트에 반환**

요구사항 불일치, 컴파일 위험, 네트워크 권한 오류, 직렬화 누락이 있으면 같은 구현자에게 정확한 파일과 수정 조건을 전달하고 재리뷰한다.

- [ ] **Step 4: 최종 컴파일 증거 확인**

마지막 코드 수정 이후 대상 worktree Editor의 domain reload가 끝났고 Console `Error`가 없는지 다시 확인한다. 이는 PlayMode, 네트워크 멀티클라이언트, 시각 일치 또는 Build 성공을 의미하지 않는다.

- [ ] **Step 5: 최종 상태 보고**

다음 형식으로 사용자에게 전달한다.

```text
변경 파일:
구현 요약:
Inspector 연결:
버튼 콜백:
이벤트 구독/해제:
Unity C# 컴파일:
not_run:
남은 위험:
커밋:
```

사용자가 별도로 요청하지 않았으므로 하네스 린트, EditMode·PlayMode, 런타임·시각 검증, Player Build와 외부 CI는 `not_run`으로 기록한다.
