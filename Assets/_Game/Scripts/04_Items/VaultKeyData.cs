using GW_Devpirot.Data;
using UnityEngine;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 금고 열쇠의 색상과 가방 저장 제한을 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "VaultKey", menuName = "GW_Devpirot/Vault Key Data")]
    public sealed class VaultKeyData : ItemData
    {
        [SerializeField] private VaultKeyColor m_color;

        public VaultKeyColor Color => m_color;

        /// <summary>
        /// [기능]: 금고 열쇠가 가방 저장 가능으로 잘못 설정된 경우 에디터 오류를 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 런타임 값을 변경하지 않는 열쇠 저장 정책 검증을 추가했습니다.
        /// </summary>
        private void OnValidate()
        {
            if (CanStoreInBag)
            {
                Debug.LogError("[VaultKeyData] 금고 열쇠는 가방 저장 불가로 설정해야 합니다.", this);
            }
        }
    }
}
