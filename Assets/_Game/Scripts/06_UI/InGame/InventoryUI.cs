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
        private const int k_MaxHudSlots = 5;
        #endregion

        #region 초기화
        public override void Initialize(InventoryViewModel viewModel)
        {
            base.Initialize(viewModel);
            
            if (m_mainPanel != null) m_mainPanel.SetActive(true);
            
            m_cts = new CancellationTokenSource();
            InitializeViewModelAsync(m_cts.Token).Forget();
        }

        protected override void BindEvents()
        {
            // [Note]: 실제 이벤트 바인딩은 InitializeViewModelAsync 내에서 
            // 뷰모델 초기화가 완전히 완료된 후 수행됩니다.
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
                
                RefreshUI();
            }
        }

        private void RefreshUI()
        {
            try
            {
                if (m_viewModel == null) return;

                var items = m_viewModel.Items;
                int targetCount = Mathf.Min(items.Length, k_MaxHudSlots);

                while (m_slots.Count < targetCount)
                {
                    if (m_slotPrefab == null) break;
                    var go = Instantiate(m_slotPrefab, m_slotParent);
                    var slot = go.GetComponent<InventorySlotUI>();
                    if (slot != null)
                    {
                        slot.Initialize(m_slots.Count, this);
                        m_slots.Add(slot);
                    }
                }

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
