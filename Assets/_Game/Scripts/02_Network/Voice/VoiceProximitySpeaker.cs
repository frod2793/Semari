using Fusion;
using UnityEngine;
using GW_Devpirot.Player;
using System.Collections.Generic;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 실제 캐릭터 위치를 추적하고 원거리 또는 매핑 누락 시 음성을 차단합니다. [작성자]: 윤승종</summary>
    public sealed class VoiceProximitySpeaker : MonoBehaviour
    {
        private VoiceRunnerHost m_host;
        private NetworkRunner m_runner;
        private int m_encodedPlayer;
        private AudioSource m_source;
        private NetworkObject m_remoteCharacter;
        private NetworkObject m_localCharacter;
        private readonly List<NetworkObject> m_candidates = new List<NetworkObject>();
        private float m_nextLookup;

        /// <summary>[기능]: 스피커 소유 세션과 Fusion 식별자를 명시적으로 연결합니다. [작성자]: 윤승종</summary>
        public void Initialize(VoiceRunnerHost host, NetworkRunner runner, int encodedPlayer, AudioSource source)
        {
            m_host = host; m_runner = runner; m_encodedPlayer = encodedPlayer; m_source = source;
            // 3D 방향은 유지하고 엔진의 카메라 거리 감쇠는 끕니다. 캐릭터 거리 정책만 음량에 적용합니다.
            m_source.rolloffMode = AudioRolloffMode.Custom;
            m_source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f));
        }

        /// <summary>[기능]: 위치를 반영하고 far 거리 바깥 잔존 음량을 명시적으로 음소거합니다. [작성자]: 윤승종</summary>
        private void LateUpdate()
        {
            if (m_source == null) return;
            if (m_host == null || m_runner == null || !m_runner.IsRunning || !m_host.HasVoiceRoom)
            {
                m_source.mute = true;
                return;
            }
            if ((!IsMatchingPlayer(m_remoteCharacter, m_encodedPlayer) || !IsMatchingPlayer(m_localCharacter, m_runner.LocalPlayer.RawEncoded))
                && Time.unscaledTime >= m_nextLookup)
            {
                m_nextLookup = Time.unscaledTime + 0.5f;
                m_remoteCharacter = m_runner.GetPlayerObject(PlayerRef.FromEncoded(m_encodedPlayer));
                m_localCharacter = m_runner.GetPlayerObject(m_runner.LocalPlayer);
                if (!IsCharacter(m_remoteCharacter, m_encodedPlayer)) m_remoteCharacter = null;
                if (!IsCharacter(m_localCharacter, m_runner.LocalPlayer.RawEncoded)) m_localCharacter = null;
                // 서버의 GetPlayerObject 등록이 원격 클라이언트에 없을 수 있어 실제 캐릭터만 보완 탐색합니다.
                if (m_remoteCharacter == null || m_localCharacter == null)
                {
                    m_candidates.Clear();
                    m_runner.GetAllNetworkObjects(m_candidates);
                    foreach (var candidate in m_candidates)
                    {
                        if (IsCharacter(candidate, m_encodedPlayer)) m_remoteCharacter = candidate;
                        if (IsCharacter(candidate, m_runner.LocalPlayer.RawEncoded)) m_localCharacter = candidate;
                    }
                    m_candidates.Clear();
                }
            }
            if (!IsMatchingPlayer(m_remoteCharacter, m_encodedPlayer) || !IsMatchingPlayer(m_localCharacter, m_runner.LocalPlayer.RawEncoded))
            {
                m_source.mute = true;
                return;
            }
            transform.position = m_remoteCharacter.transform.position;
            m_source.minDistance = m_host.NearDistance;
            m_source.maxDistance = m_host.FarDistance;
            float gain = VoiceProximityPolicy.Gain(Vector3.Distance(transform.position, m_localCharacter.transform.position), m_host.NearDistance, m_host.FarDistance);
            m_source.volume = m_host.RemoteVolume * m_host.MasterVolume * gain;
            m_source.mute = !Application.isFocused || m_encodedPlayer == m_runner.LocalPlayer.RawEncoded
                || gain <= 0f;
        }

        /// <summary>[기능]: 로비 정보 객체를 제외하고 지정 플레이어의 실제 캐릭터인지 확인합니다. [작성자]: 윤승종</summary>
        private static bool IsCharacter(NetworkObject candidate, int player) => IsMatchingPlayer(candidate, player)
            && candidate.GetComponent<NetworkCharacterBridge>() != null;

        /// <summary>[기능]: 캐시된 캐릭터 수명과 소유 플레이어만 프레임마다 확인합니다. [작성자]: 윤승종</summary>
        private static bool IsMatchingPlayer(NetworkObject candidate, int player) => candidate != null && candidate.IsValid
            && candidate.InputAuthority.RawEncoded == player;

        /// <summary>[기능]: 스피커 비활성화 시 즉시 재생을 차단합니다. [작성자]: 윤승종</summary>
        private void OnDisable() { if (m_source != null) m_source.mute = true; }
    }
}
