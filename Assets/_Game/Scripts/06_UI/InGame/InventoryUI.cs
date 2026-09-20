using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Player;
using GW_Devpirot.Items;
using VContainer;
using GW_Devpirot.Network;
using Cysharp.Threading.Tasks;
using System.Threading;
using System;
using VContainer.Unity;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [설명]: 플레이어 로컬 인벤토리 데이터를 UI로 시각화합니다. (인게임 서브 뷰)
    /// [작성자]: 윤승종
    /// </summary>
    [ExecuteAlways]
    public class InventoryUI : InGameSubViewBase<InventoryViewModel>
    {
        #region 에디터 설정
        [SerializeField] private GameObject m_slotPrefab;
        [SerializeField] private Transform m_slotParent;
        [SerializeField] private GameObject m_mainPanel;
        #endregion

        #region 내부 변수
        /// <summary>
        /// [설명]: 생성된 슬롯 UI 리스트입니다.
        /// </summary>
        private List<InventorySlotUI> m_slots = new List<InventorySlotUI>();

        /// <summary>
        /// [설명]: 비동기 초기화를 위한 취소 토큰입니다.
        /// </summary>
        private CancellationTokenSource m_cts;

        /// <summary>
        /// [설명]: HUD에 표시할 최대 슬롯 개수입니다.
        /// </summary>
        private const int k_MaxHudSlots = 6;

#if UNITY_EDITOR
        private const string k_EditorPreviewSuffix = " (Preview)";
        private static bool s_editorCallbacksRegistered;
        private static bool s_allEditorPreviewRefreshScheduled;
        private bool m_editorPreviewRefreshScheduled;
        [NonSerialized] private Transform m_editorPreviewParent;
#endif
        #endregion

#if UNITY_EDITOR
        static InventoryUI()
        {
            RegisterEditorCallbacks();
            ScheduleAllEditorPreviewRefresh();
        }

        private static void RegisterEditorCallbacks()
        {
            if (s_editorCallbacksRegistered)
            {
                return;
            }

            UnityEditor.EditorApplication.playModeStateChanged -= OnEditorPlayModeStateChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnEditorPlayModeStateChanged;
            UnityEditor.EditorApplication.hierarchyChanged -= OnEditorHierarchyChanged;
            UnityEditor.EditorApplication.hierarchyChanged += OnEditorHierarchyChanged;
            s_editorCallbacksRegistered = true;
        }

        private static void OnEditorHierarchyChanged()
        {
            ScheduleAllEditorPreviewRefresh();
        }

        private static void ScheduleAllEditorPreviewRefresh()
        {
            if (s_allEditorPreviewRefreshScheduled)
            {
                return;
            }

            s_allEditorPreviewRefreshScheduled = true;
            UnityEditor.EditorApplication.delayCall += RunScheduledAllEditorPreviewRefresh;
        }

        private static void RunScheduledAllEditorPreviewRefresh()
        {
            UnityEditor.EditorApplication.delayCall -= RunScheduledAllEditorPreviewRefresh;
            if (!s_allEditorPreviewRefreshScheduled)
            {
                return;
            }

            s_allEditorPreviewRefreshScheduled = false;
            RefreshAllEditorPreviews();
        }

        private static void OnEditorPlayModeStateChanged(UnityEditor.PlayModeStateChange state)
        {
            InventoryUI[] inventoryUIs = Resources.FindObjectsOfTypeAll<InventoryUI>();
            foreach (InventoryUI inventoryUI in inventoryUIs)
            {
                if (inventoryUI != null && inventoryUI.gameObject.scene.IsValid())
                {
                    inventoryUI.HandleEditorPlayModeStateChange(state);
                }
            }
        }

        private void HandleEditorPlayModeStateChange(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingEditMode)
            {
                ClearEditorPreview();
            }
            else if (state == UnityEditor.PlayModeStateChange.EnteredEditMode && isActiveAndEnabled)
            {
                RefreshEditorPreview();
            }
        }

        [UnityEditor.Callbacks.DidReloadScripts]
        private static void ScheduleAllEditorPreviewsAfterScriptReload()
        {
            ScheduleAllEditorPreviewRefresh();
        }

        private static void RefreshAllEditorPreviews()
        {
            if (Application.isPlaying || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            InventoryUI[] inventoryUIs = Resources.FindObjectsOfTypeAll<InventoryUI>();
            foreach (InventoryUI inventoryUI in inventoryUIs)
            {
                if (inventoryUI != null && inventoryUI.gameObject.scene.IsValid() && inventoryUI.isActiveAndEnabled)
                {
                    inventoryUI.RefreshEditorPreview();
                }
            }
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                ScheduleEditorPreviewRefresh();
            }
        }

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                ScheduleEditorPreviewRefresh();
            }
        }

        private void OnDisable()
        {
            UnityEditor.EditorApplication.delayCall -= RunScheduledEditorPreviewRefresh;
            m_editorPreviewRefreshScheduled = false;
        }

        protected override void OnDestroy()
        {
            if (!Application.isPlaying)
            {
                ClearEditorPreview();
            }

            base.OnDestroy();
        }

        private void ScheduleEditorPreviewRefresh()
        {
            if (m_editorPreviewRefreshScheduled)
            {
                return;
            }

            m_editorPreviewRefreshScheduled = true;
            UnityEditor.EditorApplication.delayCall += RunScheduledEditorPreviewRefresh;
        }

        private void RunScheduledEditorPreviewRefresh()
        {
            UnityEditor.EditorApplication.delayCall -= RunScheduledEditorPreviewRefresh;
            m_editorPreviewRefreshScheduled = false;

            if (this != null && isActiveAndEnabled && !Application.isPlaying)
            {
                RefreshEditorPreview();
            }
        }

        /// <summary>
        /// [설명]: 씬을 변경하지 않고 Edit Mode에서만 최종 핫바 외형을 미리 보여줍니다.
        /// </summary>
        protected virtual void RefreshEditorPreview()
        {
            if (Application.isPlaying)
            {
                return;
            }

            if (m_editorPreviewParent != null && m_editorPreviewParent != m_slotParent)
            {
                ClearEditorPreview(m_editorPreviewParent);
            }

            m_editorPreviewParent = m_slotParent;
            if (m_slotPrefab == null || m_slotParent == null)
            {
                ClearEditorPreview(m_slotParent);
                return;
            }

            if (TryUpdateExistingEditorPreview())
            {
                return;
            }

            ClearEditorPreview();

            for (int i = 0; i < k_MaxHudSlots; i++)
            {
                GameObject slotObject = Instantiate(m_slotPrefab);
                SetEditorPreviewHideFlags(slotObject);
                slotObject.name = $"Hotbar Slot {i + 1}{k_EditorPreviewSuffix}";

                InventorySlotUI slot = slotObject.GetComponent<InventorySlotUI>();
                if (slot == null)
                {
                    DestroyImmediate(slotObject);
                    continue;
                }

                ConfigureEditorPreviewSlot(slot, i);
                SetEditorPreviewHideFlags(slotObject);
                slotObject.transform.SetParent(m_slotParent, false);
            }
        }

        private bool TryUpdateExistingEditorPreview()
        {
            int previewIndex = 0;
            for (int i = 0; i < m_slotParent.childCount; i++)
            {
                Transform child = m_slotParent.GetChild(i);
                if (!child.name.EndsWith(k_EditorPreviewSuffix, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!IsOwnedEditorPreview(child))
                {
                    continue;
                }

                if (previewIndex >= k_MaxHudSlots || child.name != $"Hotbar Slot {previewIndex + 1}{k_EditorPreviewSuffix}")
                {
                    return false;
                }

                InventorySlotUI slot = child.GetComponent<InventorySlotUI>();
                if (slot == null)
                {
                    return false;
                }

                SetEditorPreviewHideFlags(child.gameObject);
                ConfigureEditorPreviewSlot(slot, previewIndex);
                SetEditorPreviewHideFlags(child.gameObject);
                previewIndex++;
            }

            return previewIndex == k_MaxHudSlots;
        }

        private void ConfigureEditorPreviewSlot(InventorySlotUI slot, int index)
        {
            slot.Initialize(index, this);
            slot.ClearSlot();
            slot.SetSelected(index == 0);
        }

        /// <summary>
        /// [설명]: 편집기 미리보기와 그 런타임 생성 하위 오브젝트를 씬 직렬화에서 제외합니다.
        /// </summary>
        private static void SetEditorPreviewHideFlags(GameObject previewObject)
        {
            HideFlags previewFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            Transform[] previewTransforms = previewObject.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < previewTransforms.Length; i++)
            {
                previewTransforms[i].gameObject.hideFlags = previewFlags;
            }
        }

        private void ClearEditorPreview()
        {
            ClearEditorPreview(m_slotParent);
        }

        private static void ClearEditorPreview(Transform parent)
        {
            if (parent == null)
            {
                return;
            }

            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (IsOwnedEditorPreview(child))
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }

        private static bool IsOwnedEditorPreview(Transform child)
        {
            HideFlags requiredFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            return child != null
                && child.name.EndsWith(k_EditorPreviewSuffix, StringComparison.Ordinal)
                && (child.gameObject.hideFlags & requiredFlags) == requiredFlags
                && child.GetComponent<InventorySlotUI>() != null;
        }
#endif

        #region 초기화
        public override void Initialize(InventoryViewModel viewModel)
        {
            base.Initialize(viewModel);

            if (m_mainPanel != null) m_mainPanel.SetActive(true);

            EnsureSlotCount(k_MaxHudSlots);

            m_cts = new CancellationTokenSource();
            InitializeViewModelAsync(m_cts.Token).Forget();
        }

        protected override void BindEvents()
        {
            // [Note]: 실제 이벤트 바인딩은 InitializeViewModelAsync 내에서
            // 뷰모델 초기화가 완전히 완료된 후 수행됩니다.
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                m_viewModel?.TickCooldowns();
            }
        }

        protected override void UnbindEvents()
        {
            if (m_cts != null)
            {
                m_cts.Cancel();
                m_cts.Dispose();
                m_cts = null;
            }

            if (m_viewModel != null)
            {
                m_viewModel.OnInventoryUpdated -= RefreshUI;
                m_viewModel.OnSelectionChanged -= OnSelectionChanged;
                m_viewModel.OnSlotCooldownUpdated -= HandleSlotCooldownUpdated;
            }
        }
        #endregion

        #region 비즈니스 로직
        /// <summary>
        /// [기능]: ViewModel을 비동기적으로 초기화하고 데이터 바인딩을 수행합니다.
        /// </summary>
        private async UniTaskVoid InitializeViewModelAsync(CancellationToken token)
        {
            if (m_viewModel == null) return;

            // ViewModel 초기화 (플레이어 탐색 및 데이터 연결)
            await m_viewModel.InitializeAsync(token);

            if (m_viewModel.IsInitialized)
            {
                m_viewModel.OnInventoryUpdated += RefreshUI;
                m_viewModel.OnSelectionChanged += OnSelectionChanged;
                m_viewModel.OnSlotCooldownUpdated += HandleSlotCooldownUpdated;

                RefreshUI();
            }
        }

        private void HandleSlotCooldownUpdated(int slotIndex, float ratio)
        {
            if (slotIndex >= 0 && slotIndex < m_slots.Count && m_slots[slotIndex] != null)
            {
                m_slots[slotIndex].SetCooldown(ratio);
            }
        }

        private void RefreshUI()
        {
            try
            {
                if (m_viewModel == null) return;

                var items = m_viewModel.Items;
                int targetCount = Mathf.Min(items.Length, k_MaxHudSlots);

                EnsureSlotCount(k_MaxHudSlots);

                for (int i = 0; i < targetCount; i++)
                {
                    if (i >= m_slots.Count || m_slots[i] == null) continue;

                    var netItem = items[i];
                    if (netItem.IsEmpty)
                    {
                        m_slots[i].ClearSlot();
                    }
                    else
                    {
                        var data = m_viewModel.GetItemData(netItem.ItemID);
                        m_slots[i].UpdateSlot(data, netItem.Amount);
                    }
                }

                if (m_slotParent != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(m_slotParent as RectTransform);

                OnSelectionChanged(m_viewModel.SelectedSlotIndex);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[인벤토리UI] RefreshUI 예외: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// [기능]: 네트워크 플레이어 초기화 전에도 PDF 기준 6개 슬롯이 항상 보이도록 슬롯 풀을 준비합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: HUD 슬롯 고정 개수 생성을 추가했습니다.
        /// </summary>
        private void EnsureSlotCount(int targetCount)
        {
            while (m_slots.Count < targetCount)
            {
                if (m_slotPrefab == null || m_slotParent == null)
                {
                    return;
                }

                GameObject slotObject = Instantiate(m_slotPrefab, m_slotParent);
                InventorySlotUI slot = slotObject.GetComponent<InventorySlotUI>();
                if (slot == null)
                {
                    Destroy(slotObject);
                    return;
                }

                slot.Initialize(m_slots.Count, this);
                slot.ClearSlot();
                m_slots.Add(slot);
            }
        }

        private void OnSelectionChanged(int selectedIndex)
        {
            for (int i = 0; i < m_slots.Count; i++)
            {
                if (m_slots[i] != null)
                    m_slots[i].SetSelected(i == selectedIndex);
            }
        }

        public void OnSlotClicked(int index)
        {
            if (m_viewModel != null) m_viewModel.SelectSlot(index);
        }
        #endregion
    }
}
