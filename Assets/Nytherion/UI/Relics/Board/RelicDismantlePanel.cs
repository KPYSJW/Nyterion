using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Relics;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    public class RelicDismantlePanel : MonoBehaviour, IScrollHandler
    {
        [SerializeField] private Transform slotParent;
        [SerializeField] private Button dismantleButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private TMP_Dropdown maxRarityDropdown;
        [SerializeField] private Button bulkStageButton;
        [SerializeField] private TMP_Text expectedGoldText;
        [SerializeField] private GameObject emptyHint;
        [SerializeField] private GameObject[] replacedPanels;
        [Header("페이지 UI")]
        [SerializeField] private Button previousPageButton;
        [SerializeField] private Button nextPageButton;
        [SerializeField] private TMP_Text pageText;
        [SerializeField, Min(1)] private int slotsPerPage = 15;

        [Header("유물창 확정 디자인 UI")]
        [SerializeField] private bool useWindowStyle;
        [SerializeField] private Button closeButton;
        [SerializeField] private RelicWindowPageTab[] pageTabs;
        [SerializeField] private GameObject[] reusableSlots;
        [SerializeField] private TMP_Text expectedGoldLabelText;
        [SerializeField] private TMP_Text expectedGoldAmountText;
        [SerializeField] private TMP_Text emptyHintLine1;
        [SerializeField] private TMP_Text emptyHintLine2;
        [SerializeField] private RelicWindowButtonVisual dismantleButtonVisual;
        [SerializeField] private RelicWindowButtonVisual resetButtonVisual;
        [SerializeField] private RelicWindowButtonVisual bulkStageButtonVisual;
        [SerializeField] private RelicWindowButtonVisual dropdownButtonVisual;

        private static readonly Color32 GoldActiveColor = new Color32(0xFF, 0xD2, 0x7A, 0xFF); // #FFD27A
        private static readonly Color32 GoldZeroColor = new Color32(0x7D, 0x74, 0x68, 0xFF);   // #7D7468
        private const float ExpectedGoldGapPx = RelicWindowLayout.DismantleGoldGapPx;
        private const float WindowSlotSizePx = RelicWindowLayout.DismantleSlotPx;

        private readonly List<GameObject> slots = new List<GameObject>();
        private readonly HashSet<string> trackedStagedBlockIds = new HashSet<string>();
        private int currentPage;
        private int currentPageCount = 1;
        private bool pendingResetToFirstPage;
        private bool[] replacedPanelStates;
        private RelicManager manager;
        private CurrencyDataManager currency;
        private AudioManager audioManager;
        private RelicGridUI gridUI;
        private RelicTooltip tooltip;
        private bool isLocalizationSubscribed;
        private TMP_Text headerText;
        private TMP_Text dismantleButtonLabel;
        private TMP_Text resetButtonLabel;
        private TMP_Text bulkStageButtonLabel;
        public bool IsOpen { get; private set; }
        public int CurrentPage => currentPage;
        public int PageCount => currentPageCount;
        public IReadOnlyList<GameObject> ReusableSlots => reusableSlots;
        public IReadOnlyList<RelicWindowPageTab> PageTabs => pageTabs;
        public TMP_Dropdown MaxRarityDropdown => maxRarityDropdown;

        public void Initialize(RelicManager manager, CurrencyDataManager currency, RelicGridUI gridUI,
            AudioManager audio, RelicTooltip tooltip)
        {
            if (this.manager != null) this.manager.OnRelicStateChanged -= Refresh;
            if (this.currency != null) this.currency.OnDataChanged -= OnCurrencyChanged;
            this.manager = manager;
            this.currency = currency;
            this.gridUI = gridUI;
            audioManager = audio;
            this.tooltip = tooltip;
            CacheLocalizedLabels();
            dismantleButton.onClick.RemoveListener(Dismantle);
            dismantleButton.onClick.AddListener(Dismantle);
            resetButton.onClick.RemoveListener(ResetItems);
            resetButton.onClick.AddListener(ResetItems);
            bulkStageButton.onClick.RemoveListener(StageByRarity);
            bulkStageButton.onClick.AddListener(StageByRarity);
            maxRarityDropdown.onValueChanged.RemoveListener(OnRarityChanged);
            maxRarityDropdown.onValueChanged.AddListener(OnRarityChanged);
            if (previousPageButton != null)
            {
                previousPageButton.onClick.RemoveListener(ShowPreviousPage);
                previousPageButton.onClick.AddListener(ShowPreviousPage);
            }
            if (nextPageButton != null)
            {
                nextPageButton.onClick.RemoveListener(ShowNextPage);
                nextPageButton.onClick.AddListener(ShowNextPage);
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Close);
                closeButton.onClick.AddListener(Close);
            }
            if (pageTabs != null)
            {
                for (int i = 0; i < pageTabs.Length; i++)
                {
                    pageTabs[i]?.SetClickHandler(SetPage);
                }
            }
            if (useWindowStyle && maxRarityDropdown != null)
            {
                maxRarityDropdown.alphaFadeSpeed = 0f;
            }
            manager.OnRelicStateChanged += Refresh;
            currency.OnDataChanged += OnCurrencyChanged;
            currentPage = 0;
            currentPageCount = 1;
            SyncTrackedBlocks();
            UpdatePagination(1);
            RefreshLocalization();
            if (!IsOpen) gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (IsOpen) { Close(); return; }
            if (manager == null || currency == null || gridUI == null) return;
            gridUI.CancelActiveDrag();
            gridUI.SetRelicCountHiddenForDismantle(true);
            replacedPanelStates = new bool[replacedPanels.Length];
            for (int i = 0; i < replacedPanels.Length; i++)
            {
                if (replacedPanels[i] == null) continue;
                replacedPanelStates[i] = replacedPanels[i].activeSelf;
                replacedPanels[i].SetActive(false);
            }
            currentPage = 0;
            SyncTrackedBlocks();
            IsOpen = true;
            gameObject.SetActive(true);
            Refresh();
            tooltip?.Hide();
            audioManager?.RequestUISound(UISoundType.Open);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            manager?.ResetDismantle();
            currentPage = 0;
            trackedStagedBlockIds.Clear();
            gameObject.SetActive(false);
            for (int i = 0; i < replacedPanels.Length; i++)
                if (replacedPanels[i] != null) replacedPanels[i].SetActive(replacedPanelStates[i]);
            gridUI?.SetRelicCountHiddenForDismantle(false);
            tooltip?.Hide();
            audioManager?.RequestUISound(UISoundType.Close);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!IsOpen || eventData == null || Mathf.Approximately(eventData.scrollDelta.y, 0f)) return;
            ChangePage(eventData.scrollDelta.y > 0f ? -1 : 1);
        }

        public void ChangePage(int direction)
        {
            SetPage(currentPage + direction);
        }

        public void SetPage(int pageIndex)
        {
            if (!IsOpen || manager == null) return;
            int perPage = Mathf.Max(1, slotsPerPage);
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(manager.GetDismantleBlocks().Count / (float)perPage));
            int nextPage = Mathf.Clamp(pageIndex, 0, pageCount - 1);
            if (nextPage == currentPage) return;
            tooltip?.Hide();
            currentPage = nextPage;
            Refresh();
        }

        private void ShowPreviousPage() => ChangePage(-1);
        private void ShowNextPage() => ChangePage(1);

        public bool TryStage(RelicBlock block)
        {
            if (!IsOpen) return false;
            bool added = manager.StageForDismantle(block);
            tooltip?.Hide();
            audioManager?.RequestUISound(added ? UISoundType.Place : UISoundType.Error);
            return added;
        }

        public void ReturnItem(RelicBlock block)
        {
            if (!IsOpen) return;
            bool removed = manager.UnstageForDismantle(block);
            tooltip?.Hide();
            audioManager?.RequestUISound(removed ? UISoundType.Place : UISoundType.Error);
        }

        public void ResetItems()
        {
            if (!IsOpen) return;
            manager.ResetDismantle();
            tooltip?.Hide();
            audioManager?.RequestUISound(UISoundType.Place);
        }

        public void Dismantle()
        {
            if (!IsOpen) return;
            bool success = manager.DismantleRelics(currency);
            tooltip?.Hide();
            audioManager?.RequestUISound(success ? UISoundType.ShopTransaction : UISoundType.Error);
        }

        public void StageByRarity()
        {
            if (!IsOpen) return;
            pendingResetToFirstPage = true;
            int added = manager.StageForDismantleUpToRarity((Rarity)maxRarityDropdown.value, gridUI.IsStorageVisible);
            if (added <= 0) pendingResetToFirstPage = false;
            tooltip?.Hide();
            audioManager?.RequestUISound(added > 0 ? UISoundType.Place : UISoundType.Error);
        }

        private void OnRarityChanged(int _)
        {
            if (useWindowStyle && maxRarityDropdown != null && maxRarityDropdown.captionText != null)
            {
                maxRarityDropdown.captionText.text = StripRichTextColor(maxRarityDropdown.captionText.text);
                maxRarityDropdown.captionText.color = new Color32(0xF0, 0xE4, 0xD0, 0xFF);
            }
            Refresh();
        }
        private void OnCurrencyChanged(CurrencyChangeData _) => Refresh();

        private void LateUpdate()
        {
            if (!useWindowStyle || !IsOpen || dropdownButtonVisual == null || maxRarityDropdown == null) return;
            bool dropdownOpen = maxRarityDropdown.transform.Find("Dropdown List") != null;
            dropdownButtonVisual.SetOpen(dropdownOpen);
            if (maxRarityDropdown.captionText != null)
            {
                maxRarityDropdown.captionText.color = dropdownOpen
                    ? new Color32(0xFF, 0xE2, 0xA0, 0xFF)
                    : new Color32(0xF0, 0xE4, 0xD0, 0xFF);
            }
        }

        /// <summary>보관함 원본 순서를 바꾸지 않고 등급 내림차순·표시 이름 오름차순으로 분해 표시 목록을 정렬한다.</summary>
        public static List<RelicBlock> SortDismantleDisplayBlocks(List<RelicBlock> source)
        {
            if (source == null || source.Count <= 1) return source ?? new List<RelicBlock>();
            return source
                .OrderByDescending(block => block?.SourceData != null ? (int)block.SourceData.rarity : -1)
                .ThenBy(block => block?.SourceData != null ? block.SourceData.DisplayName : string.Empty,
                    System.StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public void Refresh()
        {
            if (!IsOpen || manager == null) return;

            List<RelicBlock> rawBlocks = manager.GetDismantleBlocks();
            List<RelicBlock> blocks = useWindowStyle ? SortDismantleDisplayBlocks(rawBlocks) : rawBlocks;
            int perPage = Mathf.Max(1, slotsPerPage);
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(blocks.Count / (float)perPage));
            currentPageCount = pageCount;

            if (pendingResetToFirstPage)
            {
                pendingResetToFirstPage = false;
                currentPage = 0;
            }
            else
            {
                int firstAddedIndex = FindFirstAddedIndex(blocks);
                if (firstAddedIndex >= 0)
                    currentPage = firstAddedIndex / perPage;
                else
                    currentPage = Mathf.Clamp(currentPage, 0, pageCount - 1);
            }
            UpdateTrackedBlocks(blocks);

            int startIndex = currentPage * perPage;
            int visibleCount = Mathf.Clamp(blocks.Count - startIndex, 0, perPage);

            if (useWindowStyle && reusableSlots != null && reusableSlots.Length > 0)
            {
                bool isEmpty = blocks.Count == 0;
                for (int i = 0; i < reusableSlots.Length; i++)
                {
                    GameObject slotObj = reusableSlots[i];
                    if (slotObj == null) continue;
                    // 비어 있으면 가운데 줄(8~15번 칸, 8x3 기준)을 숨긴다.
                    bool hideMiddleRow = isEmpty && i >= 8 && i < 16;
                    slotObj.SetActive(!hideMiddleRow);
                    RelicBlock block = (!isEmpty && i < visibleCount) ? blocks[startIndex + i] : null;
                    gridUI.BindReusableDismantleSlot(slotObj, block, WindowSlotSizePx);
                }
            }
            else
            {
                foreach (GameObject slot in slots)
                {
                    slot.SetActive(false);
#if UNITY_EDITOR
                    if (!Application.isPlaying) { DestroyImmediate(slot); continue; }
#endif
                    Destroy(slot);
                }
                slots.Clear();
                for (int i = 0; i < visibleCount; i++)
                    slots.Add(gridUI.CreateDismantleSlot(blocks[startIndex + i], slotParent));
            }

            long gold = manager.GetDismantleGold();
            UpdateExpectedGoldDisplay(gold);
            dismantleButton.interactable = blocks.Count > 0 && currency.IsInitialized &&
                gold <= int.MaxValue - (long)currency.GetGold();
            resetButton.interactable = blocks.Count > 0;
            if (emptyHint != null) emptyHint.SetActive(blocks.Count == 0);
            UpdatePagination(pageCount);
            Rarity maxRarity = (Rarity)maxRarityDropdown.value;
            bulkStageButton.interactable = manager.GetStorageBlocks().Any(block =>
                gridUI.IsStorageVisible(block) &&
                block.SourceData.rarity >= Rarity.Common && block.SourceData.rarity <= maxRarity);

            dismantleButtonVisual?.Refresh();
            resetButtonVisual?.Refresh();
            bulkStageButtonVisual?.Refresh();
            dropdownButtonVisual?.Refresh();
        }

        private void UpdateExpectedGoldDisplay(long gold)
        {
            if (useWindowStyle && expectedGoldAmountText != null && expectedGoldLabelText != null)
            {
                expectedGoldLabelText.text = LocalizationText.Get(
                    LocalizationTables.UI, "ui.dismantle.expected_gold_label", "예상 획득 골드", "Expected Gold");
                expectedGoldAmountText.text = $"{gold:N0} G";
                expectedGoldAmountText.color = gold > 0 ? GoldActiveColor : GoldZeroColor;

                float amountWidth = expectedGoldAmountText.GetPreferredValues(expectedGoldAmountText.text).x;
                float labelWidth = expectedGoldLabelText.GetPreferredValues(expectedGoldLabelText.text).x;
                RectTransform amountRect = expectedGoldAmountText.rectTransform;
                RectTransform labelRect = expectedGoldLabelText.rectTransform;
                // 금액 오른쪽 끝에서 금액 폭 + 5도트만큼 왼쪽으로 앞 글자를 밀고, 탭과 겹치면 앞 글자를 숨긴다.
                float labelRightX = amountRect.anchoredPosition.x - amountWidth - ExpectedGoldGapPx;
                float labelLeftX = labelRightX - labelWidth;
                int visibleTabs = pageTabs != null && pageTabs.Length > 0
                    ? Mathf.Min(Mathf.Max(1, currentPageCount), pageTabs.Length)
                    : 0;
                float tabsRightEdgePx = visibleTabs > 0
                    ? RelicWindowLayout.Dots(
                        RelicWindowLayout.DismantleTabLocalStartXDots +
                        (visibleTabs - 1) * RelicWindowLayout.DismantleTabStepXDots +
                        RelicWindowLayout.DismantleTabWidthDots)
                    : 0f;
                bool overlapsTabs = visibleTabs > 0 && labelLeftX < tabsRightEdgePx + RelicWindowLayout.DotToPx;
                expectedGoldLabelText.gameObject.SetActive(!overlapsTabs);
                labelRect.anchoredPosition = new Vector2(labelRightX, amountRect.anchoredPosition.y);
                return;
            }

            if (expectedGoldText != null)
            {
                expectedGoldText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.dismantle.expected_gold",
                    "예상 획득 골드: {0:N0} G",
                    "Expected Gold: {0:N0} G",
                    gold);
            }
        }

        private int FindFirstAddedIndex(List<RelicBlock> blocks)
        {
            for (int i = 0; i < blocks.Count; i++)
                if (blocks[i] != null && !trackedStagedBlockIds.Contains(blocks[i].BlockId)) return i;
            return -1;
        }

        private void SyncTrackedBlocks()
        {
            trackedStagedBlockIds.Clear();
            if (manager == null) return;
            UpdateTrackedBlocks(manager.GetDismantleBlocks());
        }

        private void UpdateTrackedBlocks(List<RelicBlock> blocks)
        {
            trackedStagedBlockIds.Clear();
            for (int i = 0; i < blocks.Count; i++)
                if (blocks[i] != null) trackedStagedBlockIds.Add(blocks[i].BlockId);
        }

        private void UpdatePagination(int pageCount)
        {
            if (useWindowStyle && pageTabs != null && pageTabs.Length > 0)
            {
                int maxTabs = pageTabs.Length;
                int startPage = RelicWindowPageTab.ComputeWindowStart(currentPage, pageCount, maxTabs);
                int visibleTabs = Mathf.Min(pageCount, maxTabs);
                for (int i = 0; i < maxTabs; i++)
                {
                    RelicWindowPageTab tab = pageTabs[i];
                    if (tab == null) continue;
                    bool show = i < visibleTabs;
                    tab.gameObject.SetActive(show);
                    if (show)
                    {
                        int pageIndex = startPage + i;
                        tab.Bind(pageIndex, pageIndex == currentPage);
                    }
                }
                return;
            }

            if (previousPageButton != null) previousPageButton.interactable = currentPage > 0;
            if (nextPageButton != null) nextPageButton.interactable = currentPage + 1 < pageCount;
            if (pageText != null) pageText.text = $"{currentPage + 1}/{pageCount}";
        }

        private void CacheLocalizedLabels()
        {
            if (headerText == null)
            {
                Transform header = transform.Find("Header");
                if (header != null) headerText = header.GetComponent<TMP_Text>();
            }
            if (dismantleButtonLabel == null && dismantleButton != null)
                dismantleButtonLabel = dismantleButton.GetComponentInChildren<TMP_Text>(true);
            if (resetButtonLabel == null && resetButton != null)
                resetButtonLabel = resetButton.GetComponentInChildren<TMP_Text>(true);
            if (bulkStageButtonLabel == null && bulkStageButton != null)
                bulkStageButtonLabel = bulkStageButton.GetComponentInChildren<TMP_Text>(true);
        }

        private void RefreshLocalization()
        {
            CacheLocalizedLabels();

            if (headerText != null && !useWindowStyle)
                headerText.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.relic_title", "유물 분해", "Relic Dismantle");
            if (dismantleButtonLabel != null)
                dismantleButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.action", "분해", "Dismantle");
            if (resetButtonLabel != null)
                resetButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.reset", "초기화", "Reset");
            if (bulkStageButtonLabel != null)
                bulkStageButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.bulk_stage", "일괄 등록", "Bulk Add");
            if (emptyHintLine1 != null)
                emptyHintLine1.text = LocalizationText.Get(
                    LocalizationTables.UI, "ui.dismantle.relic_empty_line1",
                    "보관함의 유물을 끌어다 놓거나", "Drag relics from storage or");
            if (emptyHintLine2 != null)
                emptyHintLine2.text = LocalizationText.Get(
                    LocalizationTables.UI, "ui.dismantle.relic_empty_line2",
                    "오른쪽 클릭하면 여기에 담깁니다", "right-click them to add here");

            RefreshRarityDropdownOptions();
        }

        private void RefreshRarityDropdownOptions()
        {
            if (maxRarityDropdown == null) return;
            string[] labels =
            {
                LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.rarity.common", "일반 이하", "Up to Common"),
                LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.rarity.uncommon", "고급 이하", "Up to Uncommon"),
                LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.rarity.rare", "희귀 이하", "Up to Rare"),
                LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.rarity.epic", "영웅 이하", "Up to Epic"),
                LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.rarity.legendary", "전설 이하", "Up to Legendary")
            };

            if (useWindowStyle)
            {
                // 목록에서 등급별 색을 유지하고 선택된 라벨은 #F0E4D0을 쓰도록 색 태그를 적용한다.
                for (int i = 0; i < labels.Length; i++)
                {
                    string hex = RelicWindowTextUtility.GetRarityColorHex((Rarity)i);
                    labels[i] = $"<color={hex}>{labels[i]}</color>";
                }
            }

            int currentValue = maxRarityDropdown.value;
            if (maxRarityDropdown.options.Count != labels.Length)
            {
                maxRarityDropdown.ClearOptions();
                maxRarityDropdown.AddOptions(new List<string>(labels));
            }
            else
            {
                for (int i = 0; i < labels.Length; i++)
                    maxRarityDropdown.options[i].text = labels[i];
            }
            maxRarityDropdown.SetValueWithoutNotify(Mathf.Clamp(currentValue, 0, labels.Length - 1));
            maxRarityDropdown.RefreshShownValue();
            if (useWindowStyle && maxRarityDropdown.captionText != null)
            {
                maxRarityDropdown.captionText.text = StripRichTextColor(maxRarityDropdown.captionText.text);
                maxRarityDropdown.captionText.color = new Color32(0xF0, 0xE4, 0xD0, 0xFF);
            }
        }

        private static string StripRichTextColor(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            int start = text.IndexOf('>');
            int end = text.LastIndexOf('<');
            return (start >= 0 && end > start) ? text.Substring(start + 1, end - start - 1) : text;
        }

        private void OnLanguageChanged()
        {
            RefreshLocalization();
            Refresh();
        }

        private void OnLocaleChanged(Locale _) => OnLanguageChanged();

        private void OnEnable()
        {
            LocalizationText.LanguageChanged -= OnLanguageChanged;
            LocalizationText.LanguageChanged += OnLanguageChanged;
            if (LocalizationText.IsConfigured && !isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                isLocalizationSubscribed = true;
            }
            RefreshLocalization();
            Refresh();
        }

        private void OnDisable()
        {
            LocalizationText.LanguageChanged -= OnLanguageChanged;
            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }
            Close();
        }

        private void OnDestroy()
        {
            LocalizationText.LanguageChanged -= OnLanguageChanged;
            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }
            Close();
            if (manager != null) manager.OnRelicStateChanged -= Refresh;
            if (currency != null) currency.OnDataChanged -= OnCurrencyChanged;
            if (dismantleButton != null) dismantleButton.onClick.RemoveListener(Dismantle);
            if (resetButton != null) resetButton.onClick.RemoveListener(ResetItems);
            if (bulkStageButton != null) bulkStageButton.onClick.RemoveListener(StageByRarity);
            if (maxRarityDropdown != null) maxRarityDropdown.onValueChanged.RemoveListener(OnRarityChanged);
            if (previousPageButton != null) previousPageButton.onClick.RemoveListener(ShowPreviousPage);
            if (nextPageButton != null) nextPageButton.onClick.RemoveListener(ShowNextPage);
            if (closeButton != null) closeButton.onClick.RemoveListener(Close);
        }
    }
}
