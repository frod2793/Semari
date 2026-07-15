using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: Unity Test Runner API를 통해 프로젝트 테스트를 실행하고 NUnit XML 결과를 저장합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class ProjectTestRunnerMenu
    {
        #region 내부 필드 (Private Fields)
        private const string m_resultPath = "Temp/GW_Devpirot-PlayMode-TestResults.xml";
        private static TestRunnerApi m_testRunnerApi;
        private static TestCallbacks m_testCallbacks;
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 모든 프로젝트 PlayMode 테스트를 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: MCP 작업 추적기와 독립적인 반복 검증 경로를 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Run All PlayMode")]
        public static void RunAllPlayMode()
        {
            RunPlayModeTests(null);
        }

        /// <summary>
        /// [기능]: 네트워크 방 잠금 및 참가 PlayMode 픽스처만 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 테스트 격리 상태를 빠르게 재검증할 수 있도록 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Run Network Room Fixture")]
        public static void RunNetworkRoomFixture()
        {
            RunPlayModeTests("GW_Devpirot.Tests.NetworkRoomLockAndJoinTest");
        }

        /// <summary>
        /// [기능]: 타이틀 씬 안정성 PlayMode 픽스처만 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 전역 네트워크 권한 회귀를 독립적으로 검증할 수 있도록 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Run Title Stability Fixture")]
        public static void RunTitleStabilityFixture()
        {
            RunPlayModeTests("GW_Devpirot.Tests.TitleSceneStabilityTest");
        }

        /// <summary>
        /// [기능]: 이모지 카드의 획득, 장착, 투척, 부착, 회수 및 회수 제한 테스트를 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 전체 생명주기 전용 실행 메뉴를 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Run Emoji Card Lifecycle Fixture")]
        public static void RunEmojiCardLifecycleFixture()
        {
            RunPlayModeTests("GW_Devpirot.Tests.InventoryLogicPrecisionTest");
        }

        /// <summary>
        /// [기능]: 플레이어, 이모지 및 Props 프리팹과 ItemDatabase의 에셋 계약 테스트를 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프로젝트 기능 에셋 무결성 전용 실행 메뉴를 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Run Feature Asset Contracts")]
        public static void RunFeatureAssetContracts()
        {
            RunPlayModeTests("GW_Devpirot.Tests.FeatureAssetContractPlayModeTests");
        }

        /// <summary>
        /// [기능]: 설정, 상호작용 UI, 일시정지, 플레이어 목록 및 애니메이션 상태 테스트를 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 런타임 표현 계층 전용 실행 메뉴를 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Tests/Run Runtime Presentation Fixture")]
        public static void RunRuntimePresentationFixture()
        {
            RunPlayModeTests("GW_Devpirot.Tests.RuntimePresentationPlayModeTests");
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 지정한 정규식 그룹 또는 전체 PlayMode 테스트 실행을 예약합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: TestRunnerApi 실행과 결과 콜백 등록을 공통화했습니다.
        /// </summary>
        private static void RunPlayModeTests(string groupName)
        {
            m_testRunnerApi = ScriptableObject.CreateInstance<TestRunnerApi>();
            m_testCallbacks = new TestCallbacks();
            m_testRunnerApi.RegisterCallbacks(m_testCallbacks);

            Filter filter = new Filter
            {
                testMode = TestMode.PlayMode,
                assemblyNames = new[] { "GW_Devpirot.PlayMode.Tests" }
            };

            if (!string.IsNullOrEmpty(groupName))
            {
                filter.groupNames = new[] { $"^{groupName}" };
            }

            m_testRunnerApi.Execute(new ExecutionSettings(filter));
            Debug.Log($"[ProjectTestRunnerMenu] PlayMode 테스트 실행을 예약했습니다: {groupName}");
        }
        #endregion

        #region 테스트 콜백 (Test Callbacks)
        /// <summary>
        /// [기능]: 테스트 실행 결과를 로그와 NUnit XML 파일로 기록합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private sealed class TestCallbacks : ICallbacks
        {
            /// <summary>
            /// [기능]: 테스트 실행 시작을 기록합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-14
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 실행 대상 수를 확인할 수 있도록 시작 로그를 추가했습니다.
            /// </summary>
            public void RunStarted(ITestAdaptor testsToRun)
            {
                Debug.Log($"[ProjectTestRunnerMenu] PlayMode 테스트를 시작합니다: {testsToRun.TestCaseCount}건");
            }

            /// <summary>
            /// [기능]: 전체 테스트 결과를 XML로 저장하고 통과·실패 수를 기록합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-14
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: MCP 상태와 독립적인 결과 증거 파일을 생성합니다.
            /// </summary>
            public void RunFinished(ITestResultAdaptor result)
            {
                Directory.CreateDirectory("Temp");
                File.WriteAllText(m_resultPath, result.ToXml().OuterXml);
                Debug.Log($"[ProjectTestRunnerMenu] PlayMode 테스트 완료: 통과 {result.PassCount}, 실패 {result.FailCount}, 건너뜀 {result.SkipCount}, 결과 파일 {m_resultPath}");

                if (m_testRunnerApi != null && m_testCallbacks != null)
                {
                    m_testRunnerApi.UnregisterCallbacks(m_testCallbacks);
                    Object.DestroyImmediate(m_testRunnerApi);
                    m_testRunnerApi = null;
                    m_testCallbacks = null;
                }
            }

            /// <summary>
            /// [기능]: 개별 테스트 시작 콜백을 수신합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-14
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: ICallbacks 계약을 구현합니다.
            /// </summary>
            public void TestStarted(ITestAdaptor test)
            {
            }

            /// <summary>
            /// [기능]: 실패한 개별 테스트의 이름과 원인을 기록합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-14
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 실패 진단 로그를 추가했습니다.
            /// </summary>
            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.TestStatus == TestStatus.Failed)
                {
                    Debug.LogError($"[ProjectTestRunnerMenu] 테스트 실패: {result.FullName} - {result.Message}");
                }
            }
        }
        #endregion
    }
}
