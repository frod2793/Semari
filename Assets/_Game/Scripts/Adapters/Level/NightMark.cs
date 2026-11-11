using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 로컬 동물이 고양이이고 관찰대 위에서 12 m 이내일 때만 이 표식의 윤곽 렌더러를 켠다(사양서 v0.1 7쪽).
    ///         각 클라이언트가 자기 동물로만 판정하는 로컬 표시이며 네트워크 상태를 쓰지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class NightMark : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private NightLookout m_lookout;
        [SerializeField] private Renderer m_outline;
        #endregion

        #region 내부 필드 (Private Fields)
        private Transform m_localAnimal;
        private Animal m_animal;
        #endregion

        public bool IsConfigured => m_lookout != null && m_outline != null;

        /// <summary>[기능]: 빌더가 관찰대와 윤곽 렌더러를 지정한다. [작성자]: 윤승종</summary>
        public void Configure(NightLookout lookout, Renderer outline) { m_lookout = lookout; m_outline = outline; }

        /// <summary>[기능]: LevelNetSync가 이 클라이언트의 로컬 동물을 알려 준다. [작성자]: 윤승종</summary>
        internal void Bind(Transform localAnimal, Animal animal)
        {
            m_localAnimal = localAnimal; m_animal = animal;
            Refresh();
        }

        /// <summary>[기능]: 매 프레임 로컬 판정으로 윤곽 표시를 갱신한다. 할당 없음. [작성자]: 윤승종</summary>
        private void Update() { Refresh(); }

        /// <summary>[기능]: 판정 결과가 바뀔 때만 렌더러 enabled를 바꾼다. [작성자]: 윤승종</summary>
        private void Refresh()
        {
            if (!IsConfigured) { return; }
            bool isVisible = m_localAnimal != null &&
                NightVisionRules.CanReadMark(m_animal, m_lookout.Contains(m_localAnimal.position), Vector3.Distance(m_localAnimal.position, transform.position));
            if (m_outline.enabled != isVisible) { m_outline.enabled = isVisible; }
        }
    }
}
