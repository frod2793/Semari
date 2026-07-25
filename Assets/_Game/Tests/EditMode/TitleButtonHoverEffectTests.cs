using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using GW_Devpirot.UI;
using NUnit.Framework;
using TMPro;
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

        /// <summary>
        /// [기능]: ScaleOnly 포인터 진입·이탈이 스케일만 1.06배와 원본으로 전환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ScaleOnly_PointerEnterExit_ChangesOnlyScale()
        {
            ButtonHoverEffect hoverEffect = CreateScaleOnlyEffect(
                out GameObject buttonObject,
                out RectTransform scaleTarget,
                out Button button,
                out Image background,
                out TMP_Text label);
            try
            {
                ColorBlock buttonColors = button.colors;
                Color backgroundColor = background.color;
                Color labelColor = label.color;

                hoverEffect.OnPointerEnter(null);
                CompleteScaleTween(hoverEffect);
                Assert.AreEqual(Vector3.one * 1.06f, scaleTarget.localScale);
                AssertColorsUnchanged(button, background, label, buttonColors, backgroundColor, labelColor);

                hoverEffect.OnPointerExit(null);
                CompleteScaleTween(hoverEffect);
                Assert.AreEqual(Vector3.one, scaleTarget.localScale);
                AssertColorsUnchanged(button, background, label, buttonColors, backgroundColor, labelColor);
            }
            finally
            {
                Object.DestroyImmediate(buttonObject);
            }
        }

        /// <summary>
        /// [기능]: ScaleOnly 선택·선택 해제가 스케일만 1.06배와 원본으로 전환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ScaleOnly_SelectDeselect_ChangesOnlyScale()
        {
            ButtonHoverEffect hoverEffect = CreateScaleOnlyEffect(
                out GameObject buttonObject,
                out RectTransform scaleTarget,
                out Button button,
                out Image background,
                out TMP_Text label);
            try
            {
                ColorBlock buttonColors = button.colors;
                Color backgroundColor = background.color;
                Color labelColor = label.color;

                hoverEffect.OnSelect(null);
                CompleteScaleTween(hoverEffect);
                Assert.AreEqual(Vector3.one * 1.06f, scaleTarget.localScale);
                AssertColorsUnchanged(button, background, label, buttonColors, backgroundColor, labelColor);

                hoverEffect.OnDeselect(null);
                CompleteScaleTween(hoverEffect);
                Assert.AreEqual(Vector3.one, scaleTarget.localScale);
                AssertColorsUnchanged(button, background, label, buttonColors, backgroundColor, labelColor);
            }
            finally
            {
                Object.DestroyImmediate(buttonObject);
            }
        }

        /// <summary>
        /// [기능]: TitleScene의 방 상태 버튼 정확히 3개만 ScaleOnly를 사용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TitleScene_MapsScaleOnlyToExactlyThreeRoomButtons()
        {
            var scaleOnlyButtonNames = new HashSet<string>
            {
                "Ready_Button",
                "Start_Button",
                "Leave_Button"
            };
            EditorSceneManager.OpenScene(k_TitleScenePath, OpenSceneMode.Single);
            ButtonHoverEffect[] hoverEffects = Object.FindObjectsByType<ButtonHoverEffect>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            HashSet<string> actualScaleOnlyNames = hoverEffects
                .Where(effect => GetEffectMode(effect) == ButtonHoverEffectMode.ScaleOnly)
                .Select(effect => effect.gameObject.name)
                .ToHashSet();

            Assert.AreEqual(3, actualScaleOnlyNames.Count);
            CollectionAssert.AreEquivalent(scaleOnlyButtonNames, actualScaleOnlyNames);

            foreach (ButtonHoverEffect hoverEffect in hoverEffects)
            {
                if (!scaleOnlyButtonNames.Contains(hoverEffect.gameObject.name))
                {
                    Assert.AreEqual(
                        ButtonHoverEffectMode.ScaleAndColor,
                        GetEffectMode(hoverEffect),
                        $"{hoverEffect.gameObject.name}은 기존 ScaleAndColor 연출을 유지해야 합니다.");
                }
            }
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: ScaleOnly 동작 검증용 실제 uGUI 버튼과 TMP 레이블을 구성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static ButtonHoverEffect CreateScaleOnlyEffect(
            out GameObject buttonObject,
            out RectTransform scaleTarget,
            out Button button,
            out Image background,
            out TMP_Text label)
        {
            buttonObject = new GameObject(
                "ScaleOnlyButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            buttonObject.SetActive(false);
            scaleTarget = buttonObject.GetComponent<RectTransform>();
            background = buttonObject.GetComponent<Image>();
            background.color = new Color(0.12f, 0.24f, 0.36f, 0.8f);
            button = buttonObject.GetComponent<Button>();

            GameObject labelObject = new(
                "Label",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(buttonObject.transform, false);
            label = labelObject.GetComponent<TextMeshProUGUI>();
            label.color = new Color(0.8f, 0.7f, 0.6f, 0.5f);

            ButtonHoverEffect hoverEffect = buttonObject.AddComponent<ButtonHoverEffect>();
            SetPrivateField(hoverEffect, "m_scaleTarget", scaleTarget);
            SetPrivateField(hoverEffect, "m_background", background);
            SetPrivateField(hoverEffect, "m_label", label);
            SetPrivateField(hoverEffect, "m_effectMode", ButtonHoverEffectMode.ScaleOnly);
            SetPrivateField(hoverEffect, "m_duration", 0f);

            MethodInfo awakeMethod = typeof(ButtonHoverEffect)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awakeMethod);
            awakeMethod.Invoke(hoverEffect, null);
            return hoverEffect;
        }

        /// <summary>
        /// [기능]: 현재 Scale tween을 끝까지 진행해 최종 스케일을 관찰합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void CompleteScaleTween(ButtonHoverEffect hoverEffect)
        {
            Tween scaleTween = GetPrivateField<Tween>(hoverEffect, "m_scaleTween");
            Assert.IsNotNull(scaleTween, "ScaleOnly 입력은 스케일 Tween을 생성해야 합니다.");
            scaleTween.Complete();
        }

        /// <summary>
        /// [기능]: ScaleOnly 전이 전후 Button ColorBlock, 배경과 TMP 색상이 같은지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void AssertColorsUnchanged(
            Button button,
            Image background,
            TMP_Text label,
            ColorBlock expectedButtonColors,
            Color expectedBackgroundColor,
            Color expectedLabelColor)
        {
            Assert.AreEqual(expectedButtonColors, button.colors);
            Assert.AreEqual(expectedBackgroundColor, background.color);
            Assert.AreEqual(expectedLabelColor, label.color);
        }

        /// <summary>
        /// [기능]: ButtonHoverEffect의 현재 직렬화 모드를 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static ButtonHoverEffectMode GetEffectMode(ButtonHoverEffect hoverEffect)
        {
            FieldInfo field = typeof(ButtonHoverEffect).GetField(
                "m_effectMode",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "m_effectMode 필드를 찾을 수 없습니다.");
            return (ButtonHoverEffectMode)field.GetValue(hoverEffect);
        }

        /// <summary>
        /// [기능]: 테스트 대상의 private 필드 값을 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static T GetPrivateField<T>(ButtonHoverEffect hoverEffect, string fieldName)
        {
            FieldInfo field = typeof(ButtonHoverEffect).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            return (T)field.GetValue(hoverEffect);
        }

        /// <summary>
        /// [기능]: 테스트 대상의 private 필드 값을 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void SetPrivateField<T>(
            ButtonHoverEffect hoverEffect,
            string fieldName,
            T value)
        {
            FieldInfo field = typeof(ButtonHoverEffect).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(hoverEffect, value);
        }
        #endregion
    }
}
