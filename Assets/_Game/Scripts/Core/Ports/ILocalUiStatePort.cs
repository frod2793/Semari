namespace Semari.Core.Ports
{
    public enum CameraMode
    {
        ThirdPerson = 0,
        FirstPerson = 1
    }

    /// <summary>[기능]: 개인 닉네임과 시점 및 스테이지 기록을 보관한다. [작성자]: 윤승종</summary>
    public interface ILocalUiStatePort
    {
        string Nickname { get; set; }

        CameraMode CameraMode { get; set; }

        bool HasCleared(ushort stageId);
        void MarkCleared(ushort stageId);
    }
}
