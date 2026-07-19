using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 입력 권한 플레이어가 수신한 개인 라운드 단서를 보관합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerRoundClueHandler : NetworkBehaviour
    {
        private readonly List<RoundClueDTO> m_clues = new List<RoundClueDTO>();

        public IReadOnlyList<RoundClueDTO> Clues => m_clues;

        /// <summary>현재 세션에서 단서 payload가 성공적으로 적용된 횟수를 반환합니다.</summary>
        public int ReceivedCluesRevision { get; private set; }
        public event Action<IReadOnlyList<RoundClueDTO>> CluesChanged;

        /// <summary>
        /// [기능]: 상태 권한에서 전달된 개인 단서로 현재 목록을 교체합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 개인 라운드 단서 수신 계약을 구현했습니다.
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        public void RPC_ReceiveRoundClues(RoundClueDTO[] clues)
        {
            ApplyClues(clues);
        }

        /// <summary>
        /// [기능]: 검증된 개인 단서로 현재 목록을 원자적으로 교체합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: RPC와 상태 변경 경계를 분리했습니다.
        /// </summary>
        internal void ApplyClues(RoundClueDTO[] clues)
        {
            ValidateUniqueKinds(clues);
            m_clues.Clear();
            if (clues != null)
            {
                m_clues.AddRange(clues);
            }

            ReceivedCluesRevision++;
            CluesChanged?.Invoke(m_clues);
        }

        /// <summary>
        /// [기능]: 새 세션을 시작할 때 이전 라운드 단서를 제거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 세션 재시작 초기화 경로를 추가했습니다.
        /// </summary>
        public void ClearClues()
        {
            m_clues.Clear();
            ReceivedCluesRevision = 0;
            CluesChanged?.Invoke(m_clues);
        }

        private static void ValidateUniqueKinds(IReadOnlyList<RoundClueDTO> clues)
        {
            if (clues == null)
            {
                return;
            }

            var kinds = new HashSet<RoundClueKind>();
            for (int index = 0; index < clues.Count; index++)
            {
                if (!kinds.Add(clues[index].Kind))
                {
                    throw new ArgumentException("단서 종류는 중복될 수 없습니다.", nameof(clues));
                }
            }
        }
    }
}
