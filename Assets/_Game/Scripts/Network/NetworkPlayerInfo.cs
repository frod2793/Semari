using Fusion;
using UnityEngine;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 플레이어의 영구적인 데이터(닉네임 등)를 관리하는 네트워크 객체입니다.
    /// 캐릭터(Avatar)가 스폰되지 않은 로비/대기실에서도 존재해야 합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-19
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: Fusion 1.x 호환성 패치 및 최적화(OnChanged 적용, 정적 리스트 도입)
    /// </summary>
    public class NetworkPlayerInfo : NetworkBehaviour
    {
        #region 정적 필드 및 이벤트 (Static Fields & Events)
        // [최적화] 빠른 접근을 위한 전역 리스트 (FindObjectsByType 호출 방지)
        public static readonly System.Collections.Generic.List<NetworkPlayerInfo> SpawnedInstances = new System.Collections.Generic.List<NetworkPlayerInfo>();

        public static event System.Action<NetworkPlayerInfo> OnNicknameChanged;
        #endregion

        #region 네트워크 프로퍼티 (Network Properties)
        [Networked, OnChangedRender(nameof(OnNicknameChangedCallback))]
        public NetworkString<_16> Nickname { get; set; }
        #endregion

        #region 유니티 및 네트워크 생명주기 (Lifecycle)
        /// <summary>
        /// [기능]: 객체 스폰 시 초기화 및 정적 리스트 등록을 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-01-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: SpawnedInstances 등록 및 초기 닉네임 설정 로직 최적화
        /// </summary>
        public override void Spawned()
        {
            // 실행 등록
            SpawnedInstances.Add(this);

            // 로컬 플레이어라면 즉시 닉네임 설정
            if (Object.HasInputAuthority)
            {
                if (NetworkManager.Instance != null && !string.IsNullOrEmpty(NetworkManager.Instance.LocalNickname))
                {
                    string myNick = NetworkManager.Instance.LocalNickname;
                    RPC_SetNickname(myNick);
                }
            }
            
            // 씬 전환 시 유지
            DontDestroyOnLoad(gameObject);
            
            // 로컬 UI 업데이트를 위한 초기 콜백
            OnNicknameChanged?.Invoke(this);
        }

        /// <summary>
        /// [기능]: 객체 파괴 시 정적 리스트에서 제거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-01-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: SpawnedInstances 해제 로직 추가
        /// </summary>
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            // 실행 등록 해제
            SpawnedInstances.Remove(this);
            base.Despawned(runner, hasState);
        }
        #endregion

        #region RPC 및 콜백 (RPCs & Callbacks)
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_SetNickname(string name)
        {
            Nickname = name;
        }
        // [Fusion 1.x] OnChangedRender 인스턴스 콜백
        public void OnNicknameChangedCallback()
        {
            OnNicknameChanged?.Invoke(this);
        }

        private void OnNicknameChangedLocal()
        {
            OnNicknameChanged?.Invoke(this);
        }
        #endregion
    }
}
