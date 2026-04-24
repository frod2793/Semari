using UnityEngine;
using Fusion;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using VContainer;
using DecalCollider.Runtime;

namespace GW_Devpirot.Projectiles
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NetworkTransform))]
    public class EmojiProjectile : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("물리 설정")]
        [SerializeField] private LayerMask m_collisionLayer;
        [SerializeField, Range(0f, 100f)] private float m_gravityRatio = 1.0f;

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

        #region 초기화 및 생명주기
        public void Initialize(int itemID, Vector3 forward, int recoveryCount, float throwForce, float upwardForce)
        {
            CardItemID = itemID; InitialForward = forward; RecoveryCount = recoveryCount; ThrowForce = throwForce; UpwardForce = upwardForce;
            var pickup = GetComponentInChildren<ItemPickup>(true);
            if (pickup != null) { pickup.SetItemID(itemID); pickup.RecoveryCount = recoveryCount; }
        }

        public override void Spawned()
        {
            m_rb = GetComponent<Rigidbody>(); transform.rotation = Quaternion.identity; m_isDecalGenerated = false;
            if (m_flyingCollider != null) m_flyingCollider.enabled = !IsStuck;
            if (m_rb != null) { m_rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; m_rb.isKinematic = false; m_rb.useGravity = false;
                if (HasStateAuthority && !IsStuck && ThrowForce > 0) m_rb.AddForce((InitialForward * ThrowForce) + (Vector3.up * UpwardForce), ForceMode.Impulse);
            }
            if (IsStuck) SetStuckState(true);
            if (CardItemID != 0) UpdateVisuals();
        }

        public override void FixedUpdateNetwork()
        {
            if (IsStuck) {
                if (m_rb != null && !m_rb.isKinematic) { m_rb.linearVelocity = Vector3.zero; m_rb.angularVelocity = Vector3.zero; m_rb.isKinematic = true; }
                if (HasStateAuthority && IsTargetLocalSnapped) { transform.localPosition = TargetLocalPos; transform.localRotation = TargetLocalRot; }
            } else if (HasStateAuthority && m_rb != null && !m_rb.isKinematic) m_rb.AddForce(Physics.gravity * m_gravityRatio, ForceMode.Acceleration);
        }

        public override void Render() { if (m_rb != null && m_rb.isKinematic != IsStuck) SetStuckState(IsStuck); UpdateVisuals(); }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || !HasStateAuthority || IsStuck || !IsValidCollision(collision)) return;
            if (CheckExceedsLimit()) { Runner.Despawn(Object); return; }

            ContactPoint contact = collision.contacts[0];
            Vector3 normal = contact.normal;
            Vector3 point = contact.point;

            // 정밀 표면 정보 획득 및 Self-Hit 방지
            var colliders = GetComponentsInChildren<Collider>();
            foreach (var c in colliders) c.enabled = false;

            Vector3 impactDir = transform.forward;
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

        private void UpdateVisuals()
        {
            bool stateChanged = (m_lastSyncedItemID != CardItemID) || (m_lastSyncedStuckState != IsStuck);
            if (!stateChanged && m_isDecalGenerated == IsStuck) return;
            m_lastSyncedItemID = CardItemID; m_lastSyncedStuckState = IsStuck;
            
            if (m_flyingGraphic != null) m_flyingGraphic.SetActive(!IsStuck);
            if (m_decalGraphic != null) m_decalGraphic.SetActive(IsStuck);
            
            if (CardItemID == 0) return;
            if (NetworkManagerInjected?.ItemDatabase == null) return;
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
                m_decalSpriteRenderer.sprite = emojiData.DecalSprite;
                decalComp.sourceSpriteRenderer = m_decalSpriteRenderer;
                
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
            if (m_decalSpriteRenderer != null) m_decalSpriteRenderer.enabled = false;
        }

        private bool CheckExceedsLimit() {
            int count = 0; foreach (var p in s_stuckProjectiles) if (p?.Object?.InputAuthority == Object.InputAuthority) count++;
            return count >= 12;
        }

        private bool IsValidCollision(Collision c) {
            if (c.gameObject.CompareTag("Player")) return false;
            if (c.collider != null && c.collider.isTrigger) return false;
            return ((1 << c.gameObject.layer) & m_collisionLayer) != 0;
        }

        private void HandleParenting(Collision c) {
            if (c.transform != null && c.rigidbody != null) transform.SetParent(c.transform, true);
            else transform.SetParent(null);
        }

        private void SetStuckState(bool stuck) {
            if (m_rb == null) m_rb = GetComponent<Rigidbody>();
            if (stuck) {
                m_rb.linearVelocity = Vector3.zero; m_rb.angularVelocity = Vector3.zero; m_rb.isKinematic = true;
                int layer = LayerMask.NameToLayer("Interaction"); if (layer != -1) gameObject.layer = layer;
                if (HasStateAuthority) { s_stuckProjectiles.Add(this); var pickup = GetComponentInChildren<ItemPickup>(true);
                    if (pickup != null && CardItemID != 0) { pickup.SetItemID(CardItemID); pickup.RecoveryCount = RecoveryCount; }
                }
            } else m_rb.isKinematic = false;
            if (m_flyingCollider != null) { m_flyingCollider.enabled = true; m_flyingCollider.isTrigger = stuck; }
        }

        public override void Despawned(NetworkRunner runner, bool hasState) { s_stuckProjectiles.Remove(this); base.Despawned(runner, hasState); }
    }
}
