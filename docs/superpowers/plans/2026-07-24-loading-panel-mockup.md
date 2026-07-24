# Loading Panel Mockup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Loading.mp4`의 1920×1080 최종 구성과 5.03초 로딩 연출을 기존 `LoadPanel`의 Show/Hide 흐름에 구현한다.

**Architecture:** `LoadingPanelView`가 표시 전 시작 상태, 0.4초 대기와 0.6초 페이드 Sequence, 반복 아이콘 회전과 동적 메시지 수명을 소유한다. `TitleScene`은 `Mockup_Loading.png`를 베이스로 사용하고 이미지에 박힌 하단 로딩 영역만 남색 패널과 기존 동적 아이콘/TMP로 덮는다.

**Tech Stack:** Unity 6000.3.19f1, uGUI, TextMeshPro, DOTween, UniTask, VContainer, UnityEditor CustomEditor

## Global Constraints

- 기준 영상은 1920×1080, 30fps, 5.03초다.
- `0.00~0.40초`는 시작 암전을 유지하고 `0.40~1.00초`에 최종 화면을 페이드 인한다.
- `LoadingPanelViewModel.Show/Hide` 이벤트 계약과 전체 화면 입력 차단을 유지한다.
- `Mockup_Loading.png`의 연구소 배경, 제목과 설명을 그대로 사용한다.
- 베이스 이미지의 하단 로딩 아이콘과 문구는 남색 패널로 덮고 동적 UI로 대체한다.
- 연출 속도는 `0.1x~3.0x`, 기본 `1.0x`이며 Inspector에 노출한다.
- Inspector `연출 테스트` 버튼은 Play Mode에서만 실행한다.
- 신규·변경 메서드는 프로젝트 XML 문서 규칙과 작성자 `윤승종`을 적용한다.
- 기존 사용자 소유 더티 파일과 룸 패널 변경을 보존한다.
- 자동 테스트, Console 확인과 Play Mode 시각 검증은 사용자가 요청할 때까지 `not_run`으로 둔다.

---

### Task 1: LoadingPanelView 영상 타임라인

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/LoadingPanelView.cs`

**Interfaces:**
- Consumes: `LoadingPanelViewModel.OnLoadingStateChanged`
- Produces: `public void PlayEntrance()`, Inspector 속도 `m_entranceSpeed`

- [ ] **Step 1: 진입 연출 참조, 상수와 런타임 상태를 추가한다**

```csharp
[Header("UI 참조")]
[SerializeField] private GameObject m_rootPanel;
[SerializeField] private CanvasGroup m_visualCanvasGroup;
[SerializeField] private TextMeshProUGUI m_loadingText;
[SerializeField] private RectTransform m_loadingIcon;

[Header("진입 연출")]
[SerializeField, Range(0.1f, 3f)] private float m_entranceSpeed = 1f;

private const float k_SequenceDuration = 5.03f;
private const float k_FadeStartTime = 0.40f;
private const float k_FadeDuration = 0.60f;
private const float k_IconRotationDuration = 1.00f;
private const int k_DotIntervalMilliseconds = 500;
private const string k_DefaultLoadingMessage = "LOADING";

private Sequence m_entranceSequence;
private string m_currentBaseText = k_DefaultLoadingMessage;
```

- [ ] **Step 2: 패널 활성화 전에 시작 상태를 준비하도록 이벤트 흐름을 변경한다**

```csharp
/// <summary>
/// [기능]: 로딩 상태를 받아 첫 프레임 상태를 준비한 뒤 패널 표시와 연출을 전환합니다.
/// [작성자]: 윤승종
/// </summary>
/// <param name="message">표시할 로딩 메시지입니다.</param>
/// <param name="isActive">로딩 패널 표시 여부입니다.</param>
private void HandleLoadingStateChanged(string message, bool isActive)
{
    if (!isActive)
    {
        StopAnimation();
        if (m_rootPanel != null)
        {
            m_rootPanel.SetActive(false);
        }
        return;
    }

    m_currentBaseText = string.IsNullOrWhiteSpace(message)
        ? k_DefaultLoadingMessage
        : message;
    PrepareEntranceState();
    if (m_rootPanel != null)
    {
        m_rootPanel.SetActive(true);
    }
    PlayEntrance();
}

/// <summary>
/// [기능]: 패널 활성화 전에 영상의 암전 시작 상태를 적용합니다.
/// [작성자]: 윤승종
/// </summary>
private void PrepareEntranceState()
{
    StopAnimation();
    if (m_visualCanvasGroup != null)
    {
        m_visualCanvasGroup.alpha = 0f;
        m_visualCanvasGroup.interactable = false;
        m_visualCanvasGroup.blocksRaycasts = true;
    }
    if (m_loadingIcon != null)
    {
        m_loadingIcon.localRotation = Quaternion.identity;
    }
}
```

- [ ] **Step 3: 5.03초 Sequence와 반복 연출을 구현한다**

```csharp
/// <summary>
/// [기능]: Loading.mp4의 페이드 타이밍과 반복 로딩 연출을 처음부터 재생합니다.
/// [작성자]: 윤승종
/// </summary>
public void PlayEntrance()
{
    PrepareEntranceState();
    if (m_visualCanvasGroup == null)
    {
        Debug.LogError("[LoadingPanelView] 로딩 연출 CanvasGroup 참조가 누락되었습니다.");
        return;
    }

    if (m_rootPanel != null && !m_rootPanel.activeSelf)
    {
        m_rootPanel.SetActive(true);
    }

    m_entranceSequence = DOTween.Sequence()
        .SetId(this)
        .SetUpdate(true);
    m_entranceSequence.Insert(
        k_FadeStartTime,
        DOTween.To(
            () => m_visualCanvasGroup.alpha,
            value => m_visualCanvasGroup.alpha = value,
            1f,
            k_FadeDuration).SetEase(Ease.InOutSine));
    m_entranceSequence.AppendInterval(
        Mathf.Max(0f, k_SequenceDuration - m_entranceSequence.Duration()));
    m_entranceSequence.timeScale = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);

    StartIconRotation();
    m_animationCts = new System.Threading.CancellationTokenSource();
    AnimateTextAsync(m_currentBaseText, m_animationCts.Token).Forget();
}

/// <summary>
/// [기능]: 영상의 고양이 아이콘을 설정 속도에 맞춰 계속 회전시킵니다.
/// [작성자]: 윤승종
/// </summary>
private void StartIconRotation()
{
    if (m_loadingIcon == null)
    {
        return;
    }

    float speed = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);
    m_iconRotationTween = m_loadingIcon
        .DOLocalRotate(
            new Vector3(0f, 0f, -360f),
            k_IconRotationDuration / speed,
            RotateMode.FastBeyond360)
        .SetEase(Ease.Linear)
        .SetLoops(-1, LoopType.Restart)
        .SetUpdate(true);
}
```

`AnimateTextAsync`의 대기 시간은
`Mathf.RoundToInt(k_DotIntervalMilliseconds / speed)`로 계산한다.
`StopAnimation()`은 취소 토큰, `m_iconRotationTween`과 `m_entranceSequence`를
모두 종료하고 null로 정리한다.

- [ ] **Step 4: Task 1 코드만 정적으로 확인하고 커밋한다**

```bash
git diff --check -- Assets/_Game/Scripts/06_UI/Lobby/LoadingPanelView.cs
git add Assets/_Game/Scripts/06_UI/Lobby/LoadingPanelView.cs
git commit -m "기능: 로딩 패널 영상 타임라인 추가"
```

Unity 컴파일과 자동 테스트는 `not_run`.

### Task 2: Play Mode Inspector 연출 버튼

**Files:**
- Create: `Assets/_Game/Scripts/Editor/UI/LoadingPanelViewEditor.cs`
- Create: `Assets/_Game/Scripts/Editor/UI/LoadingPanelViewEditor.cs.meta`

**Interfaces:**
- Consumes: Task 1 `LoadingPanelView.PlayEntrance()`
- Produces: Play Mode 전용 `연출 테스트` 버튼

- [ ] **Step 1: LoadingPanelView Custom Editor를 추가한다**

```csharp
using GW_Devpirot.UI;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.UI
{
    /// <summary>
    /// [기능]: LoadingPanelView 기본 설정과 Play Mode 연출 테스트를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(LoadingPanelView))]
    public sealed class LoadingPanelViewEditor : UnityEditor.Editor
    {
        /// <summary>
        /// [기능]: 기본 Inspector와 Play Mode 전용 연출 테스트 버튼을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            LoadingPanelView loadingView = (LoadingPanelView)target;
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("연출 테스트"))
                {
                    loadingView.PlayEntrance();
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "연출 테스트는 Play Mode에서만 사용할 수 있습니다.",
                    MessageType.Info);
            }
        }
    }
}
```

- [ ] **Step 2: Editor 스크립트만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/Editor/UI/LoadingPanelViewEditor.cs \
  Assets/_Game/Scripts/Editor/UI/LoadingPanelViewEditor.cs.meta
git commit -m "기능: 로딩 연출 Inspector 테스트 추가"
```

### Task 3: TitleScene 로딩 화면 구성

**Files:**
- Modify: `Assets/_Game/Scenes/TitleScene.unity`

**Interfaces:**
- Consumes: Task 1 직렬화 참조
- Produces: Loading.mp4 최종 레이아웃

- [ ] **Step 1: 현재 사용자 소유 TitleScene diff를 기준 파일로 보존한다**

```bash
git diff -- Assets/_Game/Scenes/TitleScene.unity \
  > /tmp/gw-loading-title-scene-baseline.patch
```

- [ ] **Step 2: Unity Editor API로 LoadPanel을 다음 구조로 재구성한다**

```text
LoadPanel
├─ MockupBackground
├─ DynamicLoadingCover
│  ├─ LoadingIcon
│  └─ LoadingText
└─ CanvasGroup
```

1920×1080 기준 값:

```text
LoadPanel Image: color #080A20FF, RaycastTarget true
MockupBackground: stretch full, Mockup_Loading.png, PreserveAspect false
DynamicLoadingCover: anchor bottom-stretch, height 110, color #080A20FF
LoadingIcon: anchor bottom-left, position (74, 55), size (82, 82), Icon.png
LoadingText: anchor bottom-left, position (235, 55), size (300, 70)
LoadingText value: LOADING..., font size 46, color #A7A6B8FF
LoadPanel CanvasGroup: alpha 1, interactable false, blocksRaycasts true
```

기존 `m_loadingText`와 `m_loadingIcon` 참조는 재구성한 동적 UI에 연결하고,
`m_visualCanvasGroup`은 `LoadPanel`의 CanvasGroup에 연결한다.
`m_entranceSpeed`는 `1`로 저장한다.

- [ ] **Step 3: 사용자 소유 씬 hunks를 staged 변경에서 제외한다**

```bash
git add Assets/_Game/Scenes/TitleScene.unity
git apply --cached -R /tmp/gw-loading-title-scene-baseline.patch
git diff --cached --check
git diff --cached -- Assets/_Game/Scenes/TitleScene.unity
```

Expected: staged 씬 diff에는 `LoadPanel` 구조, 직렬화 참조와 로딩 레이아웃만 있다.

- [ ] **Step 4: Task 3만 커밋한다**

```bash
git commit -m "기능: 로딩 패널 목업 레이아웃 적용"
git show --name-status --oneline HEAD
git status --short
```

### Task 4: 요청 시 수행할 보류 검증

**Files:**
- Test: `Assets/_Game/Tests/EditMode`

**Interfaces:**
- Consumes: Tasks 1~3
- Produces: 요청 시 컴파일 및 시각 근거

- [ ] **Step 1: 사용자 요청 전에는 검증을 실행하지 않는다**

```text
Unity compile: not_run
Console Error check: not_run
EditMode tests: not_run
PlayMode visual comparison: not_run
Harness: not_run
```

- [ ] **Step 2: 요청 시 Loading.mp4 기준으로 비교한다**

```text
0.00초: 짙은 남색 시작 화면
0.40초: 최종 화면 페이드 시작
1.00초: 최종 화면 도착
1.00~5.03초: 화면 유지, 아이콘과 로딩 문구 반복
재표시 및 Inspector 버튼: 첫 프레임부터 다시 재생
Show/Hide: 동적 메시지와 입력 차단 유지
```
