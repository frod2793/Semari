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
        [Networked] public int RequiredCarrierCount { get; set; } = 1;
        [Networked] public int CarrierCount { get; set; }
        [Networked] public NetworkBool IsCarryActive { get; set; }

        [Networked, Capacity(4)]
        private NetworkArray<PlayerRef> Carriers => default;

        public IReadOnlyList<PlayerRef> GetCarriers()
        {
            var list = new List<PlayerRef>();
            for (int i = 0; i < CarrierCount; i++)
            {
                if (Carriers[i] != PlayerRef.None)
                {
                    list.Add(Carriers[i]);
                }
            }
            return list;
        }

        public bool TryAddCarrier(PlayerRef player)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority || player == PlayerRef.None) return false;
            
            List<PlayerRef> current = GetCarriers().ToList();
            if (current.Contains(player)) return false;
            if (current.Count >= 4) return false;

            CarrySnapshot snapshot = CarrySnapshot.From(RequiredCarrierCount, current.Select(p => p.RawEncoded).ToArray());
            CarryTransition transition = CooperativeCarryRules.Join(snapshot, player.RawEncoded);
            if (!transition.Accepted) return false;

            Carriers.Set(CarrierCount, player);
            CarrierCount++;
            IsCarryActive = transition.State.IsCarryActive;
            return true;
        }

        public bool RemoveCarrier(PlayerRef player)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority || player == PlayerRef.None) return false;

            List<PlayerRef> current = GetCarriers().ToList();
            if (!current.Contains(player)) return false;

            CarrySnapshot snapshot = CarrySnapshot.From(RequiredCarrierCount, current.Select(p => p.RawEncoded).ToArray());
            CarryTransition transition = CooperativeCarryRules.Leave(snapshot, player.RawEncoded);

            List<PlayerRef> nextCarriers = current.Where(p => p != player).ToList();
            for (int i = 0; i < 4; i++)
            {
                Carriers.Set(i, i < nextCarriers.Count ? nextCarriers[i] : PlayerRef.None);
            }
            CarrierCount = nextCarriers.Count;
            IsCarryActive = transition.State.IsCarryActive;
            return true;
        }

        public void PruneCarriers(Predicate<PlayerRef> remainsValid)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority || remainsValid == null) return;

            List<PlayerRef> current = GetCarriers().ToList();
            List<PlayerRef> validCarriers = current.Where(p => remainsValid(p)).ToList();
            if (validCarriers.Count == current.Count) return;

            for (int i = 0; i < 4; i++)
            {
                Carriers.Set(i, i < validCarriers.Count ? validCarriers[i] : PlayerRef.None);
            }
            CarrierCount = validCarriers.Count;
            IsCarryActive = CarrierCount >= RequiredCarrierCount;
        }
    }
}
