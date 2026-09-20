using System.Collections.Generic;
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

        [Header("수명 종료 연출")]
        [SerializeField, Min(0.0f)] private float m_explosionDuration = 0.35f;
        [SerializeField] private GameObject m_explosionEffect;
        [SerializeField] private AudioSource m_explosionAudioSource;
        [SerializeField] private AudioClip m_explosionAudioClip;
        #endregion

        #region 네트워크 속성
        [Networked, OnChangedRender(nameof(OnReplicatedStateChanged))]
        private NetworkBool IsStuck { get; set; }
        [Networked, OnChangedRender(nameof(OnReplicatedStateChanged))]
        private NetworkBool IsExploding { get; set; }
        [Networked] private TickTimer m_explosionDespawnTimer { get; set; }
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

        /// <summary>
        /// [기능]: 자동 근접 수집으로 회수할 수 있는 표면 부착 이모지 카드인지 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비행 또는 폭발 중 투사체는 수집하지 않고, 안정화된 부착 카드만 회수하도록 상태 계약을 노출합니다.
        /// </summary>
        public bool IsAttached => Object != null && Object.IsValid && IsStuck && !IsExploding;

        public bool IsRecoverableByAutoPickup => IsAttached;

        /// <summary>
        /// [기능]: 자동 획득 가능한 상호작용 레이어로 전환됐는지 반환합니다.
        /// </summary>
        public bool IsOnInteractionLayer => gameObject.layer == LayerMask.NameToLayer("Interaction");

        /// <summary>
        /// [기능]: 획득 충돌체가 활성화됐는지 반환합니다.
        /// </summary>
        public bool IsPickupColliderEnabled => m_flyingCollider != null && m_flyingCollider.enabled;

        /// <summary>
        /// [기능]: 획득 충돌체가 트리거 상태인지 반환합니다.
        /// </summary>
        public bool IsPickupColliderTrigger => m_flyingCollider != null && m_flyingCollider.isTrigger;

        /// <summary>
        /// [기능]: 비행 그래픽의 활성 상태를 반환합니다.
        /// </summary>
        public bool IsFlyingGraphicActive => m_flyingGraphic != null && m_flyingGraphic.activeSelf;

        /// <summary>
        /// [기능]: 부착 데칼 그래픽의 활성 상태를 반환합니다.
        /// </summary>
        public bool IsDecalGraphicActive => m_decalGraphic != null && m_decalGraphic.activeSelf;

        private Rigidbody m_rb;
        private bool m_isDecalGenerated = false;
        private bool m_hasPlayedExplosionVisuals;
        private float m_localExplosionStartedAt;
        private Vector3 m_flyingGraphicInitialScale = Vector3.one;
        private int m_lastSyncedItemID = -1;
        private bool m_lastSyncedStuckState = false;
        private bool m_hasPlayedAttachAudio = false;

        [Inject] public NetworkManager NetworkManagerInjected { get; set; }
        [Inject] public GW_Devpirot.Systems.Audio.IGameAudioService AudioServiceInjected { get; set; }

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
            if (NetworkManagerInjected == null || AudioServiceInjected == null)
            {
                var scope = VContainer.Unity.LifetimeScope.Find<VContainer.Unity.LifetimeScope>(gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    if (NetworkManagerInjected == null)
                    {
                        scope.Container.Inject(this);
                    }
                    if (AudioServiceInjected == null)
                    {
                        if (scope.Container.TryResolve(out GW_Devpirot.Systems.Audio.IGameAudioService audioService))
                        {
                            AudioServiceInjected = audioService;
                        }
                    }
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

        private static readonly HashSet<EmojiProjectile> s_activeProjectiles = new HashSet<EmojiProjectile>();
        public static IReadOnlyCollection<EmojiProjectile> ActiveProjectiles => s_activeProjectiles;

        private void OnEnable()
        {
            s_activeProjectiles.Add(this);
        }

        private void OnDisable()
        {
            s_activeProjectiles.Remove(this);
        }

        public override void Spawned()
        {
            s_activeProjectiles.Add(this);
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
            m_hasPlayedExplosionVisuals = false;
            if (m_flyingGraphic != null)
            {
                m_flyingGraphicInitialScale = m_flyingGraphic.transform.localScale;
            }
            if (m_explosionEffect != null)
            {
                m_explosionEffect.SetActive(false);
            }

            Debug.Log($"[EmojiProjectile] 스폰 완료 - Id: {Object.Id}, ItemID: {CardItemID}, Authority: {Object.InputAuthority}, Stuck: {IsStuck}");

            if (CardItemID != 0)
            {
                OnEmojiUsed?.Invoke(Object.InputAuthority.RawEncoded, CardItemID, transform.position.x, transform.position.z);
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

            if (HasStateAuthority && IsStuck)
            {
                SetStuckState(true);
            }

            ApplyReplicatedStatePresentation(IsStuck, IsExploding);
        }

        public override void FixedUpdateNetwork()
        {
            if (IsExploding)
            {
                if (HasStateAuthority && m_explosionDespawnTimer.ExpiredOrNotRunning(Runner))
                {
                    Runner.Despawn(Object);
                }
                return;
            }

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
            ApplyReplicatedStatePresentation(IsStuck, IsExploding);
            AnimateExplosionFallback();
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
            if (IsStuck || IsExploding)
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

            if (!TryResolveEmojiData(out EmojiCardData emojiData))
            {
                Debug.LogWarning($"[EmojiProjectile] 카드 데이터를 찾지 못해 투사체를 제거합니다: ItemID={CardItemID}");
                Runner.Despawn(Object);
                return;
            }

            EmojiAttachmentLifetimeResult lifetime =
                EmojiAttachmentLifetimeRules.ResolveNextAttachment(RecoveryCount, emojiData.MaxRecoveryCount);
            RecoveryCount = lifetime.NextAttachmentCount;
            if (lifetime.ShouldExplode)
            {
                BeginExplosion();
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
            TargetLocalPos = transform.localPosition;
            TargetLocalRot = transform.localRotation;
            IsTargetLocalSnapped = true;
            IsStuck = true;
            SetStuckState(true);
            ApplyReplicatedStatePresentation(IsStuck, IsExploding);
        }
        #endregion

        /// <summary>
        /// [기능]: 현재 투사체의 이모지 카드 데이터를 안전하게 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="emojiData">조회된 이모지 카드 데이터</param>
        /// <returns>카드 데이터 조회 성공 여부</returns>
        private bool TryResolveEmojiData(out EmojiCardData emojiData)
        {
            TryRecoverDependency();
            emojiData = null;
            if (NetworkManagerInjected == null || NetworkManagerInjected.ItemDatabase == null)
            {
                return false;
            }

            emojiData = NetworkManagerInjected.ItemDatabase.GetItem(CardItemID) as EmojiCardData;
            return emojiData != null;
        }

        /// <summary>
        /// [기능]: 피해 없는 폭발 표현 상태로 전환하고 지연 Despawn을 예약합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void BeginExplosion()
        {
            if (!HasStateAuthority || IsExploding)
            {
                return;
            }

            IsExploding = true;
            IsStuck = false;
            IsTargetLocalSnapped = false;
            transform.SetParent(null, true);

            if (m_rb == null)
            {
                m_rb = GetComponent<Rigidbody>();
            }

            if (m_rb != null)
            {
                m_rb.linearVelocity = Vector3.zero;
                m_rb.angularVelocity = Vector3.zero;
                m_rb.isKinematic = true;
            }

            float duration = Mathf.Max(0.0f, m_explosionDuration);
            m_explosionDespawnTimer = TickTimer.CreateFromSeconds(Runner, duration);
            ApplyReplicatedStatePresentation(IsStuck, IsExploding);
        }

        /// <summary>
        /// [기능]: 복제된 부착 또는 폭발 상태 변경을 모든 peer의 로컬 표현에 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnReplicatedStateChanged()
        {
            ApplyReplicatedStatePresentation(IsStuck, IsExploding);
        }

        /// <summary>
        /// [기능]: 권위 상태 쓰기와 분리하여 레이어, Collider와 그래픽 표현만 로컬에 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="isStuck">복제된 부착 상태</param>
        /// <param name="isExploding">복제된 폭발 상태</param>
        private void ApplyReplicatedStatePresentation(bool isStuck, bool isExploding)
        {
            if (isStuck)
            {
                int interactionLayer = LayerMask.NameToLayer("Interaction");
                if (interactionLayer != -1)
                {
                    gameObject.layer = interactionLayer;
                }

                if (!isExploding && !m_hasPlayedAttachAudio)
                {
                    m_hasPlayedAttachAudio = true;
                    if (AudioServiceInjected == null)
                    {
                        TryRecoverDependency();
                    }
                    if (AudioServiceInjected != null)
                    {
                        AudioServiceInjected.PlayEmojiAttach(transform.position);
                    }
                }
            }

            if (isExploding)
            {
                Collider[] colliders = GetComponentsInChildren<Collider>(true);
                for (int index = 0; index < colliders.Length; index++)
                {
                    Collider targetCollider = colliders[index];
                    if (targetCollider != null)
                    {
                        targetCollider.enabled = false;
                    }
                }
            }
            if (!isExploding && m_flyingCollider != null)
            {
                m_flyingCollider.enabled = true;
                m_flyingCollider.isTrigger = isStuck;
            }

            UpdateExplosionVisuals(isExploding);
            UpdateVisuals(isStuck, isExploding);
        }

        /// <summary>
        /// [기능]: 동기화된 폭발 상태를 로컬 시각·사운드 표현으로 한 번 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="isExploding">복제된 폭발 상태</param>
        private void UpdateExplosionVisuals(bool isExploding)
        {
            if (!isExploding)
            {
                return;
            }

            if (m_decalGraphic != null)
            {
                m_decalGraphic.SetActive(false);
            }
            if (m_explosionEffect != null)
            {
                if (m_flyingGraphic != null)
                {
                    m_flyingGraphic.SetActive(false);
                }
                m_explosionEffect.SetActive(true);
            }
            else if (m_flyingGraphic != null)
            {
                m_flyingGraphic.SetActive(true);
            }

            if (m_hasPlayedExplosionVisuals)
            {
                return;
            }

            m_hasPlayedExplosionVisuals = true;
            if (m_explosionEffect == null && m_flyingGraphic != null)
            {
                m_localExplosionStartedAt = Time.unscaledTime;
                m_flyingGraphic.transform.localScale = m_flyingGraphicInitialScale;
            }
            if (m_explosionAudioSource != null && m_explosionAudioClip != null)
            {
                m_explosionAudioSource.PlayOneShot(m_explosionAudioClip);
            }
        }

        /// <summary>
        /// [기능]: 별도 VFX가 없을 때 비행 카드를 빠르게 확대하여 폭발 대체 표현을 제공합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void AnimateExplosionFallback()
        {
            if (!IsExploding || m_explosionEffect != null || m_flyingGraphic == null)
            {
                return;
            }

            float duration = Mathf.Max(0.01f, m_explosionDuration);
            float progress = Mathf.Clamp01((Time.unscaledTime - m_localExplosionStartedAt) / duration);
            m_flyingGraphic.transform.localScale =
                Vector3.LerpUnclamped(m_flyingGraphicInitialScale, m_flyingGraphicInitialScale * 1.8f, progress);
        }

        /// <summary>
        /// [설명]: 카드 아이템 ID 및 고정 상태에 따른 비주얼 업데이트
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Unity Safety 3.2 Fake Null 방지를 위해 물음표 연산자(?.) 제거 및 명시적 널 가드 교정
        /// </summary>
        /// <param name="isStuck">복제된 부착 상태</param>
        /// <param name="isExploding">복제된 폭발 상태</param>
        private void UpdateVisuals(bool isStuck, bool isExploding)
        {
            if (isExploding)
            {
                return;
            }

            if (m_flyingGraphic != null) m_flyingGraphic.SetActive(!isStuck);
            if (m_decalGraphic != null) m_decalGraphic.SetActive(isStuck);

            if (Object == null || !Object.IsValid)
            {
                return;
            }

            int cardItemID = CardItemID;
            bool stateChanged = (m_lastSyncedItemID != cardItemID) || (m_lastSyncedStuckState != isStuck);
            if (!stateChanged && m_isDecalGenerated == isStuck) return;
            m_lastSyncedItemID = cardItemID;
            m_lastSyncedStuckState = isStuck;

            if (cardItemID == 0) return;

            // [Fix]: 비주얼 갱신 전 의존성 복구 기전 재작동 및 Fake Null 방지 명시적 널 가드
            TryRecoverDependency();
            if (NetworkManagerInjected == null || NetworkManagerInjected.ItemDatabase == null) return;

            var itemData = NetworkManagerInjected.ItemDatabase.GetItem(cardItemID);
            if (!(itemData is EmojiCardData emojiData)) return;

            if (!isStuck && m_cardMeshRenderer != null && emojiData.CardMeshMaterial != null)
            {
                m_cardMeshRenderer.sharedMaterial = emojiData.CardMeshMaterial;
            }

            if (isStuck && !m_isDecalGenerated)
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
            if (!HasStateAuthority)
            {
                return;
            }

            if (m_rb == null)
            {
                m_rb = GetComponent<Rigidbody>();
            }

            if (stuck)
            {
                if (m_rb != null)
                {
                    if (!m_rb.isKinematic)
                    {
                        m_rb.linearVelocity = Vector3.zero;
                        m_rb.angularVelocity = Vector3.zero;
                    }
                    m_rb.isKinematic = true;
                }

                s_stuckProjectiles.Add(this);
                var pickup = GetComponentInChildren<ItemPickup>(true);
                if (pickup != null && CardItemID != 0)
                {
                    pickup.SetItemID(CardItemID);
                    pickup.RecoveryCount = RecoveryCount;
                }
            }
            else if (m_rb != null)
            {
                m_rb.isKinematic = false;
            }

            ApplyReplicatedStatePresentation(stuck, IsExploding);
        }

        public override void Despawned(NetworkRunner runner, bool hasState) { s_stuckProjectiles.Remove(this); s_activeProjectiles.Remove(this); base.Despawned(runner, hasState); }
    }
}
