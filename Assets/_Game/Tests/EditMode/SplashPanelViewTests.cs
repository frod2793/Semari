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
        private int m_completedCount;

        /// <summary>
        /// [기능]: 각 테스트에서 실제 uGUI 계층과 직렬화 참조를 구성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            m_completedCount = 0;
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
            m_view.Completed += () => m_completedCount++;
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
        public void Start_FirstRequest_RaisesCompletedOnceAfterSequence()
        {
            m_view.Initialize(new SplashSessionState());
            m_root.SetActive(true);
            InvokeStart();

            Sequence sequence = GetSequence();
            Assert.IsNotNull(sequence);
            Assert.That(sequence.Duration(), Is.EqualTo(2.03f).Within(0.01f));

            sequence.Complete(true);
            Assert.IsTrue(m_view.IsCompleted);
            Assert.AreEqual(1, m_completedCount);
            Assert.IsFalse(m_root.activeSelf);
            Assert.IsFalse(m_root.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.IsNull(GetSequence());
        }

        /// <summary>
        /// [기능]: 이미 소비한 세션에서는 연출 없이 즉시 패널을 숨기는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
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
            Assert.IsFalse(m_root.activeSelf);
            Assert.IsNull(GetSequence());
        }

        /// <summary>
        /// [기능]: 이미 실행 중인 View를 다시 시작해도 기존 Sequence를 중복 생성하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Start_AlreadyRunning_DoesNotCreateSecondSequence()
        {
            m_view.Initialize(null);
            m_root.SetActive(true);
            InvokeStart();

            Sequence firstSequence = GetSequence();
            InvokeStart();

            Assert.AreSame(firstSequence, GetSequence());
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
