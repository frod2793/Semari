using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using ExitGames.Client.Photon;
using Photon.Realtime;
using Semari.Adapters.Network.Photon;
using UnityEngine;

/// <summary>독립 클라이언트의 실서버 연결을 비식별 진단한다.</summary>
public static class VerifySemariPhotonLive
{
    [Serializable] public sealed class ClientResult { public bool connectQueued; public bool master; public bool joined; public string state; public string disconnectCause; public string responses = ""; public string debug = ""; public bool unsupportedPlugin; public bool disconnected; }
    [Serializable] public sealed class Attempt { public string mode; public bool roomCreated; public bool roomThree; public bool eventRoundTrip; public string error; public ClientResult[] clients = { new ClientResult(), new ClientResult(), new ClientResult() }; }
    [Serializable] public sealed class Result { public bool configLoaded; public string region = "kr"; public string protocol = "UDP"; public Attempt product; public Attempt minimal; }
    public static string Run()
    {
        var result = new Result();
        PhotonRoomConfig config;
        result.configLoaded = PhotonRoomConfig.TryLoad(out config);
        if (result.configLoaded)
        {
            result.product = RunAttempt(config, false);
            if (!result.product.roomCreated) result.minimal = RunAttempt(config, true);
        }
        string json = "{\"configLoaded\":" + (result.configLoaded ? "true" : "false") + ",\"region\":\"kr\",\"protocol\":\"UDP\",\"product\":" + SerializeAttempt(result.product) + ",\"minimal\":" + SerializeAttempt(result.minimal) + "}";
        File.WriteAllText("Temp/semari-photon-live-validation.json", json);
        return json;
    }
    public static string RunProductOnly()
    {
        PhotonRoomConfig config;
        bool loaded = PhotonRoomConfig.TryLoad(out config);
        string json = "{\"configLoaded\":" + (loaded ? "true" : "false") + ",\"product\":" + SerializeAttempt(loaded ? RunAttempt(config, false) : null) + "}";
        File.WriteAllText("Temp/semari-photon-product-followup.json", json);
        return json;
    }
    private static Attempt RunAttempt(PhotonRoomConfig config, bool minimal)
    {
        var result = new Attempt { mode = minimal ? "minimal" : "product" };
        var clients = new LoadBalancingClient[3];
        var received = new bool[3, 3];
        try
        {
            var createClient = typeof(PhotonRoomConfig).GetMethod("CreateClient", BindingFlags.NonPublic | BindingFlags.Instance);
            var createSettings = typeof(PhotonRoomConfig).GetMethod("CreateSettings", BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < clients.Length; i++)
            {
                int index = i;
                clients[i] = (LoadBalancingClient)createClient.Invoke(config, null);
                var settings = (AppSettings)createSettings.Invoke(config, null);
                string appId = settings.AppIdRealtime;
                clients[i].OpResponseReceived += response => { result.clients[index].responses += response.OperationCode + ":" + response.ReturnCode + ";"; if (response.ReturnCode != 0) { result.clients[index].unsupportedPlugin |= !string.IsNullOrEmpty(response.DebugMessage) && response.DebugMessage.IndexOf("Unsupported Plugin", StringComparison.OrdinalIgnoreCase) >= 0; result.clients[index].debug += SafeDebug(response.DebugMessage, appId) + ";"; } };
                clients[i].EventReceived += ev => { if (ev.Code == 190 && ev.CustomData is string && (string)ev.CustomData == "semari-diagnostic") for (int sender = 0; sender < 3; sender++) if (sender != index && clients[sender].LocalPlayer.ActorNumber == ev.Sender) received[index, sender] = true; };
                result.clients[i].connectQueued = clients[i].ConnectUsingSettings(settings);
            }
            Pump(clients, 20, () => { for (int i = 0; i < 3; i++) if (clients[i].State == ClientState.ConnectedToMasterServer) result.clients[i].master = true; return Array.TrueForAll(result.clients, x => x.master) || Array.TrueForAll(clients, x => x.State == ClientState.Disconnected || x.State == ClientState.ConnectedToMasterServer); });
            if (!Array.TrueForAll(result.clients, x => x.master)) result.error = "master_connection_failed";
            else
            {
                string room = "semari-diag-" + Guid.NewGuid().ToString("N");
                var options = minimal ? new RoomOptions { MaxPlayers = 3 } : (RoomOptions)typeof(PhotonRoomConfig).GetMethod("CreateRoomOptions", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { 1u });
                if (!clients[0].OpCreateRoom(new EnterRoomParams { RoomName = room, RoomOptions = options })) result.error = "create_not_queued";
                else
                {
                    Pump(clients, 15, () => clients[0].InRoom || clients[0].State == ClientState.Disconnected);
                    result.roomCreated = clients[0].InRoom;
                    if (!result.roomCreated) result.error = "create_failed_or_timeout";
                    else
                    {
                        clients[0].CurrentRoom.IsOpen = true;
                        Pump(clients, 1, () => false);
                        for (int i = 1; i < 3; i++)
                        {
                            if (!clients[i].OpJoinRoom(new EnterRoomParams { RoomName = room })) { result.error = "join_not_queued"; break; }
                            int index = i;
                            Pump(clients, 15, () => clients[index].InRoom || clients[index].State == ClientState.Disconnected);
                            if (!clients[i].InRoom) { result.error = "join_failed_or_timeout"; break; }
                        }
                        Pump(clients, 2, () => clients[0].CurrentRoom.PlayerCount == 3);
                        result.roomThree = clients[0].CurrentRoom.PlayerCount == 3 && clients[1].InRoom && clients[2].InRoom;
                        if (result.roomThree)
                        {
                            for (int i = 0; i < 3; i++) clients[i].OpRaiseEvent(190, "semari-diagnostic", new RaiseEventOptions { Receivers = ReceiverGroup.All }, SendOptions.SendReliable);
                            Pump(clients, 5, () => AllReceived(received));
                            result.eventRoundTrip = AllReceived(received);
                        }
                    }
                }
            }
        }
        catch (Exception e) { result.error = "exception:" + e.GetType().Name; }
        finally
        {
            for (int i = 0; i < 3; i++) if (clients[i] != null) { result.clients[i].joined = clients[i].InRoom; result.clients[i].state = clients[i].State.ToString(); result.clients[i].disconnectCause = clients[i].DisconnectedCause.ToString(); clients[i].Disconnect(); }
            Pump(clients, 5, () => Array.TrueForAll(clients, x => x == null || x.State == ClientState.Disconnected));
            for (int i = 0; i < 3; i++) result.clients[i].disconnected = clients[i] == null || clients[i].State == ClientState.Disconnected;
        }
        return result;
    }
    private static string SerializeAttempt(Attempt attempt)
    {
        if (attempt == null) return "null";
        string json = JsonUtility.ToJson(attempt).TrimEnd().TrimEnd('}');
        return json + ",\"clientResults\":[" + string.Join(",", Array.ConvertAll(attempt.clients, x => JsonUtility.ToJson(x))) + "]}";
    }
    private static bool AllReceived(bool[,] received) { for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != j && !received[i, j]) return false; return true; }
    private static string SafeDebug(string message, string appId)
    {
        if (string.IsNullOrEmpty(message)) return "empty";
        if (!string.IsNullOrEmpty(appId)) message = message.Replace(appId, " ");
        message = Regex.Replace(message, @"\b[0-9a-fA-F]{8}(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\b|\b[0-9a-fA-F]{32}\b|\S+://\S+|\b(?:\d{1,3}\.){3}\d{1,3}(?::\d+)?\b|\b\S+@\S+\b", " ");
        const string allowed = " unsupported fusion realtime photon plugin webhook webhooks error failed failure exception invalid missing required not found configured configuration disabled enabled server application app create room game request response timeout timed out connection connect authentication authorization unauthorized forbidden policy properties property custom type value key name mismatch does supported support no is was the a an for to of on in with and or returned code http status url endpoint call could unable reject rejected rejectedbyplugin pluginreportederror web service service unavailable bad internal operation cannot be null empty already exists expected actual version limit maximum max players ";
        var words = Regex.Matches(message.ToLowerInvariant(), @"[a-z]+");
        string safe = "";
        foreach (Match word in words) safe += allowed.Contains(" " + word.Value + " ") ? word.Value + " " : "[redacted] ";
        return safe.Trim();
    }
    private static void Pump(LoadBalancingClient[] clients, int seconds, Func<bool> done)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (timer.Elapsed.TotalSeconds < seconds) { foreach (var client in clients) if (client != null) client.Service(); if (done()) break; Thread.Sleep(10); }
    }
}



