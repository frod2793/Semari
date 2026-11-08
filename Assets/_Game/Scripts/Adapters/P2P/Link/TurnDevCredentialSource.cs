using System;
using Semari.Adapters.Network.Photon;
using Semari.Adapters.P2P.Rtc;
using UnityEngine;

namespace Semari.Adapters.P2P.Link
{
    /// <summary>[기능]: 사용자 무료 사용 확인과 비추적 개발 파일이 모두 있을 때만 TURN을 활성화한다. [작성자]: 윤승종</summary>
    public static class TurnDevCredentialSource
    {
        /// <summary>[기능]: 승인된 개발 TURN 필드다. [작성자]: 윤승종</summary>
        [Serializable]
        private sealed class TurnSettings
        {
            public bool freeUsageConfirmed = false;
            public string url = null;
            public string username = null;
            public string credential = null;
        }
        /// <summary>[기능]: 브라우저 TURN 설정 봉투다. [작성자]: 윤승종</summary>
        [Serializable]
        private sealed class Envelope { public TurnSettings turn = null; }

        /// <summary>[기능]: 무료/과금 불가의 사용자 증거가 확인되기 전에는 파일조차 읽지 않고 STUN만 반환한다. [작성자]: 윤승종</summary>
        public static RtcPeerConfig Load(bool confirmed = false, string explicitFile = null)
        {
            if (!confirmed) { return StunOnly(); }
            try { return ParseApproved(true, PhotonRoomConfig.ReadDevelopmentText("turn-dev.json", "--semari-turn-config", explicitFile)); }
            catch { return StunOnly(); }
        }

        /// <summary>[기능]: 사용자 승인과 파일의 명시적 무료 사용 확인·자격 필드를 함께 검사한다. 값은 로깅하지 않는다. [작성자]: 윤승종</summary>
        public static RtcPeerConfig ParseApproved(bool confirmed, string json)
        {
            if (!confirmed || string.IsNullOrWhiteSpace(json) || json.Length > 16384) { return StunOnly(); }
            try
            {
                // JsonUtility가 누락된 중첩 DTO를 빈 객체로 만들 수 있어 URL 유무로 선택한다.
                var nested = JsonUtility.FromJson<Envelope>(json)?.turn;
                TurnSettings settings = !string.IsNullOrEmpty(nested?.url) ? nested : JsonUtility.FromJson<TurnSettings>(json);
                if (settings == null || !settings.freeUsageConfirmed || string.IsNullOrWhiteSpace(settings.url) ||
                    !(settings.url.StartsWith("turn:", StringComparison.OrdinalIgnoreCase) || settings.url.StartsWith("turns:", StringComparison.OrdinalIgnoreCase)) ||
                    string.IsNullOrWhiteSpace(settings.username) || string.IsNullOrWhiteSpace(settings.credential)) { return StunOnly(); }
                return new RtcPeerConfig(new[] { new RtcIceServer("stun:stun.l.google.com:19302"),
                    new RtcIceServer(settings.url, settings.username, settings.credential) }, false);
            }
            catch { return StunOnly(); }
        }

        /// <summary>[기능]: relay를 보장하거나 임의 활성화하지 않는 기본 ICE 설정이다. [작성자]: 윤승종</summary>
        private static RtcPeerConfig StunOnly() => new RtcPeerConfig(new[] { new RtcIceServer("stun:stun.l.google.com:19302") }, false);
    }
}
