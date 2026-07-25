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
    /// <summary>
    /// [기능]: 메인 타이틀 진입 연출의 시간, 입력 잠금 및 복구 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class TitlePanelEntranceAnimationTests
    {
        private GameObject m_root;
        private TitlePanelView m_view;
        private RectTransform m_logoRect;
        private CanvasGroup m_logoCanvasGroup;
        private Button m_playButton;
        private Button m_optionButton;
        private Button m_guideButton;

        /// <summary>
        /// [기능]: 실제 uGUI 계층과 진입 연출의 직렬화 참조를 구성합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 테스트가 생성한 DOTween Sequence와 uGUI 오브젝트를 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            DOTween.Kill(m_view, false);
            Object.DestroyImmediate(m_root);
        }

        /// <summary>
        /// [기능]: 진입 연출의 총 길이와 입력 잠금 및 완료 후 복구를 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 진행 중인 진입 연출을 재호출하면 기존 Sequence를 교체하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PlayEntrance_CalledAgain_ReplacesRunningSequence()
        {
            m_view.PlayEntrance();
            Sequence first = GetSequence();
            first.SetAutoKill(false);
            first.Restart();
            Assert.IsTrue(first.IsActive());
            Assert.IsTrue(first.IsPlaying());
            bool wasFirstKilled = false;
            first.OnKill(() => wasFirstKilled = true);

            m_view.PlayEntrance();
            Sequence second = GetSequence();

            Assert.IsNotNull(second);
            Assert.AreNotSame(first, second);
            Assert.IsTrue(wasFirstKilled, "재호출 시 기존 Sequence가 Kill되어야 합니다.");
            Assert.IsFalse(first.IsPlaying());
            Assert.IsTrue(second.IsPlaying());
        }

        /// <summary>
        /// [기능]: 필수 참조가 누락되어도 최종 UI 상태와 입력을 복구하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 승인된 버튼 간격과 로고 시작 시점을 사용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PlayEntrance_UsesApprovedStaggerAndLogoTiming()
        {
            Vector2 playTarget = m_playButton.GetComponent<RectTransform>().anchoredPosition;
            Vector2 optionTarget = m_optionButton.GetComponent<RectTransform>().anchoredPosition;
            Vector2 guideTarget = m_guideButton.GetComponent<RectTransform>().anchoredPosition;

            m_view.PlayEntrance();
            Sequence sequence = GetSequence();

            sequence.Goto(0.05f, false);
            Assert.AreNotEqual(
                playTarget + Vector2.left * 560f,
                m_playButton.GetComponent<RectTransform>().anchoredPosition);
            Assert.AreEqual(
                optionTarget + Vector2.left * 560f,
                m_optionButton.GetComponent<RectTransform>().anchoredPosition);
            Assert.AreEqual(
                guideTarget + Vector2.left * 560f,
                m_guideButton.GetComponent<RectTransform>().anchoredPosition);
            Assert.That(m_logoCanvasGroup.alpha, Is.EqualTo(0f).Within(0.001f));

            sequence.Goto(0.50f, false);
            Assert.AreNotEqual(0f, m_logoCanvasGroup.alpha);

            sequence.Goto(0.85f, false);
            Assert.That(m_logoCanvasGroup.alpha, Is.EqualTo(1f).Within(0.001f));
            Assert.AreEqual(new Vector2(53f, -70f), m_logoRect.anchoredPosition);
        }

        /// <summary>
        /// [기능]: 지정한 이름과 위치의 버튼 및 호버 효과를 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 현재 생성된 진입 Sequence를 리플렉션으로 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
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
