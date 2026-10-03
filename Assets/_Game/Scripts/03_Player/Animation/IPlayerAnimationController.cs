namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 애니메이션 제어를 위한 추상 인터페이스입니다.
    /// [작성자]: Gemini CLI
    /// </summary>
    public interface IPlayerAnimationController
    {
        /// <summary>
        /// [기능]: 이동 상태에 따른 애니메이션 파라미터를 업데이트합니다.
        /// </summary>
        void UpdateMoveState(float speed, float moveSpeed, bool isGrounded, bool isCrouching, bool isJumping, UnityEngine.Vector3 velocity);

        /// <summary>
        /// [기능]: 아이템 획득 애니메이션을 재생합니다.
        /// </summary>
        void PlayPickUp();

        /// <summary>
        /// [기능]: 일반 발차기 애니메이션을 재생합니다.
        /// </summary>
        void PlayKick();

        /// <summary>
        /// [기능]: 강한 발차기 애니메이션을 재생합니다.
        /// </summary>
        void PlayStrongKick();

        /// <summary>[기능]: 실제 카드 발사 성공의 상체 후속 동작을 재생합니다. [작성자]: 윤승종</summary>
        void PlayThrowCard();
    }
}
