using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace Semari.Adapters.Network
{
    /// <summary>
    /// [기능]: Fusion Runner 콜백을 받아 Adapter에 신호(플레이어 수 변화, 종료, ReliableData)를 발신 Runner와 함께 전달한다.
    ///         Adapter는 발신 Runner identity로 이전 세션의 늦은 콜백을 걸러낸다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-10-29
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: OnReliableDataReceived 콜백 전달 추가
    /// </summary>
    public sealed class SemariRunnerCallbacks : INetworkRunnerCallbacks
    {
        #region 내부 필드 (Private Fields)
        private readonly Action<NetworkRunner> m_onPlayersChanged;
        private readonly Action<NetworkRunner, ShutdownReason> m_onShutdown;
        private readonly Action<NetworkRunner, PlayerRef, ReliableKey, ArraySegment<byte>> m_onReliableData;
        #endregion

        /// <summary>
        /// [기능]: 전달 대상 콜백을 받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public SemariRunnerCallbacks(
            Action<NetworkRunner> onPlayersChanged,
            Action<NetworkRunner, ShutdownReason> onShutdown,
            Action<NetworkRunner, PlayerRef, ReliableKey, ArraySegment<byte>> onReliableData = null)
        {
            m_onPlayersChanged = onPlayersChanged;
            m_onShutdown = onShutdown;
            m_onReliableData = onReliableData;
        }

        #region 네트워크 콜백 (Network Callbacks)
        /// <summary>
        /// [기능]: 플레이어 접속 → 인원 재집계.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[SemariRunnerCallbacks] 플레이어가 접속했습니다: {player}");
            m_onPlayersChanged(runner);
        }

        /// <summary>
        /// [기능]: 플레이어 이탈 → 인원 재집계.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[SemariRunnerCallbacks] 플레이어가 나갔습니다: {player}");
            m_onPlayersChanged(runner);
        }

        /// <summary>
        /// [기능]: Runner 종료 → Adapter에 통지.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"[SemariRunnerCallbacks] Runner가 종료되었습니다: {shutdownReason}");
            m_onShutdown(runner, shutdownReason);
        }

        /// <summary>
        /// [기능]: 서버 연결 끊김 → Fusion이 이어서 OnShutdown을 호출하므로 로그만 남긴다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            Debug.Log($"[SemariRunnerCallbacks] 서버와 연결이 끊어졌습니다: {reason}");
        }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnInput(NetworkRunner runner, NetworkInput input) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnConnectedToServer(NetworkRunner runner) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현). Host Migration은 범위 외.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnSceneLoadDone(NetworkRunner runner) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnSceneLoadStart(NetworkRunner runner) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }

        /// <summary>
        /// [기능]: ReliableData 수신 시 Adapter로 전달한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data)
        {
            m_onReliableData?.Invoke(runner, player, key, data);
        }

        /// <summary>
        /// [기능]: 1단계 미사용 콜백(빈 구현).
        /// [작성자]: 윤승종
        /// </summary>
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        #endregion
    }
}
