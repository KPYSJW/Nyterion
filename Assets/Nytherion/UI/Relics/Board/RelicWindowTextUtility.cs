using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using TMPro;
using UnityEngine;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>유물창 5배(1도트=5px, 창 1550x920, 화면 원점 185,80px) 공용 배치 상수.</summary>
    public static class RelicWindowLayout
    {
        public const float DotToPx = 5f;
        public static readonly Vector2 WindowOriginDots = new Vector2(37f, 16f); // (185, 80) px

        // 유물 아이콘 및 세트 문양 크기 (px 고정)
        public const float StorageIconSizePx = 64f;
        public const float EquippedIconSizePx = 64f;
        public const float DragIconSizePx = 64f;
        public const float DismantleIconSizePx = 64f;
        public const float DescIconSizePx = 96f;
        public const float InfluenceCenterIconSizePx = 32f;
        public const float EmblemSizePx = 56f;

        // 보드 (18x18 칸, 20x20 영향 테두리)
        public const float BoardCellDots = 18f;
        public const float BoardCellPx = BoardCellDots * DotToPx; // 90px
        public const float BoardInfluenceFrameDots = 20f;
        public const float BoardInfluenceFramePx = BoardInfluenceFrameDots * DotToPx; // 100px
        public const float BoardInfluenceAmountOffsetXDots = 14.5f; // 칸(13.5,3.5) -> 20x20 프레임 기준 (14.5,4.5)
        public const float BoardInfluenceAmountOffsetYDots = 4.5f;
        public const float BoardLevelCenterXDots = 15.4f;
        public const float BoardLevelCenterYDots = 14.6f;

        // 보관함 (19열 x 2줄 = 38칸)
        public const int StorageColumns = 19;
        public const int StorageRows = 2;
        public const int StorageSlotsPerPage = StorageColumns * StorageRows;
        public const float StorageSlotDots = 14f;
        public const float StorageSlotPx = StorageSlotDots * DotToPx; // 70px

        // 세트 현황 패널 (5줄 표시)
        public const int SetVisibleCount = 5;
        public const float SetItemStepDots = 17f;
        public const float SetItemStepPx = SetItemStepDots * DotToPx; // 85px
        public const float SetNameMaxWidthDots = 51f;
        public const float SetNameMaxWidthPx = SetNameMaxWidthDots * DotToPx; // 255px
        public const float SetBaseDots = 15f;
        public const float SetEmblemOffsetPx = 9f;

        // 설명 패널 및 영향 격자 범례 (화면 도트 = 창 도트 + (37, 16))
        public const float DescNameMaxWidthDots = 60f;
        public const float DescNameMaxWidthPx = DescNameMaxWidthDots * DotToPx; // 300px
        public const float DescWidthPx = 410f; // 82도트 * 5
        public const float DescLineStepPx = 36f;
        public const int DescVisibleLinesWithGrid = 4;  // 144px
        public const int DescVisibleLinesNoGrid = 8;    // 288px
        public const float DescLegend3XDots = 37f + 251f;
        public const float DescLegend3YDots = 16f + 86f;
        public const float DescLegend5XDots = 37f + 255f;
        public const float DescLegend5YDots = 16f + 86f;

        // 필터 창
        public const float FilterCellWidthDots = 69f;
        public const float FilterCellHeightDots = 18f;
        public const float FilterColStepDots = 70f;
        public const float FilterRowStepDots = 21f;
        public const float FilterBaseDots = 15f;
        public const float FilterEmblemOffsetPx = 9f;
        public const float FilterEmblemSizePx = EmblemSizePx;
        public const float FilterRowBgXDots = 8f;
        public const float FilterRowBgYDots = 1f;
        public const float FilterRowBgWidthDots = 60f;
        public const float FilterRowBgHeightDots = 13f;
        public const float FilterNameXDots = 19f;
        public const float FilterNameCenterYDots = 7.5f;
        public const float FilterButtonLabelMaxWidthDots = 29f;
        public const float FilterButtonLabelMaxWidthPx = FilterButtonLabelMaxWidthDots * DotToPx; // 145px
        public const float FilterOptionLabelMaxWidthDots = 47f;
        public const float FilterOptionLabelMaxWidthPx = FilterOptionLabelMaxWidthDots * DotToPx; // 235px

        // 분해 창 (18x18 칸, 최대 4탭)
        public const float DismantleSlotDots = 18f;
        public const float DismantleSlotPx = DismantleSlotDots * DotToPx; // 90px
        public const int DismantleMaxVisibleTabs = 4;
        public const float DismantleTabLocalStartXDots = 8f; // 19 - 11
        public const float DismantleTabStepXDots = 19f;
        public const float DismantleTabWidthDots = 18f;
        public const float DismantleGoldGapDots = 5f;
        public const float DismantleGoldGapPx = DismantleGoldGapDots * DotToPx; // 25px

        // 세트 툴팁 (테두리 120도트 + 바깥 2도트x2 = 124도트)
        public const float SetTooltipBorderWidthDots = 120f;
        public const float SetTooltipOuterMarginDots = 2f;
        public const float SetTooltipTotalWidthDots = SetTooltipBorderWidthDots + SetTooltipOuterMarginDots * 2f; // 124도트
        public const float SetTooltipTotalWidthPx = SetTooltipTotalWidthDots * DotToPx; // 620px
        public const float SetTooltipBodyWidthDots = 104f;
        public const float SetTooltipBodyWidthPx = SetTooltipBodyWidthDots * DotToPx; // 520px
        public const float SetTooltipTitleMaxWidthDots = 73f;
        public const float SetTooltipTitleMaxWidthPx = SetTooltipTitleMaxWidthDots * DotToPx; // 365px
        public const float SetTooltipBodyTopDots = 27.5f; // 테두리 첫 줄 중심 y=28.5(스프라이트 30.5=152.5px) - 15px = 137.5px
        public const float SetTooltipBottomPaddingDots = 9f; // 내부 하단 7도트 + 바깥 2도트
        public const float SetTooltipIndentPx = 50f;

        public static float Dots(float dots) => dots * DotToPx;
    }

    /// <summary>유물창 공통 글자 크기(36→24 단계 축소 후 말줄임)와 등급 표시 도우미.</summary>
    public static class RelicWindowTextUtility
    {
        public const float LargeFontSize = 36f;
        public const float SmallFontSize = 24f;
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
    }
}
