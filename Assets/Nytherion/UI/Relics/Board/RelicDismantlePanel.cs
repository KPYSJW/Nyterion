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

        private readonly List<GameObject> slots = new List<GameObject>();
        private readonly HashSet<string> trackedStagedBlockIds = new HashSet<string>();
        private int currentPage;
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
            manager.OnRelicStateChanged += Refresh;
            currency.OnDataChanged += OnCurrencyChanged;
            currentPage = 0;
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
            if (!IsOpen || manager == null) return;
            int perPage = Mathf.Max(1, slotsPerPage);
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(manager.GetDismantleBlocks().Count / (float)perPage));
            int nextPage = Mathf.Clamp(currentPage + direction, 0, pageCount - 1);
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
            int added = manager.StageForDismantleUpToRarity((Rarity)maxRarityDropdown.value, gridUI.IsStorageVisible);
            tooltip?.Hide();
            audioManager?.RequestUISound(added > 0 ? UISoundType.Place : UISoundType.Error);
        }

        private void OnRarityChanged(int _) => Refresh();
        private void OnCurrencyChanged(CurrencyChangeData _) => Refresh();

        internal void Refresh()
        {
            if (!IsOpen || manager == null) return;
            foreach (GameObject slot in slots)
            {
                slot.SetActive(false);
#if UNITY_EDITOR
                if (!Application.isPlaying) { DestroyImmediate(slot); continue; }
#endif
                Destroy(slot);
            }
            slots.Clear();
            List<RelicBlock> blocks = manager.GetDismantleBlocks();
            int perPage = Mathf.Max(1, slotsPerPage);
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(blocks.Count / (float)perPage));
            int firstAddedIndex = FindFirstAddedIndex(blocks);
            if (firstAddedIndex >= 0)
                currentPage = firstAddedIndex / perPage;
            else
                currentPage = Mathf.Clamp(currentPage, 0, pageCount - 1);
            UpdateTrackedBlocks(blocks);

            int startIndex = currentPage * perPage;
            int visibleCount = Mathf.Clamp(blocks.Count - startIndex, 0, perPage);
            for (int i = 0; i < visibleCount; i++)
                slots.Add(gridUI.CreateDismantleSlot(blocks[startIndex + i], slotParent));

            long gold = manager.GetDismantleGold();
            expectedGoldText.text = LocalizationText.Get(
                LocalizationTables.UI,
                "ui.dismantle.expected_gold",
                "예상 획득 골드: {0:N0} G",
                "Expected Gold: {0:N0} G",
                gold);
            dismantleButton.interactable = blocks.Count > 0 && currency.IsInitialized &&
                gold <= int.MaxValue - (long)currency.GetGold();
            resetButton.interactable = blocks.Count > 0;
            if (emptyHint != null) emptyHint.SetActive(blocks.Count == 0);
            UpdatePagination(pageCount);
            Rarity maxRarity = (Rarity)maxRarityDropdown.value;
            bulkStageButton.interactable = manager.GetStorageBlocks().Any(block =>
                gridUI.IsStorageVisible(block) &&
                block.SourceData.rarity >= Rarity.Common && block.SourceData.rarity <= maxRarity);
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

            if (headerText != null)
                headerText.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.relic_title", "유물 분해", "Relic Dismantle");
            if (dismantleButtonLabel != null)
                dismantleButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.action", "분해", "Dismantle");
            if (resetButtonLabel != null)
                resetButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.reset", "초기화", "Reset");
            if (bulkStageButtonLabel != null)
                bulkStageButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.bulk_stage", "일괄 등록", "Bulk Add");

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
        }
    }
}
