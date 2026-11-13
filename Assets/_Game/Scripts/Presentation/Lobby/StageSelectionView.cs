using System.Collections.Generic;
using Semari.Core.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.Lobby
{
    /// <summary>[기능]: 스크롤 가능한 스테이지 행과 개인 별·확정 투표를 표시한다. [작성자]: 윤승종</summary>
    public sealed class StageSelectionView : MonoBehaviour
    {
        [SerializeField]
        private ScrollRect m_scroll;
        [SerializeField]
        private Button m_rowTemplate;
        [SerializeField] private Sprite m_rowSprite;
        [SerializeField] private Sprite m_selectedRowSprite;
        [SerializeField] private Sprite m_clearedRowSprite;
        [SerializeField] private Sprite m_clearedSelectedRowSprite;
        [SerializeField] private Sprite[] m_animalSprites;
        [SerializeField] private Sprite m_starSprite;
        private StageSelectionViewModel m_viewModel;
        private readonly List<Button> m_rows = new List<Button>();
        private readonly List<Image[]> m_voteIcons = new List<Image[]>();
        private readonly List<TMP_Text> m_titles = new List<TMP_Text>();
        private readonly List<TMP_Text> m_stars = new List<TMP_Text>();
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
                    TMP_Text[] labels = row.GetComponentsInChildren<TMP_Text>(true);
                    TMP_Text title = labels[0];
                    title.enableAutoSizing = true;
                    title.fontSizeMin = 24;
                    title.fontSizeMax = title.fontSize;
                    title.textWrappingMode = TextWrappingModes.NoWrap;
                    title.overflowMode = TextOverflowModes.Overflow;
                    m_titles.Add(title);
                    if (labels.Length > 1) labels[1].text = string.Empty;
                    Transform number = row.transform.Find("StageNumber");
                    if (number != null) number.GetComponent<TMP_Text>().text = stage.Id.ToString();
                    GameObject starObject = new GameObject("클리어 별", typeof(RectTransform), typeof(TextMeshProUGUI));
                    starObject.transform.SetParent(row.transform, false);
                    TMP_Text star = starObject.GetComponent<TMP_Text>();
                    star.font = title.font;
                    star.text = "★";
                    star.fontSize = 32;
                    star.color = new Color(1f, .75f, .1f);
                    star.raycastTarget = false;
                    RectTransform starRect = star.rectTransform;
                    starRect.anchorMin = starRect.anchorMax = starRect.pivot = new Vector2(0, 1);
                    starRect.anchoredPosition = new Vector2(4, -2);
                    starRect.sizeDelta = new Vector2(40, 40);
                    if (m_starSprite != null)
                    {
                        star.text = string.Empty;
                        GameObject art = new GameObject("별 이미지", typeof(RectTransform), typeof(Image));
                        art.transform.SetParent(starObject.transform, false);
                        Image image = art.GetComponent<Image>();
                        image.sprite = m_starSprite;
                        image.raycastTarget = false;
                        image.preserveAspect = true;
                        image.rectTransform.sizeDelta = new Vector2(76, 76);
                        starRect.anchorMin = starRect.anchorMax = starRect.pivot = Vector2.one;
                        starRect.anchoredPosition = new Vector2(-12, -12);
                        starRect.sizeDelta = new Vector2(76, 76);
                    }
                    m_stars.Add(star);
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
                        rect.anchoredPosition = new Vector2(-8 - (2 - animal) * 52, 0);
                        rect.sizeDelta = new Vector2(46, 46);
                        icons[animal] = icon.GetComponent<Image>();
                        icons[animal].color = colors[animal];
                        icons[animal].raycastTarget = false;
                        bool hasArtwork = m_animalSprites != null && animal < m_animalSprites.Length && m_animalSprites[animal] != null;
                        if (hasArtwork)
                        {
                            icons[animal].sprite = m_animalSprites[animal];
                            icons[animal].color = Color.white;
                            icons[animal].preserveAspect = true;
                            rect.sizeDelta = new Vector2(74, 90);
                        }
                        GameObject symbolObject = new GameObject("동물 이름", typeof(RectTransform), typeof(TextMeshProUGUI));
                        symbolObject.transform.SetParent(icon.transform, false);
                        TMP_Text symbol = symbolObject.GetComponent<TMP_Text>();
                        symbol.font = title.font;
                        symbol.text = hasArtwork ? string.Empty : animal == 0 ? "개" : animal == 1 ? "냥" : "햄";
                        symbol.fontSize = 22;
                        symbol.color = Color.black;
                        symbol.alignment = TextAlignmentOptions.Center;
                        symbol.raycastTarget = false;
                        symbol.rectTransform.anchorMin = Vector2.zero;
                        symbol.rectTransform.anchorMax = Vector2.one;
                        symbol.rectTransform.offsetMin = symbol.rectTransform.offsetMax = Vector2.zero;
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
                    rect.anchoredPosition = new Vector2(-30 - (visibleCount - 1 - visibleIndex) * (m_rowSprite != null ? 84 : 52), 0);
                    visibleIndex++;
                }

                m_titles[i].text = stage.Title + (stage.IsPlayable ? "" : " (준비 중)");
                m_stars[i].gameObject.SetActive(m_viewModel.HasCleared(stage.Id));

                if (m_rowSprite != null)
                {
                    int local = snapshot.FindSlot(m_viewModel.LocalPlayerId);
                    bool selected = local >= 0 && snapshot.GetSlot(local).SelectedStageId == stage.Id;
                    bool cleared = m_viewModel.HasCleared(stage.Id);
                    m_rows[i].image.sprite = cleared
                        ? (selected ? m_clearedSelectedRowSprite : m_clearedRowSprite)
                        : (selected ? m_selectedRowSprite : m_rowSprite);
                }

                m_rows[i].interactable = stage.IsPlayable;
            }
        }
    }
}
