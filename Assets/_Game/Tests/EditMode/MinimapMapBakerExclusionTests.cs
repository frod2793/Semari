using System;
using System.Reflection;
using GW_Devpirot.Editor;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 미니맵 베이크 제외 marker가 Renderer 수집 범위에 적용되는지 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MinimapMapBakerExclusionTests
    {
        /// <summary>
        /// [기능]: MinimapBakeExclude가 붙은 ancestor 아래 Renderer만 베이크 대상에서 제외되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이름과 무관한 명시적 hierarchy 제외 계약의 RED 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CollectIncludedRenderers_ExcludesRendererUnderMarkedAncestor()
        {
            Type markerType = typeof(MinimapMapBaker).Assembly.GetType("GW_Devpirot.Editor.MinimapBakeExclude");
            Assert.IsNotNull(markerType, "MinimapBakeExclude marker 컴포넌트가 필요합니다.");

            MethodInfo collectMethod = typeof(MinimapMapBaker).GetMethod(
                "CollectIncludedRenderers",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(collectMethod, "베이커가 marker를 적용하는 Renderer 수집 메서드를 제공해야 합니다.");

            GameObject root = new GameObject("MapRoot");
            GameObject excludedAncestor = new GameObject("ArbitraryExcludedGroup");
            GameObject excludedObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject includedObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                excludedAncestor.transform.SetParent(root.transform);
                excludedObject.name = "ExcludedRendererWithoutNameConvention";
                excludedObject.transform.SetParent(excludedAncestor.transform);
                includedObject.name = "IncludedRenderer";
                includedObject.transform.SetParent(root.transform);
                excludedAncestor.AddComponent(markerType);

                Renderer[] result = collectMethod.Invoke(null, new object[] { root }) as Renderer[];
                Assert.IsNotNull(result);
                CollectionAssert.Contains(result, includedObject.GetComponent<Renderer>());
                CollectionAssert.DoesNotContain(result, excludedObject.GetComponent<Renderer>());
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
