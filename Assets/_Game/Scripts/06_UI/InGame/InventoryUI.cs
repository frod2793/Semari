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
        /// [설명]: 감시 대상인 플레이어 인벤토리입니다. (Model)
        /// </summary>
        private PlayerInventory m_targetInventory;

        /// <summary>
        /// [설명]: 의존성 주입된 네트워크 매니저입니다.
        /// </summary>
        private NetworkManager m_networkManagerInjected;

        /// <summary>
        /// [기능]: VContainer를 통한 의존성 주입 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(NetworkManager networkManager)
        {
            m_networkManagerInjected = networkManager;
            Debug.Log("[인벤토리UI] Construct 주입 완료");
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
                m_viewModel.Dispose();
            }
        }
        #endregion

        #region 비즈니스 로직
        private async UniTaskVoid InitializeAsync(CancellationToken token)
        {
            try
            {
                Debug.Log("[인벤토리UI] 비동기 초기화 시작");
                
                // [Fix]: VContainer 주입 시점과 Start 호출 시점 간의 경합을 방지하기 위해 잠시 대기합니다.
                if (m_networkManagerInjected == null)
                {
                    Debug.Log("[인벤토리UI] NetworkManager 주입 대기 중...");
                    try 
                    {
                        await UniTask.WaitUntil(() => m_networkManagerInjected != null, cancellationToken: token)
                                    .Timeout(TimeSpan.FromSeconds(2));
                    }
                    catch (TimeoutException)
                    {
                        Debug.LogWarning($"[인벤토리UI] 주입 타임아웃. 직접 탐색(Fallback)을 시도합니다. (InstanceID: {gameObject.GetInstanceID()})");
                        m_networkManagerInjected = FindAnyObjectByType<NetworkManager>(FindObjectsInactive.Include);
                    }
                }

                if (m_networkManagerInjected == null)
                {
                    Debug.LogError($"[인벤토리UI] NetworkManager가 끝내 주입되지 않았습니다! (InstanceID: {gameObject.GetInstanceID()})");
                    return;
                }
                
                Debug.Log($"[인벤토리UI] NetworkManager 확인 완료: {m_networkManagerInjected.name}");
                
                if (m_networkManagerInjected.IsDuplicate)
                {
                    Debug.LogWarning("[인벤토리UI] 중복 NetworkManager 감지. 초기화 중단.");
                    return;
                }

                try
                {
                    await UniTask.WaitUntil(() => m_networkManagerInjected.Runner != null && m_networkManagerInjected.Runner.IsRunning, cancellationToken: token)
                                .Timeout(TimeSpan.FromSeconds(10));
                }
                catch (TimeoutException)
                {
                    Debug.LogError("[인벤토리UI] NetworkRunner IsRunning 대기 타임아웃!");
                    return;
                }

                Debug.Log("[인벤토리UI] Runner IsRunning 대기 완료.");

                GameObject localPlayerObj = null;
                int retryCount = 0;
                Debug.Log($"[인벤토리UI] 로컬 플레이어 오브젝트 탐색 시작... (LocalPlayer Ref: {m_networkManagerInjected.Runner.LocalPlayer})");
                while (localPlayerObj == null && !token.IsCancellationRequested && retryCount < 100)
                {
                    localPlayerObj = m_networkManagerInjected.Runner.GetPlayerObject(m_networkManagerInjected.Runner.LocalPlayer)?.gameObject;
                    if (localPlayerObj == null)
                    {
                        var allNOs = FindObjectsByType<NetworkObject>(FindObjectsSortMode.None);
                        foreach (var no in allNOs)
                        {
                            if (no.InputAuthority == m_networkManagerInjected.Runner.LocalPlayer)
                            {
                                localPlayerObj = no.gameObject;
                                break;
                            }
                        }
                    }

                    if (localPlayerObj == null)
                    {
                        retryCount++;
                        await UniTask.Delay(100, cancellationToken: token);
                    }
                }

                if (localPlayerObj == null)
                {
                    Debug.LogError("[인벤토리UI] 로컬 플레이어 오브젝트를 찾을 수 없습니다.");
                    return;
                }

                var inventory = localPlayerObj.GetComponentInChildren<PlayerInventory>();
                if (inventory != null)
                {
                    m_targetInventory = inventory;
                    m_viewModel = new InventoryViewModel(m_targetInventory, m_networkManagerInjected);
                    m_viewModel.OnInventoryUpdated += RefreshUI;
                    m_viewModel.OnSelectionChanged += OnSelectionChanged;
                    
                    Debug.Log($"[인벤토리UI] 플레이어 {localPlayerObj.name}의 인벤토리에 성공적으로 연결되었습니다.");
                    
                    RefreshUI();
                    OnSelectionChanged(m_viewModel.SelectedSlotIndex);
                }
                else
                {
                    Debug.LogError("[인벤토리UI] 플레이어 오브젝트에서 PlayerInventory 컴포넌트를 찾을 수 없습니다.");
                }
            }
            catch (OperationCanceledException)
            {
                // 정상적인 취소
            }
            catch (Exception ex)
            {
                Debug.LogError($"[인벤토리UI] InitializeAsync 예외: {ex.Message}\n{ex.StackTrace}");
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
