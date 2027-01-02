using System;
using System.Collections.Generic;
using Nytherion.Core.Utils;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Skills;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Nytherion.UI.Skill
{
    /// <summary>스킬창이 소유하는 전용 툴팁. 슬롯에서 참조를 전달받아 사용한다.</summary>
    public class SkillTooltip : MonoBehaviour
    {
        public const float TooltipWidth = 612f;
        public const float UnitScale = 4f;
        public const float NameX = 168f;
        public const float NameY = -44f;
        public const float NameWidth = 400f;
        public const float NameFontSize = 36f;
        public const float NameSmallFontSize = 24f;
        public const float LevelStartX = 168f;
        public const float LevelStartY = -108f;
        public const float LevelGemSize = 28f;
        public const float LevelGemStep = 36f;
        public const float DividerX = 40f;
        public const float DividerY = -160f;
        public const float DividerWidth = 520f;
        public const float DividerHeight = 20f;
        public const float StatsBoxX = 36f;
        public const float StatsBoxY = -192f;
        public const float StatsBoxWidth = 528f;
        public const float DotsX = 52f;
        public const float DotsWidth = 496f;
        public const float DotsHeight = 4f;
        public const float StatLabelX = 56f;
        public const float StatValueRightX = 544f;
        public const float StatSpanWidth = 488f;
        public const float StatMinGap = 12f;
        public const float DescriptionX = 44f;
        public const float DescriptionWidth = 512f;
        public const float DescriptionLineStep = 36f;
        public const int PrebuiltStatRowCount = 7;

        public static readonly Color32 DarkTextColor = new Color32(35, 26, 61, 255);        // #231A3D
        public static readonly Color32 StatLabelColor = new Color32(214, 184, 255, 255);    // #D6B8FF
        public static readonly Color32 StatValueColor = new Color32(255, 255, 255, 255);    // #FFFFFF

        [Serializable]
        public class StatRowView
        {
            public GameObject root;
            public Image dots;
            public TextMeshProUGUI labelText;
            public TextMeshProUGUI valueText;
        }

        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private Image skillIcon;
        [SerializeField] private RectTransform levelIconPanel;
        [SerializeField] private Sprite levelIcon;
        [SerializeField] private Sprite levelEmptyIcon;
        [SerializeField] private TextMeshProUGUI statsText;
        [SerializeField] private TextMeshProUGUI descriptionText;

        [Header("Book Tooltip Layout")]
        [SerializeField] private RectTransform iconFrameRect;
        [SerializeField] private RectTransform dividerRect;
        [SerializeField] private RectTransform statsBoxRect;
        [SerializeField] private RectTransform statsRowsRoot;
        [SerializeField] private List<StatRowView> statRows = new List<StatRowView>();
        [SerializeField] private Image[] prebuiltLevelIcons;

        private SkillData currentSkill;
        private SkillSlotUI owner;
        private int level;
        private readonly Image[] levelIcons = new Image[SkillState.MaxLevel];
        private bool levelIconsInitialized;
        private bool localeSubscribed;
        private Nytherion.Core.Managers.PlayerManager player;

        public void BindPlayer(Nytherion.Core.Managers.PlayerManager owner) => player = owner;

        public TextMeshProUGUI NameText => nameText;
        public TextMeshProUGUI DescriptionText => descriptionText;
        public RectTransform StatsBoxRect => statsBoxRect;
        public IReadOnlyList<StatRowView> StatRows => statRows;
        public float CurrentHeight => ((RectTransform)transform).sizeDelta.y;

        private void Awake()
        {
            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            EnsureLevelIcons();
            Hide();
        }

        private void EnsureLevelIcons()
        {
            if (levelIconsInitialized) return;
            levelIconsInitialized = true;

            if (prebuiltLevelIcons != null && prebuiltLevelIcons.Length >= SkillState.MaxLevel)
            {
                bool allValid = true;
                for (int i = 0; i < SkillState.MaxLevel; i++)
                {
                    if (prebuiltLevelIcons[i] == null)
                    {
                        allValid = false;
                        break;
                    }
                    levelIcons[i] = prebuiltLevelIcons[i];
                }
                if (allValid) return;
            }

            if (levelIconPanel == null) return;

            for (int i = 0; i < levelIcons.Length; i++)
            {
                Transform existing = levelIconPanel.Find($"LevelIcon_{i + 1}");
                GameObject iconObject = existing != null
                    ? existing.gameObject
                    : new GameObject($"LevelIcon_{i + 1}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObject.layer = levelIconPanel.gameObject.layer;
                if (iconObject.transform.parent != levelIconPanel)
                    iconObject.transform.SetParent(levelIconPanel, false);
                RectTransform iconRect = (RectTransform)iconObject.transform;
                iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 1f);
                iconRect.pivot = new Vector2(0f, 1f);
                iconRect.sizeDelta = Vector2.one * LevelGemSize;
                iconRect.anchoredPosition = new Vector2(i * LevelGemStep, 0f);
                levelIcons[i] = iconObject.GetComponent<Image>();
                levelIcons[i].raycastTarget = false;
                levelIcons[i].preserveAspect = true;
            }
        }

        private void OnEnable()
        {
            LocalizationText.LanguageChanged += RefreshContent;
            if (LocalizationText.IsConfigured)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                localeSubscribed = true;
            }
        }

        private void OnDisable()
        {
            LocalizationText.LanguageChanged -= RefreshContent;
            if (localeSubscribed)
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            localeSubscribed = false;
            Hide();
        }

        public void Show(SkillSlotUI source, SkillData skill, int skillLevel)
        {
            if (skill == null) return;
            EnsureLevelIcons();
            owner = source;
            currentSkill = skill;
            level = skillLevel;
            RefreshContent();
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            UpdatePosition();
        }

        public void Hide(SkillSlotUI source = null)
        {
            if (source != null && owner != source) return;
            currentSkill = null;
            owner = null;
            if (canvasGroup != null) canvasGroup.alpha = 0f;
        }

        private void OnLocaleChanged(Locale _) => RefreshContent();

        private void RefreshContent()
        {
            if (currentSkill == null) return;
            EnsureLevelIcons();

            string displayName = currentSkill.Category == SkillCategory.MagicBolt
                ? LocalizationText.Get(LocalizationTables.UI, "ui.skill.magic_bolt", "[마탄] {0}", "[Magic Bolt] {0}", currentSkill.DisplayName)
                : currentSkill.DisplayName;
            if (nameText != null)
            {
                nameText.enableWordWrapping = false;
                nameText.overflowMode = TextOverflowModes.Ellipsis;
                nameText.text = displayName;
                nameText.fontSize = NameFontSize;
                Vector2 preferred = nameText.GetPreferredValues(displayName);
                if (preferred.x > NameWidth)
                {
                    nameText.fontSize = NameSmallFontSize;
                }
            }

            if (skillIcon != null)
            {
                skillIcon.sprite = currentSkill.icon;
                skillIcon.gameObject.SetActive(currentSkill.icon != null);
                if (skillIcon.material != null && skillIcon.material.shader != null &&
                    skillIcon.material.shader.name == "Nytherion/UI/PixelArtSharpBilinear")
                {
                    skillIcon.material = null;
                }
                if (currentSkill.icon != null && iconFrameRect != null)
                {
                    const float innerSize = 96f;
                    float spriteW = Mathf.Max(1f, currentSkill.icon.rect.width);
                    float spriteH = Mathf.Max(1f, currentSkill.icon.rect.height);
                    int integerScale = Mathf.FloorToInt(Mathf.Min(innerSize / spriteW, innerSize / spriteH));
                    Vector2 iconSize = integerScale >= 1
                        ? new Vector2(spriteW * integerScale, spriteH * integerScale)
                        : new Vector2(innerSize, innerSize);
                    RectTransform iconRect = skillIcon.rectTransform;
                    Vector2 framePos = iconFrameRect.anchoredPosition;
                    Vector2 frameSize = iconFrameRect.sizeDelta;
                    iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0f, 1f);
                    iconRect.sizeDelta = iconSize;
                    iconRect.anchoredPosition = new Vector2(
                        framePos.x + (frameSize.x - iconSize.x) * 0.5f,
                        framePos.y - (frameSize.y - iconSize.y) * 0.5f);
                }
            }

            for (int i = 0; i < levelIcons.Length; i++)
            {
                if (levelIcons[i] != null) levelIcons[i].sprite = i < level ? levelIcon : levelEmptyIcon;
            }

            string rawStats = BuildStatsString(currentSkill, level);
            if (statsText != null)
            {
                statsText.text = rawStats;
            }

            int discount = player != null && player.playerRelicManager != null
                ? player.playerRelicManager.CombatModifiers.MagicBolt.manaDiscount : 0;
            if (descriptionText != null)
            {
                descriptionText.text = currentSkill.GetDescription(discount);
            }

            if (statRows != null && statRows.Count > 0 && statsBoxRect != null)
            {
                if (statsText != null) statsText.gameObject.SetActive(false);
                ApplyBookLayout(rawStats);
            }
            else
            {
                ApplyLegacyLayout();
            }
        }

        private string BuildStatsString(SkillData skill, int skillLevel)
        {
            float damageMultiplier = player != null && player.currentPlayerData != null ? Mathf.Max(0f, player.currentPlayerData.skillDamageMultiplier) : 1f;
            float cooldownMultiplier = player != null && player.currentPlayerData != null ? Mathf.Max(0f, player.currentPlayerData.skillCooldownMultiplier) : 1f;
            float cooldown = (skill is ProjectileGateSkillData gateData ? gateData.GetCooldown(skillLevel) : skill.coolDown) * cooldownMultiplier;

            string result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.stats",
                "피해  {0}\n쿨타임  {1}초",
                "Damage  {0}\nCooldown  {1}s",
                skill.damage * skill.GetBaseDamageMultiplier(skillLevel) * damageMultiplier, cooldown);
            if (skill is ShadowCloneSkillData clone)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.shadow_clone_stats",
                    "분신 피해 비율  {0}%\n지속시간  {1}초\n쿨타임  {2}초",
                    "Clone damage  {0}%\nDuration  {1}s\nCooldown  {2}s",
                    clone.GetDamageRatio(skillLevel) * damageMultiplier * 100f, clone.duration, cooldown);
            if (skill is DivineSwordSkillData divineSword)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.holy_sword_stats",
                    "피해  {0}\n타격 반경  {1}\n지속시간  {2}초\n타격 간격  {3}초\n동시 대상  {4}명\n대상  카메라 화면 안의 적\n쿨타임  {5}초",
                    "Damage  {0}\nImpact radius  {1}\nDuration  {2}s\nStrike interval  {3}s\nSimultaneous targets  {4}\nTargets  Enemies in camera view\nCooldown  {5}s",
                    divineSword.GetDamage(skillLevel) * damageMultiplier, divineSword.impactRadius, divineSword.duration,
                    divineSword.strikeInterval, divineSword.GetTargetCount(player != null && player.currentPlayerData != null
                        ? player.currentPlayerData.extraProjectiles : 0f), cooldown);
            if (skill is CrossSlashSkillData slash)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.cross_slash_stats",
                    "타격당 피해  {0}\n타격 수  2회\n쿨타임  {1}초",
                    "Damage per hit  {0}\nHits  2\nCooldown  {1}s",
                    slash.GetDamage(skillLevel) * damageMultiplier, cooldown);
            if (skill is ArmorBreakSkillData armorBreak)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.armor_break_stats",
                    "기본 피해  {0}\n받는 피해 증가  {1}%\n지속시간  {2}초\n사거리  {3}\n쿨타임  {4}초",
                    "Base damage  {0}\nDamage taken  +{1}%\nDuration  {2}s\nRange  {3}\nCooldown  {4}s",
                    armorBreak.GetDamage(skillLevel) * damageMultiplier, armorBreak.damageTakenBonus * 100f,
                    armorBreak.duration, armorBreak.range, cooldown);
            if (skill is RapierFlurrySkillData flurry)
            {
                var skills = player != null ? player.GetComponent<PlayerSkillManager>() : null;
                bool enhanced = flurry.IsEnhanced(skillLevel, skills != null ? skills.DebugRapierEnhanced : null);
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.rapier_flurry_stats",
                    "타격당 피해  {0}\n최대 타격 수  {1}회\n쿨타임  {2}초",
                    "Damage per hit  {0}\nMax hits  {1}\nCooldown  {2}s",
                    flurry.GetDamage(skillLevel) * damageMultiplier, RapierFlurrySkill.GetHitCount(enhanced), cooldown);
            }
            if (skill is TidalWaveSkillData wave)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.tidal_wave_stats",
                    "파도당 피해  {0}\n파도 수  {1}개\n쿨타임  {2}초",
                    "Damage per wave  {0}\nWaves  {1}\nCooldown  {2}s",
                    wave.damage * damageMultiplier, wave.GetWaveCount(skillLevel), cooldown);
            if (skill is HealingSpringSkillData spring)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.healing_spring_rate",
                    "초당 회복량  {0}\n지속시간  {1}초\n쿨타임  {2}초",
                    "Healing per second  {0}\nDuration  {1}s\nCooldown  {2}s",
                    spring.GetHealingPerSecond(skillLevel), spring.duration, cooldown);
            if (skill is WaterPrisonSkillData prison)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.water_prison_stats",
                    "감금 시간  {0}초\n범위  {1}\n쿨타임  {2}초",
                    "Duration  {0}s\nRange  {1}\nCooldown  {2}s",
                    prison.GetDuration(skillLevel).ToString("0.##"), prison.range, cooldown);
            if (skill is ShadowBindSkillData shadowBind)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.shadow_bind_stats",
                    "속박 시간  {0}초\n범위  {1}\n쿨타임  {2}초",
                    "Bind duration  {0}s\nRange  {1}\nCooldown  {2}s",
                    shadowBind.GetBindDuration(skillLevel).ToString("0.##"), shadowBind.range, cooldown);
            if (skill is RiftSkillData rift)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.rift_stats",
                    "참격 피해  {0}\n균열 피해  {1} / {2}초\n지속시간  {3}초\n쿨타임  {4}초",
                    "Slash damage  {0}\nRift damage  {1} / {2}s\nDuration  {3}s\nCooldown  {4}s",
                    rift.damage * rift.GetBaseDamageMultiplier(skillLevel) * damageMultiplier,
                    rift.fieldDamage * rift.GetBaseDamageMultiplier(skillLevel) * damageMultiplier,
                    rift.fieldTickInterval, rift.fieldDuration, cooldown);
            if (skill is MeteorStrikeSkillData meteor)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.meteor_strike_stats",
                    "피해  {0}\n쿨타임  {1}초\n낙하 간격  {2}초\n조준 대상  화면 안의 모든 적",
                    "Damage  {0}\nCooldown  {1}s\nStrike interval  {2}s\nTargets  All enemies in view",
                    meteor.GetDamage(skillLevel) * damageMultiplier, cooldown, meteor.strikeInterval);
            if (skill is PortalGateSkillData portal)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.portal_screen_stats",
                    "쿨타임  {0}초\n지속시간  {1}초\n이용 횟수  {2}회 (공유)\n생성 위치  카메라 화면 가장자리",
                    "Cooldown  {0}s\nDuration  {1}s\nShared trips  {2}\nPlacement  Camera edge",
                    cooldown, portal.GetLifetime(skillLevel), portal.maxTraversals);
            if (skill is DecoySkillData decoy)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.decoy_stats",
                    "내구도  {0}\n지속시간  {1}초\n유인 반경  {2}\n쿨타임  {3}초",
                    "Durability  {0}\nDuration  {1}s\nTaunt radius  {2}\nCooldown  {3}s",
                    decoy.GetDurability(skillLevel), decoy.GetLifetime(skillLevel), decoy.tauntRadius, cooldown);
            if (skill is BubbleShieldSkillData shield)
                result = LocalizationText.Get(LocalizationTables.UI, "ui.skill_tooltip.bubble_shield_stats",
                    "실드량  {0}\n지속시간  {1}초\n쿨타임  {2}초",
                    "Shield  {0}\nDuration  {1}s\nCooldown  {2}s",
                    shield.GetShield(skillLevel), shield.duration, cooldown);

            return result;
        }

        private void ApplyBookLayout(string rawStats)
        {
            string[] rawLines = string.IsNullOrEmpty(rawStats)
                ? Array.Empty<string>()
                : rawStats.Split('\n');

            int lineCount = 0;
            for (int i = 0; i < rawLines.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(rawLines[i])) lineCount++;
            }

            EnsureStatRowCount(lineCount);

            int totalUnits = 0;
            int rowIndex = 0;
            for (int i = 0; i < rawLines.Length; i++)
            {
                string line = rawLines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                SplitStatLine(line, out string label, out string value);
                StatRowView row = statRows[rowIndex];
                if (row.root != null) row.root.SetActive(true);

                if (row.dots != null)
                {
                    bool showDots = rowIndex >= 1;
                    row.dots.gameObject.SetActive(showDots);
                    if (showDots)
                    {
                        RectTransform dotsRect = row.dots.rectTransform;
                        dotsRect.anchorMin = dotsRect.anchorMax = dotsRect.pivot = new Vector2(0f, 1f);
                        dotsRect.anchoredPosition = new Vector2(DotsX, -UnitScale * (49f + 11f * totalUnits));
                        dotsRect.sizeDelta = new Vector2(DotsWidth, DotsHeight);
                    }
                }

                float labelWidth = 0f;
                float valueWidth = 0f;
                if (row.labelText != null)
                {
                    row.labelText.enableWordWrapping = false;
                    row.labelText.overflowMode = TextOverflowModes.Overflow;
                    row.labelText.text = label;
                    labelWidth = row.labelText.GetPreferredValues(label).x;
                }
                if (row.valueText != null)
                {
                    bool hasValue = !string.IsNullOrEmpty(value);
                    row.valueText.gameObject.SetActive(hasValue);
                    if (hasValue)
                    {
                        row.valueText.enableWordWrapping = false;
                        row.valueText.overflowMode = TextOverflowModes.Overflow;
                        row.valueText.text = value;
                        valueWidth = row.valueText.GetPreferredValues(value).x;
                    }
                }

                bool hasBoth = !string.IsNullOrEmpty(label) && !string.IsNullOrEmpty(value);
                bool twoLine = hasBoth && (labelWidth + StatMinGap + valueWidth > StatSpanWidth);
                float topCenterY = -(UnitScale * (49f + 11f * totalUnits) + 24f);

                if (twoLine)
                {
                    float bottomCenterY = -(UnitScale * (49f + 11f * (totalUnits + 1)) + 24f);
                    if (row.labelText != null)
                    {
                        RectTransform lr = row.labelText.rectTransform;
                        lr.anchorMin = lr.anchorMax = new Vector2(0f, 1f);
                        lr.pivot = new Vector2(0f, 0.5f);
                        lr.anchoredPosition = new Vector2(StatLabelX, topCenterY);
                        lr.sizeDelta = new Vector2(StatSpanWidth, 36f);
                    }
                    if (row.valueText != null)
                    {
                        RectTransform vr = row.valueText.rectTransform;
                        vr.anchorMin = vr.anchorMax = new Vector2(0f, 1f);
                        vr.pivot = new Vector2(1f, 0.5f);
                        vr.anchoredPosition = new Vector2(StatValueRightX, bottomCenterY);
                        vr.sizeDelta = new Vector2(StatSpanWidth, 36f);
                    }
                    totalUnits += 2;
                }
                else
                {
                    if (row.labelText != null)
                    {
                        RectTransform lr = row.labelText.rectTransform;
                        lr.anchorMin = lr.anchorMax = new Vector2(0f, 1f);
                        lr.pivot = new Vector2(0f, 0.5f);
                        lr.anchoredPosition = new Vector2(StatLabelX, topCenterY);
                        lr.sizeDelta = new Vector2(hasBoth ? Mathf.Min(StatSpanWidth, labelWidth + 4f) : StatSpanWidth, 36f);
                    }
                    if (row.valueText != null && !string.IsNullOrEmpty(value))
                    {
                        RectTransform vr = row.valueText.rectTransform;
                        vr.anchorMin = vr.anchorMax = new Vector2(0f, 1f);
                        vr.pivot = new Vector2(1f, 0.5f);
                        vr.anchoredPosition = new Vector2(StatValueRightX, topCenterY);
                        vr.sizeDelta = new Vector2(Mathf.Min(StatSpanWidth, valueWidth + 4f), 36f);
                    }
                    totalUnits += 1;
                }

                rowIndex++;
            }

            for (int i = rowIndex; i < statRows.Count; i++)
            {
                if (statRows[i]?.root != null) statRows[i].root.SetActive(false);
            }

            float statsBoxHeight = UnitScale * (3f + 11f * totalUnits);
            statsBoxRect.anchorMin = statsBoxRect.anchorMax = statsBoxRect.pivot = new Vector2(0f, 1f);
            statsBoxRect.anchoredPosition = new Vector2(StatsBoxX, StatsBoxY);
            statsBoxRect.sizeDelta = new Vector2(StatsBoxWidth, statsBoxHeight);

            int descLines = 1;
            if (descriptionText != null)
            {
                float descStartY = -(UnitScale * (51f + 11f * totalUnits) + 18f);
                RectTransform descRect = descriptionText.rectTransform;
                descRect.anchorMin = descRect.anchorMax = descRect.pivot = new Vector2(0f, 1f);
                descRect.anchoredPosition = new Vector2(DescriptionX, descStartY);
                descRect.sizeDelta = new Vector2(DescriptionWidth, DescriptionLineStep * 12f);
                descriptionText.enableWordWrapping = true;
                descriptionText.overflowMode = TextOverflowModes.Overflow;
                descriptionText.ForceMeshUpdate(true, true);
                descLines = Mathf.Max(1, descriptionText.textInfo.lineCount);
                descRect.sizeDelta = new Vector2(DescriptionWidth, descLines * DescriptionLineStep + 8f);
            }

            float totalHeight = UnitScale * (65f + 3f + 11f * totalUnits + 9f * descLines);
            RectTransform rect = (RectTransform)transform;
            rect.sizeDelta = new Vector2(TooltipWidth, totalHeight);
        }

        private void EnsureStatRowCount(int requiredCount)
        {
            if (statRows == null || statRows.Count == 0 || requiredCount <= statRows.Count) return;

            StatRowView template = statRows[statRows.Count - 1];
            if (template == null || template.root == null) return;

            Transform parent = statsRowsRoot != null ? statsRowsRoot : template.root.transform.parent;
            while (statRows.Count < requiredCount)
            {
                GameObject clone = Instantiate(template.root, parent, false);
                clone.name = $"StatRow_{statRows.Count + 1}";
                Transform dotsT = clone.transform.Find("Dots");
                Transform labelT = clone.transform.Find("Label");
                Transform valueT = clone.transform.Find("Value");
                statRows.Add(new StatRowView
                {
                    root = clone,
                    dots = dotsT != null ? dotsT.GetComponent<Image>() : null,
                    labelText = labelT != null ? labelT.GetComponent<TextMeshProUGUI>() : null,
                    valueText = valueT != null ? valueT.GetComponent<TextMeshProUGUI>() : null
                });
            }
        }

        public static void SplitStatLine(string line, out string label, out string value)
        {
            if (string.IsNullOrEmpty(line))
            {
                label = string.Empty;
                value = string.Empty;
                return;
            }

            int separatorIndex = line.IndexOf("  ", StringComparison.Ordinal);
            if (separatorIndex < 0)
            {
                label = line.Trim();
                value = string.Empty;
                return;
            }

            label = line.Substring(0, separatorIndex).Trim();
            value = line.Substring(separatorIndex + 2).Trim();
        }

        private void ApplyLegacyLayout()
        {
            if (statsText == null || descriptionText == null) return;
            RectTransform rect = (RectTransform)transform;
            RectTransform statsRect = statsText.rectTransform;
            RectTransform descriptionRect = descriptionText.rectTransform;
            float statsHeight = Mathf.Max(120f, statsText.GetPreferredValues(statsText.text, statsRect.rect.width, 0f).y);
            float descriptionHeight = Mathf.Max(240f,
                descriptionText.GetPreferredValues(descriptionText.text, descriptionRect.rect.width, 0f).y);
            statsRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, statsHeight);
            descriptionRect.anchoredPosition = new Vector2(descriptionRect.anchoredPosition.x, -175f - statsHeight - 15f);
            descriptionRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, descriptionHeight);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(600f, 175f + statsHeight + 15f + descriptionHeight + 50f));
        }

        private void LateUpdate()
        {
            if (currentSkill != null) UpdatePosition();
        }

        private void UpdatePosition()
        {
            RectTransform rect = (RectTransform)transform;
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas == null) return;
            Canvas canvas = parentCanvas.rootCanvas;
            if (canvas == null) return;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransform canvasRect = (RectTransform)canvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, Input.mousePosition,
                camera, out Vector2 pointer)) return;

            // 작은 화면에서는 툴팁 전체를 축소하고 캔버스 경계 안에 배치한다.
            float scale = Mathf.Min(1f, Mathf.Min(canvasRect.rect.width / rect.rect.width,
                canvasRect.rect.height / rect.rect.height));
            rect.localScale = Vector3.one * scale;
            float width = rect.rect.width * scale;
            float height = rect.rect.height * scale;
            Rect bounds = canvasRect.rect;
            float x = pointer.x + 16f;
            float y = pointer.y - 16f;
            if (x + width > bounds.xMax) x = pointer.x - width - 16f;
            if (y - height < bounds.yMin) y = pointer.y + height + 16f;
            Vector2 position = new Vector2(Mathf.Clamp(x, bounds.xMin, bounds.xMax - width),
                Mathf.Clamp(y, bounds.yMin + height, bounds.yMax));
            rect.position = canvasRect.TransformPoint(position);
        }
    }
}
