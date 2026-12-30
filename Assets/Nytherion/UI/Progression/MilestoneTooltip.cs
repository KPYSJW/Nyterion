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
    /// <summary>업적 책 전용 툴팁(밝은 쪽지 V11). 설명 줄 수(1~3줄)에 따라 높이를 가변 조절한다.</summary>
    public class MilestoneTooltip : MonoBehaviour
    {
        public const float TooltipWidth = 612f;
        public const float BaseTooltipHeight = 356f;
        public const float LineStep = 36f;
        public const float DescriptionX = 44f;
        public const float DescriptionY = -130f;
        public const float DescriptionWidth = 520f;
        public const float IconX = 48f;
        public const float IconBaseY = -192f;
        public const float RewardTextX = 168f;
        public const float RewardHeaderBaseY = -204f;
        public const float RewardValueBaseY = -240f;

        private static readonly Color32 SilhouetteColor = new Color32(63, 120, 144, 255);      // #3f7890
        private static readonly Color32 DarkTextColor = new Color32(23, 48, 63, 255);          // #17303f
        private static readonly Color32 ChipTextColor = new Color32(255, 255, 255, 255);       // #ffffff
        private static readonly Color32 RewardHeaderColor = new Color32(155, 232, 242, 255);   // #9be8f2
        private static readonly Color32 RewardLockedColor = new Color32(130, 184, 204, 255);   // #82b8cc
        private static readonly Color32 RewardUnlockedColor = new Color32(255, 255, 255, 255); // #ffffff

        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private Image statusChipImage;
        [SerializeField] private Sprite statusChipSprite;
        [SerializeField] private Sprite statusChipDoneSprite;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI rewardHeaderText;
        [SerializeField] private TextMeshProUGUI rewardText;
        [SerializeField] private Material defaultSilhouetteMaterial;

        private MilestoneSlotUI owner;
        private MilestoneData currentMilestone;
        private bool currentCompleted;
        private int currentValue;
        private int currentTarget;
        private Material currentSilhouetteMaterial;
        private bool localeSubscribed;

        public bool IsVisible => canvasGroup != null && canvasGroup.alpha > 0.5f && currentMilestone != null;
        public MilestoneSlotUI Owner => owner;
        public MilestoneData CurrentMilestone => currentMilestone;
        public float CurrentHeight => ((RectTransform)transform).sizeDelta.y;
        public Image IconImage => iconImage;
        public Image StatusChipImage => statusChipImage;
        public TextMeshProUGUI NameText => nameText;
        public TextMeshProUGUI StatusText => statusText;
        public TextMeshProUGUI DescriptionText => descriptionText;
        public TextMeshProUGUI RewardHeaderText => rewardHeaderText;
        public TextMeshProUGUI RewardText => rewardText;

        private void Awake()
        {
            if (canvasGroup != null)
            {
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            Hide();
        }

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
            Hide();
        }

        public void Show(
            MilestoneSlotUI source,
            MilestoneData milestone,
            bool isCompleted,
            int currentVal,
            int targetVal,
            Material silhouetteMaterial = null)
        {
            if (milestone == null) return;

            owner = source;
            currentMilestone = milestone;
            currentCompleted = isCompleted;
            currentValue = currentVal;
            currentTarget = Mathf.Max(1, targetVal);
            currentSilhouetteMaterial = silhouetteMaterial != null ? silhouetteMaterial : defaultSilhouetteMaterial;

            RefreshContent();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = false;
            }
            UpdatePosition();
        }

        public void Hide(MilestoneSlotUI source = null)
        {
            if (source != null && owner != source) return;

            owner = null;
            currentMilestone = null;
            currentSilhouetteMaterial = null;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
            }
        }

        private void OnLocaleChanged(Locale _) => HandleLanguageChanged();

        private void HandleLanguageChanged()
        {
            if (currentMilestone == null) return;
            RefreshContent();
            UpdatePosition();
        }

        private void RefreshContent()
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
                    iconImage.material = currentSilhouetteMaterial;
                    iconImage.color = SilhouetteColor;
                }
            }

            if (nameText != null)
            {
                nameText.text = currentMilestone.DisplayTitle;
                nameText.color = DarkTextColor;
            }

            if (statusChipImage != null)
            {
                Sprite chip = currentCompleted ? statusChipDoneSprite : statusChipSprite;
                if (chip != null) statusChipImage.sprite = chip;
                statusChipImage.color = Color.white;
            }

            if (statusText != null)
            {
                statusText.text = currentCompleted
                    ? LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.milestone_tooltip.chip.done",
                        "달성",
                        "Done")
                    : $"{currentValue} / {currentTarget}";
                statusText.color = ChipTextColor;
            }

            if (descriptionText != null)
            {
                descriptionText.text = currentMilestone.Description;
                descriptionText.color = DarkTextColor;
            }

            if (rewardHeaderText != null)
            {
                rewardHeaderText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.milestone_tooltip.reward.header",
                    "보상",
                    "Reward");
                rewardHeaderText.color = RewardHeaderColor;
            }

            if (rewardText != null)
            {
                string rewardLine = BuildRewardValueText(currentMilestone, currentCompleted, out bool isLockedRelic);
                rewardText.text = rewardLine;
                rewardText.color = isLockedRelic ? RewardLockedColor : RewardUnlockedColor;
                rewardText.gameObject.SetActive(!string.IsNullOrEmpty(rewardLine));
            }

            UpdateDynamicHeight();
        }

        private void UpdateDynamicHeight()
        {
            int lineCount = 1;
            if (descriptionText != null)
            {
                RectTransform descRect = descriptionText.rectTransform;
                descRect.sizeDelta = new Vector2(DescriptionWidth, LineStep * 4f);
                descriptionText.ForceMeshUpdate(true, true);
                lineCount = Mathf.Clamp(descriptionText.textInfo.lineCount, 1, 3);
                descRect.anchoredPosition = new Vector2(DescriptionX, DescriptionY);
                descRect.sizeDelta = new Vector2(DescriptionWidth, LineStep * lineCount);
            }

            float k = LineStep * (lineCount - 1);
            float height = BaseTooltipHeight + k;

            RectTransform rootRect = (RectTransform)transform;
            rootRect.sizeDelta = new Vector2(TooltipWidth, height);

            if (iconImage != null)
            {
                iconImage.rectTransform.anchoredPosition = new Vector2(IconX, IconBaseY - k);
            }

            if (rewardHeaderText != null)
            {
                rewardHeaderText.rectTransform.anchoredPosition = new Vector2(RewardTextX, RewardHeaderBaseY - k);
            }

            if (rewardText != null)
            {
                rewardText.rectTransform.anchoredPosition = new Vector2(RewardTextX, RewardValueBaseY - k);
            }
        }

        private static string BuildRewardValueText(MilestoneData milestone, bool isCompleted, out bool isLockedRelic)
        {
            isLockedRelic = false;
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
                    if (isCompleted)
                    {
                        parts.Add(reward.relicData.DisplayName);
                    }
                    else
                    {
                        isLockedRelic = true;
                        parts.Add("???");
                    }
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

        private void LateUpdate()
        {
            if (currentMilestone != null) UpdatePosition();
        }

        private void UpdatePosition()
        {
            UpdatePositionForPointer(Input.mousePosition);
        }

        public void UpdatePositionForPointer(Vector2 screenPointer)
        {
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            if (parentCanvas == null) return;

            RectTransform rect = (RectTransform)transform;
            Canvas canvas = parentCanvas.rootCanvas;
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransform canvasRect = (RectTransform)canvas.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPointer,
                camera, out Vector2 pointer)) return;

            // 작은 화면에서는 툴팁 전체(그림자 포함)를 축소하고 캔버스 경계 안에 배치한다.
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
            Vector2 position = new Vector2(
                Mathf.Clamp(x, bounds.xMin, bounds.xMax - width),
                Mathf.Clamp(y, bounds.yMin + height, bounds.yMax));
            rect.position = canvasRect.TransformPoint(position);
        }
    }
}
