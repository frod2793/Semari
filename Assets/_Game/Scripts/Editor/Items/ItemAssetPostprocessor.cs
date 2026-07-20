using System;
using System.Linq;
using UnityEditor;

namespace GW_Devpirot.Editor.Items
{
    /// <summary>
    /// [기능]: 아이템 데이터 에셋 변경 시 중앙 데이터베이스 동기화를 예약합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [InitializeOnLoad]
    public sealed class ItemAssetPostprocessor : AssetPostprocessor
    {
        private static bool m_isScheduled;
        private static bool m_isSynchronizing;

        /// <summary>
        /// [기능]: Editor 로드 직후 한 번 동기화를 예약합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 누락 아이템을 복구하는 초기 동기화를 추가했습니다.
        /// </summary>
        static ItemAssetPostprocessor()
        {
            ScheduleSynchronization();
        }

        /// <summary>
        /// [기능]: 변경 경로가 프로젝트 아이템 데이터 루트의 에셋인지 판별합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 삭제된 에셋도 감지할 수 있는 경로 기반 판별을 추가했습니다.
        /// </summary>
        public static bool IsDataPath(string path)
        {
            return !string.IsNullOrEmpty(path)
                && path.StartsWith(ItemDatabaseEditorSynchronizer.DataRoot + "/", StringComparison.Ordinal)
                && path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// [기능]: 에셋 생성, 삭제, 이동 시 필요한 아이템 DB 동기화를 예약합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 데이터 경로 변경을 단일 지연 호출로 병합합니다.
        /// </summary>
        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            if (m_isSynchronizing)
            {
                return;
            }

            if (importedAssets.Concat(deletedAssets).Concat(movedAssets).Concat(movedFromAssetPaths)
                .Any(IsDataPath))
            {
                ScheduleSynchronization();
            }
        }

        /// <summary>
        /// [기능]: 중복 예약 없이 다음 Editor 업데이트에서 아이템 DB를 동기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자동 및 수동 진입점이 공유하는 동기화 예약을 추가했습니다.
        /// </summary>
        [MenuItem("GW_Devpirot/Items/Synchronize Item Database")]
        public static void ScheduleSynchronization()
        {
            if (m_isScheduled)
            {
                return;
            }

            m_isScheduled = true;
            EditorApplication.delayCall += ExecuteSynchronization;
        }

        /// <summary>
        /// [기능]: 예약된 아이템 DB 동기화를 재진입 없이 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 동기화 중 재호출을 차단하고 상태를 항상 복구합니다.
        /// </summary>
        private static void ExecuteSynchronization()
        {
            m_isScheduled = false;
            if (m_isSynchronizing)
            {
                return;
            }

            try
            {
                m_isSynchronizing = true;
                ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase();
            }
            finally
            {
                m_isSynchronizing = false;
            }
        }
    }
}
