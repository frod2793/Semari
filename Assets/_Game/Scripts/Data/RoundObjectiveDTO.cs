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
        TrapKey
    }

    /// <summary>
    /// [기능]: 네트워크 라운드 단서 종류와 정수 값을 전달합니다.
    /// [작성자]: 윤승종
    /// [비고]: ArrestTime은 하루 중 분, CorrectKey는 LabKeyIdentity,
    /// TrapKey는 VaultKeyColor 값을 IntegerValue에 저장합니다.
    /// </summary>
    public struct RoundClueDTO : INetworkStruct
    {
        public RoundClueKind Kind;
        public int IntegerValue;
    }
}
