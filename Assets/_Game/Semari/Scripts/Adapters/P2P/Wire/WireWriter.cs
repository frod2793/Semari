using System;
using System.Buffers.Binary;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: 사전 할당된 고정 byte[] 버퍼 위에 리틀 엔디안(LE)으로 원시 값을 기록하는 무할당(0-alloc) 쓰기 구조체.
    ///         버퍼 경계를 초과하면 예외를 던지지 않고 false를 반환하며 기록 위치를 변경하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct WireWriter
    {
        #region 내부 필드 (Private Fields)
        private byte[] m_buffer;
        private int m_offset;
        private int m_capacity;
        private int m_position;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 연결된 내부 바이트 배열을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public byte[] Buffer => m_buffer;

        /// <summary>
        /// [기능]: 내부 바이트 배열의 시작 오프셋을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int Offset => m_offset;

        /// <summary>
        /// [기능]: 쓰기 가능한 총 바이트 용량을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int Capacity => m_capacity;

        /// <summary>
        /// [기능]: 현재까지 기록된 바이트 수(현재 쓰기 오프셋)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int Position => m_position;

        /// <summary>
        /// [기능]: 남은 쓰기 가능 바이트 수를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int Remaining => m_capacity - m_position;

        /// <summary>
        /// [기능]: 현재까지 기록된 구간의 ReadOnlySpan 뷰를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ReadOnlySpan<byte> WrittenSpan =>
            m_buffer != null ? new ReadOnlySpan<byte>(m_buffer, m_offset, m_position) : ReadOnlySpan<byte>.Empty;

        /// <summary>
        /// [기능]: 현재까지 기록된 구간의 ArraySegment 뷰를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ArraySegment<byte> WrittenSegment =>
            m_buffer != null ? new ArraySegment<byte>(m_buffer, m_offset, m_position) : default;
        #endregion

        #region 생성자 및 초기화 (Constructors and Initialization)
        /// <summary>
        /// [기능]: 전체 바이트 배열을 대상으로 쓰기 구조체를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public WireWriter(byte[] buffer)
        {
            m_buffer = buffer;
            m_offset = 0;
            m_capacity = buffer != null ? buffer.Length : 0;
            m_position = 0;
        }

        /// <summary>
        /// [기능]: 바이트 배열의 지정 구간(offset, capacity)을 대상으로 쓰기 구조체를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public WireWriter(byte[] buffer, int offset, int capacity)
        {
            if (buffer == null || offset < 0 || capacity < 0 || offset > buffer.Length - capacity)
            {
                m_buffer = null;
                m_offset = 0;
                m_capacity = 0;
                m_position = 0;
                return;
            }

            m_buffer = buffer;
            m_offset = offset;
            m_capacity = capacity;
            m_position = 0;
        }

        /// <summary>
        /// [기능]: 쓰기 위치를 0으로 초기화하여 기존 고정 버퍼를 재사용한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset()
        {
            m_position = 0;
        }

        /// <summary>
        /// [기능]: 새로운 고정 버퍼 구간으로 쓰기 구조체를 재설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset(byte[] buffer, int offset, int capacity)
        {
            this = new WireWriter(buffer, offset, capacity);
        }
        #endregion

        #region 쓰기 메서드 (Write Methods)
        /// <summary>
        /// [기능]: 부호 없는 1바이트 정수를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteByte(byte value)
        {
            if (m_buffer == null || Remaining < 1)
            {
                return false;
            }

            m_buffer[m_offset + m_position] = value;
            m_position += 1;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 1바이트 정수를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteSByte(sbyte value)
        {
            return TryWriteByte(unchecked((byte)value));
        }

        /// <summary>
        /// [기능]: 불리언 값을 1바이트(0 또는 1)로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteBoolean(bool value)
        {
            return TryWriteByte(value ? (byte)1 : (byte)0);
        }

        /// <summary>
        /// [기능]: 부호 없는 16비트 정수를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteUInt16(ushort value)
        {
            if (m_buffer == null || Remaining < 2)
            {
                return false;
            }

            BinaryPrimitives.WriteUInt16LittleEndian(
                new Span<byte>(m_buffer, m_offset + m_position, 2),
                value);
            m_position += 2;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 16비트 정수를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteInt16(short value)
        {
            if (m_buffer == null || Remaining < 2)
            {
                return false;
            }

            BinaryPrimitives.WriteInt16LittleEndian(
                new Span<byte>(m_buffer, m_offset + m_position, 2),
                value);
            m_position += 2;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 없는 32비트 정수를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteUInt32(uint value)
        {
            if (m_buffer == null || Remaining < 4)
            {
                return false;
            }

            BinaryPrimitives.WriteUInt32LittleEndian(
                new Span<byte>(m_buffer, m_offset + m_position, 4),
                value);
            m_position += 4;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 32비트 정수를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteInt32(int value)
        {
            if (m_buffer == null || Remaining < 4)
            {
                return false;
            }

            BinaryPrimitives.WriteInt32LittleEndian(
                new Span<byte>(m_buffer, m_offset + m_position, 4),
                value);
            m_position += 4;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 없는 64비트 정수를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteUInt64(ulong value)
        {
            if (m_buffer == null || Remaining < 8)
            {
                return false;
            }

            BinaryPrimitives.WriteUInt64LittleEndian(
                new Span<byte>(m_buffer, m_offset + m_position, 8),
                value);
            m_position += 8;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 64비트 정수를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteInt64(long value)
        {
            if (m_buffer == null || Remaining < 8)
            {
                return false;
            }

            BinaryPrimitives.WriteInt64LittleEndian(
                new Span<byte>(m_buffer, m_offset + m_position, 8),
                value);
            m_position += 8;
            return true;
        }

        /// <summary>
        /// [기능]: 32비트 IEEE 754 부동소수점 값을 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteSingle(float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value);
            return TryWriteInt32(bits);
        }

        /// <summary>
        /// [기능]: ReadOnlySpan 바이트 열을 현재 위치에 연속 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteBytes(ReadOnlySpan<byte> source)
        {
            if (m_buffer == null || source.Length > Remaining)
            {
                return false;
            }

            if (source.Length > 0)
            {
                source.CopyTo(new Span<byte>(m_buffer, m_offset + m_position, source.Length));
                m_position += source.Length;
            }

            return true;
        }

        /// <summary>
        /// [기능]: 바이트 배열의 지정 구간을 현재 위치에 연속 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteBytes(byte[] source, int offset, int count)
        {
            if (m_buffer == null || source == null || offset < 0 || count < 0 || offset > source.Length - count || count > Remaining)
            {
                return false;
            }

            return TryWriteBytes(new ReadOnlySpan<byte>(source, offset, count));
        }
        #endregion
    }
}
