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
        [SerializeField, Tooltip("벽에 파고들지 않도록 띄우는 거리 (0: 접촉점 일치)")] 
        private float m_stickOffset = 0.01f; 

        [SerializeField, Tooltip("충돌 검사 레이어")]
        private LayerMask m_collisionLayer;

        [Tooltip("중력 계수 (0~100)")]
        [SerializeField, Range(0f, 100f)] private float m_gravityRatio = 1.0f;

        [Tooltip("충돌 사용 여부 (0: 비충돌, 1: 충돌)")]
        [SerializeField] private bool m_useCollision = true;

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
        [Networked] public int CardItemID { get; set; }
        
        /// <summary>
        /// [설명]: 투사체의 초기 투척 방향입니다.
        /// </summary>
        [Networked] public Vector3 InitialForward { get; set; }

        /// <summary>
        /// [설명]: 투사체의 초기 투척 힘입니다.
        /// </summary>
        [Networked] public float ThrowForce { get; set; }

        /// <summary>
        /// [설명]: 투사체의 초기 상향 힘입니다.
        /// </summary>
        [Networked] public float UpwardForce { get; set; }

        /// <summary>
        /// [설명]: 카드의 현재 회수 횟수입니다.
        /// </summary>
        [Networked] public int RecoveryCount { get; set; }

        /// <summary>
        /// [설명]: 충돌한 표면의 법선 벡터입니다. (네트워크 동기화)
        /// </summary>
        [Networked] public Vector3 StuckNormal { get; set; }

        /// <summary>
        /// [설명]: 충돌한 표면의 월드 좌표입니다. (네트워크 동기화 - 보간 오차 및 원점 초기화 방지용)
        /// </summary>
        [Networked] public Vector3 StuckPosition { get; set; }

        /// <summary>
        /// [설명]: 부착 표면에 맞춘 완벽한 로컬 좌표 (퓨전 롤백/보간 방지용)
        /// </summary>
        [Networked] public Vector3 TargetLocalPos { get; set; }

        /// <summary>
        /// [설명]: 부착 표면에 맞춘 완벽한 로컬 회전 (퓨전 롤백/보간 방지용)
        /// </summary>
        [Networked] public Quaternion TargetLocalRot { get; set; }

        /// <summary>
        /// [설명]: 로컬 스냅 정보가 계산되어 저장되었는지 여부
        /// </summary>
        [Networked] public NetworkBool IsTargetLocalSnapped { get; set; }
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

        /// <summary>
        /// [설명]: 부착 시점에 적용된 모서리 굽힘 보정 회전값입니다. (리셋 감시용)
        /// </summary>
        private Quaternion m_appliedBendRot = Quaternion.identity;

        [Inject] private NetworkManager m_networkManagerInjected;

        #endregion

        #region 정적 필드
        /// <summary>
        /// [설명]: 현재 월드에 부착된 모든 이모지 투사체들을 정적으로 관리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static readonly System.Collections.Generic.HashSet<EmojiProjectile> s_stuckProjectiles = new System.Collections.Generic.HashSet<EmojiProjectile>();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearStaticFields()
        {
            s_stuckProjectiles.Clear();
        }
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: 투사체 정보를 초기화합니다.
        /// </summary>
        /// <param name="itemID">할당할 아이템 ID</param>
        /// <param name="forward">투사체의 초기 투척 방향</param>
        /// <param name="throwForce">투척 전방 힘</param>
        /// <param name="upwardForce">투척 상향 힘</param>
        public void Initialize(int itemID, Vector3 forward, int recoveryCount, float throwForce, float upwardForce)
        {
            CardItemID = itemID;
            InitialForward = forward;
            RecoveryCount = recoveryCount;
            ThrowForce = throwForce;
            UpwardForce = upwardForce;

            // [New]: 생성 시점에 자식 ItemPickup에게 즉시 데이터를 전달하여 유실을 방지합니다.
            var pickup = GetComponentInChildren<ItemPickup>(true);
            if (pickup != null)
            {
                pickup.SetItemID(itemID);
                pickup.RecoveryCount = recoveryCount;
            }
            else
            {
                Debug.LogWarning("[EmojiProjectile] Initialize() 중 ItemPickup을 찾지 못했습니다.");
            }
        }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [설명]: 네트워크 객체 생성 시 호출됩니다.
        /// </summary>
        public override void Spawned()
        {
            m_rb = GetComponent<Rigidbody>();

            // [Request]: 투사체 자체의 로테이션 초기화 (0,0,0)
            transform.rotation = Quaternion.identity;

            // [Fix]: 퓨전 오브젝트 풀링 시 상태 초기화
            m_isDecalGenerated = false;
            m_appliedBendRot = Quaternion.identity;
            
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
                m_rb.useGravity = false; // 커스텀 중력 사용

                // [New]: 투척 시 초기 물리 충격 적용 (Authority 기반)
                if (HasStateAuthority && !IsStuck && ThrowForce > 0)
                {
                    Vector3 force = (InitialForward * ThrowForce) + (Vector3.up * UpwardForce);
                    m_rb.AddForce(force, ForceMode.Impulse);
                }
            }

            // 초기 상태 동기화
            if (IsStuck)
            {
                SetStuckState(true);
            }

            // [New] 생성 시점에 이미 ID가 있다면 즉시 시각화 시도
            if (CardItemID != 0)
            {
                UpdateVisuals();
            }

            // 충돌 설정 반영
            if (m_flyingCollider != null)
            {
                m_flyingCollider.isTrigger = !m_useCollision;
            }
        }

        /// <summary>
        /// [설명]: 물리 시뮬레이션 틱마다 호출됩니다. (Fusion Fixed Update)
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            // [Fix]: 부착 상태일 때 서버 권위로 로테이션 및 물리 상태를 강제 고정(Pinning)합니다.
            // NetworkTransform의 보간 오차나 비행 중 남은 관성에 의한 회전을 방지합니다.
            if (IsStuck)
            {
                if (m_rb != null && !m_rb.isKinematic)
                {
                    m_rb.linearVelocity = Vector3.zero;
                    m_rb.angularVelocity = Vector3.zero;
                    m_rb.isKinematic = true;
                }

                // [V32]: 퓨전의 프레임 롤백 및 보간 과정에서 OnCollisionEnter에서 얻은 정확한 회전 정보가
                // 이전 틱(비행 중 회전)으로 덮어씌워지는 문제를 해결합니다.
                // HasStateAuthority일 경우에만 매 틱 정확한 로컬 오프셋을 강제 할당하여 움직이는 물체에도 올바르게 부착됩니다.
                if (HasStateAuthority && IsTargetLocalSnapped)
                {
                    transform.localPosition = TargetLocalPos;
                    transform.localRotation = TargetLocalRot;
                }
            }
            else
            {
                // [New]: 서버 권한으로 커스텀 중력 적용 (비행 상태일 때)
                if (HasStateAuthority && m_rb != null && !m_rb.isKinematic)
                {
                    m_rb.AddForce(Physics.gravity * m_gravityRatio, ForceMode.Acceleration);
                }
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

            // 위치 및 회전 보정 (v28: 메서드 추출)
             AdjustAlignmentToSurface(collision);

            // [New]: 충돌 법선 저장 (모든 클라이언트 동기화용)
            if (collision.contactCount > 0)
            {
                StuckNormal = GetAccurateSurfaceNormal(collision.contacts[0], out _);
            }

            // 부착 처리 (StateAuthority가 IsStuck을 true로 만들면 OnStuckChanged가 트리거됨)
            // [Fix]: Render()를 기다리지 않고 서버에서 즉시 물리 상태와 데이터를 확정합니다.
            IsStuck = true;
            SetStuckState(true);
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
            
            if (CardItemID == 0) return;

            var itemData = m_networkManagerInjected.ItemDatabase.GetItem(CardItemID);
            if (itemData == null || !(itemData is EmojiCardData emojiData))
            {
                if (Time.frameCount % 60 == 0)
                    Debug.LogWarning($"[EmojiProjectile] 아이템 데이터를 찾을 수 없음: ID={CardItemID}");
                return;
            }

            // 데이터 확인 성공 로그 (최초 1회 또는 상태 변경 시)
            if (!m_isDecalGenerated || !IsStuck)
            {
                // Debug.Log($"[EmojiProjectile] 비주얼 업데이트 진행: Item={emojiData.ItemName}, IsStuck={IsStuck}");
            }

            // 1. 비행 중인 카드 메쉬 마테리얼 설정
            if (!IsStuck && m_cardMeshRenderer != null && emojiData.CardMeshMaterial != null)
            {
                m_cardMeshRenderer.sharedMaterial = emojiData.CardMeshMaterial;
            }

            // 2. 부착된 데칼 설정 (v28: 별도 메서드 InitializeDecalGraphic으로 분리)
            if (IsStuck && m_decalGraphic != null && !m_isDecalGenerated)
            {
                // [Fix]: 네트워크로 공유된 StuckNormal이 0이 아닐 때만 초기화 진행
                if (StuckNormal.sqrMagnitude > 0.01f)
                {
                    // [V33]: NetworkTransform이 보간(Interpolation) 중일 때 생성된 데칼 메쉬는 잘못된 방향으로 구워지게 됩니다.
                    // 생성 직전, 부모의 월드 회전을 수학적 정답(StuckNormal 기준)으로 임시 강제 고정하여 데칼 메쉬가 완벽한 기준에서 구워지도록 합니다.
                    Vector3 projDirection = -StuckNormal;
                    Vector3 upVector = Mathf.Abs(StuckNormal.y) > 0.8f ? InitialForward : Vector3.up;
                    if (projDirection != Vector3.zero)
                    {
                        transform.rotation = Quaternion.LookRotation(projDirection, upVector);
                    }

                    InitializeDecalGraphic(emojiData, StuckNormal);
                    m_isDecalGenerated = true;
                }
            }
            else if (m_isDecalGenerated && IsStuck && m_decalGraphic != null)
            {
                // [Monitor]: 로테이션 강제 초기화 감시
                // 굽힘 보정이 적용되었음에도 identity로 돌아갔다면 외부 간섭(Animation 등)이 의심됩니다.
                if (m_appliedBendRot != Quaternion.identity && 
                    Quaternion.Angle(m_decalGraphic.transform.localRotation, m_appliedBendRot) > 0.1f)
                {
                    if (Time.frameCount % 60 == 0) // 로그 폭주 방지
                    {
                        Debug.LogWarning($"<color=orange>[EmojiProjectile] 로테이션 변동 감지!</color> 예상: {m_appliedBendRot.eulerAngles}, 현재: {m_decalGraphic.transform.localRotation.eulerAngles}. (외부 리셋 의심)");
                        // 강제 복구
                        m_decalGraphic.transform.localRotation = m_appliedBendRot;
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
            foreach (var projectile in s_stuckProjectiles)
            {
                if (projectile != null && projectile.Object != null && projectile.Object.InputAuthority == Object.InputAuthority)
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
            if (!m_useCollision) return false;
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

            // 위치 설정 (접촉점과 완벽히 일치)
            // [Fix]: Z-fighting(Stippling) 방지를 위해 표면 법선 방향으로 미세하게 띄움 (m_stickOffset 활용)
            transform.position = contactPoint + surfaceNormal * m_stickOffset;

            // [V31]: 데칼 방향성 문제 해결 (0,0,0 고정 해제)
            // 프로젝션은 표면 법선의 반대 방향(-surfaceNormal)을 바라봄 (로컬 Forward)
            Vector3 projDirection = -surfaceNormal;
            
            // 바닥/천장(Y축 쏠림량이 큰 경우)은 던진 방향(InitialForward)을 상단 기준으로, 벽면은 월드 Up 벡터 활용
            Vector3 upVector = Mathf.Abs(surfaceNormal.y) > 0.8f ? InitialForward : Vector3.up;
            
            if (projDirection != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(projDirection, upVector);
            }

            // 부모 설정 (움직이는 물체 대응)
            HandleParenting(collision);

            // [V32]: 롤백 파괴 방지를 위해 충돌 시점의 완벽하게 계산된 로컬/월드 트랜스폼을 네트워크 속성에 저장합니다.
            StuckNormal = surfaceNormal;
            StuckPosition = transform.position;
            TargetLocalPos = transform.localPosition;
            TargetLocalRot = transform.localRotation;
            IsTargetLocalSnapped = true;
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
            }
            else
            {
                transform.SetParent(null);
            }
        }

        /// <summary>
        /// [설명]: 부착된 시점에 데칼 그래픽의 스프라이트 및 메쉬를 초기화합니다.
        /// </summary>
        private void InitializeDecalGraphic(EmojiCardData emojiData, Vector3 surfaceNormal)
        {
            if (m_decalGraphic == null) return;

            // [V3]: 동기화 지연으로 인해 트랜스폼이 (0,0,0)에 있는 경우를 대비해 스냅 강제 수행
            if (StuckPosition != Vector3.zero)
            {
                transform.position = StuckPosition;
                // StuckNormal을 기반으로 한 회전값 다시 계산 (AdjustAlignmentToSurface와 동일 로직)
                Vector3 projDirection = -surfaceNormal;
                Vector3 upVector = Mathf.Abs(surfaceNormal.y) > 0.8f ? InitialForward : Vector3.up;
                if (projDirection != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(projDirection, upVector);
                }
            }

            m_decalGraphic.SetActive(true);
            m_decalGraphic.transform.localPosition = Vector3.zero;
            m_decalGraphic.transform.localRotation = Quaternion.identity;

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

                // [New]: 데칼 스프라이트의 원본 비율(Aspect Ratio) 유지
                if (emojiData.DecalSprite != null)
                {
                    float w = emojiData.DecalSprite.rect.width;
                    float h = emojiData.DecalSprite.rect.height;
                    float aspect = w / h;
                    
                    // size와 meshScale을 동일하게 맞추어 클리핑을 방지하고 정확한 영역을 확보합니다.
                    if (aspect >= 1.0f)
                    {
                        decalComp.size = new Vector2(aspect, 1.0f);
                        decalComp.meshScale = new Vector2(aspect, 1.0f);
                    }
                    else
                    {
                        decalComp.size = new Vector2(1.0f, 1.0f / aspect);
                        decalComp.meshScale = new Vector2(1.0f, 1.0f / aspect);
                    }
                }
            }

            // [Restore]: 데칼 프로젝션 안정성 확보 및 중심 축 정렬
            decalComp.maxDistance = 1.5f;           // [V4]: 90도 꺾임 시 거리 부족 방지를 위해 확장 (기존 0.5f)
            decalComp.center = new Vector3(0, 0, -0.1f);  // [V4]: 프로젝션 평면을 약간 뒤로 밀어 경사면 부착력 강화
            decalComp.surfaceOffset = 0.02f;        // Z-Fighting 방지
            decalComp.projectionDirection = DecalCollider.Runtime.ProjectionDirection.Forward;

            // [Request]: 데칼 콜라이더 리빌드 및 모서리 보정 (Collider Safety 포함)
            
            // 자신의 콜라이더를 끄고 작업하여 레이캐스트 간섭을 방지합니다.
            Collider[] myColliders = GetComponentsInChildren<Collider>(true);
            bool[] colliderStates = new bool[myColliders.Length];
            for (int i = 0; i < myColliders.Length; i++) { colliderStates[i] = myColliders[i].enabled; myColliders[i].enabled = false; }
            
            try 
            {
                // [Sync]: 데칼의 프로젝션 레이어 마스크를 투사체의 충돌 레이어와 동기화
                decalComp.wrapMask = m_collisionLayer;

                // 1. 최초 빌드 (표면 정보 획득을 위함)
                decalComp.RebuildSafe();

                // 2. 모서리 굽힘(Bending) 보정 로직
                // [V4.1]: 이분법(Bisection) 기반의 신규 로테이션 계산 API 사용 (위치 보정 Offset 포함)
                if (decalComp.TryGetEdgeBendingInfo(StuckPosition, -StuckNormal, out Quaternion bendRot, out Vector3 positionOffset))
                {
                    
                    if (m_decalGraphic != null)
                    {
                        m_appliedBendRot = bendRot;
                        m_decalGraphic.transform.localRotation = bendRot;
                        
                        // [Fix]: 굽힘 시 모서리에 파고드는 현상을 방지하기 위해 위치 보정 적용
                        m_decalGraphic.transform.localPosition = positionOffset;
                    }
                    
                    // 회전/위치 적용 후 최종 재빌드
                    decalComp.RebuildSafe();
                }
                else
                {
                    m_appliedBendRot = Quaternion.identity;
                }
            }
            finally
            {
                // 콜라이더 상태 복구
                for (int i = 0; i < myColliders.Length; i++) myColliders[i].enabled = colliderStates[i];
            }

            // [Request]: 최적화 및 간섭 방지를 위해 원본 스프라이트 렌더러 비활성화
            if (m_decalSpriteRenderer != null) 
            {
                m_decalSpriteRenderer.enabled = false;
            }

            // [Final Verification]: 부착 완료 1초 후 지연 로그 출력 (네트워크 동기화 대기)
            LogFinalValidationAfterDelay().Forget();
        }

        /// <summary>
        /// [설명]: 부착 완료 1초 후 최종 로테이션 및 상태를 로그로 출력합니다.
        /// </summary>
        private async UniTaskVoid LogFinalValidationAfterDelay()
        {
            await UniTask.Delay(1000); // 1000ms (1초) 대기
            
            if (this == null || gameObject == null) return;
        }

        // GetBestProjectionDirection 제거 (V31에서 로컬 Forward 고정 방식으로 변경됨)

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
                if (!m_rb.isKinematic)
                {
                    m_rb.linearVelocity = Vector3.zero;
                    m_rb.angularVelocity = Vector3.zero;
                    m_rb.isKinematic = true;
                }

                // [Fix]: 부착 시점에 상호작용 가능한 레이어로 변경하여 회수를 보장합니다.
                int interactionLayer = LayerMask.NameToLayer("Interaction");
                if (interactionLayer != -1)
                {
                    gameObject.layer = interactionLayer;
                }

                // [V30]: 서버 권한일 경우, 부착 시점에 자식 ItemPickup에게 ID를 재확인 주입하여 유실을 방지합니다.
                if (HasStateAuthority)
                {
                    // [Optimization]: 정적 부착물 목록에 등록
                    s_stuckProjectiles.Add(this);

                    var pickup = GetComponentInChildren<ItemPickup>(true);
                    if (pickup != null && CardItemID != 0)
                    {
                        pickup.SetItemID(CardItemID);
                        pickup.RecoveryCount = RecoveryCount;
                    }
                    else if (pickup == null)
                    {
                        Debug.LogError("[EmojiProjectile] SetStuckState(true) 중 ItemPickup을 찾을 수 없습니다!");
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
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            s_stuckProjectiles.Remove(this);
            base.Despawned(runner, hasState);
        }
        #endregion
    }
}
