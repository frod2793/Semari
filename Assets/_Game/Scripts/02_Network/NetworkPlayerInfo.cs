using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Systems;
using UnityEngine;
using VContainer;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 플레이어의 닉네임과 대기실 준비 상태를 서버 권한으로 동기화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkPlayerInfo : NetworkBehaviour
    {
        #region 정적 필드 및 이벤트

        // [최적화] 빠른 접근을 위한 전역 리스트 (FindObjectsByType 호출 방지)
        public static readonly List<NetworkPlayerInfo> SpawnedInstances = new List<NetworkPlayerInfo>();

        public static event Action<NetworkPlayerInfo> OnNicknameChanged;
        public static event Action<NetworkPlayerInfo> OnRoomStateChanged;

        #endregion

        #region 네트워크 프로퍼티

        /// <summary>
        /// [기능]: 플레이어의 화면 표시용 닉네임을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Networked, OnChangedRender(nameof(OnNicknameChangedCallback))]
        public NetworkString<_16> Nickname { get; set; }

        /// <summary>
        /// [기능]: 플레이어의 대기실 준비 및 씬 전환 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Networked, OnChangedRender(nameof(OnRoomStateChangedCallback))]
        public PlayerRoomState RoomState { get; set; }

        #endregion

        #region 주입 프로퍼티

        /// <summary>
        /// [기능]: VContainer를 통해 주입된 전역 네트워크 매니저를 반환하거나 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }

        /// <summary>
        /// [기능]: VContainer를 통해 주입된 세션 컨텍스트 서비스를 반환하거나 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public SessionContextService SessionContext { get; set; }

        #endregion

        #region 정적 초기화

        /// <summary>
        /// [기능]: 도메인 재시작 시 정적 플레이어 캐시를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정적 이벤트와 플레이어 캐시의 플레이 모드 재진입 안전성을 확보했습니다.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void OnDomainReload()
        {
            SpawnedInstances.Clear();
            OnNicknameChanged = null;
            OnRoomStateChanged = null;
        }

        #endregion

        #region 네트워크 생명주기

        /// <summary>
        /// [기능]: 객체 스폰 시 캐시에 등록하고 로컬 프로필을 서버에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 캐시 등록 방지와 프로필 준비 상태 동기화를 추가했습니다.
        /// </summary>
        public override void Spawned()
        {
            if (!SpawnedInstances.Contains(this))
            {
                SpawnedInstances.Add(this);
            }

            if (Object.HasStateAuthority)
            {
                RoomState = PlayerRoomState.Connected;
            }

            if (Object.HasInputAuthority)
            {
                string nickname = ResolveLocalNickname();
                RPC_SetNickname(nickname);
            }

            OnNicknameChanged?.Invoke(this);
            OnRoomStateChanged?.Invoke(this);
        }

        /// <summary>
        /// [기능]: 객체 데스폰 시 정적 플레이어 캐시에서 제거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 캐시 해제 동작을 유지했습니다.
        /// </summary>
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            SpawnedInstances.Remove(this);
            base.Despawned(runner, hasState);
        }

        #endregion

        #region 공개 메서드

        /// <summary>
        /// [기능]: 로컬 플레이어가 준비 상태 변경을 서버 권한 객체에 요청합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 대기실 준비 토글 RPC를 추가했습니다.
        /// </summary>
        public void SetReady(bool isReady)
        {
            if (Object == null || !Object.HasInputAuthority)
            {
                return;
            }

            RPC_SetReady(isReady);
        }

        /// <summary>
        /// [기능]: 서버 권한에서 플레이어 진행 상태를 안전하게 변경합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 전환과 캐릭터 스폰 상태 기록 API를 추가했습니다.
        /// </summary>
        public void SetRoomStateByAuthority(PlayerRoomState roomState)
        {
            if (Object == null || !Object.HasStateAuthority)
            {
                return;
            }

            RoomState = roomState;
        }

        #endregion

        #region RPC

        /// <summary>
        /// [기능]: 입력 권한 플레이어의 닉네임을 서버 권한에서 검증하고 저장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 닉네임 설정 완료 시 프로필 준비 상태로 전환합니다.
        /// </summary>
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_SetNickname(string name)
        {
            string normalizedName = string.IsNullOrWhiteSpace(name) ? "Player" : name.Trim();
            Nickname = normalizedName;
            RoomState = PlayerRoomState.ProfileReady;
        }

        /// <summary>
        /// [기능]: 입력 권한 플레이어의 준비 요청을 서버 권한 상태에 반영합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비와 준비 취소 상태 전환을 추가했습니다.
        /// </summary>
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RPC_SetReady(bool isReady)
        {
            RoomState = isReady ? PlayerRoomState.Ready : PlayerRoomState.ProfileReady;
        }

        #endregion

        #region 변경 콜백

        /// <summary>
        /// [기능]: 닉네임 네트워크 값 변경을 UI 구독자에게 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 닉네임 변경 이벤트 전달을 유지했습니다.
        /// </summary>
        public void OnNicknameChangedCallback()
        {
            OnNicknameChanged?.Invoke(this);
        }

        /// <summary>
        /// [기능]: 준비 및 씬 진행 상태 변경을 UI 구독자에게 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 준비 상태 변경 이벤트를 추가했습니다.
        /// </summary>
        public void OnRoomStateChangedCallback()
        {
            OnRoomStateChanged?.Invoke(this);
        }

        #endregion

        #region 내부 로직

        /// <summary>
        /// [기능]: 세션 컨텍스트와 네트워크 매니저에서 로컬 닉네임을 결정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 닉네임 선택 책임을 별도 메서드로 분리했습니다.
        /// </summary>
        private string ResolveLocalNickname()
        {
            if (SessionContext != null && !string.IsNullOrEmpty(SessionContext.LocalSession.Nickname))
            {
                return SessionContext.LocalSession.Nickname;
            }

            if (NetworkManagerInjected != null && !string.IsNullOrEmpty(NetworkManagerInjected.LocalNickname))
            {
                return NetworkManagerInjected.LocalNickname;
            }

            return "Player";
        }

        #endregion
    }
}
