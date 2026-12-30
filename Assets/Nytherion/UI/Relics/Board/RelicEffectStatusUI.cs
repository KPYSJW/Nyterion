using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>
    /// 세트와 초월 효과를 각각 전용 프리팹으로 표시한다.
    /// </summary>
    public sealed class RelicEffectStatusUI : MonoBehaviour
    {
        private static readonly Color InactiveColor = new Color32(128, 128, 128, 255);
        private static readonly Color[] SetTierNameColors =
        {
            new Color32(39, 232, 106, 255),
            new Color32(21, 154, 232, 255),
            new Color32(181, 65, 238, 255),
            new Color32(255, 196, 0, 255)
        };

        // 확정 유물창 단계별 받침·이름 색
        public static readonly Color32 WindowNoneColor = new Color32(0x9A, 0x9A, 0xA2, 0xFF);  // #9A9AA2
        public static readonly Color32[] WindowTierColors =
        {
            new Color32(0x3C, 0xF0, 0x7E, 0xFF), // Tier1 #3CF07E
            new Color32(0x4C, 0xB8, 0xF8, 0xFF), // Tier2 #4CB8F8
            new Color32(0xC7, 0x7D, 0xFF, 0xFF), // Tier3 #C77DFF
            new Color32(0xFF, 0xC9, 0x4A, 0xFF)  // Tier4 #FFC94A
        };

        public static Color32 GetWindowTierColor(int tierIndex)
        {
            return tierIndex < 0
                ? WindowNoneColor
                : WindowTierColors[Mathf.Min(tierIndex, WindowTierColors.Length - 1)];
        }

        private sealed class SetStatusDisplayData
        {
            public RelicSetBonusData Source { get; }
            public Sprite Icon { get; }
            public string Label { get; }
            public string TooltipTitle { get; }
            public string TooltipBody { get; }
            public string TooltipCount { get; }
            public Color NameColor { get; }
            public int TierIndex { get; }

            public SetStatusDisplayData(
                RelicSetBonusData source,
                Sprite icon,
                string label,
                string tooltipTitle,
                string tooltipBody,
                Color nameColor,
                int tierIndex = -1,
                string tooltipCount = null)
            {
                Source = source;
                Icon = icon;
                Label = label;
                TooltipTitle = tooltipTitle;
                TooltipBody = tooltipBody;
                TooltipCount = tooltipCount;
                NameColor = nameColor;
                TierIndex = tierIndex;
            }
        }

        private sealed class TranscendenceStatusDisplayData
        {
            public RelicTranscendenceData Source { get; }
            public Sprite Icon { get; }
            public string Label { get; }
            public string TooltipTitle { get; }
            public string TooltipBody { get; }
            public Color NameColor { get; }
            public IReadOnlyList<Sprite> RequirementIcons { get; }

            public TranscendenceStatusDisplayData(
                RelicTranscendenceData source,
                Sprite icon,
                string label,
                string tooltipTitle,
                string tooltipBody,
                Color nameColor,
                IReadOnlyList<Sprite> requirementIcons)
            {
                Source = source;
                Icon = icon;
                Label = label;
                TooltipTitle = tooltipTitle;
                TooltipBody = tooltipBody;
                NameColor = nameColor;
                RequirementIcons = requirementIcons;
            }
        }

        private readonly List<RelicSetEffectStatusEntryUI> setEntries =
            new List<RelicSetEffectStatusEntryUI>();
        private readonly List<RelicTranscendenceEffectStatusEntryUI> transcendenceEntries =
            new List<RelicTranscendenceEffectStatusEntryUI>();

        private RelicManager relicManager;
        private RectTransform setStatusPanel;
        private RectTransform transcendenceStatusPanel;
        private GameObject setEntryPrefab;
        private GameObject transcendenceEntryPrefab;
        private RelicTooltip tooltip;
        private readonly List<RelicSetBonusData> displayedSets = new List<RelicSetBonusData>();
        private readonly List<RelicTranscendenceData> displayedTranscendences = new List<RelicTranscendenceData>();
        private bool initialized;
        private bool isLocalizationSubscribed;

        // 확정 유물창 세트 패널 상태
        private bool isWindowMode;
        private TextMeshProUGUI windowTitleLabel;
        private GameObject windowScrollHint;
        private int windowScrollIndex;
        private const int WindowVisibleSetCount = RelicWindowLayout.SetVisibleCount;
        private const float WindowItemStepPx = RelicWindowLayout.SetItemStepPx; // 17도트 = 85px

        public void Initialize(
            RelicManager manager,
            RectTransform assignedSetStatusPanel,
            RectTransform assignedTranscendenceStatusPanel,
            GameObject assignedSetEntryPrefab,
            GameObject assignedTranscendenceEntryPrefab,
            RelicTooltip assignedTooltip)
        {
            if (initialized) return;

            if (manager == null || assignedSetStatusPanel == null ||
                assignedSetEntryPrefab == null || assignedTooltip == null)
            {
                Debug.LogWarning(
                    "[RelicEffectStatusUI] GameSceneUIRefs의 현황 Panel, 세트 항목 프리팹 또는 RelicTooltip 참조가 비어 있습니다.");
                return;
            }

            relicManager = manager;
            setStatusPanel = assignedSetStatusPanel;
            transcendenceStatusPanel = assignedTranscendenceStatusPanel;
            setEntryPrefab = assignedSetEntryPrefab;
            transcendenceEntryPrefab = assignedTranscendenceEntryPrefab;
            tooltip = assignedTooltip;
            isWindowMode = tooltip.IsFixedWindowPanel;

            if (isWindowMode)
            {
                Transform panelRoot = setStatusPanel.parent != null ? setStatusPanel.parent.parent : null;
                if (panelRoot != null)
                {
                    windowTitleLabel = panelRoot.Find("Title")?.GetComponent<TextMeshProUGUI>();
                    windowScrollHint = panelRoot.Find("ScrollHint")?.gameObject;
                    RelicWindowScrollRelay relay = panelRoot.GetComponent<RelicWindowScrollRelay>();
                    if (relay == null) relay = panelRoot.gameObject.AddComponent<RelicWindowScrollRelay>();
                    relay.Bind(ScrollWindowSets);
                }
            }

            tooltip.EffectPreviewChanged += Refresh;

            relicManager.OnRelicStateChanged += Refresh;
            LocalizationText.LanguageChanged += OnTemporaryLanguageChanged;

            if (LocalizationText.IsConfigured)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                isLocalizationSubscribed = true;
            }
            initialized = true;
            Refresh();
        }

        private void ScrollWindowSets(int delta)
        {
            int maxScroll = Mathf.Max(0, displayedSets.Count - WindowVisibleSetCount);
            if (maxScroll == 0) return;
            int next = Mathf.Clamp(windowScrollIndex + delta, 0, maxScroll);
            if (next == windowScrollIndex) return;
            windowScrollIndex = next;
            ApplyWindowScroll();
        }

        private void ApplyWindowScroll()
        {
            if (!isWindowMode || setStatusPanel == null) return;
            int maxScroll = Mathf.Max(0, displayedSets.Count - WindowVisibleSetCount);
            windowScrollIndex = Mathf.Clamp(windowScrollIndex, 0, maxScroll);
            setStatusPanel.anchoredPosition = new Vector2(0f, windowScrollIndex * WindowItemStepPx);
            if (windowScrollHint != null)
            {
                windowScrollHint.SetActive(windowScrollIndex + WindowVisibleSetCount < displayedSets.Count);
            }
        }

        private void OnDestroy()
        {
            if (tooltip != null) tooltip.EffectPreviewChanged -= Refresh;
            LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }

            if (relicManager != null)
            {
                relicManager.OnRelicStateChanged -= Refresh;
            }

            RemoveSetEntries();
            RemoveTranscendenceEntries();
        }

        private void OnLocaleChanged(Locale _)
        {
            Refresh();
        }

        private void OnTemporaryLanguageChanged()
        {
            Refresh();
        }

        public void Refresh()
        {
            if (!initialized || relicManager == null) return;

            if (isWindowMode && windowTitleLabel != null)
            {
                windowTitleLabel.text = LocalizationText.Get(
                    LocalizationTables.UI, "ui.relic.set_effects_title", "세트 효과", "Set Effects");
            }

            HashSet<RelicSetBonusData> equippedSets = new HashSet<RelicSetBonusData>(
                relicManager.GetEquippedRelics()
                    .Where(relic => relic != null && relic.synergySetBonusData != null)
                    .Select(relic => relic.synergySetBonusData));
            RelicSetBonusData previewSet = tooltip.PreviewSet;
            // 이미 표시하던 항목만 마지막 장착 유물을 드래그하는 동안 유지한다.
            if (tooltip.IsDraggingEffectPreview && tooltip.IsDecreasePreview &&
                previewSet != null && displayedSets.Contains(previewSet))
            {
                equippedSets.Add(previewSet);
            }

            List<SetStatusDisplayData> setDisplays = equippedSets
                .OrderBy(setBonus => setBonus.DisplayName)
                .Select(setBonus =>
                {
                    int tierIndex = setBonus.GetActiveTierIndex(relicManager);
                    int equippedCount = setBonus.GetEquippedCount(relicManager);
                    int maxRequired = setBonus.GetMaximumActivationCount();
                    if (isWindowMode)
                    {
                        return new SetStatusDisplayData(
                            setBonus,
                            setBonus.WindowEmblem,
                            setBonus.DisplayName,
                            setBonus.DisplayName,
                            setBonus.BuildWindowTooltipText(relicManager),
                            GetWindowTierColor(tierIndex),
                            tierIndex,
                            $"{equippedCount}/{maxRequired}");
                    }
                    return new SetStatusDisplayData(
                        setBonus,
                        setBonus.statusIcon,
                        $"{setBonus.DisplayName} ({equippedCount})",
                        setBonus.DisplayName,
                        setBonus.BuildTooltipText(relicManager),
                        GetSetNameColor(tierIndex),
                        tierIndex);
                })
                .ToList();

            UpdateSetEntries(setDisplays);

            if (!isWindowMode && transcendenceStatusPanel != null && transcendenceEntryPrefab != null)
            {
                HashSet<RelicTranscendenceData> transcendenceEffects = new HashSet<RelicTranscendenceData>();
                foreach (RelicSetBonusData setBonus in equippedSets)
                {
                    if (setBonus?.linkedTranscendenceEffects == null) continue;

                    foreach (RelicTranscendenceData transcendence in setBonus.linkedTranscendenceEffects)
                    {
                        if (transcendence != null)
                        {
                            transcendenceEffects.Add(transcendence);
                        }
                    }
                }

                List<TranscendenceStatusDisplayData> transcendenceDisplays = transcendenceEffects
                    .OrderBy(effect => effect.DisplayName)
                    .Select(BuildTranscendenceDisplayData)
                    .ToList();

                UpdateTranscendenceEntries(transcendenceDisplays);
            }

            UpdateHighlights(previewSet);
            if (isWindowMode)
            {
                ApplyWindowScroll();
            }
            else
            {
                RebuildStatusLayouts();
            }
        }

        private void UpdateHighlights(RelicSetBonusData hoveredSet)
        {
            for (int i = 0; i < setEntries.Count; i++)
            {
                setEntries[i].SetHighlighted(hoveredSet != null && i < displayedSets.Count &&
                                             displayedSets[i] == hoveredSet, tooltip.IsDecreasePreview);
            }

            for (int i = 0; i < transcendenceEntries.Count; i++)
            {
                bool related = hoveredSet != null && i < displayedTranscendences.Count &&
                               hoveredSet.linkedTranscendenceEffects != null &&
                               hoveredSet.linkedTranscendenceEffects.Contains(displayedTranscendences[i]);
                transcendenceEntries[i].SetHighlighted(related, tooltip.IsDecreasePreview);
            }
        }

        private void RebuildStatusLayouts()
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(setStatusPanel);
            LayoutRebuilder.ForceRebuildLayoutImmediate(transcendenceStatusPanel);

            foreach (RelicTranscendenceEffectStatusEntryUI entry in transcendenceEntries)
            {
                entry.RebuildLayout();
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(transcendenceStatusPanel);
        }

        private static Color GetSetNameColor(int tierIndex)
        {
            return tierIndex < 0
                ? InactiveColor
                : SetTierNameColors[Mathf.Min(tierIndex, SetTierNameColors.Length - 1)];
        }

        private TranscendenceStatusDisplayData BuildTranscendenceDisplayData(
            RelicTranscendenceData transcendence)
        {
            return new TranscendenceStatusDisplayData(
                transcendence,
                transcendence.statusIcon,
                transcendence.DisplayName,
                transcendence.DisplayName,
                transcendence.BuildTooltipText(relicManager, true),
                transcendence.IsActive(relicManager) ? transcendence.nameColor : InactiveColor,
                transcendence.requirements?.Select(requirement => requirement?.setBonusData?.statusIcon).ToArray());
        }

        private void UpdateSetEntries(IReadOnlyList<SetStatusDisplayData> displayData)
        {
            displayedSets.Clear();
            displayedSets.AddRange(displayData.Select(data => data.Source));
            while (setEntries.Count < displayData.Count)
            {
                GameObject entryObject = Instantiate(setEntryPrefab, setStatusPanel, false);
                entryObject.name = "SetEffectStatusEntry";
                entryObject.SetActive(true);

                RelicSetEffectStatusEntryUI entry =
                    entryObject.GetComponent<RelicSetEffectStatusEntryUI>();
                if (entry == null)
                {
                    entry = entryObject.AddComponent<RelicSetEffectStatusEntryUI>();
                }

                if (!entry.Initialize(tooltip))
                {
                    Destroy(entryObject);
                    Debug.LogError(
                        "[RelicEffectStatusUI] 세트 현황 프리팹에서 Image 또는 TextMeshProUGUI를 찾을 수 없습니다.");
                    return;
                }

                setEntries.Add(entry);
            }

            while (setEntries.Count > displayData.Count)
            {
                int lastIndex = setEntries.Count - 1;
                RelicSetEffectStatusEntryUI entry = setEntries[lastIndex];
                setEntries.RemoveAt(lastIndex);
                DestroyEntry(entry);
            }

            for (int i = 0; i < displayData.Count; i++)
            {
                SetStatusDisplayData data = displayData[i];
                if (isWindowMode)
                {
                    RectTransform entryRect = (RectTransform)setEntries[i].transform;
                    entryRect.anchoredPosition = new Vector2(0f, -i * WindowItemStepPx);
                }
                setEntries[i].Bind(data.Icon, data.Label, data.TooltipTitle, data.TooltipBody,
                    data.NameColor, data.Source.IsAnyTierActive(relicManager), data.TierIndex, data.TooltipCount);
            }
        }

        private void UpdateTranscendenceEntries(
            IReadOnlyList<TranscendenceStatusDisplayData> displayData)
        {
            displayedTranscendences.Clear();
            displayedTranscendences.AddRange(displayData.Select(data => data.Source));
            while (transcendenceEntries.Count < displayData.Count)
            {
                GameObject entryObject = Instantiate(
                    transcendenceEntryPrefab,
                    transcendenceStatusPanel,
                    false);
                entryObject.name = "TranscendenceEffectStatusEntry";
                entryObject.SetActive(true);

                RelicTranscendenceEffectStatusEntryUI entry =
                    entryObject.GetComponent<RelicTranscendenceEffectStatusEntryUI>();
                if (entry == null)
                {
                    entry = entryObject.AddComponent<RelicTranscendenceEffectStatusEntryUI>();
                }

                if (!entry.Initialize(tooltip))
                {
                    Destroy(entryObject);
                    Debug.LogError(
                        "[RelicEffectStatusUI] 초월 현황 프리팹의 Header 구조가 올바르지 않습니다.");
                    return;
                }

                transcendenceEntries.Add(entry);
            }

            while (transcendenceEntries.Count > displayData.Count)
            {
                int lastIndex = transcendenceEntries.Count - 1;
                RelicTranscendenceEffectStatusEntryUI entry = transcendenceEntries[lastIndex];
                transcendenceEntries.RemoveAt(lastIndex);
                DestroyEntry(entry);
            }

            for (int i = 0; i < displayData.Count; i++)
            {
                TranscendenceStatusDisplayData data = displayData[i];
                transcendenceEntries[i].Bind(
                    data.Icon,
                    data.Label,
                    data.TooltipTitle,
                    data.TooltipBody,
                    data.NameColor,
                    data.RequirementIcons,
                    data.Source.IsActive(relicManager));
            }
        }

        private void RemoveSetEntries()
        {
            foreach (RelicSetEffectStatusEntryUI entry in setEntries)
            {
                DestroyEntry(entry);
            }

            setEntries.Clear();
        }

        private void RemoveTranscendenceEntries()
        {
            foreach (RelicTranscendenceEffectStatusEntryUI entry in transcendenceEntries)
            {
                DestroyEntry(entry);
            }

            transcendenceEntries.Clear();
        }

        private static void DestroyEntry(Component entry)
        {
            if (entry == null) return;
            entry.gameObject.SetActive(false);
#if UNITY_EDITOR
            if (!Application.isPlaying) { DestroyImmediate(entry.gameObject); return; }
#endif
            Destroy(entry.gameObject);
        }
    }

    public sealed class RelicTranscendenceEffectStatusEntryUI : MonoBehaviour
    {
        private Image iconImage;
        private Image highlightIcon;
        private Image decreaseIcon;
        private TextMeshProUGUI labelText;
        private RelicStatusTooltipTrigger headerTooltipTrigger;
        private RelicTooltip tooltip;
        private Color defaultLabelColor;
        private bool initialized;

        public bool Initialize(RelicTooltip assignedTooltip)
        {
            if (initialized) return true;

            Transform header = transform.Find("Header");
            highlightIcon = header?.Find("HighlightIcon")?.GetComponent<Image>();
            decreaseIcon = header?.Find("HighlightIcon/DecreaseIcon")?.GetComponent<Image>();
            Transform iconTransform = header?.Find("Icon");
            Transform textTransform = header?.Find("Text (TMP)");

            iconImage = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
            labelText = textTransform != null
                ? textTransform.GetComponent<TextMeshProUGUI>()
                : null;
            tooltip = assignedTooltip;

            if (header != null)
            {
                headerTooltipTrigger = header.GetComponent<RelicStatusTooltipTrigger>();
                if (headerTooltipTrigger == null)
                {
                    headerTooltipTrigger = header.gameObject.AddComponent<RelicStatusTooltipTrigger>();
                }
            }

            initialized = iconImage != null && labelText != null &&
                          tooltip != null && headerTooltipTrigger != null &&
                          headerTooltipTrigger.Initialize(tooltip);
            if (initialized) defaultLabelColor = labelText.color;
            return initialized;
        }

        public void SetHighlighted(bool highlighted, bool decrease)
        {
            if (highlightIcon != null) highlightIcon.enabled = highlighted && !decrease;
            if (decreaseIcon != null) decreaseIcon.enabled = highlighted && decrease;
        }

        public void Bind(
            Sprite icon,
            string label,
            string title,
            string body,
            Color? nameColor = null,
            IReadOnlyList<Sprite> requirementIcons = null,
            bool isActive = true)
        {
            if (!initialized) return;

            RelicStatusIconUtility.Apply(iconImage, icon);
            iconImage.color = isActive ? Color.white : new Color32(128, 128, 128, 255);
            labelText.text = label;
            labelText.color = nameColor ?? defaultLabelColor;
            headerTooltipTrigger.Bind(title, body, true, labelText.color, icon, requirementIcons);

            RebuildLayout();
        }

        public void RebuildLayout()
        {
            if (!initialized) return;

            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
        }

        private void OnDisable()
        {
            tooltip?.Hide();
        }
    }

    public sealed class RelicStatusTooltipTrigger : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        private RelicTooltip tooltip;
        private string tooltipTitle;
        private string tooltipBody;
        private bool isTranscendence;
        private Color? tooltipTitleColor;
        private Sprite tooltipIcon;
        private IReadOnlyList<Sprite> tooltipRequirementIcons;
        private bool hovering;
        private bool initialized;

        public bool Initialize(RelicTooltip assignedTooltip)
        {
            if (initialized) return tooltip != null;

            tooltip = assignedTooltip;
            initialized = tooltip != null;
            return initialized;
        }

        public void Bind(string title, string body, bool isTranscendence = false,
            Color? titleColor = null, Sprite icon = null, IReadOnlyList<Sprite> requirementIcons = null)
        {
            tooltipTitle = title;
            tooltipBody = body;
            this.isTranscendence = isTranscendence;
            tooltipTitleColor = titleColor;
            tooltipIcon = icon;
            tooltipRequirementIcons = requirementIcons;
            if (hovering) tooltip.ShowStatus(tooltipTitle, tooltipBody, isTranscendence, tooltipTitleColor, tooltipIcon, tooltipRequirementIcons);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!initialized) return;
            hovering = true;
            tooltip.ShowStatus(tooltipTitle, tooltipBody, isTranscendence, tooltipTitleColor, tooltipIcon, tooltipRequirementIcons);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovering = false;
            tooltip?.Hide();
        }

        private void OnDisable()
        {
            hovering = false;
            tooltip?.Hide();
        }
    }

    internal static class RelicStatusIconUtility
    {
        public static void Apply(Image image, Sprite icon)
        {
            if (image == null) return;

            if (icon != null)
            {
                image.sprite = icon;
            }

            image.preserveAspect = true;
            image.enabled = image.sprite != null;
        }
    }
}
