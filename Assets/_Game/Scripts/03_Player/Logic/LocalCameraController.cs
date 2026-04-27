using UnityEngine;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 로컬 플레이어의 카메라 위치 및 회전을 독점적으로 제어하는 클래스입니다.
    /// [설명]: PlayerInputHandler의 시점 데이터를 기반으로 MainCamera를 캐릭터의 카메라 루트에 동기화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LocalCameraController : MonoBehaviour
    {
        #region 내부 필드
        private PlayerInputHandler m_inputHandler;
        private Transform m_cameraRoot;
        private Camera m_mainCamera;
        private bool m_isInitialized = false;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 제어할 카메라 루트와 입력 핸들러를 설정합니다.
        /// </summary>
        public void Initialize(PlayerInputHandler inputHandler, Transform cameraRoot)
        {
            m_inputHandler = inputHandler;
            m_cameraRoot = cameraRoot;
            m_mainCamera = Camera.main;
            m_isInitialized = true;
            
            Debug.Log($"[LocalCameraController] 초기화 완료. 대상 루트: {m_cameraRoot.name}");
        }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [설명]: 캐릭터의 애니메이션 및 물리 이동이 완료된 후 카메라를 업데이트하기 위해 LateUpdate를 사용합니다.
        /// </summary>
        private void LateUpdate()
        {
            if (!m_isInitialized || m_inputHandler == null || m_cameraRoot == null || m_mainCamera == null)
                return;

            // 위치 동기화
            m_mainCamera.transform.position = m_cameraRoot.position;
            
            // 회전 동기화 (InputHandler에서 계산된 Pitch, Yaw 적용)
            m_mainCamera.transform.rotation = Quaternion.Euler(m_inputHandler.ViewPitch, m_inputHandler.ViewYaw, 0);
        }
        #endregion
    }
}
