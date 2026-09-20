using System;
using UnityEngine;

namespace GW_Devpirot.Network
{
    public class StartSpawnPointSet : MonoBehaviour
    {
        [SerializeField] private Transform[] m_points;
        [SerializeField] private Transform m_exitAnchor;
        [SerializeField, Min(1f)] private float m_maxExitDistance = 25f;
        [SerializeField, Min(0.5f)] private float m_minPointSpacing = 1.5f;

        public Transform[] Points => m_points;
        public int PointCount => m_points != null ? m_points.Length : 0;
        public Transform ExitAnchor => m_exitAnchor;
        public float MaxExitDistance => m_maxExitDistance;
        public float MinPointSpacing => m_minPointSpacing;

        public bool TryResolve(int playerIndex, Bounds fallbackBounds, out Pose pose)
        {
            pose = Pose.identity;
            int idx = StartSpawnPointRules.ResolveIndex(playerIndex, PointCount);
            if (idx >= 0 && m_points != null && m_points[idx] != null)
            {
                pose = new Pose(m_points[idx].position, m_points[idx].rotation);
                return true;
            }

            Vector3 fallbackPos = fallbackBounds.center;
            pose = new Pose(fallbackPos, Quaternion.identity);
            return false;
        }
    }
}
