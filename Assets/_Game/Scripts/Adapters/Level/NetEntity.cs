using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 고정 엔티티 id와 호스트 Rigidbody 또는 클라이언트 보간 표시를 소유한다. [작성자]: 윤승종</summary>
    public sealed class NetEntity : MonoBehaviour
    {
        [SerializeField] private ushort m_entityId;
        [SerializeField] private Rigidbody m_body;
        private readonly ClientInterpolator m_interpolator = new ClientInterpolator();
        private bool m_isHost;
        private bool m_isSimulating;
        private bool m_isTeleportPending;
        private bool m_isMounted;
        private bool m_isPhysicsLocked;
        private Vector3 m_savedVelocity;
        private Vector3 m_savedAngularVelocity;
        public byte PresentationFlags { get; private set; }
        public void SetPresentationFlags(byte flags) { if (m_isHost) { PresentationFlags = (byte)(flags & AnimalActionRules.SnapshotMask); } }
        public ushort EntityId => m_entityId;
        public Rigidbody Body => m_body;
        public bool IsHost => m_isHost;
        public bool CanSimulate => m_isHost && m_isSimulating && !m_isMounted && !m_isPhysicsLocked;

        /// <summary>[기능]: 주입·등록보다 먼저 생성된 엔티티도 기본 물리 정지를 보장한다. [작성자]: 윤승종</summary>
        private void Awake()
        {
            if (m_body != null) { m_body.isKinematic = true; }
        }

        /// <summary>[기능]: 빌더가 씬 엔티티 id와 Rigidbody를 명시한다. [작성자]: 윤승종</summary>
        public void Configure(ushort id, Rigidbody body) { m_entityId = id; m_body = body; }

        /// <summary>[기능]: 동일 슬롯 id와 권위 모드를 바인딩하고 LevelBegin 전 물리를 정지한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 호스트는 Rigidbody 보간을 켜 50 Hz 물리와 렌더 프레임 사이 떨림을 없앤다(클라이언트는 자체 보간)</summary>
        public bool Initialize(ushort id, bool isHost)
        {
            if (id == 0 || m_body == null) { return false; }
            m_entityId = id;
            m_isHost = isHost;
            PresentationFlags = 0;
            m_isSimulating = false;
            m_body.isKinematic = true;
            m_body.interpolation = isHost ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            return true;
        }

        /// <summary>[기능]: 현재 호스트 물리 활성 여부를 바꾸고 정지 전 속도를 복귀까지 보존한다. [작성자]: 윤승종</summary>
        public void SetSimulation(bool isSimulating)
        {
            if (m_body == null) { return; }
            bool wasDynamic = !m_body.isKinematic;
            m_isSimulating = isSimulating;
            bool isDynamic = CanSimulate;
            if (wasDynamic && !isDynamic) { m_savedVelocity = m_body.linearVelocity; m_savedAngularVelocity = m_body.angularVelocity; }
            m_body.isKinematic = !isDynamic;
            if (!wasDynamic && isDynamic) { m_body.linearVelocity = m_savedVelocity; m_body.angularVelocity = m_savedAngularVelocity; }
        }

        /// <summary>[기능]: 상자 또는 탑승 상태의 물리 잠금을 변경한다. [작성자]: 윤승종</summary>
        internal void SetPhysicsLock(bool isLocked) { m_isPhysicsLocked = isLocked; SetSimulation(m_isSimulating); }

        /// <summary>[기능]: 탑승 중 햄스터의 동적 물리를 잠근다. [작성자]: 윤승종</summary>
        internal void SetMounted(bool isMounted) { m_isMounted = isMounted; SetSimulation(m_isSimulating); }

        /// <summary>[기능]: 호스트 위치·회전·cm/s 속도를 wire 레코드로 읽는다. [작성자]: 윤승종</summary>
        public EntityRecord Capture()
        {
            Vector3 position = m_body.position;
            Quaternion rotation = m_body.rotation;
            Vector3 velocity = m_body.isKinematic ? Vector3.zero : m_body.linearVelocity;
            return EntityRecord.CreateFromFloats(m_entityId, (byte)(PresentationFlags | (m_isTeleportPending ? (byte)EntityRecordFlags.Teleport : (byte)0)),
                position.x, position.y, position.z, rotation.x, rotation.y, rotation.z, rotation.w,
                velocity.x, velocity.y, velocity.z);
        }

        /// <summary>[기능]: 전체 스냅숏이 송신된 뒤 teleport 표시를 해제한다. [작성자]: 윤승종</summary>
        public void AcknowledgeSnapshot() { m_isTeleportPending = false; }

        /// <summary>[기능]: 클라이언트 레코드를 보관하고 teleport는 렌더 대기 없이 반영한다. [작성자]: 윤승종</summary>
        public void Receive(in EntityRecord record, double receivedAt)
        {
            if (m_isHost || record.EntityId != m_entityId) { return; }
            PresentationFlags = (byte)(record.Flags & AnimalActionRules.SnapshotMask);
            m_interpolator.Push(record, receivedAt);
            if ((record.Flags & (byte)EntityRecordFlags.Teleport) != 0) { ApplyPose(record); }
        }

        /// <summary>[기능]: 클라이언트만 렌더 보간 위치를 적용한다. [작성자]: 윤승종</summary>
        public void Render(double now)
        {
            if (!m_isHost && m_body != null && m_interpolator.TrySample(now, out EntityRecord record)) { ApplyPose(record); }
        }

        /// <summary>[기능]: 보간 버퍼를 초기화한다. [작성자]: 윤승종</summary>
        public void ClearInterpolation() { m_interpolator.Clear(); }

        /// <summary>[기능]: 클라이언트 kinematic Rigidbody와 Transform의 위치·정규화 회전을 함께 갱신한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: AutoSyncTransforms가 꺼져 있어 Transform이 다음 물리 스텝까지 늦던 문제 — Transform도 즉시 대입</summary>
        private void ApplyPose(in EntityRecord record)
        {
            record.GetDequantizedRotation(out float x, out float y, out float z, out float w);
            Quaternion rotation = new Quaternion(x, y, z, w);
            if (x * x + y * y + z * z + w * w < 0.00001f) { rotation = Quaternion.identity; }
            else { rotation = rotation.normalized; }
            Vector3 position = new Vector3(record.PosX, record.PosY, record.PosZ);
            m_body.position = position;
            m_body.rotation = rotation;
            m_body.transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>[기능]: 호스트 낙하 복귀 또는 하차 위치를 즉시 적용하고 보간 단절을 표시한다. [작성자]: 윤승종</summary>
        internal void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!m_isHost || m_body == null) { return; }
            m_body.position = position; m_body.rotation = rotation;
            if (!m_body.isKinematic) { m_body.linearVelocity = Vector3.zero; m_body.angularVelocity = Vector3.zero; }
            m_savedVelocity = m_savedAngularVelocity = Vector3.zero;
            m_isTeleportPending = true;
        }
    }
}
