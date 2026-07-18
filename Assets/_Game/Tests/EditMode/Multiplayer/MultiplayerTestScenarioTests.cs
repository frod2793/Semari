using System.IO;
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

            StringAssert.Contains("private const int k_ExpectedChecks = 10;", source);
            StringAssert.Contains("GetHoldPoint(", source);
            StringAssert.Contains("CheckActorHoldPoint", source);
            StringAssert.Contains("CreateEmojiCollisionTarget(", source);
            StringAssert.Contains("IsTargetLocalSnapped", source);
            StringAssert.DoesNotContain("ApplyAttachedEmojiPose", source);
            StringAssert.DoesNotContain("s_isEmojiStuckProperty", source);
            StringAssert.DoesNotContain("s_setEmojiStuckStateMethod", source);
            StringAssert.DoesNotContain("prop-host-held", source);
            StringAssert.DoesNotContain("bag-host-duplicate-b-rejected", source);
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
        public void ToJson_WithSuccessResult_ContainsStableFields()
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = true,
                Role = "Host",
                SessionName = "GW_AUTO_TEST",
                LastStep = "완료",
                Error = "줄1\n\"줄2\"",
                PlayerCount = 2,
                SpawnedPlayerCount = 2,
                SceneIndex = 1,
                ElapsedSeconds = 3.25f
            };

            string json = result.ToJson();

            StringAssert.Contains("\"isSuccess\": true", json);
            StringAssert.Contains("\"spawnedPlayerCount\": 2", json);
            StringAssert.Contains("줄1\\n\\\"줄2\\\"", json);
        }

        [Test]
        public void ToJson_WithInteractionEvidence_ContainsSynchronizationFields()
        {
            var result = new MultiplayerTestResultDTO
            {
                IsSuccess = false,
                Role = "Client",
                SessionName = "GW_AUTO_INTERACTION",
                LastStep = "emoji-client-attached",
                Error = "pose mismatch",
                PlayerCount = 2,
                SpawnedPlayerCount = 2,
                SceneIndex = 1,
                InteractionChecksPassed = 11,
                InteractionChecksTotal = 12,
                InteractionFailureStep = "emoji-client-attached",
                InteractionFailureObject = "EmojiProjectile:27",
                PositionError = 0.125f,
                RotationError = 2.5f,
                ElapsedSeconds = 7.5f
            };

            string json = result.ToJson();

            StringAssert.Contains("\"interactionChecksPassed\": 11", json);
            StringAssert.Contains("\"interactionChecksTotal\": 12", json);
            StringAssert.Contains("\"interactionFailureStep\": \"emoji-client-attached\"", json);
            StringAssert.Contains("\"interactionFailureObject\": \"EmojiProjectile:27\"", json);
            StringAssert.Contains("\"positionError\": 0.125", json);
            StringAssert.Contains("\"rotationError\": 2.500", json);
        }

        #endregion
    }
}
