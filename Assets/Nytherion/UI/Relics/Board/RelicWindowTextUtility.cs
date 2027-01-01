using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>유물창(달빛 룬 석판, 1도트=5px, 화면 384x216도트) 공용 배치 상수. 좌표는 모두 화면 도트 기준이다.</summary>
    public static class RelicWindowLayout
    {
        public const float DotToPx = 5f;

        // 유물 아이콘 및 세트 문양 크기 (px 고정)
        public const float StorageIconSizePx = 56f;
        public const float EquippedIconSizePx = 56f;
        public const float DragIconSizePx = 56f;
        public const float DismantleIconSizePx = 56f;
        public const float DescIconSizePx = 96f;
        public const float InfluenceCenterIconSizePx = 32f;
        public const float EmblemSizePx = 50f;
        public const float EmblemOffsetPx = 10f; // 14x14 받침(70px) 가운데

        // 보드 (22x22 칸, 24x24 영향 테두리)
        public const float BoardCellDots = 22f;
        public const float BoardCellPx = BoardCellDots * DotToPx; // 110px
        public const float BoardInfluenceFrameDots = 24f;
        public const float BoardInfluenceFramePx = BoardInfluenceFrameDots * DotToPx; // 120px
        public const float BoardInfluenceAmountOffsetXDots = 18f; // 칸(17,4.5) -> 24x24 프레임 기준 (18,5.5)
        public const float BoardInfluenceAmountOffsetYDots = 5.5f;
        public const float BoardLevelCenterXDots = 18.6f;
        public const float BoardLevelCenterYDots = 18f;

        // 보관함 (6열 x 7줄 = 42칸)
        public const int StorageColumns = 6;
        public const int StorageRows = 7;
        public const int StorageSlotsPerPage = StorageColumns * StorageRows;
        public const float StorageSlotDots = 18f;
        public const float StorageSlotPx = StorageSlotDots * DotToPx; // 90px

        // 세트 현황 패널 (6줄 표시)
        public const int SetVisibleCount = 6;
        public const float SetItemStepDots = 22f;
        public const float SetItemStepPx = SetItemStepDots * DotToPx; // 110px
        public const float SetNameMaxWidthDots = 36f;
        public const float SetNameMaxWidthPx = SetNameMaxWidthDots * DotToPx; // 180px
        public const float SetBaseDots = 14f;

        // 떠 있는 유물 설명창 (바깥 외곽선 포함 112도트, 높이는 설명 길이에 따라 늘어난다)
        public const float TipWidthDots = 112f;
        public const float TipMinHeightDots = 104f;
        public const float TipMaxHeightDots = 208f;
        public const float TipDescTopDots = 38f;
        public const float TipGridMinTopDots = 70f;
        public const float TipGridGapDots = 5f;
        public const float TipBottomPaddingDots = 8f;
        public const float TipGrid3Dots = 26f;
        public const float TipGrid5Dots = 39f;
        public const float TipLegend3XDots = 43f;
        public const float TipLegend5XDots = 56f;
        public const float TipLegendYDots = 5f;
        public const float TipScreenMarginDots = 2f;
        public const float TipBoardGapDots = 13f;
        public const float TipSlotGapDots = 3f;
        public const float DescNameMaxWidthDots = 68f;
        public const float DescNameMaxWidthPx = DescNameMaxWidthDots * DotToPx; // 340px
        public const float DescWidthPx = 470f; // 94도트 * 5
        public const float DescLineStepPx = 36f;

        // 필터 창 (2열 x 7줄)
        public const int FilterColumns = 2;
        public const int FilterVisibleRows = 7;
        public const float FilterTabWidthDots = 55f;
        public const float FilterTabHeightDots = 13f;
        public const float FilterSetTabXDots = 241f;
        public const float FilterEffectTabXDots = 295f;
        public const float FilterTabYDots = 51f;
        public const float FilterSetTabLabelCenterXDots = 268.5f;
        public const float FilterEffectTabLabelCenterXDots = 322.5f;
        public const float FilterTabLabelCenterYDots = 57.6f;
        public const float FilterViewportXDots = 241f;
        public const float FilterViewportYDots = 70f;
        public const float FilterViewportWidthDots = 109f;
        public const float FilterViewportHeightDots = 118f;
        public const float FilterScrollHintXDots = 293f;
        public const float FilterScrollHintYDots = 190f;
        public const float FilterScrollHintWidthDots = 5f;
        public const float FilterScrollHintHeightDots = 3f;
        public const float FilterCellWidthDots = 53f;
        public const float FilterCellHeightDots = 16f;
        public const float FilterColStepDots = 56f;
        public const float FilterRowStepDots = 17f;
        public const float FilterBaseDots = 14f;
        public const float FilterBaseOffsetDots = 1f;
        public const float FilterNameXDots = 17f;
        public const float FilterNameCenterYDots = 8f;
        public const float FilterButtonLabelMaxWidthDots = 32f;
        public const float FilterButtonLabelMaxWidthPx = FilterButtonLabelMaxWidthDots * DotToPx; // 160px
        public const float FilterOptionLabelMaxWidthDots = 36f;
        public const float FilterOptionLabelMaxWidthPx = FilterOptionLabelMaxWidthDots * DotToPx; // 180px

        // 분해 창 (22x22 칸, 8열 x 5줄 = 40칸)
        public const int DismantleColumns = 8;
        public const int DismantleRows = 5;
        public const int DismantleSlotsPerPage = DismantleColumns * DismantleRows;
        public const float DismantleSlotDots = 22f;
        public const float DismantleSlotPx = DismantleSlotDots * DotToPx; // 110px
        public const float DismantleGoldGapPx = 4f * DotToPx; // 20px

        // 세트 툴팁 (바깥 외곽선 포함 130도트)
        public const float SetTooltipTotalWidthDots = 130f;
        public const float SetTooltipTotalWidthPx = SetTooltipTotalWidthDots * DotToPx; // 650px
        public const float SetTooltipBodyWidthDots = 114f;
        public const float SetTooltipBodyWidthPx = SetTooltipBodyWidthDots * DotToPx; // 570px
        public const float SetTooltipTitleMaxWidthDots = 74f;
        public const float SetTooltipTitleMaxWidthPx = SetTooltipTitleMaxWidthDots * DotToPx; // 370px
        public const float SetTooltipBodyTopDots = 28f; // 첫 줄 중심 y=31도트
        public const float SetTooltipBottomPaddingDots = 10f;
        public const float SetTooltipIndentPx = 50f;

        public static float Dots(float dots) => dots * DotToPx;
    }

    /// <summary>유물창 공통 글자 크기(36→24 단계 축소 후 말줄임)와 등급 표시 도우미.</summary>
    public static class RelicWindowTextUtility
    {
        public const float LargeFontSize = 36f;
        public const float SmallFontSize = 24f;
        public const float TitleFontSize = 30f; // Galmuri9 3배 (판 제목·쪽 표시)
        // Galmuri11 SDF (pointSize=90, lineHeight=120) 기준: 24px에서 줄 간격 36px (+4px)
        public const float LineSpacing24To36 = 16.6667f;

        public static readonly Color32 RarityCommonColor = new Color32(0xA9, 0xB4, 0xBD, 0xFF);    // #A9B4BD
        public static readonly Color32 RarityUncommonColor = new Color32(0x3C, 0xF0, 0x7E, 0xFF);  // #3CF07E
        public static readonly Color32 RarityRareColor = new Color32(0x55, 0xBD, 0xFF, 0xFF);      // #55BDFF
        public static readonly Color32 RarityEpicColor = new Color32(0xC7, 0x7D, 0xFF, 0xFF);      // #C77DFF
        public static readonly Color32 RarityLegendaryColor = new Color32(0xFF, 0xC9, 0x4A, 0xFF); // #FFC94A

        /// <summary>36px로 먼저 배치해 폭을 넘으면 24px로 한 단계 줄이고, 그래도 넘으면 말줄임을 적용한다.</summary>
        public static bool FitStepText(TMP_Text label, string text, float maxWidth, bool allow36 = true)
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
                if (preferred36 <= maxWidth + 0.5f)
                {
                    return false;
                }
            }

            label.fontSize = SmallFontSize;
            float preferred24 = label.GetPreferredValues(label.text).x;
            return preferred24 > maxWidth + 0.5f;
        }

        /// <summary>쪽 화살표와 "1 / 3" 표시를 갱신한다. 더 넘길 수 없는 쪽의 화살표는 비활성 그림이 된다.</summary>
        public static void SetPagerState(Button previous, Button next, TMP_Text label, int page, int pageCount)
        {
            SetPagerButton(previous, page > 0);
            SetPagerButton(next, page + 1 < pageCount);
            if (label != null) label.text = $"{page + 1} / {pageCount}";
        }

        private static void SetPagerButton(Button button, bool interactable)
        {
            if (button == null) return;
            button.interactable = interactable;
            button.GetComponent<RelicWindowButtonVisual>()?.Refresh();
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
                _ => RarityCommonColor
            };
        }

        public static string GetRarityColorHex(Rarity rarity)
        {
            return rarity switch
            {
                Rarity.Common => "#A9B4BD",
                Rarity.Uncommon => "#3CF07E",
                Rarity.Rare => "#55BDFF",
                Rarity.Epic => "#C77DFF",
                Rarity.Legendary => "#FFC94A",
                _ => "#A9B4BD"
            };
        }

        /// <summary>효과 필터 탭에 표시할 18개 효과의 고정 순서입니다.</summary>
        public static readonly RelicKeyword[] OrderedFilterKeywords =
        {
            RelicKeyword.Attack,
            RelicKeyword.AttackSpeed,
            RelicKeyword.Critical,
            RelicKeyword.Health,
            RelicKeyword.Defense,
            RelicKeyword.Movement,
            RelicKeyword.SkillGain,
            RelicKeyword.SkillPower,
            RelicKeyword.Mana,
            RelicKeyword.Projectile,
            RelicKeyword.Summon,
            RelicKeyword.Charge,
            RelicKeyword.Range,
            RelicKeyword.StatusEffect,
            RelicKeyword.Placement,
            RelicKeyword.WeaponSpecific,
            RelicKeyword.Boss,
            RelicKeyword.Gold,
        };

        public static string GetFilterTabDisplayName(bool isEffectTab)
        {
            return isEffectTab
                ? LocalizationText.Get(LocalizationTables.UI, "ui.relic.filter_tab_effect", "효과", "Effect")
                : LocalizationText.Get(LocalizationTables.UI, "ui.relic.filter_tab_set", "세트", "Set");
        }

        public static string GetKeywordLocalizationKey(RelicKeyword keyword)
        {
            return keyword switch
            {
                RelicKeyword.Attack => "ui.relic.keyword.attack",
                RelicKeyword.AttackSpeed => "ui.relic.keyword.attack_speed",
                RelicKeyword.Critical => "ui.relic.keyword.critical",
                RelicKeyword.Health => "ui.relic.keyword.health",
                RelicKeyword.Defense => "ui.relic.keyword.defense",
                RelicKeyword.Movement => "ui.relic.keyword.movement",
                RelicKeyword.SkillGain => "ui.relic.keyword.skill_gain",
                RelicKeyword.SkillPower => "ui.relic.keyword.skill_power",
                RelicKeyword.Mana => "ui.relic.keyword.mana",
                RelicKeyword.Projectile => "ui.relic.keyword.projectile",
                RelicKeyword.Summon => "ui.relic.keyword.summon",
                RelicKeyword.Charge => "ui.relic.keyword.charge",
                RelicKeyword.Range => "ui.relic.keyword.range",
                RelicKeyword.StatusEffect => "ui.relic.keyword.status_effect",
                RelicKeyword.Placement => "ui.relic.keyword.placement",
                RelicKeyword.WeaponSpecific => "ui.relic.keyword.weapon_specific",
                RelicKeyword.Boss => "ui.relic.keyword.boss",
                RelicKeyword.Gold => "ui.relic.keyword.gold",
                _ => string.Empty
            };
        }

        public static (string korean, string english) GetKeywordFallbackNames(RelicKeyword keyword)
        {
            return keyword switch
            {
                RelicKeyword.Attack => ("공격력", "Attack"),
                RelicKeyword.AttackSpeed => ("공격 속도", "Attack Speed"),
                RelicKeyword.Critical => ("치명타", "Critical"),
                RelicKeyword.Health => ("체력 · 회복", "Health"),
                RelicKeyword.Defense => ("방어 · 보호막", "Defense"),
                RelicKeyword.Movement => ("이동 · 대시", "Movement"),
                RelicKeyword.SkillGain => ("스킬 획득", "Gain Skill"),
                RelicKeyword.SkillPower => ("스킬 강화", "Skill Power"),
                RelicKeyword.Mana => ("마나", "Mana"),
                RelicKeyword.Projectile => ("투사체", "Projectile"),
                RelicKeyword.Summon => ("소환", "Summon"),
                RelicKeyword.Charge => ("차징", "Charge"),
                RelicKeyword.Range => ("효과 범위", "Area"),
                RelicKeyword.StatusEffect => ("상태이상", "Status"),
                RelicKeyword.Placement => ("배치", "Placement"),
                RelicKeyword.WeaponSpecific => ("무기 전용", "Weapon"),
                RelicKeyword.Boss => ("보스", "Boss"),
                RelicKeyword.Gold => ("골드 · 상점", "Gold"),
                _ => (string.Empty, string.Empty)
            };
        }

        public static string GetKeywordDisplayName(RelicKeyword keyword)
        {
            string key = GetKeywordLocalizationKey(keyword);
            if (string.IsNullOrEmpty(key)) return string.Empty;
            var (kr, en) = GetKeywordFallbackNames(keyword);
            return LocalizationText.Get(LocalizationTables.UI, key, kr, en);
        }

        /// <summary>필터 버튼(최대 160px)에 표시할 효과 이름. 영어 공격 속도만 "Atk Speed"로 줄여 표시한다.</summary>
        public static string GetKeywordButtonDisplayName(RelicKeyword keyword)
        {
            if (keyword == RelicKeyword.AttackSpeed)
            {
                return LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.relic.keyword_button.attack_speed",
                    "공격 속도",
                    "Atk Speed");
            }
            return GetKeywordDisplayName(keyword);
        }
    }
}
