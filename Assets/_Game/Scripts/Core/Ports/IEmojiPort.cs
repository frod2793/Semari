using System;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    /// <summary>[기능]: 제한 없는 이모지 요청과 승인 이벤트 경계다. [작성자]: 윤승종</summary>
    public interface IEmojiPort
    {
        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        void RequestEmoji(EmojiKind kind);
        event Action<EmojiEvent> Received;
    }
}
