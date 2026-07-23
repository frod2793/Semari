# Main Title Mockup Layout Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `TitleScene` 첫 화면의 모든 시각 요소를 1920×1080 메인 시안과 일치시키고, 기존 종료 버튼을 실제 가이드 팝업 버튼으로 교체한다.

**Architecture:** 기존 `TitlePanelView → LobbyViewModel` 흐름은 `PLAY`에 유지하고, 설정과 가이드는 View 전용 패널 표시로 처리한다. 배경·로고·가이드 이미지는 프로젝트 소유 리소스를 사용하며, 씬 변경은 Unity Editor API/MCP로 수행해 직렬화 참조를 보존한다.

**Tech Stack:** Unity 6000.3.19f1, uGUI, TextMeshPro, DOTween, NUnit/EditMode, Unity MCP

## Global Constraints

- 기준 해상도는 `1920×1080`, `CanvasScaler.referenceResolution=(1920,1080)`, `matchWidthOrHeight=0.5`다.
- 시안 원본 `Assets/Asset/Game/DesignSource`는 수정하지 않는다.
- 프로젝트 소유 리소스 `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources`만 런타임 UI에 사용한다.
- 기존 `PLAY` 로비 진입과 `OPTION` 설정 패널 동작을 유지한다.
- `EXIT` 동작과 표시는 제거하고 `GUIDE` 팝업 열기로 교체한다.
- 시안에 없는 기존 타이틀 이미지·문구·장식은 남기지 않는다.
- 타이틀 씬 변경은 YAML 일괄 편집이 아니라 Unity Editor API/MCP로 수행한다.
- Player Build는 실행하지 않는다.

---

## File Structure

- Modify: `Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs`
  - `GUIDE` 및 닫기 버튼의 View 전용 표시 동작을 소유한다.
- Modify: `Assets/_Game/Tests/EditMode/TitleButtonHoverEffectTests.cs`
  - 타이틀 버튼 이름 계약을 `Guide_Btn`으로 갱신한다.
- Create: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`
  - 전체 배치, 이미지 자산, 텍스트, 가이드 초기 상태와 직렬화 연결을 검증한다.
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
  - 배경, 로고, 버튼, 버전 표기와 가이드 팝업을 배치한다.
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Background_1.png.meta`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Logo.png.meta`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/GuidePopup.png.meta`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Close.png.meta`
  - 네 리소스를 `Sprite (2D and UI)`, mipmap off, alpha transparency on으로 가져온다.

### Task 1: 타이틀 씬 시안 계약 테스트 추가

**Files:**
- Create: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`
- Create: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs.meta`
- Modify: `Assets/_Game/Tests/EditMode/TitleButtonHoverEffectTests.cs`

**Interfaces:**
- Consumes: `Assets/_Game/Scenes/TitleScene.unity`의 uGUI 계층
- Produces: 이후 씬 작업이 만족해야 할 이름·좌표·크기·리소스 계약

- [ ] **Step 1: 기존 버튼 이름 계약을 GUIDE로 변경한다**

`TitleButtonHoverEffectTests.s_TitleButtonNames`를 다음과 같이 바꾼다.

```csharp
private static readonly HashSet<string> s_TitleButtonNames = new()
{
    "Play_Btn",
    "Setting_Btn",
    "Guide_Btn"
};
```

- [ ] **Step 2: 실패하는 씬 배치 계약 테스트를 작성한다**

`TitleSceneMockupLayoutTests.cs`에 다음 핵심 계약을 구현한다.

```csharp
using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    public sealed class TitleSceneMockupLayoutTests
    {
        private const string k_TitleScenePath = "Assets/_Game/Scenes/TitleScene.unity";
        private const float k_PositionTolerance = 2f;

        [SetUp]
        public void OpenTitleScene()
        {
            EditorSceneManager.OpenScene(k_TitleScenePath, OpenSceneMode.Single);
        }

        [Test]
        public void TitleScene_MatchesMainMockupHierarchyAndCopy()
        {
            AssertRect("Title_panel/Logo", new Vector2(360f, -253f), new Vector2(552f, 330f));
            AssertRect("Title_panel/Btn_Group", new Vector2(306f, -740f), new Vector2(436f, 484f));
            AssertText("Title_panel/Btn_Group/Play_Btn/Text (TMP)", "PLAY");
            AssertText("Title_panel/Btn_Group/Setting_Btn/Text (TMP)", "OPTION");
            AssertText("Title_panel/Btn_Group/Guide_Btn/Text (TMP)", "GUIDE");
            AssertText("Title_panel/Version_Group/Version", "v0.1.0");
            AssertText("Title_panel/Version_Group/DemoLabel", "BEAVERROCKS DEMO");
        }

        [Test]
        public void TitleScene_UsesApprovedMockupSprites()
        {
            AssertSprite(
                "Title_panel/Background",
                "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Background_1.png");
            AssertSprite(
                "Title_panel/Logo",
                "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Logo.png");
            AssertSprite(
                "Title_panel/GuidePanel/GuidePopup",
                "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/GuidePopup.png");
            AssertSprite(
                "Title_panel/GuidePanel/Close_Btn",
                "Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Close.png");
        }

        [Test]
        public void TitleScene_GuidePanelStartsHiddenAndIsSerialized()
        {
            GameObject guidePanel = FindByRelativePath("Title_panel/GuidePanel");
            Assert.IsNotNull(guidePanel);
            Assert.IsFalse(guidePanel.activeSelf);

            TitlePanelView view = Object.FindFirstObjectByType<TitlePanelView>(
                FindObjectsInactive.Include);
            AssertSerializedReference(view, "m_titleGuideButton", "Guide_Btn");
            AssertSerializedReference(view, "m_guidePanel", "GuidePanel");
            AssertSerializedReference(view, "m_guideCloseButton", "Close_Btn");
        }

        private static void AssertRect(string path, Vector2 position, Vector2 size)
        {
            RectTransform rect = FindByRelativePath(path).GetComponent<RectTransform>();
            Assert.That(rect.anchoredPosition.x, Is.EqualTo(position.x).Within(k_PositionTolerance));
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(position.y).Within(k_PositionTolerance));
            Assert.That(rect.sizeDelta.x, Is.EqualTo(size.x).Within(k_PositionTolerance));
            Assert.That(rect.sizeDelta.y, Is.EqualTo(size.y).Within(k_PositionTolerance));
        }

        private static void AssertText(string path, string expected)
        {
            TMP_Text text = FindByRelativePath(path).GetComponent<TMP_Text>();
            Assert.AreEqual(expected, text.text);
        }

        private static void AssertSprite(string path, string expectedAssetPath)
        {
            Image image = FindByRelativePath(path).GetComponent<Image>();
            Assert.AreEqual(expectedAssetPath, AssetDatabase.GetAssetPath(image.sprite));
        }

        private static GameObject FindByRelativePath(string path)
        {
            GameObject canvasRoot = null;
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == "[GameUI]")
                {
                    canvasRoot = root;
                    break;
                }
            }

            Assert.IsNotNull(canvasRoot, "[GameUI] 루트를 찾을 수 없습니다.");
            Transform current = canvasRoot.transform;
            foreach (string segment in path.Split('/'))
            {
                current = current.Find(segment);
                Assert.IsNotNull(current, $"[GameUI]/{path} 오브젝트를 찾을 수 없습니다.");
            }

            return current.gameObject;
        }

        private static void AssertSerializedReference(
            TitlePanelView view,
            string fieldName,
            string expectedObjectName)
        {
            FieldInfo field = typeof(TitlePanelView).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            Object value = field.GetValue(view) as Object;
            Assert.IsNotNull(value);
            Assert.AreEqual(expectedObjectName, value.name);
        }
    }
}
```

- [ ] **Step 3: 새 테스트의 Unity `.meta`를 생성한다**

Unity MCP `refresh_unity` 또는 Editor AssetDatabase 갱신으로 `.meta`를 생성한다. 임의 GUID를 직접 작성하지 않는다.

- [ ] **Step 4: 테스트를 실행해 예상 실패를 확인한다**

Run: Unity Test Runner EditMode에서
`GW_Devpirot.Tests.TitleSceneMockupLayoutTests`와
`GW_Devpirot.Tests.TitleButtonHoverEffectTests`

Expected: `Guide_Btn`, `Background`, `Logo`, `GuidePanel`이 아직 없어 실패하며 컴파일 오류는 없어야 한다.

- [ ] **Step 5: 테스트 계약만 커밋한다**

```bash
git add \
  Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs \
  Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs.meta \
  Assets/_Game/Tests/EditMode/TitleButtonHoverEffectTests.cs
git commit -m "테스트: 메인 타이틀 시안 배치 계약 추가"
```

### Task 2: GUIDE View 상호작용 구현

**Files:**
- Modify: `Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs`
- Modify: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`

**Interfaces:**
- Consumes: `Button m_titleGuideButton`, `GameObject m_guidePanel`, `Button m_guideCloseButton`
- Produces: `func_OpenGuide()`, `func_CloseGuide()` 및 직렬화 가능한 GUIDE 상호작용

- [ ] **Step 1: View 동작 테스트를 먼저 추가한다**

`TitleSceneMockupLayoutTests`에 비활성 오브젝트도 찾는 보조 함수를 사용해 다음 테스트를 추가한다.

```csharp
[Test]
public void TitlePanelView_OpenAndCloseGuide_TogglesOnlyGuidePanel()
{
    TitlePanelView view = Object.FindFirstObjectByType<TitlePanelView>(
        FindObjectsInactive.Include);
    GameObject guidePanel = FindByRelativePath("Title_panel/GuidePanel");

    view.func_OpenGuide();
    Assert.IsTrue(guidePanel.activeSelf);

    view.func_CloseGuide();
    Assert.IsFalse(guidePanel.activeSelf);
}
```

- [ ] **Step 2: 테스트를 실행해 메서드 부재 실패를 확인한다**

Run: `GW_Devpirot.Tests.TitleSceneMockupLayoutTests`

Expected: `TitlePanelView`에 `func_OpenGuide`와 `func_CloseGuide`가 없어 컴파일 실패한다.

- [ ] **Step 3: TitlePanelView를 최소 변경한다**

기존 `m_titleExitButton`과 종료 바인딩을 제거하고 다음 필드·메서드·바인딩으로 교체한다.

```csharp
[SerializeField] private Button m_titleGuideButton;
[SerializeField] private GameObject m_guidePanel;
[SerializeField] private Button m_guideCloseButton;

protected override void BindEvents()
{
    if (m_titlePlayButton != null)
        m_titlePlayButton.onClick.AddListener(
            () => OnButtonClick(m_titlePlayButton, m_viewModel.EnterLobby));

    if (m_titleSettingsButton != null)
        m_titleSettingsButton.onClick.AddListener(
            () => OnButtonClick(
                m_titleSettingsButton,
                () => { if (m_settingsUI != null) m_settingsUI.OpenPanel(); }));

    if (m_titleGuideButton != null)
        m_titleGuideButton.onClick.AddListener(
            () => OnButtonClick(m_titleGuideButton, func_OpenGuide));

    if (m_guideCloseButton != null)
        m_guideCloseButton.onClick.AddListener(func_CloseGuide);
}

public void func_OpenGuide()
{
    if (m_guidePanel != null)
    {
        m_guidePanel.SetActive(true);
    }
}

public void func_CloseGuide()
{
    if (m_guidePanel != null)
    {
        m_guidePanel.SetActive(false);
    }
}
```

모든 신규 메서드에는 프로젝트 규칙에 맞는 XML 문서 주석과 작성자 정보를 추가한다.

- [ ] **Step 4: 컴파일과 대상 테스트를 확인한다**

Unity Editor 상태에서 `is_compiling=false`까지 기다린 후 Console `Error`를 읽는다.

Expected: 컴파일 오류 0건.

Run: `GW_Devpirot.Tests.TitleSceneMockupLayoutTests.TitlePanelView_OpenAndCloseGuide_TogglesOnlyGuidePanel`

Expected: 씬 직렬화가 아직 없어 실패하되 메서드 컴파일은 성공한다.

- [ ] **Step 5: View 변경을 커밋한다**

```bash
git add \
  Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs \
  Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs
git commit -m "기능: 타이틀 가이드 팝업 상호작용 추가"
```

### Task 3: 메인 시안 전체 이미지와 UI를 TitleScene에 배치

**Files:**
- Modify: `Assets/_Game/Scenes/TitleScene.unity`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Background_1.png.meta`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Logo.png.meta`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/GuidePopup.png.meta`
- Modify: `Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Close.png.meta`

**Interfaces:**
- Consumes: Task 1의 이름·레이아웃 계약, Task 2의 직렬화 필드
- Produces: 시안과 일치하는 1920×1080 타이틀 화면과 동작 가능한 GUIDE 팝업

- [ ] **Step 1: 네 PNG를 UI Sprite로 가져온다**

Unity `TextureImporter`를 통해 각 자산에 다음 값을 적용한다.

```text
textureType = Sprite
spriteImportMode = Single
mipmapEnabled = false
alphaIsTransparency = true
maxTextureSize = 4096  # Background_1만
maxTextureSize = 2048  # Logo, GuidePopup, Close
```

적용 뒤 `AssetDatabase.GetAssetPath(sprite)`가 각 PNG 경로를 반환하는지 확인한다.

- [ ] **Step 2: 기존 타이틀 루트를 기준 해상도에 맞춘다**

Unity MCP로 `[GameUI]`의 `CanvasScaler`를 확인하고 다음 값을 유지한다.

```text
uiScaleMode = ScaleWithScreenSize
referenceResolution = (1920, 1080)
screenMatchMode = MatchWidthOrHeight
matchWidthOrHeight = 0.5
```

`Title_panel`을 `RectTransform`으로 정규화하고 전체 Stretch
`anchorMin=(0,0)`, `anchorMax=(1,1)`, `offsetMin=(0,0)`, `offsetMax=(0,0)`로 만든다.

- [ ] **Step 3: 배경과 로고를 생성한다**

`Title_panel` 자식 순서 0에 `Background`를 만들고 다음 값을 적용한다.

```text
anchors = Stretch Full
offsetMin = (0, 0)
offsetMax = (0, 0)
Image.sprite = Background_1.png
Image.preserveAspect = false
Image.raycastTarget = false
```

`Logo`는 좌측 상단 앵커로 만든다.

```text
anchorMin = anchorMax = pivot = (0, 1)
anchoredPosition = (360, -253)
sizeDelta = (552, 330)
Image.sprite = Logo.png
Image.preserveAspect = true
Image.raycastTarget = false
```

- [ ] **Step 4: 세 버튼을 시안 좌표와 스타일로 재배치한다**

기존 `Btn_Group`에서 `VerticalLayoutGroup`과 `ContentSizeFitter`를 제거해 픽셀 좌표를 직접 제어한다.

```text
Btn_Group:
  anchor/pivot = (0, 1)
  anchoredPosition = (306, -740)
  sizeDelta = (436, 484)

Play_Btn:
  anchoredPosition = (0, 180)
  sizeDelta = (436, 134)
Setting_Btn:
  anchoredPosition = (0, 16)
  sizeDelta = (436, 134)
Guide_Btn:
  anchoredPosition = (0, -164)
  sizeDelta = (436, 134)
```

`Exit_Btn`을 `Guide_Btn`으로 이름 변경한다. 세 버튼은 기존 `Asset 22-8.png`의 불규칙 실루엣을 유지하고, `Image.color=#201F55FF`, `Outline.effectColor=#EE486AFF`, `Outline.effectDistance=(7,-7)`로 시안의 남색/분홍색 외곽선을 재현한다. 버튼 본체 `Image.raycastTarget=true`, 텍스트는 `PLAY / OPTION / GUIDE`, 흰색, 중앙 정렬, 기존 타이틀 문구와 같은 `EF_jejudoldam SDF.asset`, 기준 크기 54로 통일한다.

- [ ] **Step 5: 버전 표기를 우측 하단에 배치한다**

`Version_Group`을 생성한다.

```text
anchorMin = anchorMax = pivot = (1, 0)
anchoredPosition = (-38, 34)
sizeDelta = (360, 86)
```

자식 TMP 텍스트를 다음과 같이 만든다.

```text
Version:
  text = "v0.1.0"
  fontSize = 28
  alignment = BottomRight
DemoLabel:
  text = "BEAVERROCKS DEMO"
  fontSize = 30
  alignment = BottomRight
```

둘 다 흰색과 기존 타이틀 문구와 같은 `EF_jejudoldam SDF.asset`을 사용한다.

- [ ] **Step 6: GUIDE 팝업과 닫기 버튼을 생성한다**

`GuidePanel`을 `Title_panel`의 마지막 자식으로 만들고 최초 비활성화한다.

```text
GuidePanel = full-stretch transparent container
GuidePopup:
  anchor/pivot = (0.5, 0.5)
  anchoredPosition = (0, 0)
  sizeDelta = (1447, 804)
  sprite = GuidePopup.png
  preserveAspect = true
Close_Btn:
  anchor/pivot = (1, 1)
  anchoredPosition = (-260, -150)
  sizeDelta = (87, 86)
  sprite = Close.png
```

`TitlePanelView`의 `m_titleGuideButton`, `m_guidePanel`, `m_guideCloseButton`에 각각 `Guide_Btn`, `GuidePanel`, `Close_Btn`을 연결하고 기존 `m_settingsUI` 참조는 유지한다.

- [ ] **Step 7: 시안에 없는 타이틀 요소가 없는지 확인하고 씬을 저장한다**

`Title_panel` 직계 자식을 다음 집합과 비교한다.

```text
Background
Logo
Btn_Group
Version_Group
GuidePanel
```

다른 기존 타이틀 이미지·문구·장식이 있으면 제거하고 `TitleScene`을 저장한다. `git diff --numstat -- Assets/_Game/Scenes/TitleScene.unity`로 비정상적인 전면 재직렬화가 없는지 확인한다.

- [ ] **Step 8: 씬 계약 테스트를 통과시킨다**

Run: `GW_Devpirot.Tests.TitleSceneMockupLayoutTests`

Expected: 전체 PASS.

Run: `GW_Devpirot.Tests.TitleButtonHoverEffectTests`

Expected: 전체 PASS.

- [ ] **Step 9: 씬과 리소스 설정을 커밋한다**

```bash
git add \
  Assets/_Game/Scenes/TitleScene.unity \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Background_1.png.meta \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Logo.png.meta \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/GuidePopup.png.meta \
  Assets/_Game/Art_2D/Demo_TemporaryUIAndMockups/Resources/Close.png.meta
git commit -m "기능: 메인 타이틀 시안 전체 배치"
```

### Task 4: 타이틀 화면 동작·시각·하네스 검증

**Files:**
- Verify: `Assets/_Game/Scenes/TitleScene.unity`
- Verify: `Assets/_Game/Scripts/06_UI/Lobby/TitlePanelView.cs`
- Verify: `Assets/_Game/Tests/EditMode/TitleSceneMockupLayoutTests.cs`

**Interfaces:**
- Consumes: Task 1~3의 완성된 타이틀 화면
- Produces: 컴파일, 자동 테스트, Play Mode 동작, 1920×1080 시각 비교 증거

- [ ] **Step 1: Unity 컴파일과 Console 오류를 확인한다**

Unity Editor 상태에서 `is_compiling=false`, `is_domain_reload_pending=false`까지 기다린다.

Run: Unity MCP `read_console(types=["error"])`

Expected: 이번 변경에서 발생한 컴파일·직렬화 오류 0건.

- [ ] **Step 2: 관련 EditMode 테스트를 함께 실행한다**

Run:

```text
GW_Devpirot.Tests.TitleSceneMockupLayoutTests
GW_Devpirot.Tests.TitleButtonHoverEffectTests
```

Expected: 전체 PASS. Unity Test Runner 결과 수와 실패 0건을 기록한다.

- [ ] **Step 3: Play Mode에서 버튼 동작을 확인한다**

`TitleScene`을 Play Mode로 실행해 다음 순서로 확인한다.

```text
OPTION 클릭 → SettingsPanel 표시 → 닫기
GUIDE 클릭 → GuidePanel 표시 → Close_Btn 클릭 → GuidePanel 숨김
PLAY 클릭 → 기존 Main_panel/로비 진입 흐름 유지
```

Expected: GUIDE가 종료를 호출하지 않고, 각 패널 전환 뒤 버튼이 다시 상호작용 가능하다.

- [ ] **Step 4: 1920×1080 Game View를 시안과 비교한다**

Unity Game View를 1920×1080으로 맞추고 Screen Space Overlay UI를 포함해 캡처한다. 다음 기준으로 `Mockup_Main.png`과 비교한다.

```text
배경이 화면 전체를 채움
로고 중심 약 (360, 253), 크기 약 552×330
버튼 중심 X 약 306, 세로 순서 PLAY/OPTION/GUIDE
버튼 남색 본체와 분홍 외곽선, 흰색 문구
버전 표기가 우측 하단 안전영역 안에 있음
시안에 없는 타이틀 요소가 없음
```

차이가 눈에 띄면 RectTransform만 조정하고 Task 4의 테스트와 캡처를 다시 수행한다.

- [ ] **Step 5: 프로필 기반 하네스를 실행한다**

Run:

```bash
bash .agents/scripts/lint/check-harness.sh --project-root .
```

Expected: exit code 0. 기존 무관 경고가 있다면 신규 실패와 구분해 기록한다.

- [ ] **Step 6: 최종 변경 범위를 확인한다**

Run:

```bash
git status --short
git diff --check
git diff --stat
```

Expected: 본 계획의 허용 목록 밖 기존 사용자 변경은 그대로 보존되고, 신규 변경에는 공백 오류가 없다.
