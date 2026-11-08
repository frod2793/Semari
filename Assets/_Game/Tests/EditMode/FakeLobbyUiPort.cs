using Semari.Core.Ports;
namespace Semari.Tests.EditMode
{
    public sealed class FakeLobbyUiPort : ILobbyUiPort
    {
        public void RequestNickname(string nickname) { }
        public void RequestSwap(int targetPlayerId, int expectedRevision) { }
        public void ReplySwap(uint requestId, bool accept) { }
        public void RequestStageVote(ushort stageId) { }
    }
}
