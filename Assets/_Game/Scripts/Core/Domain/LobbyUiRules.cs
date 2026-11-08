using System.Globalization;
using System.Text;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: UI 로비 상태와 관련된 동작을 제공한다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class LobbyUiRules
    {
        /// <summary>
        /// [기능]: 닉네임을 정규화하고 유효성을 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryNormalizeNickname(string value, out string normalized)
        {
            normalized = string.Empty;
            if (value == null)
            {
                return false;
            }
            try
            {
                value = value.Trim().Normalize(NormalizationForm.FormC);
            }
            catch (System.ArgumentException)
            {
                return false;
            }
            int length = new StringInfo(value).LengthInTextElements;
            if (length < 1 || length > 16 || Encoding.UTF8.GetByteCount(value) > 64)
            {
                return false;
            }
            foreach (char c in value)
            {
                if (char.IsControl(c) || c == '<' || c == '>')
                {
                    return false;
                }
            }
            normalized = value;
            return true;
        }
        /// <summary>
        /// [기능]: 스테이지 선택 전환 조건을 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanEnterStageSelection(in LobbySnapshot snapshot) =>
            snapshot.Stage == LobbyStage.Lobby && snapshot.PendingSwap.Id == 0 && LobbyRules.HasReadyPlayers(snapshot);
        /// <summary>
        /// [기능]: 전원 합의와 스테이지 실행 가능 여부를 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanBeginSelectedStage(in LobbySnapshot snapshot, StageCatalog catalog)
        {
            ushort id = snapshot.Slot0.SelectedStageId;
            return snapshot.Stage == LobbyStage.StageSelection && snapshot.Slot0.IsOccupied && snapshot.Slot1.IsOccupied && snapshot.Slot2.IsOccupied && id != 0 && snapshot.Slot1.SelectedStageId == id && snapshot.Slot2.SelectedStageId == id && catalog.TryGet(id, out var stage) && stage.IsPlayable;
        }
    }
}
