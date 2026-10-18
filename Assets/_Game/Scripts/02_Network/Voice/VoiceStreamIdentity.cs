using System.Globalization;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: Photon actor ID와 혼동하지 않는 Fusion 스트림 식별자 포맷입니다. [작성자]: 윤승종</summary>
    public static class VoiceStreamIdentity
    {
        private const string m_prefix = "GWVoice.v1:";

        /// <summary>[기능]: Fusion PlayerRef의 RawEncoded 값을 SDK 지원 문자열로 변환합니다. [작성자]: 윤승종</summary>
        public static string Encode(int encodedPlayer) => m_prefix + encodedPlayer.ToString(CultureInfo.InvariantCulture);

        /// <summary>[기능]: 버전 태그와 플레이어 인코딩을 확인하며 actor ID를 대체값으로 사용하지 않습니다. [작성자]: 윤승종</summary>
        public static bool TryParse(string identity, out int encodedPlayer)
        {
            encodedPlayer = 0;
            return identity != null && identity.StartsWith(m_prefix, System.StringComparison.Ordinal)
                && int.TryParse(identity.Substring(m_prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out encodedPlayer)
                && encodedPlayer > 0;
        }
    }
}
