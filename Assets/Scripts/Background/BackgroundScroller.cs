using UnityEngine;

#region 배경 로직
/// <summary>
/// [설명]: 배경 머티리얼의 오프셋을 조절하여 무한 스크롤 효과를 만드는 뷰 클래스입니다.
/// </summary>
public class BackgroundScroller : MonoBehaviour
{
    #region 에디터 설정
    [SerializeField, Tooltip("스크롤 속도")]
    private float m_scrollSpeed = 0.5f;
    
    [SerializeField, Tooltip("배경 렌더러")]
    private Renderer m_backgroundRenderer;
    #endregion

    #region 내부 필드
    private static readonly int MainTex = Shader.PropertyToID("_MainTex");
    private float m_offset;
    #endregion

    #region 유니티 생명주기
    private void Update()
    {
        if (m_backgroundRenderer == null) return;

        m_offset += Time.deltaTime * m_scrollSpeed;
        m_backgroundRenderer.material.SetTextureOffset(MainTex, new Vector2(0, m_offset));
    }
    #endregion

    #region 공개 메서드
    public void SetSpeed(float speed)
    {
        m_scrollSpeed = speed;
    }
    #endregion
}
#endregion
