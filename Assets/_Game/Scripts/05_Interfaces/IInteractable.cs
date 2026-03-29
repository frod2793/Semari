using Fusion;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [설명]: 상호작용 가능한 모든 객체들의 공통 규격을 정의하는 인터페이스입니다.
    /// 전략 패턴(Strategy Pattern)을 적용하여 다양한 상호작용 로직을 추상화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// [설명]: 상호작용을 실행합니다.
        /// </summary>
        /// <param name="runner">현재 네트워크 러너</param>
        /// <param name="player">상호작용을 시도한 플레이어</param>
        void Interact(NetworkRunner runner, PlayerRef player);

        /// <summary>
        /// [설명]: UI에 표시할 상호작용 안내 텍스트를 반환합니다.
        /// </summary>
        /// <returns>안내 문구 (예: "[E] 아이템 획득")</returns>
        string GetInteractText();

        /// <summary>
        /// [설명]: 현재 상호작용이 가능한 상태인지 확인합니다.
        /// </summary>
        bool CanInteract();
    }
}
