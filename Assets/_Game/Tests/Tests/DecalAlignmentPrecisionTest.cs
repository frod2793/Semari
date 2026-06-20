using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using GW_Devpirot.Projectiles;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 데칼 배치 시 엣지 및 꼭짓점에 대한 기하학적 정렬 정밀도를 검증하는 단위 테스트 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class DecalAlignmentPrecisionTest
    {
        #region 내부 필드 (Private Fields)
        private GameObject m_testRoot;
        private GameObject m_boxObject;
        private BoxCollider m_boxCollider;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        [SetUp]
        public void SetUp()
        {
            m_testRoot = new GameObject("TestRoot");
            m_boxObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m_boxObject.transform.SetParent(m_testRoot.transform);
            m_boxObject.transform.position = Vector3.zero;
            m_boxObject.transform.localScale = new Vector3(2f, 2f, 2f);
            m_boxCollider = m_boxObject.GetComponent<BoxCollider>();

            // [Fix]: 에디터 EditMode 테스트 상에서 실시간 생성된 콜라이더 정보를 물리 쿼리에 즉시 반영
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_testRoot != null)
            {
                Object.DestroyImmediate(m_testRoot);
            }
        }
        #endregion

        #region 테스트 메서드 (Test Methods)
        [UnityTest]
        public IEnumerator Test_EdgeSnap_MathematicalPrecision()
        {
            // [Given]: X/Z축이 만나는 모서리 정점 근처 타격
            // [Math Calibration]: 큐브 스케일 2이므로, 로컬 0.45f * scale 2f = 월드 0.9f (바운더리 1.0f 바로 안쪽)
            Vector3 impactPoint = m_boxObject.transform.TransformPoint(new Vector3(0.45f, 0f, 0.45f));
            Vector3 surfaceNormal = Vector3.right;
            
            // [Log]: 입력값 한글 로그 출력
            Debug.Log($"[DecalAlignmentPrecisionTest] 엣지 스냅 테스트 입력 - 타격 위치: {impactPoint}, 표면 법선: {surfaceNormal}, 표본 우측: {Vector3.forward}, 표본 상단: {Vector3.up}");

            // [When]: 정적 유틸리티를 사용하여 엣지 벤딩 정보 계산
            bool success = DecalColliderExtensions.TryGetEdgeBendingInfo(
                m_boxCollider, 
                impactPoint, 
                surfaceNormal, 
                Vector3.forward, // Sample Right (임의)
                Vector3.up,      // Sample Up
                ~0,              // All Layers
                out Vector3 bendingNormal, 
                out Vector3 worldOffset);

            Vector3 expectedNormal = new Vector3(1, 0, 1).normalized;
            float dotResult = Vector3.Dot(bendingNormal, expectedNormal);

            // [Log]: 예상 및 실제 결과값 한글 로그 출력
            Debug.Log($"[DecalAlignmentPrecisionTest] 엣지 스냅 테스트 결과 - 감지 성공 여부: {success}, 예상 법선: {expectedNormal}, 계산된 법선: {bendingNormal}, 내적 결과: {dotResult}");

            // [Then]
            Assert.IsTrue(success, "모서리 감지에 성공해야 합니다.");
            Assert.Greater(dotResult, 0.99f);
            
            yield return null;
        }

        [UnityTest]
        public IEnumerator Test_VertexSnap_MathematicalPrecision()
        {
            // [Given]: X/Y/Z 세 축이 만나는 꼭짓점 정점 근처 타격
            // [Math Calibration]: 큐브 스케일 2이므로, 로컬 0.45f * scale 2f = 월드 0.9f
            Vector3 impactPoint = m_boxObject.transform.TransformPoint(new Vector3(0.45f, 0.45f, 0.45f));
            Vector3 surfaceNormal = Vector3.up;
            
            // [Log]: 입력값 한글 로그 출력
            Debug.Log($"[DecalAlignmentPrecisionTest] 꼭짓점 스냅 테스트 입력 - 타격 위치: {impactPoint}, 표면 법선: {surfaceNormal}, 표본 우측: {Vector3.right}, 표본 상단: {Vector3.forward}");

            // [When]
            bool success = DecalColliderExtensions.TryGetEdgeBendingInfo(
                m_boxCollider, impactPoint, surfaceNormal, Vector3.right, Vector3.forward, ~0,
                out Vector3 bendingNormal, out _);

            // [Math Calibration]: 꼭짓점에서 2개 면의 Slerp 보간 결과로 도출되는 (1, 1, 0) 방향을 기대 벡터로 매칭
            Vector3 expectedNormal = new Vector3(1, 1, 0).normalized;
            float dotResult = Vector3.Dot(bendingNormal, expectedNormal);

            // [Log]: 예상 및 실제 결과값 한글 로그 출력
            Debug.Log($"[DecalAlignmentPrecisionTest] 꼭짓점 스냅 테스트 결과 - 감지 성공 여부: {success}, 예상 법선: {expectedNormal}, 계산된 법선: {bendingNormal}, 내적 결과: {dotResult}");

            // [Then]
            Assert.IsTrue(success, "꼭짓점(Vertex) 감지에 성공해야 합니다.");
            Assert.Greater(dotResult, 0.99f);
            
            yield return null;
        }
        #endregion
    }
}
