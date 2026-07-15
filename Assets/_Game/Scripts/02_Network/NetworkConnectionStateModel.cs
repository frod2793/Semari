using System;

namespace GW_Devpirot.Network
{
    #region 네트워크 연결 상태 (Network Connection State)

    /// <summary>
    /// [기능]: 로비 진입부터 인게임과 복구까지 네트워크 연결 생명주기 상태를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum NetworkConnectionState
    {
        Idle,
        JoiningLobby,
        Lobby,
        CreatingRoom,
        JoiningRoom,
        RoomWaiting,
        LoadingGame,
        InGame,
        Disconnecting,
        Recovering
    }

    /// <summary>
    /// [기능]: 네트워크 비동기 작업의 종료 상태를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum NetworkOperationStatus
    {
        Success,
        Failed,
        Cancelled,
        Rejected
    }

    #endregion

    #region 네트워크 작업 결과 (Network Operation Result)

    /// <summary>
    /// [기능]: 네트워크 명령의 성공, 실패, 취소 및 중복 거절 결과를 ViewModel에 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct NetworkOperationResult
    {
        #region 프로퍼티 (Properties)

        public NetworkOperationStatus Status { get; }
        public string Message { get; }
        public bool IsSuccess => Status == NetworkOperationStatus.Success;

        #endregion

        #region 초기화 (Initialization)

        /// <summary>
        /// [기능]: 네트워크 작업 결과를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 작업 결과 계약을 추가했습니다.
        /// </summary>
        private NetworkOperationResult(NetworkOperationStatus status, string message)
        {
            Status = status;
            Message = message ?? string.Empty;
        }

        #endregion

        #region 생성 메서드 (Factory Methods)

        /// <summary>
        /// [기능]: 성공 결과를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 성공 결과 팩토리를 추가했습니다.
        /// </summary>
        public static NetworkOperationResult Success(string message = "")
        {
            return new NetworkOperationResult(NetworkOperationStatus.Success, message);
        }

        /// <summary>
        /// [기능]: 실패 결과를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실패 결과 팩토리를 추가했습니다.
        /// </summary>
        public static NetworkOperationResult Failed(string message)
        {
            return new NetworkOperationResult(NetworkOperationStatus.Failed, message);
        }

        /// <summary>
        /// [기능]: 취소 결과를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 취소 결과 팩토리를 추가했습니다.
        /// </summary>
        public static NetworkOperationResult Cancelled(string message)
        {
            return new NetworkOperationResult(NetworkOperationStatus.Cancelled, message);
        }

        /// <summary>
        /// [기능]: 현재 상태에서 허용되지 않은 요청의 거절 결과를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 및 상태 거절 결과 팩토리를 추가했습니다.
        /// </summary>
        public static NetworkOperationResult Rejected(string message)
        {
            return new NetworkOperationResult(NetworkOperationStatus.Rejected, message);
        }

        #endregion
    }

    #endregion

    #region 연결 상태 모델 (Connection State Model)

    /// <summary>
    /// [기능]: 현재 네트워크 연결 상태를 보관하고 단방향 상태 변경 이벤트를 발행합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class NetworkConnectionStateModel
    {
        #region 이벤트 (Events)

        public event Action<NetworkConnectionState, NetworkConnectionState> OnStateChanged;

        #endregion

        #region 프로퍼티 (Properties)

        public NetworkConnectionState CurrentState { get; private set; } = NetworkConnectionState.Idle;
        public bool IsBusy => CurrentState == NetworkConnectionState.JoiningLobby
            || CurrentState == NetworkConnectionState.CreatingRoom
            || CurrentState == NetworkConnectionState.JoiningRoom
            || CurrentState == NetworkConnectionState.LoadingGame
            || CurrentState == NetworkConnectionState.Disconnecting
            || CurrentState == NetworkConnectionState.Recovering;

        #endregion

        #region 공개 메서드 (Public Methods)

        /// <summary>
        /// [기능]: 네트워크 연결 상태를 변경하고 이전 및 현재 상태를 구독자에게 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 연결 상태 변경 이벤트를 추가했습니다.
        /// </summary>
        public void ChangeState(NetworkConnectionState nextState)
        {
            if (CurrentState == nextState)
            {
                return;
            }

            NetworkConnectionState previousState = CurrentState;
            CurrentState = nextState;
            OnStateChanged?.Invoke(previousState, nextState);
        }

        #endregion
    }

    #endregion
}
