using UnityEngine;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 카메라 회전 및 시야 제한 로직을 담당하는 POCO 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerCameraLogic
    {
        #region 외부 로직 계산
        /// <summary>
        /// [기능]: 카메라의 상하(Pitch) 및 좌우(Yaw) 회전 값을 계산하고 클램핑합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        public void UpdateRotation(ref float pitch, ref float yaw, Vector2 inputDelta, float sensitivity, float topClamp, float bottomClamp)
        {
            // Pitch (수직, X축 회전) - 위로 올리면 감소하는 구조
            pitch -= inputDelta.y * sensitivity;
            pitch = Mathf.Clamp(pitch, bottomClamp, topClamp);

            // Yaw (수평, Y축 회전)
            yaw += inputDelta.x * sensitivity;
        }

        /// <summary>
        /// [기능]: 현재 바디 회전 대비 카메라의 상대적 Yaw 회전(머리 회전용)을 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        public float CalculateRelativeYaw(float bodyYaw, float targetYaw, float limitDegrees = 90f)
        {
            float delta = Mathf.DeltaAngle(bodyYaw, targetYaw);
            return Mathf.Clamp(delta, -limitDegrees, limitDegrees);
        }
        #endregion
    }
}
