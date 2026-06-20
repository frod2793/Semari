using UnityEngine;
using UnityEngine.Serialization;
using TMPro;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 닉네임을 카메라 방향으로 표시하고 거리에 따라 크기를 자동 조절하는 컴포넌트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerNameDisplay : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [Header("UI 참조")]
        [FormerlySerializedAs("_nameText")]
        [SerializeField] private TMP_Text m_nameText;
        #endregion

        #region 에디터 설정 (Settings)
        [FormerlySerializedAs("_offset")]
        [SerializeField] private Vector3 m_offset = new Vector3(0, 2.5f, 0);

        [Header("빌보드 설정")]
        [FormerlySerializedAs("_useBillboard")]
        [SerializeField] private bool m_useBillboard = true;

        [Header("자동 크기 조절 설정")]
        [FormerlySerializedAs("_useAutoScale")]
        [SerializeField] private bool m_useAutoScale = true;

        [FormerlySerializedAs("_baseScale")]
        [SerializeField] private float m_baseScale = 0.005f;

        [FormerlySerializedAs("_minScale")]
        [SerializeField] private float m_minScale = 0.002f;

        [FormerlySerializedAs("_maxScale")]
        [SerializeField] private float m_maxScale = 0.015f;

        [FormerlySerializedAs("_scaleFactor")]
        [SerializeField] private float m_scaleFactor = 0.1f;
        #endregion

        #region 내부 필드 (Private Fields)
        private Camera m_mainCamera;
        private Transform m_transform;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 트랜스폼 및 텍스트 컴포넌트 참조를 안전하게 획득합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Allman Style 정렬 및 중괄호 명시
        /// </summary>
        private void Awake()
        {
            m_transform = transform;
            if (m_nameText == null)
            {
                m_nameText = GetComponentInChildren<TMP_Text>();
            }
        }

        /// <summary>
        /// [기능]: 씬 내 메인 카메라 인스턴스를 확보합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            m_mainCamera = Camera.main;
        }

        /// <summary>
        /// [기능]: 매 프레임 빌보드 회전과 스케일을 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 카메라 널 검증 블록 중괄호 적용
        /// </summary>
        private void LateUpdate()
        {
            if (m_mainCamera == null)
            {
                return;
            }

            UpdateBillboard();
            UpdateScale();
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 외부에서 UI 텍스트에 나타낼 플레이어의 닉네임을 지정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="nickName">설정할 플레이어 닉네임</param>
        public void SetPlayerName(string nickName)
        {
            if (m_nameText != null)
            {
                m_nameText.text = nickName;
            }
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: 카메라 평면을 바라보도록 트랜스폼 회전값을 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void UpdateBillboard()
        {
            if (!m_useBillboard)
            {
                return;
            }

            m_transform.rotation = Quaternion.LookRotation(m_transform.position - m_mainCamera.transform.position);
        }

        /// <summary>
        /// [기능]: 카메라와의 거리에 비례하여 텍스트의 크기를 실시간 연산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void UpdateScale()
        {
            if (!m_useAutoScale)
            {
                return;
            }

            float distance = Vector3.Distance(m_transform.position, m_mainCamera.transform.position);
            float targetScale = distance * m_scaleFactor * m_baseScale;
            targetScale = Mathf.Clamp(targetScale, m_minScale, m_maxScale);

            m_transform.localScale = new Vector3(targetScale, targetScale, targetScale);
        }
        #endregion
    }
}
