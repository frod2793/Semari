using System.Collections;
using System.IO;
using System.Reflection;
using GW_Devpirot.Data;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: PlayMode 환경에서 PlayerInput의 실제 InputUser 생성과 Tab 입력 단서 토글을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerInputTabPlayModeTests : InputTestFixture
    {
        [UnityTest]
        public IEnumerator TabInput_PressTogglesClueExpanded_AndDeactivatedInputDoesNotToggle()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var actions = InputActionAsset.FromJson(File.ReadAllText("Assets/_Game/Input/DevPirot.inputactions"));

            var local = new GameObject("PlayerInputTabPlayModeTest");
            var pause = new PauseMenuLogic(null);
            var viewModel = new InGameHUDViewModel(null, null, null, new InGameClockLogic(), null, null);

            try
            {
                var input = local.AddComponent<PlayerInputHandler>();
                typeof(PlayerInputHandler).GetField(
                    "m_inputActionAsset",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(input, actions);
                input.Construct(null, pause);

                // 실제 PlayMode 1프레임 대기하여 엔진 프레임 루프 활성화
                yield return null;

                input.EnableLocalInput();

                var playerInput = local.GetComponent<PlayerInput>();
                Assert.That(playerInput, Is.Not.Null, "PlayerInput 컴포넌트가 존재해야 합니다.");
                Assert.That(playerInput.user.valid, Is.True, "PlayMode에서 EnableLocalInput 호출 후 PlayerInput user가 유효해야 합니다.");

                playerInput.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
                Assert.That(playerInput.currentControlScheme, Is.EqualTo("Keyboard&Mouse"));

                var cluesHandler = local.AddComponent<PlayerRoundClueHandler>();
                typeof(PlayerRoundClueHandler)
                    .GetMethod("ApplyClues", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                    .Invoke(cluesHandler, new object[]
                    {
                        new[] { new RoundClueDTO { Kind = RoundClueKind.ArrestTime, IntegerValue = 1050 } }
                    });

                typeof(InGameHUDViewModel)
                    .GetMethod("BindLocalSources", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(viewModel, new object[] { null, cluesHandler, input });

                Assert.That(viewModel.IsClueExpanded, Is.False, "초기 상태는 단서가 접혀 있어야 합니다.");

                // 1) Tab 누름 -> 단서 펼쳐짐
                SendTab(keyboard, true);
                yield return null;
                Assert.That(viewModel.IsClueExpanded, Is.True, "Tab을 누르면 단서가 펼쳐져야 합니다.");

                // 2) Tab 뗌 -> 유지(토글되지 않음)
                SendTab(keyboard, false);
                yield return null;
                Assert.That(viewModel.IsClueExpanded, Is.True, "Tab 해제 시 단서 상태가 유지되어야 합니다.");

                // 3) Tab 다시 누름 -> 단서 접힘
                SendTab(keyboard, true);
                yield return null;
                Assert.That(viewModel.IsClueExpanded, Is.False, "Tab을 다시 누르면 단서가 접혀야 합니다.");

                SendTab(keyboard, false);
                yield return null;

                // 4) PlayerInput 비활성화 시 -> Tab 입력으로 토글되지 않음
                playerInput.DeactivateInput();
                SendTab(keyboard, true);
                yield return null;
                Assert.That(viewModel.IsClueExpanded, Is.False, "PlayerInput이 비활성화된 상태에서는 Tab 입력 시 단서가 토글되지 않아야 합니다.");

                SendTab(keyboard, false);
                yield return null;

                // 5) PlayerInput 재활성화 시 -> Tab 입력으로 다시 토글됨
                playerInput.ActivateInput();
                SendTab(keyboard, true);
                yield return null;
                Assert.That(viewModel.IsClueExpanded, Is.True, "PlayerInput 재활성화 후 Tab 입력으로 다시 단서가 토글되어야 합니다.");

                SendTab(keyboard, false);
                yield return null;
            }
            finally
            {
                viewModel.Dispose();
                pause.Dispose();
                Object.DestroyImmediate(local);
                Object.DestroyImmediate(actions);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
            }
        }

        private void SendTab(Keyboard keyboard, bool pressed)
        {
            SendKey(keyboard, Key.Tab, pressed);
        }

        private void SendKey(Keyboard keyboard, Key key, bool pressed)
        {
            if (pressed)
            {
                Press(keyboard[key]);
            }
            else
            {
                Release(keyboard[key]);
            }
        }

        [UnityTest]
        public IEnumerator InteractInput_HeldAcrossResetOneShotInputs_AndBlockedByPauseMenuLogic()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var actions = InputActionAsset.FromJson(File.ReadAllText("Assets/_Game/Input/DevPirot.inputactions"));

            var local = new GameObject("PlayerInputInteractPlayModeTest");
            var pause = new PauseMenuLogic(null);
            var viewModel = new InGameHUDViewModel(null, null, null, new InGameClockLogic(), null, null);

            try
            {
                var input = local.AddComponent<PlayerInputHandler>();
                typeof(PlayerInputHandler).GetField(
                    "m_inputActionAsset",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(input, actions);
                input.Construct(null, pause);

                yield return null;

                input.EnableLocalInput();

                var playerInput = local.GetComponent<PlayerInput>();
                Assert.That(playerInput, Is.Not.Null, "PlayerInput 컴포넌트가 존재해야 합니다.");
                Assert.That(playerInput.user.valid, Is.True, "PlayMode에서 EnableLocalInput 호출 후 PlayerInput user가 유효해야 합니다.");

                playerInput.SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
                Assert.That(playerInput.currentControlScheme, Is.EqualTo("Keyboard&Mouse"));

                Assert.That(input.InteractInput, Is.False, "초기 상태는 InteractInput이 false여야 합니다.");

                // 1) E 키 press -> input.InteractInput == true
                SendKey(keyboard, Key.E, true);
                yield return null;
                Assert.That(input.InteractInput, Is.True, "E 키를 누르면 InteractInput이 true여야 합니다.");

                // 2) ResetOneShotInputs()를 여러 번 호출해도 input.InteractInput == true 유지 확인
                for (int i = 0; i < 5; i++)
                {
                    input.ResetOneShotInputs();
                    Assert.That(input.InteractInput, Is.True, "ResetOneShotInputs 호출 후에도 InteractInput이 true를 유지해야 합니다.");
                }
                yield return null;
                Assert.That(input.InteractInput, Is.True, "연속 OnInput 리셋 이후에도 InteractInput이 유지되어야 합니다.");

                // 3) pauseMenuLogic.SetInputBlocked(true) 시 input.InteractInput == false 확인
                pause.SetInputBlocked(true);
                yield return null;
                Assert.That(input.InteractInput, Is.False, "입력 차단 시 InteractInput이 false가 되어야 합니다.");

                // 4) pauseMenuLogic.SetInputBlocked(false) 후 E 키 release -> input.InteractInput == false 확인
                pause.SetInputBlocked(false);
                yield return null;
                SendKey(keyboard, Key.E, false);
                yield return null;
                Assert.That(input.InteractInput, Is.False, "E 키 해제 후 InteractInput이 false여야 합니다.");
            }
            finally
            {
                viewModel.Dispose();
                pause.Dispose();
                Object.DestroyImmediate(local);
                Object.DestroyImmediate(actions);
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveDevice(mouse);
            }
        }
    }

    internal static class PauseMenuLogicTestExtensions
    {
        public static void SetInputBlocked(this PauseMenuLogic pause, bool blocked)
        {
            pause.SetResultInputBlocked(blocked);
        }
    }
}
