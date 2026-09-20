using UnityEngine;
using Fusion;
using System.Collections.Generic;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using Unity.Collections;
using VContainer;

namespace GW_Devpirot.Props
{
    #region 데이터 모델 (DTO)
    [System.Serializable]
    public class DropEntry
    {
        public int item;
        public float probability;
        public int quantity;
    }

    [System.Serializable]
    internal class DropTableWrapper
    {
        public List<DropEntry> drops;
    }
    #endregion

    /// <summary>
    /// [설명]: 상호작용 및 파괴가 가능한 일반 사물 프로토타입 클래스입니다.
    /// IPickable, IDestructible 인터페이스를 구현하며 네트워크 동기화를 지원합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Rigidbody))]
    public class InteractableProp : NetworkBehaviour, IPickable, IDestructible, IInteractable
    {
        #region 에디터 설정
        [Header("사물 설정")]
        [Tooltip("최대 체력 (파괴 전까지 견딜 수 있는 데미지)")]
        [SerializeField] private float m_maxHealth = 100f;

        [Tooltip("파괴 시 생성될 이펙트 프리팹 (예: 폭발, 파편)")]
        [SerializeField] private GameObject m_destroyEffectPrefab;

        [Tooltip("파괴 시 주변에 가할 폭발력")]
        [SerializeField] private float m_explosionForce = 4.0f;

        [Tooltip("파괴 시 폭발 영향 범위")]
        [SerializeField] private float m_explosionRadius = 1.5f;

        [Tooltip("중력 계수 (0~100)")]
        [SerializeField, Range(0f, 100f)] private float m_gravityRatio = 1.0f;

        [Tooltip("충돌 사용 여부 (0: 비충돌, 1: 충돌)")]
        [SerializeField] private bool m_useCollision = true;

        [Tooltip("잡기 가능 여부 (0: 불가, 1: 가능)")]
        [SerializeField] private bool m_isGrabbable = false;

        [Tooltip("파괴 가능 여부 (0: 불가, 1: 가능)")]
        [SerializeField] private bool m_isBreakable = false;

        [Tooltip("드롭 테이블 리소스 키 (Assets/_Game/Resources/Data/Props/ 폴더 내 파일 이름)")]
        [SerializeField] private string m_dropTableKey = "";

        [Tooltip("아이템 드롭 스폰 높이 보정 (Transform 위치 기준 플러스 오프셋)")]
        [SerializeField] private float m_dropSpawnHeight = 1.0f;

        [Header("정보 설정 (Info Settings)")]
        [Tooltip("오브젝트 이름 로컬라이징 키")]
        [SerializeField] private string m_objectNameKey = "";
        [SerializeField] private GW_Devpirot.Items.KoreanItemNameTable m_itemNameTable;

        [Tooltip("오브젝트 설명 로컬라이징 키")]
        [SerializeField] private string m_objectDescKey = "";
        #endregion

        #region 내부 상수 및 필드
        [Networked] private float CurrentHealth { get; set; }
        
        [HideInInspector]
        [Networked, OnChangedRender(nameof(OnIsPickedChanged))]
        public bool IsPicked { get; set; }
        
        [Networked, OnChangedRender(nameof(OnExplodedChanged))] 
        private bool IsExploded { get; set; }
        [Networked] private Vector3 ExplosionPoint { get; set; }
        [Networked] private TickTimer DespawnTimer { get; set; }

        [Networked] private NetworkBool CanCollide { get; set; }

        [HideInInspector]
        [Networked] public NetworkBool IsBreakable { get; set; }
        [HideInInspector]
        [Networked] public NetworkBool CanGrab { get; set; }

        [HideInInspector]
        [Networked] public string ObjectNameKey { get; set; }
        [HideInInspector]
        [Networked] public string ObjectDescKey { get; set; }

        private Rigidbody m_rigidbody;
        private Collider[] m_colliders;
        private bool m_localExplosionDone = false;

        /// <summary>
        /// [설명]: VContainer를 통해 주입된 전역 네트워크 매니저입니다.
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }
        #endregion

        #region 유니티 생명주기
        public override void Spawned()
        {
            m_rigidbody = GetComponent<Rigidbody>();
            m_colliders = GetComponentsInChildren<Collider>(true);

            // [Auto-Recovery]: 의존성 주입이 누락된 경우(씬 배치 사물 등) 수동 주입 시도
            if (NetworkManagerInjected == null)
            {
                var scope = VContainer.Unity.LifetimeScope.Find<VContainer.Unity.LifetimeScope>(gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    scope.Container.Inject(this);
                }
            }

            // [Diagnostic]: 런타임 레이어 설정 및 주입 상태 확인
            string injectionStatus = NetworkManagerInjected != null ? "Success" : "Failed";
            Debug.Log($"[InteractableProp] Spawned: {gameObject.name} (Layer: {gameObject.layer}, DI: {injectionStatus})");

            if (HasStateAuthority)
            {
                CurrentHealth = m_maxHealth;
                IsPicked = false;
                IsExploded = false;
                CanCollide = m_useCollision;
                CanGrab = m_isGrabbable;
                IsBreakable = m_isBreakable;
                ObjectNameKey = m_objectNameKey;
                ObjectDescKey = m_objectDescKey;
            }

            if (m_rigidbody != null)
            {
                m_rigidbody.useGravity = false;
            }
        }

        public override void FixedUpdateNetwork()
        {
            // 서버 권한으로 커스텀 중력 적용 (들고 있지 않을 때)
            if (HasStateAuthority && !IsPicked && !IsExploded && m_rigidbody != null)
            {
                m_rigidbody.AddForce(Physics.gravity * m_gravityRatio, ForceMode.Acceleration);
            }

            // 서버에서만 제거 타이머를 체크합니다.
            if (HasStateAuthority && DespawnTimer.Expired(Runner))
            {
                Runner.Despawn(Object);
            }
        }
        #endregion

        #region IPickable 구현
        private bool m_isGrabLocked = false;
        private bool m_wasKinematicBeforeGrab = false;
        private bool m_wasUseGravityBeforeGrab = false;

        public bool CanPick 
        {
            get
            {
                if (Object == null || !Object.IsValid || !HasStateAuthority)
                {
                    return false;
                }
                return CanGrab && !IsPicked && !IsExploded && !m_isGrabLocked;
            }
        }

        public void LockForGrab(Transform parent)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority) return;
            if (m_isGrabLocked || IsPicked) return;

            m_isGrabLocked = true;

            if (m_rigidbody != null)
            {
                m_wasKinematicBeforeGrab = m_rigidbody.isKinematic;
                m_wasUseGravityBeforeGrab = m_rigidbody.useGravity;
            }

            CacheAndDisableColliders();
            OnPickedUp(parent);
        }

        public void ReleaseFromGrab(Vector3 dropPosition)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority) return;
            if (!m_isGrabLocked && !IsPicked) return;

            m_isGrabLocked = false;
            if (transform != null && dropPosition != Vector3.zero)
            {
                transform.position = dropPosition;
            }

            OnDropped(Vector3.zero);

            if (m_rigidbody != null)
            {
                m_rigidbody.isKinematic = m_wasKinematicBeforeGrab;
                m_rigidbody.useGravity = m_wasUseGravityBeforeGrab;
                m_rigidbody.linearVelocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
            }

            RestoreColliders();
        }

        private void OnIsPickedChanged()
        {
            if (IsPicked)
            {
                CacheAndDisableColliders();
            }
            else
            {
                RestoreColliders();
            }
        }

        private bool m_isSnapshotActive = false;
        private bool[] m_cachedColliderStates;

        private void CacheAndDisableColliders()
        {
            if (m_isSnapshotActive) return;
            m_isSnapshotActive = true;

            if (m_colliders == null || m_colliders.Length == 0)
            {
                m_colliders = GetComponentsInChildren<Collider>(true);
            }

            if (m_cachedColliderStates == null || m_cachedColliderStates.Length != m_colliders.Length)
            {
                m_cachedColliderStates = new bool[m_colliders.Length];
            }

            for (int index = 0; index < m_colliders.Length; index++)
            {
                if (m_colliders[index] != null)
                {
                    m_cachedColliderStates[index] = m_colliders[index].enabled;
                    m_colliders[index].enabled = false;
                }
            }
        }

        private void RestoreColliders()
        {
            if (!m_isSnapshotActive) return;
            m_isSnapshotActive = false;

            if (m_colliders == null)
            {
                m_colliders = GetComponentsInChildren<Collider>(true);
            }

            if (m_cachedColliderStates != null)
            {
                for (int index = 0; index < m_colliders.Length; index++)
                {
                    if (m_colliders[index] != null && index < m_cachedColliderStates.Length)
                    {
                        m_colliders[index].enabled = m_cachedColliderStates[index];
                    }
                }
            }
        }

        public void OnPickedUp(Transform parent)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority)
            {
                return;
            }

            IsPicked = true;

            if (m_rigidbody != null)
            {
                if (!m_rigidbody.isKinematic)
                {
                    m_rigidbody.linearVelocity = Vector3.zero;
                    m_rigidbody.angularVelocity = Vector3.zero;
                }
                m_rigidbody.isKinematic = true;
                m_rigidbody.useGravity = false;
            }
        }

        public void OnDropped(Vector3 force, Fusion.PlayerRef droppingPlayer = default)
        {
            if (Object != null && Object.IsValid && !HasStateAuthority) return;

            IsPicked = false;
            if (m_rigidbody != null)
            {
                m_rigidbody.isKinematic = false;
                m_rigidbody.AddForce(force, ForceMode.Impulse);
            }
        }
        #endregion
        
        #region IInteractable 구현
        /// <summary>
        /// [설명]: 상호작용 실행 (현재는 집기 위주이므로 필요 시 확장)
        /// </summary>
        public void Interact(NetworkRunner runner, PlayerRef player)
        {
            // 상호작용 로직이 필요한 경우 여기에 작성 (예: 상자 열기)
        }

        /// <summary>
        /// [설명]: 유효한 네트워크 키 또는 기존 직렬화 키를 공통 한국어 테이블로 해석합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public string GetInteractText()
        {
            bool isSpawned = Object != null && Object.IsValid;
            string key = isSpawned ? ObjectNameKey : m_objectNameKey;
            string fallback = string.IsNullOrEmpty(key) ? gameObject.name : key;
            string displayName = m_itemNameTable != null ? m_itemNameTable.Resolve(key, fallback) : fallback;

            if (isSpawned ? (bool)CanGrab : m_isGrabbable)
            {
                return $"[E] {displayName} 들기";
            }
            
            return $"[E] {displayName}";
        }

        /// <summary>
        /// [설명]: 상호작용 가능 여부를 반환합니다.
        /// </summary>
        public bool CanInteract()
        {
            // [Safety]: 네트워크 속성 접근 전 스폰 여부 확인 (InvalidOperationException 방지)
            if (Object == null || !Object.IsValid) return false;
            
            return !IsExploded;
        }
        #endregion

        #region IDestructible 구현
        public void OnDamage(float amount, Vector3 point, Vector3 direction)
        {
            bool hasValidBreakEvent = amount > 0f;
            if (!PropDropRules.ShouldBreak(IsBreakable, IsExploded, hasValidBreakEvent)) return;

            if (!HasStateAuthority) return;

            CurrentHealth = 0f;
            // 상태 동기화를 위해 즉시 제거하지 않고 IsExploded를 true로 설정합니다.
            ExplosionPoint = point;
            IsExploded = true;

            // 서버 권위에서 즉시 아이템 스폰 (네트워크 시뮬레이션 타이밍)
            SpawnDrops();

            // 모든 클라이언트가 Render에서 변화를 감지할 시간을 줍니다. (0.2초면 충분)
            DespawnTimer = TickTimer.CreateFromSeconds(Runner, 0.2f);
        }


        /// <summary>
        /// [설명]: IsExploded 속성이 변경될 때 모든 클라이언트에서 실행됩니다. (Fusion 2 OnChangedRender 표준)
        /// </summary>
        private void OnExplodedChanged()
        {
            TryPlayExplosionEffect();
        }

        private void TryPlayExplosionEffect()
        {
            if (m_localExplosionDone) return;
            m_localExplosionDone = true;

            // 이미 자식들이 비활성화 되었거나 파괴 중일 수 있으므로 로컬 렌더러 등을 먼저 숨깁니다.
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                renderer.enabled = false;
            }

            // 파괴 이펙트 프리팹이 있을 경우에만 파편(Debris) 생성 및 물리 적용
            if (m_destroyEffectPrefab != null)
            {
                var effect = Instantiate(m_destroyEffectPrefab, transform.position, transform.rotation);
                effect.transform.localScale = transform.localScale;

                var rigidbodies = effect.GetComponentsInChildren<Rigidbody>();
                foreach (var rb in rigidbodies)
                {
                    rb.AddExplosionForce(m_explosionForce, ExplosionPoint, m_explosionRadius, 0f, ForceMode.Impulse);
                }
            }
        }

        /// <summary>
        /// [설명]: 설정된 드롭 테이블에 따라 아이템을 스폰합니다.
        /// </summary>
        private void SpawnDrops()
        {
            if (string.IsNullOrEmpty(m_dropTableKey)) return;

            try
            {
                // Resources 폴더에서 JSON 텍스트 에셋 로드
                string path = "Data/Props/" + m_dropTableKey;
                var textAsset = Resources.Load<TextAsset>(path);
                
                if (textAsset == null)
                {
                    Debug.LogWarning($"[InteractableProp] 드롭 테이블 리소스를 찾을 수 없습니다: {path}");
                    return;
                }

                string jsonContent = textAsset.text;
                if (!PropDropRules.TryParse(jsonContent, out var entries))
                {
                    Debug.LogWarning($"[InteractableProp] 드롭 테이블 JSON 검증 실패 (Key: {m_dropTableKey})");
                    return;
                }

                if (NetworkManagerInjected == null || NetworkManagerInjected.ItemDatabase == null)
                {
                    Debug.LogError("[InteractableProp] NetworkManager 또는 ItemDatabase가 주입되지 않아 아이템을 드롭할 수 없습니다. DI 컨테이너 설정을 확인하십시오.");
                    return;
                }

                foreach (var entry in entries)
                {
                    float rand = Random.value;
                    if (rand <= entry.probability)
                    {
                        var itemData = NetworkManagerInjected.ItemDatabase.GetItem(entry.item);
                        if (itemData != null && itemData.WorldPrefab != null)
                        {
                            for (int i = 0; i < entry.quantity; i++)
                            {
                                // 약간의 랜덤 오프셋 + 높이 보정(m_dropSpawnHeight)을 주어 스폰
                                Vector3 spawnPos = transform.position + (Vector3.up * m_dropSpawnHeight) + (Random.insideUnitSphere * 0.5f);
                                var spawnedItem = Runner.Spawn(itemData.WorldPrefab, spawnPos, Quaternion.identity);
                                
                                // 아이템 ID 설정
                                if (spawnedItem.TryGetComponent<Items.ItemPickup>(out var pickup))
                                {
                                    pickup.SetItemID(entry.item);
                                }

                                // 물리 효과 추가 (무중력 느낌 방지 및 팝업 연출)
                                if (spawnedItem.TryGetComponent<Rigidbody>(out var rb))
                                {
                                    Vector3 burstForce = (Vector3.up * 3f) + (Random.insideUnitSphere * 1.5f);
                                    rb.AddForce(burstForce, ForceMode.Impulse);
                                }
                            }
                        }
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[InteractableProp] 드롭 테이블 파싱 실패 (Key: {m_dropTableKey}): {e.Message}");
            }
        }

        private void OnCollisionSettingsChanged()
        {
            if (IsPicked)
            {
                CacheAndDisableColliders();
            }
            else
            {
                RestoreColliders();
            }
        }
        #endregion
    }
}
