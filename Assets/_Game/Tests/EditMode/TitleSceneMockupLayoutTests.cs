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
    /// <summary>
    /// [기능]: 메인 타이틀 시안의 씬 배치와 직렬화 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class TitleSceneMockupLayoutTests
    {
        #region 내부 상수 (Private Constants)
        private const string k_TitleScenePath = "Assets/_Game/Scenes/TitleScene.unity";
        private const float k_PositionTolerance = 2f;
        #endregion

        #region 테스트 수명주기 (Test Lifecycle)
        /// <summary>
        /// [기능]: 각 테스트 전에 타이틀 씬을 단독으로 엽니다.
        /// [작성자]: 윤승종
        /// </summary>
        [SetUp]
        public void OpenTitleScene()
        {
            EditorSceneManager.OpenScene(k_TitleScenePath, OpenSceneMode.Single);
        }
        #endregion

        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: 타이틀 화면의 핵심 오브젝트 배치와 문구가 메인 시안 계약과 일치하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TitleScene_MatchesMainMockupHierarchyAndCopy()
        {
            AssertRect("Title_panel/Logo", new Vector2(53f, -70f), new Vector2(613f, 360f));
            AssertRect("Title_panel/Btn_Group", new Vector2(88f, -494f), new Vector2(436f, 484f));
            AssertRect(
                "Title_panel/Btn_Group/Play_Btn",
                new Vector2(0f, 175f),
                new Vector2(420f, 118f));
            AssertRect(
                "Title_panel/Btn_Group/Setting_Btn",
                new Vector2(0f, 11f),
                new Vector2(420f, 118f));
            AssertRect(
                "Title_panel/Btn_Group/Guide_Btn",
                new Vector2(0f, -173f),
                new Vector2(420f, 118f));
            AssertText("Title_panel/Btn_Group/Play_Btn/Text (TMP)", "PLAY");
            AssertText("Title_panel/Btn_Group/Setting_Btn/Text (TMP)", "OPTION");
            AssertText("Title_panel/Btn_Group/Guide_Btn/Text (TMP)", "GUIDE");
            AssertText("Title_panel/Version_Group/Version", "v0.1.0");
            AssertText("Title_panel/Version_Group/DemoLabel", "BEAVERROCKS DEMO");
        }

        /// <summary>
        /// [기능]: 타이틀 화면이 승인된 메인 시안 리소스를 참조하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 타이틀 버튼이 알파 실루엣과 정점색을 분리하는 전용 셰이더를 사용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TitleScene_UsesSolidAlphaTintForTitleButtons()
        {
            string[] buttonNames = { "Play_Btn", "Setting_Btn", "Guide_Btn" };
            foreach (string buttonName in buttonNames)
            {
                Image image = FindByRelativePath(
                    $"Title_panel/Btn_Group/{buttonName}").GetComponent<Image>();
                Assert.IsNotNull(image.material);
                Assert.IsNotNull(image.material.shader);
                Assert.AreEqual("UI/SolidAlphaTint", image.material.shader.name);
            }
        }

        /// <summary>
        /// [기능]: 타이틀 버튼 TMP 폰트가 Play Mode 진입 후에도 필요한 글리프를 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TitleScene_ButtonFontKeepsRequiredGlyphsForPlayMode()
        {
            TMP_Text playText = FindByRelativePath(
                "Title_panel/Btn_Group/Play_Btn/Text (TMP)").GetComponent<TMP_Text>();
            TMP_FontAsset fontAsset = playText.font;
            Assert.IsNotNull(fontAsset);

            const string requiredCharacters = "PLAYOPTIONGUIDE";
            foreach (char character in requiredCharacters)
            {
                Assert.IsTrue(
                    fontAsset.HasCharacter(character),
                    $"{fontAsset.name}에 '{character}' 글리프가 필요합니다.");
            }

            Assert.Greater(fontAsset.atlasTexture.width, 1, "TMP 폰트 아틀라스가 비어 있습니다.");
            SerializedObject serializedFont = new(fontAsset);
            SerializedProperty clearDynamicDataOnBuild = serializedFont.FindProperty(
                "m_ClearDynamicDataOnBuild");
            Assert.IsNotNull(clearDynamicDataOnBuild);
            Assert.IsFalse(
                clearDynamicDataOnBuild.boolValue,
                "Play Mode 진입 시 저장된 타이틀 글리프를 비우면 안 됩니다.");
        }

        /// <summary>
        /// [기능]: 가이드 패널의 초기 상태와 뷰 직렬화 참조를 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TitleScene_GuidePanelStartsHiddenAndIsSerialized()
        {
            GameObject guidePanel = FindByRelativePath("Title_panel/GuidePanel");
            Assert.IsFalse(guidePanel.activeSelf);

            TitlePanelView view = Object.FindFirstObjectByType<TitlePanelView>(
                FindObjectsInactive.Include);
            AssertSerializedReference(view, "m_titleGuideButton", "Guide_Btn");
            AssertSerializedReference(view, "m_guidePanel", "GuidePanel");
            AssertSerializedReference(view, "m_guideCloseButton", "Close_Btn");
        }

        /// <summary>
        /// [기능]: 타이틀 뷰가 가이드 패널을 열고 닫는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 타이틀 씬의 최상단 스플래시 오버레이와 승인된 리소스 연결을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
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
        #endregion

        #region 내부 검증 (Private Assertions)
        /// <summary>
        /// [기능]: 지정 UI의 앵커 위치와 크기를 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void AssertRect(string path, Vector2 position, Vector2 size)
        {
            RectTransform rect = FindByRelativePath(path).GetComponent<RectTransform>();
            Assert.That(rect.anchoredPosition.x, Is.EqualTo(position.x).Within(k_PositionTolerance));
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(position.y).Within(k_PositionTolerance));
            Assert.That(rect.sizeDelta.x, Is.EqualTo(size.x).Within(k_PositionTolerance));
            Assert.That(rect.sizeDelta.y, Is.EqualTo(size.y).Within(k_PositionTolerance));
        }

        /// <summary>
        /// [기능]: 지정 UI의 TMP 문구를 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void AssertText(string path, string expected)
        {
            TMP_Text text = FindByRelativePath(path).GetComponent<TMP_Text>();
            Assert.AreEqual(expected, text.text);
        }

        /// <summary>
        /// [기능]: 지정 UI가 기대한 Sprite 자산을 참조하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void AssertSprite(string path, string expectedAssetPath)
        {
            Image image = FindByRelativePath(path).GetComponent<Image>();
            Assert.AreEqual(expectedAssetPath, AssetDatabase.GetAssetPath(image.sprite));
        }

        /// <summary>
        /// [기능]: UI View의 직렬화 필드가 기대한 씬 오브젝트를 참조하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 비활성 자식을 포함해 [GameUI] 아래 상대 경로의 오브젝트를 찾습니다.
        /// [작성자]: 윤승종
        /// </summary>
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
        #endregion
    }
}
