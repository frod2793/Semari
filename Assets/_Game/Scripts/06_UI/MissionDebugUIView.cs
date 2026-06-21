using UnityEngine;
using UnityEngine.UI;
using GW_Devpirot.Systems;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임에서 호스트가 강제로 미션을 생성하도록 하는 테스트용 UI 스크립트입니다.
    /// </summary>
    public class MissionDebugUIView : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private Button m_generateButton;
        [SerializeField] private MissionManager m_missionManager;

        private void Start()
        {
            if (m_generateButton != null)
            {
                m_generateButton.onClick.AddListener(func_OnGenerateButtonClicked);
            }
        }

        /// <summary>
        /// [기능]: 버튼 클릭 시 서버 권한이 있는지 확인하고 미션을 생성합니다.
        /// </summary>
        public void func_OnGenerateButtonClicked()
        {
            if (m_missionManager == null)
            {
                // 씬에서 자동으로 찾아보기
                m_missionManager = FindFirstObjectByType<MissionManager>();
            }

            if (m_missionManager != null)
            {
                // [중요]: MissionManager의 StateAuthority(서버/호스트)일 때만 생성 로직이 실행됩니다.
                if (m_missionManager.Object != null && m_missionManager.Object.HasStateAuthority)
                {
                    Debug.Log("[디버그] 방장 권한으로 미션 생성 버튼 클릭됨.");
                    m_missionManager.func_GenerateAndDistributeMissions();
                }
                else
                {
                    Debug.LogWarning("[디버그] 방장(Host) 권한이 없으므로 미션을 생성할 수 없습니다.");
                }
            }
            else
            {
                Debug.LogError("[디버그] 씬에 MissionManager가 존재하지 않습니다.");
            }
        }
    }
}
