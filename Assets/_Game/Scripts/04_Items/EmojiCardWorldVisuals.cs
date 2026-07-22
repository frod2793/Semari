using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 월드에 배치된 이모지 카드의 시각적 요소를 ItemData에 맞춰 자동 동기화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(ItemPickup))]
    [ExecuteAlways]
    public class EmojiCardWorldVisuals : MonoBehaviour
    {
        #region 에디터 설정
        [SerializeField, Tooltip("카드의 아이콘을 표시할 MeshRenderer (자식 또는 자신)")]
        private MeshRenderer m_targetRenderer;
        
        [SerializeField, Tooltip("아이콘 스프라이트를 텍스처로 적용할 매테리얼의 속성 이름")]
        private string m_mainTexProperty = "_MainTex";
        #endregion

        #region 내부 변수
        private ItemPickup m_pickup;
        private MaterialPropertyBlock m_propBlock;
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_pickup = GetComponent<ItemPickup>();
            if (m_targetRenderer == null) m_targetRenderer = GetComponent<MeshRenderer>();
        }

        private void OnEnable()
        {
            UpdateVisuals();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            // 에디터에서 데이터 변경 시 즉시 반영
            UnityEditor.EditorApplication.delayCall += () => {
                if (this == null) return;
                UpdateVisuals();
            };
        }
#endif
        #endregion

        #region 비즈니스 로직
        /// <summary>
        /// [설명]: ItemPickup에 설정된 ItemData를 기반으로 가시성을 업데이트합니다.
        /// </summary>
        public void UpdateVisuals()
        {
            if (m_pickup == null) m_pickup = GetComponent<ItemPickup>();
            if (m_targetRenderer == null) m_targetRenderer = GetComponent<MeshRenderer>();

            var itemData = m_pickup.ItemData;
            if (itemData == null || m_targetRenderer == null) return;

            // MaterialPropertyBlock을 사용하여 개별 모델에 텍스처 적용 (드로우콜 최적화)
            if (m_propBlock == null) m_propBlock = new MaterialPropertyBlock();
            
            m_targetRenderer.GetPropertyBlock(m_propBlock);

            // ItemData의 아이콘 또는 데칼 스프라이트를 텍스처로 사용
            Sprite icon = itemData.Icon;
            if (icon != null)
            {
                var emojiData = itemData as EmojiCardData;
                if (emojiData != null
                    && emojiData.CardMeshMaterial != null
                    && m_targetRenderer.sharedMaterial != emojiData.CardMeshMaterial)
                {
                    m_targetRenderer.sharedMaterial = emojiData.CardMeshMaterial;
                }

                m_propBlock.SetTexture(m_mainTexProperty, icon.texture);
                Rect textureRect = icon.textureRect;
                Vector4 atlasTransform = new Vector4(
                    textureRect.width / icon.texture.width,
                    textureRect.height / icon.texture.height,
                    textureRect.x / icon.texture.width,
                    textureRect.y / icon.texture.height);
                m_propBlock.SetVector(m_mainTexProperty + "_ST", atlasTransform);
                m_targetRenderer.SetPropertyBlock(m_propBlock);
            }
        }
        #endregion
    }
}
