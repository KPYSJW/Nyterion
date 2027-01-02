using System;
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
    public class InventoryDismantlePanel : MonoBehaviour, IDropHandler, IScrollHandler
    {
        [Header("분해 보상")]
        [Tooltip("장비 기본 가치 대비 지급할 골드 비율입니다. 0.15는 15%입니다.")]
        [SerializeField, Min(0f)] private float valueRatio = InventoryDataManager.EquipmentRefundRatio;
        [Header("UI 참조")]
        [SerializeField] private Transform slotParent;
        [SerializeField] private DismantleSlotUI slotTemplate;
        [SerializeField] private Button dismantleButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private TMP_Dropdown maxRarityDropdown;
        [SerializeField] private Button bulkStageButton;
        [SerializeField] private TMP_Text expectedGoldText;
        [SerializeField] private GameObject emptyHint;
        [Header("페이지 UI")]
        [SerializeField] private Button previousPageButton;
        [SerializeField] private Button nextPageButton;
        [SerializeField] private TMP_Text pageText;
        [SerializeField, Min(1)] private int slotsPerPage = 15;
        [Header("확정 분해창(B안)")]
        [SerializeField] private bool useWindowDismantleLayout;
        [SerializeField] private TMP_Text dismantleActionLabel;

        private readonly List<DismantleSlotUI> slots = new List<DismantleSlotUI>();
        private readonly HashSet<int> trackedStagedSlotIndices = new HashSet<int>();
        private int currentPage;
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
        public int SlotsPerPage => slotsPerPage;
        public int CurrentPage => currentPage;
        public IReadOnlyList<DismantleSlotUI> Slots => slots;
        public event Action<bool> OnDismantleStateChanged;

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
            inventory.OnDataChanged += OnInventoryChanged;
            currentPage = 0;
            SyncTrackedItems();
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
            currentPage = 0;
            SyncTrackedItems();
            IsOpen = true;
            gameObject.SetActive(true);
            OnDismantleStateChanged?.Invoke(true);
            Refresh();
            audioManager?.RequestUISound(UISoundType.Open);
            TooltipPanel.Instance?.HideTooltip();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            inventory?.ResetDismantle();
            currentPage = 0;
            trackedStagedSlotIndices.Clear();
            gameObject.SetActive(false);
            if (equipmentPanel != null) equipmentPanel.SetActive(equipmentWasActive);
            if (statsPanel != null) statsPanel.SetActive(statsWasActive);
            OnDismantleStateChanged?.Invoke(false);
            audioManager?.RequestUISound(UISoundType.Close);
            TooltipPanel.Instance?.HideTooltip();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!IsOpen || eventData == null || Mathf.Approximately(eventData.scrollDelta.y, 0f)) return;
            ChangePage(eventData.scrollDelta.y > 0f ? -1 : 1);
        }

        public void ChangePage(int direction)
        {
            if (!IsOpen || inventory == null) return;
            int perPage = Mathf.Max(1, slotsPerPage);
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(inventory.GetDismantleItems().Count / (float)perPage));
            int nextPage = Mathf.Clamp(currentPage + direction, 0, pageCount - 1);
            if (nextPage == currentPage) return;
            TooltipPanel.Instance?.HideTooltip();
            currentPage = nextPage;
            Refresh();
        }

        private void ShowPreviousPage() => ChangePage(-1);
        private void ShowNextPage() => ChangePage(1);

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
            bool canStage = false;
            if (inventory != null && maxRarityDropdown != null)
            {
                Rarity maxRarity = (Rarity)maxRarityDropdown.value;
                for (int i = 0; i < inventory.MaxSlotCount; i++)
                {
                    var slot = inventory.GetSlot(i);
                    if (slot.count == 1 && slot.item is EquipmentData equipment &&
                        equipment.rarity >= Rarity.Common && equipment.rarity <= maxRarity)
                    {
                        canStage = true;
                        break;
                    }
                }
            }

            bulkStageButton.interactable = canStage;
            if (useWindowDismantleLayout && bulkStageButtonLabel != null)
            {
                bulkStageButtonLabel.color = canStage
                    ? InventoryWindowLayout.PrimaryTextColor
                    : InventoryWindowLayout.DisabledButtonTextColor;
            }
        }

        private void OnInventoryChanged(InventoryChangeData change) => Refresh();

        private void Refresh()
        {
            if (inventory == null) return;
            var items = inventory.GetDismantleItems();
            int perPage = Mathf.Max(1, slotsPerPage);
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(items.Count / (float)perPage));
            int firstAddedIndex = FindFirstAddedIndex(items);
            if (firstAddedIndex >= 0)
                currentPage = firstAddedIndex / perPage;
            else
                currentPage = Mathf.Clamp(currentPage, 0, pageCount - 1);
            UpdateTrackedItems(items);

            int startIndex = currentPage * perPage;
            int visibleCount = Mathf.Clamp(items.Count - startIndex, 0, perPage);

            if (useWindowDismantleLayout)
            {
                RefreshWindowSlots(items, startIndex, visibleCount, perPage);
            }
            else
            {
                RefreshLegacySlots(items, startIndex, visibleCount);
            }

            long gold = inventory.GetDismantleGold(valueRatio);
            bool hasItems = items.Count > 0;
            bool canDismantle = hasItems && currency != null && currency.IsInitialized &&
                gold <= int.MaxValue - (long)currency.GetGold();
            dismantleButton.interactable = canDismantle;
            resetButton.interactable = hasItems;

            if (useWindowDismantleLayout)
            {
                UpdateWindowDismantleButton(hasItems, canDismantle, gold);
            }
            else if (expectedGoldText != null)
            {
                expectedGoldText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.dismantle.expected_gold",
                    "예상 획득 골드: {0:N0} G",
                    "Expected Gold: {0:N0} G",
                    gold);
            }

            if (emptyHint != null) emptyHint.SetActive(!hasItems);
            UpdatePagination(pageCount);
            RefreshBulkStageButton();
        }

        private void RefreshWindowSlots(
            List<(int slotIndex, EquipmentData item)> items,
            int startIndex,
            int visibleCount,
            int perPage)
        {
            while (slots.Count > perPage)
            {
                var extra = slots[slots.Count - 1];
                slots.RemoveAt(slots.Count - 1);
                extra.gameObject.SetActive(false);
#if UNITY_EDITOR
                if (!Application.isPlaying) { DestroyImmediate(extra.gameObject); continue; }
#endif
                Destroy(extra.gameObject);
            }

            while (slots.Count < perPage)
            {
                DismantleSlotUI slot = Instantiate(slotTemplate, slotParent);
                slot.name = $"DismantleSlot_{slots.Count:00}";
                slot.BindUIAudio(audioManager);
                slot.gameObject.SetActive(true);
                slots.Add(slot);
            }

            bool isEmpty = items.Count == 0;
            for (int i = 0; i < perPage; i++)
            {
                DismantleSlotUI slot = slots[i];
                // 비어 있을 때는 가운데 줄 5칸(5..9)을 숨겨 빈 안내 문구 자리를 비운다.
                bool slotVisible = !isEmpty || i < 5 || i >= 10;
                slot.SetSlotVisible(slotVisible);
                if (i < visibleCount)
                {
                    slot.SetItem(items[startIndex + i].item, 1);
                }
                else
                {
                    slot.ClearSlot();
                }
            }
        }

        private void RefreshLegacySlots(
            List<(int slotIndex, EquipmentData item)> items,
            int startIndex,
            int visibleCount)
        {
            while (slots.Count > visibleCount)
            {
                var slot = slots[slots.Count - 1];
                slots.RemoveAt(slots.Count - 1);
                slot.gameObject.SetActive(false);
#if UNITY_EDITOR
                if (!Application.isPlaying) { DestroyImmediate(slot.gameObject); continue; }
#endif
                Destroy(slot.gameObject);
            }
            for (int i = 0; i < visibleCount; i++)
            {
                if (i >= slots.Count)
                {
                    DismantleSlotUI slot = Instantiate(slotTemplate, slotParent);
                    slot.BindUIAudio(audioManager);
                    slot.gameObject.SetActive(true);
                    slots.Add(slot);
                }
                slots[i].SetItem(items[startIndex + i].item, 1);
            }
        }

        private void UpdateWindowDismantleButton(bool hasItems, bool canDismantle, long gold)
        {
            CacheLocalizedLabels();
            TMP_Text actionLabel = dismantleActionLabel != null ? dismantleActionLabel : dismantleButtonLabel;
            float buttonWidthPx = InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleSalvageSizeDots.x); // 265
            float leftMarginPx = InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleSalvageLabelLeftDots - InventoryWindowLayout.DismantleSalvagePosDots.x); // 25
            float rightMarginPx = InventoryWindowLayout.Dots((InventoryWindowLayout.DismantleSalvagePosDots.x + InventoryWindowLayout.DismantleSalvageSizeDots.x) - InventoryWindowLayout.DismantleSalvageGoldRightDots); // 25
            float centerYPx = -InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleBottomCenterYDots - InventoryWindowLayout.DismantleSalvagePosDots.y); // -37.5
            float innerWidthPx = buttonWidthPx - leftMarginPx - rightMarginPx; // 215 (43 dots)

            if (hasItems)
            {
                if (expectedGoldText != null)
                {
                    expectedGoldText.gameObject.SetActive(true);
                    expectedGoldText.text = $"{gold:N0} G";
                    expectedGoldText.color = canDismantle
                        ? InventoryWindowLayout.GoldTextColor
                        : InventoryWindowLayout.DisabledButtonTextColor;
                    expectedGoldText.alignment = TextAlignmentOptions.Right;
                    expectedGoldText.fontSize = InventoryWindowLayout.SmallFontSize;
                    RectTransform goldRt = expectedGoldText.rectTransform;
                    goldRt.anchorMin = goldRt.anchorMax = new Vector2(0f, 1f);
                    goldRt.pivot = new Vector2(1f, 0.5f);
                    goldRt.anchoredPosition = new Vector2(buttonWidthPx - rightMarginPx, centerYPx);
                    goldRt.sizeDelta = new Vector2(innerWidthPx, 36f);
                }

                if (actionLabel != null)
                {
                    actionLabel.color = canDismantle
                        ? InventoryWindowLayout.SalvageTextColor
                        : InventoryWindowLayout.DisabledButtonTextColor;
                    actionLabel.alignment = TextAlignmentOptions.Left;
                    actionLabel.fontSize = InventoryWindowLayout.SmallFontSize;
                    RectTransform labelRt = actionLabel.rectTransform;
                    labelRt.anchorMin = labelRt.anchorMax = new Vector2(0f, 1f);
                    labelRt.pivot = new Vector2(0f, 0.5f);
                    labelRt.anchoredPosition = new Vector2(leftMarginPx, centerYPx);
                    labelRt.sizeDelta = new Vector2(innerWidthPx, 36f);

                    // 영어 "Dismantle" + 큰 골드처럼 두 문구가 43도트(215px)를 넘으면 겹치지 않게 함께 축소한다.
                    if (expectedGoldText != null)
                    {
                        float labelW = actionLabel.GetPreferredValues(actionLabel.text).x;
                        float goldW = expectedGoldText.GetPreferredValues(expectedGoldText.text).x;
                        const float minGapPx = 8f;
                        if (labelW + goldW + minGapPx > innerWidthPx && (labelW + goldW) > 0.01f)
                        {
                            float ratio = (innerWidthPx - minGapPx) / (labelW + goldW);
                            float fittedSize = Mathf.Max(14f, Mathf.Floor(InventoryWindowLayout.SmallFontSize * ratio));
                            actionLabel.fontSize = fittedSize;
                            expectedGoldText.fontSize = fittedSize;
                        }
                    }
                }
            }
            else
            {
                if (expectedGoldText != null)
                {
                    expectedGoldText.gameObject.SetActive(false);
                }

                if (actionLabel != null)
                {
                    actionLabel.color = InventoryWindowLayout.DisabledButtonTextColor;
                    actionLabel.alignment = TextAlignmentOptions.Center;
                    actionLabel.fontSize = InventoryWindowLayout.SmallFontSize;
                    RectTransform labelRt = actionLabel.rectTransform;
                    labelRt.anchorMin = labelRt.anchorMax = new Vector2(0f, 1f);
                    labelRt.pivot = new Vector2(0.5f, 0.5f);
                    float centerXPx = InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleSalvageCenterXDots - InventoryWindowLayout.DismantleSalvagePosDots.x);
                    labelRt.anchoredPosition = new Vector2(centerXPx, centerYPx);
                    labelRt.sizeDelta = new Vector2(innerWidthPx, 36f);
                }
            }
        }

        private int FindFirstAddedIndex(List<(int slotIndex, EquipmentData item)> items)
        {
            for (int i = 0; i < items.Count; i++)
                if (!trackedStagedSlotIndices.Contains(items[i].slotIndex)) return i;
            return -1;
        }

        private void SyncTrackedItems()
        {
            trackedStagedSlotIndices.Clear();
            if (inventory == null) return;
            UpdateTrackedItems(inventory.GetDismantleItems());
        }

        private void UpdateTrackedItems(List<(int slotIndex, EquipmentData item)> items)
        {
            trackedStagedSlotIndices.Clear();
            for (int i = 0; i < items.Count; i++)
                trackedStagedSlotIndices.Add(items[i].slotIndex);
        }

        private void UpdatePagination(int pageCount)
        {
            if (previousPageButton != null) previousPageButton.interactable = currentPage > 0;
            if (nextPageButton != null) nextPageButton.interactable = currentPage + 1 < pageCount;
            if (pageText != null)
            {
                pageText.text = useWindowDismantleLayout
                    ? $"{currentPage + 1} / {pageCount}"
                    : $"{currentPage + 1}/{pageCount}";
            }
        }

        private void CacheLocalizedLabels()
        {
            if (headerText == null)
            {
                Transform header = transform.Find("Header");
                if (header != null) headerText = header.GetComponent<TMP_Text>();
            }
            if (dismantleActionLabel != null)
            {
                dismantleButtonLabel = dismantleActionLabel;
            }
            else if (dismantleButtonLabel == null && dismantleButton != null)
            {
                Transform labelChild = dismantleButton.transform.Find("Label");
                if (labelChild != null)
                {
                    dismantleButtonLabel = labelChild.GetComponent<TMP_Text>();
                }
                else
                {
                    TMP_Text[] texts = dismantleButton.GetComponentsInChildren<TMP_Text>(true);
                    for (int i = 0; i < texts.Length; i++)
                    {
                        if (texts[i] != expectedGoldText)
                        {
                            dismantleButtonLabel = texts[i];
                            break;
                        }
                    }
                }
            }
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
            if (resetButtonLabel != null && !useWindowDismantleLayout)
                resetButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.reset", "초기화", "Reset");
            if (bulkStageButtonLabel != null)
                bulkStageButtonLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.dismantle.bulk_stage", "일괄 등록", "Bulk Add");
            if (emptyHintText != null)
            {
                emptyHintText.text = useWindowDismantleLayout
                    ? LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.dismantle.empty_hint",
                        "분해할 장비를 끌어다 놓거나\n오른쪽 클릭하세요",
                        "Drag or right-click\nequipment to dismantle.")
                    : LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.dismantle.empty_hint",
                        "분해할 장비를\n드래그하거나\n우클릭하세요.",
                        "Drag or right-click\nequipment to dismantle.");
            }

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

            if (useWindowDismantleLayout && maxRarityDropdown.captionText != null)
            {
                maxRarityDropdown.captionText.color = InventoryWindowLayout.PrimaryTextColor;
                FitDropdownCaption(maxRarityDropdown.captionText);
            }
        }

        private static void FitDropdownCaption(TMP_Text caption)
        {
            // 드롭다운 글자 영역(오른쪽 화살표 제외 약 54도트 = 270px)에 맞춰 영어 긴 문구도 넘치지 않게 한다.
            const float maxCaptionWidthPx = 270f;
            caption.fontSize = InventoryWindowLayout.SmallFontSize;
            float pref = caption.GetPreferredValues(caption.text).x;
            if (pref > maxCaptionWidthPx && pref > 0.01f)
            {
                caption.fontSize = Mathf.Max(16f, Mathf.Floor(InventoryWindowLayout.SmallFontSize * (maxCaptionWidthPx / pref)));
            }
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
            if (dismantleButton != null) dismantleButton.onClick.RemoveListener(Dismantle);
            if (resetButton != null) resetButton.onClick.RemoveListener(ResetItems);
            if (bulkStageButton != null) bulkStageButton.onClick.RemoveListener(StageByRarity);
            if (maxRarityDropdown != null) maxRarityDropdown.onValueChanged.RemoveListener(OnRarityChanged);
            if (previousPageButton != null) previousPageButton.onClick.RemoveListener(ShowPreviousPage);
            if (nextPageButton != null) nextPageButton.onClick.RemoveListener(ShowNextPage);
        }
    }
}
