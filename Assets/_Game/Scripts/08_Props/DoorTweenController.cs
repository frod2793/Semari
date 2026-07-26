using DG.Tweening;
using UnityEngine;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 단일 문 또는 양문의 슬라이딩 위치를 DOTween으로 제어합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class DoorTweenController : MonoBehaviour
    {
        private enum DoorType
        {
            Single,
            Double
        }

        private enum SingleDoorDirection
        {
            Left = -1,
            Right = 1
        }

        [Header("문 구성")]
        [SerializeField] private DoorType m_doorType = DoorType.Single;
        [SerializeField] private SingleDoorDirection m_singleDoorDirection = SingleDoorDirection.Left;
        [SerializeField] private Transform m_leftDoor;
        [SerializeField] private Transform m_rightDoor;

        [Header("트위닝")]
        [SerializeField, Min(0.01f)] private float m_openDistance = 3f;
        [SerializeField, Min(0f)] private float m_duration = 0.6f;
        [SerializeField] private Ease m_ease = Ease.OutCubic;
        [SerializeField] private bool m_startOpen;

        private Vector3 m_leftClosedPosition;
        private Vector3 m_leftOpenPosition;
        private Vector3 m_rightClosedPosition;
        private Vector3 m_rightOpenPosition;
        private Vector3 m_closedWorldCenter;
        private Tween m_leftTween;
        private Tween m_rightTween;
        private bool m_isOpen;
        private bool m_isInitialized;

        /// <summary>현재 요청된 문 열림 상태를 반환합니다.</summary>
        public bool IsOpen => m_isOpen;

        /// <summary>
        /// [기능]: 문 패널 이동에 영향받지 않는 초기 닫힘 월드 중심을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryGetClosedWorldCenter(out Vector3 center)
        {
            if (!m_isInitialized && !TryInitialize())
            {
                center = default;
                return false;
            }

            center = m_closedWorldCenter;
            return true;
        }

        /// <summary>
        /// [기능]: 직렬화 참조를 검증하고 닫힘·열림 위치를 한 번 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            if (!TryInitialize())
            {
                enabled = false;
                return;
            }

            SetOpen(m_startOpen, true);
        }

        /// <summary>
        /// [기능]: 외부 조건 시스템에서 문을 엽니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Open()
        {
            SetOpen(true);
        }

        /// <summary>
        /// [기능]: 외부 조건 시스템에서 문을 닫습니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Close()
        {
            SetOpen(false);
        }

        /// <summary>
        /// [기능]: 지정한 상태로 문을 트위닝합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetOpen(bool isOpen)
        {
            SetOpen(isOpen, false);
        }

        /// <summary>
        /// [기능]: 지정한 상태를 트위닝하거나 즉시 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetOpen(bool isOpen, bool immediate)
        {
            if (!m_isInitialized && !TryInitialize())
            {
                enabled = false;
                return;
            }

            if (!immediate && m_isOpen == isOpen)
            {
                return;
            }

            KillTweens();
            m_isOpen = isOpen;

            if (immediate || m_duration <= 0f)
            {
                ApplyImmediateState(isOpen);
                return;
            }

            Vector3 leftTarget = isOpen ? m_leftOpenPosition : m_leftClosedPosition;
            Vector3 rightTarget = isOpen ? m_rightOpenPosition : m_rightClosedPosition;

            m_leftTween = m_leftDoor
                .DOLocalMove(leftTarget, m_duration)
                .SetEase(m_ease)
                .SetLink(gameObject);

            if (m_doorType == DoorType.Double)
            {
                m_rightTween = m_rightDoor
                    .DOLocalMove(rightTarget, m_duration)
                    .SetEase(m_ease)
                    .SetLink(gameObject);
            }
        }

        /// <summary>
        /// [기능]: 문 참조와 이동 방향을 검증하고 목표 위치를 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool TryInitialize()
        {
            if (m_isInitialized)
            {
                return true;
            }

            if (m_leftDoor == null)
            {
                Debug.LogError("[DoorTweenController] 왼쪽 또는 단일 문 Transform이 필요합니다.", this);
                return false;
            }

            if (m_doorType == DoorType.Double && m_rightDoor == null)
            {
                Debug.LogError("[DoorTweenController] 양문 모드에는 오른쪽 문 Transform이 필요합니다.", this);
                return false;
            }

            m_leftClosedPosition = m_leftDoor.localPosition;

            if (m_doorType == DoorType.Single)
            {
                Vector3 worldDirection = m_leftDoor.right * (int)m_singleDoorDirection;
                Vector3 parentDirection = m_leftDoor.parent != null
                    ? m_leftDoor.parent.InverseTransformVector(worldDirection).normalized
                    : worldDirection.normalized;

                m_leftOpenPosition = m_leftClosedPosition + parentDirection * m_openDistance;
                m_rightClosedPosition = Vector3.zero;
                m_rightOpenPosition = Vector3.zero;
            }
            else
            {
                if (m_leftDoor.parent != m_rightDoor.parent)
                {
                    Debug.LogError("[DoorTweenController] 양문 패널은 같은 부모 아래에 있어야 합니다.", this);
                    return false;
                }

                m_rightClosedPosition = m_rightDoor.localPosition;
                Vector3 center = (m_leftClosedPosition + m_rightClosedPosition) * 0.5f;
                Vector3 leftDirection = (m_leftClosedPosition - center).normalized;
                Vector3 rightDirection = (m_rightClosedPosition - center).normalized;

                if (leftDirection.sqrMagnitude <= Mathf.Epsilon || rightDirection.sqrMagnitude <= Mathf.Epsilon)
                {
                    Debug.LogError("[DoorTweenController] 양문 패널의 초기 위치가 서로 달라야 합니다.", this);
                    return false;
                }

                m_leftOpenPosition = m_leftClosedPosition + leftDirection * m_openDistance;
                m_rightOpenPosition = m_rightClosedPosition + rightDirection * m_openDistance;
            }

            m_closedWorldCenter = m_doorType == DoorType.Single
                ? m_leftDoor.position
                : (m_leftDoor.position + m_rightDoor.position) * 0.5f;

            m_isInitialized = true;
            return true;
        }

        /// <summary>
        /// [기능]: 지정한 문 열림 상태의 목표 위치를 즉시 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ApplyImmediateState(bool isOpen)
        {
            m_leftDoor.localPosition = isOpen ? m_leftOpenPosition : m_leftClosedPosition;
            if (m_doorType == DoorType.Double)
            {
                m_rightDoor.localPosition = isOpen ? m_rightOpenPosition : m_rightClosedPosition;
            }
        }

        /// <summary>
        /// [기능]: 이 컴포넌트가 생성한 Tween만 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void KillTweens()
        {
            m_leftTween?.Kill();
            m_rightTween?.Kill();
            m_leftTween = null;
            m_rightTween = null;
        }

        /// <summary>
        /// [기능]: 컴포넌트 비활성화 시 실행 중인 문 트윈을 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            KillTweens();
            if (m_isInitialized)
            {
                ApplyImmediateState(m_isOpen);
            }
        }

        /// <summary>
        /// [기능]: 오브젝트 파괴 시 실행 중인 문 트윈을 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            KillTweens();
        }
    }
}
