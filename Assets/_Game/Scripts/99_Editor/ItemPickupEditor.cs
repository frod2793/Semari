#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using Fusion;
using GW_Devpirot.Items;
using System.Collections.Generic;
using System.Linq;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: ItemPickup 컴포넌트의 설정을 돕는 커스텀 에디터 스크립트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(ItemPickup))]
    public class ItemPickupEditor : UnityEditor.Editor
    {
        private ItemPickup m_target;
        private List<ItemData> m_allItems;
        private string[] m_itemNames;
        private int m_selectedIndex = -1;

        private void OnEnable()
        {
            m_target = (ItemPickup)target;
            LoadItemData();
        }

        private void LoadItemData()
        {
            // 프로젝트 내의 모든 ItemData 에셋 로드
            string[] guids = AssetDatabase.FindAssets("t:ItemData");
            m_allItems = new List<ItemData>();
            
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ItemData data = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                if (data != null) m_allItems.Add(data);
            }

            m_itemNames = m_allItems.Select(x => $"{x.ID}: {x.ItemName}").ToArray();

            // 현재 설정된 아이템의 인덱스 확인
            SerializedProperty itemProp = serializedObject.FindProperty("m_itemData");
            ItemData currentData = itemProp.objectReferenceValue as ItemData;
            if (currentData != null)
            {
                m_selectedIndex = m_allItems.IndexOf(currentData);
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("아이템 설정 (Item Setup)", EditorStyles.boldLabel);

            // 데이터 새로고침 버튼
            if (GUILayout.Button("아이템 목록 새로고침 (Refresh List)"))
            {
                LoadItemData();
            }

            EditorGUILayout.Space();

            // 아이템 선택 드롭다운
            EditorGUI.BeginChangeCheck();
            m_selectedIndex = EditorGUILayout.Popup("아이템 선택 (Select Item)", m_selectedIndex, m_itemNames);
            if (EditorGUI.EndChangeCheck() && m_selectedIndex >= 0)
            {
                SerializedProperty itemProp = serializedObject.FindProperty("m_itemData");
                itemProp.objectReferenceValue = m_allItems[m_selectedIndex];
            }

            // 수량 설정
            SerializedProperty amountProp = serializedObject.FindProperty("m_amount");
            EditorGUILayout.PropertyField(amountProp, new GUIContent("수량 (Amount)"));

            EditorGUILayout.Space();

            // 선택된 아이템 정보 표시 (Pre-view)
            if (m_selectedIndex >= 0 && m_selectedIndex < m_allItems.Count)
            {
                var data = m_allItems[m_selectedIndex];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField($"ID: {data.ID}");
                EditorGUILayout.LabelField($"Name: {data.ItemName}");
                if (data.Icon != null)
                {
                    GUILayout.Label(data.Icon.texture, GUILayout.Width(64), GUILayout.Height(64));
                }
                EditorGUILayout.EndVertical();
            }

            serializedObject.ApplyModifiedProperties();
        }

        [MenuItem("GameObject/GW_Devpirot/Create Item Pickup", false, 10)]
        public static void CreateItemPickup(MenuCommand menuCommand)
        {
            GameObject go = new GameObject("New Item Pickup");
            GameObjectUtility.SetParentAndAlign(go, menuCommand.context as GameObject);
            
            go.AddComponent<ItemPickup>();
            // 기본 물리 및 네트워크 컴포넌트 추가
            go.AddComponent<NetworkObject>();
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.5f;

            Undo.RegisterCreatedObjectUndo(go, "Create Item Pickup");
            Selection.activeObject = go;
        }
    }
}
#endif
