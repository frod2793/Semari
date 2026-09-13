using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Fusion;

namespace GW_Devpirot.Network
{
    #region 세션 상수 및 상태 (Session Constants and State)

    /// <summary>
    /// [기능]: Fusion 세션 공개 속성의 키를 단일 위치에서 관리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoomSessionPropertyKeys
    {
        public const string HostName = "HostName";
        public const string RoomPhase = "RoomPhase";
        public const string AllowQuickJoin = "AllowQuickJoin";
        public const string IsLocked = "IsLocked";
        public const string RoomDisplayName = "RoomDisplayName";
        public const string RoomVersion = "RoomVersion";
        public const string TestMode = "TestMode";
    }

    /// <summary>
    /// [기능]: 방의 대기, 씬 전환 및 인게임 진행 상태를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum RoomPhase
    {
        Waiting = 0,
        LoadingGame = 1,
        InGame = 2
    }

    /// <summary>
    /// [기능]: 플레이어가 대기실 참가부터 인게임 스폰까지 거치는 네트워크 상태를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum PlayerRoomState
    {
        Connected = 0,
        ProfileReady = 1,
        Ready = 2,
        SceneLoading = 3,
        SceneLoaded = 4,
        Spawned = 5
    }

    #endregion

    #region 방 생성 DTO (Room Creation DTO)

    /// <summary>
    /// [기능]: 설정형 및 빠른 방 생성에 필요한 값을 씬과 View에 독립적인 데이터로 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoomCreateOptionsDTO
    {
        public string RoomName { get; set; }
        public string Password { get; set; }
        public int MaxPlayers { get; set; } = 4;
        public bool AllowQuickJoin { get; set; } = true;
        public bool IsTestMode { get; set; }
    }

    #endregion

    #region 빠른 참가 정책 (Quick Join Policy)

    /// <summary>
    /// [기능]: 빠른 참가 후보 판정과 선택 계약을 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface IQuickJoinPolicy
    {
        bool IsEligible(SessionInfo session);
        bool TrySelect(IReadOnlyList<SessionInfo> sessions, out SessionInfo selectedSession);
    }

    /// <summary>
    /// [기능]: 빠른 참가 허용 대기방 중 수용 인원이 가장 많이 찬 방을 우선 선택합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class QuickJoinPolicy : IQuickJoinPolicy
    {
        /// <summary>
        /// [기능]: 세션이 빠른 참가 조건을 모두 만족하는지 검사합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잠금, 진행 상태, 정원 및 명시적 허용 여부 검사를 추가했습니다.
        /// </summary>
        public bool IsEligible(SessionInfo session)
        {
            if (session == null || !session.IsValid || !session.IsOpen || !session.IsVisible)
            {
                return false;
            }

            if (session.PlayerCount >= session.MaxPlayers)
            {
                return false;
            }

            if (!TryGetInt(session, RoomSessionPropertyKeys.AllowQuickJoin, out int allowQuickJoin)
                || allowQuickJoin != 1)
            {
                return false;
            }

            if (!TryGetInt(session, RoomSessionPropertyKeys.RoomPhase, out int roomPhase)
                || roomPhase != (int)RoomPhase.Waiting)
            {
                return false;
            }

            if (TryGetInt(session, RoomSessionPropertyKeys.IsLocked, out int isLocked) && isLocked == 1)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// [기능]: 빠른 참가 후보 중 현재 인원이 가장 많은 세션을 선택합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자동 방 생성을 제거하고 명시적 후보 선택 정책을 추가했습니다.
        /// </summary>
        public bool TrySelect(IReadOnlyList<SessionInfo> sessions, out SessionInfo selectedSession)
        {
            selectedSession = null;
            if (sessions == null)
            {
                return false;
            }

            for (int index = 0; index < sessions.Count; index++)
            {
                SessionInfo candidate = sessions[index];
                if (!IsEligible(candidate))
                {
                    continue;
                }

                if (selectedSession == null || candidate.PlayerCount > selectedSession.PlayerCount)
                {
                    selectedSession = candidate;
                }
            }

            return selectedSession != null;
        }

        /// <summary>
        /// [기능]: 세션 속성에서 정수 값을 안전하게 읽습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 세션 필터용 정수 변환을 추가했습니다.
        /// </summary>
        private static bool TryGetInt(SessionInfo session, string key, out int value)
        {
            value = 0;
            if (session.Properties == null || !session.Properties.TryGetValue(key, out SessionProperty property))
            {
                return false;
            }

            value = property;
            return true;
        }
    }

    #endregion

    #region 방 접근 검증 (Room Access Validation)

    /// <summary>
    /// [기능]: 연결 토큰과 호스트가 보유한 비밀번호 해시를 검증하는 계약입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface IRoomAccessValidator
    {
        string CreatePasswordHash(string password);
        byte[] CreateConnectionToken(string password);
        bool Validate(byte[] connectionToken, string expectedPasswordHash);
    }

    /// <summary>
    /// [기능]: 공개 세션 속성에 비밀번호를 저장하지 않고 연결 토큰을 호스트에서 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoomAccessValidator : IRoomAccessValidator
    {
        private const int k_MaxPasswordLength = 32;

        /// <summary>
        /// [기능]: 비밀번호를 SHA-256 해시 문자열로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 호스트 전용 비밀번호 비교 값을 추가했습니다.
        /// </summary>
        public string CreatePasswordHash(string password)
        {
            string normalizedPassword = NormalizePassword(password);
            if (string.IsNullOrEmpty(normalizedPassword))
            {
                return string.Empty;
            }

            byte[] source = Encoding.UTF8.GetBytes(normalizedPassword);
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(source);
                return BitConverter.ToString(hash).Replace("-", string.Empty);
            }
        }

        /// <summary>
        /// [기능]: 참가 비밀번호를 Fusion 연결 토큰 바이트 배열로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 클라이언트 참가 인증 토큰 생성을 추가했습니다.
        /// </summary>
        public byte[] CreateConnectionToken(string password)
        {
            string normalizedPassword = NormalizePassword(password);
            if (string.IsNullOrEmpty(normalizedPassword))
            {
                return null;
            }

            return Encoding.UTF8.GetBytes(normalizedPassword);
        }

        /// <summary>
        /// [기능]: 연결 토큰의 비밀번호가 호스트의 기대 해시와 일치하는지 검사합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 서버 권한 잠금방 검증을 추가했습니다.
        /// </summary>
        public bool Validate(byte[] connectionToken, string expectedPasswordHash)
        {
            if (string.IsNullOrEmpty(expectedPasswordHash))
            {
                return true;
            }

            if (connectionToken == null || connectionToken.Length == 0)
            {
                return false;
            }

            string password = Encoding.UTF8.GetString(connectionToken);
            string actualHash = CreatePasswordHash(password);
            return string.Equals(actualHash, expectedPasswordHash, StringComparison.Ordinal);
        }

        /// <summary>
        /// [기능]: 비밀번호 공백과 최대 길이를 일관되게 정규화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비밀번호 입력 경계값 처리를 추가했습니다.
        /// </summary>
        private static string NormalizePassword(string password)
        {
            string normalizedPassword = password == null ? string.Empty : password.Trim();
            if (normalizedPassword.Length > k_MaxPasswordLength)
            {
                normalizedPassword = normalizedPassword.Substring(0, k_MaxPasswordLength);
            }

            return normalizedPassword;
        }
    }

    #endregion

    #region 서버 참가 승인 정책 (Server Join Acceptance Policy)

    /// <summary>
    /// [기능]: 서버 권한에서 세션 진행 상태, 씬 전환 게이트 및 비밀번호를 통합 검증하여 신규 연결 요청 수락 여부를 판정합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoomSessionPolicy
    {
        /// <summary>
        /// [기능]: 서버 권위 상태와 전환 게이트를 검사하여 신규 참가를 수락할 수 있는 세션 상태인지 판정합니다.
        /// </summary>
        public static bool CanAcceptConnection(
            bool isCurrentRunner,
            bool isServer,
            bool isSceneTransitionInProgress,
            RoomPhase authoritativeRoomPhase)
        {
            if (!isCurrentRunner || !isServer || isSceneTransitionInProgress)
            {
                return false;
            }

            return authoritativeRoomPhase == RoomPhase.Waiting;
        }

        /// <summary>
        /// [기능]: 권위 세션 상태와 비밀번호 검증을 결합하여 참가 요청의 최종 수락 여부를 결정합니다.
        /// </summary>
        public static bool CanAcceptConnectRequest(
            bool isCurrentRunner,
            bool isServer,
            bool isSceneTransitionInProgress,
            RoomPhase authoritativeRoomPhase,
            byte[] token,
            string expectedPasswordHash,
            IRoomAccessValidator validator)
        {
            if (!CanAcceptConnection(isCurrentRunner, isServer, isSceneTransitionInProgress, authoritativeRoomPhase))
            {
                return false;
            }

            return validator == null
                ? string.IsNullOrEmpty(expectedPasswordHash)
                : validator.Validate(token, expectedPasswordHash);
        }
    }

    #endregion
}
