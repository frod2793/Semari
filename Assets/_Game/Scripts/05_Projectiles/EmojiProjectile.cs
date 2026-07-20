using UnityEngine;
using Fusion;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using GW_Devpirot.Player;
using VContainer;
using DecalCollider.Runtime;
using UnityEngine.Rendering;

namespace GW_Devpirot.Projectiles
{
    [RequireComponent(typeof(Rigidbody))]
    public class EmojiProjectile : NetworkBehaviour
    {
        public static event System.Action<int, int, float, float> OnEmojiUsed;

        #region 에디터 설정
        [Header("물리 설정")]
        [SerializeField] private LayerMask m_collisionLayer;
        [SerializeField, Range(0f, 100f)] private float m_gravityRatio = 1.0f;

        [Header("비행 회전 설정")]
        [SerializeField, Min(0.0f), Tooltip("비행 중 카드가 로컬 Y축을 기준으로 회전하는 속도입니다. 단위는 초당 각도입니다.")]
        private float m_flightSpinSpeed = 720.0f;

        [Header("시작/시각 설정")]
        [SerializeField] private GameObject m_flyingGraphic;
        [SerializeField] private GameObject m_decalGraphic;
        [SerializeField] private SpriteRenderer m_decalSpriteRenderer;
        [SerializeField] private MeshRenderer m_cardMeshRenderer;
        [SerializeField] private Collider m_flyingCollider;
        #endregion

        #region 네트워크 속성
        [Networked] private NetworkBool IsStuck { get; set; }
        [Networked] public int CardItemID { get; set; }
        [Networked] public Vector3 InitialForward { get; set; }
        [Networked] public float ThrowForce { get; set; }
        [Networked] public float UpwardForce { get; set; }
        [Networked] public int RecoveryCount { get; set; }
        [Networked] public Vector3 StuckNormal { get; set; }
        [Networked] public Vector3 TargetLocalPos { get; set; }
        [Networked] public Quaternion TargetLocalRot { get; set; }
        [Networked] public NetworkBool IsTargetLocalSnapped { get; set; }
        #endregion

        private Rigidbody m_rb;
        private bool m_isDecalGenerated = false;
        private int m_lastSyncedItemID = -1;
        private bool m_lastSyncedStuckState = false;

        [Inject] public NetworkManager NetworkManagerInjected { get; set; }

        private static readonly System.Collections.Generic.HashSet<EmojiProjectile> s_stuckProjectiles = new System.Collections.Generic.HashSet<EmojiProjectile>();

        /// <summary>
        /// [기능]: 의존성 자가 복구 헬퍼 메서드
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 의존성 누락 시 VContainer LifetimeScope를 검색하여 수동 주입
        /// </summary>
        private void TryRecoverDependency()
        {
            if (NetworkManagerInjected == null)
            {
                var scope = VContainer.Unity.LifetimeScope.Find<VContainer.Unity.LifetimeScope>(gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    scope.Container.Inject(this);
                }
            }
        }

        #region 초기화 및 생명주기
        public void Initialize(int itemID, Vector3 forward, int recoveryCount, float throwForce, float upwardForce)
        {
            CardItemID = itemID; InitialForward = forward; RecoveryCount = recoveryCount; ThrowForce = throwForce; UpwardForce = upwardForce;
            var pickup = GetComponentInChildren<ItemPickup>(true);
            if (pickup != null) { pickup.SetItemID(itemID); pickup.RecoveryCount = recoveryCount; }
        }

        /// <summary>
        /// [기능]: 발사자 계층과 투사체 사이의 물리 충돌을 제외하여 생성 직후 궤도 이탈을 방지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 발사자 본체 충돌을 사후 필터링하지 않고 물리 엔진 단계에서 제외하도록 개선했습니다.
        /// </summary>
        /// <param name="ownerRoot">발사자 캐릭터의 루트 Transform입니다.</param>
        public void IgnoreOwnerCollisions(Transform ownerRoot)
        {
            if (ownerRoot == null)
            {
                return;
            }

            Collider[] projectileColliders = GetComponentsInChildren<Collider>(true);
            Collider[] ownerColliders = ownerRoot.GetComponentsInChildren<Collider>(true);
            for (int projectileIndex = 0; projectileIndex < projectileColliders.Length; projectileIndex++)
            {
                Collider projectileCollider = projectileColliders[projectileIndex];
                if (projectileCollider == null)
                {
                    continue;
                }

                for (int ownerIndex = 0; ownerIndex < ownerColliders.Length; ownerIndex++)
                {
                    Collider ownerCollider = ownerColliders[ownerIndex];
                    if (ownerCollider != null)
                    {
                        Physics.IgnoreCollision(projectileCollider, ownerCollider, true);
                    }
                }
            }
        }

        public override void Spawned()
        {
            // [Fix]: 스폰 시점 의존성 수동 복구 폴백 실행
            TryRecoverDependency();

            // [Fix]: 에디터 직렬화 설정 상 충돌 레이어 마스크가 유실/0인 경우 기본값 자동 생성 대입
            if (m_collisionLayer.value == 0)
            {
                m_collisionLayer = LayerMask.GetMask("Default", "Environment", "Map");
                Debug.LogWarning($"[EmojiProjectile] m_collisionLayer가 0이라 Default/Environment/Map 레이어로 자동 폴백 매핑했습니다.");
            }

            m_rb = GetComponent<Rigidbody>(); 
            m_isDecalGenerated = false;

            Debug.Log($"[EmojiProjectile] 스폰 완료 - Id: {Object.Id}, ItemID: {CardItemID}, Authority: {Object.InputAuthority}, Stuck: {IsStuck}");

            if (CardItemID != 0)
            {
                OnEmojiUsed?.Invoke(Object.InputAuthority.RawEncoded, CardItemID, transform.position.x, transform.position.z);
            }

            if (m_flyingCollider != null) 
            {
                m_flyingCollider.enabled = !IsStuck;
            }

            if (m_rb != null) 
            { 
                m_rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; 
                m_rb.useGravity = false;

                if (HasStateAuthority)
                {
                    m_rb.isKinematic = false;
                    if (!IsStuck)
                    {
                        // 투척 힘에 대한 안전 폴백 조치 (0이 입력되었을 경우 기본 힘 부여)
                        float force = ThrowForce > 0f ? ThrowForce : 25.0f;
                        float upward = UpwardForce >= 0f ? UpwardForce : 2.0f;
                        m_rb.AddForce((InitialForward * force) + (Vector3.up * upward), ForceMode.Impulse);
                        ApplyFlightSpin();
                    }
                }
            }

            if (IsStuck) 
            {
                SetStuckState(true);
            }

            if (CardItemID != 0) 
            {
                UpdateVisuals();
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (IsStuck) 
            {
                if (HasStateAuthority && m_rb != null && !m_rb.isKinematic)
                { 
                    m_rb.linearVelocity = Vector3.zero; 
                    m_rb.angularVelocity = Vector3.zero; 
                    m_rb.isKinematic = true; 
                }
                
                // [Redesign]: 프록시 클라이언트도 서버와 완전 동일한 로컬 위치 및 회전 오프셋으로 강제 스냅 동기화 처리
                if (IsTargetLocalSnapped) 
                { 
                    transform.localPosition = TargetLocalPos; 
                    transform.localRotation = TargetLocalRot; 
                }
            } 
            else if (HasStateAuthority && m_rb != null && !m_rb.isKinematic) 
            {
                m_rb.AddForce(Physics.gravity * m_gravityRatio, ForceMode.Acceleration);
            }
        }

        /// <summary>
        /// [기능]: 카드가 비행하는 동안 로컬 Y축을 기준으로 일정한 각속도를 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: State Authority에서 카드 비행 회전을 시작하도록 추가했습니다.
        /// </summary>
        private void ApplyFlightSpin()
        {
            float angularSpeed = m_flightSpinSpeed * Mathf.Deg2Rad;
            if (angularSpeed <= 0.0f)
            {
                return;
            }

            m_rb.maxAngularVelocity = Mathf.Max(m_rb.maxAngularVelocity, angularSpeed);
            m_rb.angularVelocity = transform.up * angularSpeed;
        }

        public override void Render()
        {
            UpdateVisuals();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null)
            {
                return;
            }
            if (!HasStateAuthority)
            {
                return;
            }
            if (IsStuck)
            {
                return;
            }

            if (!IsValidCollision(collision))
            {
                Debug.Log($"[EmojiProjectile] 유효하지 않은 충돌 무시 - 상대: {collision.gameObject.name}, 레이어: {LayerMask.LayerToName(collision.gameObject.layer)}");
                return;
            }

            if (CheckExceedsLimit())
            {
                Runner.Despawn(Object);
                return;
            }

            ContactPoint contact = collision.contacts[0];
            Vector3 normal = contact.normal;
            Vector3 point = contact.point;

            // 정밀 표면 정보 획득 및 Self-Hit 방지
            var colliders = GetComponentsInChildren<Collider>();
            foreach (var c in colliders) c.enabled = false;

            Vector3 impactDir = InitialForward;
            if (m_rb != null && m_rb.linearVelocity.sqrMagnitude > 0.0001f)
            {
                impactDir = m_rb.linearVelocity.normalized;
            }
            if (Physics.Raycast(point - impactDir * 0.05f, impactDir, out RaycastHit hit, 0.2f, m_collisionLayer)) { normal = hit.normal; point = hit.point; }

            foreach (var c in colliders) c.enabled = true;

            Vector3 finalPos = point; 
            Vector3 finalNormal = normal;

            // 서버 측 엣지 벤딩 계산 및 데이터 동기화
            Vector3 tempUp = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
            if (tempUp.sqrMagnitude < 0.01f) tempUp = InitialForward;
            Quaternion tempRot = Quaternion.LookRotation(-normal, tempUp);

            if (DecalColliderExtensions.TryGetEdgeBendingInfo(collision.collider, finalPos, normal, tempRot * Vector3.right, tempRot * Vector3.up, m_collisionLayer, out Vector3 bendingNormal, out Vector3 worldOffset))
            {
                finalNormal = bendingNormal;
                finalPos += worldOffset;
            }

            StuckNormal = finalNormal;
            transform.position = finalPos;

            HandleParenting(collision);
            TargetLocalPos = transform.localPosition; TargetLocalRot = transform.localRotation; IsTargetLocalSnapped = true; IsStuck = true; SetStuckState(true);
        }
        #endregion

        /// <summary>
        /// [설명]: 카드 아이템 ID 및 고정 상태에 따른 비주얼 업데이트
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Unity Safety 3.2 Fake Null 방지를 위해 물음표 연산자(?.) 제거 및 명시적 널 가드 교정
        /// </summary>
        private void UpdateVisuals()
        {
            bool stateChanged = (m_lastSyncedItemID != CardItemID) || (m_lastSyncedStuckState != IsStuck);
            if (!stateChanged && m_isDecalGenerated == IsStuck) return;
            m_lastSyncedItemID = CardItemID; m_lastSyncedStuckState = IsStuck;
            
            if (m_flyingGraphic != null) m_flyingGraphic.SetActive(!IsStuck);
            if (m_decalGraphic != null) m_decalGraphic.SetActive(IsStuck);
            
            if (CardItemID == 0) return;

            // [Fix]: 비주얼 갱신 전 의존성 복구 기전 재작동 및 Fake Null 방지 명시적 널 가드
            TryRecoverDependency();
            if (NetworkManagerInjected == null || NetworkManagerInjected.ItemDatabase == null) return;

            var itemData = NetworkManagerInjected.ItemDatabase.GetItem(CardItemID);
            if (!(itemData is EmojiCardData emojiData)) return;

            if (!IsStuck && m_cardMeshRenderer != null && emojiData.CardMeshMaterial != null)
            {
                m_cardMeshRenderer.sharedMaterial = emojiData.CardMeshMaterial;
            }

            if (IsStuck && !m_isDecalGenerated)
            {
                InitializeDecalGraphic(emojiData); 
                m_isDecalGenerated = true; 
            }
        }

        private void InitializeDecalGraphic(EmojiCardData emojiData)
        {
            if (m_decalGraphic == null) return;
            m_decalGraphic.SetActive(true);
            m_decalGraphic.transform.localPosition = Vector3.zero;
            m_decalGraphic.transform.localRotation = Quaternion.identity;

            var decalComp = m_decalGraphic.GetComponent<DecalCollider.Runtime.DecalCollider>();
            if (decalComp == null) return;

            float cubeSize = 1.0f;
            if (m_decalSpriteRenderer == null) m_decalSpriteRenderer = m_decalGraphic.GetComponentInChildren<SpriteRenderer>(true);
            if (m_decalSpriteRenderer != null) {
                m_decalSpriteRenderer.enabled = true;
                m_decalSpriteRenderer.shadowCastingMode = ShadowCastingMode.Off;
                m_decalSpriteRenderer.receiveShadows = false;
                m_decalSpriteRenderer.sprite = emojiData.DecalSprite;
                decalComp.sourceSpriteRenderer = m_decalSpriteRenderer;

                Material decalMaterial = m_decalSpriteRenderer.sharedMaterial;
                if (decalMaterial != null)
                {
                    decalMaterial.SetShaderPassEnabled("ShadowCaster", false);
                    decalMaterial.EnableKeyword("_RECEIVE_SHADOWS_OFF");
                    if (decalMaterial.HasProperty("_ReceiveShadows"))
                    {
                        decalMaterial.SetFloat("_ReceiveShadows", 0f);
                    }
                }
                
                if (emojiData.DecalSprite != null) {
                    float w = emojiData.DecalSprite.rect.width / emojiData.DecalSprite.pixelsPerUnit;
                    float h = emojiData.DecalSprite.rect.height / emojiData.DecalSprite.pixelsPerUnit;
                    cubeSize = Mathf.Max(w, h); 
                }
            }

            // 정육면체 볼륨 및 투영 설정
            decalComp.size = new Vector2(cubeSize, cubeSize);
            decalComp.meshScale = new Vector2(cubeSize, cubeSize);
            decalComp.maxDistance = cubeSize; 
            decalComp.surfaceOffset = 0.02f;
            decalComp.wrapMask = m_collisionLayer;
            decalComp.projectionDirection = ProjectionDirection.Forward;

            // 모서리 각도에 맞춘 회전 및 정중앙 5:5 배치
            Vector3 lookDir = -StuckNormal;
            Vector3 projUp = Vector3.ProjectOnPlane(Vector3.up, StuckNormal).normalized;
            if (projUp.sqrMagnitude < 0.01f) projUp = InitialForward;
            
            m_decalGraphic.transform.rotation = Quaternion.LookRotation(lookDir, projUp);
            m_decalGraphic.transform.position = transform.position - lookDir * (cubeSize * 0.5f);

            decalComp.RebuildSafe();

            // DecalCollider는 sourceSpriteRenderer가 비활성화되어 있어도 생성된
            // 가상 메시를 Graphics.DrawMesh로 렌더링합니다. 원본 렌더러를 끄지 않으면
            // 벽 데칼과 별도로 투사 볼륨 중앙에 카드 한 장이 중복 표시됩니다.
            if (m_decalSpriteRenderer != null)
            {
                Color sourceColor = m_decalSpriteRenderer.color;
                sourceColor.a = 0f;
                m_decalSpriteRenderer.color = sourceColor;
                m_decalSpriteRenderer.enabled = false;
            }
        }

        private bool CheckExceedsLimit() 
        {
            int count = 0; 
            foreach (var p in s_stuckProjectiles)
            {
                if (p != null && p.Object != null && p.Object.InputAuthority == Object.InputAuthority) 
                {
                    count++;
                }
            }

            if (count >= 12)
            {
                Debug.LogWarning($"[EmojiProjectile] 해당 플레이어({Object.InputAuthority})의 활성 데칼 부착 개수(12개) 한계에 도달하여 신규 투사체(ID={Object.Id})를 즉시 제거(Despawn)합니다.");
            }
            return count >= 12;
        }

        /// <summary>
        /// [기능]: 충돌체가 유효한 벽 또는 구조물 레이어인지 판정하며 플레이어 본체 및 자식 충돌을 예외 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자기 자신(InputAuthority 일치) 및 NetworkCharacterBridge 감지를 통한 플레이어 오폭 방지 보강
        /// </summary>
        private bool IsValidCollision(Collision c) 
        {
            if (c == null)
            {
                return false;
            }

            // [Fix]: 발사자 본인의 캐릭터 또는 본인 소유 NetworkObject와의 충돌을 원천 무시 (자가 오폭 방지)
            if (Object != null && Object.IsValid)
            {
                NetworkObject targetNo = c.transform.GetComponentInParent<NetworkObject>();
                if (targetNo != null && targetNo.InputAuthority == Object.InputAuthority)
                {
                    Debug.Log($"[EmojiProjectile] 발사자 본인({Object.InputAuthority})과의 자체 충돌을 무시합니다.");
                    return false;
                }
            }

            // [Fix]: 태그 또는 컴포넌트 분석을 통해 모든 플레이어 캐릭터(분할 프리팹 구조 포함)와의 충돌을 예외 처리
            if (c.transform.root.CompareTag("Player") || c.transform.GetComponentInParent<NetworkCharacterBridge>() != null) 
            {
                return false;
            }

            if (c.collider != null && c.collider.isTrigger) 
            {
                return false;
            }

            return ((1 << c.gameObject.layer) & m_collisionLayer) != 0;
        }

        private void HandleParenting(Collision c) {
            if (c.transform != null && c.rigidbody != null) transform.SetParent(c.transform, true);
            else transform.SetParent(null);
        }

        /// <summary>
        /// [기능]: 사물 부착 상태 제어 및 물리 정지 처리
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Rigidbody 상태 변경을 State Authority로 제한하고 프록시 물리 시뮬레이션 충돌을 제거했습니다.
        /// </summary>
        private void SetStuckState(bool stuck)
        {
            if (m_rb == null)
            {
                m_rb = GetComponent<Rigidbody>();
            }

            if (stuck)
            {
                if (HasStateAuthority && m_rb != null)
                {
                    if (!m_rb.isKinematic)
                    {
                        m_rb.linearVelocity = Vector3.zero;
                        m_rb.angularVelocity = Vector3.zero;
                    }
                    m_rb.isKinematic = true;
                }

                int layer = LayerMask.NameToLayer("Interaction");
                if (layer != -1)
                {
                    gameObject.layer = layer;
                }

                if (HasStateAuthority)
                {
                    s_stuckProjectiles.Add(this);
                    var pickup = GetComponentInChildren<ItemPickup>(true);
                    if (pickup != null && CardItemID != 0)
                    {
                        pickup.SetItemID(CardItemID);
                        pickup.RecoveryCount = RecoveryCount;
                    }
                }
            }
            else if (HasStateAuthority && m_rb != null)
            {
                m_rb.isKinematic = false;
            }

            if (m_flyingCollider != null)
            {
                m_flyingCollider.enabled = true;
                m_flyingCollider.isTrigger = stuck;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState) { s_stuckProjectiles.Remove(this); base.Despawned(runner, hasState); }
    }
}
