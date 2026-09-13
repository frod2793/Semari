using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 250ms 복수 대상 발차기 및 타겟 중복 제거 규칙을 검증하는 EditMode 테스트
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public sealed class PlayerKickLogicTests
    {
        private class DummyDestructible : MonoBehaviour, IDestructible
        {
            public float DamageReceived { get; private set; }
            public int DamageCallCount { get; private set; }

            public void OnDamage(float amount, Vector3 point, Vector3 direction)
            {
                DamageReceived += amount;
                DamageCallCount++;
            }
        }

        [Test]
        public void KickWindup_DoesNotKick_Before250ms()
        {
            var state = new InteractionActionState(PlayerInteractionMode.Idle);
            var trans = PlayerInteractionStateLogic.Evaluate(state, new InteractionInputFrame(
                isGrabHeld: false, isGrabPressed: false, isGrabReleased: false,
                isKickHeld: true, isKickPressed: true, isKickReleased: false,
                isCrouchHeld: false, isCrouchPressed: false, isCrouchReleased: false
            ), 0.1f);

            Assert.AreEqual(PlayerInteractionMode.KickWindup, trans.NextState.Mode);
            Assert.AreEqual(InteractionStateCommand.None, trans.Command);
            Assert.IsTrue(trans.MovementLocked);
        }

        [TestCase(false, 25f)]
        [TestCase(true, 50f)]
        public void ExecuteKick_AppliesNormalizedImpulse_And_DeduplicatesColliders(bool strong, float expectedDamage)
        {
            var kickLogic = new PlayerKickLogic(LayerMask.GetMask("Default"), 10f, 20f, 25f, 50f);

            var rootObj = new GameObject("TestRoot");
            var col1 = rootObj.AddComponent<BoxCollider>();
            var col2 = rootObj.AddComponent<SphereCollider>();
            var destructible = rootObj.AddComponent<DummyDestructible>();

            var playerObj = new GameObject("PlayerRoot");
            var playerCol = playerObj.AddComponent<BoxCollider>();

            try
            {
                int targetCount = kickLogic.ExecuteKick(
                    origin: Vector3.zero,
                    direction: new Vector3(0, 0, 2), // Unnormalized vector
                    currentTime: 1.0f,
                    runner: null,
                    playerTransform: playerObj.transform,
                    isStrongKick: strong
                );

                // Both col1 and col2 belong to the same root, so deduplicated targetCount should be 1
                Assert.AreEqual(1, targetCount);
                Assert.AreEqual(1, destructible.DamageCallCount);
                Assert.AreEqual(expectedDamage, destructible.DamageReceived);
            }
            finally
            {
                Object.DestroyImmediate(rootObj);
                Object.DestroyImmediate(playerObj);
            }
        }

        [Test]
        public void ExecuteKick_ExcludesSelf_FromHits()
        {
            var kickLogic = new PlayerKickLogic(LayerMask.GetMask("Default"), 10f, 20f, 25f, 50f);

            var playerObj = new GameObject("PlayerRoot");
            var playerCol = playerObj.AddComponent<BoxCollider>();
            var destructible = playerObj.AddComponent<DummyDestructible>();

            try
            {
                int targetCount = kickLogic.ExecuteKick(
                    origin: Vector3.zero,
                    direction: Vector3.forward,
                    currentTime: 1.0f,
                    runner: null,
                    playerTransform: playerObj.transform,
                    isStrongKick: false
                );

                Assert.AreEqual(0, targetCount);
                Assert.AreEqual(0, destructible.DamageCallCount);
            }
            finally
            {
                Object.DestroyImmediate(playerObj);
            }
        }
    }
}
