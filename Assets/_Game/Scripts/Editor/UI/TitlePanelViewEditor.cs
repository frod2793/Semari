using GW_Devpirot.UI;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.UI
{
    /// <summary>
    /// [기능]: TitlePanelView 기본 설정과 Play Mode 진입 연출 테스트 버튼을 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(TitlePanelView))]
    public sealed class TitlePanelViewEditor : UnityEditor.Editor
    {
        /// <summary>
        /// [기능]: 기본 Inspector와 Play Mode 전용 연출 테스트 버튼을 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-24
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Play Mode와 활성 상태에서만 진입 연출 테스트 버튼을 활성화합니다.
        /// </summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("진입 연출 테스트", EditorStyles.boldLabel);

            TitlePanelView titleView = (TitlePanelView)target;
            bool canPlay = Application.isPlaying && titleView.isActiveAndEnabled;
            using (new EditorGUI.DisabledScope(!canPlay))
            {
                if (GUILayout.Button("연출 테스트"))
                {
                    titleView.PlayEntrance();
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "연출 테스트는 Play Mode에서만 사용할 수 있습니다.",
                    MessageType.Info);
            }
            else if (!titleView.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox(
                    "활성화된 TitlePanelView에서 연출을 테스트할 수 있습니다.",
                    MessageType.Warning);
            }
        }
    }
}
