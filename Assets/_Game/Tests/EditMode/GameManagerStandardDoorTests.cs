using System;
using System.Reflection;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameManager의 일반문 비트마스크 적용 및 null 항목 예외 방지 동작을 검증하는 EditMode 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class GameManagerStandardDoorTests
    {
        private GameObject[] m_testObjects;

        [TearDown]
        public void TearDown()
        {
            if (m_testObjects != null)
            {
                for (int i = 0; i < m_testObjects.Length; i++)
                {
                    if (m_testObjects[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(m_testObjects[i]);
                    }
                }
                m_testObjects = null;
            }
        }

        /// <summary>
        /// [기능]: 비트마스크의 각 비트가 비트 위치에 해당하는 문에 독립적으로 반영되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ApplyStandardDoorOpenMask_IndependentBits_ApplyMatchingDoorStates()
        {
            // Arrange
            DoorTweenController door0 = CreateTestDoor("Door0");
            DoorTweenController door1 = CreateTestDoor("Door1");
            DoorTweenController door2 = CreateTestDoor("Door2");

            DoorTweenController[] doors = new[] { door0, door1, door2 };
            uint mask = 5u; // 0b101 -> 0번: open, 1번: closed, 2번: open

            // Act
            InvokeApplyStandardDoorOpenMask(doors, mask, true);

            // Assert
            Assert.IsTrue(door0.IsOpen, "0번 비트가 1이므로 0번 문은 열림 상태여야 합니다.");
            Assert.IsFalse(door1.IsOpen, "1번 비트가 0이므로 1번 문은 닫힘 상태여야 합니다.");
            Assert.IsTrue(door2.IsOpen, "2번 비트가 1이므로 2번 문은 열림 상태여야 합니다.");
        }

        /// <summary>
        /// [기능]: 문 목록 중 일부 항목이 null인 경우 예외를 발생시키지 않고 유효한 문 상태를 정상 적용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ApplyStandardDoorOpenMask_NullEntry_DoesNotBlockValidDoor()
        {
            // Arrange
            DoorTweenController door0 = CreateTestDoor("Door0_NullTest");
            DoorTweenController door2 = CreateTestDoor("Door2_NullTest");

            DoorTweenController[] doors = new DoorTweenController[] { door0, null, door2 };
            uint mask = 5u; // 0b101 -> 0번: open, 1번(null): pass, 2번: open

            // Act & Assert
            Assert.DoesNotThrow(() => InvokeApplyStandardDoorOpenMask(doors, mask, true));
            Assert.IsTrue(door0.IsOpen, "0번 비트가 1이므로 0번 문은 열림 상태여야 합니다.");
            Assert.IsTrue(door2.IsOpen, "2번 비트가 1이므로 2번 문은 열림 상태여야 합니다.");
        }

        private DoorTweenController CreateTestDoor(string rootName)
        {
            GameObject root = new GameObject(rootName);
            root.SetActive(false);

            GameObject leftDoor = new GameObject("LeftDoor");
            leftDoor.transform.SetParent(root.transform, false);

            var controller = root.AddComponent<DoorTweenController>();
            SetPrivateEnum(controller, "m_doorType", "Single");
            SetPrivateField(controller, "m_leftDoor", leftDoor.transform);
            SetPrivateField(controller, "m_openDistance", 3f);
            SetPrivateField(controller, "m_duration", 0.5f);

            root.SetActive(true);

            if (m_testObjects == null)
            {
                m_testObjects = new GameObject[1] { root };
            }
            else
            {
                Array.Resize(ref m_testObjects, m_testObjects.Length + 1);
                m_testObjects[m_testObjects.Length - 1] = root;
            }

            return controller;
        }

        private static void InvokeApplyStandardDoorOpenMask(DoorTweenController[] doors, uint openMask, bool immediate)
        {
            MethodInfo method = typeof(GameManager).GetMethod(
                "ApplyStandardDoorOpenMask",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(method, "GameManager.ApplyStandardDoorOpenMask 메서드를 찾을 수 없습니다.");
            method.Invoke(null, new object[] { doors, openMask, immediate });
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            field.SetValue(target, value);
        }

        private static void SetPrivateEnum(object target, string fieldName, string enumValueName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            Type enumType = field.FieldType;
            object enumValue = Enum.Parse(enumType, enumValueName);
            field.SetValue(target, enumValue);
        }
    }
}
