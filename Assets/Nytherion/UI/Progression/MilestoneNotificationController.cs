using System;
using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer.Unity;

namespace Nytherion.UI.Progression
{
    public sealed class MilestoneNotificationController : IInitializable, ITickable, IDisposable
    {
        private const float DisplayDuration = 3f;
        private const float ProgressInterval = 8f;
        private const int MaxPendingCompletions = 8;
        private const int BarPixelSteps = 66;
        public const int NotificationSortingOrder = 450;

        // V3/_parts.png 알림 배치를 원본 120x38의 정수 4배(기본 480x152, 달성 알림은 최대 720까지 자동 확장)로 적용
        public const float BaseToastWidth = 480f;
        public const float MaxToastWidth = 720f;
        public const float ToastHeight = 152f;
        public const float ToastTextStartX = 152f;
        public const float ToastInnerRightInset = 52f;
        public const float ToastMinRightGap = 16f;
        public const float ToastWidthOverhead = ToastTextStartX + ToastInnerRightInset + ToastMinRightGap; // 220f
        public const float IconBaseX = 64f;
        public const float IconBaseTopY = -36f;
        public const float IconPadScale = 2f;

        private static readonly Vector2 ToastSize = new Vector2(BaseToastWidth, ToastHeight);
        private static readonly Vector2 SlotPosition = new Vector2(52f, -36f);
        private static readonly Vector2 SlotSize = new Vector2(88f, 84f);
        private static readonly Vector2 IconSize = new Vector2(64f, 64f);
        private static readonly Vector2 TitlePosition = new Vector2(152f, -43f);
        private static readonly Vector2 TitleSize = new Vector2(272f, 32f);
        private static readonly Vector2 ProgressTextPosition = new Vector2(152f, -43f);
        private static readonly Vector2 ProgressTextSize = new Vector2(272f, 32f); // 오른쪽 끝 152+272=424
        private static readonly Vector2 UnlockTextPosition = new Vector2(152f, -77f);
        private static readonly Vector2 UnlockTextSize = new Vector2(260f, 34f);
        private static readonly Vector2 BarPosition = new Vector2(152f, -84f);
        private static readonly Vector2 BarSize = new Vector2(272f, 20f);
        private static readonly Vector2 BarFillPosition = new Vector2(4f, -4f);
        private static readonly Vector2 BarFillSize = new Vector2(264f, 12f);

        private static readonly Color32 TitleInProgressColor = new Color32(240, 228, 208, 255); // #f0e4d0
        private static readonly Color32 TitleDoneColor = new Color32(255, 226, 160, 255);       // #ffe2a0
        private static readonly Color32 ProgressColor = new Color32(224, 172, 80, 255);         // #e0ac50
        private static readonly Color32 UnlockColor = new Color32(224, 205, 176, 255);          // #e0cdb0
        private static readonly Color32 SilhouetteColor = new Color32(74, 56, 44, 255);         // #4a382c

        private readonly IProgressionManager progressionManager;
        private readonly GameSceneUIRefs uiRefs;
        private readonly Dictionary<string, MilestoneData> milestones = new Dictionary<string, MilestoneData>();
        private readonly Dictionary<string, int> progressBuckets = new Dictionary<string, int>();
        private readonly Queue<MilestoneData> pendingCompletions = new Queue<MilestoneData>();

        private GameObject canvasObject;
        private GameObject panel;
        private Image panelBackground;
        private Image slotFrameImage;
        private Image iconImage;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI progressText;
        private TextMeshProUGUI unlockText;
        private GameObject barRoot;
        private Image barFillImage;

        private MilestoneData currentMilestone;
        private bool currentIsCompleted;
        private bool currentIsPreview;
        private float hideAt;
        private float nextProgressAt;

        public MilestoneNotificationController(IProgressionManager progressionManager, GameSceneUIRefs uiRefs)
        {
            this.progressionManager = progressionManager;
            this.uiRefs = uiRefs;
        }

        public void Initialize()
        {
            foreach (MilestoneData milestone in progressionManager.GetAllMilestones())
            {
                if (milestone != null && !string.IsNullOrEmpty(milestone.milestoneID))
                {
                    milestones[milestone.milestoneID] = milestone;
                }
            }

            RefreshProgressBuckets();
            CreateView();
            progressionManager.OnMilestoneProgressUpdated += OnProgressUpdated;
            progressionManager.OnMilestoneCompleted += OnCompleted;
            if (progressionManager is ProgressionManager manager)
                manager.OnProgressionDataLoaded += RefreshProgressBuckets;
            LocalizationText.LanguageChanged += RefreshLocalizedTexts;
        }

        private void RefreshProgressBuckets()
        {
            foreach (KeyValuePair<string, MilestoneData> entry in milestones)
                progressBuckets[entry.Key] = GetProgressBucket(
                    progressionManager.GetCurrentProgress(entry.Key), entry.Value.targetValue);
        }

        public void Tick()
        {
            if (currentMilestone == null || Time.unscaledTime < hideAt) return;

            currentMilestone = null;
            panel.SetActive(false);
            if (pendingCompletions.Count > 0)
                ShowCompleted(pendingCompletions.Dequeue());
        }

        private void OnProgressUpdated(string id, int current, int target)
        {
            if (target <= 1) return;
            if (!milestones.TryGetValue(id, out MilestoneData milestone)) return;

            int bucket = GetProgressBucket(current, target);
            progressBuckets.TryGetValue(id, out int previousBucket);
            progressBuckets[id] = bucket;

            if (currentMilestone == milestone && !currentIsCompleted && !currentIsPreview)
            {
                UpdateProgress(current, target, false);
                return;
            }

            // 진행 중 알림은 25%, 50%, 75%에만 표시하고 완료 알림은 별도로 처리한다.
            if (bucket <= previousBucket || bucket <= 0 || bucket >= 4) return;
            if (currentMilestone != null || pendingCompletions.Count > 0 || Time.unscaledTime < nextProgressAt) return;
            nextProgressAt = Time.unscaledTime + ProgressInterval;
            Show(milestone, current, target, false);
        }

        private static int GetProgressBucket(int current, int target)
        {
            if (target <= 1) return 0;
            return (int)((long)Mathf.Clamp(current, 0, target) * 4 / target);
        }

        private void OnCompleted(string id)
        {
            if (!milestones.TryGetValue(id, out MilestoneData milestone)) return;

            if (currentMilestone == milestone)
            {
                if (!currentIsCompleted || currentIsPreview) ShowCompleted(milestone);
                return;
            }

            if (currentMilestone == null || !currentIsCompleted || currentIsPreview)
            {
                ShowCompleted(milestone);
                return;
            }

            if (pendingCompletions.Count < MaxPendingCompletions && !pendingCompletions.Contains(milestone))
                pendingCompletions.Enqueue(milestone);
        }

        private void ShowCompleted(MilestoneData milestone)
        {
            Show(milestone, milestone.targetValue, milestone.targetValue, true);
        }

        private void Show(MilestoneData milestone, int current, int target, bool completed, bool preview = false)
        {
            currentMilestone = milestone;
            currentIsCompleted = completed;
            currentIsPreview = preview;
            hideAt = Time.unscaledTime + DisplayDuration;

            ApplyToastChrome(milestone, completed);
            RefreshLocalizedTexts();
            UpdateProgress(current, target, completed);
            panel.SetActive(true);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryShowDebugPreview(bool completed)
        {
            if (panel == null || pendingCompletions.Count > 0 ||
                (currentMilestone != null && currentIsCompleted && !currentIsPreview))
                return false;

            if (!milestones.TryGetValue("achv_kill_300", out MilestoneData milestone))
            {
                foreach (MilestoneData candidate in milestones.Values)
                {
                    if (candidate != null && candidate.targetValue > 1)
                    {
                        milestone = candidate;
                        break;
                    }
                }
            }

            if (milestone == null) return false;

            int target = Mathf.Max(1, milestone.targetValue);
            Show(milestone, completed ? target : target / 2, target, completed, true);
            return true;
        }
#endif

        private void ApplyToastChrome(MilestoneData milestone, bool completed)
        {
            if (panelBackground != null)
            {
                Sprite bg = completed ? uiRefs?.ProgressionToastDoneSprite : uiRefs?.ProgressionToastSprite;
                panelBackground.sprite = bg;
                panelBackground.color = bg != null ? Color.white : new Color(0.18f, 0.11f, 0.07f, 0.95f);
            }

            if (slotFrameImage != null)
            {
                Sprite slotSprite = completed ? uiRefs?.ProgressionSlotDoneSprite : uiRefs?.ProgressionSlotSprite;
                slotFrameImage.sprite = slotSprite;
                slotFrameImage.gameObject.SetActive(slotSprite != null);
            }

            if (iconImage != null)
            {
                Sprite icon = milestone != null ? milestone.DisplayIcon : null;
                iconImage.sprite = icon;
                iconImage.gameObject.SetActive(icon != null);
                float pad = milestone != null ? milestone.iconBottomPadding * IconPadScale : 0f;
                iconImage.rectTransform.anchoredPosition = new Vector2(IconBaseX, IconBaseTopY - pad);
                if (completed)
                {
                    iconImage.material = null;
                    iconImage.color = Color.white;
                }
                else
                {
                    iconImage.material = uiRefs != null ? uiRefs.ProgressionSilhouetteMaterial : null;
                    iconImage.color = SilhouetteColor;
                }
            }

            if (titleText != null)
            {
                titleText.color = completed ? TitleDoneColor : TitleInProgressColor;
            }

            if (barRoot != null) barRoot.SetActive(!completed);
            if (progressText != null) progressText.gameObject.SetActive(!completed);
            if (unlockText != null) unlockText.gameObject.SetActive(completed);
        }

        public float CurrentToastWidth => panel != null ? ((RectTransform)panel.transform).sizeDelta.x : BaseToastWidth;

        public static float ComputeCompletedToastWidth(float longestTextWidth)
        {
            float raw = Mathf.Max(BaseToastWidth, ToastWidthOverhead + longestTextWidth);
            float snapped = Mathf.Ceil(raw / 8f) * 8f;
            return Mathf.Min(MaxToastWidth, snapped);
        }

        private void RefreshLocalizedTexts()
        {
            if (currentMilestone == null) return;

            if (titleText != null)
            {
                titleText.text = currentMilestone.DisplayTitle;
            }

            if (unlockText != null && currentIsCompleted)
            {
                string relicName = ResolveUnlockRelicName(currentMilestone);
                unlockText.text = !string.IsNullOrEmpty(relicName)
                    ? LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.progression.relic_unlocked",
                        "{0} 해금",
                        "{0}",
                        relicName)
                    : LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.tooltip.milestone.completed",
                        "달성 완료",
                        "Completed");
            }

            UpdateToastLayoutWidth();
        }

        private void UpdateToastLayoutWidth()
        {
            if (panel == null) return;

            RectTransform panelRect = (RectTransform)panel.transform;
            if (!currentIsCompleted)
            {
                panelRect.sizeDelta = ToastSize;
                if (titleText != null) titleText.rectTransform.sizeDelta = TitleSize;
                if (unlockText != null) unlockText.rectTransform.sizeDelta = UnlockTextSize;
                return;
            }

            float titleW = titleText != null ? titleText.GetPreferredValues(titleText.text).x : 0f;
            float unlockW = unlockText != null ? unlockText.GetPreferredValues(unlockText.text).x : 0f;
            float width = ComputeCompletedToastWidth(Mathf.Max(titleW, unlockW));
            float textBoxWidth = Mathf.Max(1f, width - ToastWidthOverhead);

            panelRect.sizeDelta = new Vector2(width, ToastHeight);
            if (titleText != null) titleText.rectTransform.sizeDelta = new Vector2(textBoxWidth, TitleSize.y);
            if (unlockText != null) unlockText.rectTransform.sizeDelta = new Vector2(textBoxWidth, UnlockTextSize.y);
        }

        private static string ResolveUnlockRelicName(MilestoneData milestone)
        {
            if (milestone == null || milestone.rewards == null) return string.Empty;
            for (int i = 0; i < milestone.rewards.Count; i++)
            {
                RewardData reward = milestone.rewards[i];
                if (reward != null && reward.rewardType == RewardType.RelicUnlock && reward.relicData != null)
                {
                    return reward.relicData.DisplayName;
                }
            }
            return string.Empty;
        }

        private void UpdateProgress(int current, int target, bool completed)
        {
            if (completed) return;

            int maximum = Mathf.Max(1, target);
            int value = Mathf.Clamp(current, 0, maximum);
            if (progressText != null)
            {
                progressText.text = $"{value} / {maximum}";
            }

            if (barFillImage != null)
            {
                float ratio = Mathf.Clamp01((float)value / maximum);
                int pixelUnits = Mathf.FloorToInt(BarPixelSteps * ratio);
                barFillImage.fillAmount = pixelUnits / (float)BarPixelSteps;
            }
        }

        private void CreateView()
        {
            // 화면 표시 전용이며 포인터 입력을 가로채지 않는다.
            canvasObject = new GameObject("MilestoneNotificationHUD", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = NotificationSortingOrder;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.matchWidthOrHeight = 0.5f;

            CanvasGroup group = canvasObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            panelBackground = CreateImage("ToastPanel", canvasObject.transform, Color.white);
            panelBackground.type = Image.Type.Sliced;
            panelBackground.pixelsPerUnitMultiplier = 0.25f;
            panel = panelBackground.gameObject;
            RectTransform panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -148f);
            panelRect.sizeDelta = ToastSize;

            slotFrameImage = CreateTopLeftImage("SlotFrame", panel.transform, SlotPosition, SlotSize, Color.white);
            iconImage = CreateTopLeftImage("RelicIcon", panel.transform, new Vector2(IconBaseX, IconBaseTopY), IconSize, Color.white);
            iconImage.preserveAspect = true;

            TMP_FontAsset boldFont = uiRefs != null && uiRefs.ProgressionBoldFont != null
                ? uiRefs.ProgressionBoldFont
                : (uiRefs != null && uiRefs.ProgressionTitleText != null ? uiRefs.ProgressionTitleText.font : TMP_Settings.defaultFontAsset);
            TMP_FontAsset regularFont = uiRefs != null && uiRefs.ProgressionRegularFont != null
                ? uiRefs.ProgressionRegularFont
                : boldFont;

            titleText = CreateTopLeftText("Title", panel.transform, boldFont, 24f, TitleInProgressColor, TitlePosition, TitleSize, TextAlignmentOptions.TopLeft);
            progressText = CreateTopLeftText("Progress", panel.transform, boldFont, 24f, ProgressColor, ProgressTextPosition, ProgressTextSize, TextAlignmentOptions.TopRight);
            unlockText = CreateTopLeftText("Unlock", panel.transform, regularFont, 24f, UnlockColor, UnlockTextPosition, UnlockTextSize, TextAlignmentOptions.TopLeft);

            Image barBackground = CreateTopLeftImage("ProgressBar", panel.transform, BarPosition, BarSize, Color.white);
            barRoot = barBackground.gameObject;
            if (uiRefs != null && uiRefs.ProgressionBarSprite != null)
            {
                barBackground.sprite = uiRefs.ProgressionBarSprite;
            }
            else
            {
                barBackground.color = new Color(0.18f, 0.11f, 0.07f, 1f);
            }

            barFillImage = CreateTopLeftImage("ProgressBarFill", barRoot.transform, BarFillPosition, BarFillSize, Color.white);
            if (uiRefs != null && uiRefs.ProgressionBarFillSprite != null)
            {
                barFillImage.sprite = uiRefs.ProgressionBarFillSprite;
            }
            else
            {
                barFillImage.color = new Color(0.91f, 0.71f, 0.41f, 1f);
            }
            barFillImage.type = Image.Type.Filled;
            barFillImage.fillMethod = Image.FillMethod.Horizontal;
            barFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            barFillImage.fillAmount = 0f;

            panel.SetActive(false);
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            GameObject instance = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            instance.transform.SetParent(parent, false);
            Image image = instance.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image CreateTopLeftImage(string name, Transform parent, Vector2 anchoredPosition, Vector2 sizeDelta, Color color)
        {
            Image image = CreateImage(name, parent, color);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            return image;
        }

        private static TextMeshProUGUI CreateTopLeftText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            float size,
            Color color,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            TextAlignmentOptions alignment)
        {
            GameObject instance = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            instance.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)instance.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;

            TextMeshProUGUI text = instance.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        public void Dispose()
        {
            progressionManager.OnMilestoneProgressUpdated -= OnProgressUpdated;
            progressionManager.OnMilestoneCompleted -= OnCompleted;
            if (progressionManager is ProgressionManager manager)
                manager.OnProgressionDataLoaded -= RefreshProgressBuckets;
            LocalizationText.LanguageChanged -= RefreshLocalizedTexts;
            if (canvasObject != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(canvasObject);
                else UnityEngine.Object.DestroyImmediate(canvasObject);
                canvasObject = null;
            }
        }
    }
}
