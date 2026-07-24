using GW_Devpirot.UI;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.UI
{
    /// <summary>
    /// [기능]: LoadingPanelView 기본 설정과 Play Mode 연출 테스트를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(LoadingPanelView))]
    public sealed class LoadingPanelViewEditor : UnityEditor.Editor
    {
        /// <summary>
        /// [기능]: 기본 Inspector와 Play Mode 전용 연출 테스트 버튼을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();

            LoadingPanelView loadingView = (LoadingPanelView)target;
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("연출 테스트"))
                {
                    loadingView.PlayEntrance();
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "연출 테스트는 Play Mode에서만 사용할 수 있습니다.",
                    MessageType.Info);
            }
        }
    }
}
