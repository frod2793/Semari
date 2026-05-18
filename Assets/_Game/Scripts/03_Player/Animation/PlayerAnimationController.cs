using UnityEngine;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 애니메이션 비즈니스 로직을 담당하는 POCO 클래스입니다.
    /// [작성자]: Gemini CLI
    /// </summary>
    public class PlayerAnimationController : IPlayerAnimationController
    {
        private readonly PlayerAnimationViewModel m_viewModel;
        private readonly IPlayerAnimationController m_view;

        public PlayerAnimationController(PlayerAnimationViewModel viewModel, IPlayerAnimationController view)
        {
            m_viewModel = viewModel;
            m_view = view;
        }

        public void UpdateMoveState(float speed, float moveSpeed, bool isGrounded, bool isCrouching, bool isJumping, Vector3 velocity)
        {
            // 비즈니스 로직: 데이터 가공 및 ViewModel 업데이트
            m_viewModel.SetMoveState(speed, moveSpeed, isGrounded, isCrouching, isJumping, velocity);
            
            // View 업데이트 호출
            m_view.UpdateMoveState(speed, moveSpeed, isGrounded, isCrouching, isJumping, velocity);
        }

        public void PlayPickUp()
        {
            m_viewModel.TriggerPickUp();
            m_view.PlayPickUp();
        }

        public void PlayKick()
        {
            m_viewModel.TriggerKick();
            m_view.PlayKick();
        }

        public void PlayStrongKick()
        {
            m_viewModel.TriggerStrongKick();
            m_view.PlayStrongKick();
        }
    }
}
