namespace Semari.Core.Ports
{
    /// <summary>[기능]: 호스트에게 UI 로비 명령을 요청한다. [작성자]: 윤승종</summary>
    public interface ILobbyUiPort
    {
        void RequestNickname(string nickname);
        void RequestSwap(int targetPlayerId, int expectedRevision);
        void ReplySwap(uint requestId, bool accept);
        void RequestStageVote(ushort stageId);
    }
}
