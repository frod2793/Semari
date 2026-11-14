using System;
namespace Semari.Core.Domain
{
    /// <summary>[기능]: 물리 효과가 없는 동물 표현 액션. [작성자]: 윤승종</summary>
    public enum AnimalActionKind : byte { None, Kick, Punch, Crawl }
    /// <summary>[기능]: 입력/스냅숏의 미사용 비트와 겹침 규칙을 정의한다. [작성자]: 윤승종</summary>
    public static class AnimalActionRules
    {
        public const byte KickBit = 32, PunchBit = 64, CrawlBit = 128, SnapshotMask = 248;
        /// <summary>[기능]: 이동/상호작용을 우선하는 액션 가능 여부다. [작성자]: 윤승종</summary>
        public static bool CanStart(bool playing, bool grounded, bool riding, bool jumping, bool interacting) => playing && grounded && !riding && !jumping && !interacting;
        /// <summary>[기능]: 잠금 요청 클릭과 UI 클릭은 펀치에서 제외한다. [작성자]: 윤승종</summary>
        public static bool CanPunch(bool wasLocked, bool isLocked, bool pressed, bool overUi) => wasLocked && isLocked && pressed && !overUi;
        public static AnimalActionKind Kind(byte flags) => (AnimalActionKind)((flags >> 3) & 3);
        public static int Sequence(byte flags) => (flags >> 5) & 7;
    }
    /// <summary>[기능]: actor별 에지/원샷 수명/복제 순번을 소유하는 순수 상태다. [작성자]: 윤승종</summary>
    public struct AnimalActionState
    {
        private byte m_previousHeld;
        private byte m_sequence;
        private double m_until;
        public AnimalActionKind Kind { get; private set; }
        public byte Flags => (byte)(((byte)Kind << 3) | (m_sequence << 5));
        public void Cancel() { Kind = AnimalActionKind.None; }
        public void Tick(byte held, bool allowed, double now, double kickSeconds, double punchSeconds)
        {
            byte edges = (byte)(held & ~m_previousHeld);
            m_previousHeld = held;
            if (!allowed || double.IsNaN(now) || double.IsInfinity(now)) { Cancel(); return; }
            if ((Kind == AnimalActionKind.Kick || Kind == AnimalActionKind.Punch) && now < m_until) { return; }
            if ((edges & AnimalActionRules.KickBit) != 0) { Kind = AnimalActionKind.Kick; }
            else if ((edges & AnimalActionRules.PunchBit) != 0) { Kind = AnimalActionKind.Punch; }
            else { Kind = (held & AnimalActionRules.CrawlBit) != 0 ? AnimalActionKind.Crawl : AnimalActionKind.None; return; }
            m_sequence = (byte)((m_sequence + 1) & 7);
            double duration = Kind == AnimalActionKind.Kick ? kickSeconds : punchSeconds;
            m_until = now + (double.IsNaN(duration) || double.IsInfinity(duration) ? 0.1 : Math.Max(0.1, duration));
        }
    }
}
