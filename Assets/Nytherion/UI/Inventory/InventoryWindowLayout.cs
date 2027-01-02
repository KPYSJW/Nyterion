using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Weapons;
using TMPro;
using UnityEngine;

namespace Nytherion.UI.Inventory
{
    /// <summary>인벤토리 본 화면 확정 디자인(v2)의 공용 배치 상수·색상·등급·글자 도우미.</summary>
    public static class InventoryWindowLayout
    {
        public const float DotToPx = 5f;
        public const float ReferenceWidthPx = 1920f;
        public const float ReferenceHeightPx = 1080f;

        // 패널 (화면 왼쪽 위 도트 기준)
        public static readonly Vector2 PanelPosDots = new Vector2(20f, 9f);
        public static readonly Vector2 PanelSizeDots = new Vector2(344f, 197f);

        // 보관함 (5열 x 4줄 = 20칸)
        public const int StorageColumns = 5;
        public const int StorageRows = 4;
        public const int StorageSlotsPerPage = StorageColumns * StorageRows;
        public static readonly Vector2 StorageGridOriginDots = new Vector2(117f, 42f);
        public const float StorageSlotSizeDots = 24f;
        public const float StorageSlotStepDots = 27f;
        public const float StorageSlotHoverSizeDots = 26f;
        public const float StorageDismantleShiftDots = 84f; // +420px

        // 보관함 하단 버튼·쪽·보유 개수 줄
        public static readonly Vector2 PrevButtonPosDots = new Vector2(116f, 160f);
        public static readonly Vector2 NextButtonPosDots = new Vector2(160f, 160f);
        public static readonly Vector2 PageTextCenterDots = new Vector2(146.5f, 167.5f);
        public static readonly Vector2 StorageCountCenterDots = new Vector2(197f, 167.5f);
        public static readonly Vector2 DismantleButtonPosDots = new Vector2(217f, 160f);
        public static readonly Vector2 SortButtonPosDots = new Vector2(234f, 160f);
        public static readonly Vector2 ActionButtonSizeDots = new Vector2(15f, 15f);

        // 아이콘 규칙: 이중 외곽선 굵기를 맞추기 위해 보관 칸 무기는 공통 1.5배, 최대 84px로 그린다.
        // 원본 40도트보다 작은 그림만 긴 쪽 60px까지(최대 2배) 키운다. 장착은 5배(두꺼운 무기 4배).
        public const float StorageIconScale = 1.5f;
        public const float StorageIconMaxVisiblePx = 84f;
        public const float StorageSmallArtDots = 40f;
        public const float StorageSmallIconPx = 60f;
        public const float StorageSmallIconMaxScale = 2f;
        public const float StorageMidpointTargetPx = 92f;
        public const float StorageMidpointMinScale = 1.4f;
        public const float StorageMidpointMaxScale = 2f;
        public const float StorageInnerBoxPx = 100f;
        public const float EquippedIconScale = 5f;
        public const float EquippedOriginalSizeIconScale = 4f; // 보관 칸에서 고정 배율을 쓰는 두꺼운 무기

        // 장착 영역 (v2: 제목 삭제, 히트박스 46..107, 50..132)
        public static readonly Vector2 EquipHitboxMinDots = new Vector2(46f, 50f);
        public static readonly Vector2 EquipHitboxMaxDots = new Vector2(107f, 132f);
        // 도트 한 칸의 가운데를 기준으로 삼아 시안과 같이 반 도트를 더한다.
        public static readonly Vector2 EquipWeaponCenterDots = new Vector2(77.5f, 91.5f);
        public static readonly Vector2 EquipNameCenterDots = new Vector2(77.5f, 144f);
        public const float EquipNameMaxWidthDots = 70f;
        public static readonly Vector2 EquipRarityCenterDots = new Vector2(77.5f, 155f);

        // 능력치 영역
        public const float StatsNameLeftDots = 264f;
        public const float StatsValueRightDots = 329f;
        public static readonly float[] StatsGroupCenterYDots = { 36f, 93.6f, 135.6f };
        public const float StatsRowStepYDots = 7.8f;

        // 임시 분해 창 배치 영역 (31..190, 20..195 도트)
        public static readonly Vector2 DismantleAreaMinDots = new Vector2(31f, 20f);
        public static readonly Vector2 DismantleAreaMaxDots = new Vector2(190f, 195f);

        // 분해창 확정 디자인(B안, 화면 왼쪽 위 도트 기준)
        public const int DismantleColumns = 5;
        public const int DismantleRows = 3;
        public const int DismantleSlotsPerPage = DismantleColumns * DismantleRows;
        public static readonly Vector2 DismantleDropdownPosDots = new Vector2(50f, 46f);
        public static readonly Vector2 DismantleDropdownSizeDots = new Vector2(72f, 15f);
        public static readonly Vector2 DismantleDropdownLabelCenterDots = new Vector2(80f, 53.5f);
        public static readonly Vector2 DismantleDropdownListPosDots = new Vector2(50f, 61f);
        public static readonly Vector2 DismantleDropdownListSizeDots = new Vector2(72f, 69f);
        public const float DismantleDropdownRowXOffsetDots = 3f;
        public const float DismantleDropdownRowStartYOffsetDots = 2f;
        public const float DismantleDropdownRowWidthDots = 66f;
        public const float DismantleDropdownRowHeightDots = 13f;
        public static readonly Vector2 DismantleBulkPosDots = new Vector2(125f, 46f);
        public static readonly Vector2 DismantleBulkSizeDots = new Vector2(59f, 15f);
        public static readonly Vector2 DismantleBulkLabelCenterDots = new Vector2(154f, 53.5f);
        public static readonly Vector2 DismantleGridOriginDots = new Vector2(51f, 69f);
        public static readonly Vector2 DismantleEmptyHintLine1CenterDots = new Vector2(117f, 104f);
        public static readonly Vector2 DismantleEmptyHintLine2CenterDots = new Vector2(117f, 113f);
        public static readonly Vector2 DismantlePrevPosDots = new Vector2(50f, 160f);
        public static readonly Vector2 DismantleNextPosDots = new Vector2(94f, 160f);
        public static readonly Vector2 DismantlePageCenterDots = new Vector2(80f, 167.5f);
        public static readonly Vector2 DismantleResetPosDots = new Vector2(114f, 160f);
        public static readonly Vector2 DismantleSalvagePosDots = new Vector2(131f, 160f);
        public static readonly Vector2 DismantleSalvageSizeDots = new Vector2(53f, 15f);
        public const float DismantleSalvageLabelLeftDots = 136f;
        public const float DismantleSalvageGoldRightDots = 179f;
        public const float DismantleSalvageCenterXDots = 157.5f;
        public const float DismantleBottomCenterYDots = 167.5f;

        // 가죽 툴팁 확정 디자인 (도트 기준, 1도트 = 5px)
        public const float TooltipWidthDots = 112f;
        public const float TooltipBorderDots = 24f;
        public const float TooltipPaddingXDots = 14f;
        public const float TooltipSlotPosDots = 14f;
        public const float TooltipSlotSizeDots = 24f;
        public const float TooltipTextLeftDots = 43f;
        public const float TooltipNameCenterYDots = 21f;
        public const float TooltipRarityCenterYDots = 32f;
        public const float TooltipHeaderRuleYDots = 42f;
        public const float TooltipFirstStatCenterYDots = 49.5f;
        public const float TooltipStatStepDots = 9f;
        public const float TooltipDescLineStepDots = 8f;
        public const float TooltipBottomPaddingDots = 11f;

        // 글자 크기
        public const float LargeFontSize = 36f;
        public const float SmallFontSize = 24f;

        // 색상
        public static readonly Color32 PrimaryTextColor = new Color32(0xFF, 0xF1, 0xDA, 0xFF);   // #fff1da
        public static readonly Color32 SecondaryTextColor = new Color32(0xB0, 0x97, 0x7F, 0xFF); // #b0977f
        public static readonly Color32 StatHeaderColor = new Color32(0xEE, 0xBB, 0x6C, 0xFF);    // #eebb6c
        public static readonly Color32 DisabledButtonTextColor = new Color32(0x94, 0x62, 0x3E, 0xFF); // #94623e
        public static readonly Color32 SalvageTextColor = new Color32(0xFF, 0xE4, 0xD4, 0xFF);        // #ffe4d4
        public static readonly Color32 GoldTextColor = new Color32(0xFF, 0xD2, 0x7A, 0xFF);           // #ffd27a
        public static readonly Color32 TooltipRuleColor = new Color32(0x5A, 0x38, 0x26, 0xFF);        // #5a3826
        public static readonly Color32 TooltipDescriptionColor = new Color32(0xE2, 0xCD, 0xB2, 0xFF); // #e2cdb2
        public static readonly Color32 TooltipNegativeStatColor = new Color32(0xFF, 0x8A, 0x72, 0xFF);// #ff8a72
        public static readonly Color32 TooltipInvertedStatColor = new Color32(0xD0, 0x8C, 0xFF, 0xFF);// #d08cff

        public static readonly Color32 RarityCommonColor = new Color32(0xB8, 0xC0, 0xC6, 0xFF);    // #b8c0c6
        public static readonly Color32 RarityUncommonColor = new Color32(0x5F, 0xE0, 0x93, 0xFF);  // #5fe093
        public static readonly Color32 RarityRareColor = new Color32(0x6C, 0xC4, 0xFF, 0xFF);      // #6cc4ff
        public static readonly Color32 RarityEpicColor = new Color32(0xD0, 0x8C, 0xFF, 0xFF);      // #d08cff
        public static readonly Color32 RarityLegendaryColor = new Color32(0xFF, 0xCF, 0x5C, 0xFF); // #ffcf5c

        public static float Dots(float dots) => dots * DotToPx;

        /// <summary>장착 칸 배율. 보관 칸 고정 배율을 쓰는 두꺼운 무기는 한 단계 작게 그린다.</summary>
        public static float GetEquippedIconScale(float overrideScale) =>
            overrideScale > 0f ? EquippedOriginalSizeIconScale : EquippedIconScale;

        /// <summary>투명 여백을 뺀 긴 쪽 길이(원본 도트)로 보관 칸 아이콘 배율을 정한다. 고정 배율이 있으면 그대로 쓴다.</summary>
        public static float GetStorageIconScale(float longestDots, float overrideScale = 0f)
        {
            if (overrideScale > 0f) return overrideScale;
            if (longestDots <= 0f) return StorageIconScale;
            return longestDots >= StorageSmallArtDots
                ? Mathf.Min(StorageIconScale, StorageIconMaxVisiblePx / longestDots)
                : Mathf.Min(StorageSmallIconMaxScale, StorageSmallIconPx / longestDots);
        }

        /// <summary>무기별 보관 칸·툴팁·끌기 배율 예외(발키리 2배, 건틀릿 중간 배율)를 포함해 배율을 계산한다.</summary>
        public static float GetStorageIconScale(WeaponData weapon, float longestDots)
        {
            if (weapon != null)
            {
                if (weapon.useMidpointStorageIconScale)
                {
                    if (longestDots <= 0f) return 1f;
                    float clamped = Mathf.Clamp(StorageMidpointTargetPx / longestDots, StorageMidpointMinScale, StorageMidpointMaxScale);
                    return (1f + clamped) * 0.5f;
                }
                if (weapon.storageIconPixelScale > 0f)
                {
                    return weapon.storageIconPixelScale;
                }
                return GetStorageIconScale(longestDots, weapon.windowIconPixelScale);
            }
            return GetStorageIconScale(longestDots, 0f);
        }

        /// <summary>36px로 먼저 배치해 폭을 넘으면 24px로 줄이고, 그래도 넘으면 말줄임을 적용한다.</summary>
        public static bool FitStepText(TMP_Text label, string text, float maxWidthPx, bool allow36 = true)
        {
            if (label == null) return false;
            label.enableAutoSizing = false;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.fontStyle = FontStyles.Normal;
            label.text = text ?? string.Empty;

            if (allow36)
            {
                label.fontSize = LargeFontSize;
                float preferred36 = label.GetPreferredValues(label.text).x;
                if (preferred36 <= maxWidthPx + 0.5f)
                {
                    return false;
                }
            }

            label.fontSize = SmallFontSize;
            float preferred24 = label.GetPreferredValues(label.text).x;
            return preferred24 > maxWidthPx + 0.5f;
        }

        public static string GetRarityDisplayName(Rarity rarity)
        {
            return rarity switch
            {
                Rarity.Common => LocalizationText.Get(LocalizationTables.UI, "ui.rarity.common", "일반", "Common"),
                Rarity.Uncommon => LocalizationText.Get(LocalizationTables.UI, "ui.rarity.uncommon", "고급", "Uncommon"),
                Rarity.Rare => LocalizationText.Get(LocalizationTables.UI, "ui.rarity.rare", "희귀", "Rare"),
                Rarity.Epic => LocalizationText.Get(LocalizationTables.UI, "ui.rarity.epic", "영웅", "Epic"),
                Rarity.Legendary => LocalizationText.Get(LocalizationTables.UI, "ui.rarity.legendary", "전설", "Legendary"),
                _ => string.Empty
            };
        }

        public static Color32 GetRarityColor(Rarity rarity)
        {
            return rarity switch
            {
                Rarity.Common => RarityCommonColor,
                Rarity.Uncommon => RarityUncommonColor,
                Rarity.Rare => RarityRareColor,
                Rarity.Epic => RarityEpicColor,
                Rarity.Legendary => RarityLegendaryColor,
                _ => PrimaryTextColor
            };
        }

        public static string GetStatTypeDisplayName(StatType stat)
        {
            return stat switch
            {
                StatType.MaxHealth => LocalizationText.Get(LocalizationTables.UI, "ui.stat.maxHealth", "최대 체력", "Max Health"),
                StatType.Defense => LocalizationText.Get(LocalizationTables.UI, "ui.stat.defense", "방어력", "Defense"),
                StatType.MoveSpeed => LocalizationText.Get(LocalizationTables.UI, "ui.stat.moveSpeed", "이동 속도", "Move Speed"),
                StatType.RangedDamage => LocalizationText.Get(LocalizationTables.UI, "ui.stat.rangedDamage", "공격력", "Attack"),
                StatType.RangedSpeed => LocalizationText.Get(LocalizationTables.UI, "ui.stat.rangedSpeed", "공격 속도", "Attack Speed"),
                StatType.DashSpeed => LocalizationText.Get(LocalizationTables.UI, "ui.stat.dashSpeed", "대시 속도", "Dash Speed"),
                StatType.DashDuration => LocalizationText.Get(LocalizationTables.UI, "ui.stat.dashDuration", "대시 지속시간", "Dash Duration"),
                StatType.DashCooldown => LocalizationText.Get(LocalizationTables.UI, "ui.stat.dashCooldown", "대시 쿨타임", "Dash Cooldown"),
                StatType.ExtraProjectiles => LocalizationText.Get(LocalizationTables.UI, "ui.stat.extraProjectiles", "추가 투사체 수", "Extra Projectiles"),
                StatType.Lifesteal => LocalizationText.Get(LocalizationTables.UI, "ui.stat.lifesteal", "생명력 흡수", "Lifesteal"),
                StatType.ChargeTimeReduction => LocalizationText.Get(LocalizationTables.UI, "ui.stat.chargeTimeReduction", "충전 시간 감소", "Charge Reduction"),
                StatType.CritChance => LocalizationText.Get(LocalizationTables.UI, "ui.stat.critChance", "치명타 확률", "Critical Chance"),
                StatType.CritDamage => LocalizationText.Get(LocalizationTables.UI, "ui.stat.critDamageMultiplier", "치명타 피해량", "Critical Damage"),
                StatType.All => LocalizationText.Get(LocalizationTables.UI, "ui.stat.all", "모든 능력치", "All Stats"),
                StatType.ProjectileSize => LocalizationText.Get(LocalizationTables.UI, "ui.stat.projectileSizeMultiplier", "효과 범위 증가", "Area of Effect"),
                StatType.MaxMana => LocalizationText.Get(LocalizationTables.UI, "ui.stat.maxMana", "최대 마나", "Max Mana"),
                StatType.ManaRegenPerSecond => LocalizationText.Get(LocalizationTables.UI, "ui.stat.manaRegenPerSecond", "초당 마나 회복", "Mana Regen / sec"),
                StatType.SkillDamage => LocalizationText.Get(LocalizationTables.UI, "ui.stat.skillDamageMultiplier", "스킬 피해", "Skill Damage"),
                StatType.SkillCooldown => LocalizationText.Get(LocalizationTables.UI, "ui.stat.skillCooldownMultiplier", "스킬 쿨타임", "Skill Cooldown"),
                _ => stat.ToString()
            };
        }
    }
}
