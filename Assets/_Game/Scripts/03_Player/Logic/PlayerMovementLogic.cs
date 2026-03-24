using UnityEngine;

namespace GW_Devpirot.Player
{
    /// <summary>
/// [기능]: 플레이어의 이동, 점프, 중력 등 순수 물리 계산 로직을 담당하는 POCO 클래스입니다.
/// MonoBehaviour에서 분리되어 유닛 테스트가 가능하며, 가비지 컬렉션을 최소화하도록 설계되었습니다.
/// [작성자]: 윤승종
/// </summary>
public class PlayerMovementLogic
    {
        #region 상수
        private const float k_GroundedYVelocity = -2.0f;
        #endregion

        #region 이동 및 중력 계산
        /// <summary>
        /// [기능]: 입력 방향과 속도를 기반으로 수평 이동 벨로시티를 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        public Vector3 CalculateHorizontalVelocity(Vector2 moveInput, Quaternion lookRotation, float speed)
        {
            if (moveInput.sqrMagnitude < 0.01f)
                return Vector3.zero;

            Vector3 moveDirection = lookRotation * Vector3.forward * moveInput.y + lookRotation * Vector3.right * moveInput.x;
            moveDirection.y = 0;
            return moveDirection.normalized * speed;
        }

        /// <summary>
        /// [기능]: 상태(질주, 웅크리기 등)를 고려하여 최종 이동 속도를 계산합니다.
        /// </summary>
        public float CalculateMoveSpeed(float baseSpeed, bool isSprinting, bool isCrouching, float sprintMultiplier = 1.6f, float crouchMultiplier = 0.5f)
        {
            float speed = baseSpeed;
            if (isCrouching) speed *= crouchMultiplier;
            else if (isSprinting) speed *= sprintMultiplier;
            return speed;
        }

        /// <summary>
        /// [기능]: 점프 높이와 중력을 기반으로 초기 점프 속도를 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        public float CalculateJumpVelocity(float jumpHeight, float gravity)
        {
            // v = sqrt(h * -2 * g)
            return Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        /// <summary>
        /// [기능]: 현재 속도에 중력을 적용하여 다음 프레임의 수직 속도를 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        public float ApplyGravity(float currentVerticalVelocity, float gravity, bool isGrounded, float deltaTime)
        {
            if (isGrounded && currentVerticalVelocity < 0)
            {
                return k_GroundedYVelocity;
            }

            return currentVerticalVelocity + (gravity * deltaTime);
        }

        /// <summary>
        /// [기능]: 몸통이 머리의 회전 각도를 따라가도록 보정하는 Yaw 값을 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        public float CalculateBodyRotation(float currentBodyYaw, float headYaw, float maxDegrees = 90f)
        {
            float deltaAngle = Mathf.DeltaAngle(currentBodyYaw, headYaw);

            if (Mathf.Abs(deltaAngle) > maxDegrees)
            {
                return headYaw - (maxDegrees * Mathf.Sign(deltaAngle));
            }

            return currentBodyYaw;
        }
        #endregion

        #region 물리 상호작용
        /// <summary>
        /// [기능]: 중력 계수를 고려한 최종 밀어내기 힘을 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        public float CalculatePushPower(float basePower, float gravityScale)
        {
            float clampedGravity = Mathf.Max(0.1f, gravityScale);
            return basePower * (1.0f / clampedGravity);
        }

        /// <summary>
        /// [기능]: 웅크리기 상태에 따른 캐릭터 컨트롤러의 높이와 중심점을 계산합니다.
        /// </summary>
        public (float height, Vector3 center) CalculateCrouchDimensions(bool isCrouching, float standHeight = 1.8f, float crouchHeight = 0.9f)
        {
            float height = isCrouching ? crouchHeight : standHeight;
            Vector3 center = new Vector3(0, height * 0.5f, 0);
            return (height, center);
        }
        #endregion
    }
}
