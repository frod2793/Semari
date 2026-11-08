namespace Semari.Adapters.P2P.Rtc
{
    /// <summary>
    /// [기능]: ICE(STUN/TURN) 서버 엔드포인트 및 인증 정보 설정 DTO.
    ///         주의: Credential 값은 로그·파일·화면에 절대 출력하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct RtcIceServer
    {
        #region 필드 (Fields)
        public readonly string Url;
        public readonly string Username;
        public readonly string Credential;
        #endregion

        /// <summary>
        /// [기능]: ICE 서버 URL과 선택적 인증 정보를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public RtcIceServer(string url, string username = null, string credential = null)
        {
            Url = url;
            Username = username;
            Credential = credential;
        }
    }
}
