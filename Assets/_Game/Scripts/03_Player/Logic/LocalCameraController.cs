using UnityEngine;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 로컬 플레이어의 카메라 위치 및 회전을 독점적으로 제어하는 클래스입니다.
    /// [설명]: PlayerInputHandler의 시점 데이터를 기반으로 MainCamera를 캐릭터의 카메라 루트에 동기화하며,
    ///         실제 인간의 목 관절 구조(Neck Kinematics)를 모사하여 시선 각도에 따른 카메라 궤적을 보정합니다.
    ///         불필요한 인스펙터 노출을 제거하고 내부 상수를 활용하여 성능과 무결성을 유지합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LocalCameraController : MonoBehaviour
    {
        #region 내부 상수
        private const float k_NeckLength = 0.15f;           // 목 피벗에서 눈(카메라)까지의 길이 (m)
        private const float k_DownwardForwardBias = 1.8f;   // 하방 주시 시 전방 밀림 가중치 (앞 배/발 가시성 확보)
        private const float k_DownwardVerticalBias = 1.2f;  // 하방 주시 시 수직 가라앉음 가중치
        #endregion

        #region 내부 필드 (Private Fields)
        private PlayerInputHandler m_inputHandler;
        private Transform m_cameraRoot;
        private Camera m_mainCamera;
        private bool m_isInitialized = false;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: 제어할 카메라 루트와 입력 핸들러를 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 로그 한글화 적용
        /// </summary>
        public void Initialize(PlayerInputHandler inputHandler, Transform cameraRoot)
        {
            m_inputHandler = inputHandler;
            m_cameraRoot = cameraRoot;
            m_mainCamera = Camera.main;
            m_isInitialized = true;

            Debug.Log($"[LocalCameraController] 목 관절 카메라 제어 초기화 완료. 대상 루트: {m_cameraRoot.name}");
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 캐릭터의 애니메이션 및 물리 이동이 완료된 후 카메라 위치 및 회전을 업데이트합니다.
        ///         Pitch 및 Yaw 각도와 연계된 목 관절 물리(Neck Kinematics) 공식에 따라 횡/종/수직 변위를 동적으로 보정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 머리 Yaw 편차에 따른 횡방향 원호 궤적 보정량(deltaX, deltaZ_Yaw) 공식 추가 반영 및 Pitch 보정과 결합
        /// </summary>
        private void LateUpdate()
        {
            if (!m_isInitialized || m_inputHandler == null || m_cameraRoot == null || m_mainCamera == null)
            {
                return;
            }

            float pitch = m_inputHandler.ViewPitch;
            float yaw = m_inputHandler.ViewYaw;

            // Pitch 각도 라디안 변환
            float pitchRad = pitch * Mathf.Deg2Rad;
            float cosPitch = Mathf.Cos(pitchRad);
            float sinPitch = Mathf.Sin(pitchRad);

            float deltaZ = 0f;
            float deltaY = 0f;

            // pitch > 0: 아래를 내려다볼 때 (유니티 오일러 X 회전 양수 방향)
            if (pitch > 0f)
            {
                deltaZ = sinPitch * k_NeckLength * k_DownwardForwardBias;
                deltaY = -(1f - cosPitch) * k_NeckLength * k_DownwardVerticalBias;
            }
            else
            {
                // pitch <= 0: 위를 올려다볼 때 (벽 관통 방지를 위해 보정치 0.5배 감쇄 및 Z 전방 한정 보정)
                deltaZ = sinPitch * k_NeckLength * 0.5f;
                deltaY = -(1f - cosPitch) * k_NeckLength * 0.5f;
            }

            // [New]: 몸통(Root) Yaw와 시선 Yaw 간의 실시간 각도 편차에 기반한 좌우(Yaw) 원호 회전 오프셋 연산
            float yawDelta = Mathf.DeltaAngle(transform.eulerAngles.y, yaw);
            float yawDeltaRad = yawDelta * Mathf.Deg2Rad;

            // 목뼈 피벗(회전축) 중심 기준 눈(카메라)의 횡(X) 및 종(Z) 방향 변위량 계산
            float deltaX = Mathf.Sin(yawDeltaRad) * k_NeckLength;
            float deltaZ_Yaw = (Mathf.Cos(yawDeltaRad) - 1f) * k_NeckLength;

            // 카메라 루트 로컬 기준의 통합 오프셋 벡터 생성 후 월드 방향으로 변환
            Vector3 localOffset = new Vector3(deltaX, deltaY, deltaZ + deltaZ_Yaw);
            Vector3 worldOffset = m_cameraRoot.TransformDirection(localOffset);

            // 최종 카메라 위치 및 회전 설정
            m_mainCamera.transform.position = m_cameraRoot.position + worldOffset;
            m_mainCamera.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
        #endregion
    }
}
