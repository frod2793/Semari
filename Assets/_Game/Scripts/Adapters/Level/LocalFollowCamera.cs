using Semari.Adapters.Input;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 로컬 동물을 1인칭 또는 3인칭으로 추종한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 7쪽 — 동물별 눈높이·3인칭 거리, 시점별 FOV 60/55, 3인칭 벽 충돌 거리 축소.
    /// near clip 0.05, 동물별 벽 검사 반지름, 다른 동물은 벽으로 보지 않음, 몸 안 진입 시 몸 숨김, 바인딩 시 스폰 방향 yaw</summary>
    public sealed class LocalFollowCamera : MonoBehaviour
    {
        #region 상수 (Constants)
        /// <summary>충돌 지점에서 카메라를 당기는 여유(m).</summary>
        private const float CollisionMargin = 0.05f;
        #endregion

        private readonly RaycastHit[] m_wallHits = new RaycastHit[16];
        private Camera m_camera;
        private Rigidbody m_targetBody;
        private Animal m_animal;
        private bool m_isBodyHidden;
        private Transform m_target;
        private SemariInputCollector m_input;
        private Renderer[] m_renderers;
        private bool[] m_originalEnabled;
        public CameraMode Mode { get; private set; }

        /// <summary>[기능]: 카메라 컴포넌트를 한 번 캐시한다. [작성자]: 윤승종</summary>
        private void Awake()
        {
            m_camera = GetComponent<Camera>();
            if (m_camera != null) { m_camera.nearClipPlane = CameraRig.NearClip; }
        }

        /// <summary>[기능]: 로컬 동물·동물 종류와 시점 입력을 바인딩한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 동물 인자 추가, FOV 적용</summary>
        public void Bind(Transform target, SemariInputCollector input, Animal animal)
        {
            RestoreRenderers();
            m_target = target;
            m_input = input;
            m_animal = animal;
            m_isBodyHidden = false;
            m_targetBody = target != null ? target.GetComponent<Rigidbody>() : null;
            if (target != null && input != null) { input.SetInitialYaw(target.eulerAngles.y); }
            ApplyFov();
            m_renderers = target != null ? target.GetComponentsInChildren<Renderer>(true) : null;
            m_originalEnabled = m_renderers != null ? new bool[m_renderers.Length] : null;
            if (m_renderers != null)
            {
                for (int i = 0; i < m_renderers.Length; i++)
                {
                    m_originalEnabled[i] = m_renderers[i] != null && m_renderers[i].enabled;
                }
            }

            ApplyVisibility();
        }

        /// <summary>[기능]: 로컬 렌더러와 카메라 시점을 전환한다. [작성자]: 윤승종</summary>
        public void SetMode(CameraMode mode)
        {
            Mode = mode == CameraMode.FirstPerson ? CameraMode.FirstPerson : CameraMode.ThirdPerson;
            ApplyVisibility();
            ApplyFov();
        }

        /// <summary>[기능]: 현재 시점의 수직 FOV를 카메라에 적용한다. [작성자]: 윤승종</summary>
        private void ApplyFov()
        {
            if (m_camera != null) { m_camera.fieldOfView = CameraRig.VerticalFov(Mode == CameraMode.FirstPerson); }
        }

        /// <summary>[기능]: 발밑 여유부터 눈높이까지 캡슐을 카메라 쪽으로 쏴 낮은 경계벽까지 검사하고 동물(자신·다른 동물·운반자)을 제외한 가장 가까운 벽·상자 거리를 구한다. 없으면 -1. [작성자]: 윤승종</summary>
        private float FindWallDistance(Vector3 pivot, Vector3 backward, float distance)
        {
            float radius = CameraRig.CollisionRadius(m_animal);
            Vector3 lower = m_target.position + Vector3.up * (radius + CameraRig.NearClip);
            int count = Physics.CapsuleCastNonAlloc(lower, pivot, radius, backward, m_wallHits, distance, ~0, QueryTriggerInteraction.Ignore);
            float nearest = -1;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_wallHits[i];
                if (hit.collider == null) { continue; }
                Rigidbody body = hit.collider.attachedRigidbody;
                if (body != null && (body == m_targetBody || body.TryGetComponent(out AnimalMotor _))) { continue; }
                if (nearest < 0 || hit.distance < nearest) { nearest = hit.distance; }
            }
            return nearest;
        }

        /// <summary>[기능]: 1인칭이거나 3인칭 카메라가 몸 안에 들어오면 자기 몸 렌더러를 숨기고, 아니면 원래 상태로 둔다. [작성자]: 윤승종</summary>
        private void ApplyVisibility()
        {
            bool isHidden = Mode == CameraMode.FirstPerson || m_isBodyHidden;
            if (m_renderers == null)
            {
                return;
            }

            for (int i = 0; i < m_renderers.Length; i++)
            {
                if (m_renderers[i] != null)
                {
                    m_renderers[i].enabled = isHidden ? false : m_originalEnabled[i];
                }
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void RestoreRenderers()
        {
            if (m_renderers == null)
            {
                return;
            }

            for (int i = 0; i < m_renderers.Length; i++)
            {
                if (m_renderers[i] != null)
                {
                    m_renderers[i].enabled = m_originalEnabled[i];
                }
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void LateUpdate()
        {
            if (m_target == null)
            {
                return;
            }

            float yaw = m_input != null ? m_input.CameraYaw : 0;
            float pitch = m_input != null ? m_input.CameraPitch : 0;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = m_target.position + Vector3.up * CameraRig.EyeHeight(m_animal);
            if (Mode == CameraMode.FirstPerson)
            {
                transform.SetPositionAndRotation(pivot, rotation);
            }
            else
            {
                Vector3 backward = rotation * Vector3.back;
                float desired = CameraRig.ThirdPersonDistance(m_animal);
                float distance = CameraRig.ClampDistance(desired, FindWallDistance(pivot, backward, desired), CollisionMargin);
                transform.SetPositionAndRotation(pivot + backward * distance, rotation);
                bool shouldHide = CameraRig.ShouldHideBody(distance, CameraRig.CapsuleRadius(m_animal));
                if (shouldHide != m_isBodyHidden) { m_isBodyHidden = shouldHide; ApplyVisibility(); }
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnDestroy() => RestoreRenderers();
    }
}
