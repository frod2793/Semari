# Title Splash Panel Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 앱 실행 세션의 최초 `TitleScene` 진입에서 이미지 기반 2.03초 스플래시를 재생한 뒤 기존 타이틀 화면을 표시한다.

**Architecture:** 순수 C# `SplashSessionState`를 `RootLifetimeScope`의 Singleton으로 등록해 씬 재진입 여부를 기억한다. `SplashPanelView`는 기존 타이틀 위의 독립적인 uGUI 오버레이에서 DOTween Sequence만 소유하며, `LobbyUIView`의 패널 라우팅은 변경하지 않는다.

**Tech Stack:** Unity 6000.3.19f1, uGUI, VContainer, DOTween, NUnit/EditMode, Unity MCP

## Global Constraints

- 시각 기준은 `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4`의 1920×1080, 2.03초 연출이다.
- 런타임에는 `Splash.png`와 `Splash_Title.png`만 사용하고 `VideoPlayer` 의존성을 추가하지 않는다.
- 스플래시는 애플리케이션 실행 세션당 최초 1회만 재생하며 PlayerPrefs나 파일에 상태를 저장하지 않는다.
- 입력 스킵 기능을 추가하지 않는다.
- 기존 `Title_panel`, 타이틀 버튼, 설정, 가이드와 로비 패널 전환 동작을 변경하지 않는다.
- `SplashPanel`은 기존 UI보다 위에서 화면과 입력을 가리며 완료 또는 실패 시 반드시 입력 차단을 해제한다.
- DOTween 연출은 `Time.timeScale`과 독립적으로 실행하고 View가 소유한 Sequence만 정리한다.
- 씬 변경은 YAML 일괄 편집이 아니라 Unity Editor API 또는 Unity MCP로 수행한다.
- 사용자 제공 Splash 리소스 내용은 수정하지 않고 Import 설정과 씬 참조만 구성한다.
- 현재 작업트리의 무관한 변경은 스테이징하거나 수정하지 않는다.
- Player Build는 실행하지 않는다.

---

## File Structure

- Create: `Assets/_Game/Scripts/06_UI/Lobby/SplashSessionState.cs`
  - 실행 세션에서 스플래시 최초 재생 여부만 관리하는 순수 C# 상태다.
- Create: `Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs`
  - 직렬화 참조 검증, DOTween Sequence, 완료·실패 시 패널 종료를 담당한다.
- Modify: `Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs`
  - `SplashSessionState`를 `Lifetime.Singleton`으로 등록한다.
- Modify: `Assets/_Game/Scripts/00_Systems/LobbyLifetimeScope.cs`
  - 씬의 `SplashPanelView`를 계층 검색으로 등록한다.
- Create: `Assets/_Game/Tests/EditMode/SplashSessionStateTests.cs`
  - 세션 상태의 최초 1회 계약을 검증한다.
- Create: `Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs`
  - Sequence 길이, 완료 후 비활성화, 두 번째 진입 생략을 검증한다.
- Modify: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`
  - Splash 계층, Sprite, 레이아웃, 렌더 순서와 직렬화 연결을 검증한다.
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
  - `[GameUI]` 최상단에 `SplashPanel/Background/SplashTitle`을 배치한다.
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash.png.meta`
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png`
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png.meta`
  - 두 PNG를 UI Sprite로 가져온다.
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4`
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4.meta`
  - MP4는 런타임 연결 없이 시각 기준 자료로 보존한다.

### Task 1: 실행 세션 최초 1회 상태 구현

**Files:**
- Create: `Assets/_Game/Scripts/06_UI/Lobby/SplashSessionState.cs`
- Create: `Assets/_Game/Scripts/06_UI/Lobby/SplashSessionState.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/SplashSessionStateTests.cs`
- Create: `Assets/_Game/Tests/EditMode/SplashSessionStateTests.cs.meta`
- Modify: `Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs`

**Interfaces:**
- Consumes: VContainer `RootLifetimeScope`
- Produces: `GW_Devpirot.UI.SplashSessionState.TryBeginSplash(): bool`

- [ ] **Step 1: 최초 1회 계약의 실패 테스트를 작성한다**

`SplashSessionStateTests.cs`를 다음 내용으로 작성한다.

```csharp
using GW_Devpirot.UI;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 실행 세션의 스플래시 최초 1회 재생 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SplashSessionStateTests
    {
        /// <summary>
        /// [기능]: 첫 요청만 재생을 허용하고 이후 요청은 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginSplash_AllowsOnlyFirstRequest()
        {
            SplashSessionState state = new();

            Assert.IsTrue(state.TryBeginSplash());
            Assert.IsFalse(state.TryBeginSplash());
            Assert.IsFalse(state.TryBeginSplash());
        }
    }
}
```

- [ ] **Step 2: 테스트를 실행해 타입 부재 실패를 확인한다**

Run: Unity Test Runner EditMode
`GW_Devpirot.Tests.SplashSessionStateTests`

Expected: `SplashSessionState` 타입을 찾을 수 없어 테스트 어셈블리 컴파일이 실패한다.

- [ ] **Step 3: 최소 세션 상태를 구현한다**

`SplashSessionState.cs`를 다음 내용으로 작성한다.

```csharp
namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 애플리케이션 실행 세션의 스플래시 재생 여부를 관리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SplashSessionState
    {
        private bool m_hasBegun;

        /// <summary>
        /// [기능]: 최초 호출에만 스플래시 재생 권한을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>이번 호출이 최초 재생이면 true, 이미 소비했으면 false입니다.</returns>
        public bool TryBeginSplash()
        {
            if (m_hasBegun)
            {
                return false;
            }

            m_hasBegun = true;
            return true;
        }
    }
}
```

- [ ] **Step 4: RootLifetimeScope에 세션 상태를 등록한다**

`RootLifetimeScope.cs`에 `using GW_Devpirot.UI;`를 추가하고 `Configure`의 전역 서비스 등록 영역에 다음 한 줄을 추가한다.

```csharp
builder.Register<SplashSessionState>(Lifetime.Singleton);
```

- [ ] **Step 5: Unity가 신규 스크립트와 테스트의 `.meta`를 생성하도록 갱신한다**

Unity MCP의 AssetDatabase 갱신 경로를 사용해 두 `.meta`를 생성한다. GUID를 수동 작성하지 않는다. `editor_state.is_compiling=false`까지 확인한 뒤 Console Error를 읽는다.

Expected: 컴파일 오류 0건.

- [ ] **Step 6: 상태 테스트가 통과하는지 확인한다**

Run: Unity Test Runner EditMode
`GW_Devpirot.Tests.SplashSessionStateTests`

Expected: `1 passed, 0 failed`.

- [ ] **Step 7: 세션 상태 변경만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs \
  Assets/_Game/Scripts/06_UI/Lobby/SplashSessionState.cs \
  Assets/_Game/Scripts/06_UI/Lobby/SplashSessionState.cs.meta \
  Assets/_Game/Tests/EditMode/SplashSessionStateTests.cs \
  Assets/_Game/Tests/EditMode/SplashSessionStateTests.cs.meta
git commit -m "기능: 타이틀 스플래시 세션 상태 추가"
```

### Task 2: 독립적인 SplashPanelView 연출 구현

**Files:**
- Create: `Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs`
- Create: `Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs.meta`
- Create: `Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs`
- Create: `Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs.meta`
- Modify: `Assets/_Game/Scripts/00_Systems/LobbyLifetimeScope.cs`

**Interfaces:**
- Consumes: `SplashSessionState.TryBeginSplash(): bool`
- Produces: `SplashPanelView.Initialize(SplashSessionState)`, 2.03초 DOTween Sequence와 종료 시 패널 비활성화

- [ ] **Step 1: View 연출의 실패 테스트를 작성한다**

`SplashPanelViewTests.cs`는 비활성 테스트 오브젝트를 만들고 `SerializedObject`로 실제 직렬화 필드를 연결한다. 핵심 테스트를 다음과 같이 작성한다.

```csharp
using System.Reflection;
using DG.Tweening;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 스플래시 View의 재생 길이와 종료 동작을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SplashPanelViewTests
    {
        private GameObject m_root;
        private SplashPanelView m_view;

        /// <summary>
        /// [기능]: 각 테스트에서 실제 uGUI 계층과 직렬화 참조를 구성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            m_root = new GameObject(
                "SplashPanel",
                typeof(RectTransform),
                typeof(CanvasGroup));
            m_root.SetActive(false);

            GameObject background = new(
                "Background",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            background.transform.SetParent(m_root.transform, false);

            GameObject title = new(
                "SplashTitle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup));
            title.transform.SetParent(m_root.transform, false);

            m_view = m_root.AddComponent<SplashPanelView>();
            SerializedObject serializedView = new(m_view);
            serializedView.FindProperty("m_panelRoot").objectReferenceValue = m_root;
            serializedView.FindProperty("m_panelCanvasGroup").objectReferenceValue =
                m_root.GetComponent<CanvasGroup>();
            serializedView.FindProperty("m_backgroundImage").objectReferenceValue =
                background.GetComponent<Image>();
            serializedView.FindProperty("m_splashTitleImage").objectReferenceValue =
                title.GetComponent<Image>();
            serializedView.FindProperty("m_titleCanvasGroup").objectReferenceValue =
                title.GetComponent<CanvasGroup>();
            serializedView.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// [기능]: 테스트가 만든 트윈과 오브젝트를 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            DOTween.Kill(m_view, false);
            Object.DestroyImmediate(m_root);
        }

        /// <summary>
        /// [기능]: 최초 재생이 2.03초이고 완료 뒤 패널을 숨기는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Start_FirstRequest_PlaysTwoSecondSequenceAndHidesPanel()
        {
            m_view.Initialize(new SplashSessionState());
            m_root.SetActive(true);
            InvokeStart();

            Sequence sequence = GetSequence();
            Assert.IsNotNull(sequence);
            Assert.That(sequence.Duration(), Is.EqualTo(2.03f).Within(0.01f));

            sequence.Complete(true);
            Assert.IsFalse(m_root.activeSelf);
            Assert.IsFalse(m_root.GetComponent<CanvasGroup>().blocksRaycasts);
        }

        /// <summary>
        /// [기능]: 이미 소비한 세션에서는 연출 없이 즉시 패널을 숨기는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Start_ConsumedSession_HidesWithoutSequence()
        {
            SplashSessionState state = new();
            Assert.IsTrue(state.TryBeginSplash());
            m_view.Initialize(state);
            m_root.SetActive(true);

            InvokeStart();

            Assert.IsFalse(m_root.activeSelf);
            Assert.IsNull(GetSequence());
        }

        private void InvokeStart()
        {
            MethodInfo start = typeof(SplashPanelView).GetMethod(
                "Start",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(start);
            start.Invoke(m_view, null);
        }

        private Sequence GetSequence()
        {
            FieldInfo field = typeof(SplashPanelView).GetField(
                "m_sequence",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            return field.GetValue(m_view) as Sequence;
        }
    }
}
```

- [ ] **Step 2: 테스트를 실행해 View 타입 부재 실패를 확인한다**

Run: Unity Test Runner EditMode
`GW_Devpirot.Tests.SplashPanelViewTests`

Expected: `SplashPanelView` 타입을 찾을 수 없어 테스트 어셈블리 컴파일이 실패한다.

- [ ] **Step 3: SplashPanelView를 최소 구현한다**

`SplashPanelView.cs`를 다음 계약으로 작성한다.

```csharp
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 타이틀 진입 전 이미지 기반 스플래시 연출을 표시합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SplashPanelView : MonoBehaviour
    {
        private const float k_IntroDelay = 0.15f;
        private const float k_TitleEnterDuration = 0.45f;
        private const float k_HoldDuration = 1.15f;
        private const float k_FadeDuration = 0.28f;
        private const float k_TitleStartOffsetY = -80f;

        [Header("스플래시 UI")]
        [SerializeField] private GameObject m_panelRoot;
        [SerializeField] private CanvasGroup m_panelCanvasGroup;
        [SerializeField] private Image m_backgroundImage;
        [SerializeField] private Image m_splashTitleImage;
        [SerializeField] private CanvasGroup m_titleCanvasGroup;

        private SplashSessionState m_sessionState;
        private Sequence m_sequence;

        /// <summary>
        /// [기능]: 실행 세션 상태를 주입받습니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="sessionState">스플래시 최초 재생 상태입니다.</param>
        [Inject]
        public void Initialize(SplashSessionState sessionState)
        {
            m_sessionState = sessionState;
        }

        /// <summary>
        /// [기능]: 최초 진입이면 스플래시를 재생하고 재진입이면 즉시 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            if (m_sessionState != null && !m_sessionState.TryBeginSplash())
            {
                HideImmediate();
                return;
            }

            if (m_sessionState == null)
            {
                Debug.LogWarning("[SplashPanelView] 세션 상태가 없어 현재 씬에서 스플래시를 재생합니다.");
            }

            if (!HasRequiredReferences())
            {
                Debug.LogError("[SplashPanelView] 필수 UI 참조가 누락되어 스플래시를 종료합니다.");
                HideImmediate();
                return;
            }

            PlaySequence();
        }

        /// <summary>
        /// [기능]: 원본 영상과 같은 2.03초 타이틀 진입 Sequence를 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PlaySequence()
        {
            RectTransform titleRect = m_splashTitleImage.rectTransform;
            Vector2 targetPosition = titleRect.anchoredPosition;

            m_panelRoot.SetActive(true);
            m_panelCanvasGroup.alpha = 1f;
            m_panelCanvasGroup.blocksRaycasts = true;
            m_panelCanvasGroup.interactable = false;
            m_titleCanvasGroup.alpha = 0f;
            titleRect.anchoredPosition =
                targetPosition + new Vector2(0f, k_TitleStartOffsetY);
            titleRect.localScale = Vector3.one * 0.9f;

            m_sequence = DOTween.Sequence()
                .SetId(this)
                .SetUpdate(true)
                .AppendInterval(k_IntroDelay)
                .Append(titleRect.DOAnchorPos(targetPosition, k_TitleEnterDuration)
                    .SetEase(Ease.OutBack))
                .Join(titleRect.DOScale(Vector3.one, k_TitleEnterDuration)
                    .SetEase(Ease.OutBack))
                .Join(m_titleCanvasGroup.DOFade(1f, k_TitleEnterDuration))
                .AppendInterval(k_HoldDuration)
                .Append(m_panelCanvasGroup.DOFade(0f, k_FadeDuration))
                .OnComplete(HideImmediate);
        }

        /// <summary>
        /// [기능]: 필수 직렬화 참조가 모두 유효한지 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>모든 참조가 유효하면 true입니다.</returns>
        private bool HasRequiredReferences()
        {
            return m_panelRoot != null
                && m_panelCanvasGroup != null
                && m_backgroundImage != null
                && m_splashTitleImage != null
                && m_titleCanvasGroup != null;
        }

        /// <summary>
        /// [기능]: 스플래시의 입력 차단을 해제하고 패널을 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HideImmediate()
        {
            if (m_panelCanvasGroup != null)
            {
                m_panelCanvasGroup.alpha = 0f;
                m_panelCanvasGroup.blocksRaycasts = false;
            }

            GameObject target = m_panelRoot != null ? m_panelRoot : gameObject;
            target.SetActive(false);
        }

        /// <summary>
        /// [기능]: View가 파괴될 때 자신이 소유한 Sequence만 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            if (m_sequence != null)
            {
                m_sequence.Kill(false);
                m_sequence = null;
            }
        }
    }
}
```

- [ ] **Step 4: LobbyLifetimeScope에 SplashPanelView를 등록한다**

`LobbyLifetimeScope.Configure`의 View 등록 영역에 다음 한 줄을 추가한다.

```csharp
builder.RegisterComponentInHierarchy<SplashPanelView>().AsSelf();
```

- [ ] **Step 5: Unity 컴파일과 View 테스트를 확인한다**

Unity가 신규 `.meta`를 생성하도록 갱신하고 `editor_state.is_compiling=false`까지 기다린다. Console Error를 읽는다.

Run: Unity Test Runner EditMode
`GW_Devpirot.Tests.SplashPanelViewTests`

Expected: `2 passed, 0 failed`, 컴파일 오류 0건.

- [ ] **Step 6: View 구현만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/00_Systems/LobbyLifetimeScope.cs \
  Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs \
  Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs.meta \
  Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs \
  Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs.meta
git commit -m "기능: 타이틀 스플래시 이미지 연출 추가"
```

### Task 3: Splash 리소스와 TitleScene 오버레이 배치

**Files:**
- Modify: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash.png.meta`
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png`
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png.meta`
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4`
- Add: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4.meta`
- Modify: `Assets/_Game/Scenes/TitleScene.unity`

**Interfaces:**
- Consumes: `SplashPanelView`의 다섯 직렬화 필드
- Produces: `[GameUI]/SplashPanel/Background/SplashTitle` 씬 계층과 승인된 Sprite 참조

- [ ] **Step 1: 씬 배치의 실패 계약 테스트를 추가한다**

`TitleSceneMockupLayoutTests.cs`에 다음 테스트를 추가한다.

```csharp
[Test]
public void TitleScene_HasTopmostSplashOverlayWithApprovedSprites()
{
    GameObject splashPanel = FindByRelativePath("SplashPanel");
    CanvasGroup panelCanvasGroup = splashPanel.GetComponent<CanvasGroup>();
    SplashPanelView view = splashPanel.GetComponent<SplashPanelView>();
    Image background = FindByRelativePath("SplashPanel/Background").GetComponent<Image>();
    Image title = FindByRelativePath("SplashPanel/SplashTitle").GetComponent<Image>();
    AspectRatioFitter fitter = background.GetComponent<AspectRatioFitter>();

    Assert.IsTrue(splashPanel.activeSelf);
    Assert.AreEqual(
        splashPanel.transform.parent.childCount - 1,
        splashPanel.transform.GetSiblingIndex(),
        "SplashPanel은 [GameUI]의 최상단 렌더 순서여야 합니다.");
    Assert.IsNotNull(panelCanvasGroup);
    Assert.IsTrue(panelCanvasGroup.blocksRaycasts);
    Assert.IsNotNull(view);
    Assert.AreEqual(
        "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash.png",
        AssetDatabase.GetAssetPath(background.sprite));
    Assert.AreEqual(
        "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png",
        AssetDatabase.GetAssetPath(title.sprite));
    Assert.IsNotNull(fitter);
    Assert.AreEqual(AspectRatioFitter.AspectMode.EnvelopeParent, fitter.aspectMode);
    Assert.That(fitter.aspectRatio, Is.EqualTo(16f / 9f).Within(0.001f));

    AssertSerializedReference(view, "m_panelRoot", "SplashPanel");
    AssertSerializedReference(view, "m_panelCanvasGroup", "SplashPanel");
    AssertSerializedReference(view, "m_backgroundImage", "Background");
    AssertSerializedReference(view, "m_splashTitleImage", "SplashTitle");
    AssertSerializedReference(view, "m_titleCanvasGroup", "SplashTitle");
}
```

기존 `AssertSerializedReference`의 첫 매개변수를 `Object view`로 일반화하고 `view.GetType()`으로 필드를 조회해 `TitlePanelView`와 `SplashPanelView`가 함께 사용할 수 있게 한다.

```csharp
private static void AssertSerializedReference(
    Object view,
    string fieldName,
    string expectedObjectName)
{
    FieldInfo field = view.GetType().GetField(
        fieldName,
        BindingFlags.Instance | BindingFlags.NonPublic);
    Assert.IsNotNull(field);
    Object value = field.GetValue(view) as Object;
    Assert.IsNotNull(value);
    Assert.AreEqual(expectedObjectName, value.name);
}
```

- [ ] **Step 2: 테스트를 실행해 SplashPanel 부재 실패를 확인한다**

Run: Unity Test Runner EditMode
`GW_Devpirot.Tests.TitleSceneMockupLayoutTests.TitleScene_HasTopmostSplashOverlayWithApprovedSprites`

Expected: `[GameUI]/SplashPanel`을 찾을 수 없어 실패하며 컴파일 오류는 없어야 한다.

- [ ] **Step 3: 두 PNG의 Import 설정을 UI Sprite로 변경한다**

Unity Editor API 또는 MCP로 두 `TextureImporter`에 다음 값을 적용한다.

```csharp
importer.textureType = TextureImporterType.Sprite;
importer.spriteImportMode = SpriteImportMode.Single;
importer.mipmapEnabled = false;
importer.alphaIsTransparency = true;
importer.SaveAndReimport();
```

`Splash.png`와 `Splash_Title.png`만 변경한다. MP4 Import 설정은 기본값을 유지한다.

- [ ] **Step 4: Unity Editor API로 SplashPanel 계층을 만든다**

활성 `TitleScene`의 `[GameUI]` 아래 마지막 자식으로 다음 값을 적용한다.

```text
SplashPanel
  RectTransform: anchors (0,0)-(1,1), offsets 0
  CanvasGroup: alpha 1, interactable false, blocksRaycasts true
  SplashPanelView

Background
  RectTransform: centered, size 1920×1080
  Image: Splash.png, preserveAspect false, raycastTarget true
  AspectRatioFitter: EnvelopeParent, aspectRatio 1.7777778

SplashTitle
  RectTransform: anchor/pivot center, anchoredPosition (0,-40), size 377×73
  Image: Splash_Title.png, preserveAspect true, raycastTarget false
  CanvasGroup: alpha 1, interactable false, blocksRaycasts false
```

`SplashPanelView` 직렬화 필드를 각각 `SplashPanel`, 루트 `CanvasGroup`, `Background` Image, `SplashTitle` Image, `SplashTitle` CanvasGroup에 연결한다. `SplashPanel`을 활성 상태로 저장하고 Scene을 저장한다.

- [ ] **Step 5: 씬 직렬화 크기와 의도한 변경 범위를 확인한다**

```bash
git diff --numstat -- Assets/_Game/Scenes/TitleScene.unity
git diff --check -- \
  Assets/_Game/Scenes/TitleScene.unity \
  Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs
```

Expected: `TitleScene.unity`는 Splash 계층 추가에 해당하는 제한된 diff이며 `git diff --check` 오류가 없다.

- [ ] **Step 6: 씬 계약 테스트를 통과시킨다**

Run: Unity Test Runner EditMode
`GW_Devpirot.Tests.TitleSceneMockupLayoutTests`

Expected: 기존 타이틀 계약을 포함해 `7 passed, 0 failed`.

- [ ] **Step 7: 리소스와 씬 배치를 커밋한다**

```bash
git add \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4 \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Mockups/Splash.mp4.meta \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash.png \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash.png.meta \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Splash_Title.png.meta \
  Assets/_Game/Scenes/TitleScene.unity \
  Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs
git commit -m "기능: 타이틀 진입 스플래시 패널 배치"
```

### Task 4: 통합 검증과 실제 연출 확인

**Files:**
- Verify: `Assets/_Game/Scripts/00_Systems/RootLifetimeScope.cs`
- Verify: `Assets/_Game/Scripts/00_Systems/LobbyLifetimeScope.cs`
- Verify: `Assets/_Game/Scripts/06_UI/Lobby/SplashSessionState.cs`
- Verify: `Assets/_Game/Scripts/06_UI/Lobby/SplashPanelView.cs`
- Verify: `Assets/_Game/Scenes/TitleScene.unity`
- Verify: `Assets/_Game/Tests/EditMode/SplashSessionStateTests.cs`
- Verify: `Assets/_Game/Tests/EditMode/SplashPanelViewTests.cs`
- Verify: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`

**Interfaces:**
- Consumes: Task 1~3의 상태, View, 씬 연결
- Produces: 컴파일·테스트·Play Mode·시각 검증 증거

- [ ] **Step 1: 관련 EditMode 테스트를 함께 실행한다**

Run: Unity Test Runner EditMode

```text
GW_Devpirot.Tests.SplashSessionStateTests
GW_Devpirot.Tests.SplashPanelViewTests
GW_Devpirot.Tests.TitleSceneMockupLayoutTests
GW_Devpirot.Tests.TitleButtonHoverEffectTests
```

Expected: `12 passed, 0 failed`.

- [ ] **Step 2: Unity 컴파일과 Console을 확인한다**

`mcpforunity://editor/state`에서 `is_compiling=false`, `is_domain_reload_pending=false`, `ready_for_tools=true`를 확인한다. 이후 Console의 Error를 읽어 실제 컴파일 오류가 0건인지 확인한다. Test Runner 결과 저장 안내처럼 정상 로그가 Exception으로 분류되면 메시지와 스택을 확인해 컴파일 오류와 구분한다.

- [ ] **Step 3: Play Mode에서 첫 재생의 중간 프레임을 확인한다**

`TitleScene`에서 Play Mode를 시작한다. `SplashPanelView.m_sequence`를 Reflection으로 얻어 일시정지한 뒤 `Goto(0.4f, true)`로 이동하고 Game View를 캡처한다.

Expected: 파란 물결 배경이 전체 화면을 채우고 AOSEA 타이틀이 아래에서 진입 중이며 기존 타이틀 UI는 보이지 않고 입력도 차단된다.

- [ ] **Step 4: Play Mode에서 완료 프레임과 재진입 생략을 확인한다**

같은 Sequence를 `Goto(2.03f, true)`로 완료한 뒤 Game View를 캡처한다.

Expected: `SplashPanel`이 비활성화되고 기존 `PLAY / OPTION / GUIDE` 타이틀이 보인다.

같은 Play 세션에서 `SplashPanel`을 다시 활성화하고 Reflection으로 `Start`를 호출한다.

Expected: `SplashSessionState`가 이미 소비되어 Sequence를 만들지 않고 같은 프레임에서 즉시 비활성화된다.

- [ ] **Step 5: 프로필 기반 하네스와 변경 범위를 확인한다**

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
git diff --check
git status --short
git log -4 --oneline
```

Expected: 하네스 종료 코드 0, 오류 0건. 무관한 기존 작업트리 변경은 그대로 남고 스플래시 구현 커밋에는 포함되지 않는다.

- [ ] **Step 6: 커밋별 실제 포함 파일을 확인한다**

```bash
git show --name-status HEAD
git show --name-status HEAD^
git show --name-status HEAD^^
```

Expected:

- 상태 커밋: Root 등록, `SplashSessionState`, 상태 테스트만 포함
- View 커밋: Lobby 등록, `SplashPanelView`, View 테스트만 포함
- 씬 커밋: Splash 리소스, `TitleScene`, 씬 계약 테스트만 포함

Player Build는 사용자가 요청하지 않았으므로 실행하지 않는다.
