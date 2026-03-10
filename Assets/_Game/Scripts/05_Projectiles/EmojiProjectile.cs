using UnityEngine;
using Fusion;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using VContainer;

namespace GW_Devpirot.Projectiles
{
    /// <summary>
    /// [설명]: 이모지 카드의 물리 동작(투척, 부착)을 처리하는 네트워크 객체입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NetworkTransform))]
    public class EmojiProjectile : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("물리 설정")]
        [SerializeField, Tooltip("벽에 파고들지 않도록 띄우는 거리")] 
        private float m_stickOffset = 0.001f; 

        [SerializeField, Tooltip("충돌 검사 레이어")]
        private LayerMask m_collisionLayer;

        [Header("시각적 설정 (Visual Settings)")]
        [SerializeField, Tooltip("비행 중인 3D 모델 오브젝트")]
        private GameObject m_flyingGraphic;
        
        [SerializeField, Tooltip("부착된 데칼 그래픽 (신규 Decal_card 프리팹용)")]
        private GameObject m_decalGraphic;

        [SerializeField, Tooltip("데칼용 이모지 스프라이트 렌더러")]
        private SpriteRenderer m_decalSpriteRenderer;

        [SerializeField, Tooltip("비행 중인 카드 메쉬 렌더러 (매테리얼 교체용)")]
        private MeshRenderer m_cardMeshRenderer;

        [Header("콜라이더 설정")]
        [SerializeField, Tooltip("비행 중 사용될 메인 콜라이더")]
        private Collider m_flyingCollider;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 카드가 표면에 부착된 상태인지 여부입니다.
        /// </summary>
        [Networked] private NetworkBool IsStuck { get; set; }

        /// <summary>
        /// [설명]: 현재 발사된 투사체의 아이템 ID입니다.
        /// </summary>
        [Networked] private int CardItemID { get; set; }
        #endregion

        #region 내부 변수
        /// <summary>
        /// [설명]: 리지드바디 컴포넌트 캐시입니다.
        /// </summary>
        private Rigidbody m_rb;

        /// <summary>
        /// [설명]: 부착 후 데칼 생성이 한 번 완료되었는지 확인하는 최적화 추적 플래그입니다.
        /// </summary>
        private bool m_isDecalGenerated = false;

        [Inject] private NetworkManager m_networkManagerInjected;
        #endregion

        #region 초기화 및 바인딩 로직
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
            // 물리 상태 동기화 (isKinematic 상태가 IsStuck과 불일치할 경우 갱신 - v29: Render에서 직접 관리)
            if (m_rb != null && m_rb.isKinematic != IsStuck)
            {
                SetStuckState(IsStuck);
            }

            // 시각적 상태 갱신 (마테리얼 등)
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

            if (!IsValidCollision(collision)) return;

            // [New] 부착 한도 체크: 이미 많은 카드가 부착되어 있다면 파괴 처리
            if (CheckExceedsLimit())
            {
                Debug.Log($"[EmojiProjectile] 부착 한도(12개) 초과로 파괴됩니다. (Owner: {Object.InputAuthority})");
                Runner.Despawn(Object);
                return;
            }

            Debug.Log($"[EmojiProjectile] 충돌 감지! 대상: {collision.gameObject.name}");

            // 위치 및 회전 보정 (v28: 메서드 추출)
            AdjustAlignmentToSurface(collision);

            // 부착 처리 (StateAuthority가 IsStuck을 true로 만들면 OnStuckChanged가 트리거됨)
            IsStuck = true;
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 카드의 시각적 상태(비행/부착)와 데칼 이미지를 업데이트합니다.
        /// </summary>
        private void UpdateVisuals()
        {
            if (m_flyingGraphic != null) m_flyingGraphic.SetActive(!IsStuck);
            if (m_decalGraphic != null) m_decalGraphic.SetActive(IsStuck);

            if (m_networkManagerInjected == null || m_networkManagerInjected.ItemDatabase == null) return;

            var itemData = m_networkManagerInjected.ItemDatabase.GetItem(CardItemID);
            if (itemData == null || !(itemData is EmojiCardData emojiData)) return;

            // 1. 비행 중인 카드 메쉬 마테리얼 설정
            if (!IsStuck && m_cardMeshRenderer != null && emojiData.CardMeshMaterial != null)
            {
                m_cardMeshRenderer.sharedMaterial = emojiData.CardMeshMaterial;
            }

            // 2. 부착된 데칼 설정 (v28: 별도 메서드 InitializeDecalGraphic으로 분리)
            if (IsStuck && m_decalGraphic != null && !m_isDecalGenerated)
            {
                InitializeDecalGraphic(emojiData);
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
                if (projectile.Object.InputAuthority == Object.InputAuthority && projectile.IsStuck)
                {
                    attachedCount++;
                }
            }
            return attachedCount >= 12;
        }

        #region 리팩토링된 세부 로직 (v28)
        /// <summary>
        /// [설명]: 충돌 대상이 유효한 부착 대상인지 확인합니다.
        /// </summary>
        private bool IsValidCollision(Collision collision)
        {
            if (collision.gameObject.CompareTag("Player")) return false;
            if (collision.collider != null && collision.collider.isTrigger) return false;
            if (((1 << collision.gameObject.layer) & m_collisionLayer) == 0) return false;
            return true;
        }

        /// <summary>
        /// [설명]: 충돌 지면의 법선을 계산하여 투사체의 위치와 회전을 밀착시킵니다.
        /// </summary>
        private void AdjustAlignmentToSurface(Collision collision)
        {
            if (collision.contactCount <= 0) return;

            ContactPoint contact = collision.contacts[0];
            Vector3 surfaceNormal = contact.normal;
            Vector3 contactPoint = contact.point;

            // [Fix Ultimate] 코너(Edge) 충돌 보정 (Raycast 활용)
            surfaceNormal = GetAccurateSurfaceNormal(contact, out contactPoint);

            // 위치 설정 (Z-fighting 방지 오프셋 포함)
            transform.position = contactPoint + (surfaceNormal * m_stickOffset);

            // 회전 설정 (표면 밀착)
            Vector3 upDir = Mathf.Abs(surfaceNormal.y) > 0.9f ? Vector3.forward : Vector3.up;
            transform.rotation = Quaternion.LookRotation(-surfaceNormal, upDir);

            // 부모 설정 (움직이는 물체 대응)
            HandleParenting(collision);
        }

        /// <summary>
        /// [설명]: 레이캐스트를 통해 정확한 표면 법선을 추출합니다. (코너 충돌 대응)
        /// </summary>
        private Vector3 GetAccurateSurfaceNormal(ContactPoint contact, out Vector3 accuratePoint)
        {
            accuratePoint = contact.point;
            Vector3 normal = contact.normal;

            // 투사체 자신의 콜라이더를 잠시 끄고 레이캐스트
            Collider[] myColliders = GetComponentsInChildren<Collider>(true);
            bool[] states = new bool[myColliders.Length];
            for (int i = 0; i < myColliders.Length; i++) { states[i] = myColliders[i].enabled; myColliders[i].enabled = false; }

            Vector3 impactDir = transform.forward; // 현재 진행 방향 활용
            if (Physics.Raycast(contact.point - impactDir * 0.5f, impactDir, out RaycastHit hit, 1.0f, m_collisionLayer))
            {
                normal = hit.normal;
                accuratePoint = hit.point;
            }

            for (int i = 0; i < myColliders.Length; i++) myColliders[i].enabled = states[i];

            return normal;
        }

        /// <summary>
        /// [설명]: 리지드바디 유무에 따라 조건부 부모 설정을 처리합니다.
        /// </summary>
        private void HandleParenting(Collision collision)
        {
            if (collision.transform == null) return;
            
            if (collision.rigidbody != null)
            {
                transform.SetParent(collision.transform, true);
                Debug.Log($"[EmojiProjectile] Parenting Applied: {collision.gameObject.name}");
            }
            else
            {
                transform.SetParent(null);
            }
        }

        /// <summary>
        /// [설명]: 부착된 시점에 데칼 그래픽의 스프라이트 및 메쉬를 초기화합니다.
        /// </summary>
        private void InitializeDecalGraphic(EmojiCardData emojiData)
        {
            m_isDecalGenerated = true;
            m_decalGraphic.SetActive(true);

            var decalComp = m_decalGraphic.GetComponent<DecalCollider.Runtime.DecalCollider>();
            if (decalComp == null) return;

            // 스프라이트 렌더러 자동 연결 (필요시)
            if (m_decalSpriteRenderer == null)
            {
                m_decalSpriteRenderer = m_decalGraphic.GetComponentInChildren<SpriteRenderer>(true);
            }

            if (m_decalSpriteRenderer != null)
            {
                m_decalSpriteRenderer.enabled = true;
                m_decalSpriteRenderer.sprite = emojiData.DecalSprite;
                decalComp.sourceSpriteRenderer = m_decalSpriteRenderer;
            }

            // 데칼 설정 적용
            decalComp.maxDistance = 0.5f;
            decalComp.center = new Vector3(0, 0, -0.25f);
            decalComp.projectionDirection = DecalCollider.Runtime.ProjectionDirection.Forward;

            // 메쉬 생성 시 자신의 콜라이더 간섭 배제
            ExecuteDecalRebuildWithSafety(decalComp);

            // 최적화: 메쉬 생성 후 원본 스프라이트 렌더러 비활성화
            if (m_decalSpriteRenderer != null) m_decalSpriteRenderer.enabled = false;
        }

        /// <summary>
        /// [설명]: 데칼 메쉬 생성 시 자신의 콜라이더에 레이캐스트가 막히지 않도록 처리합니다.
        /// </summary>
        private void ExecuteDecalRebuildWithSafety(DecalCollider.Runtime.DecalCollider decalComp)
        {
            Collider[] myColliders = GetComponentsInChildren<Collider>(true);
            bool[] states = new bool[myColliders.Length];
            for (int i = 0; i < myColliders.Length; i++) { states[i] = myColliders[i].enabled; myColliders[i].enabled = false; }

            decalComp.RebuildSafe();

            for (int i = 0; i < myColliders.Length; i++) myColliders[i].enabled = states[i];
        }
        #endregion

        /// <summary>
        /// [설명]: 고정된 상태에 맞춰 컴포넌트 활성화 및 물리 상태를 제어합니다.
        /// </summary>
        /// <param name="isStuck">부착 상태 여부</param>
        private void SetStuckState(bool isStuck)
        {
            if (m_rb == null) m_rb = GetComponent<Rigidbody>();
            
            if (isStuck)
            {
                m_rb.linearVelocity = Vector3.zero;
                m_rb.angularVelocity = Vector3.zero;
                m_rb.isKinematic = true;

                // [V30]: 서버 권한일 경우, 부착 시점에 자식 ItemPickup에게 ID를 재확인 주입하여 유실을 방지합니다.
                if (HasStateAuthority)
                {
                    var pickup = GetComponentInChildren<ItemPickup>(true);
                    if (pickup != null && CardItemID != 0)
                    {
                        pickup.SetItemID(CardItemID);
                    }
                }
            }
            else
            {
                m_rb.isKinematic = false;
            }

            if (m_flyingCollider != null)
            {
                m_flyingCollider.enabled = true;
                m_flyingCollider.isTrigger = isStuck; 
            }
        }
        #endregion
    }
}
