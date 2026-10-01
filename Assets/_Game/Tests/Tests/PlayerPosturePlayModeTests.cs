using System.Collections;
using System.IO;
using System.Reflection;
using GW_Devpirot.Player;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TMPro;

namespace GW_Devpirot.Tests
{
    public sealed class PlayerPosturePlayModeTests : InputTestFixture
    {
        [UnityTest]
        public IEnumerator PostureKeys_PersistAcrossNetworkConsumption_AndRelease()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            var actions = InputActionAsset.FromJson(File.ReadAllText("Assets/_Game/Input/DevPirot.inputactions"));
            var go = new GameObject("PostureInputTest");
            try
            {
                var input = go.AddComponent<PlayerInputHandler>();
                typeof(PlayerInputHandler).GetField("m_inputActionAsset", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(input, actions);
                input.Construct(null, new PauseMenuLogic(null));
                yield return null;
                input.EnableLocalInput();
                go.GetComponent<PlayerInput>().SwitchCurrentControlScheme("Keyboard&Mouse", keyboard, mouse);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.C, Key.Z, Key.X));
                InputSystem.Update();
                yield return null;
                Assert.That(input.CrouchInput && input.SitInput && input.ProneInput, Is.True);
                input.ResetOneShotInputs();
                yield return null;
                Assert.That(input.CrouchInput && input.SitInput && input.ProneInput, Is.True, "Held posture buttons must survive input consumption.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
                yield return null;
                Assert.That(input.CrouchInput || input.SitInput || input.ProneInput, Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(actions); }
        }

        [UnityTest]
        public IEnumerator ReadyMessage_FloatsRenewsAndHidesOnDisable()
        {
            var go = new GameObject("ReadyMessageTest", typeof(RectTransform), typeof(Canvas));
            try
            {
                var view = go.AddComponent<RoomWaitingPanelView>();
                var show = typeof(RoomWaitingPanelView).GetMethod("ShowStartMessage", BindingFlags.NonPublic | BindingFlags.Instance);
                show.Invoke(view, new object[] { "레디하세요" });
                yield return new WaitForSecondsRealtime(0.3f);
                var group = go.transform.Find("StartReadyMessage").GetComponent<CanvasGroup>();
                Assert.That(group.alpha, Is.GreaterThan(0.95f));
                Assert.That(group.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("레디하세요"));
                Assert.That(group.blocksRaycasts, Is.False);
                float y = ((RectTransform)group.transform).anchoredPosition.y;
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.That(((RectTransform)group.transform).anchoredPosition.y, Is.GreaterThan(y));
                show.Invoke(view, new object[] { "레디하세요" });
                yield return new WaitForSecondsRealtime(1.3f);
                Assert.That(group.gameObject.activeSelf, Is.True);
                yield return new WaitForSecondsRealtime(0.9f);
                Assert.That(group.gameObject.activeSelf, Is.False);
                show.Invoke(view, new object[] { "레디하세요" });
                go.SetActive(false);
                Assert.That(group.gameObject.activeSelf, Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [UnityTest]
        public IEnumerator Animator_TransitionsToSitAndProne_FromParameters()
        {
            var parent = new GameObject("PostureAnimationTest");
            parent.SetActive(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Dog.prefab");
            var go = Object.Instantiate(prefab, parent.transform);
            try
            {
                foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                var animator = go.GetComponentInChildren<Animator>(true);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                parent.SetActive(true);
                animator.SetBool("Grounded", true);
                animator.SetFloat("AnimSpeed", 1f);
                animator.SetInteger("Posture", 2);
                yield return new WaitForSeconds(0.4f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Sitting"), Is.True);
                animator.SetInteger("Posture", 3);
                yield return new WaitForSeconds(0.4f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Prone"), Is.True);
                animator.SetInteger("Posture", 0);
                yield return new WaitForSeconds(0.4f);
                Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion"), Is.True);
            }
            finally { Object.DestroyImmediate(parent); }
        }
    }
}
