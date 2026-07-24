# Main Title Entrance Animation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 기존 타이틀 스플래시가 끝난 뒤 `Main.mp4`와 같은 2.03초 메인 타이틀 진입 연출을 재생하고, 이후 `Title_panel`에 들어올 때마다 같은 연출을 다시 재생한다.

**Architecture:** `SplashPanelView`는 중복 없는 완료 신호와 완료 상태를 제공하고, `LobbyUIView`는 스플래시와 타이틀 패널 전환 사이의 재생 순서를 조정한다. `TitlePanelView`는 버튼 순차 슬라이드, 로고 팝업, 입력 잠금과 DOTween 수명 정리를 전담하며 ViewModel과 도메인 계층은 변경하지 않는다.

**Tech Stack:** Unity 6000.3.19f1, uGUI, DOTween, VContainer, NUnit/EditMode, Unity MCP

## Global Constraints

- 기준 영상은 `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Main.mp4`이며 전체 Sequence 길이는 `2.03초`다.
- 최종 레이아웃은 현재 `TitleSceneMockupLayoutTests`의 1920×1080 좌표 계약을 유지한다.
- 버튼 진입은 `PLAY 0.00초`, `OPTION 0.10초`, `GUIDE 0.20초`에 시작하고 각 `0.28초` 동안 `Ease.OutBack`을 사용한다.
- 로고 진입은 `0.45초`에 시작하고 `0.40초` 동안 아래쪽·0.9배·알파 0에서 최종 상태로 이동한다.
- `0.85~2.03초`는 완성 화면 유지 구간이며 버튼 입력은 `2.03초` 완료 시점에 활성화한다.
- 최초 실행에서는 스플래시 완료 신호 뒤에 메인 연출을 시작하고, 이후 `Title_panel` 진입마다 다시 재생한다.
- 기존 `PLAY`, `OPTION`, `GUIDE`, 설정, 가이드 팝업, 클릭 펀치와 호버 동작을 유지한다.
- UI 변경은 `View → ViewModel → Model` 방향을 유지하며 ViewModel이나 도메인 상태를 추가하지 않는다.
- 씬 변경은 Unity Editor API 또는 Unity MCP로 수행하고 `TitleScene.unity` YAML을 직접 일괄 편집하지 않는다.
- 현재 작업트리의 `.DS_Store`, `GW_Devpirot.slnx`, `docs/.DS_Store`, `.ua/`는 작업 범위에서 제외한다.
- Player Build는 실행하지 않는다.

---

## File Structure

- Modify: `Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs`
  - 스플래시 완료 이벤트, 완료 상태와 중복 방지 책임을 추가한다.
- Modify: `Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs`
  - 정상 완료, 소비된 세션과 중복 완료 신호 계약을 검증한다.
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs`
  - 메인 타이틀 진입 Sequence, 입력 잠금, 최종 상태 복구와 트윈 정리를 소유한다.
- Create: `Assets/_Game/Tests/EditMode/TitlePanelEntranceAnimationTests.cs`
  - Sequence 길이, 시차, 입력 잠금, 완료와 재진입 계약을 검증한다.
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs`
  - 스플래시 완료 구독과 타이틀 진입 연출 호출 순서를 조정한다.
- Create: `Assets/_Game/Tests/EditMode/LobbyTitleEntranceCoordinationTests.cs`
  - 최초 스플래시 대기, 완료 후 시작과 재진입 재생을 검증한다.
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
  - 로고 `CanvasGroup`, `TitlePanelView`, `LobbyUIView` 직렬화 참조를 연결한다.
- Modify: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`
  - 신규 컴포넌트와 직렬화 참조를 씬 계약에 추가한다.

### Task 1: 스플래시 완료 신호 계약

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs:1-207`
- Modify: `Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs:1-148`

**Interfaces:**
- Consumes: 기존 `SplashSessionState.TryBeginSplash()`와 `SplashPanelView` DOTween Sequence
- Produces: `public event Action Completed`, `public bool IsCompleted { get; }`

- [ ] **Step 1: 정상 완료와 소비된 세션의 완료 신호 테스트를 작성한다**

`SplashPanelViewTests`에 완료 횟수 필드를 추가하고, 기존 `SetUp()`의 첫 줄에서
초기화한 뒤 `m_view` 생성 직후 이벤트를 구독한다.

```csharp
private int m_completedCount;

m_completedCount = 0;

m_view = m_root.AddComponent<SplashPanelView>();
m_view.Completed += () => m_completedCount++;
```

기존 두 테스트에 다음 검증을 추가하고 중복 완료 테스트를 작성한다.

```csharp
[Test]
public void Start_FirstRequest_RaisesCompletedOnceAfterSequence()
{
    m_view.Initialize(new SplashSessionState());
    m_root.SetActive(true);
    InvokeStart();

    Assert.AreEqual(0, m_completedCount);
    GetSequence().Complete(true);

    Assert.IsTrue(m_view.IsCompleted);
    Assert.AreEqual(1, m_completedCount);
}

[Test]
public void Start_ConsumedSession_RaisesCompletedOnceImmediately()
{
    SplashSessionState state = new();
    Assert.IsTrue(state.TryBeginSplash());
    m_view.Initialize(state);
    m_root.SetActive(true);

    InvokeStart();
    InvokeStart();

    Assert.IsTrue(m_view.IsCompleted);
    Assert.AreEqual(1, m_completedCount);
}
```

- [ ] **Step 2: 대상 테스트를 실행해 공개 계약 부재 실패를 확인한다**

Unity MCP:

```text
run_tests(
  mode="EditMode",
  test_names=[
    "GW_Devpirot.Tests.SplashPanelViewTests.Start_FirstRequest_RaisesCompletedOnceAfterSequence",
    "GW_Devpirot.Tests.SplashPanelViewTests.Start_ConsumedSession_RaisesCompletedOnceImmediately"
  ],
  include_failed_tests=true
)
```

Expected: `SplashPanelView.Completed`와 `SplashPanelView.IsCompleted`가 없어 컴파일 실패한다.

- [ ] **Step 3: 완료 이벤트와 중복 방지 로직을 최소 구현한다**

`SplashPanelView.cs`에 `using System;`을 추가하고 다음 계약을 추가한다.

```csharp
#region 이벤트 (Events)
public event Action Completed;
#endregion

#region 공개 프로퍼티 (Public Properties)
public bool IsCompleted => m_isCompleted;
#endregion
```

내부 필드에 완료 상태를 추가한다.

```csharp
private bool m_isCompleted;
```

소비된 세션, 필수 참조 누락, 정상 Sequence 완료 경로에서
`HideImmediate()` 대신 `CompletePresentation()`을 호출한다.

```csharp
private void HandleSequenceCompleted()
{
    m_sequence = null;
    CompletePresentation();
}

private void CompletePresentation()
{
    if (m_isCompleted)
    {
        return;
    }

    m_isCompleted = true;
    HideImmediate();
    Completed?.Invoke();
}
```

`OnDisable()`과 `OnDestroy()`는 외부 중단을 정상 완료로 처리하지 않고 기존처럼
`StopSequence()`만 호출한다.

- [ ] **Step 4: 컴파일과 대상 테스트 통과를 확인한다**

Unity Editor 상태에서 `is_compiling=false`와
`is_domain_reload_pending=false`까지 기다린 뒤 Console Error를 읽는다.

```text
read_console(action="get", types=["error"], count="20", format="detailed")
```

Expected: 이번 변경으로 인한 컴파일 오류 0건.

Task 1의 두 테스트와 기존 `SplashPanelViewTests` 전체를 실행한다.

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.SplashPanelViewTests"],
  include_failed_tests=true
)
```

Expected: 전체 PASS, 완료 이벤트 횟수는 각 경로에서 정확히 1회.

- [ ] **Step 5: Task 1 변경만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs \
  Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs
git commit -m "기능: 스플래시 완료 신호 추가"
```

### Task 2: 메인 타이틀 진입 Sequence

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs:1-61`
- Create: `Assets/_Game/Tests/EditMode/TitlePanelEntranceAnimationTests.cs`
- Create: `Assets/_Game/Tests/EditMode/TitlePanelEntranceAnimationTests.cs.meta`

**Interfaces:**
- Consumes: 기존 `m_titlePlayButton`, `m_titleSettingsButton`, `m_titleGuideButton`, `ButtonHoverEffect`
- Produces: `public void PlayEntrance()`

- [ ] **Step 1: 실제 uGUI 오브젝트로 진입 연출 테스트 픽스처를 작성한다**

`TitlePanelEntranceAnimationTests.cs`에 로고, 세 버튼과 View를 생성한다.

```csharp
using System.Reflection;
using DG.Tweening;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    public sealed class TitlePanelEntranceAnimationTests
    {
        private GameObject m_root;
        private TitlePanelView m_view;
        private RectTransform m_logoRect;
        private CanvasGroup m_logoCanvasGroup;
        private Button m_playButton;
        private Button m_optionButton;
        private Button m_guideButton;

        [SetUp]
        public void SetUp()
        {
            m_root = new GameObject("TitlePanel", typeof(RectTransform));
            m_root.SetActive(false);

            GameObject logo = new(
                "Logo",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup));
            logo.transform.SetParent(m_root.transform, false);
            m_logoRect = logo.GetComponent<RectTransform>();
            m_logoRect.anchoredPosition = new Vector2(53f, -70f);
            m_logoCanvasGroup = logo.GetComponent<CanvasGroup>();

            m_playButton = CreateButton("Play_Btn", new Vector2(0f, 175f));
            m_optionButton = CreateButton("Setting_Btn", new Vector2(0f, 11f));
            m_guideButton = CreateButton("Guide_Btn", new Vector2(0f, -173f));

            m_view = m_root.AddComponent<TitlePanelView>();
            SerializedObject serializedView = new(m_view);
            serializedView.FindProperty("m_titlePlayButton").objectReferenceValue = m_playButton;
            serializedView.FindProperty("m_titleSettingsButton").objectReferenceValue = m_optionButton;
            serializedView.FindProperty("m_titleGuideButton").objectReferenceValue = m_guideButton;
            serializedView.FindProperty("m_logoRect").objectReferenceValue = m_logoRect;
            serializedView.FindProperty("m_logoCanvasGroup").objectReferenceValue =
                m_logoCanvasGroup;
            serializedView.ApplyModifiedPropertiesWithoutUndo();

            m_root.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            DOTween.Kill(m_view, false);
            Object.DestroyImmediate(m_root);
        }

        private Button CreateButton(string name, Vector2 position)
        {
            GameObject buttonObject = new(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button),
                typeof(ButtonHoverEffect));
            buttonObject.transform.SetParent(m_root.transform, false);
            buttonObject.GetComponent<RectTransform>().anchoredPosition = position;
            return buttonObject.GetComponent<Button>();
        }

        private Sequence GetSequence()
        {
            FieldInfo field = typeof(TitlePanelView).GetField(
                "m_entranceSequence",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return field.GetValue(m_view) as Sequence;
        }
    }
}
```

- [ ] **Step 2: 길이, 입력 잠금과 완료 복구 테스트를 추가한다**

```csharp
[Test]
public void PlayEntrance_CreatesTwoSecondSequenceAndLocksButtons()
{
    m_view.PlayEntrance();

    Sequence sequence = GetSequence();
    Assert.IsNotNull(sequence);
    Assert.That(sequence.Duration(), Is.EqualTo(2.03f).Within(0.01f));
    Assert.IsFalse(m_playButton.interactable);
    Assert.IsFalse(m_optionButton.interactable);
    Assert.IsFalse(m_guideButton.interactable);
    Assert.IsFalse(m_playButton.GetComponent<ButtonHoverEffect>().enabled);

    sequence.Complete(true);

    Assert.IsTrue(m_playButton.interactable);
    Assert.IsTrue(m_optionButton.interactable);
    Assert.IsTrue(m_guideButton.interactable);
    Assert.IsTrue(m_playButton.GetComponent<ButtonHoverEffect>().enabled);
    Assert.That(m_logoCanvasGroup.alpha, Is.EqualTo(1f).Within(0.001f));
    Assert.AreEqual(new Vector2(53f, -70f), m_logoRect.anchoredPosition);
    Assert.IsNull(GetSequence());
}

[Test]
public void PlayEntrance_CalledAgain_ReplacesRunningSequence()
{
    m_view.PlayEntrance();
    Sequence first = GetSequence();

    m_view.PlayEntrance();
    Sequence second = GetSequence();

    Assert.IsFalse(first.IsActive());
    Assert.IsNotNull(second);
    Assert.AreNotSame(first, second);
}

[Test]
public void PlayEntrance_MissingReference_RestoresUsableFinalState()
{
    Object.DestroyImmediate(m_logoCanvasGroup);
    LogAssert.Expect(
        LogType.Error,
        "[TitlePanelView] 메인 진입 연출의 필수 UI 참조가 누락되었습니다.");

    m_view.PlayEntrance();

    Assert.IsNull(GetSequence());
    Assert.IsTrue(m_playButton.interactable);
    Assert.IsTrue(m_optionButton.interactable);
    Assert.IsTrue(m_guideButton.interactable);
    Assert.AreEqual(new Vector2(53f, -70f), m_logoRect.anchoredPosition);
}
```

- [ ] **Step 3: 시간별 시작 상태 테스트를 추가한다**

```csharp
[Test]
public void PlayEntrance_UsesApprovedStaggerAndLogoTiming()
{
    Vector2 playTarget = m_playButton.GetComponent<RectTransform>().anchoredPosition;
    Vector2 optionTarget = m_optionButton.GetComponent<RectTransform>().anchoredPosition;
    Vector2 guideTarget = m_guideButton.GetComponent<RectTransform>().anchoredPosition;

    m_view.PlayEntrance();
    Sequence sequence = GetSequence();

    sequence.Goto(0.05f, false);
    Assert.AreNotEqual(playTarget + Vector2.left * 560f,
        m_playButton.GetComponent<RectTransform>().anchoredPosition);
    Assert.AreEqual(optionTarget + Vector2.left * 560f,
        m_optionButton.GetComponent<RectTransform>().anchoredPosition);
    Assert.AreEqual(guideTarget + Vector2.left * 560f,
        m_guideButton.GetComponent<RectTransform>().anchoredPosition);
    Assert.That(m_logoCanvasGroup.alpha, Is.EqualTo(0f).Within(0.001f));

    sequence.Goto(0.50f, false);
    Assert.AreNotEqual(0f, m_logoCanvasGroup.alpha);

    sequence.Goto(0.85f, false);
    Assert.That(m_logoCanvasGroup.alpha, Is.EqualTo(1f).Within(0.001f));
    Assert.AreEqual(new Vector2(53f, -70f), m_logoRect.anchoredPosition);
}
```

- [ ] **Step 4: 신규 테스트를 실행해 구현 부재 실패를 확인한다**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.TitlePanelEntranceAnimationTests"],
  include_failed_tests=true
)
```

Expected: `PlayEntrance`, `m_logoRect`, `m_logoCanvasGroup`,
`m_entranceSequence`가 없어 컴파일 실패한다.

- [ ] **Step 5: TitlePanelView에 진입 Sequence를 최소 구현한다**

`TitlePanelView`에 `using DG.Tweening;`을 추가하고 다음 상수와 필드를 추가한다.

```csharp
private const float k_ButtonDuration = 0.28f;
private const float k_OptionStartTime = 0.10f;
private const float k_GuideStartTime = 0.20f;
private const float k_LogoStartTime = 0.45f;
private const float k_LogoDuration = 0.40f;
private const float k_HoldDuration = 1.18f;
private const float k_ButtonStartOffsetX = -560f;
private const float k_LogoStartOffsetY = -80f;

[SerializeField] private RectTransform m_logoRect;
[SerializeField] private CanvasGroup m_logoCanvasGroup;

private Sequence m_entranceSequence;
private RectTransform[] m_buttonRects;
private Button[] m_entranceButtons;
private Vector2[] m_buttonTargetPositions;
private Vector2 m_logoTargetPosition;
private bool m_hasCachedFinalState;
```

다음 공개 진입점과 내부 로직을 추가한다.

```csharp
public void PlayEntrance()
{
    StopEntrance();
    CacheFinalState();

    if (!HasEntranceReferences())
    {
        Debug.LogError("[TitlePanelView] 메인 진입 연출의 필수 UI 참조가 누락되었습니다.");
        RestoreFinalState();
        return;
    }

    SetInteractionEnabled(false);
    for (int i = 0; i < m_buttonRects.Length; i++)
    {
        m_buttonRects[i].anchoredPosition =
            m_buttonTargetPositions[i] + Vector2.right * k_ButtonStartOffsetX;
        m_buttonRects[i].localScale = Vector3.one;
    }

    m_logoRect.anchoredPosition =
        m_logoTargetPosition + Vector2.up * k_LogoStartOffsetY;
    m_logoRect.localScale = Vector3.one * 0.9f;
    m_logoCanvasGroup.alpha = 0f;

    m_entranceSequence = DOTween.Sequence()
        .SetId(this)
        .SetUpdate(true);

    InsertButtonTween(0f, 0);
    InsertButtonTween(k_OptionStartTime, 1);
    InsertButtonTween(k_GuideStartTime, 2);
    m_entranceSequence.Insert(
        k_LogoStartTime,
        DOTween.To(
            () => m_logoRect.anchoredPosition,
            value => m_logoRect.anchoredPosition = value,
            m_logoTargetPosition,
            k_LogoDuration).SetEase(Ease.OutBack));
    m_entranceSequence.Insert(
        k_LogoStartTime,
        DOTween.To(
            () => m_logoRect.localScale,
            value => m_logoRect.localScale = value,
            Vector3.one,
            k_LogoDuration).SetEase(Ease.OutBack));
    m_entranceSequence.Insert(
        k_LogoStartTime,
        DOTween.To(
            () => m_logoCanvasGroup.alpha,
            value => m_logoCanvasGroup.alpha = value,
            1f,
            k_LogoDuration));
    m_entranceSequence.AppendInterval(k_HoldDuration);
    m_entranceSequence.OnComplete(HandleEntranceCompleted);
}

private void InsertButtonTween(float startTime, int index)
{
    m_entranceSequence.Insert(
        startTime,
        DOTween.To(
            () => m_buttonRects[index].anchoredPosition,
            value => m_buttonRects[index].anchoredPosition = value,
            m_buttonTargetPositions[index],
            k_ButtonDuration).SetEase(Ease.OutBack));
}
```

최종 상태 캐싱, 복구와 수명 정리를 추가한다.

```csharp
private void CacheFinalState()
{
    if (m_hasCachedFinalState)
    {
        return;
    }

    m_entranceButtons = new[]
    {
        m_titlePlayButton,
        m_titleSettingsButton,
        m_titleGuideButton
    };
    m_buttonRects = new RectTransform[m_entranceButtons.Length];
    m_buttonTargetPositions = new Vector2[m_entranceButtons.Length];
    for (int i = 0; i < m_entranceButtons.Length; i++)
    {
        if (m_entranceButtons[i] == null)
        {
            continue;
        }

        m_buttonRects[i] = m_entranceButtons[i].transform as RectTransform;
        if (m_buttonRects[i] != null)
        {
            m_buttonTargetPositions[i] = m_buttonRects[i].anchoredPosition;
        }
    }

    if (m_logoRect != null)
    {
        m_logoTargetPosition = m_logoRect.anchoredPosition;
    }

    m_hasCachedFinalState = true;
}

private bool HasEntranceReferences()
{
    if (m_logoRect == null || m_logoCanvasGroup == null)
    {
        return false;
    }

    for (int i = 0; i < m_entranceButtons.Length; i++)
    {
        if (m_entranceButtons[i] == null || m_buttonRects[i] == null)
        {
            return false;
        }
    }

    return true;
}

private void SetInteractionEnabled(bool isEnabled)
{
    if (m_entranceButtons == null)
    {
        return;
    }

    for (int i = 0; i < m_entranceButtons.Length; i++)
    {
        Button button = m_entranceButtons[i];
        if (button == null)
        {
            continue;
        }

        button.interactable = isEnabled;
        ButtonHoverEffect hover = button.GetComponent<ButtonHoverEffect>();
        if (hover != null)
        {
            hover.enabled = isEnabled;
        }
    }
}

private void HandleEntranceCompleted()
{
    m_entranceSequence = null;
    RestoreFinalState();
}

private void RestoreFinalState()
{
    if (m_buttonRects != null)
    {
        for (int i = 0; i < m_buttonRects.Length; i++)
        {
            if (m_buttonRects[i] == null)
            {
                continue;
            }

            m_buttonRects[i].anchoredPosition = m_buttonTargetPositions[i];
            m_buttonRects[i].localScale = Vector3.one;
        }
    }

    if (m_logoRect != null)
    {
        m_logoRect.anchoredPosition = m_logoTargetPosition;
        m_logoRect.localScale = Vector3.one;
    }

    if (m_logoCanvasGroup != null)
    {
        m_logoCanvasGroup.alpha = 1f;
    }

    SetInteractionEnabled(true);
}

private void StopEntrance()
{
    if (m_entranceSequence != null)
    {
        m_entranceSequence.Kill(false);
        m_entranceSequence = null;
    }
}

private void OnDisable()
{
    StopEntrance();
}

protected override void OnDestroy()
{
    StopEntrance();
    base.OnDestroy();
}
```

모든 신규 메서드에는 프로젝트 `all_methods` 규칙에 맞는 XML 문서와 작성자
`윤승종`을 추가한다.

- [ ] **Step 6: 컴파일과 진입 연출 테스트를 통과시킨다**

컴파일 완료 후 Console Error 0건을 확인하고 다음 테스트를 실행한다.

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.TitlePanelEntranceAnimationTests"],
  include_failed_tests=true
)
```

Expected: 전체 PASS, Sequence `2.03±0.01초`, 연출 중 버튼/호버 비활성,
완료 후 최종 위치와 입력 복구.

- [ ] **Step 7: Task 2 변경만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs \
  Assets/_Game/Tests/EditMode/TitlePanelEntranceAnimationTests.cs \
  Assets/_Game/Tests/EditMode/TitlePanelEntranceAnimationTests.cs.meta
git commit -m "기능: 메인 타이틀 진입 연출 추가"
```

### Task 3: 스플래시와 타이틀 패널 재생 순서 조정

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs:1-157`
- Create: `Assets/_Game/Tests/EditMode/LobbyTitleEntranceCoordinationTests.cs`
- Create: `Assets/_Game/Tests/EditMode/LobbyTitleEntranceCoordinationTests.cs.meta`

**Interfaces:**
- Consumes: `SplashPanelView.Completed`, `SplashPanelView.IsCompleted`, `TitlePanelView.PlayEntrance()`
- Produces: 최초 스플래시 완료 후 1회 재생 및 이후 타이틀 진입마다 재생하는 View 조정 흐름

- [ ] **Step 1: 최초 대기와 재진입 조정 테스트를 작성한다**

`LobbyTitleEntranceCoordinationTests`는 실제 `TitleScene`을 열되, Task 4보다
먼저 독립적으로 통과할 수 있도록 신규 씬 참조만 테스트 메모리에서 연결한다.

```csharp
using System.Reflection;
using DG.Tweening;
using GW_Devpirot.Network;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests
{
    public sealed class LobbyTitleEntranceCoordinationTests
    {
        private const string k_TitleScenePath = "Assets/_Game/Scenes/TitleScene.unity";

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.OpenScene(k_TitleScenePath, OpenSceneMode.Single);

            TitlePanelView title = Object.FindFirstObjectByType<TitlePanelView>(
                FindObjectsInactive.Include);
            LobbyUIView lobby = Object.FindFirstObjectByType<LobbyUIView>(
                FindObjectsInactive.Include);
            SplashPanelView splash = Object.FindFirstObjectByType<SplashPanelView>(
                FindObjectsInactive.Include);
            GameObject logo = GameObject.Find("[GameUI]/Title_panel/Logo");
            Assert.IsNotNull(title);
            Assert.IsNotNull(lobby);
            Assert.IsNotNull(splash);
            Assert.IsNotNull(logo);

            CanvasGroup logoCanvasGroup = logo.GetComponent<CanvasGroup>();
            if (logoCanvasGroup == null)
            {
                logoCanvasGroup = logo.AddComponent<CanvasGroup>();
            }

            SerializedObject serializedTitle = new(title);
            serializedTitle.FindProperty("m_logoRect").objectReferenceValue =
                logo.GetComponent<RectTransform>();
            serializedTitle.FindProperty("m_logoCanvasGroup").objectReferenceValue =
                logoCanvasGroup;
            serializedTitle.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject serializedLobby = new(lobby);
            SerializedProperty splashProperty = serializedLobby.FindProperty("m_splashView");
            Assert.IsNotNull(splashProperty);
            splashProperty.objectReferenceValue = splash;
            serializedLobby.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            TitlePanelView title = Object.FindFirstObjectByType<TitlePanelView>(
                FindObjectsInactive.Include);
            SplashPanelView splash = Object.FindFirstObjectByType<SplashPanelView>(
                FindObjectsInactive.Include);
            if (title != null)
            {
                DOTween.Kill(title, false);
            }
            if (splash != null)
            {
                DOTween.Kill(splash, false);
            }
        }

        [Test]
        public void TitlePanel_FirstEntry_WaitsForSplashCompletion()
        {
            LobbyUIView lobby = Object.FindFirstObjectByType<LobbyUIView>();
            TitlePanelView title = Object.FindFirstObjectByType<TitlePanelView>(
                FindObjectsInactive.Include);
            SplashPanelView splash = Object.FindFirstObjectByType<SplashPanelView>(
                FindObjectsInactive.Include);
            splash.Initialize(new SplashSessionState());
            lobby.Initialize(null);

            InvokePanelChange(lobby, LobbyPanelType.Title);
            Assert.IsNull(GetTitleSequence(title));

            InvokeSplashStart(splash);
            GetSplashSequence(splash).Complete(true);

            Assert.IsNotNull(GetTitleSequence(title));
        }

        [Test]
        public void TitlePanel_Reentry_ReplacesEntranceSequence()
        {
            LobbyUIView lobby = Object.FindFirstObjectByType<LobbyUIView>();
            TitlePanelView title = Object.FindFirstObjectByType<TitlePanelView>(
                FindObjectsInactive.Include);
            SplashPanelView splash = Object.FindFirstObjectByType<SplashPanelView>(
                FindObjectsInactive.Include);
            SplashSessionState state = new();
            Assert.IsTrue(state.TryBeginSplash());
            splash.Initialize(state);
            lobby.Initialize(null);
            InvokeSplashStart(splash);

            InvokePanelChange(lobby, LobbyPanelType.Title);
            Sequence first = GetTitleSequence(title);
            InvokePanelChange(lobby, LobbyPanelType.Main);
            InvokePanelChange(lobby, LobbyPanelType.Title);
            Sequence second = GetTitleSequence(title);

            Assert.IsNotNull(first);
            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second);
        }

        private static void InvokePanelChange(LobbyUIView lobby, LobbyPanelType panelType)
        {
            MethodInfo method = typeof(LobbyUIView).GetMethod(
                "UpdatePanelVisibility",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            method.Invoke(lobby, new object[] { panelType });
        }

        private static void InvokeSplashStart(SplashPanelView splash)
        {
            MethodInfo method = typeof(SplashPanelView).GetMethod(
                "Start",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            method.Invoke(splash, null);
        }

        private static Sequence GetSplashSequence(SplashPanelView splash)
        {
            FieldInfo field = typeof(SplashPanelView).GetField(
                "m_sequence",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return field.GetValue(splash) as Sequence;
        }

        private static Sequence GetTitleSequence(TitlePanelView title)
        {
            FieldInfo field = typeof(TitlePanelView).GetField(
                "m_entranceSequence",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return field.GetValue(title) as Sequence;
        }
    }
}
```

- [ ] **Step 2: 조정 테스트를 실행해 직렬화/호출 부재 실패를 확인한다**

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.LobbyTitleEntranceCoordinationTests"],
  include_failed_tests=true
)
```

Expected: `LobbyUIView`가 스플래시 완료를 기다리지 않고 있거나
`m_splashView` 직렬화 참조가 없어 실패한다.

- [ ] **Step 3: LobbyUIView에 완료 구독과 지연 요청을 구현한다**

직렬화 필드와 내부 상태를 추가한다.

```csharp
[SerializeField] private SplashPanelView m_splashView;

private bool m_isTitleEntrancePending;
```

`Initialize()`에서 하위 View 초기화 전에 완료 이벤트를 구독한다.

```csharp
if (m_splashView != null)
{
    m_splashView.Completed -= HandleSplashCompleted;
    m_splashView.Completed += HandleSplashCompleted;
}
```

`UpdatePanelVisibility()`의 `Title` 분기를 다음처럼 변경하고 다른 패널 전환에서는
대기 플래그를 취소한다.

```csharp
if (panelType != LobbyPanelType.Title)
{
    m_isTitleEntrancePending = false;
}

case LobbyPanelType.Title:
    if (m_titlePanel != null)
    {
        m_titlePanel.SetActive(true);
        RequestTitleEntrance();
    }
    break;
```

조정 메서드를 추가한다.

```csharp
private void RequestTitleEntrance()
{
    if (m_titleView == null)
    {
        return;
    }

    if (m_splashView != null && !m_splashView.IsCompleted)
    {
        m_isTitleEntrancePending = true;
        return;
    }

    m_isTitleEntrancePending = false;
    m_titleView.PlayEntrance();
}

private void HandleSplashCompleted()
{
    if (!m_isTitleEntrancePending)
    {
        return;
    }

    m_isTitleEntrancePending = false;
    if (m_titlePanel != null && m_titlePanel.activeInHierarchy)
    {
        m_titleView?.PlayEntrance();
    }
}
```

`OnDestroy()`에서 구독을 해제한다.

```csharp
if (m_splashView != null)
{
    m_splashView.Completed -= HandleSplashCompleted;
}
```

모든 신규 메서드에는 프로젝트 XML 문서 규칙을 적용한다.

- [ ] **Step 4: 컴파일과 조정 테스트를 통과시킨다**

컴파일 완료 및 Console Error 0건을 확인한 뒤 실행한다.

```text
run_tests(
  mode="EditMode",
  test_names=["GW_Devpirot.Tests.LobbyTitleEntranceCoordinationTests"],
  include_failed_tests=true
)
```

Expected: 최초 타이틀 진입은 스플래시 완료 전 Sequence 없음, 완료 후 Sequence
생성, 이후 타이틀 재진입마다 새 Sequence 생성.

- [ ] **Step 5: Task 3 변경만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs \
  Assets/_Game/Tests/EditMode/LobbyTitleEntranceCoordinationTests.cs \
  Assets/_Game/Tests/EditMode/LobbyTitleEntranceCoordinationTests.cs.meta
git commit -m "기능: 스플래시와 타이틀 연출 연결"
```

### Task 4: TitleScene 직렬화 연결과 회귀 검증

**Files:**
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
- Modify: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs:168-207`

**Interfaces:**
- Consumes: `TitlePanelView.m_logoRect`, `TitlePanelView.m_logoCanvasGroup`, `LobbyUIView.m_splashView`
- Produces: 실제 TitleScene에서 실행 가능한 메인 진입 연출 연결

- [ ] **Step 1: 씬 직렬화 계약 테스트를 먼저 추가한다**

`TitleSceneMockupLayoutTests`에 다음 테스트를 추가한다.

```csharp
[Test]
public void TitleScene_SerializesMainEntranceAnimationReferences()
{
    GameObject logo = FindByRelativePath("Title_panel/Logo");
    CanvasGroup logoCanvasGroup = logo.GetComponent<CanvasGroup>();
    Assert.IsNotNull(logoCanvasGroup);

    TitlePanelView titleView = Object.FindFirstObjectByType<TitlePanelView>(
        FindObjectsInactive.Include);
    AssertSerializedReference(titleView, "m_logoRect", "Logo");
    AssertSerializedReference(titleView, "m_logoCanvasGroup", "Logo");

    LobbyUIView lobbyView = Object.FindFirstObjectByType<LobbyUIView>(
        FindObjectsInactive.Include);
    AssertSerializedReference(lobbyView, "m_splashView", "SplashPanel");
}
```

- [ ] **Step 2: 씬 계약 테스트가 연결 부재로 실패하는지 확인한다**

```text
run_tests(
  mode="EditMode",
  test_names=[
    "GW_Devpirot.Tests.TitleSceneMockupLayoutTests.TitleScene_SerializesMainEntranceAnimationReferences"
  ],
  include_failed_tests=true
)
```

Expected: `Logo`의 `CanvasGroup` 또는 신규 직렬화 참조가 없어 FAIL.

- [ ] **Step 3: Unity Editor API로 Logo와 View 참조를 연결한다**

Unity MCP `execute_code(action="execute", compiler="roslyn")`에 다음 코드를
실행한다.

```csharp
const string scenePath = "Assets/_Game/Scenes/TitleScene.unity";
var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
    scenePath,
    UnityEditor.SceneManagement.OpenSceneMode.Single);
var roots = scene.GetRootGameObjects();
var canvasRoot = System.Array.Find(roots, root => root.name == "[GameUI]");
if (canvasRoot == null)
{
    throw new System.InvalidOperationException("[GameUI]를 찾을 수 없습니다.");
}

var titlePanel = canvasRoot.transform.Find("Title_panel");
var logo = titlePanel != null ? titlePanel.Find("Logo") : null;
var splashPanel = canvasRoot.transform.Find("SplashPanel");
if (titlePanel == null || logo == null || splashPanel == null)
{
    throw new System.InvalidOperationException(
        "Title_panel, Logo 또는 SplashPanel을 찾을 수 없습니다.");
}

var logoCanvasGroup = logo.GetComponent<UnityEngine.CanvasGroup>();
if (logoCanvasGroup == null)
{
    logoCanvasGroup = UnityEditor.Undo.AddComponent<UnityEngine.CanvasGroup>(
        logo.gameObject);
}
logoCanvasGroup.alpha = 1f;
logoCanvasGroup.interactable = false;
logoCanvasGroup.blocksRaycasts = false;

var titleView = titlePanel.GetComponent<GW_Devpirot.UI.TitlePanelView>();
var titleSerialized = new UnityEditor.SerializedObject(titleView);
titleSerialized.FindProperty("m_logoRect").objectReferenceValue =
    logo.GetComponent<UnityEngine.RectTransform>();
titleSerialized.FindProperty("m_logoCanvasGroup").objectReferenceValue =
    logoCanvasGroup;
titleSerialized.ApplyModifiedProperties();

var lobbyView = UnityEngine.Object.FindFirstObjectByType<GW_Devpirot.UI.LobbyUIView>(
    UnityEngine.FindObjectsInactive.Include);
var splashView = splashPanel.GetComponent<GW_Devpirot.UI.SplashPanelView>();
var lobbySerialized = new UnityEditor.SerializedObject(lobbyView);
lobbySerialized.FindProperty("m_splashView").objectReferenceValue = splashView;
lobbySerialized.ApplyModifiedProperties();

UnityEditor.EditorUtility.SetDirty(titleView);
UnityEditor.EditorUtility.SetDirty(lobbyView);
UnityEditor.EditorUtility.SetDirty(logoCanvasGroup);
UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
return "TitleScene main entrance references wired.";
```

Expected: `TitleScene main entrance references wired.`

- [ ] **Step 4: 씬 diff를 검사하고 계약 테스트를 통과시킨다**

`git diff -- Assets/_Game/Scenes/TitleScene.unity`에서 다음 변경만 확인한다.

- `Logo`에 `CanvasGroup` 1개 추가
- `TitlePanelView.m_logoRect`, `m_logoCanvasGroup` 연결
- `LobbyUIView.m_splashView` 연결

다음 테스트를 실행한다.

```text
run_tests(
  mode="EditMode",
  test_names=[
    "GW_Devpirot.Tests.TitleSceneMockupLayoutTests",
    "GW_Devpirot.Tests.TitlePanelEntranceAnimationTests",
    "GW_Devpirot.Tests.LobbyTitleEntranceCoordinationTests",
    "GW_Devpirot.Tests.SplashPanelViewTests"
  ],
  include_failed_tests=true
)
```

Expected: 전체 PASS, 기존 목업 좌표와 가이드/스플래시 계약 유지.

- [ ] **Step 5: Play Mode에서 실제 연출 순서와 입력을 확인한다**

Unity MCP로 Play Mode에 진입하고 다음 순서로 확인한다.

1. 스플래시가 재생되는 동안 메인 버튼과 로고 진입이 시작되지 않는다.
2. 스플래시가 사라진 직후 `PLAY → OPTION → GUIDE → Logo` 순서로 진입한다.
3. 2.03초 전에는 버튼 클릭이 동작하지 않는다.
4. 2.03초 후 `PLAY`, `OPTION`, `GUIDE`와 호버가 정상 동작한다.
5. `LobbyPanelType.Main → Title` 전환 뒤 스플래시 없이 메인 연출이 다시 시작한다.

1920×1080 Game View에서 시작, 0.50초, 0.85초, 2.03초 프레임을
`Main.mp4`와 비교한다. Unity MCP 스크린샷이 생성한 정확한 신규 캡처 파일만
검증 후 제거하고 기존 파일은 삭제하지 않는다.

- [ ] **Step 6: 관련 회귀 검사와 하네스 검사를 실행한다**

EditMode 관련 회귀:

```text
run_tests(
  mode="EditMode",
  test_names=[
    "GW_Devpirot.Tests.TitleButtonHoverEffectTests",
    "GW_Devpirot.Tests.SplashSessionStateTests",
    "GW_Devpirot.Tests.TitleSceneMockupLayoutTests",
    "GW_Devpirot.Tests.TitlePanelEntranceAnimationTests",
    "GW_Devpirot.Tests.LobbyTitleEntranceCoordinationTests",
    "GW_Devpirot.Tests.SplashPanelViewTests"
  ],
  include_failed_tests=true
)
```

PlayMode 관련 회귀:

```text
run_tests(
  mode="PlayMode",
  test_names=["GW_Devpirot.Tests.TitleSceneStabilityTest"],
  init_timeout=120000,
  include_failed_tests=true
)
```

하네스:

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
```

Expected: 관련 테스트 전체 PASS, Unity Console Error 0건, 하네스 종료 코드 0.
Player Build는 실행하지 않는다.

- [ ] **Step 7: 최종 구현 범위만 커밋한다**

```bash
git add \
  Assets/_Game/Scenes/TitleScene.unity \
  Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs
git commit -m "기능: 타이틀 진입 연출 씬 연결"
```

커밋 뒤 반드시 다음을 확인한다.

```bash
git show --name-status --oneline HEAD
git status --short
```

Expected: Task 4의 두 파일만 마지막 커밋에 포함되고, 사용자 소유의 기존
`.DS_Store`, 솔루션 파일과 `.ua/` 상태는 그대로 보존된다.
