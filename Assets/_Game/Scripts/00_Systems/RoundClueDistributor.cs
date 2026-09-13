using System;
using System.Collections.Generic;
using GW_Devpirot.Data;
using GW_Devpirot.Items.Lab;

namespace GW_Devpirot.Systems
{
    public enum LabKeyKind : byte
    {
        None = 0,
        Card = 1,
        Floppy = 2,
        SmallKey = 3
    }

    /// <summary>
    /// [기능]: 라운드 단서를 정렬된 플레이어 순서에 따라 결정적으로 분배합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoundClueDistributor
    {
        public static (LabKeyKind Kind, VaultKeyColor Color) ExtractKindAndColor(LabKeyIdentity identity)
        {
            switch (identity)
            {
                case LabKeyIdentity.CardRed: return (LabKeyKind.Card, VaultKeyColor.Red);
                case LabKeyIdentity.CardBlue: return (LabKeyKind.Card, VaultKeyColor.Blue);
                case LabKeyIdentity.CardYellow: return (LabKeyKind.Card, VaultKeyColor.Yellow);
                case LabKeyIdentity.FloppyRed: return (LabKeyKind.Floppy, VaultKeyColor.Red);
                case LabKeyIdentity.FloppyBlue: return (LabKeyKind.Floppy, VaultKeyColor.Blue);
                case LabKeyIdentity.FloppyYellow: return (LabKeyKind.Floppy, VaultKeyColor.Yellow);
                case LabKeyIdentity.SmallKeyRed: return (LabKeyKind.SmallKey, VaultKeyColor.Red);
                case LabKeyIdentity.SmallKeyBlue: return (LabKeyKind.SmallKey, VaultKeyColor.Blue);
                case LabKeyIdentity.SmallKeyYellow: return (LabKeyKind.SmallKey, VaultKeyColor.Yellow);
                default: return (LabKeyKind.None, (VaultKeyColor)0);
            }
        }

        public static IReadOnlyList<RoundClueDTO> CreateCoreClues(
            LabKeyIdentity correctKey,
            LabKeyIdentity trapKey,
            int arrestMinuteOfDay)
        {
            (LabKeyKind kind, VaultKeyColor color) = ExtractKindAndColor(correctKey);
            return new[]
            {
                new RoundClueDTO { Kind = RoundClueKind.CorrectKeyKind, IntegerValue = (int)kind },
                new RoundClueDTO { Kind = RoundClueKind.CorrectKeyColor, IntegerValue = (int)color },
                new RoundClueDTO { Kind = RoundClueKind.TrapKey, IntegerValue = (int)trapKey },
                new RoundClueDTO { Kind = RoundClueKind.ArrestTime, IntegerValue = arrestMinuteOfDay }
            };
        }

        public static IReadOnlyDictionary<int, IReadOnlyList<RoundClueDTO>> Distribute(
            IReadOnlyList<int> playerIds,
            LabKeyIdentity correctKey,
            LabKeyIdentity trapKey,
            int arrestMinuteOfDay)
        {
            IReadOnlyList<RoundClueDTO> clues = CreateCoreClues(correctKey, trapKey, arrestMinuteOfDay);
            return Distribute(playerIds, clues);
        }

        /// <summary>
        /// [기능]: 서버 라운드 초기화에서 진실 내용을 보존한 핵심 단서 순서를 한 번 섞습니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static IReadOnlyList<RoundClueDTO> CreateShuffledCoreClues(
            LabKeyIdentity correctKey,
            LabKeyIdentity trapKey,
            int arrestMinuteOfDay,
            Func<int, int, int> rng)
        {
            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }

            var clues = new List<RoundClueDTO>(CreateCoreClues(correctKey, trapKey, arrestMinuteOfDay));
            for (int index = clues.Count - 1; index > 0; index--)
            {
                int other = rng(0, index + 1);
                if (other < 0 || other > index)
                {
                    throw new ArgumentOutOfRangeException(nameof(rng), "난수는 요청한 단서 인덱스 범위 안이어야 합니다.");
                }

                (clues[index], clues[other]) = (clues[other], clues[index]);
            }

            return clues;
        }

        /// <summary>
        /// [기능]: 플레이어별 라운드 단서 목록을 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static IReadOnlyDictionary<int, IReadOnlyList<RoundClueDTO>> Distribute(
            IReadOnlyList<int> playerIds,
            IReadOnlyList<RoundClueDTO> clues)
        {
            if (playerIds == null || playerIds.Count == 0)
            {
                throw new ArgumentException("플레이어가 한 명 이상 필요합니다.", nameof(playerIds));
            }

            if (clues == null || (clues.Count != 3 && clues.Count != 4))
            {
                throw new ArgumentException("핵심 단서는 3개 또는 4개여야 합니다.", nameof(clues));
            }

            var sortedPlayerIds = new List<int>(playerIds);
            sortedPlayerIds.Sort();
            for (int index = 1; index < sortedPlayerIds.Count; index++)
            {
                if (sortedPlayerIds[index - 1] == sortedPlayerIds[index])
                {
                    throw new ArgumentException("플레이어 ID는 중복될 수 없습니다.", nameof(playerIds));
                }
            }

            var result = new Dictionary<int, IReadOnlyList<RoundClueDTO>>(sortedPlayerIds.Count);
            var assignments = new List<RoundClueDTO>[sortedPlayerIds.Count];
            for (int index = 0; index < sortedPlayerIds.Count; index++)
            {
                assignments[index] = new List<RoundClueDTO>();
            }

            if (clues.Count == 4)
            {
                if (sortedPlayerIds.Count == 1)
                {
                    assignments[0].AddRange(clues);
                }
                else if (sortedPlayerIds.Count == 2)
                {
                    assignments[0].Add(clues[0]);
                    assignments[0].Add(clues[2]);
                    assignments[1].Add(clues[1]);
                    assignments[1].Add(clues[3]);
                }
                else if (sortedPlayerIds.Count == 3)
                {
                    assignments[0].Add(clues[0]);
                    assignments[1].Add(clues[1]);
                    assignments[2].Add(clues[2]);
                    assignments[2].Add(clues[3]);
                }
                else
                {
                    for (int index = 0; index < sortedPlayerIds.Count; index++)
                    {
                        assignments[index].Add(clues[index % 4]);
                    }
                }
            }
            else
            {
                for (int index = 0; index < sortedPlayerIds.Count; index++)
                {
                    assignments[index].Add(clues[index % 3]);
                }

                if (sortedPlayerIds.Count == 2)
                {
                    assignments[0].Add(clues[2]);
                }
            }

            for (int index = 0; index < sortedPlayerIds.Count; index++)
            {
                result.Add(sortedPlayerIds[index], assignments[index]);
            }

            return result;
        }
    }
}
