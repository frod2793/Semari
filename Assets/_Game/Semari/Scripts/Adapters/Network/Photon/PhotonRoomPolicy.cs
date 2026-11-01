namespace Semari.Adapters.Network.Photon
{
    /// <summary>[기능]: Photon 멤버십 손실의 P2P 처리 결정을 구분한다. [작성자]: 윤승종</summary>
    public enum PhotonLossAction { EndSession, RemovePeer, Detach }

    /// <summary>[기능]: 서버 확정 CAS/호스트 불변성/TTL0 손실 정책을 오프라인으로 판정한다. [작성자]: 윤승종</summary>
    public sealed class PhotonRoomPolicy
    {
        private readonly int m_localActor;
        private double m_deadline;
        public uint Epoch { get; private set; }
        public int HostActor { get; private set; }
        public int Phase { get; private set; }
        public bool IsHostConfirmed => HostActor > 0;
        public string PendingKey { get; private set; }
        public int ExpectedValue { get; private set; }
        public int DesiredValue { get; private set; }

        /// <summary>[기능]: 현재 로컬 actor의 방 정책을 만든다. [작성자]: 윤승종</summary>
        public PhotonRoomPolicy(int localActor) { m_localActor = localActor; }

        /// <summary>[기능]: hs=0 자리표시에 대한 최초 CAS를 준비한다. [작성자]: 윤승종</summary>
        public bool BeginHostClaim(uint epoch, double now)
        {
            if (epoch == 0 || m_localActor <= 0 || IsHostConfirmed || PendingKey != null) { return false; }
            Epoch = epoch;
            Begin("hs", 0, m_localActor, now);
            return true;
        }

        /// <summary>[기능]: 호스트의 0→1→2→0 전이만 CAS로 예약한다. [작성자]: 윤승종</summary>
        public bool BeginPhase(int from, int to, double now)
        {
            if (HostActor != m_localActor || PendingKey != null || Phase != from ||
                !((from == 0 && to == 1) || (from == 1 && to == 2) || (from == 2 && to == 0))) { return false; }
            Begin("ph", from, to, now);
            return true;
        }

        /// <summary>[기능]: 서버 콜백의 확정값만 반영하며 호스트/epoch 변경과 5초 늦은 확정을 거절한다. [작성자]: 윤승종</summary>
        public bool Observe(uint epoch, int host, int phase, bool hostMember, double now, bool allowDetachedHost = false)
        {
            if (epoch == 0 || host <= 0 || phase < 0 || phase > 2 || (!hostMember && !(allowDetachedHost && HostActor == host && IsHostConfirmed)) || IsExpired(now) ||
                (Epoch != 0 && Epoch != epoch) || (HostActor != 0 && HostActor != host) ||
                (PendingKey == "hs" && host != DesiredValue)) { return false; }
            Epoch = epoch; HostActor = host; Phase = phase;
            if ((PendingKey == "hs" && host == DesiredValue) || (PendingKey == "ph" && phase == DesiredValue)) { PendingKey = null; }
            return true;
        }

        /// <summary>[기능]: Starting 로드 실패 뒤 로비 장벽 완료 시에만 호출하는 별도 ph1→0 복구 CAS다. [작성자]: 윤승종</summary>
        public bool BeginFailedStartRecovery(double now)
        {
            if (HostActor != m_localActor || Phase != 1 || PendingKey != null) { return false; }
            Begin("ph", 1, 0, now); return true;
        }

        /// <summary>[기능]: 미확정 CAS가 5초에 도달했는지 판정한다. [작성자]: 윤승종</summary>
        public bool IsExpired(double now) => PendingKey != null && now >= m_deadline;

        /// <summary>[기능]: 커밋 후 정상 P2P는 Detached로 유지하며 HostPaused/Unstable을 건강한 링크에서 배제하지 않는다. [작성자]: 윤승종</summary>
        public static PhotonLossAction DecideLoss(bool committed, bool healthy, bool host)
        {
            return committed && healthy ? PhotonLossAction.Detach : (host ? PhotonLossAction.EndSession : PhotonLossAction.RemovePeer);
        }

        /// <summary>[기능]: 단일 CAS의 기대 타입/값과 확정 제한 시각을 보관한다. [작성자]: 윤승종</summary>
        private void Begin(string key, int expected, int desired, double now)
        {
            PendingKey = key; ExpectedValue = expected; DesiredValue = desired; m_deadline = now + 5;
        }
    }
}
