using Semari.Core.Domain;
using Semari.Core.Ports;
using UnityEngine;

namespace Semari.Adapters.Platform
{
    /// <summary>[기능]: 로컬 전용 UI 설정을 저장한다. [작성자]: 윤승종</summary>
    public sealed class LocalUiStateAdapter : ILocalUiStatePort
    {
        public string Nickname
        {
            get => LobbyUiRules.TryNormalizeNickname(PlayerPrefs.GetString("Semari.UI.v1.nickname", ""), out string value) ? value : string.Empty;
            set
            {
                if (LobbyUiRules.TryNormalizeNickname(value, out string normalized))
                {
                    PlayerPrefs.SetString("Semari.UI.v1.nickname", normalized);
                }
            }
        }

        public CameraMode CameraMode { get => PlayerPrefs.GetInt("Semari.UI.v1.camera", 0) == 1 ? CameraMode.FirstPerson : CameraMode.ThirdPerson; set => PlayerPrefs.SetInt("Semari.UI.v1.camera", value == CameraMode.FirstPerson ? 1 : 0); }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool HasCleared(ushort stageId) => stageId != 0 && PlayerPrefs.GetInt("Semari.UI.v1.clear." + stageId, 0) == 1;
        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void MarkCleared(ushort stageId)
        {
            if (stageId != 0)
            {
                PlayerPrefs.SetInt("Semari.UI.v1.clear." + stageId, 1);
            }
        }
    }
}
