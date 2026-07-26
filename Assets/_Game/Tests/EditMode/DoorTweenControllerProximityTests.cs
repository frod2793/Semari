using DG.Tweening;
using GW_Devpirot.Props;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: DoorTweenController 고정 닫힘 중심 캐싱 및 트윈 참조 동작 EditMode 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class DoorTweenControllerProximityTests
    {
        /// <summary>
        /// [기능]: 단일 문 열림 후에도 초기 캐시된 닫힘 월드 중심 좌표가 유효하게 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryGetClosedWorldCenter_SingleDoor_RemainsAtInitialClosedPositionAfterOpen()
        {
            GameObject root = new GameObject("TestSingleDoor");
            root.SetActive(false);

            try
            {
                GameObject leftDoor = new GameObject("LeftDoor");
                leftDoor.transform.SetParent(root.transform, false);
                leftDoor.transform.position = new Vector3(10f, 0f, 5f);

                var controller = root.AddComponent<DoorTweenController>();
                SetPrivateEnum(controller, "m_doorType", "Single");
                SetPrivateField(controller, "m_leftDoor", leftDoor.transform);
                SetPrivateField(controller, "m_openDistance", 3f);
                SetPrivateField(controller, "m_duration", 0.5f);

                root.SetActive(true);

                bool success = controller.TryGetClosedWorldCenter(out Vector3 initialCenter);
                Assert.IsTrue(success);
                Assert.AreEqual(new Vector3(10f, 0f, 5f), initialCenter);

                controller.SetOpen(true, true);

                bool afterOpenSuccess = controller.TryGetClosedWorldCenter(out Vector3 afterOpenCenter);
                Assert.IsTrue(afterOpenSuccess);
                Assert.AreEqual(initialCenter, afterOpenCenter);
                Assert.AreNotEqual(leftDoor.transform.position, afterOpenCenter);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// [기능]: 양문 열림 후에도 초기 캐시된 양문 중점 월드 좌표가 유효하게 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryGetClosedWorldCenter_DoubleDoor_RemainsAtInitialMidpointAfterOpen()
        {
            GameObject root = new GameObject("TestDoubleDoor");
            root.SetActive(false);

            try
            {
                GameObject leftDoor = new GameObject("LeftDoor");
                leftDoor.transform.SetParent(root.transform, false);
                leftDoor.transform.position = new Vector3(-2f, 0f, 0f);

                GameObject rightDoor = new GameObject("RightDoor");
                rightDoor.transform.SetParent(root.transform, false);
                rightDoor.transform.position = new Vector3(4f, 0f, 0f);

                var controller = root.AddComponent<DoorTweenController>();
                SetPrivateEnum(controller, "m_doorType", "Double");
                SetPrivateField(controller, "m_leftDoor", leftDoor.transform);
                SetPrivateField(controller, "m_rightDoor", rightDoor.transform);
                SetPrivateField(controller, "m_openDistance", 3f);
                SetPrivateField(controller, "m_duration", 0.5f);

                root.SetActive(true);

                bool success = controller.TryGetClosedWorldCenter(out Vector3 initialCenter);
                Assert.IsTrue(success);
                Assert.AreEqual(new Vector3(1f, 0f, 0f), initialCenter);

                controller.SetOpen(true, true);

                bool afterOpenSuccess = controller.TryGetClosedWorldCenter(out Vector3 afterOpenCenter);
                Assert.IsTrue(afterOpenSuccess);
                Assert.AreEqual(initialCenter, afterOpenCenter);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// [기능]: 동일한 상태로 SetOpen 호출 시 기존 트윈 참조를 재해석/재생성하지 않고 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SetOpen_SameState_KeepsCurrentTweenReference()
        {
            GameObject root = new GameObject("TestTweenSameState");
            root.SetActive(false);

            try
            {
                GameObject leftDoor = new GameObject("LeftDoor");
                leftDoor.transform.SetParent(root.transform, false);

                var controller = root.AddComponent<DoorTweenController>();
                SetPrivateEnum(controller, "m_doorType", "Single");
                SetPrivateField(controller, "m_leftDoor", leftDoor.transform);
                SetPrivateField(controller, "m_openDistance", 3f);
                SetPrivateField(controller, "m_duration", 0.5f);

                root.SetActive(true);

                controller.SetOpen(true);
                Tween firstTween = GetPrivateField<Tween>(controller, "m_leftTween");
                Assert.IsNotNull(firstTween);

                controller.SetOpen(true);
                Tween sameStateTween = GetPrivateField<Tween>(controller, "m_leftTween");
                Assert.AreSame(firstTween, sameStateTween);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// [기능]: 반대 상태로 SetOpen 호출 시 기존 트윈을 대체하고 새로운 트윈 참조를 생성하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SetOpen_OppositeState_ReplacesCurrentTween()
        {
            GameObject root = new GameObject("TestTweenOppositeState");
            root.SetActive(false);

            try
            {
                GameObject leftDoor = new GameObject("LeftDoor");
                leftDoor.transform.SetParent(root.transform, false);

                var controller = root.AddComponent<DoorTweenController>();
                SetPrivateEnum(controller, "m_doorType", "Single");
                SetPrivateField(controller, "m_leftDoor", leftDoor.transform);
                SetPrivateField(controller, "m_openDistance", 3f);
                SetPrivateField(controller, "m_duration", 0.5f);

                root.SetActive(true);

                controller.SetOpen(true);
                Tween firstTween = GetPrivateField<Tween>(controller, "m_leftTween");
                Assert.IsNotNull(firstTween);

                controller.SetOpen(false);
                Tween secondTween = GetPrivateField<Tween>(controller, "m_leftTween");
                Assert.IsNotNull(secondTween);
                Assert.AreNotSame(firstTween, secondTween);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            field.SetValue(target, value);
        }

        private static void SetPrivateEnum(object target, string fieldName, string enumValueName)
        {
            var field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            var enumType = field.FieldType;
            var enumValue = System.Enum.Parse(enumType, enumValueName);
            field.SetValue(target, enumValue);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            var field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            return (T)field.GetValue(target);
        }
    }
}
