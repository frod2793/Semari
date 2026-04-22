using Fusion;
using UnityEngine;
using VContainer;
using GW_Devpirot.Systems;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [설명]: 플레이어의 영구적인 데이터(닉네임 등)를 관리하는 네트워크 객체입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkPlayerInfo : NetworkBehaviour
    {
        #region 정적 필드 및 이벤트
        // [최적화] 빠른 접근을 위한 전역 리스트 (FindObjectsByType 호출 방지)
        public static readonly System.Collections.Generic.List<NetworkPlayerInfo> SpawnedInstances = new System.Collections.Generic.List<NetworkPlayerInfo>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void OnDomainReload() => SpawnedInstances.Clear();

        public static event System.Action<NetworkPlayerInfo> OnNicknameChanged;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 플레이어의 닉네임 데이터입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnNicknameChangedCallback))]
        public NetworkString<_16> Nickname { get; set; }
        #endregion

        #region 내부 변수
        /// <summary>
        /// [설명]: VContainer를 통해 주입된 전역 네트워크 매니저입니다.
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }

        /// <summary>
        /// [설명]: VContainer를 통해 주입된 세션 컨텍스트 서비스입니다.
        /// </summary>
        [Inject]
        public SessionContextService SessionContext { get; set; }

        private ChangeDetector m_changeDetector;
        #endregion

        #region 유니티 생명주기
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
                string myNick = "Player";

                // [Refactor]: SessionContextService에서 닉네임을 최우선으로 가져옵니다.
                if (SessionContext != null && !string.IsNullOrEmpty(SessionContext.LocalSession.Nickname))
                {
                    myNick = SessionContext.LocalSession.Nickname;
                }
                else if (NetworkManagerInjected != null && !string.IsNullOrEmpty(NetworkManagerInjected.LocalNickname))
                {
                    myNick = NetworkManagerInjected.LocalNickname;
                }

                RPC_SetNickname(myNick);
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

        #region 공개 메서드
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
