using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: Scoped 상태 포트와 ctrl 요청을 연결하며 호스트만 최종 씬 작업을 실행한다. [작성자]: 윤승종</summary>
    public sealed class LevelStateBridge : ILevelStatePort, IDisposable
    {
        private readonly IGameChannel m_channel;
        private readonly ILobbyPort m_lobby;
        private readonly ILevelFlowPort m_flow;
        private readonly byte[] m_incoming = new byte[LevelStateRecord.PacketByteSize];
        private readonly byte[] m_request = new byte[WireHeader.ByteSize];
        private readonly CancellationTokenSource m_lifetime = new CancellationTokenSource();
        private LobbySnapshot m_roster;
        private LevelStateRecord m_record;
        private bool m_hasRecord;
        private bool m_isExecuting;
        private bool m_isDisposed;

        public LevelSnapshot Current => m_record.ToLevelSnapshot();
        public LevelStateRecord Record => m_record;
        public bool IsDisposed => m_isDisposed;
        public event Action<LevelSnapshot> Changed;

        /// <summary>[기능]: 인터페이스만 보관하고 메시지를 수명 단위로 구독한다. [작성자]: 윤승종</summary>
        public LevelStateBridge(IGameChannel channel, ILobbyPort lobby, ILevelFlowPort flow)
        {
            m_channel = channel ?? throw new ArgumentNullException(nameof(channel));
            m_lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
            m_flow = flow ?? throw new ArgumentNullException(nameof(flow));
            m_roster = lobby.Current;
            m_channel.MessageReceived += OnMessage;
        }

        /// <summary>[기능]: 호스트 권위 레코드만 게시하고 변경된 경우에만 포트 이벤트를 발행한다. [작성자]: 윤승종</summary>
        public void Publish(in LevelStateRecord record)
        {
            if (!m_isDisposed && m_channel.IsHost) { Apply(record); }
        }

        /// <summary>[기능]: 동일 레코드 중복 발행을 억제한다. [작성자]: 윤승종</summary>
        private void Apply(in LevelStateRecord record)
        {
            if (m_hasRecord && m_record.Equals(record)) { return; }
            m_record = record;
            m_hasRecord = true;
            Changed?.Invoke(Current);
        }

        /// <summary>[기능]: 호스트 로컬 요청도 동일 Send loopback 경로로 다시하기를 요청한다. [작성자]: 윤승종</summary>
        public void RequestRestart() { SendRequest(WireMessageType.RequestRestart); }

        /// <summary>[기능]: 방 복귀를 요청하며 실제 실행 권한은 수신 시 호스트가 확인한다. [작성자]: 윤승종</summary>
        public void RequestReturnToRoom() { SendRequest(WireMessageType.RequestReturnToRoom); }

        /// <summary>[기능]: epoch/seq 자리표시와 현재 로드 세대를 넣어 호스트에게 요청한다. [작성자]: 윤승종</summary>
        private void SendRequest(WireMessageType type)
        {
            int generation = m_flow.CurrentLevelLoad.Generation;
            if (m_isDisposed || generation <= 0 || generation > ushort.MaxValue || m_roster.HostPlayerId <= 0) { return; }
            new WireHeader(type, 0, (ushort)generation, 0).TryWrite(m_request);
            m_channel.Send(m_roster.HostPlayerId, WireChannel.Ctrl, m_request);
        }

        /// <summary>[기능]: Root가 검증한 ctrl 수신을 상태 반영 또는 호스트 요청 실행으로 연결한다. [작성자]: 윤승종</summary>
        private void OnMessage(int actor, WireChannel channel, ReadOnlySpan<byte> message)
        {
            if (m_isDisposed || channel != WireChannel.Ctrl || !WireHeader.TryRead(message, out WireHeader header)) { return; }
            if (header.MessageType == WireMessageType.LevelLoad)
            {
                m_roster = m_lobby.Current;
                return;
            }
            if (!m_channel.IsHost)
            {
                if (header.MessageType != WireMessageType.LevelState || message.Length != m_incoming.Length) { return; }
                message.CopyTo(m_incoming);
                var reader = new WireReader(m_incoming);
                if (LevelStateRecord.TryReadPacket(ref reader, out _, out LevelStateRecord record)) { Apply(record); }
                return;
            }
            if (message.Length != WireHeader.ByteSize || m_isExecuting || m_roster.FindSlot(actor) < 0) { return; }
            if (Current.Phase != LevelPhase.Playing && Current.Phase != LevelPhase.Cleared && Current.Phase != LevelPhase.Aborted) { return; }
            if (header.MessageType == WireMessageType.RequestRestart) { ExecuteAsync(false).Forget(); }
            else if (header.MessageType == WireMessageType.RequestReturnToRoom && actor == m_channel.LocalActor)
            {
                ExecuteAsync(true).Forget();
            }
        }

        /// <summary>[기능]: 호스트 씬 포트를 한 번 호출하고 소유 수명 취소·실패를 처리한다. [작성자]: 윤승종</summary>
        private async UniTaskVoid ExecuteAsync(bool isReturn)
        {
            m_isExecuting = true;
            CancellationToken token = m_lifetime.Token;
            try
            {
                UniTask<SessionResult> task = isReturn ? m_flow.ReturnToRoomAsync() : m_flow.RestartLevelAsync();
                SessionResult result = await task.AttachExternalCancellation(token);
                if (result != SessionResult.Success && !m_isDisposed)
                {
                    System.Diagnostics.Trace.TraceWarning("[LevelStateBridge] 레벨 전환 요청이 거절되었습니다.");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("[LevelStateBridge] 레벨 전환 요청에 실패했습니다: " + exception.Message);
            }
            finally { m_isExecuting = false; }
        }

        /// <summary>[기능]: 구독과 비동기 대기 수명을 종료한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            if (m_isDisposed) { return; }
            m_isDisposed = true;
            m_channel.MessageReceived -= OnMessage;
            m_lifetime.Cancel();
            m_lifetime.Dispose();
            Changed = null;
        }
    }
}
