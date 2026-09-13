using System.Collections.Generic;
using UnityEngine;

namespace GW_Devpirot.Items.Lab
{
    /// <summary>
    /// [기능]: 연구소 월드 아이템의 물리, 상호작용, 드롭 및 진행 조건 데이터를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "LabItem", menuName = "GW_Devpirot/Lab Item Data")]
    public sealed class LabItemData : ItemData
    {
        [Header("연구소 물리 설정 (Lab Physics)")]
        [SerializeField] private float m_gravityScale;
        [SerializeField] private bool m_usesCollision = true;

        [Header("연구소 상호작용 설정 (Lab Interaction)")]
        [SerializeField] private bool m_isPickable = true;
        [SerializeField] private bool m_isDestructible;
        [SerializeField] private int m_maxHealth;

        [Header("연구소 드롭 설정 (Lab Drop)")]
        [SerializeField] private WeightedEmojiDropTable m_dropTable;
        [SerializeField, Min(0)] private int m_dropCount;

        [Header("연구소 진행 설정 (Lab Progression)")]
        [SerializeField] private LabKeyIdentity m_labKeyIdentity;
        [SerializeField] private LabItemAvailability m_availability;
        [SerializeField, Tooltip("그래픽카드 또는 RAM 보상 아이템인지 여부입니다.")]
        private bool m_isVaultReward;

        public float GravityScale => m_gravityScale;
        public bool UsesCollision => m_usesCollision;
        public bool IsPickable => m_isPickable;
        public bool IsDestructible => m_isDestructible;
        public int MaxHealth => m_maxHealth;
        public int HitsToDestroy => ID is 1141 or 1142 ? 3 : 0;
        public WeightedEmojiDropTable DropTable => m_dropTable;
        public int DropCount => m_dropCount;
        public LabKeyIdentity LabKeyIdentity => m_labKeyIdentity;
        public LabItemAvailability Availability => m_availability;
        public bool IsVaultReward => m_isVaultReward;

        /// <summary>
        /// [기능]: 연구소 아이템 설정의 설계 규칙을 순수 오류 목록으로 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: Antigravity
        /// [수정 내용]: Confluence 카탈로그 계약에 맞춘 물리, 파괴, 드롭, 판매, 열쇠 및 금고 보상 정합성 검증을 갱신했습니다.
        /// </summary>
        public IReadOnlyList<string> ValidateConfiguration()
        {
            List<string> errors = new List<string>();

            if (m_gravityScale < 0f)
            {
                errors.Add("중력 배율은 음수일 수 없습니다.");
            }

            if (m_isDestructible && m_maxHealth <= 0)
            {
                errors.Add("파괴 가능 아이템의 최대 체력은 양수여야 합니다.");
            }

            if (m_dropCount < 0 || (m_dropCount > 0) != (m_dropTable != null))
            {
                errors.Add("드롭 개수와 드롭 테이블 설정이 일치해야 합니다.");
            }

            if (!CanStoreInBag && SellPrice > 0)
            {
                errors.Add("가방에 저장할 수 없는 아이템의 판매가는 0이어야 합니다.");
            }

            if (m_labKeyIdentity != LabKeyIdentity.None && (CanStoreInBag || m_isDestructible))
            {
                errors.Add("연구소 열쇠는 가방 저장 및 파괴가 불가능해야 합니다.");
            }

            if (m_availability == LabItemAvailability.AfterVaultOpened && !m_isVaultReward)
            {
                errors.Add("금고 개방 후 아이템은 그래픽카드 또는 RAM 보상이어야 합니다.");
            }

            return errors;
        }

        /// <summary>
        /// [기능]: 에디터에서 잘못된 연구소 아이템 설정을 변경하지 않고 오류로 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 순수 검증 결과별 컨텍스트 오류 로그를 추가했습니다.
        /// </summary>
        private void OnValidate()
        {
            foreach (string error in ValidateConfiguration())
            {
                Debug.LogError($"[LabItemData] {error}", this);
            }
        }
    }
}
