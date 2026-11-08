using NUnit.Framework;
using Semari.Adapters.P2P.Protocol;

namespace Semari.Tests.EditMode.P2P
{
    /// <summary>
    /// [기능]: HeartbeatMonitor의 C#/JS 구분, 가시성(visible=0), 호스트 simTick 2초 정체(HostPaused),
    ///         레벨 재로드(Loading -> Playing) 전환 시 simTick=0 초기화·Lost 타이머 보존·동일 상태(true -> true) 멱등,
    ///         3초 Unstable / 60초 Lost 판정을 검증하는 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class HeartbeatMonitorTests
    {
        /// <summary>
        /// [기능]: C# heartbeat가 계속 도착하거나 동일 SetRemoteHostSimulating(true)이 반복 호출되어도 호스트 simTick이 2초 이상 증가하지 않으면
        ///         HostPaused로 판정되고, simTick이 다시 증가하면 Healthy로 복구되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Evaluate_HostSimTickStalledFor2SecondsEvenWithRepeatedSameStateCall_ReportsHostPausedUntilSimTickAdvances()
        {
            HeartbeatMonitor monitor = new HeartbeatMonitor(2.0, 3.0, 60.0);
            Assert.IsTrue(monitor.RegisterPeer(1, true, 0.0, true));

            // t=1.0s: simTick=50 정상 진행
            monitor.RecordHeartbeat(1, new HeartbeatPayload(1000u, true, HeartbeatSource.CSharp, 50u), 1.0);
            Assert.IsTrue(monitor.TryEvaluate(1, 1.5, out PeerHeartbeatEvaluation evalHealthy));
            Assert.AreEqual(PeerHeartbeatStatus.Healthy, evalHealthy.Status);
            Assert.IsFalse(evalHealthy.IsHostPaused);

            // t=2.0s, 2.5s, 2.9s: C# heartbeat(simTick=50 불변)와 동일 true 상태 재호출이 있어도 정체 타이머는 리셋되지 않아야 함
            monitor.RecordHeartbeat(1, new HeartbeatPayload(2000u, true, HeartbeatSource.CSharp, 50u), 2.0);
            monitor.SetRemoteHostSimulating(1, true, 2.5);
            monitor.RecordHeartbeat(1, new HeartbeatPayload(2900u, true, HeartbeatSource.CSharp, 50u), 2.9);

            Assert.IsTrue(monitor.TryEvaluate(1, 2.9, out PeerHeartbeatEvaluation before2s));
            Assert.IsFalse(before2s.IsHostPaused);

            Assert.IsTrue(monitor.TryEvaluate(1, 3.0, out PeerHeartbeatEvaluation at2s));
            Assert.AreEqual(PeerHeartbeatStatus.HostPaused, at2s.Status);
            Assert.IsTrue(at2s.IsHostPaused);
            Assert.IsFalse(at2s.IsUnstable);

            // t=3.5s: simTick=51로 증가 -> 즉시 Healthy 복귀
            monitor.RecordHeartbeat(1, new HeartbeatPayload(3500u, true, HeartbeatSource.CSharp, 51u), 3.5);
            Assert.IsTrue(monitor.TryEvaluate(1, 3.5, out PeerHeartbeatEvaluation resumed));
            Assert.AreEqual(PeerHeartbeatStatus.Healthy, resumed.Status);
            Assert.IsFalse(resumed.IsHostPaused);
        }

        /// <summary>
        /// [기능]: 브라우저 JS heartbeat(visible=0)는 즉시 HostPaused를 유발하고, JS heartbeat만 60초 동안 오고 C# heartbeat가 없으면 Lost로 전환되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Evaluate_BrowserJsHeartbeatVisibleZeroAnd60SecondsWithoutCSharp_TransitionsHostPausedToLost()
        {
            HeartbeatMonitor monitor = new HeartbeatMonitor(2.0, 3.0, 60.0);
            monitor.RegisterPeer(1, true, 0.0, true);

            // 탭 숨김 즉시 JS heartbeat(visible=false, simTick=0) 수신 -> HostPaused
            monitor.RecordHeartbeat(1, new HeartbeatPayload(500u, false, HeartbeatSource.JavaScript, 0u), 0.5);
            Assert.IsTrue(monitor.TryEvaluate(1, 0.5, out PeerHeartbeatEvaluation hiddenEval));
            Assert.AreEqual(PeerHeartbeatStatus.HostPaused, hiddenEval.Status);
            Assert.IsTrue(hiddenEval.IsHostPaused);
            Assert.IsFalse(hiddenEval.IsVisible);

            // 1초마다 JS heartbeat가 도착해도 60초 동안 C# heartbeat가 없으면 t=60.0s에 Lost
            for (int sec = 1; sec < 60; sec++)
            {
                monitor.RecordHeartbeat(1, new HeartbeatPayload((uint)(sec * 1000), false, HeartbeatSource.JavaScript, 0u), sec);
            }

            Assert.IsTrue(monitor.TryEvaluate(1, 59.9, out PeerHeartbeatEvaluation before60s));
            Assert.IsFalse(before60s.IsLost);
            Assert.IsTrue(before60s.IsHostPaused);

            monitor.RecordHeartbeat(1, new HeartbeatPayload(60000u, false, HeartbeatSource.JavaScript, 0u), 60.0);
            Assert.IsTrue(monitor.TryEvaluate(1, 60.0, out PeerHeartbeatEvaluation at60s));
            Assert.AreEqual(PeerHeartbeatStatus.Lost, at60s.Status);
            Assert.IsTrue(at60s.IsLost);
        }

        /// <summary>
        /// [기능]: 이전 레벨에서 호스트 simTick이 1000까지 진행된 후 씬 재로드(Loading -> Playing)로 새 레벨이 simTick=0, 1부터 시작해도
        ///         HostPaused 오판 없이 정상 진행으로 평가되고 C# Lost 타이머는 보존되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SetRemoteHostSimulating_LevelReloadResetsSimTickBaselineFrom1000ToZero_RemainsHealthyAndPreservesLostTimer()
        {
            HeartbeatMonitor monitor = new HeartbeatMonitor(2.0, 3.0, 60.0);
            monitor.RegisterPeer(1, true, 0.0, true);

            // 이전 레벨에서 simTick=1000 도달 (t=10.0s)
            monitor.RecordHeartbeat(1, new HeartbeatPayload(10000u, true, HeartbeatSource.CSharp, 1000u), 10.0);
            Assert.IsTrue(monitor.TryEvaluate(1, 10.5, out PeerHeartbeatEvaluation prevEval));
            Assert.AreEqual(PeerHeartbeatStatus.Healthy, prevEval.Status);
            Assert.AreEqual(1000u, prevEval.LastSimTick);

            // 레벨 재시작으로 Loading 진입 (t=11.0s) -> LevelBegin으로 새 레벨 Playing 진입 (t=12.0s)
            monitor.SetRemoteHostSimulating(1, false, 11.0);
            monitor.SetRemoteHostSimulating(1, true, 12.0);

            // 새 Scoped LevelNetSync가 hostTick=0(t=12.5s), hostTick=1(t=13.5s), hostTick=2(t=14.5s) 송신
            monitor.RecordHeartbeat(1, new HeartbeatPayload(12500u, true, HeartbeatSource.CSharp, 0u), 12.5);
            monitor.RecordHeartbeat(1, new HeartbeatPayload(13500u, true, HeartbeatSource.CSharp, 1u), 13.5);
            monitor.RecordHeartbeat(1, new HeartbeatPayload(14500u, true, HeartbeatSource.CSharp, 2u), 14.5);

            // 이전 tick(1000)보다 작아도 새 레벨 기준으로 증가 중이므로 2초 경과 후(t=15.0s)에도 Healthy 유지
            Assert.IsTrue(monitor.TryEvaluate(1, 15.0, out PeerHeartbeatEvaluation newLevelEval));
            Assert.AreEqual(PeerHeartbeatStatus.Healthy, newLevelEval.Status);
            Assert.IsFalse(newLevelEval.IsHostPaused);
            Assert.AreEqual(2u, newLevelEval.LastSimTick);

            // 반면 C# heartbeat가 t=14.5s 이후 끊기면 SetRemoteHostSimulating을 여러 번 호출해도 60초(t=74.5s)에 Lost가 유지됨
            monitor.SetRemoteHostSimulating(1, false, 50.0);
            monitor.SetRemoteHostSimulating(1, true, 70.0);
            Assert.IsTrue(monitor.TryEvaluate(1, 74.5, out PeerHeartbeatEvaluation lostEval));
            Assert.AreEqual(PeerHeartbeatStatus.Lost, lostEval.Status);
            Assert.IsTrue(lostEval.IsLost);
        }
    }
}
