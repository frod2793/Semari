using System;
using System.Buffers.Binary;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: 고정 byte[] 버퍼 위에서 리틀 엔디안(LE)으로 원시 값을 읽는 무할당(0-alloc) 읽기 구조체.
    ///         남은 바이트가 부족하거나 형식이 잘못된 경우 예외 없이 false를 반환한다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct WireReader
    {
        #region 내부 필드 (Private Fields)
        private byte[] m_buffer;
        private int m_offset;
        private int m_length;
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
        /// [기능]: 읽기 대상 전체 바이트 길이를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int Length => m_length;

        /// <summary>
        /// [기능]: 현재까지 읽은 바이트 오프셋을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int Position => m_position;

        /// <summary>
        /// [기능]: 아직 읽지 않은 남은 바이트 수를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int Remaining => m_length - m_position;
        #endregion

        #region 생성자 및 초기화 (Constructors and Initialization)
        /// <summary>
        /// [기능]: 전체 바이트 배열을 대상으로 읽기 구조체를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public WireReader(byte[] buffer)
        {
            m_buffer = buffer;
            m_offset = 0;
            m_length = buffer != null ? buffer.Length : 0;
            m_position = 0;
        }

        /// <summary>
        /// [기능]: 바이트 배열의 지정 구간(offset, length)을 대상으로 읽기 구조체를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public WireReader(byte[] buffer, int offset, int length)
        {
            if (buffer == null || offset < 0 || length < 0 || offset > buffer.Length - length)
            {
                m_buffer = null;
                m_offset = 0;
                m_length = 0;
                m_position = 0;
                return;
            }

            m_buffer = buffer;
            m_offset = offset;
            m_length = length;
            m_position = 0;
        }

        /// <summary>
        /// [기능]: ArraySegment 구간을 대상으로 읽기 구조체를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public WireReader(ArraySegment<byte> segment)
        {
            if (segment.Array == null)
            {
                m_buffer = null;
                m_offset = 0;
                m_length = 0;
                m_position = 0;
                return;
            }

            m_buffer = segment.Array;
            m_offset = segment.Offset;
            m_length = segment.Count;
            m_position = 0;
        }

        /// <summary>
        /// [기능]: 읽기 위치를 0으로 되돌린다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset()
        {
            m_position = 0;
        }

        /// <summary>
        /// [기능]: 지정한 바이트 배열 구간으로 읽기 구조체를 재설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset(byte[] buffer, int offset, int length)
        {
            this = new WireReader(buffer, offset, length);
        }
        #endregion

        #region 읽기 메서드 (Read Methods)
        /// <summary>
        /// [기능]: 부호 없는 1바이트 정수를 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadByte(out byte value)
        {
            if (m_buffer == null || Remaining < 1)
            {
                value = 0;
                return false;
            }

            value = m_buffer[m_offset + m_position];
            m_position += 1;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 1바이트 정수를 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadSByte(out sbyte value)
        {
            if (!TryReadByte(out byte raw))
            {
                value = 0;
                return false;
            }

            value = unchecked((sbyte)raw);
            return true;
        }

        /// <summary>
        /// [기능]: 1바이트 불리언 값을 읽는다. 0 또는 1이 아니면 손상된 바이트로 간주해 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadBoolean(out bool value)
        {
            value = false;
            if (m_buffer == null || Remaining < 1)
            {
                return false;
            }

            byte raw = m_buffer[m_offset + m_position];
            if (raw > 1)
            {
                return false;
            }

            m_position += 1;
            value = raw == 1;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 없는 16비트 정수를 리틀 엔디안으로 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadUInt16(out ushort value)
        {
            if (m_buffer == null || Remaining < 2)
            {
                value = 0;
                return false;
            }

            value = BinaryPrimitives.ReadUInt16LittleEndian(
                new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, 2));
            m_position += 2;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 16비트 정수를 리틀 엔디안으로 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadInt16(out short value)
        {
            if (m_buffer == null || Remaining < 2)
            {
                value = 0;
                return false;
            }

            value = BinaryPrimitives.ReadInt16LittleEndian(
                new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, 2));
            m_position += 2;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 없는 32비트 정수를 리틀 엔디안으로 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadUInt32(out uint value)
        {
            if (m_buffer == null || Remaining < 4)
            {
                value = 0u;
                return false;
            }

            value = BinaryPrimitives.ReadUInt32LittleEndian(
                new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, 4));
            m_position += 4;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 32비트 정수를 리틀 엔디안으로 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadInt32(out int value)
        {
            if (m_buffer == null || Remaining < 4)
            {
                value = 0;
                return false;
            }

            value = BinaryPrimitives.ReadInt32LittleEndian(
                new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, 4));
            m_position += 4;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 없는 64비트 정수를 리틀 엔디안으로 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadUInt64(out ulong value)
        {
            if (m_buffer == null || Remaining < 8)
            {
                value = 0ul;
                return false;
            }

            value = BinaryPrimitives.ReadUInt64LittleEndian(
                new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, 8));
            m_position += 8;
            return true;
        }

        /// <summary>
        /// [기능]: 부호 있는 64비트 정수를 리틀 엔디안으로 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadInt64(out long value)
        {
            if (m_buffer == null || Remaining < 8)
            {
                value = 0L;
                return false;
            }

            value = BinaryPrimitives.ReadInt64LittleEndian(
                new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, 8));
            m_position += 8;
            return true;
        }

        /// <summary>
        /// [기능]: 32비트 IEEE 754 부동소수점 값을 리틀 엔디안으로 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadSingle(out float value)
        {
            if (!TryReadInt32(out int bits))
            {
                value = 0f;
                return false;
            }

            value = BitConverter.Int32BitsToSingle(bits);
            return true;
        }

        /// <summary>
        /// [기능]: 대상 Span 길이만큼 바이트를 읽어 복사한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadBytes(Span<byte> destination)
        {
            if (m_buffer == null || destination.Length > Remaining)
            {
                return false;
            }

            if (destination.Length > 0)
            {
                new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, destination.Length).CopyTo(destination);
                m_position += destination.Length;
            }

            return true;
        }

        /// <summary>
        /// [기능]: 지정한 길이만큼 내부 버퍼 슬라이스(ReadOnlySpan)를 무할당으로 꺼내고 위치를 전진시킨다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadSpan(int count, out ReadOnlySpan<byte> span)
        {
            if (m_buffer == null || count < 0 || count > Remaining)
            {
                span = ReadOnlySpan<byte>.Empty;
                return false;
            }

            span = new ReadOnlySpan<byte>(m_buffer, m_offset + m_position, count);
            m_position += count;
            return true;
        }

        /// <summary>
        /// [기능]: 지정한 길이만큼 내부 버퍼 ArraySegment를 꺼내고 위치를 전진시킨다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReadSegment(int count, out ArraySegment<byte> segment)
        {
            if (m_buffer == null || count < 0 || count > Remaining)
            {
                segment = default;
                return false;
            }

            segment = new ArraySegment<byte>(m_buffer, m_offset + m_position, count);
            m_position += count;
            return true;
        }
        #endregion
    }
}
