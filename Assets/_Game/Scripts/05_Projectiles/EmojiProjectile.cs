using UnityEngine;
using Fusion;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Network;
using GW_Devpirot.Items;

namespace GW_Devpirot.Projectiles
{
    /// <summary>
    /// [기능]: 이모지 카드의 물리 동작(투척, 부착)을 처리하는 네트워크 객체입니다.
    /// [작성자]: 윤승종
    /// [수정]: AntiGravity (Collision Layer Auto-Fix & Optimization)
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NetworkTransform))]
    public class EmojiProjectile : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("물리 설정")]
        [SerializeField, Tooltip("벽에 파고들지 않도록 띄우는 거리")] 
        private float m_stickOffset = 0.01f; 

        [SerializeField, Tooltip("충돌 검사 레이어")]
        private LayerMask m_collisionLayer;

        [Header("시각적 설정 (Visual Settings)")]
        [SerializeField, Tooltip("비행 중인 3D 모델 오브젝트")]
        private GameObject m_flyingGraphic;
        
        [SerializeField, Tooltip("부착된 후의 데칼/스프라이트 오브젝트")]
        private GameObject m_decalGraphic;

        [SerializeField, Tooltip("비행 중인 카드 메쉬 렌더러 (매테리얼 교체용)")]
        private MeshRenderer m_cardMeshRenderer;

        [SerializeField, Tooltip("부착된 데칼 스프라이트 렌더러")]
        private SpriteRenderer m_decalSpriteRenderer;

        [Header("콜라이더 설정")]
        [SerializeField, Tooltip("비행 중 사용될 메인 콜라이더")]
        private Collider m_flyingCollider;

        [SerializeField, Tooltip("부착 시 사용될 서드파티 데칼 콜라이더")]
        private DecalCollider.Runtime.DecalCollider m_decalCollider;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 카드가 표면에 부착된 상태인지 여부를 동기화합니다.
        /// </summary>
        [Networked] private NetworkBool IsStuck { get; set; }

        /// <summary>
        /// [설명]: 현재 발사된 투사체의 아이템 ID를 동기화합니다.
        /// </summary>
        [Networked] private int CardItemID { get; set; }
        #endregion

        #region 내부 변수
        /// <summary>
        /// [설명]: 리지드바디 컴포넌트 캐시입니다.
        /// </summary>
        private Rigidbody m_rb;
        #endregion

        #region 초기화
        /// <summary>
        /// [설명]: 투척 시 카드의 정보를 초기화합니다.
        /// </summary>
        /// <param name="itemID">할당할 아이템 ID</param>
        public void Initialize(int itemID)
        {
            CardItemID = itemID;
        }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [설명]: 네트워크 객체 생성 시 호출됩니다.
        /// </summary>
        public override void Spawned()
        {
            m_rb = GetComponent<Rigidbody>();

            // [Fix]: 퓨전 오브젝트 풀링 시 콜라이더 상태 초기화
            if (m_flyingCollider != null) m_flyingCollider.enabled = !IsStuck;
            if (m_decalCollider != null) m_decalCollider.enabled = IsStuck;

            // [Safety] 충돌 레이어가 'Nothing'인 경우 'Everything'으로 강제 설정하여 오동작 방지
            if (m_collisionLayer.value == 0)
            {
                Debug.LogWarning($"[EmojiProjectile] m_collisionLayer가 설정되지 않았습니다(Nothing). 'Everything'으로 임시 설정합니다. 프리팹을 확인해주세요. (Object: {gameObject.name})");
                m_collisionLayer = ~0;
            }

            // [Optimization] 빠른 투사체 터널링 방지
            if (m_rb != null)
            {
                m_rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                m_rb.isKinematic = false; // 풀링 복구 시 물리 상태 초기화
            }

            // 초기 상태 동기화
            if (IsStuck)
            {
                SetStuckState(true);
            }
        }

        /// <summary>
        /// [설명]: 프레임 렌더링 시 호출됩니다. 시각적 동기화를 처리합니다.
        /// </summary>
        public override void Render()
        {
            // 물리 상태 동기화 (isKinematic 상태가 IsStuck과 불일치할 경우 갱신)
            if (m_rb != null && m_rb.isKinematic != IsStuck)
            {
                SetStuckState(IsStuck);
            }

            // 시각적 동기화
            UpdateVisuals();
        }

        /// <summary>
        /// [설명]: 물리 충돌 발생 시 호출됩니다. 투사체의 부착 로직을 트리거합니다.
        /// </summary>
        /// <param name="collision">충돌 정보</param>
        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null) return;
            if (!HasStateAuthority || IsStuck) return;

            // [Filter 1] 플레이어 자신 또는 다른 플레이어 무시
            if (collision.gameObject.CompareTag("Player")) return;

            // [Filter 2] 트리거 콜라이더 무시 (공중에 배치된 보이지 않는 트리거 방지)
            if (collision.collider != null && collision.collider.isTrigger) return;

            // [Filter 3] 충돌 레이어 확인
            if (((1 << collision.gameObject.layer) & m_collisionLayer) == 0) return;

            // [New] 부착 한도 체크: 이미 많은 카드가 부착되어 있다면 파괴 처리
            if (CheckExceedsLimit())
            {
                Debug.Log($"[EmojiProjectile] 부착 한도(12개) 초과로 파괴됩니다. (Owner: {Object.InputAuthority})");
                Runner.Despawn(Object);
                return;
            }

            Debug.Log($"[EmojiProjectile] 충돌 감지! 대상: {collision.gameObject.name} (Layer: {collision.gameObject.layer})");

            // 부착 처리
            IsStuck = true;

            // 위치 및 회전 보정 (전단지 스타일)
            if (collision.contactCount > 0)
            {
                ContactPoint contact = collision.contacts[0];
                Vector3 surfaceNormal = contact.normal;

                // [Action] 위치 설정 (표면 법선 방향으로 극미량만 띄움 - Z-fighting 방지)
                transform.position = contact.point + (surfaceNormal * m_stickOffset);

                // [Action] 회전 설정 (Forward를 벽면 방향(-Normal)으로 설정)
                // 이를 통해 DecalCollider의 ProjectionDirection.Forward가 벽을 정확히 바라보게 함
                // 바닥/천장 등 수직 면에서도 회전이 깨지지 않도록 보조 Up 벡터를 동적 선택합니다.
                Vector3 secondaryUp = Mathf.Abs(Vector3.Dot(surfaceNormal, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
                transform.rotation = Quaternion.LookRotation(-surfaceNormal, secondaryUp);

                // [Parenting] 충돌 대상을 부모로 설정 (동적 오브젝트 대응 및 위치 고정)
                // worldPositionStays를 true로 설정하여 월드 스케일/회전/위치를 유지하며 부모에 귀속시킵니다.
                if (collision.transform != null)
                {
                    transform.SetParent(collision.transform, true);
                }

                // [New]: 서드파티 데칼 콜라이더 리빌드
                if (m_decalCollider != null)
                {
                    // [Optimization]: 정확한 대상 필터링 적용 (다른 벽으로의 번짐 방지)
                    // 충돌한 구체적인 Collider가 있는 오브젝트를 필터로 지정
                    m_decalCollider.targetObjectFilter = collision.collider.gameObject;
                    m_decalCollider.wrapMask = (1 << collision.collider.gameObject.layer);
                    m_decalCollider.RebuildSafe();
                }
            }

            SetStuckState(true);

            // [Sync]: 부착 성공 즉시 아이템 ID 주입
            var stuckPickup = GetComponent<ItemPickup>();
            if (stuckPickup != null) stuckPickup.SetItemID(CardItemID);
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 현재 상태(IsStuck)와 데이터(CardItemID)에 맞춰 시각적 요소를 갱신합니다.
        /// </summary>
        private void UpdateVisuals()
        {
            if (m_flyingGraphic != null) m_flyingGraphic.SetActive(!IsStuck);
            if (m_decalGraphic != null) m_decalGraphic.SetActive(IsStuck);

            // 데이터베이스에서 카드 정보 로드
            if (NetworkManager.Instance != null && NetworkManager.Instance.ItemDatabase != null)
            {
                ItemData itemData = NetworkManager.Instance.ItemDatabase.GetItem(CardItemID);
                if (itemData != null && itemData is EmojiCardData emojiData)
                {
                    // 비행 중 3D 메쉬 매테리얼 적용
                    if (!IsStuck && m_cardMeshRenderer != null && emojiData.CardMeshMaterial != null)
                    {
                        m_cardMeshRenderer.sharedMaterial = emojiData.CardMeshMaterial;
                    }
                    
                    // 부착 후 데칼 스프라이트 적용
                    if (IsStuck && m_decalSpriteRenderer != null && emojiData.DecalSprite != null)
                    {
                        m_decalSpriteRenderer.sprite = emojiData.DecalSprite;
                        m_decalSpriteRenderer.transform.localScale = Vector3.one;

                        if (Object != null && Object.IsValid && HasStateAuthority)
                        {
                            var pickup = GetComponent<ItemPickup>();
                            if (pickup != null)
                            {
                                pickup.SetItemID(CardItemID);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// [설명]: 현재 플레이어가 맵에 부착한 카드 개수가 한도(12)를 초과했는지 확인합니다.
        /// </summary>
        /// <returns>한도 초과 여부</returns>
        private bool CheckExceedsLimit()
        {
            int attachedCount = 0;
            foreach (var projectile in Runner.GetAllBehaviours<EmojiProjectile>())
            {
                // 소유자가 같고 부착된 상태인 카드 카운트
                if (projectile.Object.InputAuthority == Object.InputAuthority && projectile.IsStuck)
                {
                    attachedCount++;
                }
            }
            
            // 기획 요구사항에 맞춰 12개로 설정 (추후 관리 클래스에서 제어하도록 확장 가능)
            return attachedCount >= 12;
        }

        /// <summary>
        /// [설명]: 고정된 상태에 맞춰 컴포넌트 활성화 및 물리 상태를 제어합니다.
        /// </summary>
        /// <param name="isStuck">부착 상태 여부</param>
        private void SetStuckState(bool isStuck)
        {
            if (m_rb == null) m_rb = GetComponent<Rigidbody>();
            
            if (isStuck)
            {
                // [Fix]: 리지드바디 무력화 루틴
                m_rb.linearVelocity = Vector3.zero;
                m_rb.angularVelocity = Vector3.zero;
                m_rb.isKinematic = true;
            }
            else
            {
                m_rb.isKinematic = false;
            }

            // 콜라이더 교체
            if (m_flyingCollider != null) m_flyingCollider.enabled = !isStuck;
            if (m_decalCollider != null) m_decalCollider.enabled = isStuck;
        }
        #endregion
    }
}
