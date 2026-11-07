using System.Collections.Generic;
using Semari.Core.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.Lobby
{
    /// <summary>[기능]: 스크롤 가능한 스테이지 행과 확정 투표를 표시한다. [작성자]: 윤승종</summary>
    public sealed class StageSelectionView : MonoBehaviour
    {
        [SerializeField]
        private ScrollRect m_scroll;
        [SerializeField]
        private Button m_rowTemplate;
        private StageSelectionViewModel m_viewModel;
        private readonly List<Button> m_rows = new List<Button>();
        private readonly List<Image[]> m_voteIcons = new List<Image[]>();
        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        [Inject]
        public void Construct(StageSelectionViewModel viewModel)
        {
            m_viewModel = viewModel;
            if (isActiveAndEnabled)
            {
                Bind();
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnEnable()
        {
            if (m_viewModel != null)
            {
                Bind();
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnDisable()
        {
            if (m_viewModel != null)
            {
                m_viewModel.Changed -= Render;
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void Bind()
        {
            m_viewModel.Changed -= Render;
            m_viewModel.Changed += Render;
            if (m_scroll == null || m_scroll.content == null || m_rowTemplate == null)
            {
                return;
            }

            if (m_rows.Count == 0)
            {
                foreach (StageDefinition stage in m_viewModel.Catalog.Stages)
                {
                    Button row = Instantiate(m_rowTemplate, m_scroll.content);
                    ushort id = stage.Id;
                    row.onClick.AddListener(() => m_viewModel.SelectStage(id));
                    row.gameObject.SetActive(true);
                    m_rows.Add(row);
                    Image[] icons = new Image[3];
                    Color[] colors = { new Color(0.95f, 0.65f, 0.3f), new Color(0.55f, 0.7f, 0.95f), new Color(0.95f, 0.65f, 0.8f) };
                    for (int animal = 0; animal < icons.Length; animal++)
                    {
                        GameObject icon = new GameObject("투표 동물 " + (animal + 1), typeof(RectTransform), typeof(Image));
                        icon.transform.SetParent(row.transform, false);
                        RectTransform rect = (RectTransform)icon.transform;
                        rect.anchorMin = new Vector2(1, 0.5f);
                        rect.anchorMax = new Vector2(1, 0.5f);
                        rect.pivot = new Vector2(1, 0.5f);
                        rect.anchoredPosition = new Vector2(-8 - (2 - animal) * 26, 0);
                        rect.sizeDelta = new Vector2(20, 20);
                        icons[animal] = icon.GetComponent<Image>();
                        icons[animal].color = colors[animal];
                        icons[animal].raycastTarget = false;
                    }
                    m_voteIcons.Add(icons);
                }

                m_rowTemplate.gameObject.SetActive(false);
            }

            Render();
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void Render()
        {
            for (int i = 0; i < m_rows.Count; i++)
            {
                StageDefinition stage = m_viewModel.Catalog.Stages[i];
                LobbySnapshot snapshot = m_viewModel.Snapshot;
                string animals = string.Empty;
                for (int animal = 0; animal < 3; animal++)
                {
                    m_voteIcons[i][animal].gameObject.SetActive(false);
                }

                for (int animal = 1; animal <= 3; animal++)
                {
                    for (int slot = 0; slot < 3; slot++)
                    {
                        LobbySlot player = snapshot.GetSlot(slot);
                        if (player.IsOccupied && (int)player.Animal == animal && player.SelectedStageId == stage.Id)
                        {
                            animals += animal == 1 ? " 강아지" : animal == 2 ? " 고양이" : " 햄스터";
                            m_voteIcons[i][animal - 1].gameObject.SetActive(true);
                        }
                    }
                }

                int visibleCount = 0;
                for (int animal = 0; animal < 3; animal++)
                {
                    if (m_voteIcons[i][animal].gameObject.activeSelf)
                    {
                        visibleCount++;
                    }
                }

                int visibleIndex = 0;
                for (int animal = 0; animal < 3; animal++)
                {
                    if (!m_voteIcons[i][animal].gameObject.activeSelf)
                    {
                        continue;
                    }

                    RectTransform rect = (RectTransform)m_voteIcons[i][animal].transform;
                    rect.anchoredPosition = new Vector2(-8 - (visibleCount - 1 - visibleIndex) * 26, 0);
                    visibleIndex++;
                }

                TMP_Text[] labels = m_rows[i].GetComponentsInChildren<TMP_Text>(true);
                string title = (m_viewModel.HasCleared(stage.Id) ? "★ " : "") + stage.Title + (stage.IsPlayable ? "" : " (준비 중)");
                if (labels.Length > 0)
                {
                    labels[0].text = labels.Length > 1 ? title : title + animals;
                    labels[0].margin = new Vector4(labels[0].margin.x, labels[0].margin.y, 86, labels[0].margin.w);
                }

                if (labels.Length > 1)
                {
                    labels[1].margin = new Vector4(labels[1].margin.x, labels[1].margin.y, 86, labels[1].margin.w);
                    labels[1].alignment = TextAlignmentOptions.Right;
                    labels[1].text = animals;
                }

                m_rows[i].interactable = stage.IsPlayable;
            }
        }
    }
}
