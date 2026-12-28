using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.UI.Inventory.Utils;
using Nytherion.UI.Components;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Nytherion.UI.Inventory
{
    public class InventoryDismantlePanel : MonoBehaviour, IDropHandler
    {
        [Header("분해 보상")]
        [Tooltip("장비 기본 가치 대비 지급할 골드 비율입니다. 0.7은 70%입니다.")]
        [SerializeField, Min(0f)] private float valueRatio = 0.7f;
        [Header("UI 참조")]
        [SerializeField] private Transform slotParent;
        [SerializeField] private DismantleSlotUI slotTemplate;
        [SerializeField] private Button dismantleButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private TMP_Dropdown maxRarityDropdown;
        [SerializeField] private Button bulkStageButton;
        [SerializeField] private TMP_Text expectedGoldText;
        [SerializeField] private GameObject emptyHint;

        private readonly List<DismantleSlotUI> slots = new List<DismantleSlotUI>();
        private InventoryDataManager inventory;
        private CurrencyDataManager currency;
        private AudioManager audioManager;
        private GameObject equipmentPanel;
        private GameObject statsPanel;
        private bool equipmentWasActive;
        private bool statsWasActive;
        private bool isLocalizationSubscribed;
        private TMP_Text headerText;
        private TMP_Text dismantleButtonLabel;
        private TMP_Text resetButtonLabel;
        private TMP_Text bulkStageButtonLabel;
        private TMP_Text emptyHintText;
        public bool IsOpen { get; private set; }

        public void Initialize(InventoryDataManager inventory, CurrencyDataManager currency,
            GameObject equipmentPanel, GameObject statsPanel, AudioManager audioManager)
        {
            if (this.inventory != null) this.inventory.OnDataChanged -= OnInventoryChanged;
            this.inventory = inventory;
            this.currency = currency;
            this.equipmentPanel = equipmentPanel;
            this.statsPanel = statsPanel;
            this.audioManager = audioManager;
            CacheLocalizedLabels();
            dismantleButton.onClick.RemoveListener(Dismantle);
            dismantleButton.onClick.AddListener(Dismantle);
            resetButton.onClick.RemoveListener(ResetItems);
            resetButton.onClick.AddListener(ResetItems);
            if (bulkStageButton != null)
            {
                bulkStageButton.onClick.RemoveListener(StageByRarity);
                bulkStageButton.onClick.AddListener(StageByRarity);
            }
            if (maxRarityDropdown != null)
            {
                maxRarityDropdown.onValueChanged.RemoveListener(OnRarityChanged);
                maxRarityDropdown.onValueChanged.AddListener(OnRarityChanged);
            }
            inventory.OnDataChanged += OnInventoryChanged;
            slotTemplate.gameObject.SetActive(false);
            gameObject.SetActive(false);
            RefreshLocalization();
            Refresh();
        }

        public void Toggle()
        {
            if (IsOpen) { Close(); return; }
            if (inventory == null || slotTemplate == null) return;
            equipmentWasActive = equipmentPanel != null && equipmentPanel.activeSelf;
            statsWasActive = statsPanel != null && statsPanel.activeSelf;
            if (equipmentPanel != null) equipmentPanel.SetActive(false);
            if (statsPanel != null) statsPanel.SetActive(false);
            IsOpen = true;
            gameObject.SetActive(true);
            Refresh();
            audioManager?.RequestUISound(UISoundType.Open);
            TooltipPanel.Instance?.HideTooltip();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            inventory?.ResetDismantle();
            gameObject.SetActive(false);
            if (equipmentPanel != null) equipmentPanel.SetActive(equipmentWasActive);
            if (statsPanel != null) statsPanel.SetActive(statsWasActive);
            audioManager?.RequestUISound(UISoundType.Close);
            TooltipPanel.Instance?.HideTooltip();
        }

        public bool TryAdd(InventorySlotUI source)
        {
            if (!IsOpen || source == null || !(source.CurrentItem is EquipmentData)) return false;
            bool success = inventory.StageForDismantle(source.SlotIndex, source.CurrentItem);
            if (success) TooltipPanel.Instance?.HideTooltip();
            return success;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (!IsOpen || eventData.button != PointerEventData.InputButton.Left || eventData.pointerDrag == null) return;
            // 빈 패널/기존 분해 슬롯 어디에 놓아도 동일하게 추가하고 공용 슬롯 교환을 막는다.
            DragDropUIHandler.dropHandled = true;
            if (!TryAdd(eventData.pointerDrag.GetComponent<InventorySlotUI>()))
                audioManager?.RequestUISound(UISoundType.Error);
        }

        public void ResetItems()
        {
            inventory?.ResetDismantle();
            TooltipPanel.Instance?.HideTooltip();
            audioManager?.RequestUISound(UISoundType.Place);
        }

        public void Dismantle()
        {
            if (!IsOpen) return;
            bool success = inventory.DismantleEquipment(currency, valueRatio);
            audioManager?.RequestUISound(success ? UISoundType.ShopTransaction : UISoundType.Error);
            TooltipPanel.Instance?.HideTooltip();
        }

        public void StageByRarity()
        {
            if (!IsOpen || inventory == null || maxRarityDropdown == null) return;
            int added = inventory.StageForDismantleUpToRarity((Rarity)maxRarityDropdown.value);
            audioManager?.RequestUISound(added > 0 ? UISoundType.Place : UISoundType.Error);
            TooltipPanel.Instance?.HideTooltip();
        }

        private void OnRarityChanged(int _) => RefreshBulkStageButton();

        private void RefreshBulkStageButton()
        {
            if (bulkStageButton == null) return;
            bulkStageButton.interactable = false;
            if (inventory == null || maxRarityDropdown == null) return;
            Rarity maxRarity = (Rarity)maxRarityDropdown.value;
            for (int i = 0; i < inventory.MaxSlotCount; i++)
            {
                var slot = inventory.GetSlot(i);
                if (slot.count == 1 && slot.item is EquipmentData equipment &&
                    equipment.rarity >= Rarity.Common && equipment.rarity <= maxRarity)
                {
                    bulkStageButton.interactable = true;
                    return;
                }
            }
        }

        private void OnInventoryChanged(InventoryChangeData change) => Refresh();

        private void Refresh()
        {
            if (inventory == null) return;
            var items = inventory.GetDismantleItems();
            while (slots.Count > items.Count)
            {
                var slot = slots[slots.Count - 1];
                slots.RemoveAt(slots.Count - 1);
                slot.gameObject.SetActive(false);
#if UNITY_EDITOR
                if (!Application.isPlaying) { DestroyImmediate(slot.gameObject); continue; }
#endif
                Destroy(slot.gameObject);
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (i >= slots.Count)
                {
                    DismantleSlotUI slot = Instantiate(slotTemplate, slotParent);
                    slot.BindUIAudio(audioManager);
                    slot.gameObject.SetActive(true);
                    slots.Add(slot);
                }
                slots[i].SetItem(items[i].item, 1);
            }
            long gold = inventory.GetDismantleGold(valueRatio);
            expectedGoldText.text = LocalizationText.Get(
                LocalizationTables.UI,
                "ui.dismantle.expected_gold",
                "예상 획득 골드: {0:N0} G",
                "Expected Gold: {0:N0} G",
                gold);
            dismantleButton.interactable = items.Count > 0 && currency != null && currency.IsInitialized &&
                gold <= int.MaxValue - (long)currency.GetGold();
            resetButton.interactable = items.Count > 0;
            if (emptyHint != null) emptyHint.SetActive(items.Count == 0);
            RefreshBulkStageButton();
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
            if (emptyHintText == null && emptyHint != null)
                emptyHintText = emptyHint.GetComponentInChildren<TMP_Text>(true);
        }

        private void RefreshLocalization()
        {
            CacheLocalizedLabels();

            if (headerText != null)
                headerText.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.title", "분해", "Dismantle");
            if (dismantleButtonLabel != null)
                dismantleButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.action", "분해", "Dismantle");
            if (resetButtonLabel != null)
                resetButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.reset", "초기화", "Reset");
            if (bulkStageButtonLabel != null)
                bulkStageButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.bulk_stage", "일괄 등록", "Bulk Add");
            if (emptyHintText != null)
                emptyHintText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.dismantle.empty_hint",
                    "분해할 장비를\n드래그하거나\n우클릭하세요.",
                    "Drag or right-click\nequipment to dismantle.");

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
            if (IsOpen) Close();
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
            if (inventory != null) inventory.OnDataChanged -= OnInventoryChanged;
            if (bulkStageButton != null) bulkStageButton.onClick.RemoveListener(StageByRarity);
            if (maxRarityDropdown != null) maxRarityDropdown.onValueChanged.RemoveListener(OnRarityChanged);
        }
    }
}
