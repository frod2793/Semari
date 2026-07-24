# Room Waiting Panel Mockup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Room.mp4`의 룸 대기 화면과 2.03초 진입 연출을 기존 네트워크 기능이 연결된 `waitingRoomPanel`에 구현한다.

**Architecture:** `RoomWaitingPanelView`가 시작 상태, DOTween Sequence와 Inspector 속도를 소유하고 `LobbyUIView`가 패널 활성화 전 준비 및 활성화 후 재생을 요청한다. 기존 `PlayerWaitingCardView`와 프리팹은 카드 표시 기능을 유지한 채 영상 스타일로 재구성하고, 씬 레이아웃은 Unity Editor API로 저장한다.

**Tech Stack:** Unity 6000.3.19f1, uGUI, TextMeshPro, DOTween, VContainer, UnityEditor CustomEditor

## Global Constraints

- 기준 화면은 1920×1080이며 기준 연출 길이는 2.03초다.
- `Background_1.png`를 어둡게 표시해 영상 배경을 재현한다.
- BACK은 퇴장, JOIN은 준비 토글, GO는 게임 시작 기능을 유지한다.
- 플레이어 슬롯은 기존 네트워크 데이터와 `PlayerWaitingCardView`를 재사용한다.
- 패널 활성화 전 시작 상태를 적용하고 룸 패널 진입마다 재생한다.
- 연출 속도는 `0.1x~3.0x`, 기본 `1.0x`이며 Inspector에 노출한다.
- Inspector `연출 테스트` 버튼은 Play Mode이면서 View가 활성화된 경우에만 실행한다.
- 신규·변경 메서드에는 프로젝트 XML 문서 규칙과 작성자 `윤승종`을 적용한다.
- 기존 `TitleScene.unity` 더티 변경인 TMP style hash 2건과 `m_entranceSpeed: 0.5`는 사용자 소유이므로 커밋에서 제외한다.
- 자동 테스트, Console, PlayMode 시각 검증과 하네스는 사용자가 별도로 요청할 때까지 `not_run`으로 둔다.

---

### Task 1: 룸 패널 진입 연출 런타임

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/RoomWaitingPanelView.cs`
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs`

**Interfaces:**
- Produces: `public void PrepareEntranceState()`, `public void PlayEntrance()`
- Consumes: 기존 RoomWaiting 버튼과 플레이어 카드 슬롯

- [ ] **Step 1: RoomWaitingPanelView에 연출 참조와 속도 필드를 추가한다**

```csharp
using DG.Tweening;

[Header("진입 연출")]
[SerializeField, Range(0.1f, 3f)] private float m_entranceSpeed = 1f;
[SerializeField] private RectTransform m_backButtonRect;
[SerializeField] private RectTransform m_joinButtonRect;
[SerializeField] private RectTransform m_goButtonRect;
[SerializeField] private RectTransform m_titleRect;
[SerializeField] private CanvasGroup m_titleCanvasGroup;
[SerializeField] private RectTransform m_roomCodeRect;
[SerializeField] private CanvasGroup m_roomCodeCanvasGroup;

private const float k_SequenceDuration = 2.03f;
private const float k_ControlDuration = 0.20f;
private const float k_InfoStartTime = 0.20f;
private const float k_InfoDuration = 0.20f;
private const float k_CardStartTime = 0.50f;
private const float k_CardStagger = 0.10f;
private const float k_CardDuration = 0.35f;
private const float k_ControlOffset = 180f;
private const float k_CardOffsetY = -420f;

private Sequence m_entranceSequence;
private RectTransform[] m_cardRects;
private Vector2[] m_cardTargetPositions;
private Vector2 m_backTargetPosition;
private Vector2 m_joinTargetPosition;
private Vector2 m_goTargetPosition;
private Vector2 m_titleTargetPosition;
private Vector2 m_roomCodeTargetPosition;
private bool m_hasCachedEntranceState;
```

- [ ] **Step 2: 시작 상태 준비와 Sequence 재생을 구현한다**

```csharp
/// <summary>
/// [기능]: 룸 패널이 보이기 전에 컨트롤, 정보와 카드 슬롯을 진입 시작 상태로 준비합니다.
/// [작성자]: 윤승종
/// </summary>
public void PrepareEntranceState()
{
    StopEntrance();
    CacheEntranceTargets();

    if (!HasEntranceReferences())
    {
        Debug.LogError("[RoomWaitingPanelView] 룸 진입 연출의 필수 UI 참조가 누락되었습니다.");
        RestoreEntranceFinalState();
        return;
    }

    SetEntranceInteraction(false);
    m_backButtonRect.anchoredPosition = m_backTargetPosition + Vector2.left * k_ControlOffset;
    m_joinButtonRect.anchoredPosition = m_joinTargetPosition + Vector2.left * k_ControlOffset;
    m_goButtonRect.anchoredPosition = m_goTargetPosition + Vector2.right * k_ControlOffset;
    m_titleRect.anchoredPosition = m_titleTargetPosition + Vector2.up * 60f;
    m_titleCanvasGroup.alpha = 0f;
    m_roomCodeRect.anchoredPosition = m_roomCodeTargetPosition + Vector2.down * 60f;
    m_roomCodeCanvasGroup.alpha = 0f;

    for (int index = 0; index < m_cardRects.Length; index++)
    {
        m_cardRects[index].anchoredPosition =
            m_cardTargetPositions[index] + Vector2.up * k_CardOffsetY;
        m_cardRects[index].localScale = Vector3.one * 0.85f;
    }
}

/// <summary>
/// [기능]: Room.mp4 순서로 룸 대기 패널 진입 연출을 재생합니다.
/// [작성자]: 윤승종
/// </summary>
public void PlayEntrance()
{
    PrepareEntranceState();
    if (!HasEntranceReferences())
    {
        return;
    }

    m_entranceSequence = DOTween.Sequence()
        .SetId(this)
        .SetUpdate(true);

    m_entranceSequence.Insert(
        0f,
        m_backButtonRect.DOAnchorPos(m_backTargetPosition, k_ControlDuration)
            .SetEase(Ease.OutBack));
    m_entranceSequence.Insert(
        0f,
        m_joinButtonRect.DOAnchorPos(m_joinTargetPosition, k_ControlDuration)
            .SetEase(Ease.OutBack));
    m_entranceSequence.Insert(
        0f,
        m_goButtonRect.DOAnchorPos(m_goTargetPosition, k_ControlDuration)
            .SetEase(Ease.OutBack));
    m_entranceSequence.Insert(
        k_InfoStartTime,
        m_titleRect.DOAnchorPos(m_titleTargetPosition, k_InfoDuration)
            .SetEase(Ease.OutCubic));
    m_entranceSequence.Insert(
        k_InfoStartTime,
        m_titleCanvasGroup.DOFade(1f, k_InfoDuration));
    m_entranceSequence.Insert(
        k_InfoStartTime,
        m_roomCodeRect.DOAnchorPos(m_roomCodeTargetPosition, k_InfoDuration)
            .SetEase(Ease.OutCubic));
    m_entranceSequence.Insert(
        k_InfoStartTime,
        m_roomCodeCanvasGroup.DOFade(1f, k_InfoDuration));

    for (int index = 0; index < m_cardRects.Length; index++)
    {
        float startTime = k_CardStartTime + k_CardStagger * index;
        m_entranceSequence.Insert(
            startTime,
            m_cardRects[index].DOAnchorPos(m_cardTargetPositions[index], k_CardDuration)
                .SetEase(Ease.OutBack));
        m_entranceSequence.Insert(
            startTime,
            m_cardRects[index].DOScale(Vector3.one, k_CardDuration)
                .SetEase(Ease.OutBack));
    }

    m_entranceSequence.AppendInterval(
        Mathf.Max(0f, k_SequenceDuration - m_entranceSequence.Duration()));
    m_entranceSequence.timeScale = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);
    m_entranceSequence.OnComplete(HandleEntranceCompleted);
}
```

`CacheEntranceTargets()`는 최초 한 번 위 RectTransform 최종 좌표와
`m_playerListContent`의 첫 네 `RectTransform`을 배열로 캐시한다.
`SetEntranceInteraction(bool)`는 기존 세 Button과 `ButtonHoverEffect`를 함께
잠금/복구한다. `RestoreEntranceFinalState()`는 모든 좌표, 크기, alpha와 입력을
최종 상태로 복구한다. `OnDisable()`과 `OnDestroy()`에서 `StopEntrance()`를
호출한다. 각 메서드에는 XML 문서를 작성한다.

- [ ] **Step 3: LobbyUIView RoomWaiting 분기를 활성화 전 준비 순서로 변경한다**

```csharp
case LobbyPanelType.RoomWaiting:
    if (m_roomWaitingPanel != null)
    {
        m_roomWaitingView?.PrepareEntranceState();
        m_roomWaitingPanel.SetActive(true);
        m_roomWaitingView?.PlayEntrance();
    }
    break;
```

기존 `PlayPanelBounceAnimation(m_roomWaitingPanel)` 호출은 제거한다.

- [ ] **Step 4: 정적 diff를 확인하고 Task 1만 커밋한다**

```bash
git diff --check -- \
  Assets/_Game/Scripts/06_UI/Lobby/RoomWaitingPanelView.cs \
  Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs
git add \
  Assets/_Game/Scripts/06_UI/Lobby/RoomWaitingPanelView.cs \
  Assets/_Game/Scripts/06_UI/Lobby/LobbyUIView.cs
git commit -m "기능: 룸 대기 패널 진입 연출 추가"
```

Unity 컴파일과 자동 테스트는 `not_run`.

### Task 2: 플레이어 카드 영상 스타일

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/PlayerWaitingCardView.cs`
- Modify: `Assets/_Game/Prefabs/Player_Text (TMP).prefab`

**Interfaces:**
- Consumes: 기존 `Apply`, `SetEmpty`, `SetAccentColor`
- Produces: 참가자/빈 슬롯의 캐릭터 카드 표현

- [ ] **Step 1: 참가자 이미지와 빈 슬롯 표시 참조를 추가한다**

```csharp
[SerializeField] private Image m_portraitImage;
[SerializeField] private GameObject m_emptyStateRoot;

public void Apply(string displayName, bool isLocal, bool isReady, Color accentColor)
{
    if (m_portraitImage != null)
    {
        m_portraitImage.gameObject.SetActive(true);
    }
    if (m_emptyStateRoot != null)
    {
        m_emptyStateRoot.SetActive(false);
    }

    // 기존 accent, nickname, ready 갱신을 그대로 수행한다.
}

public void SetEmpty()
{
    if (m_portraitImage != null)
    {
        m_portraitImage.gameObject.SetActive(false);
    }
    if (m_emptyStateRoot != null)
    {
        m_emptyStateRoot.SetActive(true);
    }

    // 기존 텍스트 초기화를 그대로 수행한다.
}
```

변경 메서드 XML에 수정 내용을 기록한다.

- [ ] **Step 2: Unity Prefab API로 Player_Text 프리팹을 재구성한다**

Prefab root를 `118×200`으로 바꾸고 남색 카드 배경과 분홍 `Outline`을 적용한다.
기존 `PortraitPlaceholder` Image에는 `Icon.png` Sprite를 연결하고 상단
`96×112` 영역에 배치한다. 닉네임과 상태 텍스트는 하단 중앙에 배치한다.
`EmptyState` 자식을 만들고 `?` TMP 텍스트를 중앙에 배치한다.

`SerializedObject`로 다음 참조를 연결한다.

```text
m_portraitImage -> PortraitPlaceholder Image
m_emptyStateRoot -> EmptyState
```

Prefab은 `PrefabUtility.SaveAsPrefabAsset`으로 저장한다.

- [ ] **Step 3: 프리팹과 코드 변경만 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/06_UI/Lobby/PlayerWaitingCardView.cs \
  "Assets/_Game/Prefabs/Player_Text (TMP).prefab"
git commit -m "기능: 룸 플레이어 카드 목업 스타일 적용"
```

### Task 3: TitleScene 룸 레이아웃과 Inspector 테스트

**Files:**
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
- Create: `Assets/_Game/Scripts/Editor/UI/RoomWaitingPanelViewEditor.cs`
- Create: `Assets/_Game/Scripts/Editor/UI/RoomWaitingPanelViewEditor.cs.meta`

**Interfaces:**
- Consumes: Task 1 연출 직렬화 필드, Task 2 카드 프리팹
- Produces: Room.mp4 레이아웃과 Play Mode `연출 테스트` 버튼

- [ ] **Step 1: 기존 TitleScene 더티 기준을 보존한다**

```bash
git diff -- Assets/_Game/Scenes/TitleScene.unity > /tmp/gw-room-title-scene-baseline.patch
```

이 기준에는 TMP style hash 2건과 타이틀 `m_entranceSpeed: 0.5`만 있어야 한다.

- [ ] **Step 2: Unity Editor API로 waitingRoomPanel을 재구성한다**

씬의 기존 오브젝트를 다음 1920×1080 기준으로 배치한다.

```text
waitingRoomPanel Image: Background_1 Sprite, color RGBA (0.52, 0.40, 0.55, 1)
Leave_Button/BACK: anchor top-left, position (72, -58), size (138, 54)
Ready_Button/JOIN: anchor bottom-left, position (72, 58), size (138, 54)
Start_Button/GO!: anchor bottom-right, position (-112, 96), size (230, 130)
Roomname_Text: anchor bottom-center, position (0, 96), size (360, 100)
Player_count: anchor bottom-center, position (0, 42), size (260, 40)
PLayer_list_Scroll View: center, position (180, -20), size (760, 250)
Content: four horizontal slots, spacing 22, child alignment MiddleCenter
NewStealText: anchor top-right, position (-280, -58), size (340, 70)
```

표시 문구는 `BACK`, `JOIN`, `GO!`, `ROOM CODE`, `NEW STEAL`로 설정한다.
ROOM CODE의 실제 값은 기존 `m_roomNameText`, 인원은 기존
`m_playerCountText`가 계속 갱신한다. 필요한 `CanvasGroup`을 정보 그룹에 추가하고
Task 1의 모든 직렬화 참조를 연결한다.

- [ ] **Step 3: Play Mode 전용 Custom Editor를 추가한다**

```csharp
using GW_Devpirot.UI;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.UI
{
    /// <summary>
    /// [기능]: RoomWaitingPanelView 기본 설정과 Play Mode 연출 테스트를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(RoomWaitingPanelView))]
    public sealed class RoomWaitingPanelViewEditor : UnityEditor.Editor
    {
        /// <summary>
        /// [기능]: 기본 Inspector와 Play Mode 전용 연출 테스트 버튼을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            RoomWaitingPanelView roomView = (RoomWaitingPanelView)target;
            bool canPlay = Application.isPlaying && roomView.isActiveAndEnabled;
            using (new EditorGUI.DisabledScope(!canPlay))
            {
                if (GUILayout.Button("연출 테스트"))
                {
                    roomView.PlayEntrance();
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

- [ ] **Step 4: 사용자 소유 씬 hunks를 staged 변경에서 제외한다**

```bash
git add Assets/_Game/Scenes/TitleScene.unity
git apply --cached -R /tmp/gw-room-title-scene-baseline.patch
git add \
  Assets/_Game/Scripts/Editor/UI/RoomWaitingPanelViewEditor.cs \
  Assets/_Game/Scripts/Editor/UI/RoomWaitingPanelViewEditor.cs.meta
git diff --cached --check
git diff --cached -- Assets/_Game/Scenes/TitleScene.unity
```

Expected: staged 씬 diff에는 룸 패널 레이아웃과 연출 참조만 있고 TMP style hash와
타이틀 `m_entranceSpeed: 0.5`는 없다.

- [ ] **Step 5: Task 3만 커밋한다**

```bash
git commit -m "기능: 룸 대기 패널 영상 레이아웃 적용"
git show --name-status --oneline HEAD
git status --short
```

### Task 4: 요청 시 수행할 보류 검증

**Files:**
- Test: `Assets/_Game/Tests/EditMode`

**Interfaces:**
- Consumes: Tasks 1~3 구현
- Produces: 컴파일, 자동 테스트와 시각 비교 근거

- [ ] **Step 1: 사용자 요청 전에는 검증을 실행하지 않는다**

```text
Unity compile: not_run
Console Error check: not_run
EditMode tests: not_run
PlayMode visual comparison: not_run
Harness: not_run
```

- [ ] **Step 2: 요청 시 1920×1080 Play Mode에서 비교한다**

```text
0.00초: 완성 UI 선노출 없음
0.20초: BACK/JOIN/GO 도착
0.40초: NEW STEAL/ROOM CODE 도착
0.50초 이후: 네 카드가 왼쪽부터 순차 진입
2.03초: 입력과 호버 복구
재진입 및 Inspector 버튼: 처음부터 재생
```
