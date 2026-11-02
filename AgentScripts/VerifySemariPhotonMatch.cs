using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using ExitGames.Client.Photon;
using Photon.Realtime;
using Semari.Adapters.Network.Photon;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Rtc.Native;
using Semari.Core.Ports;
using UnityEngine;

/// <summary>[기능]: 정확한 프로젝트의 실제 Photon 두 피어와 제품 어댑터를 별도 관측한다. [작성자]: 윤승종</summary>
public static class VerifySemariPhotonMatch
{
    /// <summary>[기능]: 식별자·자격 값 없이 수행 단계와 정리 결과만 반환한다. [작성자]: 윤승종</summary>
    [Serializable]
    private sealed class Result
    {
        public string scope;
        public string stage = "설정";
        public bool succeeded;
        public bool authenticated;
        public bool created;
        public bool joined;
        public bool left;
        public bool cleaned;
        public string error;
        public string hostState;
        public string guestState;
        public string hostDisconnectCause;
        public string guestDisconnectCause;
        public int hostOperationCode;
        public int guestOperationCode;
        public int hostReturnCode;
        public int guestReturnCode;
        public string hostReason;
        public string guestReason;
        public long elapsedMs;
    }

    /// <summary>[기능]: 네트워크 없이 포함 자산과 실제 설정·SDK 생성 경로를 확인한다. [작성자]: 윤승종</summary>
    public static string DryRun()
    {
        TextAsset bundled = Resources.Load<TextAsset>("SemariPhotonConfig");
        Require(bundled != null && PhotonRoomConfig.TryParse(bundled.text, out _), "포함 설정 확인 실패");
        Require(PhotonRoomConfig.TryLoad(out PhotonRoomConfig config), "실제 설정 확인 실패");
        Require(CreateClient(config) != null && CreateSettings(config) != null, "SDK 생성 경로 확인 실패");
        const string secret = "fake-sensitive-value";
        string masked = MaskServerReason("원인 " + secret + " 00000000-0000-0000-0000-000000000001 token='fake-token'; AUTH Bearer fake-auth", secret);
        Require(!masked.Contains(secret) && !masked.Contains("00000000") && !masked.Contains("fake-token") && !masked.Contains("fake-auth"), "진단 값 가림 확인 실패");
        return "{\"scope\":\"설정·SDK 생성 경로\",\"succeeded\":true,\"network\":\"not_run\"}";
    }

    /// <summary>[기능]: 실제 SDK 인증·비공개 TTL0 임시 방 생성·코드 참가·퇴장을 80초 안에 관측한다. [작성자]: 윤승종</summary>
    public static async Task<string> Run()
    {
        var result = new Result { scope = "실제 SDK 두 피어" };
        var clock = Stopwatch.StartNew();
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        LoadBalancingClient host = null, guest = null;
        string room = null, appId = null;
        Action<OperationResponse> hostResponse = response =>
        {
            if (response.ReturnCode != 0)
            {
                result.hostOperationCode = response.OperationCode; result.hostReturnCode = response.ReturnCode;
                if (response.OperationCode == OperationCode.CreateGame || response.OperationCode == OperationCode.JoinGame)
                { result.hostReason = MaskServerReason(response.DebugMessage, appId, room, host?.UserId, guest?.UserId); }
            }
        };
        Action<OperationResponse> guestResponse = response =>
        {
            if (response.ReturnCode != 0)
            {
                result.guestOperationCode = response.OperationCode; result.guestReturnCode = response.ReturnCode;
                if (response.OperationCode == OperationCode.CreateGame || response.OperationCode == OperationCode.JoinGame)
                { result.guestReason = MaskServerReason(response.DebugMessage, appId, room, host?.UserId, guest?.UserId); }
            }
        };
        try
        {
            Require(PhotonRoomConfig.TryLoad(out PhotonRoomConfig config), "실제 설정 확인 실패");
            host = CreateClient(config); guest = CreateClient(config);
            appId = CreateSettings(config).AppIdRealtime;
            host.OpResponseReceived += hostResponse; guest.OpResponseReceived += guestResponse;
            room = "semari-smoke-" + Guid.NewGuid().ToString("N");
            result.stage = "인증";
            Require(host.ConnectUsingSettings(CreateSettings(config)) && guest.ConnectUsingSettings(CreateSettings(config)), "연결 요청 실패");
            await WaitFor(() => host.State == ClientState.ConnectedToMasterServer && guest.State == ClientState.ConnectedToMasterServer, host, guest, result, lifetime.Token);
            result.authenticated = true; result.stage = "생성";
            var options = (RoomOptions)typeof(PhotonRoomConfig).GetMethod("CreateRoomOptions", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { 1u });
            options.IsOpen = true;
            // 공식 SDK의 null=검사 생략과 빈 배열=플러그인 없음 기대를 분리하는 진단 요청이다.
            options.Plugins = Array.Empty<string>();
            Require(host.OpCreateRoom(new EnterRoomParams { RoomName = room, RoomOptions = options }), "생성 요청 실패");
            await WaitFor(() => host.InRoom, host, guest, result, lifetime.Token);
            result.created = true; result.stage = "코드 참가";
            Require(guest.OpJoinRoom(new EnterRoomParams { RoomName = room }), "참가 요청 실패");
            await WaitFor(() => guest.InRoom && host.CurrentRoom.PlayerCount == 2 && guest.CurrentRoom.PlayerCount == 2, host, guest, result, lifetime.Token);
            Require(host.CurrentRoom.Name == room && guest.CurrentRoom.Name == room, "임시 방 일치 확인 실패");
            result.joined = true; result.stage = "퇴장";
            Require(guest.OpLeaveRoom(false), "참가자 퇴장 요청 실패");
            await WaitFor(() => !guest.InRoom && host.CurrentRoom.PlayerCount == 1, host, guest, result, lifetime.Token);
            Require(host.OpLeaveRoom(false), "호스트 퇴장 요청 실패");
            await WaitFor(() => !host.InRoom, host, guest, result, lifetime.Token);
            result.left = true; result.succeeded = true; result.stage = "완료";
        }
        catch (Exception error) { result.error = error.GetType().Name; }
        finally
        {
            ObserveClients(result, host, guest);
            if (host != null) { host.OpResponseReceived -= hostResponse; }
            if (guest != null) { guest.OpResponseReceived -= guestResponse; }
            result.cleaned = await Disconnect(host, guest);
            result.succeeded &= result.cleaned;
            result.elapsedMs = clock.ElapsedMilliseconds;
        }
        return JsonUtility.ToJson(result);
    }

    /// <summary>[기능]: 실제 제품 Host/Client와 NativeRtcDriver 연결·종료를 85초 안에 별도로 관측한다. [작성자]: 윤승종</summary>
    public static async Task<string> Product()
    {
        var result = new Result { scope = "제품 어댑터·Native RTC 두 피어" };
        var clock = Stopwatch.StartNew();
        using var lifetime = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        PhotonP2PSessionAdapter host = null, guest = null;
        P2PLinkHub hostHub = null, guestHub = null;
        try
        {
            Require(PhotonRoomConfig.TryLoad(out _), "실제 설정 확인 실패");
            hostHub = new P2PLinkHub(new NativeRtcDriver(), () => clock.Elapsed.TotalSeconds);
            guestHub = new P2PLinkHub(new NativeRtcDriver(), () => clock.Elapsed.TotalSeconds);
            host = new PhotonP2PSessionAdapter(hostHub, clock: () => clock.Elapsed.TotalSeconds);
            guest = new PhotonP2PSessionAdapter(guestHub, clock: () => clock.Elapsed.TotalSeconds);
            string room = "semari-product-smoke-" + Guid.NewGuid().ToString("N");
            result.stage = "제품 호스트 시작";
            Require(await host.StartHostAsync(room, lifetime.Token) == SessionResult.Success, "제품 호스트 시작 실패");
            result.authenticated = true; result.created = true; result.stage = "제품 코드 참가·RTC 준비";
            Require(await guest.StartClientAsync(room, lifetime.Token) == SessionResult.Success, "제품 참가 실패");
            Require(host.LocalPlayerId > 0 && guest.LocalPlayerId > 0 && host.LocalPlayerId != guest.LocalPlayerId, "서로 다른 실제 actor 확인 실패");
            result.joined = true; result.stage = "제품 종료";
            await guest.ShutdownAsync().AttachExternalCancellation(lifetime.Token);
            await host.ShutdownAsync().AttachExternalCancellation(lifetime.Token);
            Require(host.LocalPlayerId == 0 && guest.LocalPlayerId == 0 && hostHub.LocalActor == 0 && guestHub.LocalActor == 0, "제품 종료 상태 확인 실패");
            result.left = true; result.succeeded = true; result.stage = "완료";
        }
        catch (Exception error) { result.error = error.GetType().Name; }
        finally
        {
            ObserveClients(result, GetClient(host), GetClient(guest));
            // Dispose는 제품의 연결·구독·세션 수명·Hub/Native 드라이버를 함께 정리한다.
            try { guest?.Dispose(); }
            finally
            {
                try { host?.Dispose(); }
                finally { guestHub?.Dispose(); hostHub?.Dispose(); }
            }
            result.cleaned = true;
            result.elapsedMs = clock.ElapsedMilliseconds;
        }
        return JsonUtility.ToJson(result);
    }

    /// <summary>[기능]: 내부 제품 factory를 그대로 호출하여 프로토콜 선택을 보존한다. [작성자]: 윤승종</summary>
    private static LoadBalancingClient CreateClient(PhotonRoomConfig config)
        => (LoadBalancingClient)typeof(PhotonRoomConfig).GetMethod("CreateClient", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(config, null);

    /// <summary>[기능]: 내부 제품 설정 factory를 그대로 호출하고 값을 출력하지 않는다. [작성자]: 윤승종</summary>
    private static AppSettings CreateSettings(PhotonRoomConfig config)
        => (AppSettings)typeof(PhotonRoomConfig).GetMethod("CreateSettings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(config, null);

    /// <summary>[기능]: 실패 시점의 실제 제품 SDK 상태만 읽고 식별자는 접근하지 않는다. [작성자]: 윤승종</summary>
    private static LoadBalancingClient GetClient(PhotonP2PSessionAdapter session)
        => session == null ? null : (LoadBalancingClient)typeof(PhotonP2PSessionAdapter).GetField("m_client", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);

    /// <summary>[기능]: 비밀값과 서버 메시지 없이 상태·종료 원인 열거형만 기록한다. [작성자]: 윤승종</summary>
    private static void ObserveClients(Result result, LoadBalancingClient host, LoadBalancingClient guest)
    {
        result.hostState = host?.State.ToString(); result.guestState = guest?.State.ToString();
        result.hostDisconnectCause = host?.DisconnectedCause.ToString(); result.guestDisconnectCause = guest?.DisconnectedCause.ToString();
    }

    /// <summary>[기능]: 생성·참가 오류 사유에서 알려진 식별자·GUID·자격 필드 값을 제거한다. [작성자]: 윤승종</summary>
    private static string MaskServerReason(string message, params string[] identifiers)
    {
        if (string.IsNullOrEmpty(message)) { return null; }
        if (message.Length > 4096) { return "서버 사유 길이 초과"; }
        foreach (string identifier in identifiers)
        {
            if (!string.IsNullOrEmpty(identifier)) { message = message.Replace(identifier, "[가림]"); }
        }
        message = Regex.Replace(message, @"\b(?:[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9a-f]{32})\b", "[가림]", RegexOptions.IgnoreCase);
        message = Regex.Replace(message, @"\b(?:token|auth\w*|secret|password|credential|userId|roomName|appId)\b[""']?\s*(?:[:=]\s*|\s+)(?:""[^""]*""|'[^']*'|[^,;\r\n}]+)", "[자격 값 가림]", RegexOptions.IgnoreCase);
        message = message.Replace('\r', ' ').Replace('\n', ' ');
        return message.Length > 512 ? message.Substring(0, 512) : message;
    }

    /// <summary>[기능]: SDK Service를 펌프하며 호출 수명의 취소를 준수한다. [작성자]: 윤승종</summary>
    private static async Task WaitFor(Func<bool> condition, LoadBalancingClient host, LoadBalancingClient guest, Result result, CancellationToken ct)
    {
        while (!condition())
        {
            ct.ThrowIfCancellationRequested();
            host.Service(); guest.Service();
            Require(result.hostReturnCode == 0 && result.guestReturnCode == 0, "SDK 요청 응답 실패");
            Require(host.State != ClientState.Disconnected && guest.State != ClientState.Disconnected, "SDK 연결 종료");
            await Task.Delay(10, ct);
        }
    }

    /// <summary>[기능]: 예외·취소 시에도 두 SDK 연결을 종료하고 최대 5초 동안 종료를 확인한다. [작성자]: 윤승종</summary>
    private static async Task<bool> Disconnect(LoadBalancingClient host, LoadBalancingClient guest)
    {
        try { host?.Disconnect(); }
        finally { guest?.Disconnect(); }
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 5)
        {
            host?.Service(); guest?.Service();
            if ((host == null || host.State == ClientState.Disconnected || host.State == ClientState.PeerCreated) &&
                (guest == null || guest.State == ClientState.Disconnected || guest.State == ClientState.PeerCreated)) { return true; }
            await Task.Delay(10);
        }
        return false;
    }

    /// <summary>[기능]: 외부 값 없이 검증 실패를 발생시킨다. [작성자]: 윤승종</summary>
    private static void Require(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
