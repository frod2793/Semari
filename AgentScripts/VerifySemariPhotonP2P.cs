using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Photon.Realtime;
using Semari.Adapters.Network.Photon;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using Semari.Adapters.P2P.Rtc.Native;
using Semari.Core.Ports;
using UnityEngine;

/// <summary>[기능]: 실제 Photon과 제품 RTC 경로의 3인 검증. [작성자]: 윤승종</summary>
public static class VerifySemariPhotonP2P
{
    [Serializable] private sealed class Result
    {
        public string scope = "product_photon_native_three";
        public string stage = "setup";
        public bool roomThree, fourNativePeers, payloadIdentity, cleanup, succeeded;
        public int readyEvents, activeBefore, activeAfter, retiredAfter, queueAfter, payloadMask;
        public bool queuesClosed, roomCountsThree, linksConnected;
        public string error;
        public string[] linkStatuses;
        public long elapsedMs;
    }
    public static async Task<string> Run()
    {
        var r = new Result(); var clock = Stopwatch.StartNew();
        var drivers = new NativeRtcDriver[3]; var hubs = new P2PLinkHub[3]; var sessions = new PhotonP2PSessionAdapter[3];
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(65));
        try
        {
            for (int i = 0; i < 3; i++)
            {
                drivers[i] = new NativeRtcDriver(); hubs[i] = new P2PLinkHub(drivers[i], () => clock.Elapsed.TotalSeconds);
                hubs[i].PeerReady += _ => r.readyEvents++;
                sessions[i] = new PhotonP2PSessionAdapter(hubs[i], clock: () => clock.Elapsed.TotalSeconds);
            }
            string room = "semari-p2p-" + Guid.NewGuid().ToString("N");
            r.stage = "host";
            var start = sessions[0].StartHostAsync(room, timeout.Token).AsTask();
            await PumpUntil(() => start.IsCompleted, sessions, hubs, timeout.Token);
            Require(await start == SessionResult.Success);
            r.stage = "clients";
            for (int i = 1; i < 3; i++)
            {
                start = sessions[i].StartClientAsync(room, timeout.Token).AsTask();
                await PumpUntil(() => start.IsCompleted, sessions, hubs, timeout.Token);
                Require(await start == SessionResult.Success);
            }
            r.roomThree = sessions[0].LocalPlayerId > 0 && sessions[1].LocalPlayerId > 0 && sessions[2].LocalPlayerId > 0 &&
                sessions[0].LocalPlayerId != sessions[1].LocalPlayerId && sessions[0].LocalPlayerId != sessions[2].LocalPlayerId && sessions[1].LocalPlayerId != sessions[2].LocalPlayerId;
            Require(r.roomThree);
            r.roomCountsThree = true;
            foreach (var session in sessions) { var client = GetClient(session); r.roomCountsThree &= client != null && client.InRoom && client.CurrentRoom.PlayerCount == 3; }
            Require(r.roomCountsThree);
            r.stage = "rtc_ready";
            await PumpUntil(() => r.readyEvents >= 4, sessions, hubs, timeout.Token);
            foreach (var d in drivers) r.activeBefore += d.ActivePeerCount;
            r.fourNativePeers = r.activeBefore == 4;
            Require(r.fourNativePeers);
            r.linkStatuses = new[] { hubs[0].GetLinkStatus(sessions[1].LocalPlayerId).ToString(), hubs[0].GetLinkStatus(sessions[2].LocalPlayerId).ToString(), hubs[1].GetLinkStatus(sessions[0].LocalPlayerId).ToString(), hubs[2].GetLinkStatus(sessions[0].LocalPlayerId).ToString() };
            r.linksConnected = Array.TrueForAll(r.linkStatuses, x => x == "Connected" || x == "Direct" || x == "Relayed");
            Require(r.linksConnected);
            r.stage = "payload";
            int[] actors = { sessions[0].LocalPlayerId, sessions[1].LocalPlayerId, sessions[2].LocalPlayerId };
            for (int i = 0; i < 3; i++)
            {
                var barrier = hubs[i].Barrier;
                barrier.SetActors(actors[0], actors[1], actors[2]);
                Require(barrier.TryBeginHostLevelLoad(1, false, clock.Elapsed.TotalSeconds, out ushort generation, out _) == TransitionAcceptStatus.AcceptedNew && generation == 1);
                foreach (int actor in actors) Require(barrier.RecordSceneReady(actor, 1, BarrierSceneKind.Level));
                Require(barrier.TryCommitLevelBegin(1) == TransitionAcceptStatus.AcceptedNew);
                hubs[i].SetLevelPhase(LevelPhase.Playing);
                int receiver = i;
                hubs[i].MessageReceived += (from, channel, bytes) =>
                {
                    for (int sender = 0; sender < 3; sender++)
                    {
                        if (actors[sender] != from || sender == receiver || (sender != 0 && receiver != 0)) continue;
                        int edge = receiver == 0 ? sender - 1 : receiver + 1;
                        WireMessageType type = sender == 0 ? (channel == WireChannel.Ctrl ? WireMessageType.LobbySnapshot : WireMessageType.Snapshot) : (channel == WireChannel.Ctrl ? WireMessageType.LobbySelect : WireMessageType.Input);
                        byte[] expected = Packet(type, sender, channel);
                        if (bytes.Length != expected.Length || bytes[1] != expected[1]) continue;
                        bool match = true;
                        for (int n = 10; n < bytes.Length; n++) if (bytes[n] != expected[n]) match = false;
                        if (match) r.payloadMask |= 1 << (edge * 2 + (int)channel);
                    }
                };
            }
            for (int client = 1; client < 3; client++)
                for (int ch = 0; ch < 2; ch++)
                {
                    var channel = (WireChannel)ch;
                    Require(hubs[0].Send(actors[client], channel, Packet(ch == 0 ? WireMessageType.LobbySnapshot : WireMessageType.Snapshot, 0, channel)));
                    Require(hubs[client].Send(actors[0], channel, Packet(ch == 0 ? WireMessageType.LobbySelect : WireMessageType.Input, client, channel)));
                }
            await PumpUntil(() => r.payloadMask == 255, sessions, hubs, timeout.Token);
            r.payloadIdentity = r.payloadMask == 255;
            r.stage = "complete";
        }
        catch (Exception e) { r.error = e.GetType().Name; }
        finally
        {
            r.stage = r.error == null ? r.stage : r.stage + "_failed";
            try
            {
                using var close = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                for (int i = 2; i >= 0; i--)
                {
                    if (sessions[i] == null) continue;
                    var stop = sessions[i].ShutdownAsync().AsTask();
                    await PumpUntil(() => stop.IsCompleted, sessions, hubs, close.Token);
                    await stop;
                }
            }
            catch (Exception e) { if (r.error == null) r.error = "shutdown_" + e.GetType().Name; }
            for (int i = 2; i >= 0; i--) { try { sessions[i]?.Dispose(); } catch { r.error = "session_dispose"; } try { hubs[i]?.Dispose(); } catch { r.error = "hub_dispose"; } try { drivers[i]?.Dispose(); } catch { r.error = "driver_dispose"; } }
            r.queuesClosed = true;
            foreach (var d in drivers) if (d != null) { r.activeAfter += d.ActivePeerCount; r.retiredAfter += d.PendingRetiredHandleCount; r.queueAfter += d.EventQueue.Count; r.queuesClosed &= d.EventQueue.IsClosed; }
            r.cleanup = r.activeAfter == 0 && r.retiredAfter == 0 && r.queueAfter == 0 && r.queuesClosed;
            r.succeeded = r.roomThree && r.fourNativePeers && r.payloadIdentity && r.cleanup && r.error == null;
            r.elapsedMs = clock.ElapsedMilliseconds;
            File.WriteAllText("Temp/semari-photon-p2p-validation.json", JsonUtility.ToJson(r, true));
        }
        return JsonUtility.ToJson(r);
    }
    private static async Task PumpUntil(Func<bool> done, PhotonP2PSessionAdapter[] sessions, P2PLinkHub[] hubs, CancellationToken ct)
    {
        var deadlines = typeof(PhotonP2PSessionAdapter).GetMethod("CheckDeadlines", BindingFlags.Instance | BindingFlags.NonPublic);
        while (!done())
        {
            ct.ThrowIfCancellationRequested();
            for (int i = 0; i < sessions.Length; i++)
            {
                if (sessions[i] == null) continue;
                GetClient(sessions[i])?.Service();
                hubs[i].Poll();
                deadlines.Invoke(sessions[i], null);
            }
            await Task.Delay(10, ct);
        }
    }
    private static LoadBalancingClient GetClient(PhotonP2PSessionAdapter session) => (LoadBalancingClient)typeof(PhotonP2PSessionAdapter).GetField("m_client", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);
    private static byte[] Packet(WireMessageType type, int sender, WireChannel channel)
    {
        int length = type == WireMessageType.LobbySnapshot ? 38 : type == WireMessageType.LobbySelect ? 12 : type == WireMessageType.Snapshot ? 15 : 38;
        byte[] bytes = new byte[length];
        new WireHeader(type, 0, channel == WireChannel.State ? (ushort)1 : (ushort)0, 0).TryWrite(bytes);
        if (type == WireMessageType.Input) bytes[10] = 1;
        else if (type == WireMessageType.Snapshot) bytes[10] = 42;
        else bytes[10] = (byte)(30 + sender);
        if (type == WireMessageType.LobbySelect) bytes[11] = (byte)(80 + sender);
        if (type == WireMessageType.Input) bytes[37] = (byte)(80 + sender);
        return bytes;
    }
    private static void Require(bool condition) { if (!condition) throw new InvalidOperationException(); }
}
