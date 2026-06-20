using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

namespace GW_Devpirot.Projectiles
{
    /// <summary>
    /// [기능]: 지정된 타겟 포인트들로 이모지 카드를 자동 투척하여 코너 부착 상태를 시각적으로 테스트하는 컴포넌트입니다.
    /// </summary>
    public class DecalAutoTester : MonoBehaviour
    {
        [Header("테스트 설정")]
        [SerializeField] private EmojiProjectile m_projectilePrefab;
        [SerializeField] private float m_fireInterval = 1.5f;
        [SerializeField] private float m_throwForce = 15f;
        
        [Header("타겟 포인트 (에디터에서 배치)")]
        [SerializeField] private List<Transform> m_targetPoints = new List<Transform>();

        private NetworkRunner m_runner;
        private int m_currentIndex = 0;
        private bool m_isRunning = false;

        /// <summary>
        /// [기능]: 기동 시 초기화
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 시작 시점에 없을 수 있는 NetworkRunner에 대한 강제 경고를 지우고, 테스트 실행 단계에서 확인하도록 보정합니다.
        /// </summary>
        private void Start()
        {
            m_runner = FindFirstObjectByType<NetworkRunner>();
        }

        /// <summary>
        /// [기능]: 자동 테스트 시작
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Lazy하게 NetworkRunner를 재탐색하고 없을 시 테스트 진입 차단 로그를 출력하도록 개선
        /// </summary>
        [ContextMenu("Start Auto Test")]
        public void StartTest()
        {
            if (m_isRunning) return;
            if (m_targetPoints.Count == 0)
            {
                Debug.LogError("[DecalAutoTester] 테스트할 타겟 포인트가 없습니다.");
                return;
            }

            if (m_runner == null)
            {
                m_runner = FindFirstObjectByType<NetworkRunner>();
            }

            if (m_runner == null)
            {
                Debug.LogError("[DecalAutoTester] NetworkRunner를 찾을 수 없습니다. 자동 테스트를 시작할 수 없습니다.");
                return;
            }

            m_isRunning = true;
            m_currentIndex = 0;
            StartCoroutine(TestRoutine());
        }

        private IEnumerator TestRoutine()
        {
            Debug.Log("<color=cyan>[DecalAutoTester] 자동화 코너 테스트를 시작합니다.</color>");

            while (m_currentIndex < m_targetPoints.Count)
            {
                Transform target = m_targetPoints[m_currentIndex];
                if (target != null)
                {
                    FireAtTarget(target);
                }

                m_currentIndex++;
                yield return new WaitForSeconds(m_fireInterval);
            }

            m_isRunning = false;
            Debug.Log("<color=yellow>[DecalAutoTester] 모든 타겟에 대한 테스트가 완료되었습니다.</color>");
        }

        private void FireAtTarget(Transform target)
        {
            Vector3 direction = (target.position - transform.position).normalized;
            
            // Fusion Runner를 통한 스폰 (Authority 필요 시 LocalPlayer 권한 부여)
            m_runner.Spawn(m_projectilePrefab, transform.position, Quaternion.identity, m_runner.LocalPlayer, (runner, obj) =>
            {
                if (obj.TryGetComponent<EmojiProjectile>(out var projectile))
                {
                    // 1번(Basic Emoji) 아이템으로 가정하여 초기화
                    projectile.Initialize(1, direction, 0, m_throwForce, 1f);
                }
            });

            Debug.Log($"[DecalAutoTester] Target {m_currentIndex} 발사: {target.name}");
        }

        private void OnDrawGizmos()
        {
            if (m_targetPoints == null) return;

            Gizmos.color = Color.red;
            foreach (var target in m_targetPoints)
            {
                if (target != null)
                {
                    Gizmos.DrawWireSphere(target.position, 0.2f);
                    Gizmos.DrawLine(transform.position, target.position);
                }
            }
        }
    }
}
