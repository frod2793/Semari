using NUnit.Framework;
using System.Threading;
using System.Reflection;
using System.IO;
using UnityEngine;
using Semari.Core.Ports;
using Semari.Core.Domain;
using Semari.Adapters.Network.Photon;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Protocol;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class PhotonRoomConfigTests
    {
        /// <summary>[기능]: 씬 복귀 후 새 UI 구독자에게 로스터와 방 코드·인원·호스트 상태를 함께 재발행한다. [작성자]: 윤승종</summary>
        [Test]
        public void RepublishedRoster_IncludesRoomStateForNewLobbySubscriber()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var hub = new P2PLinkHub(new FakeRtcDriver(), () => 0);
            using var adapter = new PhotonP2PSessionAdapter(hub);
            void Set(string name, object value) => typeof(PhotonP2PSessionAdapter).GetField(name, flags).SetValue(adapter, value);
            Set("m_isActive", true); Set("m_localActor", 1); Set("m_hostActor", 1); Set("m_roomCode", "ABC123");
            var roster = (LobbyRoster)typeof(PhotonP2PSessionAdapter).GetField("m_roster", flags).GetValue(adapter);
            roster.Reset(1); roster.SyncPlayers(new[] { 1, 2, 3 }, 3);
            RoomState room = default;
            adapter.RoomChanged += state => room = state;
            typeof(PhotonP2PSessionAdapter).GetMethod("PublishRoster", flags).Invoke(adapter, null);
            Assert.AreEqual("ABC123", room.RoomCode);
            Assert.AreEqual(3, room.PlayerCount); Assert.AreEqual(3, room.MaxPlayers); Assert.IsTrue(room.IsHost);
        }

        [Test]
        public void BundledResource_ContainsValidRealtimeConfiguration()
        {
            TextAsset bundled = Resources.Load<TextAsset>("SemariPhotonConfig");
            Assert.IsTrue(bundled != null, "기본 포함 Photon TextAsset가 필요하다");
            Assert.IsTrue(PhotonRoomConfig.TryParse(bundled.text, out _));
            Assert.IsFalse(bundled.text.Contains("credential"));
        }

        [TestCase("")]
        [TestCase("Config/Semari/photon-dev.json")]
        public void ExplicitInvalidPath_DoesNotUseBundledFallback(string path)
        {
            Assert.IsFalse(PhotonRoomConfig.TryLoad(out _, path));
        }

        [Test]
        public void ExplicitExternalConfiguration_IsAuthoritativeEvenWhenInvalid()
        {
            string path = Path.GetTempFileName();
            try
            {
                Assert.IsFalse(PhotonRoomConfig.TryLoad(out _, path));
                File.WriteAllText(path, "{\"appIdFusion\":\"00000000-0000-0000-0000-000000000001\"}");
                Assert.IsFalse(PhotonRoomConfig.TryLoad(out _, path));
                File.WriteAllText(path, "{\"appIdRealtime\":\"00000000-0000-0000-0000-000000000001\"}");
                Assert.IsTrue(PhotonRoomConfig.TryLoad(out _, path));
            }
            finally { File.Delete(path); }
            Assert.IsFalse(PhotonRoomConfig.TryLoad(out _, path), "명시 파일 부재를 기본값으로 대체하지 않는다");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("{broken")]
        [TestCase("{}")]
        [TestCase("{\"appIdFusion\":\"00000000-0000-0000-0000-000000000001\"}")]
        public void MissingOrInvalidConfig_IsRejectedWithoutFallback(string json)
        {
            Assert.IsFalse(PhotonRoomConfig.TryParse(json, out _));
        }

        [Test]
        public void LocalAndBrowserConfiguration_ParseSameInjectedRealtimeApp()
        {
            Assert.IsTrue(PhotonRoomConfig.TryParse("{\"appIdRealtime\":\"00000000-0000-0000-0000-000000000001\"}", out var local));
            Assert.IsTrue(PhotonRoomConfig.TryParse("{\"photon\":{\"appIdRealtime\":\"00000000-0000-0000-0000-000000000001\"}}", out var web));
            Assert.AreEqual(local.AppVersion, web.AppVersion);
            Assert.AreEqual("kr", local.FixedRegion);
        }

        [Test]
        public void RoomProperties_PreserveUnsignedEpochAndStrictIntegerTypes()
        {
            var properties = PhotonRoomConfig.CreateProperties(uint.MaxValue);
            Assert.AreEqual(-1, properties["ep"]);
            Assert.AreEqual(typeof(int), properties["hs"].GetType());
            Assert.AreEqual(0, properties["ph"]);
            Assert.IsTrue(PhotonRoomConfig.TryDecodeProperties(properties["v"], properties["ep"], 7, 0, out uint epoch, out int host, out _));
            Assert.AreEqual(uint.MaxValue, epoch);
            Assert.AreEqual(7, host);
            Assert.IsFalse(PhotonRoomConfig.TryDecodeProperties(properties["v"], uint.MaxValue, 7, 0, out _, out _, out _));
            Assert.IsFalse(PhotonRoomConfig.TryDecodeProperties(properties["v"], -1, (byte)7, 0, out _, out _, out _));
            Assert.IsFalse(PhotonRoomConfig.TryDecodeProperties("incompatible", -1, 7, 0, out _, out _, out _));
        }
        [Test]
        public void Turn_RequiresHumanApprovalAndUserDocumentTogether()
        {
            const string json = "{\"freeUsageConfirmed\":true,\"url\":\"turn:example.invalid\",\"username\":\"fake-user\",\"credential\":\"fake-secret\"}";
            Assert.AreEqual(1, TurnDevCredentialSource.ParseApproved(false, json).IceServers.Length);
            Assert.AreEqual(1, TurnDevCredentialSource.ParseApproved(true, "{}").IceServers.Length);
            var approved = TurnDevCredentialSource.ParseApproved(true, json);
            Assert.AreEqual(2, approved.IceServers.Length);
            Assert.AreEqual(2, TurnDevCredentialSource.ParseApproved(true, "{\"turn\":" + json + "}").IceServers.Length);
            Assert.IsFalse(approved.ForceRelay);
        }
        [Test]
        public void SessionAdapter_MissingConfigFailsAndPreCancelledCallDoesNotStartNetwork()
        {
            var driver = new FakeRtcDriver();
            var hub = new P2PLinkHub(driver, () => 0);
            int loads = 0;
            using var session = new PhotonP2PSessionAdapter(hub, () => { loads++; return null; }, () => 0);
            Assert.AreEqual(SessionResult.Failed, session.StartHostAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult());
            using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
            Assert.AreEqual(SessionResult.Cancelled, session.StartClientAsync("ABC123", cancellation.Token).GetAwaiter().GetResult());
            Assert.AreEqual(1, loads);
            Assert.AreEqual(0, driver.Created);
            Assert.IsTrue(session.ShutdownAsync().GetAwaiter().IsCompleted);
        }
        [Test]
        public void SessionClientJoin_PreservesFortyFiveSecondP2PBudgetAfterPhotonDeadline()
        {
            double now = 0;
            var hub = new P2PLinkHub(new FakeRtcDriver(), () => now);
            using var session = new PhotonP2PSessionAdapter(hub, () => null, () => now);
            var type = typeof(PhotonP2PSessionAdapter);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            type.GetField("m_localActor", flags).SetValue(session, 2);
            type.GetField("m_hostActor", flags).SetValue(session, 1);
            type.GetField("m_epoch", flags).SetValue(session, 7u);
            type.GetField("m_isConnecting", flags).SetValue(session, true);
            type.GetField("m_connectDeadline", flags).SetValue(session, 20d);
            type.GetMethod("InitializeTransport", flags).Invoke(session, null);
            now = 20;
            type.GetMethod("CheckDeadlines", flags).Invoke(session, null);
            Assert.AreEqual(2, hub.LocalActor, "초기 P2P 3attempt를 Photon의 20초가 잘라서는 안 된다");
            now = 44.99;
            type.GetMethod("CheckDeadlines", flags).Invoke(session, null);
            Assert.AreEqual(2, hub.LocalActor);
            now = 45;
            type.GetMethod("CheckDeadlines", flags).Invoke(session, null);
            Assert.AreEqual(0, hub.LocalActor, "첫 Offer 미수신도 45초에 종료한다");
        }
        [Test]
        public void ActualSdkOptions_AreClosedTtlZeroAndRealtimeSettingsAreFresh()
        {
            Assert.IsTrue(PhotonRoomConfig.TryParse("{\"appIdRealtime\":\"00000000-0000-0000-0000-000000000001\"}", out var config));
            const BindingFlags staticFlags = BindingFlags.Static | BindingFlags.NonPublic;
            object options = typeof(PhotonRoomConfig).GetMethod("CreateRoomOptions", staticFlags).Invoke(null, new object[] { 7u });
            Assert.AreEqual(3, System.Convert.ToInt32(SdkValue(options, "MaxPlayers")));
            Assert.AreEqual(false, SdkValue(options, "IsOpen"));
            Assert.AreEqual(false, SdkValue(options, "IsVisible"));
            Assert.AreEqual(0, SdkValue(options, "PlayerTtl"));
            Assert.AreEqual(0, SdkValue(options, "EmptyRoomTtl"));
            Assert.AreEqual(true, SdkValue(options, "CleanupCacheOnLeave"));
            Assert.AreEqual(false, SdkValue(options, "PublishUserId"));
            Assert.AreEqual(true, SdkValue(options, "BroadcastPropsChangeToAll"));
            object a = typeof(PhotonRoomConfig).GetMethod("CreateSettings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(config, null);
            object b = typeof(PhotonRoomConfig).GetMethod("CreateSettings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(config, null);
            Assert.AreNotSame(a, b);
            Assert.AreEqual("kr", SdkValue(a, "FixedRegion"));
            Assert.AreEqual("semari-ui-261105-v1", SdkValue(a, "AppVersion"));
            Assert.IsTrue(string.IsNullOrEmpty(SdkValue(a, "AppIdFusion") as string));
        }
        [Test]
        public void PermanentP2PDrop_IsNotResurrectedFromPhotonMembershipOnNextJoin()
        {
            var hub = new P2PLinkHub(new FakeRtcDriver(), 1, 1, 7, 123, new LevelLoadBarrier(), () => 0);
            using var session = new PhotonP2PSessionAdapter(hub, () => null, () => 0);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof(PhotonP2PSessionAdapter);
            type.GetField("m_localActor", flags).SetValue(session, 1);
            type.GetField("m_hostActor", flags).SetValue(session, 1);
            var policy = new PhotonRoomPolicy(1);
            Assert.IsTrue(policy.Observe(7, 1, 0, true, 0));
            type.GetField("m_policy", flags).SetValue(session, policy);
            var roster = (Semari.Core.Domain.LobbyRoster)type.GetField("m_roster", flags).GetValue(session);
            roster.Reset(1); roster.SyncPlayers(new[] { 1, 2 }, 2);
            type.GetMethod("SyncActorsFromSnapshot", flags).Invoke(session, new object[] { roster.Snapshot });
            Assert.IsTrue(PhotonRoomConfig.TryParse("{\"appIdRealtime\":\"00000000-0000-0000-0000-000000000001\"}", out var config));
            object client = typeof(PhotonRoomConfig).GetMethod("CreateClient", flags).Invoke(config, null);
            var sdk = client.GetType().Assembly;
            var roomType = sdk.GetType("Photon.Realtime.Room");
            var room = System.Activator.CreateInstance(roomType, new object[] { "offline", null, true });
            client.GetType().GetProperty("CurrentRoom").SetValue(client, room);
            type.GetField("m_client", flags).SetValue(session, client);
            var playerType = sdk.GetType("Photon.Realtime.Player");
            object newcomer = null;
            for (int actor = 1; actor <= 3; actor++)
            {
                object player = System.Activator.CreateInstance(playerType, flags | BindingFlags.Public, null,
                    new object[] { "fake", actor, actor == 1 }, null);
                roomType.GetMethod("AddPlayer").Invoke(room, new[] { player });
                if (actor == 3) { newcomer = player; }
            }
            type.GetMethod("HandlePeerLeft", flags).Invoke(session, new object[] { 2 });
            Assert.AreEqual(-1, roster.Snapshot.FindSlot(2));
            type.GetMethod("HandlePlayerEntered", flags).Invoke(session, new[] { newcomer });
            Assert.AreEqual(-1, roster.Snapshot.FindSlot(2), "Photon room에 남은 영구탈락 actor가 슬롯을 되찾으면 안 된다");
            Assert.AreEqual(1, roster.Snapshot.FindSlot(3));
        }
        private static object SdkValue(object value, string name)
        {
            var type = value.GetType();
            return type.GetProperty(name)?.GetValue(value) ?? type.GetField(name)?.GetValue(value);
        }
        [Test]
        public void LobbyReturn_ContextResetsRetryWhileGenerationRemainsMonotonic()
        {
            var barrier = new LevelLoadBarrier(); barrier.SetActors(1, 2, 3);
            for (int attempt = 0; attempt < 2; attempt++)
            {
                barrier.TryBeginHostLevelLoad(1, attempt != 0, 0, out ushort generation, out _);
                for (int actor = 1; actor <= 3; actor++) { barrier.RecordSceneReady(actor, generation, BarrierSceneKind.Level); }
                barrier.TryCommitLevelBegin(generation);
            }
            var hub = new P2PLinkHub(new FakeRtcDriver(), 1, 1, 7, 123, barrier, () => 0);
            using var session = new PhotonP2PSessionAdapter(hub, () => null, () => 0);
            Assert.AreEqual(1, session.CurrentLevelLoad.RetryCount);
            barrier.TryBeginHostReturnToRoom(0, out ushort lobbyGeneration);
            for (int actor = 1; actor <= 3; actor++) { barrier.RecordSceneReady(actor, lobbyGeneration, BarrierSceneKind.Lobby); }
            Assert.AreEqual(TransitionAcceptStatus.AcceptedNew, barrier.TryCommitLobbyReturn(lobbyGeneration));
            Assert.AreEqual(0, session.CurrentLevelLoad.RetryCount);
            Assert.AreEqual(lobbyGeneration, session.CurrentLevelLoad.Generation);
        }
    }
}
