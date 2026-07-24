# Main Title Entrance Inspector Controls Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 타이틀 활성화 첫 프레임의 완성 화면 노출을 제거하고, Inspector에서 연출 속도와 Play Mode 수동 재생을 제어한다.

**Architecture:** `TitlePanelView`가 최종 상태 캐시와 시작 상태 준비를 소유하고, `LobbyUIView`는 패널 활성화 전에 준비 API를 호출한다. Editor 전용 Custom Editor는 런타임 공개 API만 호출하며 연출 상태를 별도로 복제하지 않는다.

**Tech Stack:** Unity 6000.3.19f1, uGUI, DOTween, UnityEditor CustomEditor, C#

## Global Constraints

- `m_entranceSpeed` 범위는 `0.1f~3f`, 기본값은 `1f`이며 값이 클수록 빠르다.
- Inspector 테스트 버튼은 Play Mode이면서 대상 View가 활성 상태일 때만 실행한다.
- 기존 스플래시 완료 대기, 타이틀 재진입, 입력 잠금과 최종 상태 복구를 보존한다.
- 신규·변경 메서드는 프로젝트 XML 문서 규칙과 작성자 `윤승종`을 적용한다.
- 자동 테스트, Console 검사, PlayMode 검증과 하네스는 사용자가 별도로 요청할 때까지 `not_run`으로 둔다.
- 기존 사용자 소유 더티 파일은 수정·스테이징하지 않는다.

---

### Task 1: 첫 프레임 시작 상태와 속도 배율

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs`
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs`

**Interfaces:**
- Produces: `public void PrepareEntranceState()`
- Consumes: `TitlePanelView.PlayEntrance()`, 기존 스플래시 완료 조정 흐름

- [ ] **Step 1: TitlePanelView에 속도 필드와 시작 상태 준비 API를 추가한다**

직렬화 필드에 다음 값을 추가한다.

```csharp
[Header("진입 연출")]
[SerializeField, Range(0.1f, 3f)] private float m_entranceSpeed = 1f;
```

`PlayEntrance()`이 직접 시작 상태를 작성하던 부분을 공개 준비 메서드로 이동한다.

```csharp
/// <summary>
/// [기능]: 타이틀 패널이 보이기 전에 버튼, 로고와 입력을 진입 시작 상태로 준비합니다.
/// [작성자]: 윤승종
/// </summary>
public void PrepareEntranceState()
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
}
```

`PlayEntrance()`은 준비 API 호출 후 참조가 유효할 때만 Sequence를 만든다.

```csharp
public void PlayEntrance()
{
    PrepareEntranceState();
    if (!HasEntranceReferences())
    {
        return;
    }

    m_entranceSequence = DOTween.Sequence()
        .SetId(this)
        .SetRecyclable(false)
        .SetUpdate(true);

    // 기존 InsertButtonTween과 로고 Tween 삽입은 그대로 유지한다.
    m_entranceSequence.timeScale = Mathf.Max(0.1f, m_entranceSpeed);
    m_entranceSequence.OnComplete(HandleEntranceCompleted);
}
```

- [ ] **Step 2: LobbyUIView에서 활성화 전에 시작 상태를 준비한다**

Title 분기 순서를 다음과 같이 변경한다.

```csharp
case LobbyPanelType.Title:
    if (m_titlePanel != null)
    {
        m_titleView?.PrepareEntranceState();
        m_titlePanel.SetActive(true);
        RequestTitleEntrance();
    }
    break;
```

이 호출은 모든 패널을 비활성화한 직후 실행되므로 시작 위치 적용 프레임이 사용자에게
노출되지 않는다. `RequestTitleEntrance()`과 `HandleSplashCompleted()`의 기존
재생 시점은 변경하지 않는다.

- [ ] **Step 3: 변경 범위만 정적 자기검토한다**

```bash
git diff --check -- \
  Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs \
  Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs
git diff -- \
  Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs \
  Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs
```

Expected: 첫 프레임 준비, 속도 배율과 관련된 변경만 존재한다. Unity 컴파일과
테스트는 `not_run`.

- [ ] **Step 4: Task 1 파일만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs \
  Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs
git commit -m "기능: 타이틀 진입 준비와 속도 조절 추가"
```

### Task 2: Play Mode Inspector 연출 버튼

**Files:**
- Create: `Assets/_Game/Scripts/Editor/UI/TitlePanelViewEditor.cs`
- Create: `Assets/_Game/Scripts/Editor/UI/TitlePanelViewEditor.cs.meta`

**Interfaces:**
- Consumes: `TitlePanelView.PlayEntrance()`, `TitlePanelView.isActiveAndEnabled`
- Produces: Play Mode 전용 `연출 테스트` Inspector 버튼

- [ ] **Step 1: TitlePanelView 전용 Custom Editor를 추가한다**

```csharp
using GW_Devpirot.UI;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.UI
{
    /// <summary>
    /// [기능]: TitlePanelView 기본 설정과 Play Mode 진입 연출 테스트 버튼을 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(TitlePanelView))]
    public sealed class TitlePanelViewEditor : UnityEditor.Editor
    {
        /// <summary>
        /// [기능]: 기본 Inspector와 Play Mode 전용 연출 테스트 버튼을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("진입 연출 테스트", EditorStyles.boldLabel);

            TitlePanelView titleView = (TitlePanelView)target;
            bool canPlay = Application.isPlaying && titleView.isActiveAndEnabled;
            using (new EditorGUI.DisabledScope(!canPlay))
            {
                if (GUILayout.Button("연출 테스트"))
                {
                    titleView.PlayEntrance();
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "연출 테스트는 Play Mode에서만 사용할 수 있습니다.",
                    MessageType.Info);
            }
            else if (!titleView.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox(
                    "활성화된 TitlePanelView에서 연출을 테스트할 수 있습니다.",
                    MessageType.Warning);
            }
        }
    }
}
```

- [ ] **Step 2: Unity meta 파일을 생성한다**

Unity의 AssetDatabase 새로고침으로 `.meta`를 생성하고, Task 2의 두 파일 외에
새로운 변경이 생기지 않았는지 확인한다. Unity 컴파일과 Console 검사는 사용자의
별도 요청 전까지 결과를 완료 근거로 사용하지 않는다.

- [ ] **Step 3: Task 2 파일만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/Editor/UI/TitlePanelViewEditor.cs \
  Assets/_Game/Scripts/Editor/UI/TitlePanelViewEditor.cs.meta
git commit -m "기능: 타이틀 연출 인스펙터 테스트 추가"
```

### Task 3: 요청 시 수행할 보류 검증

**Files:**
- Test: `Assets/_Game/Tests/EditMode/TitlePanelEntranceAnimationTests.cs`
- Test: `Assets/_Game/Tests/EditMode/LobbyTitleEntranceCoordinationTests.cs`

**Interfaces:**
- Consumes: Task 1과 Task 2의 완료 구현
- Produces: 컴파일, 자동 테스트, Play Mode 수동 확인 근거

- [ ] **Step 1: 사용자가 검증을 요청하기 전에는 실행하지 않는다**

현재 완료 보고에는 아래 항목을 `not_run`으로 명시한다.

```text
Unity compile: not_run
Console Error check: not_run
EditMode tests: not_run
PlayMode visual/manual check: not_run
Harness: not_run
```

- [ ] **Step 2: 사용자 요청 시 관련 검증을 수행한다**

```text
TitlePanelEntranceAnimationTests
LobbyTitleEntranceCoordinationTests
SplashPanelViewTests
TitleSceneMockupLayoutTests
```

Play Mode에서는 다음을 확인한다.

```text
1. 패널 활성화 첫 프레임에 완성 UI가 번쩍 보이지 않는다.
2. 0.5x, 1.0x, 2.0x가 전체 연출과 입력 잠금 시간을 같은 비율로 바꾼다.
3. 활성 TitlePanelView Inspector의 연출 테스트 버튼이 매번 처음부터 재생한다.
4. Edit Mode 및 비활성 TitlePanelView에서는 버튼이 비활성화된다.
```
