using System.Collections.Generic;
using System.Reflection;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameManager의 일반문 근접 판정, 틱별 초기화/캐싱 및 마스크 연산 static seam EditMode 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class GameManagerStandardDoorTests
    {
        private static readonly BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        /// <summary>
        /// [기능]: 유효하지 않은 문 중심 좌표가 감지될 때 1회 에러/경고 로그를 출력하고 invalid entry(false)로 캐싱하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ValidateStandardDoorEntries_InvalidCenter_LogsOnceAndCachesInvalidEntry()
        {
            LogAssert.Expect(LogType.Error, "[DoorTweenController] 왼쪽 또는 단일 문 Transform이 필요합니다.");
            GameObject root = new GameObject("TestDoorRoot");
            root.SetActive(false);
            try
            {
                GameObject doorObj = new GameObject("ValidDoor");
                doorObj.transform.SetParent(root.transform, false);
                DoorTweenController doorComp = root.AddComponent<DoorTweenController>();

                DoorTweenController[] doors = new DoorTweenController[] { doorComp, null };
                Vector3[] closedWorldCenters = new Vector3[2];

                bool[] validFlags = InvokeValidateStandardDoorEntries(doors, closedWorldCenters);

                Assert.IsNotNull(validFlags);
                Assert.AreEqual(2, validFlags.Length);
                Assert.IsFalse(validFlags[1], "null 문 항목은 false로 캐싱되어야 합니다.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// [기능]: 캐시된 invalid door(validDoors[i] == false) 항목이 존재하는 경우, 틱마다 초기화를 재시도하거나 추가 로그를 발생시키지 않고 output에 null을 기록하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CollectStandardDoorNearestDistances_InvalidCachedDoor_DoesNotRetryInitializationOrLog()
        {
            Vector3[] closedWorldCenters = new Vector3[] { new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f) };
            bool[] validDoors = new bool[] { true, false };
            Vector3[] activePlayerPositions = new Vector3[] { new Vector3(0f, 0f, 2f) };
            List<float?> output = new List<float?>();

            InvokeCollectStandardDoorNearestDistances(closedWorldCenters, validDoors, activePlayerPositions, output);

            Assert.AreEqual(2, output.Count);
            Assert.IsNotNull(output[0], "유효한 문은 최단거리 제곱값이 저장되어야 합니다.");
            Assert.IsNull(output[1], "invalid 캐시 문은 null 거리로 채워져야 합니다.");
        }

        /// <summary>
        /// [기능]: 일부 문 항목의 거리가 null(invalid)인 경우에도 다른 유효한 문들의 거리 수집 연산이 차단되지 않고 정상 수행되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CollectStandardDoorNearestDistances_NullEntry_DoesNotBlockOtherValidDoor()
        {
            Vector3[] closedWorldCenters = new Vector3[] { new Vector3(0f, 0f, 0f), new Vector3(5f, 0f, 0f) };
            bool[] validDoors = new bool[] { false, true };
            Vector3[] activePlayerPositions = new Vector3[] { new Vector3(5f, 0f, 1f) };
            List<float?> output = new List<float?>();

            InvokeCollectStandardDoorNearestDistances(closedWorldCenters, validDoors, activePlayerPositions, output);

            Assert.AreEqual(2, output.Count);
            Assert.IsNull(output[0]);
            Assert.IsNotNull(output[1]);
            Assert.AreEqual(1f, output[1].Value, 0.0001f);
        }

        /// <summary>
        /// [기능]: 두 명 이상의 활성 플레이어가 존재할 때 문별로 가장 가까운 플레이어와의 제곱거리를 선택하여 수집하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CollectStandardDoorNearestDistances_TwoPlayers_UsesNearestSquaredDistancePerDoor()
        {
            Vector3[] closedWorldCenters = new Vector3[] { new Vector3(0f, 0f, 0f) };
            bool[] validDoors = new bool[] { true };
            Vector3[] activePlayerPositions = new Vector3[] { new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, 2f) };
            List<float?> output = new List<float?>();

            InvokeCollectStandardDoorNearestDistances(closedWorldCenters, validDoors, activePlayerPositions, output);

            Assert.AreEqual(1, output.Count);
            Assert.IsNotNull(output[0]);
            Assert.AreEqual(4.0f, output[0].Value, 0.0001f);
        }

        /// <summary>
        /// [기능]: 서버에서 플레이어들의 위치와 개방 거리를 기반으로 문 개방 비트마스크를 연산할 때 예상된 비트마스크가 정상 생성되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CalculateStandardDoorOpenMaskForServer_ValidPlayers_ProducesExpectedMask()
        {
            Vector3[] closedWorldCenters = new Vector3[] { new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f) };
            bool[] validDoors = new bool[] { true, true };
            Vector3[] activePlayerPositions = new Vector3[] { new Vector3(1f, 0f, 0f) };
            float openDistance = 3.0f;
            List<float?> distanceBuffer = new List<float?>();

            bool success = InvokeTryCalculateStandardDoorOpenMaskForServer(
                closedWorldCenters,
                validDoors,
                activePlayerPositions,
                openDistance,
                distanceBuffer,
                out uint mask,
                out string error);

            Assert.IsTrue(success);
            Assert.AreEqual(string.Empty, error);
            Assert.AreEqual(1u, mask, "문 0만 개방 거리 내에 있으므로 비트 0(1u)만 설정되어야 합니다.");
        }

        /// <summary>
        /// [기능]: Late Join 플레이어 동기화(Spawned immediate) 시 복제된 개방 비트마스크 상태가 트윈 애니메이션 없이 즉시 적용되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ApplyStandardDoorOpenMask_SpawnedImmediate_AppliesReplicatedStateWithoutTween()
        {
            GameObject root = new GameObject("TestDoorRootImmediate");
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

                DoorTweenController[] doors = new DoorTweenController[] { controller };
                InvokeApplyStandardDoorOpenMask(doors, 1u, immediate: true);

                bool isOpen = GetPrivateField<bool>(controller, "m_isOpen");
                Assert.IsTrue(isOpen, "문 상태가 개방으로 설정되어야 합니다.");
                DG.Tweening.Tween tween = GetPrivateField<DG.Tweening.Tween>(controller, "m_leftTween");
                Assert.IsNull(tween, "immediate 적용 시 트윈이 생성되지 않아야 합니다.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// [기능]: OnChangedRender 네트워크 상태 렌더링 동기화 시 복제된 개방 비트마스크 상태가 트윈 애니메이션과 함께 적용되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ApplyStandardDoorOpenMask_OnChangedRender_AppliesReplicatedStateWithTween()
        {
            GameObject root = new GameObject("TestDoorRootTween");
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

                DoorTweenController[] doors = new DoorTweenController[] { controller };
                InvokeApplyStandardDoorOpenMask(doors, 1u, immediate: false);

                bool isOpen = GetPrivateField<bool>(controller, "m_isOpen");
                Assert.IsTrue(isOpen, "문 상태가 개방으로 설정되어야 합니다.");
                DG.Tweening.Tween tween = GetPrivateField<DG.Tweening.Tween>(controller, "m_leftTween");
                Assert.IsNotNull(tween, "immediate=false 적용 시 트윈 애니메이션 참조가 생성되어야 합니다.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static bool[] InvokeValidateStandardDoorEntries(IReadOnlyList<DoorTweenController> doors, Vector3[] closedWorldCenters)
        {
            MethodInfo method = typeof(GameManager).GetMethod("ValidateStandardDoorEntries", StaticPrivate);
            Assert.IsNotNull(method, "GameManager.ValidateStandardDoorEntries가 존재해야 합니다.");
            return (bool[])method.Invoke(null, new object[] { doors, closedWorldCenters });
        }

        private static void InvokeCollectStandardDoorNearestDistances(IReadOnlyList<Vector3> closedWorldCenters, IReadOnlyList<bool> validDoors, IReadOnlyList<Vector3> activePlayerPositions, List<float?> output)
        {
            MethodInfo method = typeof(GameManager).GetMethod("CollectStandardDoorNearestDistances", StaticPrivate);
            Assert.IsNotNull(method, "GameManager.CollectStandardDoorNearestDistances가 존재해야 합니다.");
            method.Invoke(null, new object[] { closedWorldCenters, validDoors, activePlayerPositions, output });
        }

        private static bool InvokeTryCalculateStandardDoorOpenMaskForServer(IReadOnlyList<Vector3> closedWorldCenters, IReadOnlyList<bool> validDoors, IReadOnlyList<Vector3> activePlayerPositions, float openDistance, List<float?> distanceBuffer, out uint mask, out string error)
        {
            MethodInfo method = typeof(GameManager).GetMethod("TryCalculateStandardDoorOpenMaskForServer", StaticPrivate);
            Assert.IsNotNull(method, "GameManager.TryCalculateStandardDoorOpenMaskForServer가 존재해야 합니다.");
            object[] args = new object[] { closedWorldCenters, validDoors, activePlayerPositions, openDistance, distanceBuffer, 0u, string.Empty };
            bool result = (bool)method.Invoke(null, args);
            mask = (uint)args[5];
            error = (string)args[6];
            return result;
        }

        private static void InvokeApplyStandardDoorOpenMask(IReadOnlyList<DoorTweenController> doors, uint openMask, bool immediate)
        {
            MethodInfo method = typeof(GameManager).GetMethod("ApplyStandardDoorOpenMask", StaticPrivate);
            Assert.IsNotNull(method, "GameManager.ApplyStandardDoorOpenMask가 존재해야 합니다.");
            method.Invoke(null, new object[] { doors, openMask, immediate });
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            field.SetValue(target, value);
        }

        private static void SetPrivateEnum(object target, string fieldName, string enumValueName)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            var enumType = field.FieldType;
            var enumValue = System.Enum.Parse(enumType, enumValueName);
            field.SetValue(target, enumValue);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, $"필드 '{fieldName}'을(를) 찾을 수 없습니다.");
            return (T)field.GetValue(target);
        }
    }
}
