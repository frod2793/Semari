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

    public enum VaultKeyType : byte
    {
        CardKey = 1,
        Disk = 2,
        SmallKey = 3
    }

    public enum VaultKeyColor : byte
    {
        Blue = 1,
        Red = 2,
        Yellow = 3,
        Green = 4,
        Purple = 5
    }

    public enum RoundClueKind : byte
    {
        ArrestTime = 1,
        CorrectKey = 2,
        TrapKey = 3,
        CorrectItemKind = 4,
        CorrectItemColor = 5,
        TrapItemColorAndKind = 6
    }

    /// <summary>
    /// [기능]: 네트워크로 전달할 라운드 단서 종류와 정수 값들을 담습니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct RoundClueDTO : INetworkStruct
    {
        public RoundClueKind Kind;
        public int IntegerValue;
        public int SecondValue;
    }
}
