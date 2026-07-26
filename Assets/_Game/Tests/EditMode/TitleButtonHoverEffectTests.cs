using System.Reflection;
using DG.Tweening;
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
        private const string k_TitleScenePath =
            "Assets/_Game/Scenes/TitleScene.unity";

        private static readonly string[] s_WaitingRoomButtonNames =
        {
            "Ready_Button",
            "Start_Button",
            "Leave_Button"
        };

        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: 대기 화면 버튼이 스케일 호버 효과만 유지하고 Outline을 사용하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TitleScene_WaitingRoomButtonsUseHoverEffectWithoutOutline()
        {
            EditorSceneManager.OpenScene(k_TitleScenePath, OpenSceneMode.Single);
            Button[] buttons = Object.FindObjectsByType<Button>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            foreach (string buttonName in s_WaitingRoomButtonNames)
            {
                Button button = System.Array.Find(buttons, candidate => candidate.name == buttonName);
                Assert.IsNotNull(button, $"{buttonName}을 찾을 수 없습니다.");
                Assert.IsNotNull(
                    button.GetComponent<ButtonHoverEffect>(),
                    $"{buttonName}에는 스케일 호버 효과가 필요합니다.");
                Assert.IsNull(
                    button.GetComponent<Outline>(),
                    $"{buttonName}의 Outline은 스케일과 함께 확대되지 않도록 제거되어야 합니다.");
            }
        }

        /// <summary>
        /// [기능]: 타이틀 씬에 연결된 모든 공통 호버 효과가 버튼 색상 전환을 사용하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-17
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 연결된 호버 효과의 스케일 전용 버튼 전환 계약을 검증합니다.
        /// </summary>
        [Test]
        public void TitleScene_HoverEffectsUseButtonsWithoutColorTransition()
        {
            EditorSceneManager.OpenScene(k_TitleScenePath, OpenSceneMode.Single);
            ButtonHoverEffect[] hoverEffects = Object.FindObjectsByType<ButtonHoverEffect>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            Assert.IsNotEmpty(hoverEffects, "타이틀 씬에 ButtonHoverEffect가 하나 이상 연결되어야 합니다.");
            MethodInfo awakeMethod = typeof(ButtonHoverEffect)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awakeMethod, "ButtonHoverEffect.Awake를 찾을 수 없습니다.");

            foreach (ButtonHoverEffect hoverEffect in hoverEffects)
            {
                Button button = hoverEffect.GetComponent<Button>();
                Assert.IsNotNull(button, $"{hoverEffect.name}의 ButtonHoverEffect에는 Button이 필요합니다.");
                Selectable.Transition originalTransition = button.transition;

                try
                {
                    awakeMethod.Invoke(hoverEffect, null);
                    Assert.AreEqual(
                        Selectable.Transition.None,
                        button.transition,
                        $"{hoverEffect.name}은 Awake 이후 Unity Button 컬러 전환을 사용하지 않아야 합니다.");
                }
                finally
                {
                    button.transition = originalTransition;
                }
            }
        }

        /// <summary>
        /// [기능]: 공통 호버 효과가 버튼 색상 전환을 끄고 기본 스케일 값으로만 반응하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ButtonHoverEffect_DisablesColorTintAndTweensOnlyScale()
        {
            GameObject buttonObject = new("TestButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.SetActive(false);
            Button button = buttonObject.GetComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;

            ButtonHoverEffect hoverEffect = buttonObject.AddComponent<ButtonHoverEffect>();
            MethodInfo awakeMethod = typeof(ButtonHoverEffect)
                .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awakeMethod, "ButtonHoverEffect.Awake를 찾을 수 없습니다.");
            awakeMethod.Invoke(hoverEffect, null);

            Assert.AreEqual(Selectable.Transition.None, button.transition);
            Assert.IsNull(typeof(ButtonHoverEffect).GetField(
                "m_background",
                BindingFlags.Instance | BindingFlags.NonPublic));
            Assert.IsNull(typeof(ButtonHoverEffect).GetField(
                "m_label",
                BindingFlags.Instance | BindingFlags.NonPublic));

            hoverEffect.OnPointerEnter(null);
            Tween scaleTween = (Tween)typeof(ButtonHoverEffect)
                .GetField("m_scaleTween", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(hoverEffect);
            Assert.IsNotNull(scaleTween);
            scaleTween.Complete();
            Assert.AreEqual(Vector3.one * 1.06f, buttonObject.transform.localScale);

            hoverEffect.OnPointerExit(null);
            scaleTween = (Tween)typeof(ButtonHoverEffect)
                .GetField("m_scaleTween", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(hoverEffect);
            Assert.IsNotNull(scaleTween);
            scaleTween.Complete();
            Assert.AreEqual(Vector3.one, buttonObject.transform.localScale);

            Object.DestroyImmediate(buttonObject);
        }
        #endregion
    }
}
