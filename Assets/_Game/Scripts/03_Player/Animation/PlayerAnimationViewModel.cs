using UnityEngine;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 애니메이션의 상태를 관리하는 ViewModel 클래스입니다.
    /// [작성자]: Gemini CLI
    /// </summary>
    public class PlayerAnimationViewModel
    {
        #region 상태 필드
        public float Speed { get; private set; }
        public float SpeedRatio { get; private set; }
        public float AnimSpeed { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsJumping { get; private set; }
        public bool IsFreeFall { get; private set; }
        public Vector3 Velocity { get; private set; }
        #endregion

        #region 이벤트
        public System.Action OnPickUpTriggered;
        public System.Action OnKickTriggered;
        public System.Action OnStrongKickTriggered;
        public System.Action OnThrowCardTriggered;
        #endregion

        /// <summary>
        /// [기능]: 이동 관련 상태를 업데이트합니다.
        /// </summary>
        public void SetMoveState(float speed, float moveSpeed, bool isGrounded, bool isCrouching, bool isJumping, Vector3 velocity)
        {
            Speed = speed;
            IsGrounded = isGrounded;
            IsCrouching = isCrouching;
            IsJumping = isJumping;
            IsFreeFall = !isGrounded && velocity.y <= 0;
            Velocity = velocity;

            // 속도 비율 계산
            SpeedRatio = (moveSpeed > 0.01f) ? (speed / moveSpeed) : 0f;

            // 애니메이션 재생 배속 및 방향 계산
            Vector3 flatVel = velocity;
            flatVel.y = 0;
            
            if (speed > 0.1f)
            {
                // 방향 계산 로직 (정면 기준 내적 등은 View에서 처리할 수도 있으나, 여기서는 순수 데이터만 관리)
                // 단순화를 위해 우선 1.0f로 설정하고 View에서 보정할 수 있게 함
                AnimSpeed = (SpeedRatio > 0.1f ? SpeedRatio : 1.0f);
            }
            else
            {
                AnimSpeed = 1.0f;
            }
        }

        public void SetAnimSpeed(float animSpeed)
        {
            AnimSpeed = animSpeed;
        }

        public void TriggerPickUp() => OnPickUpTriggered?.Invoke();
        public void TriggerKick() => OnKickTriggered?.Invoke();
        /// <summary>[기능]: 카드 발사 표현 이벤트를 알립니다. [작성자]: 윤승종</summary>
        public void TriggerThrowCard() => OnThrowCardTriggered?.Invoke();

        public void TriggerStrongKick() => OnStrongKickTriggered?.Invoke();
    }
}
