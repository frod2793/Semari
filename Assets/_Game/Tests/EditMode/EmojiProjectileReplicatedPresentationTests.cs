using System.Reflection;
using GW_Devpirot.Projectiles;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 복제된 이모지 투사체 상태가 모든 peer의 로컬 표현에 동일하게 반영되는지 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EmojiProjectileReplicatedPresentationTests
    {
        #region 내부 상수 (Private Constants)
        private const string k_ProjectilePrefabPath = "Assets/_Game/Prefabs/Throw_Card.prefab";
        private const string k_ApplyPresentationMethodName = "ApplyReplicatedStatePresentation";
        #endregion

        #region 테스트 메서드 (Test Methods)
        /// <summary>
        /// [기능]: 복제된 부착 상태가 Interaction 레이어, Trigger Collider, 부착 그래픽으로 수렴하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ReplicatedStuckState_AppliesInteractionColliderAndGraphicsLocally()
        {
            EmojiProjectile projectile = CreateProjectileInstance();
            try
            {
                Collider flyingCollider = GetPrivateField<Collider>(projectile, "m_flyingCollider");
                GameObject flyingGraphic = GetPrivateField<GameObject>(projectile, "m_flyingGraphic");
                GameObject decalGraphic = GetPrivateField<GameObject>(projectile, "m_decalGraphic");
                int interactionLayer = LayerMask.NameToLayer("Interaction");
                Assert.AreNotEqual(-1, interactionLayer, "Interaction 레이어가 프로젝트에 정의되어 있어야 합니다.");

                projectile.gameObject.layer = LayerMask.NameToLayer("Default");
                flyingCollider.enabled = false;
                flyingCollider.isTrigger = false;
                flyingGraphic.SetActive(true);
                decalGraphic.SetActive(false);

                InvokeReplicatedPresentation(projectile, true, false);

                Assert.AreEqual(interactionLayer, projectile.gameObject.layer);
                Assert.IsTrue(flyingCollider.enabled);
                Assert.IsTrue(flyingCollider.isTrigger);
                Assert.IsFalse(flyingGraphic.activeSelf);
                Assert.IsTrue(decalGraphic.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(projectile.gameObject);
            }
        }

        /// <summary>
        /// [기능]: 복제된 폭발 상태가 모든 Collider를 끄고 폭발 그래픽만 표시하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ReplicatedExplodingState_DisablesCollidersAndConvergesGraphicsLocally()
        {
            EmojiProjectile projectile = CreateProjectileInstance();
            try
            {
                GameObject flyingGraphic = GetPrivateField<GameObject>(projectile, "m_flyingGraphic");
                GameObject decalGraphic = GetPrivateField<GameObject>(projectile, "m_decalGraphic");
                GameObject explosionEffect = new("TestExplosionEffect");
                explosionEffect.transform.SetParent(projectile.transform, false);
                explosionEffect.SetActive(false);
                SetPrivateField(projectile, "m_explosionEffect", explosionEffect);

                Collider[] colliders = projectile.GetComponentsInChildren<Collider>(true);
                Assert.IsNotEmpty(colliders, "투사체 프리팹에는 비활성화할 Collider가 필요합니다.");
                for (int index = 0; index < colliders.Length; index++)
                {
                    colliders[index].enabled = true;
                }
                flyingGraphic.SetActive(true);
                decalGraphic.SetActive(true);

                InvokeReplicatedPresentation(projectile, false, true);

                for (int index = 0; index < colliders.Length; index++)
                {
                    Assert.IsFalse(colliders[index].enabled, $"{colliders[index].name} Collider가 비활성화되어야 합니다.");
                }
                Assert.IsFalse(flyingGraphic.activeSelf);
                Assert.IsFalse(decalGraphic.activeSelf);
                Assert.IsTrue(explosionEffect.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(projectile.gameObject);
            }
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 실제 투사체 프리팹 인스턴스를 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static EmojiProjectile CreateProjectileInstance()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k_ProjectilePrefabPath);
            Assert.IsNotNull(prefab, "Throw_Card 프리팹을 로드할 수 없습니다.");

            GameObject instance = Object.Instantiate(prefab);
            EmojiProjectile projectile = instance.GetComponent<EmojiProjectile>();
            Assert.IsNotNull(projectile, "Throw_Card 프리팹에는 EmojiProjectile이 필요합니다.");
            return projectile;
        }

        /// <summary>
        /// [기능]: 복제 상태의 로컬 표현 적용 경계를 호출합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void InvokeReplicatedPresentation(
            EmojiProjectile projectile,
            bool isStuck,
            bool isExploding)
        {
            MethodInfo method = typeof(EmojiProjectile).GetMethod(
                k_ApplyPresentationMethodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(
                method,
                "EmojiProjectile은 권위 상태 쓰기와 분리된 로컬 복제 표현 적용 메서드를 제공해야 합니다.");
            method.Invoke(projectile, new object[] { isStuck, isExploding });
        }

        /// <summary>
        /// [기능]: 테스트 대상의 private 직렬화 필드를 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static T GetPrivateField<T>(EmojiProjectile projectile, string fieldName)
            where T : Object
        {
            FieldInfo field = typeof(EmojiProjectile).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");

            T value = field.GetValue(projectile) as T;
            Assert.IsNotNull(value, $"{fieldName} 참조가 프리팹에 연결되어 있어야 합니다.");
            return value;
        }

        /// <summary>
        /// [기능]: 테스트 대상의 private 직렬화 필드를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void SetPrivateField(
            EmojiProjectile projectile,
            string fieldName,
            Object value)
        {
            FieldInfo field = typeof(EmojiProjectile).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"{fieldName} 필드를 찾을 수 없습니다.");
            field.SetValue(projectile, value);
        }
        #endregion
    }
}
