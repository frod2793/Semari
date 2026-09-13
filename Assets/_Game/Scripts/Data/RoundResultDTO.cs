using System.Collections.Generic;
using Fusion;

namespace GW_Devpirot.Data
{
    public struct PlayerRoundResultDTO : INetworkStruct
    {
        public int PlayerId;
        public int CharacterId;
        public int StageCurrency;
        public NetworkBool IsEscaped;
    }

    public struct RoundResultDTO
    {
        public RoundObjectivePhase ObjectivePhase;
        public int TotalParticipants;
        public IReadOnlyList<PlayerRoundResultDTO> PlayerResults;
    }
}
