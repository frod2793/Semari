using UnityEngine;

namespace GW_Devpirot.Background
{
    /// <summary>
    /// [기능]: 배경 머티리얼의 오프셋을 조절하여 무한 스크롤 효과를 만드는 뷰 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class BackgroundScroller : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField, Tooltip("스크롤 속도")]
        private float m_scrollSpeed = 0.5f;
        
        [SerializeField, Tooltip("배경 렌더러")]
        private Renderer m_backgroundRenderer;
        #endregion

        #region 내부 필드 (Private Fields)
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private float m_offset;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 프레임별로 배경의 오프셋을 이동시킵니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 금지 규칙 적용 및 널 체크 보완
        /// </summary>
        private void Update()
        {
            if (m_backgroundRenderer == null)
            {
                return;
            }

            m_offset += Time.deltaTime * m_scrollSpeed;
            m_backgroundRenderer.material.SetTextureOffset(MainTex, new Vector2(0, m_offset));
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 배경의 스크롤 속도를 재설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="speed">새 스크롤 속도</param>
        public void SetSpeed(float speed)
        {
            m_scrollSpeed = speed;
        }
        #endregion
    }
}
