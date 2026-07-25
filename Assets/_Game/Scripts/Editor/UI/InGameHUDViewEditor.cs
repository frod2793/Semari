using GW_Devpirot.UI;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.UI
{
    /// <summary>
    /// [기능]: InGameHUDView 기본 설정과 Play Mode 진입 연출 테스트를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(InGameHUDView))]
    public sealed class InGameHUDViewEditor : UnityEditor.Editor
    {
        /// <summary>
        /// [기능]: 기본 Inspector와 Play Mode 전용 연출 테스트 버튼을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("진입 연출 테스트", EditorStyles.boldLabel);

            InGameHUDView hudView = (InGameHUDView)target;
            bool canPlay = Application.isPlaying && hudView.isActiveAndEnabled;
            using (new EditorGUI.DisabledScope(!canPlay))
            {
                if (GUILayout.Button("연출 테스트"))
                {
                    hudView.PlayEntrance();
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "연출 테스트는 Play Mode에서만 사용할 수 있습니다.",
                    MessageType.Info);
            }
            else if (!hudView.isActiveAndEnabled)
            {
                EditorGUILayout.HelpBox(
                    "활성화된 InGameHUDView에서 연출을 테스트할 수 있습니다.",
                    MessageType.Warning);
            }
        }
    }
}
