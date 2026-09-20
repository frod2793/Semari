using System.Collections.Generic;
using System.Linq;
using Fusion;

namespace GW_Devpirot.Systems
{
    public readonly struct MinimapWorldEmojiState
    {
        public NetworkId ObjectId { get; }
        public int ItemId { get; }
        public float WorldX { get; }
        public float WorldZ { get; }
        public bool IsAttached { get; }

        public MinimapWorldEmojiState(NetworkId objectId, int itemId, float worldX, float worldZ, bool isAttached)
        {
            ObjectId = objectId;
            ItemId = itemId;
            WorldX = worldX;
            WorldZ = worldZ;
            IsAttached = isAttached;
        }
    }

    public static class MinimapEmojiStatePolicy
    {
        public static int SelectAttached(
            IReadOnlyList<MinimapWorldEmojiState> source,
            MinimapWorldEmojiState[] destination)
        {
            if (source == null || destination == null || destination.Length == 0) return 0;

            var attached = new List<MinimapWorldEmojiState>();
            for (int i = 0; i < source.Count; i++)
            {
                if (source[i].IsAttached && source[i].ObjectId.IsValid)
                {
                    attached.Add(source[i]);
                }
            }

            attached.Sort((a, b) => a.ObjectId.Raw.CompareTo(b.ObjectId.Raw));

            int count = System.Math.Min(attached.Count, destination.Length);
            for (int i = 0; i < count; i++)
            {
                destination[i] = attached[i];
            }

            return count;
        }

        public static NetworkId[] FindRemoved(
            IReadOnlyList<NetworkId> previous,
            IReadOnlyList<NetworkId> current)
        {
            if (previous == null) return System.Array.Empty<NetworkId>();
            if (current == null) return previous.ToArray();

            var currentSet = new HashSet<NetworkId>(current);
            var removed = new List<NetworkId>();

            for (int i = 0; i < previous.Count; i++)
            {
                if (!currentSet.Contains(previous[i]))
                {
                    removed.Add(previous[i]);
                }
            }

            return removed.ToArray();
        }
    }
}
