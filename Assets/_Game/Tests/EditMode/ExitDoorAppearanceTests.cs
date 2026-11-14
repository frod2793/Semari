using System.Reflection;
using NUnit.Framework;
using Semari.Adapters.Level;
using UnityEngine;

namespace Semari.Tests.EditMode
{
    /// <summary>[기능]: 기존 복제 문 상태가 충돌·색·문짝 위치·잠금 모양에 함께 반영됨을 검증한다. [작성자]: 윤승종</summary>
    public sealed class ExitDoorAppearanceTests
    {
        /// <summary>[기능]: 잠김과 열림의 복제는 공유 재질을 바꾸지 않고 모양과 색을 함께 갱신한다. [작성자]: 윤승종</summary>
        [Test]
        public void ReplicatedDoor_ChangesColorPivotLockAndBlockerTogether()
        {
            var root = new GameObject("Door"); var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube); var bar = new GameObject("Lock");
            try
            {
                var door = root.AddComponent<KeyDoor>(); var blocker = root.AddComponent<BoxCollider>();
                var renderer = leaf.GetComponent<Renderer>(); var material = renderer.sharedMaterial;
                door.Configure(new Collider[] { blocker }, root, root.transform);
                door.ConfigureAppearance(new[] { renderer }, leaf.transform, bar.transform);
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block); Color closed = block.GetColor("_BaseColor");
                typeof(KeyDoor).GetMethod("ApplyReplicated", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(door, new object[] { true });
                renderer.GetPropertyBlock(block); Color opened = block.GetColor("_BaseColor");
                Assert.IsTrue(door.IsOpen); Assert.IsFalse(blocker.enabled); Assert.IsTrue(root.activeSelf);
                Assert.Greater(Quaternion.Angle(Quaternion.identity, leaf.transform.localRotation), 89);
                Assert.Greater(Quaternion.Angle(Quaternion.identity, bar.transform.localRotation), 89);
                Assert.Greater(Vector4.Distance(closed, opened), .5f); Assert.AreSame(material, renderer.sharedMaterial);
                typeof(KeyDoor).GetMethod("ApplyReplicated", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(door, new object[] { false });
                Assert.IsTrue(blocker.enabled); Assert.Less(Quaternion.Angle(Quaternion.identity, leaf.transform.localRotation), .01);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(leaf); Object.DestroyImmediate(bar); }
        }
    }
}
