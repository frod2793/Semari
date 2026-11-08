using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
namespace Semari.Adapters.Platform
{
    /// <summary>[기능]: 실행 주소와 브라우저 복사 기능을 플랫폼 경계로 제공한다. [작성자]: 윤승종</summary>
    public sealed class RoomEntryAdapter : IRoomEntryPort, IDisposable
    {
        private readonly CancellationTokenSource m_lifetime = new CancellationTokenSource();
        private readonly Func<int, string, int> m_begin;
        private readonly Func<int, int> m_poll;
        private readonly Action<int> m_cancel;
        private string m_url;
        private int m_nextId;
        private int m_activeId;
        public RoomEntryRequest Current { get; private set; }

        public event Action<RoomEntryRequest> Received;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int SemariRoomEntry_BeginCopy(int requestId, string text);
        [DllImport("__Internal")] private static extern int SemariRoomEntry_PollCopy(int requestId);
        [DllImport("__Internal")] private static extern void SemariRoomEntry_CancelCopy(int requestId);
#endif
        public RoomEntryAdapter() : this(null, null, null)
        {
        }

        internal RoomEntryAdapter(Func<int, string, int> begin, Func<int, int> poll, Action<int> cancel)
        {
            m_begin = begin;
            m_poll = poll;
            m_cancel = cancel;
#if UNITY_WEBGL && !UNITY_EDITOR
            m_begin = begin ?? SemariRoomEntry_BeginCopy;
            m_poll = poll ?? SemariRoomEntry_PollCopy;
            m_cancel = cancel ?? SemariRoomEntry_CancelCopy;
#endif
            m_url = Application.absoluteURL;
            RoomEntryRequest.TryParse(m_url, Environment.GetCommandLineArgs(), out RoomEntryRequest entry);
            Current = entry;
            Application.deepLinkActivated += OnDeepLink;
        }

        private void OnDeepLink(string url)
        {
            m_url = url;
            RoomEntryRequest.TryParse(url, null, out RoomEntryRequest entry);
            Current = entry;
            Received?.Invoke(entry);
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public string GetInviteText(string roomCode)
        {
            if (!RoomEntryRequest.TryParse(null, new[] { "--room-code", roomCode }, out _) || !Uri.TryCreate(m_url, UriKind.Absolute, out Uri uri) || (uri.Scheme != "http" && uri.Scheme != "https"))
            {
                return string.Empty;
            }

            var builder = new UriBuilder(uri)
            {
                Query = "room=" + Uri.EscapeDataString(roomCode),
                Fragment = string.Empty
            };
            return builder.Uri.ToString();
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<InviteCopyResult> CopyInviteAsync(string roomCode, CancellationToken cancellationToken)
        {
            string invite = GetInviteText(roomCode);
            return string.IsNullOrEmpty(invite) ? UniTask.FromResult(InviteCopyResult.InviteUrlUnavailable) : CopyAsync(invite, cancellationToken);
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<InviteCopyResult> CopyRoomCodeAsync(string roomCode, CancellationToken cancellationToken) => CopyAsync(roomCode, cancellationToken);
        private async UniTask<InviteCopyResult> CopyAsync(string text, CancellationToken cancellationToken)
        {
            if (m_activeId != 0 || m_lifetime.IsCancellationRequested || cancellationToken.IsCancellationRequested)
            {
                return InviteCopyResult.Cancelled;
            }

            if (m_begin == null)
            {
                try
                {
                    GUIUtility.systemCopyBuffer = text;
                    return InviteCopyResult.Copied;
                }
                catch (Exception)
                {
                    return InviteCopyResult.Failed;
                }
            }

            int id = ++m_nextId;
            if (id <= 0)
            {
                m_nextId = 1;
                id = 1;
            }

            m_activeId = id;
            try
            {
                int result = m_begin(id, text);
                float deadline = Time.realtimeSinceStartup + 15f;
                while (result == 0 && !m_lifetime.IsCancellationRequested && !cancellationToken.IsCancellationRequested && Time.realtimeSinceStartup < deadline)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update);
                    result = m_poll(id);
                }

                if (m_lifetime.IsCancellationRequested || cancellationToken.IsCancellationRequested)
                {
                    return InviteCopyResult.Cancelled;
                }

                if (result == 0)
                {
                    return InviteCopyResult.TimedOut;
                }

                return result >= 1 && result <= 7 ? (InviteCopyResult)result : InviteCopyResult.Failed;
            }
            catch (Exception)
            {
                return InviteCopyResult.Failed;
            }
            finally
            {
                try
                {
                    m_cancel?.Invoke(id);
                }
                catch (Exception)
                {
                }

                m_activeId = 0;
            }
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            Application.deepLinkActivated -= OnDeepLink;
            m_lifetime.Cancel();
            if (m_activeId != 0)
            {
                m_cancel?.Invoke(m_activeId);
            }

            m_lifetime.Dispose();
            Received = null;
        }
    }
}
