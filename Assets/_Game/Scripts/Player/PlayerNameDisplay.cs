using UnityEngine;
using UnityEngine.Serialization;
using TMPro;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 닉네임을 카메라 방향으로 표시하고(Billboard), 거리에 따라 크기를 자동 조절(Auto Scale)하는 컴포넌트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerNameDisplay : MonoBehaviour
{
    [Header("UI 참조 (UI References)")]
    [FormerlySerializedAs("_nameText")]
    [SerializeField] private TMP_Text m_nameText;     // 닉네임 표시용 TMP

    [FormerlySerializedAs("_offset")]
    [SerializeField] private Vector3 m_offset = new Vector3(0, 2.5f, 0); // 머리 위 오프셋

    [Header("빌보드 설정 (Billboard Settings)")]
    [FormerlySerializedAs("_useBillboard")]
    [SerializeField] private bool m_useBillboard = true;

    [Header("자동 크기 조절 설정 (Auto Scale Settings)")]
    [FormerlySerializedAs("_useAutoScale")]
    [SerializeField] private bool m_useAutoScale = true;

    [FormerlySerializedAs("_baseScale")]
    [SerializeField] private float m_baseScale = 0.005f;      // 기본 스케일

    [FormerlySerializedAs("_minScale")]
    [SerializeField] private float m_minScale = 0.002f;       // 최소 스케일

    [FormerlySerializedAs("_maxScale")]
    [SerializeField] private float m_maxScale = 0.015f;       // 최대 스케일

    [FormerlySerializedAs("_scaleFactor")]
    [SerializeField] private float m_scaleFactor = 0.1f;      // 거리 대비 스케일 비율

    private Camera m_mainCamera;
    private Transform m_transform;

    #region 유니티 생명주기 (Unity Lifecycle)
    private void Awake()
    {
        m_transform = transform;
        // 컴포넌트가 없으면 자식에서 찾아보기
        if (m_nameText == null) m_nameText = GetComponentInChildren<TMP_Text>();
    }

    private void Start()
    {
        m_mainCamera = Camera.main;
    }
    #endregion

    /// <summary>
    /// [기능]: 매 프레임 빌보드 회전과 스케일을 업데이트합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-19
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: Camera.main 반복 호출 제거 (성능 최적화)
    /// </summary>
    private void LateUpdate()
    {
        if (m_mainCamera == null) return;

        UpdateBillboard();
        UpdateScale();
    }

    /// <summary>
    /// 외부에서 닉네임 설정 시 호출
    /// </summary>
    public void SetPlayerName(string nickName)
    {
        if (m_nameText != null)
        {
            m_nameText.text = nickName;
        }
    }

    private void UpdateBillboard()
    {
        if (!m_useBillboard) return;

        // 카메라 방향을 바라보게 회전 (반전시켜서 정면을 보게 함)
        m_transform.rotation = Quaternion.LookRotation(m_transform.position - m_mainCamera.transform.position);
    }

    private void UpdateScale()
    {
        if (!m_useAutoScale) return;

        float distance = Vector3.Distance(m_transform.position, m_mainCamera.transform.position);
        
        // 거리에 따라 스케일 조정 (거리가 멀수록 커지거나 유지되도록)
        // 화면상 크기를 일정하게 유지하려면: scale = distance * factor
        float targetScale = distance * m_scaleFactor * m_baseScale;
        
        // 최소/최대 제한
        targetScale = Mathf.Clamp(targetScale, m_minScale, m_maxScale);

        m_transform.localScale = new Vector3(targetScale, targetScale, targetScale);
    }
}
}
