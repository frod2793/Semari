using NUnit.Framework;
using GW_Devpirot.Systems;
using Fusion;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: SessionContextService 및 PlayerSessionDTO의 데이터 흐름을 검증하는 EditMode 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [TestFixture]
    public class SessionContextServiceTest
    {
        private SessionContextService m_service;

        [SetUp]
        public void SetUp()
        {
            m_service = new SessionContextService();
        }

        /// <summary>
        /// [시나리오]: 닉네임을 설정했을 때 로컬 세션 DTO에 즉시 반영되는지 검증합니다.
        /// </summary>
        [Test]
        public void Test_001_SetNickname_ReflectsInLocalSession()
        {
            // [Arrange]
            string testNickname = "Antigravity_Tester";

            // [Act]
            m_service.SetLocalNickname(testNickname);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(testNickname, m_service.LocalSession.Nickname, "로컬 세션의 닉네임이 설정된 값과 일치해야 합니다.");
        }

        /// <summary>
        /// [시나리오]: 서비스 초기화 시 닉네임이 기본적으로 비어있거나 null인지 검증합니다.
        /// </summary>
        [Test]
        public void Test_002_InitialNickname_IsEmpty()
        {
            // [Assert]
            NUnit.Framework.Assert.IsTrue(string.IsNullOrEmpty(m_service.LocalSession.Nickname), "초기 닉네임은 비어있어야 합니다.");
        }

        /// <summary>
        /// [시나리오]: 원격 플레이어 데이터를 업데이트하고 정상적으로 조회할 수 있는지 검증합니다.
        /// </summary>
        [Test]
        public void Test_003_UpdateRemote_CanBeRetrieved()
        {
            // [Arrange]
            var playerRef = PlayerRef.FromIndex(5);
            var data = new PlayerSessionDTO { Nickname = "RemotePlayer" };

            // [Act]
            m_service.UpdateRemoteSession(playerRef, data);

            // [Assert]
            var retrieved = m_service.GetSessionData(playerRef, false);
            NUnit.Framework.Assert.IsNotNull(retrieved, "저장된 원격 세션 데이터를 조회할 수 있어야 합니다.");
            NUnit.Framework.Assert.AreEqual("RemotePlayer", retrieved.Nickname);
        }

        /// <summary>
        /// [시나리오]: 존재하지 않는 플레이어 조회 시 null을 반환하는지 검증합니다.
        /// </summary>
        [Test]
        public void Test_004_GetSession_NullForUnknownPlayer()
        {
            // [Arrange]
            var unknownPlayer = PlayerRef.FromIndex(99);

            // [Act]
            var result = m_service.GetSessionData(unknownPlayer, false);

            // [Assert]
            NUnit.Framework.Assert.IsNull(result, "존재하지 않는 원격 플레이어는 null을 반환해야 합니다.");
        }

        /// <summary>
        /// [기능]: 인게임 정산 소지금이 로컬 세션 DTO에 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 지갑 씬 전환 데이터 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Test_005_SetWallet_ReflectsInLocalSession()
        {
            m_service.SetLocalWallet(620);

            NUnit.Framework.Assert.AreEqual(620, m_service.LocalSession.Wallet);
        }

        /// <summary>
        /// [기능]: 원격 세션 초기화가 로컬 DTO를 훼손하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로컬·원격 데이터 격리 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Test_006_ClearRemoteSessions_PreservesLocalSession()
        {
            PlayerRef remotePlayer = PlayerRef.FromIndex(5);
            m_service.SetLocalNickname("LocalPlayer");
            m_service.SetLocalWallet(100);
            m_service.UpdateRemoteSession(remotePlayer, new PlayerSessionDTO { Nickname = "RemotePlayer" });

            m_service.ClearRemoteSessions();

            NUnit.Framework.Assert.AreEqual("LocalPlayer", m_service.LocalSession.Nickname);
            NUnit.Framework.Assert.AreEqual(100, m_service.LocalSession.Wallet);
            NUnit.Framework.Assert.IsNull(m_service.GetSessionData(remotePlayer, false));
        }

        /// <summary>
        /// [기능]: 로컬 조회 플래그가 전달되면 PlayerRef와 무관하게 로컬 DTO를 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로컬 세션 조회 정책 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Test_007_GetSessionData_LocalFlag_ReturnsLocalDTO()
        {
            PlayerSessionDTO result = m_service.GetSessionData(PlayerRef.FromIndex(99), true);

            NUnit.Framework.Assert.AreSame(m_service.LocalSession, result);
        }
    }
}
