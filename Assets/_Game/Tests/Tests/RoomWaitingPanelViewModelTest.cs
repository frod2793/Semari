using NUnit.Framework;
using GW_Devpirot.UI;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using Fusion;
using System.Collections.Generic;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: RoomWaitingPanelViewModel의 비즈니스 로직 및 DI 의존성을 검증하는 EditMode 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class RoomWaitingPanelViewModelTest
    {
        private SessionContextService m_sessionService;
        private RoomWaitingPanelViewModel m_viewModel;
        // NetworkManager는 MonoBehaviour이므로 Mocking 대신 가벼운 인스턴스 사용
        private NetworkManager m_networkManager;
        private GameObject m_testGo;

        [SetUp]
        public void SetUp()
        {
            m_testGo = new GameObject("TestGo");
            m_networkManager = m_testGo.AddComponent<NetworkManager>();
            m_sessionService = new SessionContextService();
            m_viewModel = new RoomWaitingPanelViewModel(m_networkManager, m_sessionService);
        }

        [TearDown]
        public void TearDown()
        {
            m_viewModel.Dispose();
            Object.DestroyImmediate(m_testGo);
        }

        /// <summary>
        /// [시나리오]: 표시 이름 결정 시 SessionContextService를 최우선으로 사용하는지 검증합니다.
        /// </summary>
        [Test]
        public void Test_001_GetDisplayName_PrioritizesSessionService()
        {
            // [Arrange]
            string sessionNickname = "SessionUser";
            string managerNickname = "ManagerUser";
            
            m_sessionService.SetLocalNickname(sessionNickname);
            m_networkManager.LocalNickname = managerNickname;

            // 리플렉션으로 프라이빗 메서드 호출 (UI 갱신 로직 검증용)
            var runnerGo = new GameObject("Runner");
            var runner = runnerGo.AddComponent<NetworkRunner>();
            var method = typeof(RoomWaitingPanelViewModel).GetMethod("GetPlayerDisplayName", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            // [Act]
            var result = (string)method.Invoke(m_viewModel, new object[] { runner.LocalPlayer, runner });

            // [Assert]
            NUnit.Framework.Assert.AreEqual(sessionNickname, result, "SessionContextService의 닉네임이 우선되어야 합니다.");
            
            Object.DestroyImmediate(runnerGo);
        }

        /// <summary>
        /// [시나리오]: Dispose 호출 시 이벤트 구독이 정상적으로 해제되는지 (간접적으로) 검증합니다.
        /// </summary>
        [Test]
        public void Test_002_Dispose_Success()
        {
            // [Act & Assert]
            NUnit.Framework.Assert.DoesNotThrow(() => m_viewModel.Dispose(), "Dispose 호출 시 예외가 발생하지 않아야 합니다.");
        }
    }
}
