using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Relics;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    public class RelicDismantlePanel : MonoBehaviour
    {
        [SerializeField] private Transform slotParent;
        [SerializeField] private Button dismantleButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private TMP_Dropdown maxRarityDropdown;
        [SerializeField] private Button bulkStageButton;
        [SerializeField] private TMP_Text expectedGoldText;
        [SerializeField] private GameObject emptyHint;
        [SerializeField] private GameObject[] replacedPanels;

        private readonly List<GameObject> slots = new List<GameObject>();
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
            manager.OnRelicStateChanged += Refresh;
            currency.OnDataChanged += OnCurrencyChanged;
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
            gameObject.SetActive(false);
            for (int i = 0; i < replacedPanels.Length; i++)
                if (replacedPanels[i] != null) replacedPanels[i].SetActive(replacedPanelStates[i]);
            gridUI?.SetRelicCountHiddenForDismantle(false);
            tooltip?.Hide();
            audioManager?.RequestUISound(UISoundType.Close);
        }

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
            foreach (RelicBlock block in blocks) slots.Add(gridUI.CreateDismantleSlot(block, slotParent));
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
            Rarity maxRarity = (Rarity)maxRarityDropdown.value;
            bulkStageButton.interactable = manager.GetStorageBlocks().Any(block =>
                gridUI.IsStorageVisible(block) &&
                block.SourceData.rarity >= Rarity.Common && block.SourceData.rarity <= maxRarity);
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
        }
    }
}
