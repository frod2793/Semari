using Fusion;

namespace GW_Devpirot.Data
{
    public enum RoundObjectivePhase : byte
    {
        Locked,
        VaultOpened,
        Cleared,
        Arrested
    }

    public enum VaultKeyColor : byte
    {
        Red = 1,
        Blue,
        Green,
        Purple,
        Yellow
    }

    public enum RoundClueKind : byte
    {
        ArrestTime = 1,
        CorrectKey,
        TrapKey,
        CorrectKeyKind,
        CorrectKeyColor
    }

    public readonly struct RoundObjectiveState
    {
        public RoundObjectiveState(RoundObjectivePhase phase, int elapsedMinutes, int arrestDeadlineMinutes)
        {
            Phase = phase;
            ElapsedMinutes = elapsedMinutes;
            ArrestDeadlineMinutes = arrestDeadlineMinutes;
        }

        public RoundObjectivePhase Phase { get; }
        public int ElapsedMinutes { get; }
        public int ArrestDeadlineMinutes { get; }
    }

    /// <summary>
    /// [기능]: 네트워크로 전달할 라운드 단서 종류와 정수 값을 담습니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct RoundClueDTO : INetworkStruct
    {
        public RoundClueKind Kind;
        public int IntegerValue;
    }
}
