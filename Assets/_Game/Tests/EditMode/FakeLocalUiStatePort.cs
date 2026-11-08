using Semari.Core.Ports;
namespace Semari.Tests.EditMode
{
    public sealed class FakeLocalUiStatePort : ILocalUiStatePort
    {
        public string Nickname { get; set; }
        public CameraMode CameraMode { get; set; }
        public ushort ClearedStage { get; private set; }
        public bool HasCleared(ushort stageId) => ClearedStage == stageId && stageId != 0;
        public void MarkCleared(ushort stageId) { ClearedStage = stageId; }
    }
}
