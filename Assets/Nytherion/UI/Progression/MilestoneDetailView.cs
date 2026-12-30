using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Nytherion.UI.Progression
{
    /// <summary>진열장 업적창 하단 설명칸을 표시한다.</summary>
    public class MilestoneDetailView : MonoBehaviour
    {
        public const int BarPixelSteps = 50;
        public const float RewardHeaderLeftX = 1044f;
        public const float RewardRightEdgeX = 1506f;
        public const float RewardValueGap = 24f;

        private static readonly Color32 SilhouetteColor = new Color32(106, 84, 68, 255);    // #6a5444
        private static readonly Color32 NameColor = new Color32(240, 228, 208, 255);        // #f0e4d0
        private static readonly Color32 DescriptionColor = new Color32(192, 168, 140, 255); // #c0a88c
        private static readonly Color32 ProgressColor = new Color32(240, 228, 208, 255);    // #f0e4d0
        private static readonly Color32 RewardHeaderColor = new Color32(192, 168, 140, 255);// #c0a88c
        private static readonly Color32 RewardValueColor = new Color32(232, 180, 104, 255); // #e8b468

        [Header("UI Components")]
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private Image progressBarFillImage;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private TextMeshProUGUI rewardHeaderText;
        [SerializeField] private TextMeshProUGUI rewardValueText;

        [Header("Visual Assets")]
        [SerializeField] private Material silhouetteMaterial;

        private MilestoneData currentMilestone;
        private bool currentCompleted;
        private int currentValue;
        private int currentTarget = 1;
        private Material activeSilhouetteMaterial;
        private bool localeSubscribed;

        public MilestoneData CurrentMilestone => currentMilestone;
        public bool IsCompleted => currentCompleted;
        public Image IconImage => iconImage;
        public TextMeshProUGUI NameText => nameText;
        public TextMeshProUGUI DescriptionText => descriptionText;
        public Image ProgressBarFillImage => progressBarFillImage;
        public TextMeshProUGUI ProgressText => progressText;
        public TextMeshProUGUI RewardHeaderText => rewardHeaderText;
        public TextMeshProUGUI RewardValueText => rewardValueText;

        private void OnEnable()
        {
            LocalizationText.LanguageChanged += HandleLanguageChanged;
            if (LocalizationText.IsConfigured)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                localeSubscribed = true;
            }
        }

        private void OnDisable()
        {
            LocalizationText.LanguageChanged -= HandleLanguageChanged;
            if (localeSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                localeSubscribed = false;
            }
        }

        public void Show(
            MilestoneData milestone,
            bool isCompleted,
            int currentVal,
            int targetVal,
            Material overrideSilhouetteMaterial = null)
        {
            currentMilestone = milestone;
            currentCompleted = isCompleted;
            currentTarget = Mathf.Max(1, targetVal);
            currentValue = isCompleted ? currentTarget : Mathf.Clamp(currentVal, 0, currentTarget);
            activeSilhouetteMaterial = overrideSilhouetteMaterial != null ? overrideSilhouetteMaterial : silhouetteMaterial;

            if (currentMilestone == null)
            {
                Clear();
                return;
            }

            RefreshContent();
        }

        public void Clear()
        {
            currentMilestone = null;
            currentCompleted = false;
            currentValue = 0;
            currentTarget = 1;

            if (iconImage != null) iconImage.gameObject.SetActive(false);
            if (nameText != null) nameText.text = string.Empty;
            if (descriptionText != null) descriptionText.text = string.Empty;
            if (progressBarFillImage != null) progressBarFillImage.fillAmount = 0f;
            if (progressText != null) progressText.text = string.Empty;
            if (rewardValueText != null) rewardValueText.text = string.Empty;
        }

        private void OnLocaleChanged(Locale _) => HandleLanguageChanged();

        private void HandleLanguageChanged()
        {
            if (currentMilestone == null) return;
            RefreshContent();
        }

        public void RefreshContent()
        {
            if (currentMilestone == null) return;

            if (iconImage != null)
            {
                Sprite displayIcon = currentMilestone.DisplayIcon;
                iconImage.sprite = displayIcon;
                iconImage.preserveAspect = true;
                iconImage.gameObject.SetActive(displayIcon != null);
                if (currentCompleted)
                {
                    iconImage.material = null;
                    iconImage.color = Color.white;
                }
                else
                {
                    iconImage.material = activeSilhouetteMaterial != null ? activeSilhouetteMaterial : silhouetteMaterial;
                    iconImage.color = SilhouetteColor;
                }
            }

            if (nameText != null)
            {
                nameText.text = currentMilestone.DisplayTitle;
                nameText.color = NameColor;
            }

            if (descriptionText != null)
            {
                descriptionText.text = currentMilestone.Description;
                descriptionText.color = DescriptionColor;
            }

            if (progressBarFillImage != null)
            {
                if (currentCompleted)
                {
                    progressBarFillImage.fillAmount = 1f;
                }
                else
                {
                    float ratio = currentTarget > 0 ? Mathf.Clamp01((float)currentValue / currentTarget) : 0f;
                    int steps = Mathf.FloorToInt(BarPixelSteps * ratio);
                    progressBarFillImage.fillAmount = steps / (float)BarPixelSteps;
                }
            }

            if (progressText != null)
            {
                progressText.text = currentCompleted
                    ? LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.milestone_tooltip.chip.done",
                        "달성",
                        "Done")
                    : $"{currentValue} / {currentTarget}";
                progressText.color = ProgressColor;
            }

            float headerWidth = 0f;
            if (rewardHeaderText != null)
            {
                rewardHeaderText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.milestone_tooltip.reward.header",
                    "보상",
                    "Reward");
                rewardHeaderText.color = RewardHeaderColor;
                headerWidth = rewardHeaderText.GetPreferredValues(rewardHeaderText.text).x;
            }

            if (rewardValueText != null)
            {
                string rewardLine = BuildRewardValueText(currentMilestone, currentCompleted);
                rewardValueText.text = rewardLine;
                rewardValueText.color = RewardValueColor;
                rewardValueText.gameObject.SetActive(!string.IsNullOrEmpty(rewardLine));

                RectTransform valueRect = rewardValueText.rectTransform;
                float startX = RewardHeaderLeftX + headerWidth + RewardValueGap;
                float maxWidth = Mathf.Max(1f, RewardRightEdgeX - startX);
                Vector2 pos = valueRect.anchoredPosition;
                pos.x = startX;
                valueRect.anchoredPosition = pos;
                Vector2 size = valueRect.sizeDelta;
                size.x = maxWidth;
                valueRect.sizeDelta = size;
            }
        }

        public static string BuildRewardValueText(MilestoneData milestone, bool isCompleted)
        {
            if (milestone == null || milestone.rewards == null || milestone.rewards.Count == 0)
            {
                return string.Empty;
            }

            var parts = new List<string>(milestone.rewards.Count);
            for (int i = 0; i < milestone.rewards.Count; i++)
            {
                RewardData reward = milestone.rewards[i];
                if (reward == null) continue;

                if (reward.rewardType == RewardType.RelicUnlock && reward.relicData != null)
                {
                    parts.Add(isCompleted ? reward.relicData.DisplayName : "???");
                }
                else if (reward.rewardType == RewardType.Skill && reward.skillData != null)
                {
                    parts.Add(reward.skillData.DisplayName);
                }
                else if (reward.rewardType == RewardType.Gold)
                {
                    parts.Add(LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.tooltip.reward.gold",
                        "골드 {0}",
                        "{0} Gold",
                        reward.amount).Replace("\n보상: ", string.Empty).Replace("\nReward: ", string.Empty));
                }
                else if (reward.rewardType == RewardType.Token)
                {
                    parts.Add(LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.tooltip.reward.token",
                        "토큰 {0}",
                        "{0} Tokens",
                        reward.amount).Replace("\n보상: ", string.Empty).Replace("\nReward: ", string.Empty));
                }
            }

            return string.Join(" · ", parts);
        }
    }
}
