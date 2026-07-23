using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 타이틀 메뉴 버튼의 공통 호버 효과 연결 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class TitleButtonHoverEffectTests
    {
        #region 내부 상수 (Private Constants)
        private const string k_TitleScenePath =
            "Assets/_Game/Scenes/TitleScene.unity";

        private static readonly HashSet<string> s_TitleButtonNames = new()
        {
            "Play_Btn",
            "Setting_Btn",
            "Guide_Btn"
        };
        #endregion

        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: 타이틀 메뉴 3개를 제외한 모든 버튼에 공통 호버 효과가 연결되어 있는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-17
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 타이틀 버튼 호버 효과 직렬화 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void TitleScene_ConnectsHoverEffectOnlyToNonTitleButtons()
        {
            EditorSceneManager.OpenScene(k_TitleScenePath, OpenSceneMode.Single);
            Button[] buttons = Object.FindObjectsByType<Button>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            foreach (Button button in buttons)
            {
                bool isTitleButton = s_TitleButtonNames.Contains(button.name);
                ButtonHoverEffect hoverEffect = button.GetComponent<ButtonHoverEffect>();

                if (isTitleButton)
                {
                    Assert.IsNull(hoverEffect, $"{button.name}은 기존 타이틀 버튼 연출을 유지해야 합니다.");
                }
                else
                {
                    Assert.IsNotNull(hoverEffect, $"{button.name}에 비타이틀 버튼 호버 효과가 필요합니다.");
                }
            }
        }

        /// <summary>
        /// [기능]: 비타이틀 버튼 효과가 흰색 오버레이를 자동 생성하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ButtonHoverEffect_CreatesWhiteNonRaycastOverlay()
        {
            GameObject buttonObject = new("TestButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.SetActive(false);
            Image sourceImage = buttonObject.GetComponent<Image>();
            sourceImage.color = new Color32(30, 28, 76, 255);

            ButtonHoverEffect hoverEffect = buttonObject.AddComponent<ButtonHoverEffect>();
            buttonObject.SetActive(true);
            MethodInfo awakeMethod = typeof(ButtonHoverEffect)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo overlayMethod = typeof(ButtonHoverEffect)
                .GetMethod("EnsureInteractionOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awakeMethod, "ButtonHoverEffect.Awake를 찾을 수 없습니다.");
            Assert.IsNotNull(overlayMethod, "최신 ButtonHoverEffect 오버레이 구현이 컴파일되어야 합니다.");
            awakeMethod.Invoke(hoverEffect, null);

            Image overlay = buttonObject
                .GetComponentsInChildren<Image>(true)
                .Single(image => image.gameObject != buttonObject);

            Assert.IsNotNull(buttonObject.GetComponent<Mask>());
            Assert.IsNull(overlay.sprite, "오버레이는 원본 RGB를 곱하지 않는 순백색 사각형이어야 합니다.");
            Assert.AreEqual(0f, overlay.color.a, 0.001f);
            Assert.IsFalse(overlay.raycastTarget);
            Assert.AreEqual(30f / 255f, sourceImage.color.r, 0.001f);
            Assert.AreEqual(28f / 255f, sourceImage.color.g, 0.001f);
            Assert.AreEqual(76f / 255f, sourceImage.color.b, 0.001f);
            Assert.AreEqual(1f, sourceImage.color.a, 0.001f);

            MethodInfo applyImmediateMethod = typeof(ButtonHoverEffect)
                .GetMethod("ApplyImmediate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(applyImmediateMethod);
            applyImmediateMethod.Invoke(hoverEffect, new object[] { true });

            Assert.AreEqual(238f / 255f, overlay.color.r, 0.001f);
            Assert.AreEqual(72f / 255f, overlay.color.g, 0.001f);
            Assert.AreEqual(106f / 255f, overlay.color.b, 0.001f);
            Assert.AreEqual(1f, overlay.color.a, 0.001f);

            Object.DestroyImmediate(buttonObject);
        }
        #endregion
    }
}
