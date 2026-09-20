using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Props;
using UnityEngine;

namespace GW_Devpirot.Minimap
{
    /// <summary>
    /// [기능]: Fusion의 실제 플레이어 객체와 탈출 구역에서 미니맵 월드 상태를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FusionMinimapWorldStateSource : IMinimapWorldStateSource
    {
        private readonly NetworkManager m_networkManager;
        private readonly EscapeZone m_escapeZone;

        /// <summary>
        /// [기능]: 네트워크 매니저와 탈출 구역 참조를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Fusion 미니맵 월드 상태 원본을 추가합니다.
        /// </summary>
        public FusionMinimapWorldStateSource(
            NetworkManager networkManager,
            EscapeZone escapeZone)
        {
            m_networkManager = networkManager;
            m_escapeZone = escapeZone;
        }

        /// <summary>
        /// [기능]: 실제 플레이어 객체의 위치와 방향을 호출자 버퍼에 기록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner에 등록된 PlayerObject를 미니맵 상태 원본으로 사용합니다.
        /// </summary>
        public int CapturePlayers(
            MinimapWorldPlayerState[] destination,
            out MinimapWorldPlayerState localPlayer)
        {
            localPlayer = default;

            NetworkRunner runner = m_networkManager != null
                ? m_networkManager.Runner
                : null;
            if (runner == null || !runner.IsRunning)
            {
                return 0;
            }

            int count = 0;
            int capacity = destination != null ? destination.Length : 0;
            foreach (PlayerRef player in runner.ActivePlayers)
            {
                NetworkObject playerObject = runner.GetPlayerObject(player);
                if (playerObject == null || !playerObject.IsValid)
                {
                    continue;
                }

                Transform characterTransform = playerObject.transform;
                Vector3 position = characterTransform.position;
                bool isLocalPlayer = player == runner.LocalPlayer;
                var state = new MinimapWorldPlayerState(
                    position.x,
                    position.z,
                    characterTransform.eulerAngles.y,
                    isLocalPlayer,
                    true);

                if (isLocalPlayer)
                {
                    localPlayer = state;
                }

                if (count < capacity)
                {
                    destination[count] = state;
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// [기능]: 탈출 구역의 유효한 월드 X/Z 좌표를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 탈출 구역 월드 위치 조회를 추가합니다.
        /// </summary>
        public bool TryGetExitWorldPosition(
            out float worldX,
            out float worldZ)
        {
            worldX = 0.0f;
            worldZ = 0.0f;
            if (m_escapeZone == null)
            {
                return false;
            }

            Vector3 position = m_escapeZone.transform.position;
            worldX = position.x;
            worldZ = position.z;
            return IsFinite(worldX) && IsFinite(worldZ);
        }

        /// <summary>
        /// [기능]: 단정도 값이 NaN 또는 무한대가 아닌지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 월드 좌표 유효성 검사를 추가합니다.
        /// </summary>
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private readonly System.Collections.Generic.List<Systems.MinimapWorldEmojiState> m_cachedEmojiStateList = new System.Collections.Generic.List<Systems.MinimapWorldEmojiState>();

        public int CaptureAttachedEmojis(Systems.MinimapWorldEmojiState[] destination)
        {
            if (destination == null || destination.Length == 0) return 0;

            m_cachedEmojiStateList.Clear();
            var activeProjectiles = Projectiles.EmojiProjectile.ActiveProjectiles;

            foreach (var proj in activeProjectiles)
            {
                if (proj != null && proj.Object != null && proj.Object.IsValid && proj.IsAttached)
                {
                    Vector3 pos = proj.transform.position;
                    int itemId = proj.CardItemID;
                    m_cachedEmojiStateList.Add(new Systems.MinimapWorldEmojiState(proj.Object.Id, itemId, pos.x, pos.z, true));
                }
            }

            return Systems.MinimapEmojiStatePolicy.SelectAttached(m_cachedEmojiStateList, destination);
        }
    }
}
