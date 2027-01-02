using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory.Utils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using TMPro;
using Nytherion.Core.Utils;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Nytherion.UI.Inventory
{
    /// <summary>
    /// 개별 장비 슬롯의 UI를 제어
    /// 아이템 드래그 앤 드롭 장착, 우클릭 해제 등의 상호작용 처리
    /// </summary>
    public class EquipmentSlotUI : BaseSlotUI, IDropHandler
    {
        [SerializeField] private EquipmentSlotType slotType;
        public EquipmentSlotType SlotType => slotType;

        private EquipmentDataManager equipmentDataManager;
        private InventoryDataManager inventoryDataManager;
        private PlayerManager summaryPlayerManager;
        [Header("장착 장비 요약")]
        [SerializeField] private TextMeshProUGUI summaryName;
        [SerializeField] private TextMeshProUGUI summaryStats;
        [SerializeField] private Image summaryNameBackground;

        [Header("Window Layout")]
        [SerializeField] private bool useFixedWindowLayout;
        [SerializeField] private RectTransform windowIconContainer;
        [SerializeField] private TextMeshProUGUI windowNameText;
        [SerializeField] private TextMeshProUGUI windowRarityText;
        [SerializeField] private TMP_FontAsset windowBoldFont;
        [SerializeField] private TMP_FontAsset windowRegularFont;
        [SerializeField] private float windowNameMaxWidthPx = 350f;
        private bool isLocalizationSubscribed;

        [Inject]
        public void Construct(EquipmentDataManager equipmentDataManager, InventoryDataManager inventoryDataManager,
            PlayerManager playerManager = null)
        {
            if (this.equipmentDataManager != null)
            {
                this.equipmentDataManager.OnEquipmentChanged -= HandleEquipmentChanged;
            }
            this.equipmentDataManager = equipmentDataManager;
            this.inventoryDataManager = inventoryDataManager;
            if (summaryPlayerManager != null)
                summaryPlayerManager.OnPlayerStatsChanged -= RefreshEquipmentSummary;
            summaryPlayerManager = playerManager;
            if (isActiveAndEnabled)
            {
                SubscribeAndRefreshEquipment();
            }
        }

        private void Start()
        {
            if (inventoryDataManager == null || equipmentDataManager == null)
            {
                var gameSceneScope = LifetimeScope.Find<GameSceneLifetimeScope>();
                if (gameSceneScope != null)
                {
                    if (inventoryDataManager == null && gameSceneScope.Container.TryResolve<InventoryDataManager>(out var invManager))
                    {
                        inventoryDataManager = invManager;
                    }

                    if (equipmentDataManager == null && gameSceneScope.Container.TryResolve<EquipmentDataManager>(out var equipManager))
                    {
                        equipmentDataManager = equipManager;
                    }
                }
            }

            SubscribeAndRefreshEquipment();
        }

        /// <summary>
        /// 데이터 매니저에서 현재 장착된 장비 정보를 가져와 UI를 초기화
        /// </summary>
        private void InitializeEquipmentState()
        {
            if (equipmentDataManager != null)
            {
                var currentEquipment = equipmentDataManager.GetEquipment(this.slotType);
                base.SetItem(currentEquipment, currentEquipment == null ? 0 : 1);
            }
        }

        public void RefreshFromLoadedData()
        {
            InitializeEquipmentState();
        }

        protected override void Awake()
        {
            base.Awake();
            OnBeginDragEvent += (s, e) => DragDropUIHandler.HandleBeginDragShared(s);
            OnPointerClickEvent += HandlePointerClick;
            OnEndDragEvent += HandleEndDrag;
        }

        protected override void UpdateVisuals(ItemData item, int count)
        {
            if (!useFixedWindowLayout && item != null && count > 0 && iconImage != null && iconImage.transform != transform)
                PixelPerfectItemIcon.Apply(iconImage, transform as RectTransform,
                    item is WeaponData weaponData ? weaponData.inventoryIconScale : 1f, item is WeaponData,
                    item is WeaponData weapon ? weapon.inventoryIconSizeMultiplier : 1f);
            base.UpdateVisuals(item, count);
            RefreshEquipmentSummary();
        }

        // 새 본 화면은 칸 그림을 그리지 않으므로 툴팁에는 등급 칸 그림을 직접 넘긴다.
        public override Sprite CurrentSlotBackgroundSprite => useFixedWindowLayout
            ? (IsEmpty ? defaultSlotSprite : GetRaritySlotSprite(CurrentItem))
            : base.CurrentSlotBackgroundSprite;

        // 장착 그림은 크게 보이지만 끌 때는 보관 칸과 같은 그림·크기로 표시한다.
        public override Vector2? DragIconSize
        {
            get
            {
                if (!useFixedWindowLayout || iconImage == null || iconImage.sprite == null) return null;
                WeaponData weapon = CurrentItem as WeaponData;
                Sprite scaleSource = weapon != null && weapon.icon != null ? weapon.icon : iconImage.sprite;
                Sprite dragSprite = weapon != null ? weapon.StorageIcon : iconImage.sprite;
                if (dragSprite == null) dragSprite = iconImage.sprite;
                Vector2 artSize = FixedScaleItemIcon.GetVisibleRect(scaleSource).size;
                return dragSprite.rect.size *
                    InventoryWindowLayout.GetStorageIconScale(weapon, Mathf.Max(artSize.x, artSize.y));
            }
        }

        protected override void UpdateSlotBackground(ItemData item, bool hasItem)
        {
            if (useFixedWindowLayout)
            {
                // 새 인벤토리 본 화면에서는 장착 칸 테두리·등급 배경을 그리지 않는다.
                return;
            }
            base.UpdateSlotBackground(item, hasItem);
        }

        private void RefreshEquipmentSummary()
        {
            if (useFixedWindowLayout)
            {
                RefreshWindowEquipmentSummary();
                return;
            }

            if (slotType != EquipmentSlotType.Weapon || summaryName == null || summaryStats == null) return;

            if (!(CurrentItem is WeaponData weapon) || CurrentCount <= 0)
            {
                summaryName.text = LocalizationText.GetFallback("무기 미장착", "No weapon equipped");
                summaryName.color = summaryStats.color;
                summaryStats.text = string.Empty;
                if (summaryNameBackground != null) summaryNameBackground.enabled = false;
                return;
            }

            summaryName.text = weapon.itemName;
            summaryName.color = TooltipPanel.GetRarityNameColor(weapon.rarity, summaryStats.color);
            if (summaryNameBackground != null)
            {
                summaryNameBackground.enabled = true;
            }
            float damage = weapon.damage;
            float cooldown = weapon.cooldown;
            float inversionRatio = summaryPlayerManager != null
                ? summaryPlayerManager.GetMaxTraitInversionRatio(weapon.traits)
                : 0f;

            // 툴팁과 동일하게 장비 자체의 보정과 특성 반전 비율을 반영한다.
            if (weapon.statModifiers != null)
                foreach (var modifier in weapon.statModifiers)
                {
                    float value = inversionRatio > 0f && modifier.value < 0f
                        ? modifier.value * (1f - inversionRatio)
                        : modifier.value;
                    if (modifier.stat == StatType.RangedDamage)
                        damage = modifier.isPercentage ? damage * (1f + value) : damage + value;
                    else if (modifier.stat == StatType.RangedSpeed)
                        cooldown = modifier.isPercentage ? cooldown * (1f - value) : cooldown - value;
                }

            string attack = LocalizationText.Get(LocalizationTables.UI, "ui.tooltip.attack",
                "공격력: {0:F1}", "Attack: {0:F1}", Mathf.Max(0f, damage));
            string speed = LocalizationText.Get(LocalizationTables.UI, "ui.tooltip.attack_speed",
                "공격 속도: {0:0.##}", "Attack Speed: {0:0.##}", 1f / Mathf.Max(0.1f, cooldown));
            summaryStats.text = attack + "\n" + speed;
        }

        private void RefreshWindowEquipmentSummary()
        {
            if (slotType != EquipmentSlotType.Weapon) return;

            if (!(CurrentItem is WeaponData weapon) || CurrentCount <= 0)
            {
                if (windowNameText != null)
                {
                    if (windowRegularFont != null) windowNameText.font = windowRegularFont;
                    windowNameText.fontSize = InventoryWindowLayout.SmallFontSize;
                    windowNameText.fontStyle = FontStyles.Normal;
                    windowNameText.enableAutoSizing = false;
                    windowNameText.color = InventoryWindowLayout.SecondaryTextColor;
                    windowNameText.text = LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.inventory.no_weapon",
                        "무기 미장착",
                        "No weapon equipped");
                }
                if (windowRarityText != null)
                {
                    windowRarityText.text = string.Empty;
                }
                return;
            }

            if (windowNameText != null)
            {
                if (windowBoldFont != null) windowNameText.font = windowBoldFont;
                windowNameText.color = InventoryWindowLayout.PrimaryTextColor;
                InventoryWindowLayout.FitStepText(windowNameText, weapon.itemName, windowNameMaxWidthPx, true);
            }

            if (windowRarityText != null)
            {
                if (windowBoldFont != null) windowRarityText.font = windowBoldFont;
                windowRarityText.fontSize = InventoryWindowLayout.SmallFontSize;
                windowRarityText.fontStyle = FontStyles.Normal;
                windowRarityText.enableAutoSizing = false;
                windowRarityText.color = InventoryWindowLayout.GetRarityColor(weapon.rarity);
                windowRarityText.text = InventoryWindowLayout.GetRarityDisplayName(weapon.rarity);
            }
        }

        protected override void ApplyIconLayout()
        {
            if (useFixedWindowLayout)
            {
                if (iconImage != null && iconImage.enabled && iconImage.sprite != null && iconImage.transform != transform)
                {
                    RectTransform container = windowIconContainer != null ? windowIconContainer : transform as RectTransform;
                    float overrideScale = CurrentItem is WeaponData weapon ? weapon.windowIconPixelScale : 0f;
                    FixedScaleItemIcon.Apply(iconImage, container, InventoryWindowLayout.GetEquippedIconScale(overrideScale));
                }
                return;
            }
            // 보관함과 같은 배율, 원본 방향, 픽셀 정렬을 사용한다.
            if (iconImage != null) iconImage.GetComponent<PixelPerfectItemIcon>()?.Refresh();
        }

        protected override void HandleEndDrag(BaseSlotUI slot, PointerEventData eventData)
        {
            base.HandleEndDrag(slot, eventData);

            DragDropUIHandler.HandleEndDragShared(slot, eventData);

            if (iconImage != null)
            {
                iconImage.enabled = !IsEmpty;
            }
        }

        public void OnEnable()
        {
            LocalizationText.LanguageChanged -= RefreshEquipmentSummary;
            LocalizationText.LanguageChanged += RefreshEquipmentSummary;
            if (LocalizationText.IsConfigured && !isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                isLocalizationSubscribed = true;
            }
            SubscribeAndRefreshEquipment();
        }

        private void OnLocaleChanged(Locale _)
        {
            RefreshEquipmentSummary();
        }

        private void SubscribeAndRefreshEquipment()
        {
            if (summaryPlayerManager != null)
            {
                summaryPlayerManager.OnPlayerStatsChanged -= RefreshEquipmentSummary;
                summaryPlayerManager.OnPlayerStatsChanged += RefreshEquipmentSummary;
            }
            if (equipmentDataManager != null)
            {
                // OnEnable 이후 주입되거나 Start에서 참조를 확보해도 구독을 보장한다.
                equipmentDataManager.OnEquipmentChanged -= HandleEquipmentChanged;
                equipmentDataManager.OnEquipmentChanged += HandleEquipmentChanged;
                InitializeEquipmentState();
            }
        }

        public void OnDisable()
        {
            LocalizationText.LanguageChanged -= RefreshEquipmentSummary;
            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }
            if (summaryPlayerManager != null)
                summaryPlayerManager.OnPlayerStatsChanged -= RefreshEquipmentSummary;
            if (equipmentDataManager != null)
            {
                equipmentDataManager.OnEquipmentChanged -= HandleEquipmentChanged;
            }
        }

        /// <summary>
        /// 장비 데이터가 변경되었을 때 UI를 갱신
        /// </summary>
        private void HandleEquipmentChanged(EquipmentSlotType changedSlotType, EquipmentData newItem, EquipmentData oldItem)
        {
            if (changedSlotType == this.slotType)
            {
                base.SetItem(newItem, newItem == null ? 0 : 1);
            }
        }

        /// <summary>
        /// 다른 UI에서 아이템을 이 슬롯으로 드롭했을 때 호출
        /// </summary>
        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            // 드래그 중인 오브젝트가 있는지 확인, 없다면 종료
            if (eventData.pointerDrag == null) return;

            // 드래그해서 가져온 오브젝트가 BaseSlotUI 컴포넌트를 가지고 있는지 확인
            BaseSlotUI sourceBaseSlot = eventData.pointerDrag.GetComponent<BaseSlotUI>();

            // ㄱ가져온게 슬롯 UI가 아니거나 가져온 슬롯이 빈 칸이거나, 자기 자신을 클릭하고 제자리에 그대로 놓을 때 종료
            if (sourceBaseSlot == null || sourceBaseSlot.IsEmpty || sourceBaseSlot == this) return;

            // 아이템이 인벤토리 슬롯에서 왓는지 확인하고 장비 슬롯에 맞는 타입인지 검사
            if (sourceBaseSlot is InventorySlotUI sourceSlot && CanReceiveItem(sourceSlot.CurrentItem))
            {
                DragDropUIHandler.dropHandled = true;
                TryEquipFromInventory(sourceSlot);
            }
        }

        public bool TryEquipFromInventory(InventorySlotUI sourceSlot)
        {
            return sourceSlot != null && equipmentDataManager != null &&
                equipmentDataManager.TryEquipFromInventory(slotType, sourceSlot.SlotIndex, sourceSlot.CurrentItem as EquipmentData);
        }

        public bool TryMoveToInventory(InventorySlotUI targetSlot)
        {
            return targetSlot != null && equipmentDataManager != null &&
                equipmentDataManager.TryUnequipToInventory(slotType, CurrentItem as EquipmentData, targetSlot.SlotIndex);
        }

        /// <summary>
        /// 해당 아이템이 장비 슬롯에 장착 가능한지 검사
        /// </summary>
        /// <param name="item">검사할 아이템 데이터</param>
        /// <returns>장착 가능 여부</returns>
        public override bool CanReceiveItem(ItemData item)
        {
            // 드래그해 온 아이템 데이터가 비어있거나 아이템이 장비 타입이 아닌 경우 종료
            if (item == null || !(item is EquipmentData equipment)) return false;

            switch (equipment.equipmentType)
            {
                case EquipmentType.Weapon:
                    return this.slotType == EquipmentSlotType.Weapon;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 현재 장착된 아이템을 해제하고 인벤토리로 반환
        /// </summary>
        private void HandlePointerClick(BaseSlotUI slot, PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right && !IsEmpty)
            {
                UnequipAndReturnToInventory();
            }
        }

        public void UnequipAndReturnToInventory()
        {
            if (IsEmpty)
            {
                Debug.Log($"{slotType} 슬롯이 비어있어 해제를 취소");
                return;
            }
            if (equipmentDataManager != null &&
                equipmentDataManager.TryUnequipToInventory(slotType, CurrentItem as EquipmentData))
            {
                PlayUISound(UISoundType.Place);
            }
            else
            {
                Debug.LogWarning("[EquipmentSlotUI] 빈 인벤토리 슬롯이 없어 장비 해제를 취소했습니다.");
                PlayUISound(UISoundType.Error);
            }
        }
    }
}
