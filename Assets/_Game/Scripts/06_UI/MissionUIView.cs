using System.Collections.Generic;
using UnityEngine;
using GW_Devpirot.Data;
using GW_Devpirot.Player;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 플레이어가 배정받은 미션 파편 및 게이트 개방 시 전체 공개된 정보를 화면에 표시하는 UI입니다.
    /// [설명]: 임시로 콘솔 로그나 텍스트 갱신을 수행하며, 향후 아이콘/슬롯 시스템으로 확장됩니다.
    /// </summary>
    public class MissionUIView : MonoBehaviour
    {
        private PlayerMissionHandler m_localPlayerHandler;

        /// <summary>
        /// [설명]: 로컬 플레이어의 미션 핸들러를 연결하여 이벤트를 구독합니다.
        /// </summary>
        public void BindPlayerHandler(PlayerMissionHandler handler)
        {
            if (m_localPlayerHandler != null)
            {
                Unbind();
            }

            m_localPlayerHandler = handler;
            m_localPlayerHandler.OnConditionRevealed += OnConditionRevealed;
            m_localPlayerHandler.OnAllConditionsRevealed += OnAllConditionsRevealed;
            m_localPlayerHandler.OnConditionsCleared += OnConditionsCleared;
            
            UpdateUI();
        }

        private void Unbind()
        {
            if (m_localPlayerHandler != null)
            {
                m_localPlayerHandler.OnConditionRevealed -= OnConditionRevealed;
                m_localPlayerHandler.OnAllConditionsRevealed -= OnAllConditionsRevealed;
                m_localPlayerHandler.OnConditionsCleared -= OnConditionsCleared;
            }
        }

        private void OnDestroy()
        {
            Unbind();
        }

        #region 이벤트 콜백
        private void OnConditionRevealed(MissionConditionType condition)
        {
            UpdateUI();
        }

        private void OnAllConditionsRevealed(MissionConditionType[] allConditions)
        {
            Debug.Log("[UI] 전체 미션 정보 공개 연출 재생!");
            UpdateUI();
        }

        private void OnConditionsCleared()
        {
            Debug.Log("[UI] 미션 정보 슬롯 초기화");
            UpdateUI();
        }
        #endregion

        private void UpdateUI()
        {
            if (m_localPlayerHandler == null) return;

            var conditions = m_localPlayerHandler.RevealedConditions;
            string displayText = "현재 내게 공개된 미션 정보:\n";

            if (conditions.Count == 0)
            {
                displayText += "- 정보 없음";
            }
            else
            {
                foreach (var cond in conditions)
                {
                    displayText += $"- {cond}\n";
                }
            }
            
            Debug.Log($"[UI 갱신] {displayText}");
        }
    }
}
