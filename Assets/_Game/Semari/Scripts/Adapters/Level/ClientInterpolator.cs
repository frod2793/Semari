using System;
using Semari.Adapters.P2P.Wire;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트 시계 동기화 없이 수신 시각 기반 8슬롯·100ms 지연 보간을 수행한다. [작성자]: 윤승종</summary>
    public sealed class ClientInterpolator
    {
        private readonly EntityRecord[] m_records = new EntityRecord[8];
        private readonly double[] m_receivedAt = new double[8];
        private int m_head;
        private int m_count;

        /// <summary>[기능]: 재동기화 또는 teleport 시 이전 보간 이력을 제거한다. [작성자]: 윤승종</summary>
        public void Clear() { m_head = 0; m_count = 0; }

        /// <summary>[기능]: 유효 레코드를 수신 시각과 함께 보관하고 teleport는 즉시 반영한다. [작성자]: 윤승종</summary>
        public void Push(in EntityRecord record, double receivedAt)
        {
            if (!record.IsValid() || double.IsNaN(receivedAt) || double.IsInfinity(receivedAt)) { return; }
            if ((record.Flags & (byte)EntityRecordFlags.Teleport) != 0) { Clear(); }
            if (m_count > 0)
            {
                int last = (m_head + m_count - 1) % 8;
                if (m_records[last].EntityId != record.EntityId) { Clear(); }
                else if (receivedAt <= m_receivedAt[last]) { return; }
            }
            if (m_count == 8) { m_head = (m_head + 1) % 8; m_count--; }
            int tail = (m_head + m_count) % 8;
            m_records[tail] = record;
            m_receivedAt[tail] = receivedAt;
            m_count++;
        }

        /// <summary>[기능]: 100ms 이전 위치·회전을 보간하며 250ms 공백에서는 마지막 수신값을 유지한다. [작성자]: 윤승종</summary>
        public bool TrySample(double now, out EntityRecord record)
        {
            record = default;
            if (m_count == 0 || double.IsNaN(now) || double.IsInfinity(now)) { return false; }
            int last = (m_head + m_count - 1) % 8;
            double target = now - 0.1;
            if (now - m_receivedAt[last] >= 0.25 || target >= m_receivedAt[last]) { record = m_records[last]; return true; }
            record = m_records[m_head];
            for (int i = 1; i < m_count; i++)
            {
                int a = (m_head + i - 1) % 8;
                int b = (m_head + i) % 8;
                if (target > m_receivedAt[b]) { continue; }
                float t = (float)Math.Clamp((target - m_receivedAt[a]) / (m_receivedAt[b] - m_receivedAt[a]), 0, 1);
                record = Interpolate(m_records[a], m_records[b], t);
                break;
            }
            return true;
        }

        /// <summary>[기능]: 위치·속도 선형 보간과 최단 사원수 구면 보간 후 wire 스케일을 보존한다. [작성자]: 윤승종</summary>
        private static EntityRecord Interpolate(in EntityRecord a, in EntityRecord b, float t)
        {
            a.GetDequantizedRotation(out float ax, out float ay, out float az, out float aw);
            b.GetDequantizedRotation(out float bx, out float by, out float bz, out float bw);
            float dot = ax * bx + ay * by + az * bz + aw * bw;
            if (dot < 0) { bx = -bx; by = -by; bz = -bz; bw = -bw; dot = -dot; }
            dot = Math.Clamp(dot, 0, 1);
            float left = 1 - t;
            float right = t;
            if (dot < 0.9995f)
            {
                double angle = Math.Acos(dot);
                double sin = Math.Sin(angle);
                left = (float)(Math.Sin((1 - t) * angle) / sin);
                right = (float)(Math.Sin(t * angle) / sin);
            }
            float x = left * ax + right * bx, y = left * ay + right * by;
            float z = left * az + right * bz, w = left * aw + right * bw;
            float length = MathF.Sqrt(x * x + y * y + z * z + w * w);
            if (length > 0.00001f) { x /= length; y /= length; z /= length; w /= length; }
            else { x = y = z = 0; w = 1; }
            return EntityRecord.CreateFromFloats(a.EntityId, 0,
                a.PosX + (b.PosX - a.PosX) * t, a.PosY + (b.PosY - a.PosY) * t, a.PosZ + (b.PosZ - a.PosZ) * t,
                x, y, z, w,
                (a.VelX + (b.VelX - a.VelX) * t) / 100f,
                (a.VelY + (b.VelY - a.VelY) * t) / 100f,
                (a.VelZ + (b.VelZ - a.VelZ) * t) / 100f);
        }
    }
}
