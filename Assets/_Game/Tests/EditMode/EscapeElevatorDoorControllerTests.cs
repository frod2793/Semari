using System.Reflection;
using System.Text.RegularExpressions;
using GW_Devpirot.Data;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 금고 상태 기반 탈출 엘리베이터 문 제어(EscapeElevatorDoorController) EditMode 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class EscapeElevatorDoorControllerTests
    {
        private GameObject m_rootObject;
        private GameManager m_gameManager;
        private DoorTweenController m_doorTweenController;
        private EscapeElevatorDoorController m_elevatorDoorController;

        [SetUp]
        public void SetUp()
        {
            m_rootObject = new GameObject("TestElevatorDoorRoot");
            m_rootObject.SetActive(false);

            m_gameManager = m_rootObject.AddComponent<GameManager>();

            GameObject doorChild = new GameObject("LeftDoor");
            doorChild.transform.SetParent(m_rootObject.transform, false);

            m_doorTweenController = m_rootObject.AddComponent<DoorTweenController>();
            SetPrivateEnum(m_doorTweenController, "m_doorType", "Single");
            SetPrivateField(m_doorTweenController, "m_leftDoor", doorChild.transform);

            m_elevatorDoorController = m_rootObject.AddComponent<EscapeElevatorDoorController>();
            SetPrivateField(m_elevatorDoorController, "m_gameManager", m_gameManager);
            SetPrivateField(m_elevatorDoorController, "m_door", m_doorTweenController);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_rootObject != null)
            {
                Object.DestroyImmediate(m_rootObject);
            }
        }

        /// <summary>
        /// [기능]: Locked 단계일 때 IsOpen 속성이 false인지 검증합니다.
        /// </summary>
        [Test]
        public void RefreshFromCurrentPhase_LockedPhase_DoorClosed()
        {
            m_rootObject.SetActive(true);
            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.Locked);

            Assert.IsFalse(m_elevatorDoorController.IsOpen);
        }

        /// <summary>
        /// [기능]: VaultOpened 단계일 때 IsOpen 속성이 true인지 검증합니다.
        /// </summary>
        [Test]
        public void RefreshFromCurrentPhase_VaultOpenedPhase_DoorOpened()
        {
            m_rootObject.SetActive(true);
            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.VaultOpened);

            Assert.IsTrue(m_elevatorDoorController.IsOpen);
        }

        /// <summary>
        /// [기능]: Cleared 및 Arrested 단계 이벤트 수신 시 기존 문 상태를 유지하는지 검증합니다.
        /// </summary>
        [Test]
        public void ObjectivePhaseChanged_ClearedOrArrestedPhase_RetainsPreviousState()
        {
            m_rootObject.SetActive(true);
            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.VaultOpened);
            Assert.IsTrue(m_elevatorDoorController.IsOpen, "VaultOpened 단계에서는 열림 상태여야 합니다.");

            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.Cleared);
            Assert.IsTrue(m_elevatorDoorController.IsOpen, "Cleared 단계 변경 시 기존 Open 상태를 유지해야 합니다.");

            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.Arrested);
            Assert.IsTrue(m_elevatorDoorController.IsOpen, "Arrested 단계 변경 시 기존 Open 상태를 유지해야 합니다.");
        }

        /// <summary>
        /// [기능]: 동일한 단계 이벤트가 중복 수신되어도 상태 오염이 발생하는지 검증합니다.
        /// </summary>
        [Test]
        public void ObjectivePhaseChanged_DuplicatePhaseEvents_NoStateCorruption()
        {
            m_rootObject.SetActive(true);
            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.VaultOpened);
            Assert.IsTrue(m_elevatorDoorController.IsOpen);

            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.VaultOpened);
            Assert.IsTrue(m_elevatorDoorController.IsOpen);

            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.Locked);
            Assert.IsFalse(m_elevatorDoorController.IsOpen);

            InvokeObjectivePhaseChanged(m_elevatorDoorController, RoundObjectivePhase.Locked);
            Assert.IsFalse(m_elevatorDoorController.IsOpen);
        }

        /// <summary>
        /// [기능]: 필수 참조가 누락되었을 때 에러를 출력하고 무침몰 처리하는지 검증합니다.
        /// </summary>
        [Test]
        public void ResolveReferences_MissingReferences_LogsErrorOnce()
        {
            GameObject standaloneGo = new GameObject("StandaloneElevatorDoorController");
            standaloneGo.SetActive(false);
            EscapeElevatorDoorController standaloneController = standaloneGo.AddComponent<EscapeElevatorDoorController>();

            LogAssert.Expect(LogType.Error, new Regex("\\[EscapeElevatorDoorController\\]"));
            InvokeResolveReferences(standaloneController);

            Assert.IsFalse(standaloneController.IsOpen);
            Object.DestroyImmediate(standaloneGo);
        }

        private static void InvokeObjectivePhaseChanged(EscapeElevatorDoorController controller, RoundObjectivePhase phase)
        {
            MethodInfo method = typeof(EscapeElevatorDoorController).GetMethod(
                "HandleObjectivePhaseChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (method != null)
            {
                method.Invoke(controller, new object[] { phase });
            }
        }

        private static void InvokeResolveReferences(EscapeElevatorDoorController controller)
        {
            MethodInfo method = typeof(EscapeElevatorDoorController).GetMethod(
                "ResolveReferences",
                BindingFlags.Instance | BindingFlags.NonPublic);
            method?.Invoke(controller, null);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null)
            {
                field.SetValue(target, value);
            }
        }

        private static void SetPrivateEnum(object target, string fieldName, string enumValueName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null)
            {
                object enumValue = System.Enum.Parse(field.FieldType, enumValueName);
                field.SetValue(target, enumValue);
            }
        }
    }
}
