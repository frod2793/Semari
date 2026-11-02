using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Rtc.Native;

/// <summary>[기능]: Windows 네이티브 연결 진단. [작성자]: 윤승종</summary>
public static class VerifySemariWindowsRuntime
{
    /// <summary>[기능]: 네이티브 선택 후보 쌍을 조회한다. [작성자]: 윤승종</summary>
    [DllImport("datachannel", CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
    private static extern int rtcGetSelectedCandidatePair(int pc, [Out] byte[] local, int localSize, [Out] byte[] remote, int remoteSize);
    /// <summary>[기능]: 진단 피어의 연결 상태를 보관한다. [작성자]: 윤승종</summary>
    private sealed class Endpoint { public NativeRtcDriver Driver; public int Peer; public int Other; public bool Remote; public bool Connected; public int Open; public int Received; public List<RtcEvent> Pending = new List<RtcEvent>(); }
    /// <summary>[기능]: 드라이버의 네이티브 피어 ID 조회. [작성자]: 윤승종</summary>
    private static int NativeId(Endpoint e) {
        var peers = (IDictionary)typeof(NativeRtcDriver).GetField("m_peers", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(e.Driver);
        object context = peers[e.Peer];
        return (int)context.GetType().GetField("NativePcId", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(context);
    }
    // Only lengths, grammar markers and type are reported; never output candidate addresses or credentials.
    /// <summary>[기능]: 후보 형식만 비식별화하여 출력. [작성자]: 윤승종</summary>
    private static string Shape(byte[] data) {
        int nul = Array.IndexOf(data, (byte)0); if (nul < 0) return "unterminated";
        string value = Encoding.ASCII.GetString(data, 0, nul);
        string[] t = value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        string typ = "missing"; for (int i = 0; i + 1 < t.Length; i++) if (t[i] == "typ") typ = t[i + 1];
        if (typ != "host" && typ != "srflx" && typ != "prflx" && typ != "relay") typ = "other_or_missing";
        return "length=" + nul + ",tokens=" + t.Length + ",prefix=" + (value.StartsWith("candidate:") ? "candidate" : value.StartsWith("a=candidate:") ? "a=candidate" : "other") + ",foundation_length=" + (t.Length > 0 ? t[0].Length : 0) + ",extension_odd=" + (t.Length >= 8 && (t.Length - 8) % 2 != 0) + ",type=" + typ + ",trailing_cr=" + value.EndsWith("\r") + ",trailing_lf=" + value.EndsWith("\n");
    }
    /// <summary>[기능]: 세 로컬 엔드포인트와 종료 상태를 진단. [작성자]: 윤승종</summary>
    public static async Task<string> Run() {
        var result = new StringBuilder("scope=local_three_endpoints;photon_live_lobby=not_run;turn_relay=not_run\n");
        var drivers = new[] { new NativeRtcDriver(), new NativeRtcDriver(), new NativeRtcDriver() };
        var es = new[] { new Endpoint {Driver=drivers[0],Other=1}, new Endpoint {Driver=drivers[1],Other=0}, new Endpoint {Driver=drivers[0],Other=3}, new Endpoint {Driver=drivers[2],Other=2} };
        byte[] buffer = new byte[16384]; var clock = Stopwatch.StartNew(); bool sent = false; string failure = null;
        try {
            var config = new RtcPeerConfig(Array.Empty<RtcIceServer>());
            for (int i=0;i<4;i++) { es[i].Peer=es[i].Driver.CreatePeer(in config); if(es[i].Peer<=0) throw new Exception("create peer " + i); }
            es[0].Driver.CreateOffer(es[0].Peer); es[2].Driver.CreateOffer(es[2].Peer);
            while(clock.Elapsed.TotalSeconds<20) {
                for(int d=0;d<3;d++) while(drivers[d].TryPollEvent(out RtcEvent ev, buffer)) {
                    int i=-1; for(int j=0;j<4;j++) if(es[j].Driver==drivers[d] && es[j].Peer==ev.Peer) { i=j; break; }
                    if(i<0) continue; var from=es[i]; var to=es[from.Other];
                    switch(ev.Kind) {
                        case RtcEventKind.LocalOffer: case RtcEventKind.LocalAnswer:
                            to.Driver.SetRemoteDescription(to.Peer, ev.Kind==RtcEventKind.LocalOffer ? RtcSdpKind.Offer : RtcSdpKind.Answer, ev.Sdp); to.Remote=true;
                            foreach(var c in to.Pending) to.Driver.AddRemoteCandidate(to.Peer,c.Candidate,c.Mid); to.Pending.Clear();
                            if(ev.Kind==RtcEventKind.LocalOffer) to.Driver.CreateAnswer(to.Peer); break;
                        case RtcEventKind.LocalCandidate:
                            if(to.Remote) to.Driver.AddRemoteCandidate(to.Peer,ev.Candidate,ev.Mid); else to.Pending.Add(ev); break;
                        case RtcEventKind.ChannelOpen: from.Open |= 1 << ev.Channel; break;
                        case RtcEventKind.PeerState: if(ev.PeerState==RtcPeerState.Connected) from.Connected=true; if(ev.PeerState==RtcPeerState.Failed) failure="peer_failed_"+i; break;
                        case RtcEventKind.Message:
                            byte[] expected={0,ev.Channel,(byte)from.Other,255,42};
                            if(ev.PayloadLength!=expected.Length || !buffer.AsSpan(0,ev.PayloadLength).SequenceEqual(expected)) failure="payload_mismatch_"+i; else from.Received |= 1 << ev.Channel; break;
                    }
                }
                if(!sent && Array.TrueForAll(es,e=>e.Open==3)) { sent=true; for(int i=0;i<4;i++) for(byte ch=0;ch<2;ch++) if(!es[i].Driver.Send(es[i].Peer,ch,new byte[]{0,ch,(byte)i,255,42})) failure="send_failed_"+i; }
                if(failure!=null || (sent && Array.TrueForAll(es,e=>e.Received==3 && e.Connected))) break;
                await Task.Delay(2);
            }
            for(int i=0;i<4;i++) {
                var e=es[i]; result.AppendLine("peer="+i+" connected="+e.Connected+" channel_open_mask="+e.Open+" received_identity_mask="+e.Received);
                byte[] a=new byte[1024], b=new byte[1024]; Array.Fill(a,(byte)255); Array.Fill(b,(byte)255);
                int rc=rtcGetSelectedCandidatePair(NativeId(e),a,a.Length,b,b.Length);
                bool observed=e.Driver.TryGetSelectedPairIsRelay(e.Peer,out bool relay);
                result.AppendLine("pair="+i+" raw_return="+rc+" local={"+Shape(a)+"} remote={"+Shape(b)+"} driver_observed="+observed+" driver_relay="+(observed?relay.ToString():"unknown"));
            }
            result.AppendLine("transfer="+(failure ?? (sent && Array.TrueForAll(es,e=>e.Received==3 && e.Connected) ? "passed" : "timeout")));
        } catch(Exception ex) { result.AppendLine("exception="+ex.GetType().Name+":"+ex.Message); }
        finally {
            for(int i=0;i<4;i++) if(es[i].Peer>0) try { es[i].Driver.ClosePeer(es[i].Peer); } catch(Exception ex) { result.AppendLine("close_exception="+i+":"+ex.GetType().Name); }
            for(int d=0;d<3;d++) { try { drivers[d].TryPollEvent(out _,buffer); result.AppendLine("pre_dispose="+d+" active="+drivers[d].ActivePeerCount+" retired="+drivers[d].PendingRetiredHandleCount); drivers[d].Dispose(); result.AppendLine("post_dispose="+d+" active="+drivers[d].ActivePeerCount+" retired="+drivers[d].PendingRetiredHandleCount+" queue_closed="+drivers[d].EventQueue.IsClosed); } catch(Exception ex) { result.AppendLine("dispose_exception="+d+":"+ex.GetType().Name); } }
        }
        result.AppendLine("elapsed_ms="+clock.ElapsedMilliseconds); return result.ToString();
    }
}



