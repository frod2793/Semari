using System;
using System.Collections.Generic;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 스테이지 이모지 카드 수용량 검증 항목 DTO입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct EmojiStageCapacityEntry
    {
        public int ItemId { get; }
        public int StartingAmount { get; }
        public int StaticWorldAmount { get; }

        public EmojiStageCapacityEntry(int itemId, int startingAmount, int staticWorldAmount)
        {
            ItemId = itemId;
            StartingAmount = startingAmount;
            StaticWorldAmount = staticWorldAmount;
        }
    }

    /// <summary>
    /// [기능]: 스테이지 이모지 카드 수용량 검증 결과 DTO입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct StageCapacityValidationResult
    {
        public bool IsValid { get; }
        public IReadOnlyList<string> Errors { get; }

        public StageCapacityValidationResult(bool isValid, IReadOnlyList<string> errors)
        {
            IsValid = isValid;
            Errors = errors ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// [기능]: 정적 스테이지 이모지 수용량 규칙 검증 순수 C# 도메인 로직입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class EmojiStageCapacityRules
    {
        public const int MaxEmojiTypes = 6;
        public const int MaxStaticPlacementStartingType = 4;
        public const int MaxStaticPlacementNewType = 9;
        public const int RequiredStartingTypeCount = 3;
        public const int RequiredStartingAmountPerType = 5;

        /// <summary>
        /// [기능]: 수집된 이모지 수용량 엔트리 목록을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="entries">검증 대상 이모지 엔트리 목록</param>
        /// <param name="error">검증 실패 시 원인 메시지</param>
        /// <returns>검증 통과 여부</returns>
        public static bool Validate(IReadOnlyList<EmojiStageCapacityEntry> entries, out string error)
        {
            if (entries == null)
            {
                error = "엔트리 목록이 null입니다.";
                return false;
            }

            HashSet<int> seenIds = new HashSet<int>();
            int activeTypeCount = 0;
            int startingTypeCount = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                EmojiStageCapacityEntry entry = entries[i];

                if (!seenIds.Add(entry.ItemId))
                {
                    error = $"중복된 ItemId가 존재합니다: {entry.ItemId}";
                    return false;
                }

                if (entry.StartingAmount < 0 || entry.StaticWorldAmount < 0)
                {
                    error = $"음수 수량이 포함되어 있습니다: ItemId {entry.ItemId}";
                    return false;
                }

                if (entry.StartingAmount > 0 || entry.StaticWorldAmount > 0)
                {
                    activeTypeCount++;
                }

                if (entry.StartingAmount > 0)
                {
                    startingTypeCount++;
                    if (entry.StartingAmount != RequiredStartingAmountPerType)
                    {
                        error = $"시작 로드아웃 이모지 수량은 {RequiredStartingAmountPerType}개여야 합니다. (ID: {entry.ItemId}, 수량: {entry.StartingAmount})";
                        return false;
                    }
                }
            }

            if (startingTypeCount != RequiredStartingTypeCount)
            {
                error = $"시작 로드아웃 타입 수는 {RequiredStartingTypeCount}종이어야 합니다. (현재 {startingTypeCount}종)";
                return false;
            }

            if (activeTypeCount > MaxEmojiTypes)
            {
                error = $"총 이모지 종류 수({activeTypeCount}종)가 최대 허용 수량({MaxEmojiTypes}종)을 초과했습니다.";
                return false;
            }

            for (int i = 0; i < entries.Count; i++)
            {
                EmojiStageCapacityEntry entry = entries[i];
                if (entry.StartingAmount > 0)
                {
                    if (entry.StaticWorldAmount > MaxStaticPlacementStartingType)
                    {
                        error = $"시작 로드아웃 이모지 타입(ID: {entry.ItemId})의 정적 필드 배치 수량({entry.StaticWorldAmount}개)이 최대 허용치({MaxStaticPlacementStartingType}개)를 초과했습니다.";
                        return false;
                    }
                }
                else if (entry.StaticWorldAmount > 0)
                {
                    if (entry.StaticWorldAmount > MaxStaticPlacementNewType)
                    {
                        error = $"신규 이모지 타입(ID: {entry.ItemId})의 정적 필드 배치 수량({entry.StaticWorldAmount}개)이 최대 허용치({MaxStaticPlacementNewType}개)를 초과했습니다.";
                        return false;
                    }
                }
            }

            error = string.Empty;
            return true;
        }
    }
}
