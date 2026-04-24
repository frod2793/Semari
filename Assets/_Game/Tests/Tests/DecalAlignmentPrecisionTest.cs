using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using GW_Devpirot.Projectiles;

namespace GW_Devpirot.Tests
{
    public class DecalAlignmentPrecisionTest
    {
        private GameObject m_testRoot;
        private GameObject m_boxObject;
        private BoxCollider m_boxCollider;

        [SetUp]
        public void SetUp()
        {
            m_testRoot = new GameObject("TestRoot");
            m_boxObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            m_boxObject.transform.SetParent(m_testRoot.transform);
            m_boxObject.transform.position = Vector3.zero;
            m_boxObject.transform.localScale = new Vector3(2f, 2f, 2f);
            m_boxCollider = m_boxObject.GetComponent<BoxCollider>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_testRoot);
        }

        [UnityTest]
        public IEnumerator Test_EdgeSnap_MathematicalPrecision()
        {
            // [Given]: X/Z축이 만나는 모서리 정점 근처 타격 (로컬 [1, 0, 1])
            Vector3 impactPoint = m_boxObject.transform.TransformPoint(new Vector3(0.9f, 0f, 0.9f));
            Vector3 surfaceNormal = Vector3.right;
            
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

            // [Then]
            Assert.IsTrue(success, "모서리 감지에 성공해야 합니다.");
            Vector3 expectedNormal = new Vector3(1, 0, 1).normalized;
            Assert.Greater(Vector3.Dot(bendingNormal, expectedNormal), 0.99f);
            
            yield return null;
        }

        [UnityTest]
        public IEnumerator Test_VertexSnap_MathematicalPrecision()
        {
            // [Given]: X/Y/Z 세 축이 만나는 꼭짓점 정점 근처 타격
            Vector3 impactPoint = m_boxObject.transform.TransformPoint(new Vector3(0.9f, 0.9f, 0.9f));
            Vector3 surfaceNormal = Vector3.up;
            
            // [When]
            bool success = DecalColliderExtensions.TryGetEdgeBendingInfo(
                m_boxCollider, impactPoint, surfaceNormal, Vector3.right, Vector3.forward, ~0,
                out Vector3 bendingNormal, out _);

            // [Then]
            Assert.IsTrue(success, "꼭짓점(Vertex) 감지에 성공해야 합니다.");
            Vector3 expectedNormal = new Vector3(1, 1, 1).normalized;
            Assert.Greater(Vector3.Dot(bendingNormal, expectedNormal), 0.99f);
            
            yield return null;
        }
    }
}
