using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using UnityEngine;
using GW_Devpirot.Player.Logic;

namespace GW_Devpirot.Items
{
    public class CooperativeCarryState : NetworkBehaviour
    {
        [SerializeField] private int m_defaultRequiredCarrierCount = 1;

        private int m_localRequiredCarrierCount = 1;
        private int m_localCarrierCount = 0;
        private bool m_localIsCarryActive = false;
        private readonly List<PlayerRef> m_localCarriers = new List<PlayerRef>();
        private readonly PlayerRef[] m_cachedCarrierRefs = new PlayerRef[4];
        private readonly GW_Devpirot.Player.PlayerInteractionController[] m_cachedCarrierControllers =
            new GW_Devpirot.Player.PlayerInteractionController[4];
        private bool m_isSpawned = false;

        [Networked] public int RequiredCarrierCountNet { get; set; } = 1;
        [Networked] public int CarrierCountNet { get; set; }
        [Networked] public NetworkBool IsCarryActiveNet { get; set; }

        [Networked, Capacity(4)]
        private NetworkArray<PlayerRef> Carriers => default;

        private Rigidbody m_rigidbody;

        private bool IsNetworkReady => Object != null && Object.IsValid && m_isSpawned;

        public int RequiredCarrierCount
        {
            get => IsNetworkReady ? RequiredCarrierCountNet : m_localRequiredCarrierCount;
            set
            {
                m_localRequiredCarrierCount = value;
                if (IsNetworkReady && HasStateAuthority)
                {
                    RequiredCarrierCountNet = value;
                }
            }
        }

        public int CarrierCount
        {
            get => IsNetworkReady ? CarrierCountNet : m_localCarrierCount;
            private set
            {
                m_localCarrierCount = value;
                if (IsNetworkReady && HasStateAuthority)
                {
                    CarrierCountNet = value;
                }
            }
        }

        public NetworkBool IsCarryActive
        {
            get => IsNetworkReady ? IsCarryActiveNet : (NetworkBool)m_localIsCarryActive;
            private set
            {
                m_localIsCarryActive = value;
                if (IsNetworkReady && HasStateAuthority)
                {
                    IsCarryActiveNet = value;
                }
            }
        }

        public bool IsFull => CarrierCount >= RequiredCarrierCount;

        public Vector3 CalculateAverageCarrierPosition(Vector3 fallbackPosition)
        {
            if (!IsNetworkReady || Runner == null || CarrierCountNet <= 0)
            {
                return fallbackPosition;
            }

            Vector3 sumPos = Vector3.zero;
            int count = 0;
            int carrierCount = Mathf.Min(CarrierCountNet, m_cachedCarrierRefs.Length);
            for (int index = 0; index < carrierCount; index++)
            {
                PlayerRef carrier = Carriers[index];
                if (carrier == PlayerRef.None)
                {
                    continue;
                }

                GW_Devpirot.Player.PlayerInteractionController controller = ResolveCarrierController(index, carrier);
                if (controller == null)
                {
                    continue;
                }

                sumPos += controller.CarryAnchorPosition;
                count++;
            }

            return count > 0 ? sumPos / count : fallbackPosition;
        }

        private GW_Devpirot.Player.PlayerInteractionController ResolveCarrierController(int index, PlayerRef carrier)
        {
            GW_Devpirot.Player.PlayerInteractionController cached = m_cachedCarrierControllers[index];
            if (m_cachedCarrierRefs[index] == carrier && cached != null)
            {
                return cached;
            }

            m_cachedCarrierRefs[index] = carrier;
            NetworkObject playerObject = Runner.GetPlayerObject(carrier);
            cached = playerObject != null
                ? playerObject.GetComponentInChildren<GW_Devpirot.Player.PlayerInteractionController>(true)
                : null;
            m_cachedCarrierControllers[index] = cached;
            return cached;
        }

        private void Awake()
        {
            m_localRequiredCarrierCount = m_defaultRequiredCarrierCount;
            m_rigidbody = GetComponent<Rigidbody>();
            if (m_rigidbody == null)
            {
                m_rigidbody = GetComponentInParent<Rigidbody>();
            }
        }

        public override void Spawned()
        {
            m_isSpawned = true;
            if (HasStateAuthority)
            {
                RequiredCarrierCountNet = m_localRequiredCarrierCount;
                CarrierCountNet = m_localCarrierCount;
                IsCarryActiveNet = (NetworkBool)m_localIsCarryActive;
                for (int i = 0; i < m_localCarriers.Count && i < 4; i++)
                {
                    Carriers.Set(i, m_localCarriers[i]);
                }
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            m_isSpawned = false;
        }

        public override void FixedUpdateNetwork()
        {
            if (!IsNetworkReady || !HasStateAuthority) return;

            if (!IsCarryActive)
            {
                if (m_rigidbody != null)
                {
                    m_rigidbody.velocity = Vector3.zero;
                    m_rigidbody.angularVelocity = Vector3.zero;
                }
            }
        }

        public IReadOnlyList<PlayerRef> GetCarriers()
        {
            if (IsNetworkReady)
            {
                var list = new List<PlayerRef>();
                int count = CarrierCountNet;
                for (int i = 0; i < count; i++)
                {
                    if (Carriers[i] != PlayerRef.None)
                    {
                        list.Add(Carriers[i]);
                    }
                }
                return list;
            }
            return m_localCarriers;
        }

        public bool TryAddCarrier(PlayerRef player)
        {
            if (player == PlayerRef.None) return false;
            if (IsNetworkReady && !HasStateAuthority) return false;

            List<PlayerRef> current = GetCarriers().ToList();
            if (current.Contains(player)) return false;
            if (current.Count >= 4) return false;

            CarrySnapshot snapshot = CarrySnapshot.From(RequiredCarrierCount, current.Select(p => p.RawEncoded).ToArray());
            CarryTransition transition = CooperativeCarryRules.Join(snapshot, player.RawEncoded);
            if (!transition.Accepted) return false;

            if (IsNetworkReady)
            {
                Carriers.Set(CarrierCountNet, player);
                CarrierCountNet++;
                IsCarryActiveNet = transition.State.IsCarryActive;
            }

            m_localCarriers.Add(player);
            m_localCarrierCount = m_localCarriers.Count;
            m_localIsCarryActive = transition.State.IsCarryActive;

            return true;
        }

        public bool RemoveCarrier(PlayerRef player)
        {
            if (player == PlayerRef.None) return false;
            if (IsNetworkReady && !HasStateAuthority) return false;

            List<PlayerRef> current = GetCarriers().ToList();
            if (!current.Contains(player)) return false;

            CarrySnapshot snapshot = CarrySnapshot.From(RequiredCarrierCount, current.Select(p => p.RawEncoded).ToArray());
            CarryTransition transition = CooperativeCarryRules.Leave(snapshot, player.RawEncoded);

            List<PlayerRef> nextCarriers = current.Where(p => p != player).ToList();
            if (IsNetworkReady)
            {
                for (int i = 0; i < 4; i++)
                {
                    Carriers.Set(i, i < nextCarriers.Count ? nextCarriers[i] : PlayerRef.None);
                }
                CarrierCountNet = nextCarriers.Count;
                IsCarryActiveNet = transition.State.IsCarryActive;
            }

            m_localCarriers.Clear();
            m_localCarriers.AddRange(nextCarriers);
            m_localCarrierCount = nextCarriers.Count;
            m_localIsCarryActive = transition.State.IsCarryActive;

            if (!IsCarryActive && m_rigidbody != null)
            {
                m_rigidbody.velocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
            }

            return true;
        }

        public void PruneCarriers(Predicate<PlayerRef> remainsValid)
        {
            if (remainsValid == null) return;
            if (IsNetworkReady && !HasStateAuthority) return;

            List<PlayerRef> current = GetCarriers().ToList();
            List<PlayerRef> validCarriers = current.Where(p => remainsValid(p)).ToList();
            if (validCarriers.Count == current.Count) return;

            if (IsNetworkReady)
            {
                for (int i = 0; i < 4; i++)
                {
                    Carriers.Set(i, i < validCarriers.Count ? validCarriers[i] : PlayerRef.None);
                }
                CarrierCountNet = validCarriers.Count;
                IsCarryActiveNet = validCarriers.Count >= RequiredCarrierCount;
            }

            m_localCarriers.Clear();
            m_localCarriers.AddRange(validCarriers);
            m_localCarrierCount = validCarriers.Count;
            m_localIsCarryActive = validCarriers.Count >= RequiredCarrierCount;

            if (!IsCarryActive && m_rigidbody != null)
            {
                m_rigidbody.velocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
            }
        }
    }
}
