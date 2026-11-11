using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 동물 물리 튜닝 값을 보관하며 상대 능력 규칙은 Core 카탈로그를 사용한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 단계 1 — 점프 임펄스를 최고점 높이로 바꾸고 가감속·공중 가속·턱 높이를 추가</summary>
    [CreateAssetMenu(menuName = "Semari/동물 프로필")]
    public sealed class AnimalProfile : ScriptableObject
    {
        [SerializeField] private Animal m_animal;
        [SerializeField, Min(0.01f)] private float m_moveSpeed = 4;
        [SerializeField, Min(0.01f)] private float m_groundAcceleration = 15;
        [SerializeField, Min(0.01f)] private float m_groundDeceleration = 20;
        [SerializeField, Min(0.01f)] private float m_airAcceleration = 6;
        [SerializeField, Min(0)] private float m_stepHeight = 0.2f;
        [SerializeField, Min(0.01f)] private float m_jumpHeight = 0.5f;
        [SerializeField, Min(0.01f)] private float m_mass = 1;
        [SerializeField, Min(0.01f)] private float m_capsuleRadius = 0.3f;
        [SerializeField, Min(0.02f)] private float m_capsuleHeight = 1;
        [SerializeField] private Vector3 m_mountOffset = new Vector3(0, 0.8f, 0);
        public Animal Animal => m_animal;
        public float MoveSpeed => m_moveSpeed;
        public float GroundAcceleration => m_groundAcceleration;
        public float GroundDeceleration => m_groundDeceleration;
        public float AirAcceleration => m_airAcceleration;
        public float StepHeight => m_stepHeight;
        public float JumpHeight => m_jumpHeight;
        public float Mass => m_mass;
        public float CapsuleRadius => m_capsuleRadius;
        public float CapsuleHeight => m_capsuleHeight;
        public Vector3 MountOffset => m_mountOffset;
        public bool IsValid => LobbyRules.IsValidAnimal(m_animal) && IsPositiveFinite(m_moveSpeed) && IsPositiveFinite(m_groundAcceleration) && IsPositiveFinite(m_groundDeceleration) && IsPositiveFinite(m_airAcceleration) && IsFinite(m_stepHeight) && m_stepHeight >= 0 && IsPositiveFinite(m_jumpHeight) && IsPositiveFinite(m_mass) && IsPositiveFinite(m_capsuleRadius) && IsPositiveFinite(m_capsuleHeight) && m_capsuleHeight >= m_capsuleRadius * 2 && IsFinite(m_mountOffset.x) && IsFinite(m_mountOffset.y) && IsFinite(m_mountOffset.z);

        /// <summary>[기능]: N6 빌더가 명시적인 플레이테스트 후보 값을 설정한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 점프 최고점·가감속·공중 가속·턱 높이 인자 추가</summary>
        public void Configure(Animal animal, float speed, float groundAcceleration, float groundDeceleration, float airAcceleration, float stepHeight, float jumpHeight, float mass, float radius, float height, Vector3 mountOffset)
        {
            m_animal = animal; m_moveSpeed = speed; m_groundAcceleration = groundAcceleration; m_groundDeceleration = groundDeceleration;
            m_airAcceleration = airAcceleration; m_stepHeight = stepHeight; m_jumpHeight = jumpHeight; m_mass = mass;
            m_capsuleRadius = radius; m_capsuleHeight = height; m_mountOffset = mountOffset;
        }

        /// <summary>[기능]: 양의 유한 물리 값을 검사한다. [작성자]: 윤승종</summary>
        private static bool IsPositiveFinite(float value) { return IsFinite(value) && value > 0; }

        /// <summary>[기능]: 유한 수치를 검사한다. [작성자]: 윤승종</summary>
        private static bool IsFinite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
    }
}
