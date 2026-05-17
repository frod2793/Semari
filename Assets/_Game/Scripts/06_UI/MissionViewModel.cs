using System;
using System.Collections.Generic;
using System.Text;
using GW_Devpirot.Data;
using GW_Devpirot.Player;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 미션 데이터를 UI용 텍스트로 변환하고 상태를 관리하는 뷰모델입니다.
    /// [설명]: MonoBehaviour를 상속받지 않으며, View에서 이벤트를 구독하여 화면을 갱신합니다.
    /// </summary>
    public class MissionViewModel
    {
        #region 상태 및 이벤트
        /// <summary>
        /// [설명]: 4개 슬롯의 텍스트가 갱신될 때 호출됩니다. (Place, Target, Behavior, Constraint)
        /// </summary>
        public event Action<string, string, string, string> OnMissionSlotsUpdated;

        /// <summary>
        /// [설명]: 미션 클리어 상태(모든 정보 공개)가 변경될 때 호출됩니다.
        /// </summary>
        public event Action<bool> OnMissionClearStateChanged;
        #endregion

        #region 내부 필드
        private PlayerMissionHandler m_model;
        private bool m_isCleared = false;
        #endregion

        #region 생성 및 바인딩
        public MissionViewModel(PlayerMissionHandler model)
        {
            m_model = model;
            m_model.OnConditionRevealed += _ => Refresh();
            m_model.OnAllConditionsRevealed += _ =>
            {
                m_isCleared = true;
                Refresh();
                OnMissionClearStateChanged?.Invoke(true);
            };
            m_model.OnConditionsCleared += () =>
            {
                m_isCleared = false;
                Refresh();
                OnMissionClearStateChanged?.Invoke(false);
            };

            Refresh();
        }

        public void Unbind()
        {
            if (m_model != null)
            {
                m_model.OnConditionRevealed -= _ => Refresh();
                m_model.OnAllConditionsRevealed -= _ => Refresh();
                m_model.OnConditionsCleared -= Refresh;
            }
        }
        #endregion

        #region 로직
        private void Refresh()
        {
            if (m_model == null) return;

            var conditions = m_model.RevealedConditions;

            string placeStr = "???";
            string targetStr = "???";
            string behaviorStr = "???";
            string constraintStr = "???";

            // 1. 현재 공개된 정보들을 매핑
            foreach (var cond in conditions)
            {
                if (cond.Place != EMissionPlace.None) placeStr = FormatCondition(cond);
                if (cond.Target != EMissionTarget.None) targetStr = FormatCondition(cond);
                if (cond.Behavior != EMissionBehavior.None) behaviorStr = FormatCondition(cond);
                if (cond.Constraint != EMissionConstraint.None) constraintStr = FormatCondition(cond);
            }

            // 2. 만약 제약 조건(Constraint) 자체가 생성되지 않은 미션이라면 슬롯을 숨기기 위해 빈 문자열 처리
            // (서버가 미션을 생성할 때 Constraint.None이면 DTO를 보내지 않으므로, 
            // 클리어 상태가 아닐 때만 ???가 아닌 ""로 처리하려면 추가 로직이 필요할 수 있으나 
            // 일단 기획에 따라 None인 경우 빈 문자열 반환 로직을 FormatCondition에서 처리)

            OnMissionSlotsUpdated?.Invoke(placeStr, targetStr, behaviorStr, constraintStr);
        }

        private string FormatCondition(MissionComponentDTO dto)
        {
            // 장소
            if (dto.Place != EMissionPlace.None)
            {
                return dto.Place switch
                {
                    EMissionPlace.Top => $"{dto.DetailData} 위에서",
                    EMissionPlace.From => $"{dto.DetailData} 에서",
                    EMissionPlace.Everyone => "다 같이 모여서",
                    EMissionPlace.Anywhere => "아무 장소에서",
                    _ => "???"
                };
            }

            // 대상
            if (dto.Target != EMissionTarget.None)
            {
                return dto.Target switch
                {
                    EMissionTarget.Object => $"{dto.DetailData} 을(를)",
                    EMissionTarget.Player => $"{dto.DetailData} 가",
                    EMissionTarget.Anyone => "아무나",
                    EMissionTarget.Everyone => "다 같이",
                    _ => "???"
                };
            }

            // 행동
            if (dto.Behavior != EMissionBehavior.None)
            {
                return dto.Behavior switch
                {
                    EMissionBehavior.Kick => "발차기",
                    EMissionBehavior.Jump => "점프",
                    EMissionBehavior.Put => "놓기",
                    EMissionBehavior.Gaze => "응시하기",
                    _ => "???"
                };
            }

            // 제약
            if (dto.Constraint != EMissionConstraint.None)
            {
                return dto.Constraint switch
                {
                    EMissionConstraint.Time => $"{dto.DetailData}초 후부터",
                    EMissionConstraint.Except => $"단, {dto.DetailData} 제외",
                    _ => "" // EMissionConstraint.None인 경우 빈 문자열로 슬롯 숨김 유도
                };
            }

            return "";
        }
        #endregion
    }
}
