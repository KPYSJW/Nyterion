using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.UI.Inventory;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using VContainer.Unity;

namespace Nytherion.UI.Components
{
    public class TooltipPanel : MonoBehaviour, IInitializable
    {
        public static TooltipPanel Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private Image itemImage;
        [SerializeField] private Image itemImageBackground;

        [Header("가죽 툴팁(확정 디자인)")]
        [SerializeField] private bool useLeatherLayout;
        [SerializeField] private Image panelBackgroundImage;
        [SerializeField] private TextMeshProUGUI rarityText;
        [SerializeField] private TMP_FontAsset leatherBoldFont;
        [SerializeField] private TMP_FontAsset leatherRegularFont;
        [SerializeField] private Sprite leatherEmptySlotSprite;
        [SerializeField] private Sprite leatherCommonSlotSprite;
        [SerializeField] private Sprite leatherUncommonSlotSprite;
        [SerializeField] private Sprite leatherRareSlotSprite;
        [SerializeField] private Sprite leatherEpicSlotSprite;
        [SerializeField] private Sprite leatherLegendarySlotSprite;
        [SerializeField] private RectTransform leatherBodyRoot;

        private Sprite defaultItemImageBackgroundSprite;
        private Quaternion defaultItemImageRotation;
        private Vector3 defaultItemImageScale;
        private Vector2 defaultItemImageAnchorMin;
        private Vector2 defaultItemImageAnchorMax;
        private Vector2 defaultItemImagePivot;
        private Vector2 defaultItemImageSizeDelta;
        private Vector3 defaultItemImagePosition;
        private Material defaultItemImageMaterial;
        private Color defaultNameTextColor;
        private Image nameTextBackground;
        private Texture2D nameTextBackgroundTexture;
        private Sprite nameTextBackgroundSprite;
        private ItemData currentItem;
        private Sprite currentSlotBackgroundSprite;
        private SkillData currentSkill;
        private int currentSkillLevel;
        private int currentSkillExp;
        private int currentSkillRequiredExp;
        private bool isLocalizationSubscribed;
        private bool isInitialized;

        private readonly List<StatRowVisual> statRowPool = new List<StatRowVisual>();
        private readonly List<Image> dividerPool = new List<Image>();

        private sealed class StatRowVisual
        {
            public GameObject root;
            public RectTransform rect;
            public TextMeshProUGUI label;
            public TextMeshProUGUI value;
        }

        private readonly struct StatRowEntry
        {
            public readonly string label;
            public readonly string value;
            public readonly Color32 valueColor;

            public StatRowEntry(string label, string value, Color32 valueColor)
            {
                this.label = label;
                this.value = value;
                this.valueColor = valueColor;
            }
        }

        private const float NameBackgroundHorizontalPadding = 28f;
        private const float NameBackgroundVerticalPadding = 10f;
        private const int NameBackgroundTextureSize = 32;
        private const float NameBackgroundCornerRadius = 8f;

        private static readonly Color32 DescriptionBaseColor = new Color32(46, 24, 20, 255);
        private const string DescriptionDefaultColorHex = "#2E1814";
        private const string DescriptionCurseColorHex = "#A02A2A";
        private const string DescriptionInvertedColorHex = "#7A2E87";

        public bool UseLeatherLayout => useLeatherLayout;
        public GameObject PanelObject => panel;
        public TextMeshProUGUI NameText => nameText;
        public TextMeshProUGUI RarityText => rarityText;
        public TextMeshProUGUI DescriptionText => descriptionText;
        public Image ItemImage => itemImage;
        public Image ItemImageBackground => itemImageBackground;

        private void Awake()
        {
            Initialize();
        }

        public void Initialize()
        {
            // 비활성 씬 오브젝트도 DI에서 초기화하고, 첫 표시의 Awake에서는 숨기지 않는다.
            if (isInitialized) return;
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            isInitialized = true;
            Instance = this;

            if (itemImageBackground == null && panel != null)
            {
                Transform backgroundTransform = panel.transform.Find("ItemImageBackground");
                if (backgroundTransform != null)
                {
                    itemImageBackground = backgroundTransform.GetComponent<Image>();
                }
            }

            if (itemImageBackground != null)
            {
                defaultItemImageBackgroundSprite = itemImageBackground.sprite;
            }

            if (itemImage != null)
            {
                defaultItemImageRotation = itemImage.rectTransform.localRotation;
                defaultItemImageScale = itemImage.rectTransform.localScale;
                defaultItemImageAnchorMin = itemImage.rectTransform.anchorMin;
                defaultItemImageAnchorMax = itemImage.rectTransform.anchorMax;
                defaultItemImagePivot = itemImage.rectTransform.pivot;
                defaultItemImageSizeDelta = itemImage.rectTransform.sizeDelta;
                defaultItemImagePosition = itemImage.rectTransform.anchoredPosition3D;
                defaultItemImageMaterial = itemImage.material;
            }

            if (nameText != null)
            {
                defaultNameTextColor = nameText.color;
                if (!useLeatherLayout)
                {
                    InitializeNameTextBackground();
                }
            }

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false;
            }

            HideTooltip();
        }

        private void OnEnable()
        {
            LocalizationText.LanguageChanged += OnTemporaryLanguageChanged;

            if (LocalizationText.IsConfigured)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                isLocalizationSubscribed = true;
            }
        }

        private void OnDisable()
        {
            LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }
        }

        private void OnTemporaryLanguageChanged()
        {
            OnLocaleChanged(null);
        }

        private RectTransform rectTransform;
        private Canvas canvas;
        private Vector2 screenSize;

        private void Start()
        {
            rectTransform = GetComponent<RectTransform>();
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            canvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
            Canvas.willRenderCanvases += OnCanvasRender;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Canvas.willRenderCanvases -= OnCanvasRender;

            if (nameTextBackgroundSprite != null)
            {
                Destroy(nameTextBackgroundSprite);
            }

            if (nameTextBackgroundTexture != null)
            {
                Destroy(nameTextBackgroundTexture);
            }
        }

        private void OnCanvasRender()
        {
            if (canvas != null)
            {
                screenSize = canvas.GetComponent<RectTransform>().sizeDelta;
            }
            if (panel != null && panel.activeSelf) ApplyItemIconLayout();
        }

        private void LateUpdate()
        {
            if (panel == null || !panel.activeSelf) return;
            UpdateTooltipPosition(Input.mousePosition);
        }

        public void UpdateTooltipPosition(Vector2 screenPosition)
        {
            if (panel == null) return;
            if (canvas == null)
            {
                Canvas parentCanvas = GetComponentInParent<Canvas>();
                canvas = parentCanvas != null ? parentCanvas.rootCanvas : null;
            }
            if (canvas == null) return;

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            float scale = Mathf.Max(0.001f, canvas.scaleFactor);
            float width = panelRect.rect.width * scale;
            float height = panelRect.rect.height * scale;

            Vector2 pivot = new Vector2(0, 1);
            Vector2 offset = new Vector2(15, -15); // 커서와 겹치지 않게 여유 공간

            // 1. 가로 위치 결정 (오른쪽 넘침 시 왼쪽으로)
            if (screenPosition.x + width + offset.x * scale > Screen.width)
            {
                pivot.x = 1;
                offset.x = -15;
            }

            // 2. 세로 위치 결정 (아래쪽 넘침 시 위쪽으로)
            if (screenPosition.y - height + offset.y * scale < 0)
            {
                pivot.y = 0;
                offset.y = 15;
            }

            // 3. 최종 위치 계산 및 화면 안으로 강제 제한 (Clamping)
            if (panelRect.pivot != pivot) panelRect.pivot = pivot;

            Vector2 finalPos = screenPosition + (offset * scale);

            float minX = pivot.x * width;
            float maxX = Screen.width - (1f - pivot.x) * width;
            finalPos.x = minX <= maxX ? Mathf.Clamp(finalPos.x, minX, maxX) : minX;

            float minY = pivot.y * height;
            float maxY = Screen.height - (1f - pivot.y) * height;
            finalPos.y = minY <= maxY ? Mathf.Clamp(finalPos.y, minY, maxY) : maxY;

            panelRect.position = finalPos;
        }

        public void ShowTooltip(ItemData item, Sprite slotBackgroundSprite = null)
        {
            if (item == null || panel == null)
                return;

            currentItem = item;
            currentSlotBackgroundSprite = slotBackgroundSprite;
            currentSkill = null;

            if (useLeatherLayout)
            {
                ShowLeatherItemTooltip(item, slotBackgroundSprite);
                return;
            }

            ShowLegacyItemTooltip(item, slotBackgroundSprite);
        }

        private void ShowLeatherItemTooltip(ItemData item, Sprite slotBackgroundSprite)
        {
            Rarity rarity = item is EquipmentData eq ? eq.rarity : Rarity.Common;

            // 등급 칸 배경: 가죽 등급 칸 우선, 없으면 전달된 스프라이트/기본값
            if (itemImageBackground != null)
            {
                Sprite leatherSlot = GetLeatherSlotSprite(item, rarity);
                itemImageBackground.sprite = leatherSlot != null
                    ? leatherSlot
                    : (slotBackgroundSprite != null ? slotBackgroundSprite : defaultItemImageBackgroundSprite);
                itemImageBackground.type = Image.Type.Simple;
                itemImageBackground.color = Color.white;
            }

            // 아이콘
            if (itemImage != null)
            {
                Sprite displayIcon = item is WeaponData tooltipWeapon ? tooltipWeapon.StorageIcon : item.icon;
                if (displayIcon != null)
                {
                    itemImage.sprite = displayIcon;
                    itemImage.preserveAspect = true;
                    itemImage.gameObject.SetActive(true);
                }
                else
                {
                    itemImage.gameObject.SetActive(false);
                }
            }

            // 이름 (43, 21 도트, 36px -> 24px -> 말줄임, #fff1da)
            float textAreaWidthPx = InventoryWindowLayout.Dots(
                InventoryWindowLayout.TooltipWidthDots - InventoryWindowLayout.TooltipTextLeftDots - InventoryWindowLayout.TooltipPaddingXDots);
            if (nameText != null)
            {
                if (leatherBoldFont != null) nameText.font = leatherBoldFont;
                nameText.color = InventoryWindowLayout.PrimaryTextColor;
                nameText.alignment = TextAlignmentOptions.Left;
                InventoryWindowLayout.FitStepText(nameText, item.itemName, textAreaWidthPx, allow36: true);
            }

            // 등급 (43, 32 도트, 24px 등급 색)
            if (rarityText != null)
            {
                if (leatherBoldFont != null) rarityText.font = leatherBoldFont;
                rarityText.fontSize = InventoryWindowLayout.SmallFontSize;
                rarityText.fontStyle = FontStyles.Normal;
                rarityText.alignment = TextAlignmentOptions.Left;
                rarityText.color = InventoryWindowLayout.GetRarityColor(rarity);
                rarityText.text = InventoryWindowLayout.GetRarityDisplayName(rarity);
                rarityText.gameObject.SetActive(true);
            }

            var primaryStats = new List<StatRowEntry>();
            var extraStats = new List<StatRowEntry>();

            if (item is EquipmentData equipData)
            {
                PlayerManager playerManager = FindObjectOfType<PlayerManager>();
                float inversionRatio = playerManager != null
                    ? playerManager.GetMaxTraitInversionRatio(equipData.traits)
                    : 0f;

                if (equipData is WeaponData weaponData)
                {
                    float finalDamage = weaponData.damage;
                    float finalCooldown = weaponData.cooldown;

                    if (equipData.statModifiers != null)
                    {
                        foreach (var mod in equipData.statModifiers)
                        {
                            float modValue = mod.value;
                            if (inversionRatio > 0f && modValue < 0f)
                            {
                                modValue *= (1f - inversionRatio);
                            }

                            if (mod.stat == StatType.RangedDamage)
                            {
                                if (!mod.isPercentage) finalDamage += modValue;
                                else finalDamage *= (1f + modValue);
                            }
                            else if (mod.stat == StatType.RangedSpeed)
                            {
                                if (!mod.isPercentage) finalCooldown -= modValue;
                                else finalCooldown *= (1f - modValue);
                            }
                        }
                    }

                    finalDamage = Mathf.Max(0f, finalDamage);
                    finalCooldown = Mathf.Max(0.1f, finalCooldown);
                    float attacksPerSecond = 1f / finalCooldown;

                    primaryStats.Add(new StatRowEntry(
                        InventoryWindowLayout.GetStatTypeDisplayName(StatType.RangedDamage),
                        $"{finalDamage:F1}",
                        InventoryWindowLayout.PrimaryTextColor));
                    primaryStats.Add(new StatRowEntry(
                        InventoryWindowLayout.GetStatTypeDisplayName(StatType.RangedSpeed),
                        $"{attacksPerSecond:0.##}",
                        InventoryWindowLayout.PrimaryTextColor));
                }

                if (equipData.statModifiers != null && equipData.statModifiers.Count > 0)
                {
                    foreach (var mod in equipData.statModifiers)
                    {
                        if (mod.stat.IsRetired()) continue;
                        float displayValue = mod.value;
                        bool inverted = false;

                        if (inversionRatio > 0f && displayValue < 0f)
                        {
                            displayValue *= (1f - inversionRatio);
                            inverted = true;
                        }

                        string sign = displayValue > 0f ? "+" : string.Empty;
                        string percent = mod.isPercentage ? "%" : string.Empty;
                        string valueStr = $"{sign}{displayValue:0.##}{percent}";
                        if (inverted)
                        {
                            string invertedText = LocalizationText.Get(
                                LocalizationTables.UI,
                                "ui.tooltip.inverted",
                                "반전됨!",
                                "Inverted!");
                            valueStr = $"{valueStr} ({invertedText})";
                        }

                        Color32 valueColor = inverted
                            ? InventoryWindowLayout.TooltipInvertedStatColor
                            : (displayValue < 0f
                                ? InventoryWindowLayout.TooltipNegativeStatColor
                                : InventoryWindowLayout.PrimaryTextColor);

                        extraStats.Add(new StatRowEntry(
                            InventoryWindowLayout.GetStatTypeDisplayName(mod.stat),
                            valueStr,
                            valueColor));
                    }
                }
            }

            panel.SetActive(true);
            LayoutLeatherBody(primaryStats, item.description, extraStats);
            ApplyItemIconLayout();
            UpdateTooltipPosition(Input.mousePosition);
        }

        private void ShowLegacyItemTooltip(ItemData item, Sprite slotBackgroundSprite)
        {
            SetItemImageBackground(slotBackgroundSprite);
            SetItemNameColor(item);

            string finalDesc = item.description;

            if (item is EquipmentData equipData)
            {
                var playerManager = FindObjectOfType<PlayerManager>();
                float inversionRatio = playerManager != null
                    ? playerManager.GetMaxTraitInversionRatio(equipData.traits)
                    : 0f;

                if (equipData is WeaponData weaponData)
                {
                    float finalDamage = weaponData.damage;
                    float finalCooldown = weaponData.cooldown;

                    if (equipData.statModifiers != null)
                    {
                        foreach (var mod in equipData.statModifiers)
                        {
                            float modValue = mod.value;
                            if (inversionRatio > 0f && modValue < 0f)
                            {
                                modValue = modValue * (1f - inversionRatio);
                            }

                            if (mod.stat == StatType.RangedDamage)
                            {
                                if (!mod.isPercentage) finalDamage += modValue;
                                else finalDamage *= (1 + modValue);
                            }
                            else if (mod.stat == StatType.RangedSpeed)
                            {
                                if (!mod.isPercentage) finalCooldown -= modValue;
                                else finalCooldown *= (1 - modValue);
                            }
                        }
                    }

                    finalDamage = Mathf.Max(0, finalDamage);
                    finalCooldown = Mathf.Max(0.1f, finalCooldown);
                    float attacksPerSecond = 1f / finalCooldown;

                    string attackText = LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.tooltip.attack",
                        "공격력: {0:F1}",
                        "Attack: {0:F1}",
                        finalDamage);
                    string attackSpeedText = LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.tooltip.attack_speed",
                        "공격 속도: {0:0.##}",
                        "Attack Speed: {0:0.##}",
                        attacksPerSecond);
                    string weaponStats = $"<color={DescriptionDefaultColorHex}>{attackText} / {attackSpeedText}</color>\n\n";

                    finalDesc = weaponStats + finalDesc;
                }

                if (equipData.statModifiers != null && equipData.statModifiers.Count > 0)
                {
                    string additionalStats = LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.tooltip.additional_stats",
                        "추가 능력치",
                        "Additional Stats");
                    finalDesc += $"\n\n<color={DescriptionDefaultColorHex}><{additionalStats}></color>";
                    foreach (var mod in equipData.statModifiers)
                    {
                        if (mod.stat.IsRetired()) continue;
                        float displayValue = mod.value;
                        bool inverted = false;

                        if (inversionRatio > 0f && displayValue < 0f)
                        {
                            displayValue = displayValue * (1f - inversionRatio);
                            inverted = true;
                        }

                        string sign = displayValue > 0 ? "+" : "";
                        string percent = mod.isPercentage ? "%" : "";
                        string color = displayValue > 0 ? DescriptionDefaultColorHex : DescriptionCurseColorHex;
                        if (inverted) color = DescriptionInvertedColorHex;

                        string statName = InventoryWindowLayout.GetStatTypeDisplayName(mod.stat);
                        finalDesc += $"\n<color={color}>{statName} {sign}{displayValue}{percent}</color>";
                        if (inverted)
                        {
                            string invertedText = LocalizationText.Get(
                                LocalizationTables.UI,
                                "ui.tooltip.inverted",
                                "반전됨!",
                                "Inverted!");
                            finalDesc += $" <color={DescriptionInvertedColorHex}>({invertedText})</color>";
                        }
                    }
                }
            }

            SetContent(item.itemName, finalDesc);
            ShowNameTextBackground();

            if (itemImage != null)
            {
                Sprite displayIcon = item is WeaponData legacyWeapon ? legacyWeapon.StorageIcon : item.icon;
                if (displayIcon != null)
                {
                    itemImage.sprite = displayIcon;
                    itemImage.preserveAspect = true;
                    itemImage.gameObject.SetActive(true);
                }
                else
                {
                    itemImage.gameObject.SetActive(false);
                }
            }

            panel.SetActive(true);
            ApplyItemIconLayout();
        }

        public void ShowTooltip(SkillData skill, int level = 1, int currentExp = 0, int requiredExp = 1)
        {
            if (skill == null || panel == null)
                return;

            currentItem = null;
            currentSkill = skill;
            currentSkillLevel = level;
            currentSkillExp = currentExp;
            currentSkillRequiredExp = requiredExp;

            if (useLeatherLayout)
            {
                ShowLeatherSkillTooltip(skill, level, currentExp, requiredExp);
                return;
            }

            SetItemImageBackground(null);
            ResetNameTextColor();

            string skillStats = LocalizationText.Get(
                LocalizationTables.UI,
                "ui.tooltip.skill_stats",
                "Lv.{0} / 경험치 {1}/{2}\n피해 {3} / 쿨타임 {4}초 / 사거리 {5}\n\n{6}",
                "Lv.{0} / EXP {1}/{2}\nDamage {3} / Cooldown {4}s / Range {5}\n\n{6}",
                level,
                currentExp,
                requiredExp,
                skill.damage,
                skill.coolDown,
                skill.range,
                skill.Description);

            SetContent(skill.DisplayName, skillStats);

            if (itemImage != null)
            {
                if (skill.icon != null)
                {
                    itemImage.sprite = skill.icon;
                    itemImage.preserveAspect = true;
                    itemImage.gameObject.SetActive(true);
                }
                else
                {
                    itemImage.gameObject.SetActive(false);
                }
            }

            panel.SetActive(true);
            ApplyItemIconLayout();
        }

        private void ShowLeatherSkillTooltip(SkillData skill, int level, int currentExp, int requiredExp)
        {
            if (itemImageBackground != null)
            {
                itemImageBackground.sprite = leatherEmptySlotSprite != null
                    ? leatherEmptySlotSprite
                    : defaultItemImageBackgroundSprite;
                itemImageBackground.type = Image.Type.Simple;
                itemImageBackground.color = Color.white;
            }

            if (itemImage != null)
            {
                if (skill.icon != null)
                {
                    itemImage.sprite = skill.icon;
                    itemImage.preserveAspect = true;
                    itemImage.gameObject.SetActive(true);
                }
                else
                {
                    itemImage.gameObject.SetActive(false);
                }
            }

            float textAreaWidthPx = InventoryWindowLayout.Dots(
                InventoryWindowLayout.TooltipWidthDots - InventoryWindowLayout.TooltipTextLeftDots - InventoryWindowLayout.TooltipPaddingXDots);
            if (nameText != null)
            {
                if (leatherBoldFont != null) nameText.font = leatherBoldFont;
                nameText.color = InventoryWindowLayout.PrimaryTextColor;
                nameText.alignment = TextAlignmentOptions.Left;
                InventoryWindowLayout.FitStepText(nameText, skill.DisplayName, textAreaWidthPx, allow36: true);
            }

            if (rarityText != null)
            {
                if (leatherRegularFont != null) rarityText.font = leatherRegularFont;
                rarityText.fontSize = InventoryWindowLayout.SmallFontSize;
                rarityText.fontStyle = FontStyles.Normal;
                rarityText.alignment = TextAlignmentOptions.Left;
                rarityText.color = InventoryWindowLayout.SecondaryTextColor;
                rarityText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.tooltip.skill_level",
                    "Lv.{0} ({1}/{2})",
                    "Lv.{0} ({1}/{2})",
                    level,
                    currentExp,
                    requiredExp);
                rarityText.gameObject.SetActive(true);
            }

            var stats = new List<StatRowEntry>
            {
                new StatRowEntry(
                    LocalizationText.Get(LocalizationTables.UI, "ui.tooltip.damage", "피해", "Damage"),
                    $"{skill.damage:0.##}",
                    InventoryWindowLayout.PrimaryTextColor),
                new StatRowEntry(
                    LocalizationText.Get(LocalizationTables.UI, "ui.tooltip.cooldown", "쿨타임", "Cooldown"),
                    LocalizationText.Get(LocalizationTables.UI, "ui.tooltip.seconds", "{0:0.##}초", "{0:0.##}s", skill.coolDown),
                    InventoryWindowLayout.PrimaryTextColor),
                new StatRowEntry(
                    LocalizationText.Get(LocalizationTables.UI, "ui.tooltip.range", "사거리", "Range"),
                    $"{skill.range:0.##}",
                    InventoryWindowLayout.PrimaryTextColor)
            };

            panel.SetActive(true);
            LayoutLeatherBody(stats, skill.Description, null);
            ApplyItemIconLayout();
            UpdateTooltipPosition(Input.mousePosition);
        }

        private void LayoutLeatherBody(
            List<StatRowEntry> primaryStats,
            string description,
            List<StatRowEntry> extraStats)
        {
            if (panel == null) return;
            EnsureLeatherBodyRoot();

            int usedRows = 0;
            int usedDividers = 0;

            float widthDots = InventoryWindowLayout.TooltipWidthDots; // 112
            float padXDots = InventoryWindowLayout.TooltipPaddingXDots; // 14
            float contentWidthPx = InventoryWindowLayout.Dots(widthDots - padXDots * 2f); // 420
            float leftPx = InventoryWindowLayout.Dots(padXDots); // 70

            bool hasPrimary = primaryStats != null && primaryStats.Count > 0;
            bool hasDesc = !string.IsNullOrWhiteSpace(description);
            bool hasExtra = extraStats != null && extraStats.Count > 0;

            // 상단 구분선: y = 42도트
            PlaceDivider(ref usedDividers, InventoryWindowLayout.TooltipHeaderRuleYDots, leftPx, contentWidthPx);

            float cursorDots = InventoryWindowLayout.TooltipFirstStatCenterYDots; // 49.5

            if (hasPrimary)
            {
                for (int i = 0; i < primaryStats.Count; i++)
                {
                    PlaceStatRow(ref usedRows, primaryStats[i], cursorDots, leftPx, contentWidthPx);
                    cursorDots += InventoryWindowLayout.TooltipStatStepDots; // +9
                }
            }

            if (hasDesc)
            {
                if (hasPrimary)
                {
                    PlaceDivider(ref usedDividers, Mathf.Round(cursorDots - 3f), leftPx, contentWidthPx);
                    cursorDots += 5f;
                }

                if (descriptionText != null)
                {
                    descriptionText.gameObject.SetActive(true);
                    if (leatherRegularFont != null) descriptionText.font = leatherRegularFont;
                    descriptionText.fontSize = InventoryWindowLayout.SmallFontSize;
                    descriptionText.fontStyle = FontStyles.Normal;
                    descriptionText.color = InventoryWindowLayout.TooltipDescriptionColor;
                    descriptionText.alignment = TextAlignmentOptions.TopLeft;
                    descriptionText.enableWordWrapping = true;
                    descriptionText.overflowMode = TextOverflowModes.Overflow;
                    // 줄 간격 8도트(40px)에 맞춰 기본 24px 행간에 여백을 더한다.
                    descriptionText.lineSpacing = 12f;
                    descriptionText.text = description.Trim();

                    RectTransform descRt = descriptionText.rectTransform;
                    descRt.anchorMin = descRt.anchorMax = new Vector2(0f, 1f);
                    descRt.pivot = new Vector2(0f, 1f);
                    descRt.sizeDelta = new Vector2(contentWidthPx, 1000f);
                    // 첫 줄 중심이 cursorDots에 오도록 상단에서 3도트 위로 맞춘다.
                    float descTopDots = cursorDots - 3f;
                    descRt.anchoredPosition = new Vector2(leftPx, -InventoryWindowLayout.Dots(descTopDots));

                    descriptionText.ForceMeshUpdate(true, true);
                    int lineCount = Mathf.Max(1, descriptionText.textInfo.lineCount);
                    float measuredHeightPx = Mathf.Max(
                        lineCount * InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipDescLineStepDots),
                        descriptionText.preferredHeight);
                    descRt.sizeDelta = new Vector2(contentWidthPx, Mathf.Ceil(measuredHeightPx));

                    cursorDots = descTopDots + measuredHeightPx / InventoryWindowLayout.DotToPx + 3f;
                }
            }
            else if (descriptionText != null)
            {
                descriptionText.gameObject.SetActive(false);
            }

            if (hasExtra)
            {
                if (hasPrimary || hasDesc)
                {
                    float ruleOffset = hasDesc ? 2f : 3f;
                    float advance = hasDesc ? 6f : 5f;
                    PlaceDivider(ref usedDividers, Mathf.Round(cursorDots - ruleOffset), leftPx, contentWidthPx);
                    cursorDots += advance;
                }

                for (int i = 0; i < extraStats.Count; i++)
                {
                    PlaceStatRow(ref usedRows, extraStats[i], cursorDots, leftPx, contentWidthPx);
                    cursorDots += InventoryWindowLayout.TooltipStatStepDots;
                }
            }

            // 사용하지 않은 풀 오브젝트 비활성화
            for (int i = usedRows; i < statRowPool.Count; i++)
            {
                if (statRowPool[i].root != null) statRowPool[i].root.SetActive(false);
            }
            for (int i = usedDividers; i < dividerPool.Count; i++)
            {
                if (dividerPool[i] != null) dividerPool[i].gameObject.SetActive(false);
            }

            // 높이: 마지막 내용 기준 아래 여백 포함, 도트 단위(5px)로 올림 (최소 60도트 = 300px, 9조각 테두리 24+24+12 확보)
            float contentEndDots = (hasPrimary || hasDesc || hasExtra)
                ? (cursorDots - 3f + InventoryWindowLayout.TooltipBottomPaddingDots)
                : (InventoryWindowLayout.TooltipHeaderRuleYDots + InventoryWindowLayout.TooltipBottomPaddingDots);
            float totalDots = Mathf.Max(60f, Mathf.Ceil(contentEndDots));

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.sizeDelta = new Vector2(
                InventoryWindowLayout.Dots(widthDots),
                InventoryWindowLayout.Dots(totalDots));
        }

        private void EnsureLeatherBodyRoot()
        {
            if (leatherBodyRoot != null) return;
            Transform existing = panel.transform.Find("LeatherBodyRoot");
            if (existing != null)
            {
                leatherBodyRoot = existing as RectTransform;
                return;
            }
            GameObject go = new GameObject("LeatherBodyRoot", typeof(RectTransform));
            go.layer = panel.layer;
            leatherBodyRoot = go.GetComponent<RectTransform>();
            leatherBodyRoot.SetParent(panel.transform, false);
            leatherBodyRoot.anchorMin = Vector2.zero;
            leatherBodyRoot.anchorMax = Vector2.one;
            leatherBodyRoot.offsetMin = Vector2.zero;
            leatherBodyRoot.offsetMax = Vector2.zero;
            leatherBodyRoot.localScale = Vector3.one;
        }

        private void PlaceDivider(ref int usedDividers, float yDots, float leftPx, float widthPx)
        {
            Image divider;
            if (usedDividers < dividerPool.Count && dividerPool[usedDividers] != null)
            {
                divider = dividerPool[usedDividers];
            }
            else
            {
                GameObject go = new GameObject($"Divider_{usedDividers}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = panel.layer;
                go.transform.SetParent(leatherBodyRoot, false);
                divider = go.GetComponent<Image>();
                divider.color = InventoryWindowLayout.TooltipRuleColor;
                divider.raycastTarget = false;
                if (usedDividers < dividerPool.Count) dividerPool[usedDividers] = divider;
                else dividerPool.Add(divider);
            }

            divider.gameObject.SetActive(true);
            RectTransform rt = divider.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(leftPx, -InventoryWindowLayout.Dots(yDots));
            rt.sizeDelta = new Vector2(widthPx, InventoryWindowLayout.DotToPx);
            rt.localScale = Vector3.one;
            usedDividers++;
        }

        private void PlaceStatRow(ref int usedRows, StatRowEntry entry, float centerYDots, float leftPx, float widthPx)
        {
            StatRowVisual row;
            if (usedRows < statRowPool.Count && statRowPool[usedRows].root != null)
            {
                row = statRowPool[usedRows];
            }
            else
            {
                GameObject rowGo = new GameObject($"StatRow_{usedRows}", typeof(RectTransform));
                rowGo.layer = panel.layer;
                RectTransform rowRt = rowGo.GetComponent<RectTransform>();
                rowRt.SetParent(leatherBodyRoot, false);
                rowRt.localScale = Vector3.one;

                TextMeshProUGUI lbl = CreatePoolLabel(rowRt, "Label", leatherRegularFont, TextAlignmentOptions.Left);
                TextMeshProUGUI val = CreatePoolLabel(rowRt, "Value", leatherBoldFont, TextAlignmentOptions.Right);

                row = new StatRowVisual { root = rowGo, rect = rowRt, label = lbl, value = val };
                if (usedRows < statRowPool.Count) statRowPool[usedRows] = row;
                else statRowPool.Add(row);
            }

            row.root.SetActive(true);
            row.rect.anchorMin = row.rect.anchorMax = new Vector2(0f, 1f);
            row.rect.pivot = new Vector2(0f, 0.5f);
            row.rect.anchoredPosition = new Vector2(leftPx, -InventoryWindowLayout.Dots(centerYDots));
            row.rect.sizeDelta = new Vector2(widthPx, 36f);

            if (leatherRegularFont != null) row.label.font = leatherRegularFont;
            row.label.fontSize = InventoryWindowLayout.SmallFontSize;
            row.label.color = InventoryWindowLayout.SecondaryTextColor;
            row.label.text = entry.label;

            if (leatherBoldFont != null) row.value.font = leatherBoldFont;
            row.value.fontSize = InventoryWindowLayout.SmallFontSize;
            row.value.color = entry.valueColor;
            row.value.text = entry.value;

            usedRows++;
        }

        private TextMeshProUGUI CreatePoolLabel(RectTransform parent, string objName, TMP_FontAsset font, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(objName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = panel.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = InventoryWindowLayout.SmallFontSize;
            tmp.fontStyle = FontStyles.Normal;
            tmp.alignment = alignment;
            tmp.enableAutoSizing = false;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Sprite GetLeatherSlotSprite(ItemData item, Rarity rarity)
        {
            if (!(item is EquipmentData))
            {
                return leatherCommonSlotSprite != null ? leatherCommonSlotSprite : leatherEmptySlotSprite;
            }

            return rarity switch
            {
                Rarity.Common => leatherCommonSlotSprite,
                Rarity.Uncommon => leatherUncommonSlotSprite,
                Rarity.Rare => leatherRareSlotSprite,
                Rarity.Epic => leatherEpicSlotSprite,
                Rarity.Legendary => leatherLegendarySlotSprite,
                _ => leatherEmptySlotSprite
            };
        }

        private void ApplyItemIconLayout()
        {
            if (itemImage == null || !itemImage.gameObject.activeSelf) return;

            if (currentItem is WeaponData weaponData)
            {
                // 무기 툴팁은 보관함과 같은 배율 규칙(무기별 예외 포함)으로 가운데 배치한다.
                PixelPerfectItemIcon pixelPerfect = itemImage.GetComponent<PixelPerfectItemIcon>();
                if (pixelPerfect != null) pixelPerfect.enabled = false;

                RectTransform slotRect = itemImageBackground != null
                    ? itemImageBackground.rectTransform
                    : itemImage.rectTransform.parent as RectTransform;
                if (slotRect != null && itemImage.sprite != null)
                {
                    // 배율은 원래 아이콘의 보이는 긴 쪽으로 계산한 뒤 보관함 전용 그림에 적용해 무기 몸통 크기를 유지한다.
                    Sprite scaleSource = weaponData.icon != null ? weaponData.icon : itemImage.sprite;
                    Vector2 artSize = FixedScaleItemIcon.GetVisibleRect(scaleSource).size;
                    float scale = InventoryWindowLayout.GetStorageIconScale(weaponData, Mathf.Max(artSize.x, artSize.y));
                    FixedScaleItemIcon.Apply(itemImage, slotRect, scale);
                }
            }
            else if (useLeatherLayout && itemImage.sprite != null)
            {
                // 가죽 툴팁의 비무기 아이템·스킬 아이콘도 24도트(120px) 칸 안 여백(100px)을 넘지 않게 맞춘다.
                PixelPerfectItemIcon pixelPerfect = itemImage.GetComponent<PixelPerfectItemIcon>();
                if (pixelPerfect != null) pixelPerfect.enabled = false;

                RectTransform slotRect = itemImageBackground != null
                    ? itemImageBackground.rectTransform
                    : itemImage.rectTransform.parent as RectTransform;
                if (slotRect != null)
                {
                    Vector2 artSize = FixedScaleItemIcon.GetVisibleRect(itemImage.sprite).size;
                    float longest = Mathf.Max(artSize.x, artSize.y);
                    float scale = InventoryWindowLayout.GetStorageIconScale(longest);
                    FixedScaleItemIcon.Apply(itemImage, slotRect, scale, InventoryWindowLayout.StorageInnerBoxPx);
                }
            }
            else
            {
                // 다른 아이템·스킬·진척도에는 무기 전용 정렬을 중지하고 원래 영역과 재질을 복구한다.
                PixelPerfectItemIcon layout = itemImage.GetComponent<PixelPerfectItemIcon>();
                if (layout != null) layout.enabled = false;
                FixedScaleItemIcon fixedLayout = itemImage.GetComponent<FixedScaleItemIcon>();
                if (fixedLayout != null) fixedLayout.enabled = false;
                itemImage.material = defaultItemImageMaterial;
                RectTransform iconRect = itemImage.rectTransform;
                iconRect.anchorMin = defaultItemImageAnchorMin;
                iconRect.anchorMax = defaultItemImageAnchorMax;
                iconRect.pivot = defaultItemImagePivot;
                iconRect.sizeDelta = defaultItemImageSizeDelta;
                iconRect.anchoredPosition3D = defaultItemImagePosition;
                iconRect.localRotation = defaultItemImageRotation;
                iconRect.localScale = defaultItemImageScale;
            }
        }

        public void HideTooltip()
        {
            currentItem = null;
            currentSkill = null;
            if (panel != null)
            {
                panel.SetActive(false);
            }
            SetItemImageBackground(null);
            ResetNameTextColor();
            if (itemImage != null)
            {
                itemImage.gameObject.SetActive(false);
            }
        }

        private void OnLocaleChanged(Locale _)
        {
            if (panel == null || !panel.activeSelf)
            {
                return;
            }

            if (currentItem != null)
            {
                ShowTooltip(currentItem, currentSlotBackgroundSprite);
            }
            else if (currentSkill != null)
            {
                ShowTooltip(currentSkill, currentSkillLevel, currentSkillExp, currentSkillRequiredExp);
            }
        }

        private void SetItemImageBackground(Sprite backgroundSprite)
        {
            if (itemImageBackground != null)
            {
                itemImageBackground.sprite = backgroundSprite != null
                    ? backgroundSprite
                    : defaultItemImageBackgroundSprite;
            }
        }

        private void SetItemNameColor(ItemData item)
        {
            if (nameText == null)
            {
                return;
            }

            Rarity rarity = item is EquipmentData equipmentData
                ? equipmentData.rarity
                : Rarity.Common;

            nameText.color = GetRarityNameColor(rarity, defaultNameTextColor);

            if (nameTextBackground != null)
            {
                nameTextBackground.color = GetItemNameBackgroundColor(rarity);
            }
        }

        public static Color GetRarityNameColor(Rarity rarity, Color fallbackColor)
        {
            return rarity switch
            {
                Rarity.Common => new Color32(170, 170, 170, 255),
                Rarity.Uncommon => new Color32(39, 232, 106, 255),
                Rarity.Rare => new Color32(21, 154, 232, 255),
                Rarity.Epic => new Color32(181, 65, 238, 255),
                Rarity.Legendary => new Color32(255, 196, 0, 255),
                _ => fallbackColor
            };
        }

        private void ResetNameTextColor()
        {
            if (nameText != null && !useLeatherLayout)
            {
                nameText.color = defaultNameTextColor;
            }

            if (nameTextBackground != null)
            {
                nameTextBackground.gameObject.SetActive(false);
            }
        }

        private void InitializeNameTextBackground()
        {
            Transform parent = nameText.transform.parent;
            if (parent == null)
            {
                return;
            }

            Transform existingBackground = parent.Find("ItemNameTextBackground");
            if (existingBackground != null)
            {
                nameTextBackground = existingBackground.GetComponent<Image>();
            }

            if (nameTextBackground == null)
            {
                GameObject backgroundObject = new GameObject(
                    "ItemNameTextBackground",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));

                backgroundObject.layer = nameText.gameObject.layer;
                backgroundObject.transform.SetParent(parent, false);
                backgroundObject.transform.SetSiblingIndex(nameText.transform.GetSiblingIndex());
                nameTextBackground = backgroundObject.GetComponent<Image>();
            }

            nameTextBackgroundSprite = CreateRoundedBackgroundSprite();
            nameTextBackground.sprite = nameTextBackgroundSprite;
            nameTextBackground.type = Image.Type.Sliced;
            nameTextBackground.raycastTarget = false;
            nameTextBackground.gameObject.SetActive(false);
        }

        private Sprite CreateRoundedBackgroundSprite()
        {
            nameTextBackgroundTexture = new Texture2D(
                NameBackgroundTextureSize,
                NameBackgroundTextureSize,
                TextureFormat.RGBA32,
                false)
            {
                name = "RuntimeTooltipNameBackground",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[NameBackgroundTextureSize * NameBackgroundTextureSize];
            float halfSize = NameBackgroundTextureSize * 0.5f;
            Vector2 boxSize = new Vector2(halfSize, halfSize);

            for (int y = 0; y < NameBackgroundTextureSize; y++)
            {
                for (int x = 0; x < NameBackgroundTextureSize; x++)
                {
                    Vector2 point = new Vector2(x + 0.5f - halfSize, y + 0.5f - halfSize);
                    Vector2 distanceToEdge = new Vector2(
                        Mathf.Abs(point.x),
                        Mathf.Abs(point.y)) - boxSize + Vector2.one * NameBackgroundCornerRadius;

                    Vector2 outsideDistance = new Vector2(
                        Mathf.Max(distanceToEdge.x, 0f),
                        Mathf.Max(distanceToEdge.y, 0f));
                    float signedDistance = outsideDistance.magnitude
                        + Mathf.Min(Mathf.Max(distanceToEdge.x, distanceToEdge.y), 0f)
                        - NameBackgroundCornerRadius;
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - signedDistance) * 255f);

                    pixels[y * NameBackgroundTextureSize + x] = new Color32(255, 255, 255, alpha);
                }
            }

            nameTextBackgroundTexture.SetPixels32(pixels);
            nameTextBackgroundTexture.Apply(false, true);

            Sprite roundedSprite = Sprite.Create(
                nameTextBackgroundTexture,
                new Rect(0f, 0f, NameBackgroundTextureSize, NameBackgroundTextureSize),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                Vector4.one * NameBackgroundCornerRadius);
            roundedSprite.name = "RuntimeTooltipNameBackgroundSprite";
            roundedSprite.hideFlags = HideFlags.HideAndDontSave;
            return roundedSprite;
        }

        public static Color32 GetItemNameBackgroundColor(Rarity rarity)
        {
            return rarity switch
            {
                Rarity.Common => new Color32(36, 36, 36, 235),
                Rarity.Uncommon => new Color32(12, 49, 28, 235),
                Rarity.Rare => new Color32(9, 30, 52, 235),
                Rarity.Epic => new Color32(31, 10, 43, 235),
                Rarity.Legendary => new Color32(55, 34, 3, 235),
                _ => new Color32(36, 36, 36, 235)
            };
        }

        private void ShowNameTextBackground()
        {
            if (nameText == null || nameTextBackground == null)
            {
                return;
            }

            RectTransform nameRect = nameText.rectTransform;
            RectTransform backgroundRect = nameTextBackground.rectTransform;
            RectTransform parentRect = nameRect.parent as RectTransform;

            Vector2 preferredSize = nameText.GetPreferredValues(nameText.text, 10000f, 10000f);
            float backgroundWidth = preferredSize.x + NameBackgroundHorizontalPadding;
            float backgroundHeight = preferredSize.y + NameBackgroundVerticalPadding;

            if (nameRect.rect.width > 0f)
            {
                backgroundWidth = Mathf.Min(backgroundWidth, nameRect.rect.width + NameBackgroundHorizontalPadding);
            }

            if (parentRect != null)
            {
                if (parentRect.rect.width > 0f)
                {
                    backgroundWidth = Mathf.Min(backgroundWidth, Mathf.Max(48f, parentRect.rect.width - 8f));
                }

                if (parentRect.rect.height > 0f)
                {
                    backgroundHeight = Mathf.Min(backgroundHeight, Mathf.Max(24f, parentRect.rect.height - 4f));
                }
            }

            Vector2 centerAnchor = (nameRect.anchorMin + nameRect.anchorMax) * 0.5f;
            backgroundRect.anchorMin = centerAnchor;
            backgroundRect.anchorMax = centerAnchor;
            backgroundRect.pivot = nameRect.pivot;
            backgroundRect.anchoredPosition = nameRect.anchoredPosition;
            backgroundRect.sizeDelta = new Vector2(backgroundWidth, backgroundHeight);
            backgroundRect.localRotation = nameRect.localRotation;
            backgroundRect.localScale = nameRect.localScale;

            nameTextBackground.gameObject.SetActive(true);
        }

        private void SetContent(string name, string desc)
        {
            if (nameText != null)
                nameText.text = name;

            if (descriptionText != null)
            {
                descriptionText.color = DescriptionBaseColor;
                descriptionText.text = desc;
            }
        }
    }
}
