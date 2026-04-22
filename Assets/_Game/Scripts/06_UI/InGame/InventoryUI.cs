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
    /// [설명]: 플레이어 로컬 인벤토리 데이터를 UI로 시각화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventoryUI : MonoBehaviour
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
        /// [설명]: 데이터 바인딩을 위한 뷰모델입니다.
        /// </summary>
        private InventoryViewModel m_viewModel;

        /// <summary>
        /// [기능]: VContainer를 통한 의존성 주입 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(InventoryViewModel viewModel)
        {
            m_viewModel = viewModel;
            Debug.Log("[인벤토리UI] ViewModel 주입 완료");
        }

        /// <summary>
        /// [설명]: 비동기 초기화를 위한 취소 토큰입니다.
        /// </summary>
        private CancellationTokenSource m_cts;

        /// <summary>
        /// [설명]: HUD에 표시할 최대 슬롯 개수입니다.
        /// </summary>
        private const int k_MaxHudSlots = 5;
        #endregion

        #region 유니티 생명주기
        private void Start()
        {
            if (m_mainPanel != null) m_mainPanel.SetActive(true);
            
            m_cts = new CancellationTokenSource();
            InitializeAsync(m_cts.Token).Forget();
        }

        private void OnDestroy()
        {
            if (m_cts != null)
            {
                m_cts.Cancel();
                m_cts.Dispose();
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
        /// [기능]: ViewModel을 초기화하고 데이터 바인딩을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTaskVoid InitializeAsync(CancellationToken token)
        {
            // [Fix]: LifetimeScope의 BuildCallback(Inject) 시점이 Start() 호출보다 늦을 수 있습니다.
            // 주입이 완료될 때까지 최대 10프레임 유예 기간을 둡니다.
            int retry = 0;
            while (m_viewModel == null && retry < 10)
            {
                await UniTask.Yield(token);
                retry++;
            }

            // [Fallback]: 주입되지 않은 경우 최후의 수단으로 현재 스코프에서 직접 리졸브를 시도합니다.
            if (m_viewModel == null)
            {
                var scope = LifetimeScope.Find<LifetimeScope>(this.gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    m_viewModel = scope.Container.Resolve<InventoryViewModel>();
                    if (m_viewModel != null)
                    {
                        Debug.LogWarning($"[인벤토리UI] ({gameObject.name}) 주입 타이밍 이슈로 인해 수동 Resolve로 복구되었습니다.");
                    }
                }
            }

            if (m_viewModel == null)
            {
                Debug.LogError($"[인벤토리UI] ({gameObject.name}) ViewModel이 주입되지 않았습니다! (타임아웃 10프레임)");
                return;
            }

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
