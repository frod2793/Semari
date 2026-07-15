using GW_Devpirot.Network;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 네트워크 상태 전이, 작업 결과 및 잠금방 토큰 검증 규칙을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class NetworkPolicyTests
    {
        #region 연결 상태 검증 (Connection State Validation)

        /// <summary>
        /// [기능]: 연결 상태 변경 시 이전 상태와 다음 상태가 한 번만 전달되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 연결 FSM 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ChangeState_RaisesSingleTransitionEvent()
        {
            NetworkConnectionStateModel model = new NetworkConnectionStateModel();
            int eventCount = 0;
            NetworkConnectionState previous = NetworkConnectionState.Idle;
            NetworkConnectionState current = NetworkConnectionState.Idle;
            model.OnStateChanged += (from, to) =>
            {
                eventCount++;
                previous = from;
                current = to;
            };

            model.ChangeState(NetworkConnectionState.JoiningLobby);
            model.ChangeState(NetworkConnectionState.JoiningLobby);

            Assert.AreEqual(1, eventCount);
            Assert.AreEqual(NetworkConnectionState.Idle, previous);
            Assert.AreEqual(NetworkConnectionState.JoiningLobby, current);
            Assert.IsTrue(model.IsBusy);
        }

        #endregion

        #region 잠금방 검증 (Locked Room Validation)

        /// <summary>
        /// [기능]: 올바른 비밀번호 토큰만 호스트의 해시 검증을 통과하는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 클라이언트 로컬 비교가 아닌 호스트 토큰 검증 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Validate_AcceptsOnlyMatchingConnectionToken()
        {
            RoomAccessValidator validator = new RoomAccessValidator();
            string passwordHash = validator.CreatePasswordHash("CorrectPassword");

            Assert.IsTrue(validator.Validate(
                validator.CreateConnectionToken("CorrectPassword"),
                passwordHash));
            Assert.IsFalse(validator.Validate(
                validator.CreateConnectionToken("WrongPassword"),
                passwordHash));
            Assert.IsFalse(validator.Validate(null, passwordHash));
        }

        /// <summary>
        /// [기능]: 비밀번호가 없는 공개방은 빈 토큰도 허용하는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 공개방 연결 토큰 경계값 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Validate_UnlockedRoomAcceptsEmptyToken()
        {
            RoomAccessValidator validator = new RoomAccessValidator();

            Assert.IsTrue(validator.Validate(null, string.Empty));
        }

        #endregion

        #region 작업 결과 검증 (Operation Result Validation)

        /// <summary>
        /// [기능]: 중복 거절 결과가 성공으로 처리되지 않는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: UI 로딩 복구를 위한 명시적 거절 결과 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void RejectedResult_IsNotSuccess()
        {
            NetworkOperationResult result = NetworkOperationResult.Rejected("중복 요청");

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(NetworkOperationStatus.Rejected, result.Status);
            Assert.AreEqual("중복 요청", result.Message);
        }

        #endregion
    }
}
