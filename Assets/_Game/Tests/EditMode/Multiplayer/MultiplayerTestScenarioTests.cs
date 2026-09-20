using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GW_Devpirot.Automation.Multiplayer;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 멀티플레이 자동화 명령행 계약과 결과 JSON 직렬화를 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MultiplayerTestScenarioTests
    {
        private string m_tempDirectory;

        [SetUp]
        public void SetUp()
        {
            m_tempDirectory = Path.Combine(
                Path.GetTempPath(),
                $"GW_Devpirot-MultiplayerResult-{Guid.NewGuid():N}");
            Directory.CreateDirectory(m_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_tempDirectory))
            {
                Directory.Delete(m_tempDirectory, true);
            }
        }

        #region 명령행 인자 검증 (Command Line Validation)

        /// <summary>
        /// [기능]: 테스트 플래그가 없으면 일반 게임 실행으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 진입점이 일반 실행에 영향을 주지 않는지 확인합니다.
        /// </summary>
        [Test]
        public void TryParse_WithoutTestFlag_ReturnsFalseWithoutError()
        {
            bool result = MultiplayerTestScenarioDTO.TryParse(
                new[] { "DevPirot" },
                "default.json",
                out MultiplayerTestScenarioDTO scenario,
                out string error);

            Assert.IsFalse(result);
            Assert.IsNull(scenario);
            Assert.IsEmpty(error);
        }

        /// <summary>
        /// [기능]: 올바른 Host 인자를 DTO로 정확히 변환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 역할, 세션, 인원, 제한 시간 및 결과 경로 계약을 확인합니다.
        /// </summary>
        [Test]
        public void TryParse_WithValidHostArguments_ReturnsScenario()
        {
            string[] arguments =
            {
                "DevPirot",
                "-multiplayerTest",
                "-role", "host",
                "-session", "GW_AUTO_TEST",
                "-expectedPlayers", "2",
                "-timeout", "30.5",
                "-resultPath", "host.json"
            };

            bool result = MultiplayerTestScenarioDTO.TryParse(
                arguments,
                "default.json",
                out MultiplayerTestScenarioDTO scenario,
                out string error);

            Assert.IsTrue(result, error);
            Assert.AreEqual(MultiplayerTestRole.Host, scenario.Role);
            Assert.AreEqual("GW_AUTO_TEST", scenario.SessionName);
            Assert.AreEqual(2, scenario.ExpectedPlayers);
            Assert.AreEqual(30.5f, scenario.TimeoutSeconds);
            Assert.AreEqual("host.json", scenario.ResultPath);
        }

        /// <summary>
        /// [기능]: 누락된 역할 인자를 명확한 구성 실패로 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잘못된 자동화 호출이 일반 실행으로 오인되지 않도록 확인합니다.
        /// </summary>
        [Test]
        public void TryParse_WithoutRole_ReturnsConfigurationError()
        {
            string[] arguments = { "DevPirot", "-multiplayerTest", "-session", "GW_AUTO_TEST" };

            bool result = MultiplayerTestScenarioDTO.TryParse(
                arguments,
                "default.json",
                out MultiplayerTestScenarioDTO scenario,
                out string error);

            Assert.IsFalse(result);
            Assert.IsNull(scenario);
            StringAssert.Contains("-role", error);
        }

        #endregion

        #region 결과 직렬화 검증 (Result Serialization Validation)

        /// <summary>
        /// [기능]: 성공 결과와 오류 문자열이 유효한 JSON 형태로 직렬화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 오케스트레이터가 사용하는 성공 플래그와 문자열 이스케이프를 확인합니다.
        /// </summary>
        [Test]
        public void MultiplayerTestOrchestrator_CurrentEditorBuildSupportsWindowsExecutable()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/Editor/MultiplayerTests/MultiplayerTestOrchestrator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("BuildTarget.StandaloneWindows64", source);
            StringAssert.Contains("RuntimePlatform.WindowsEditor", source);
            StringAssert.Contains(".exe", source);
        }

        [Test]
        public void MultiplayerEditorTestEntrypoint_ResumesAcrossDomainReloadAndExitsFromResult()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/Editor/MultiplayerTests/MultiplayerEditorTestEntrypoint.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("[InitializeOnLoadMethod]", source);
            StringAssert.Contains("SessionState", source);
            StringAssert.Contains("EditorApplication.EnterPlaymode()", source);
            StringAssert.Contains("MultiplayerTestResultDTO.TryRead", source);
            StringAssert.Contains("EditorApplication.Exit(exitCode)", source);
        }

        [Test]
        public void InteractionCoordinator_DuplicateStoreUsesCapturedIdentityAfterDespawn()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("int pickupObjectId,", source);
            StringAssert.Contains("int itemId,", source);
            StringAssert.DoesNotContain("NetworkObject pickupObject,\r\n            string state", source);
            StringAssert.DoesNotContain("NetworkObject pickupObject,\n            string state", source);
        }

        [Test]
        public void InteractionCoordinator_UsesLeanProductionPathScenario()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("GetHoldPoint(", source);
            StringAssert.Contains("CheckActorHoldPoint", source);
            StringAssert.Contains("CreateEmojiCollisionTarget(", source);
            StringAssert.Contains("IsTargetLocalSnapped", source);
            StringAssert.DoesNotContain("ApplyAttachedEmojiPose", source);
            StringAssert.DoesNotContain("s_isEmojiStuckProperty", source);
            StringAssert.DoesNotContain("s_setEmojiStuckStateMethod", source);
        }

        /// <summary>
        /// [기능]: 가방 상호작용 픽스처가 자동 획득 이모지 카드 대신 실제 가방 저장 아이템만 선택하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void InteractionCoordinator_BagFixtureExcludesEmojiCardsAndRequiresStorableItem()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("items[index].CanStoreInBag", source);
            StringAssert.Contains("!(items[index] is EmojiCardData)", source);
        }

        /// <summary>
        /// [기능]: 가방 홀드 입력이 press와 release 상태를 모두 추적하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void PlayerInputHandler_StoreInBagTracksPressAndRelease()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/03_Player/PlayerInputHandler.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("StoreInBagInput = value.isPressed;", source);
        }

        /// <summary>
        /// [기능]: 멀티플레이 자동화가 가방 홀드 관찰 후 상태형 입력을 반드시 해제하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void InteractionCoordinator_ReleasesStoreInBagInputAfterObservation()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("ReleaseLocalStatefulAction(phaseDescriptor);", source);
            StringAssert.Contains("s_storeInBagInputProperty.SetValue(inputHandler, false);", source);
        }

        /// <summary>
        /// [기능]: 거래 완료와 과용량 거부 단계만 실제 1.5초 가방 홀드 판정 이후 관찰하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void InteractionCoordinator_HoldsTransactionPhasesPastProductionThreshold()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("private const int k_BagStoreHoldMilliseconds = 1650;", source);
            StringAssert.Contains("expected.State == \"Stored\"", source);
            StringAssert.Contains("expected.State == \"OverCapacityHeld\"", source);
            StringAssert.Contains("int settleMilliseconds = requiresBagStoreTransaction", source);
        }

        /// <summary>
        /// [기능]: 이모지 단계가 양쪽 플레이어에서 자동 획득 및 복제 표현 상태를 관찰하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void InteractionCoordinator_ValidatesReplicatedEmojiPresentationOnBothPeers()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("CheckEmojiPresentation = isEmojiProjectile", source);
            StringAssert.Contains("projectile.IsRecoverableByAutoPickup", source);
            StringAssert.Contains("projectile.IsOnInteractionLayer", source);
            StringAssert.Contains("projectile.IsPickupColliderEnabled", source);
            StringAssert.Contains("projectile.IsPickupColliderTrigger", source);
            StringAssert.Contains("projectile.IsFlyingGraphicActive", source);
            StringAssert.Contains("projectile.IsDecalGraphicActive", source);
        }

        [Test]
        public void InteractionScenario_DefinesExactlyNineteenUniqueOrderedSteps()
        {
            IReadOnlyList<MultiplayerInteractionPhase> phases = MultiplayerInteractionScenario.Phases;

            Assert.AreEqual(19, phases.Count);
            Assert.AreEqual(19, phases.Select(phase => phase.Step).Distinct().Count());
            CollectionAssert.AreEqual(
                new[]
                {
                    "exit-dedicated-spawn-check",
                    "numeric-key-fire-host",
                    "numeric-key-fire-client",
                    "numeric-key-fire-and-marker-check",
                    "cooperative-carry-host-grab",
                    "cooperative-carry-client-grab",
                    "cooperative-carry-quorum-check",
                    "cooperative-carry-client-drop",
                    "cooperative-carry-loss-check",
                    "bag-host-unheld-before-hold-threshold",
                    "bag-host-picked-with-e",
                    "bag-host-stored-with-b",
                    "bag-client-warning-hud-and-speed",
                    "bag-client-picked-with-e",
                    "bag-client-over-capacity-held",
                    "emoji-host-attached",
                    "emoji-client-attached",
                    "stage-end-host-bag-cleared-wallet-preserved",
                    "stage-end-client-bag-cleared-wallet-preserved"
                },
                phases.Select(phase => phase.Step).ToArray());
        }

        [Test]
        public void InteractionScenario_DefinesExactActorAndActionSequences()
        {
            IReadOnlyList<MultiplayerInteractionPhase> phases = MultiplayerInteractionScenario.Phases;

            CollectionAssert.AreEqual(
                new[]
                {
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Client,
                    MultiplayerInteractionActor.Host,
                    MultiplayerInteractionActor.Client
                },
                phases.Select(phase => phase.Actor).ToArray());
            CollectionAssert.AreEqual(
                new[]
                {
                    MultiplayerInteractionAction.Observe,
                    MultiplayerInteractionAction.FireEmoji,
                    MultiplayerInteractionAction.FireEmoji,
                    MultiplayerInteractionAction.Observe,
                    MultiplayerInteractionAction.Interact,
                    MultiplayerInteractionAction.Interact,
                    MultiplayerInteractionAction.Observe,
                    MultiplayerInteractionAction.Drop,
                    MultiplayerInteractionAction.Observe,
                    MultiplayerInteractionAction.StoreInBag,
                    MultiplayerInteractionAction.Interact,
                    MultiplayerInteractionAction.StoreInBag,
                    MultiplayerInteractionAction.Observe,
                    MultiplayerInteractionAction.Interact,
                    MultiplayerInteractionAction.StoreInBag,
                    MultiplayerInteractionAction.Observe,
                    MultiplayerInteractionAction.Observe,
                    MultiplayerInteractionAction.EndStage,
                    MultiplayerInteractionAction.Observe
                },
                phases.Select(phase => phase.Action).ToArray());
        }

        [Test]
        public void InteractionScenario_ExposesImmutableReadOnlyPhases()
        {
            IReadOnlyList<MultiplayerInteractionPhase> phases = MultiplayerInteractionScenario.Phases;

            Assert.IsFalse(typeof(MultiplayerInteractionPhase).GetProperty(nameof(MultiplayerInteractionPhase.Step)).CanWrite);
            Assert.IsFalse(typeof(MultiplayerInteractionPhase).GetProperty(nameof(MultiplayerInteractionPhase.Actor)).CanWrite);
            Assert.IsFalse(typeof(MultiplayerInteractionPhase).GetProperty(nameof(MultiplayerInteractionPhase.Action)).CanWrite);
            Assert.IsFalse(phases is MultiplayerInteractionPhase[]);

            var list = phases as IList<MultiplayerInteractionPhase>;
            Assert.IsNotNull(list);
            Assert.IsTrue(list.IsReadOnly);
            Assert.Throws<NotSupportedException>(() => list[0] = default);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void InteractionPhase_RejectsBlankStep(string step)
        {
            Assert.Throws<ArgumentException>(() => new MultiplayerInteractionPhase(
                step,
                MultiplayerInteractionActor.Host,
                MultiplayerInteractionAction.Observe));
        }

        [Test]
        public void InteractionCoordinator_WaitsForProductionCooldownBeforeHeldBagStore()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("private const int k_InteractionCooldownSettleMilliseconds = 600;", source);
            Assert.AreEqual(
                2,
                source.Split(new[] { "UniTask.Delay(k_InteractionCooldownSettleMilliseconds" },
                    System.StringSplitOptions.None).Length - 1);
        }

        [Test]
        public void InteractionCoordinator_ClearRaySetupIgnoresOverlappingPlayers()
        {
            string sourcePath = Path.Combine(
                Application.dataPath,
                "_Game/Scripts/99_Automation/Multiplayer/MultiplayerInteractionTestCoordinator.cs");
            string source = File.ReadAllText(sourcePath);

            StringAssert.Contains("IsPlayerCollider(", source);
            StringAssert.Contains("GetComponentInParent<NetworkCharacterBridge>()", source);
        }

        [Test]
        public void Result_WriteThenRead_RoundTripsCurrentProtocol()
        {
            string path = Path.Combine(m_tempDirectory, "result.json");
            var expected = new MultiplayerTestResultDTO
            {
                IsSuccess = true,
                Role = "Host",
                SessionName = "GW_AUTO_TEST",
                PlayerCount = 2,
                SpawnedPlayerCount = 2,
                SceneIndex = 1,
                InteractionChecksPassed = 10,
                InteractionChecksTotal = 10,
                ElapsedSeconds = 3.25f
            };

            expected.Write(path);
            bool wasRead = MultiplayerTestResultDTO.TryRead(
                path,
                out MultiplayerTestResultDTO actual,
                out string error);

            Assert.IsTrue(wasRead, error);
            Assert.AreEqual(MultiplayerAutomationProtocol.CurrentVersion, actual.ProtocolVersion);
            Assert.AreEqual(expected.IsSuccess, actual.IsSuccess);
            Assert.AreEqual(expected.Role, actual.Role);
            Assert.AreEqual(expected.SessionName, actual.SessionName);
            Assert.AreEqual(expected.PlayerCount, actual.PlayerCount);
            Assert.AreEqual(expected.SpawnedPlayerCount, actual.SpawnedPlayerCount);
            Assert.AreEqual(expected.SceneIndex, actual.SceneIndex);
            Assert.AreEqual(expected.InteractionChecksPassed, actual.InteractionChecksPassed);
            Assert.AreEqual(expected.InteractionChecksTotal, actual.InteractionChecksTotal);
            Assert.AreEqual(expected.ElapsedSeconds, actual.ElapsedSeconds);
        }

        [Test]
        public void Result_WriteThenRead_RoundTripsEscapedStringsThroughJsonUtility()
        {
            string path = Path.Combine(m_tempDirectory, "escaped-result.json");
            const string escapedText = "line one\n\"quoted\"\\path\tend";
            var expected = new MultiplayerTestResultDTO
            {
                IsSuccess = false,
                Role = "Client",
                SessionName = "GW_AUTO_INTERACTION",
                LastStep = escapedText,
                Error = escapedText,
                InteractionFailureStep = escapedText,
                InteractionFailureObject = escapedText
            };

            expected.Write(path);
            bool wasRead = MultiplayerTestResultDTO.TryRead(
                path,
                out MultiplayerTestResultDTO actual,
                out string error);

            Assert.IsTrue(wasRead, error);
            Assert.AreEqual(escapedText, actual.LastStep);
            Assert.AreEqual(escapedText, actual.Error);
            Assert.AreEqual(escapedText, actual.InteractionFailureStep);
            Assert.AreEqual(escapedText, actual.InteractionFailureObject);
        }

        [Test]
        public void Result_TryRead_RejectsMissingProtocolVersion()
        {
            string path = Path.Combine(m_tempDirectory, "missing-version.json");
            File.WriteAllText(path, "{\"IsSuccess\":true,\"Role\":\"Host\"}");

            bool wasRead = MultiplayerTestResultDTO.TryRead(path, out _, out string error);

            Assert.IsFalse(wasRead);
            StringAssert.Contains("ProtocolVersion", error);
        }

        [Test]
        public void Result_TryRead_RejectsUnsupportedProtocolVersion()
        {
            string path = Path.Combine(m_tempDirectory, "unsupported-version.json");
            File.WriteAllText(path, "{\"ProtocolVersion\":2,\"IsSuccess\":true,\"Role\":\"Host\"}");

            bool wasRead = MultiplayerTestResultDTO.TryRead(path, out _, out string error);

            Assert.IsFalse(wasRead);
            StringAssert.Contains("ProtocolVersion 2", error);
            StringAssert.Contains("unsupported", error);
        }

        [Test]
        public void Result_IsSuccessfulInteractionRun_RejectsLegacyEightOfEightRun()
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = true,
                InteractionChecksPassed = 8,
                InteractionChecksTotal = 8
            };

            Assert.IsFalse(result.IsSuccessfulInteractionRun);
        }

        [Test]
        public void Result_IsSuccessfulInteractionRun_RejectsIncompleteNineOfTenRun()
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = true,
                InteractionChecksPassed = 9,
                InteractionChecksTotal = 10
            };

            Assert.IsFalse(result.IsSuccessfulInteractionRun);
        }

        [Test]
        public void Result_IsSuccessfulInteractionRun_AcceptsCurrentNineteenOfNineteenRun()
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = true,
                InteractionChecksPassed = 19,
                InteractionChecksTotal = 19
            };

            Assert.IsTrue(result.IsSuccessfulInteractionRun);
        }

        [Test]
        public void Result_IsSuccessfulInteractionRun_RejectsFailedNineteenOfNineteenRun()
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = false,
                InteractionChecksPassed = 19,
                InteractionChecksTotal = 19
            };

            Assert.IsFalse(result.IsSuccessfulInteractionRun);
        }

        #endregion
    }
}
