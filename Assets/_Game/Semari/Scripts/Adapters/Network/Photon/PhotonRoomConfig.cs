using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Photon.Realtime;
using ExitGames.Client.Photon;
using UnityEngine;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Semari.Adapters.Network.Photon
{
    /// <summary>
    /// [기능]: 명시 개발 설정·기본 포함 Realtime 설정과 엄격한 방 속성 코덱을 소유한다. Fusion 설정 자산은 읽지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PhotonRoomConfig
    {
        public const string Version = "semari-ui-261105-v1";
        public const uint CompatibilityId = 0x26110501;
        private readonly string m_appIdRealtime;
        public string AppVersion => Version;
        public string FixedRegion => "kr";

        /// <summary>[기능]: Realtime 개발 AppId의 JSON 필드다. [작성자]: 윤승종</summary>
        [Serializable]
        private sealed class PhotonSettings { public string appIdRealtime = null; }
        /// <summary>[기능]: 로컬 및 브라우저 설정 봉투다. [작성자]: 윤승종</summary>
        [Serializable]
        private sealed class DevelopmentSettings { public string appIdRealtime = null; public PhotonSettings photon = null; }

        /// <summary>[기능]: 검증된 개발 AppId만 보관한다. [작성자]: 윤승종</summary>
        private PhotonRoomConfig(string appIdRealtime) { m_appIdRealtime = appIdRealtime; }

        /// <summary>[기능]: 로컬 JSON 또는 WebGL photon 객체를 검사한다. 값은 로그에 쓰지 않는다. [작성자]: 윤승종</summary>
        public static bool TryParse(string json, out PhotonRoomConfig config)
        {
            config = null;
            if (string.IsNullOrWhiteSpace(json) || json.Length > 16384 ||
                !json.TrimStart().StartsWith("{", StringComparison.Ordinal)) { return false; }
            try
            {
                var settings = JsonUtility.FromJson<DevelopmentSettings>(json);
                string appId = settings?.photon?.appIdRealtime ?? settings?.appIdRealtime;
                if (!Guid.TryParse(appId, out Guid id) || id == Guid.Empty) { return false; }
                config = new PhotonRoomConfig(appId);
                return true;
            }
            catch { return false; }
        }

        /// <summary>[기능]: 명시 설정을 우선 검증하고 입력이 없을 때만 기본 포함 설정을 읽는다. [작성자]: 윤승종</summary>
        public static bool TryLoad(out PhotonRoomConfig config, string explicitFile = null)
        {
            config = null;
            try
            {
                string json = ReadDevelopmentText("photon-dev.json", "--semari-photon-config", explicitFile, out bool hasSource);
                if (!hasSource)
                {
                    TextAsset bundled = Resources.Load<TextAsset>("SemariPhotonConfig");
                    if (bundled != null) { json = bundled.text; }
                }
                if (TryParse(json, out config)) { return true; }
            }
            catch { }
            Debug.LogWarning("[PhotonRoomConfig] 개발 연결 설정이 없거나 올바르지 않습니다.");
            return false;
        }

        /// <summary>[기능]: 신규 독립 Realtime 클라이언트에 코드 설정만 주입한다. [작성자]: 윤승종</summary>
        internal LoadBalancingClient CreateClient()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var protocol = ConnectionProtocol.WebSocketSecure;
#else
            var protocol = ConnectionProtocol.Udp;
#endif
            return new LoadBalancingClient(protocol) { ClientType = ClientAppType.Realtime };
        }

        /// <summary>[기능]: 자산을 복사하지 않고 Realtime 전용 AppSettings를 새로 만든다. [작성자]: 윤승종</summary>
        internal AppSettings CreateSettings()
        {
            return new AppSettings
            {
                AppIdRealtime = m_appIdRealtime, AppVersion = Version, FixedRegion = FixedRegion,
#if UNITY_WEBGL && !UNITY_EDITOR
                Protocol = ConnectionProtocol.WebSocketSecure, EnableProtocolFallback = false,
#else
                Protocol = ConnectionProtocol.Udp,
#endif
                NetworkLogging = DebugLevel.OFF
            };
        }

        /// <summary>[기능]: CAS 신규 키 생성 없이 hs=0/ph=0 자리표시와 int epoch 비트를 기록한다. [작성자]: 윤승종</summary>
        public static Dictionary<string, object> CreateProperties(uint epoch)
        {
            if (epoch == 0) { throw new ArgumentOutOfRangeException(nameof(epoch)); }
            return new Dictionary<string, object> { { "v", Version }, { "ep", unchecked((int)epoch) }, { "hs", 0 }, { "ph", 0 } };
        }

        /// <summary>[기능]: 숫자 int 타입과 불변 호환 ID를 엄격하게 검사한다. [작성자]: 윤승종</summary>
        public static bool TryDecodeProperties(object version, object epoch, object host, object phase,
            out uint ep, out int hs, out int ph)
        {
            ep = 0; hs = 0; ph = 0;
            if (!(version is string v) || v != Version || !(epoch is int e) || e == 0 ||
                !(host is int h) || h <= 0 || !(phase is int p) || p < 0 || p > 2) { return false; }
            ep = unchecked((uint)e); hs = h; ph = p;
            return true;
        }

        /// <summary>[기능]: 호스트 확정 전 닫힌 3인/TTL0 방 생성 옵션을 만든다. [작성자]: 윤승종</summary>
        internal static RoomOptions CreateRoomOptions(uint epoch)
        {
            var properties = new Hashtable();
            foreach (var entry in CreateProperties(epoch)) { properties[entry.Key] = entry.Value; }
            return new RoomOptions { MaxPlayers = 3, IsVisible = false, IsOpen = false, PlayerTtl = 0,
                EmptyRoomTtl = 0, CleanupCacheOnLeave = true, PublishUserId = false,
                BroadcastPropsChangeToAll = true, CustomRoomProperties = properties };
        }

        /// <summary>[기능]: 파일/명시 실행 경로 또는 전용 WebGL 브리지에서만 개발 JSON을 읽는다. [작성자]: 윤승종</summary>
        internal static string ReadDevelopmentText(string fileName, string argumentName, string explicitFile)
            => ReadDevelopmentText(fileName, argumentName, explicitFile, out _);

        /// <summary>[기능]: 입력 부재와 잘못된 명시 입력을 구분하며 저장소 밖 파일 경계를 보존한다. [작성자]: 윤승종</summary>
        private static string ReadDevelopmentText(string fileName, string argumentName, string explicitFile, out bool hasSource)
        {
            hasSource = explicitFile != null;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (hasSource) { return null; }
            byte[] bytes = new byte[16384];
            GCHandle handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                int length = SemariDevConfig_Read(handle.AddrOfPinnedObject(), bytes.Length);
                hasSource = length != 0;
                return length > 0 && length <= bytes.Length ? Encoding.UTF8.GetString(bytes, 0, length) : null;
            }
            finally { Array.Clear(bytes, 0, bytes.Length); handle.Free(); }
#else
            string path = explicitFile;
            if (path == null)
            {
                string[] arguments = Environment.GetCommandLineArgs();
                for (int i = 0; i < arguments.Length; i++)
                {
                    if (arguments[i] == argumentName) { hasSource = true; path = i + 1 < arguments.Length ? arguments[i + 1] : ""; break; }
                }
            }
            if (path == null) { path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".semari", fileName); }
            path = Path.GetFullPath(path);
            hasSource = hasSource || File.Exists(path) || Directory.Exists(path);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..")) + Path.DirectorySeparatorChar;
            if (path.StartsWith(projectRoot, StringComparison.Ordinal) || !File.Exists(path) || new FileInfo(path).Length > 16384) { return null; }
            return File.ReadAllText(path);
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>[기능]: 페이지가 응답 시 주입한 개발 JSON만 복사한다. [작성자]: 윤승종</summary>
        [DllImport("__Internal")]
        private static extern int SemariDevConfig_Read(IntPtr buffer, int capacity);
#endif
    }
}
