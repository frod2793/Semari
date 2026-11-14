using System.Reflection;
using NUnit.Framework;
using Semari.Adapters.Level;
using Semari.Core.Domain;
using UnityEditor;
using UnityEngine;

namespace Semari.Tests.EditMode
{
    /// <summary>[기능]: 하차 직후 같은 운반자 또는 다른 운반자로 다시 붙는 오작동을 검증한다. [작성자]: 윤승종</summary>
    public sealed class RiderInteractionTests
    {
        /// <summary>[기능]: 안전 하차 후 재탑승 억제는 운반자가 아닌 탑승자 단위다. [작성자]: 윤승종</summary>
        [Test]
        public void Dismount_PreventsImmediateBoardingOnEitherCarrier()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, -.5f, 0); floor.transform.localScale = new Vector3(30, 1, 30);
            GameObject cat = null, dog = null, hamster = null;
            try
            {
                cat = Spawn("Cat", Animal.Cat, 1, 0, new Vector3(0, .03f, 0));
                dog = Spawn("Dog", Animal.Dog, 2, 1, new Vector3(4, .03f, 0));
                hamster = Spawn("Hamster", Animal.Hamster, 3, 2, new Vector3(0, .03f, 1));
                Physics.SyncTransforms();
                var first = cat.GetComponent<RiderMount>(); var second = dog.GetComponent<RiderMount>(); var rider = hamster.GetComponent<AnimalMotor>();
                Assert.IsTrue(first.TryBoard(rider)); Physics.SyncTransforms();
                Assert.IsTrue(first.TryDismount(rider));
                Assert.IsFalse(first.TryBoard(rider), "같은 운반자 즉시 재탑승");
                Assert.IsFalse(second.TryBoard(rider), "다른 운반자 즉시 재탑승");
            }
            finally { Object.DestroyImmediate(cat); Object.DestroyImmediate(dog); Object.DestroyImmediate(hamster); Object.DestroyImmediate(floor); }
        }
        /// <summary>[기능]: 실제 동물 프리팹을 권위가 있는 시험 인스턴스로 구성한다. [작성자]: 윤승종</summary>
        private static GameObject Spawn(string name, Animal animal, int actor, int slot, Vector3 position)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_" + name + ".prefab"), position, Quaternion.identity);
            var motor = go.GetComponent<AnimalMotor>(); Assert.IsTrue(motor.Initialize(actor, slot, animal)); Assert.IsTrue(motor.Entity.Initialize((ushort)(100 + slot), true));
            typeof(AnimalMotor).GetMethod("SetPlaying", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(motor, new object[] { true });
            return go;
        }
    }
}
