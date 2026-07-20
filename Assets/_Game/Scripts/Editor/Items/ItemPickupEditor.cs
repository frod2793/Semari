using System.Collections.Generic;
using System.Linq;
using Fusion;
using GW_Devpirot.Editor.Items;
using GW_Devpirot.Items;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: ItemPickup 컴포넌트의 설정과 데이터 계약 진단을 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CustomEditor(typeof(ItemPickup))]
    public sealed class ItemPickupEditor : UnityEditor.Editor
    {
        private ItemPickup m_target;
        private List<ItemData> m_allItems;
        private string[] m_itemNames;
        private int m_selectedIndex = -1;

        /// <summary>
        /// [기능]: Inspector 대상과 아이템 선택 목록을 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중앙 데이터 루트 기반 목록 초기화를 적용했습니다.
        /// </summary>
        private void OnEnable()
        {
            m_target = (ItemPickup)target;
            LoadItemData();
        }

        /// <summary>
        /// [기능]: ItemPickup Inspector에 선택, 수량, 아이콘 및 DB 진단 UI를 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 에셋 경로, DB 상태, 복구 버튼을 추가했습니다.
        /// </summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("아이템 설정 (Item Setup)", EditorStyles.boldLabel);
            if (GUILayout.Button("아이템 목록 새로고침 (Refresh List)"))
            {
                LoadItemData();
            }

            EditorGUILayout.Space();
            if (m_allItems.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    $"{ItemDatabaseEditorSynchronizer.DataRoot}에 ItemData가 없습니다.",
                    MessageType.Error);
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                m_selectedIndex = EditorGUILayout.Popup(
                    "아이템 선택 (Select Item)",
                    m_selectedIndex,
                    m_itemNames);
                if (EditorGUI.EndChangeCheck() && m_selectedIndex >= 0)
                {
                    serializedObject.FindProperty("m_itemData").objectReferenceValue =
                        m_allItems[m_selectedIndex];
                }
            }

            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_amount"), new GUIContent("수량 (Amount)"));

            ItemData selectedData = serializedObject.FindProperty("m_itemData").objectReferenceValue as ItemData;
            DrawSelectedItem(selectedData);
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>
        /// [기능]: 데이터 루트의 ItemData를 ID와 경로 순으로 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Inspector와 테스트가 공유하는 결정적 목록 생성을 추가했습니다.
        /// </summary>
        public static IReadOnlyList<ItemData> LoadSelectableItems()
        {
            return AssetDatabase.FindAssets(
                    "t:ItemData",
                    new[] { ItemDatabaseEditorSynchronizer.DataRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ItemData>)
                .Where(item => item != null)
                .OrderBy(item => item.ID)
                .ThenBy(AssetDatabase.GetAssetPath, System.StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>
        /// [기능]: 새 ItemPickup 오브젝트와 필수 물리 및 네트워크 컴포넌트를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 생성 메뉴 동작을 Editor 어셈블리 이동 후 유지합니다.
        /// </summary>
        [MenuItem("GameObject/GW_Devpirot/Create Item Pickup", false, 10)]
        public static void CreateItemPickup(MenuCommand menuCommand)
        {
            GameObject gameObject = new GameObject("New Item Pickup");
            GameObjectUtility.SetParentAndAlign(gameObject, menuCommand.context as GameObject);
            gameObject.AddComponent<ItemPickup>();
            gameObject.AddComponent<NetworkObject>();
            SphereCollider collider = gameObject.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 0.5f;

            Undo.RegisterCreatedObjectUndo(gameObject, "Create Item Pickup");
            Selection.activeObject = gameObject;
        }

        /// <summary>
        /// [기능]: 현재 ItemData 선택 상태를 Inspector 캐시에 반영합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빈 목록과 외부 데이터 참조를 안전하게 처리합니다.
        /// </summary>
        private void LoadItemData()
        {
            m_allItems = LoadSelectableItems().ToList();
            m_itemNames = m_allItems.Select(item => $"{item.ID}: {item.ItemName}").ToArray();
            ItemData currentData = serializedObject.FindProperty("m_itemData").objectReferenceValue as ItemData;
            m_selectedIndex = currentData != null ? m_allItems.IndexOf(currentData) : -1;
        }

        /// <summary>
        /// [기능]: 선택된 ItemData의 아이콘, 경로, DB 등록 상태와 복구 버튼을 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 저장 검증과 동일한 오류 결과를 Inspector에 표시합니다.
        /// </summary>
        private void DrawSelectedItem(ItemData selectedData)
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                ItemDatabaseEditorSynchronizer.DatabasePath);
            IReadOnlyList<ItemData> databaseItems =
                ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database);
            ItemPickupValidationResult validation =
                SceneItemPickupValidator.ValidatePickup(m_target, databaseItems);
            if (!validation.IsValid)
            {
                EditorGUILayout.HelpBox(
                    SceneItemPickupValidator.GetValidationMessage(validation.Error),
                    MessageType.Error);
            }

            if (selectedData == null)
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"ID: {selectedData.ID}");
            EditorGUILayout.LabelField($"Name: {selectedData.ItemName}");
            if (selectedData.Icon != null)
            {
                GUILayout.Label(selectedData.Icon.texture, GUILayout.Width(64), GUILayout.Height(64));
            }

            EditorGUILayout.ObjectField("아이템 에셋", selectedData, typeof(ItemData), false);
            EditorGUILayout.LabelField("에셋 경로", AssetDatabase.GetAssetPath(selectedData));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("ItemData 선택"))
                {
                    Selection.activeObject = selectedData;
                    EditorGUIUtility.PingObject(selectedData);
                }

                if (GUILayout.Button("DB 즉시 동기화"))
                {
                    ItemAssetPostprocessor.ScheduleSynchronization();
                }
            }

            EditorGUILayout.EndVertical();
        }
    }
}
