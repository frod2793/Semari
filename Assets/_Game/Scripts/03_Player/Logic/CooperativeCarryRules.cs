using System;
using System.Collections.Generic;
using System.Linq;

namespace GW_Devpirot.Player.Logic
{
    public readonly struct CarrySnapshot
    {
        public int RequiredCarrierCount { get; }
        public int[] CarrierIds { get; }

        public int CarrierCount => CarrierIds != null ? CarrierIds.Length : 0;
        public bool IsCarryActive => CarrierCount >= RequiredCarrierCount;

        public CarrySnapshot(int requiredCarrierCount, int[] carrierIds)
        {
            RequiredCarrierCount = Math.Max(1, Math.Min(4, requiredCarrierCount));
            CarrierIds = carrierIds ?? Array.Empty<int>();
        }

        public static CarrySnapshot Empty(int requiredCarrierCount)
        {
            return new CarrySnapshot(requiredCarrierCount, Array.Empty<int>());
        }

        public static CarrySnapshot From(int requiredCarrierCount, params int[] playerIds)
        {
            return new CarrySnapshot(requiredCarrierCount, playerIds != null ? playerIds.Distinct().ToArray() : Array.Empty<int>());
        }
    }

    public readonly struct CarryTransition
    {
        public CarrySnapshot State { get; }
        public bool Accepted { get; }

        public CarryTransition(CarrySnapshot state, bool accepted)
        {
            State = state;
            Accepted = accepted;
        }
    }

    public static class CooperativeCarryRules
    {
        public static CarryTransition Join(CarrySnapshot state, int playerId)
        {
            if (state.CarrierIds.Contains(playerId))
            {
                return new CarryTransition(state, false);
            }

            var list = state.CarrierIds.ToList();
            list.Add(playerId);
            var next = new CarrySnapshot(state.RequiredCarrierCount, list.ToArray());
            return new CarryTransition(next, true);
        }

        public static CarryTransition Leave(CarrySnapshot state, int playerId)
        {
            if (!state.CarrierIds.Contains(playerId))
            {
                return new CarryTransition(state, false);
            }

            var list = state.CarrierIds.Where(id => id != playerId).ToArray();
            var next = new CarrySnapshot(state.RequiredCarrierCount, list);
            return new CarryTransition(next, true);
        }

        public static CarryTransition Prune(CarrySnapshot state, Predicate<int> remainsValid)
        {
            if (remainsValid == null)
            {
                return new CarryTransition(state, false);
            }

            var list = state.CarrierIds.Where(id => remainsValid(id)).ToArray();
            bool changed = list.Length != state.CarrierCount;
            var next = new CarrySnapshot(state.RequiredCarrierCount, list);
            return new CarryTransition(next, changed);
        }
    }
}
