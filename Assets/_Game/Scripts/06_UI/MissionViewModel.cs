/// <summary>
/// [기능]: 미션 데이터를 UI용 텍스트로 변환하고 상태를 관리하는 뷰모델입니다.
/// [작성자]: 윤승종
/// </summary>
using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Player;
using GW_Devpirot.Network;
using UnityEngine;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 미션 데이터를 UI용 텍스트로 변환하고 상태를 관리하는 뷰모델입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MissionViewModel : IDisposable
    {
        #region 상태 및 이벤트
        public event Action<string, string, string, string> OnMissionSlotsUpdated;
        public event Action<bool> OnMissionClearStateChanged;
        #endregion

        #region 내부 필드
        private readonly NetworkManager m_networkManager;
        private PlayerMissionHandler m_model;
        private bool m_isCleared = false;
        private bool m_isInitialized = false;
        private string m_currentClueText = "단서를 수집하세요";
        private int m_timeConstraintSeconds = -1;
        #endregion

        #region 프로퍼티
        public bool IsInitialized => m_isInitialized;
        public bool IsCleared => m_isCleared; // [New]: 미션 클리어 상태 반환용 프로퍼티
        public string CurrentClueText => m_currentClueText;
        public int TimeConstraintSeconds => m_timeConstraintSeconds;
        #endregion

        #region 생성 및 초기화
        /// <summary>
        /// [기능]: NetworkManager 의존성을 주입받아 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public MissionViewModel(NetworkManager networkManager)
        {
            m_networkManager = networkManager;
            
            if (m_networkManager == null)
            {
                Debug.LogError("[MissionViewModel] NetworkManager 주입에 실패하였습니다.");
            }
        }

        /// <summary>
        /// [기능]: 로컬 플레이어의 미션 핸들러 모델을 비동기적으로 탐색 및 바인딩합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비동기 플레이어 검색 및 이벤트 수동 결합 처리
        /// </summary>
        public async UniTask InitializeAsync(CancellationToken token)
        {
            if (m_isInitialized)
            {
                return;
            }

            try
            {
                // 1. 러너 구동 대기
                await UniTask.WaitUntil(() => m_networkManager.Runner != null && m_networkManager.Runner.IsRunning, cancellationToken: token);

                // 2. 로컬 플레이어 오브젝트가 탐색될 때까지 루프 대기
                NetworkObject localPlayerNO = null;
                while (localPlayerNO == null && !token.IsCancellationRequested)
                {
                    localPlayerNO = m_networkManager.Runner.GetPlayerObject(m_networkManager.Runner.LocalPlayer);
                    if (localPlayerNO == null)
                    {
                        foreach (var playerRef in m_networkManager.Runner.ActivePlayers)
                        {
                            var obj = m_networkManager.Runner.GetPlayerObject(playerRef);
                            if (obj != null && obj.InputAuthority == m_networkManager.Runner.LocalPlayer)
                            {
                                localPlayerNO = obj;
                                break;
                            }
                        }
                    }

                    if (localPlayerNO == null)
                    {
                        await UniTask.Delay(100, cancellationToken: token);
                    }
                }

                if (localPlayerNO == null)
                {
                    return;
                }

                // 3. 미션 핸들러 획득 후 이벤트 구독 시작
                m_model = localPlayerNO.GetComponentInChildren<PlayerMissionHandler>();
                if (m_model != null)
                {
                    m_model.OnConditionRevealed += HandleConditionRevealed;
                    m_model.OnAllConditionsRevealed += HandleAllConditionsRevealed;
                    m_model.OnConditionsCleared += HandleConditionsCleared;
                    m_isInitialized = true;

                    Debug.Log($"[MissionViewModel] 로컬 플레이어 미션 바인딩 완료: Player={localPlayerNO.name}");
                    Refresh();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Debug.LogError($"[MissionViewModel] 초기화 예외 발생: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (m_model != null)
            {
                m_model.OnConditionRevealed -= HandleConditionRevealed;
                m_model.OnAllConditionsRevealed -= HandleAllConditionsRevealed;
                m_model.OnConditionsCleared -= HandleConditionsCleared;
            }
        }
        #endregion

        #region 이벤트 핸들러
        private void HandleConditionRevealed(MissionComponentDTO condition)
        {
            Refresh();
        }

        private void HandleAllConditionsRevealed(MissionComponentDTO[] allConditions)
        {
            m_isCleared = true;
            Refresh();
            OnMissionClearStateChanged?.Invoke(true);
        }

        private void HandleConditionsCleared()
        {
            m_isCleared = false;
            Refresh();
            OnMissionClearStateChanged?.Invoke(false);
        }
        #endregion

        #region 내부 연산 로직
        private void Refresh()
        {
            if (m_model == null)
            {
                return;
            }

            var conditions = m_model.RevealedConditions;

            string placeStr = string.Empty;
            string targetStr = string.Empty;
            string behaviorStr = string.Empty;
            string constraintStr = string.Empty;
            m_timeConstraintSeconds = -1;

            // 빈번하게 호출되는 로직은 for 루프 최적화 준수
            for (int i = 0; i < conditions.Count; i++)
            {
                var cond = conditions[i];
                if (cond.Place != EMissionPlace.None)
                {
                    placeStr = FormatCondition(cond);
                }
                if (cond.Target != EMissionTarget.None)
                {
                    targetStr = FormatCondition(cond);
                }
                if (cond.Behavior != EMissionBehavior.None)
                {
                    behaviorStr = FormatCondition(cond);
                }
                if (cond.Constraint != EMissionConstraint.None)
                {
                    constraintStr = FormatCondition(cond);
                    if (cond.Constraint == EMissionConstraint.Time)
                    {
                        int.TryParse(cond.DetailData.ToString(), out m_timeConstraintSeconds);
                    }
                }
            }

            m_currentClueText = $"{placeStr} {targetStr} {behaviorStr} {constraintStr}".Trim();
            if (string.IsNullOrEmpty(m_currentClueText))
            {
                m_currentClueText = "단서를 수집하세요";
            }
            OnMissionSlotsUpdated?.Invoke(placeStr, targetStr, behaviorStr, constraintStr);
        }

        private string FormatCondition(MissionComponentDTO dto)
        {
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

            if (dto.Constraint != EMissionConstraint.None)
            {
                return dto.Constraint switch
                {
                    EMissionConstraint.Time => $"{dto.DetailData}초 후부터",
                    EMissionConstraint.Except => $"단, {dto.DetailData} 제외",
                    _ => ""
                };
            }

            return "";
        }
        #endregion
    }
}
