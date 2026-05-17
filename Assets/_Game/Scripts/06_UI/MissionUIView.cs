using System.Collections.Generic;
using UnityEngine;
using TMPro; // 추가됨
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
        [Header("UI 연결")]
        [SerializeField] private TextMeshProUGUI m_titleText;
        [SerializeField] private TextMeshProUGUI m_placeText;
        [SerializeField] private TextMeshProUGUI m_targetText;
        [SerializeField] private TextMeshProUGUI m_behaviorText;
        [SerializeField] private TextMeshProUGUI m_constraintText;
        
        [Header("연출 설정")]
        [SerializeField] private UnityEngine.UI.Image m_backgroundImage;
        [SerializeField] private Color m_normalColor = Color.gray;
        [SerializeField] private Color m_clearColor = Color.green;

        private MissionViewModel m_viewModel;

        /// <summary>
        /// [설명]: 로컬 플레이어의 핸들러를 기반으로 뷰모델을 생성하고 바인딩합니다.
        /// </summary>
        public void BindPlayerHandler(PlayerMissionHandler handler)
        {
            if (m_viewModel != null)
            {
                m_viewModel.Unbind();
            }

            m_viewModel = new MissionViewModel(handler);
            m_viewModel.OnMissionSlotsUpdated += OnMissionSlotsUpdated;
            m_viewModel.OnMissionClearStateChanged += OnMissionClearStateChanged;
        }

        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.Unbind();
                m_viewModel.OnMissionSlotsUpdated -= OnMissionSlotsUpdated;
                m_viewModel.OnMissionClearStateChanged -= OnMissionClearStateChanged;
            }
        }

        #region 뷰모델 콜백
        private void OnMissionSlotsUpdated(string place, string target, string behavior, string constraint)
        {
            UpdateSlot(m_placeText, place);
            UpdateSlot(m_targetText, target);
            UpdateSlot(m_behaviorText, behavior);
            UpdateSlot(m_constraintText, constraint);
        }

        private void UpdateSlot(TextMeshProUGUI textComp, string value)
        {
            if (textComp == null) return;

            if (string.IsNullOrEmpty(value))
            {
                textComp.transform.parent.gameObject.SetActive(false);
            }
            else
            {
                textComp.transform.parent.gameObject.SetActive(true);
                textComp.text = value;
            }
        }

        private void OnMissionClearStateChanged(bool isCleared)
        {
            if (m_titleText != null)
            {
                m_titleText.text = isCleared ? "Mission Clear!" : "Mission";
            }

            if (m_backgroundImage != null)
            {
                m_backgroundImage.color = isCleared ? m_clearColor : m_normalColor;
            }

            Debug.Log(isCleared ? "[UI] 미션 클리어 연출 활성화" : "[UI] 미션 진행 중 상태로 초기화");
        }
        #endregion
    }
}
