using System;

namespace Semari.Core.Domain
{
    public enum RoomEntryKind
    {
        Invalid = 0,
        Create = 1,
        Join = 2
    }

    /// <summary>[기능]: 앱 진입 주소와 인자에서 방 입장 요청을 판별한다. [작성자]: 윤승종</summary>
    public readonly struct RoomEntryRequest
    {
        public RoomEntryKind Kind { get; }
        public string RoomCode { get; }

        private RoomEntryRequest(RoomEntryKind kind, string roomCode)
        {
            Kind = kind;
            RoomCode = roomCode;
        }

        /// <summary>[기능]: 유효한 주소 또는 인자로부터 생성이나 참가를 결정한다. [작성자]: 윤승종</summary>
        public static bool TryParse(string url, string[] args, out RoomEntryRequest request)
        {
            request = default;
            string argumentCode = null;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] != "--room-code")
                    {
                        continue;
                    }

                    if (argumentCode != null || i + 1 >= args.Length)
                    {
                        return false;
                    }

                    argumentCode = args[++i];
                    if (!TryCode(argumentCode, out argumentCode))
                    {
                        return false;
                    }
                }
            }

            string urlCode = null;
            if (!string.IsNullOrEmpty(url))
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || string.IsNullOrEmpty(uri.Host))
                {
                    return false;
                }

                string query = uri.Query;
                if (query.Length > 1)
                {
                    foreach (string pair in query.Substring(1).Split('&'))
                    {
                        int equals = pair.IndexOf('=');
                        string key = equals < 0 ? pair : pair.Substring(0, equals);
                        if (key.IndexOf('%') >= 0 || key.IndexOf('+') >= 0)
                        {
                            return false;
                        }

                        if (key != "room")
                        {
                            continue;
                        }

                        if (urlCode != null || equals < 0 || !TryCode(pair.Substring(equals + 1), out urlCode))
                        {
                            return false;
                        }
                    }
                }
            }

            string code = urlCode ?? argumentCode;
            request = new RoomEntryRequest(code == null ? RoomEntryKind.Create : RoomEntryKind.Join, code ?? string.Empty);
            return true;
        }

        private static bool TryCode(string input, out string code)
        {
            code = null;
            if (string.IsNullOrEmpty(input) || input.Length > 6)
            {
                return false;
            }

            string value = input.ToUpperInvariant();
            foreach (char c in value)
            {
                if (!((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')))
                {
                    return false;
                }
            }

            code = value;
            return true;
        }
    }
}
