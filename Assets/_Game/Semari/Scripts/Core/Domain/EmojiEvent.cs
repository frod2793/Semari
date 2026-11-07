namespace Semari.Core.Domain
{
    public enum EmojiKind : byte
    {
        ThumbsUp = 0,
        Cross = 1,
        UpArrow = 2,
        Question = 3
    }

    /// <summary>[기능]: 호스트가 승인한 플레이어 이모지다. [작성자]: 윤승종</summary>
    public readonly struct EmojiEvent
    {
        public int PlayerId { get; }
        public EmojiKind Kind { get; }
        public uint Sequence { get; }

        public EmojiEvent(int playerId, EmojiKind kind, uint sequence)
        {
            PlayerId = playerId;
            Kind = kind;
            Sequence = sequence;
        }
    }
}
