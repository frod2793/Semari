using UnityEngine;

namespace GW_Devpirot.Data
{
    /// <summary>
    /// [기능]: 베이크된 미니맵 이미지와 대응하는 월드 평면 범위를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "MinimapMapDefinition", menuName = "GW Devpirot/Minimap/Map Definition")]
    public sealed class MinimapMapDefinition : ScriptableObject
    {
        [SerializeField] private Sprite m_mapSprite;
        [SerializeField] private Vector2 m_worldCenter;
        [SerializeField] private Vector2 m_worldSize = Vector2.one;
        [SerializeField] private float m_northRotation;
        [SerializeField, Min(0.1f)] private float m_defaultZoom = 1.0f;

        /// <summary>베이크된 미니맵 이미지를 가져옵니다.</summary>
        public Sprite MapSprite => m_mapSprite;

        /// <summary>미니맵 이미지 중심에 대응하는 월드 X/Z 좌표를 가져옵니다.</summary>
        public Vector2 WorldCenter => m_worldCenter;

        /// <summary>미니맵 이미지 전체에 대응하는 월드 X/Z 크기를 가져옵니다.</summary>
        public Vector2 WorldSize => m_worldSize;

        /// <summary>이미지의 위쪽을 월드 북쪽에 맞추기 위한 회전 각도를 가져옵니다.</summary>
        public float NorthRotation => m_northRotation;

        /// <summary>미니맵 기본 확대 배율을 가져옵니다.</summary>
        public float DefaultZoom => m_defaultZoom;

        /// <summary>이미지, 월드 크기와 확대 배율이 투영에 사용 가능한지 여부를 가져옵니다.</summary>
        public bool IsValid => m_mapSprite != null
            && m_worldSize.x > 0.0f
            && m_worldSize.y > 0.0f
            && m_defaultZoom > 0.0f;
    }
}
