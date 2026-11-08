namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: WebRTC DataChannel negotiated 채널 ID(설계 §4 고정).
    ///         0 = ctrl(ordered, reliable), 1 = state(unordered, maxRetransmits=0).
    /// [작성자]: 윤승종
    /// </summary>
    public enum WireChannel : byte
    {
        Ctrl = 0,
        Control = 0,
        State = 1
    }
}
