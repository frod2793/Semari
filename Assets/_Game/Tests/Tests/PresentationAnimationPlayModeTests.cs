using System.Collections;
using System;
using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 로딩 UI의 런타임 애니메이션 생명주기를 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PresentationAnimationPlayModeTests
    {
        /// <summary>
        /// [기능]: 로딩 표시 중 아이콘이 회전하고 숨김 이후에는 멈추는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [UnityTest]
        public IEnumerator LoadingPanelView_RotatesIconOnlyWhileVisible()
        {
            GameObject viewObject = new GameObject("LoadingPanelView");
            GameObject rootPanel = new GameObject("RootPanel");
            GameObject iconObject = new GameObject("LoadingIcon", typeof(RectTransform));
            GameObject backgroundObject = new GameObject("MockupBackground", typeof(RectTransform));
            GameObject titleObject = new GameObject("Title", typeof(RectTransform));
            GameObject descriptionObject = new GameObject(
                "Description",
                typeof(RectTransform),
                typeof(CanvasGroup));
            Type textType = Type.GetType("TMPro.TextMeshProUGUI, Unity.TextMeshPro");
            Assert.IsNotNull(textType, "TextMeshProUGUI 타입을 찾을 수 없습니다.");
            GameObject textObject = new GameObject("LoadingText", typeof(RectTransform), textType);
            rootPanel.transform.SetParent(viewObject.transform, false);
            iconObject.transform.SetParent(rootPanel.transform, false);
            backgroundObject.transform.SetParent(rootPanel.transform, false);
            titleObject.transform.SetParent(rootPanel.transform, false);
            descriptionObject.transform.SetParent(rootPanel.transform, false);
            textObject.transform.SetParent(rootPanel.transform, false);

            LoadingPanelView loadingView = viewObject.AddComponent<LoadingPanelView>();
            SetPrivateField(loadingView, "m_rootPanel", rootPanel);
            SetPrivateField(loadingView, "m_visualCanvasGroup", rootPanel.AddComponent<CanvasGroup>());
            SetPrivateField(loadingView, "m_loadingText", textObject.GetComponent(textType));
            SetPrivateField(loadingView, "m_loadingIcon", iconObject.GetComponent<RectTransform>());
            SetPrivateField(loadingView, "m_mockupBackground", backgroundObject.GetComponent<RectTransform>());
            SetPrivateField(loadingView, "m_titleRect", titleObject.GetComponent<RectTransform>());
            SetPrivateField(loadingView, "m_descriptionRect", descriptionObject.GetComponent<RectTransform>());
            SetPrivateField(loadingView, "m_descriptionCanvasGroup", descriptionObject.GetComponent<CanvasGroup>());
            SetPrivateField(loadingView, "m_loadingIndicator", iconObject.GetComponent<RectTransform>());

            MethodInfo stateMethod = typeof(LoadingPanelView).GetMethod(
                "HandleLoadingStateChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(stateMethod);

            stateMethod.Invoke(loadingView, new object[] { "연결 중", true });
            float startRotation = iconObject.transform.localEulerAngles.z;
            yield return new WaitForSecondsRealtime(0.15f);
            float animatedRotation = iconObject.transform.localEulerAngles.z;
            Assert.AreNotEqual(startRotation, animatedRotation, "로딩 표시 중 아이콘이 회전해야 합니다.");

            stateMethod.Invoke(loadingView, new object[] { string.Empty, false });
            yield return null;
            float stoppedRotation = iconObject.transform.localEulerAngles.z;
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(
                stoppedRotation,
                iconObject.transform.localEulerAngles.z,
                0.01f,
                "로딩 숨김 이후 아이콘 회전이 멈춰야 합니다.");

            UnityEngine.Object.Destroy(viewObject);
        }

        /// <summary>
        /// [기능]: 비공개 직렬화 필드에 테스트용 참조를 할당합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} 필드가 필요합니다.");
            field.SetValue(target, value);
        }
    }
}
