using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using VContainer;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Core.Utils;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Nytherion.UI.Progression
{
    public class MilestoneSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private const int BarPixelSteps = 60;
        private static readonly Color32 SilhouetteColor = new Color32(63, 120, 144, 255); // #3f7890
        private static readonly Color32 TitleColor = new Color32(255, 255, 255, 255);     // #ffffff
        private static readonly Color32 ConditionColor = new Color32(220, 238, 240, 255); // #dceef0

        [Header("UI Components")]
        [SerializeField] private Image rowBackgroundImage;
        [SerializeField] private Image slotFrameImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI conditionText;
        [SerializeField] private GameObject progressBarRoot;
        [SerializeField] private Image progressBarFillImage;
        [SerializeField] private Slider progressSlider;

        [Header("Visual Assets")]
        [SerializeField] private Sprite rowInProgressSprite;
        [SerializeField] private Sprite rowDoneSprite;
        [SerializeField] private Sprite slotInProgressSprite;
        [SerializeField] private Sprite slotDoneSprite;
        [SerializeField] private Material silhouetteMaterial;

        [Header("Text Layout")]
        [SerializeField] private float titleProgressY = -15f;
        [SerializeField] private float titleDoneY = -27f;
        [SerializeField] private float conditionProgressY = -57f;
        [SerializeField] private float conditionDoneY = -75f;

        [Header("Data")]
        [SerializeField] private MilestoneData milestoneData;

        private bool isCompleted;
        private int currentValue;
        private bool isPointerOver;
        private IProgressionManager progressionManager;
        private MilestoneTooltip tooltip;
        private bool isLocalizationSubscribed;

        public void BindTooltip(MilestoneTooltip milestoneTooltip)
        {
            tooltip = milestoneTooltip;
        }

        public MilestoneData MilestoneData => milestoneData;
        public TextMeshProUGUI TitleText => titleText;
        public TextMeshProUGUI ConditionText => conditionText;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public event System.Action<MilestoneSlotUI, bool> HoverChanged;
#endif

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
            bool wasPointerOver = isPointerOver;
            isPointerOver = false;
            LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HoverChanged?.Invoke(this, false);
#endif
            if (wasPointerOver && tooltip != null)
            {
                tooltip.Hide(this);
            }
        }

        [Inject]
        public void Construct(IProgressionManager progressionManager)
        {
            if (this.progressionManager != null)
            {
                this.progressionManager.OnMilestoneProgressUpdated -= HandleProgressUpdated;
                this.progressionManager.OnMilestoneCompleted -= HandleMilestoneCompleted;
            }

            this.progressionManager = progressionManager;
            if (this.progressionManager != null)
            {
                this.progressionManager.OnMilestoneProgressUpdated += HandleProgressUpdated;
                this.progressionManager.OnMilestoneCompleted += HandleMilestoneCompleted;
            }
        }

        private void Start()
        {
            if (milestoneData != null)
            {
                SetupUI();
            }

            if (progressionManager != null)
            {
                UpdateProgressUI(progressionManager);
            }
        }

        public void Initialize(MilestoneData data)
        {
            milestoneData = data;
            SetupUI();
        }

        public void Bind(MilestoneData data, IProgressionManager manager)
        {
            if (manager != null && manager != progressionManager)
            {
                Construct(manager);
            }

            milestoneData = data;
            if (milestoneData == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            SetupUI();
            UpdateProgressUI(progressionManager ?? manager);
        }

        private void SetupUI()
        {
            if (milestoneData == null)
            {
                return;
            }

            RefreshTexts();

            if (iconImage != null)
            {
                Sprite displayIcon = milestoneData.DisplayIcon;
                iconImage.sprite = displayIcon;
                iconImage.preserveAspect = true;
                iconImage.gameObject.SetActive(displayIcon != null);
            }

            RefreshProgress();
        }

        private void RefreshTexts()
        {
            if (milestoneData == null) return;

            if (titleText != null)
            {
                titleText.text = milestoneData.DisplayTitle;
                titleText.color = TitleColor;
            }

            if (conditionText != null)
            {
                conditionText.text = milestoneData.DisplayCondition;
                conditionText.color = ConditionColor;
            }
        }

        private void OnDestroy()
        {
            if (progressionManager != null)
            {
                progressionManager.OnMilestoneProgressUpdated -= HandleProgressUpdated;
                progressionManager.OnMilestoneCompleted -= HandleMilestoneCompleted;
            }
        }

        private void OnLocaleChanged(Locale _)
        {
            RefreshTexts();
        }

        private void OnTemporaryLanguageChanged()
        {
            OnLocaleChanged(null);
        }

        private void HandleProgressUpdated(string milestoneId, int currentProgress, int targetValue)
        {
            if (milestoneData == null || milestoneData.milestoneID != milestoneId) return;

            currentValue = Mathf.Clamp(currentProgress, 0, Mathf.Max(1, targetValue));
            ApplyVisualState(isCompleted, currentValue, Mathf.Max(1, targetValue));
            RefreshTooltipIfHovered();
        }

        private void HandleMilestoneCompleted(string completedId)
        {
            if (milestoneData == null || milestoneData.milestoneID != completedId) return;

            isCompleted = true;
            currentValue = Mathf.Max(1, milestoneData.targetValue);
            ApplyVisualState(true, currentValue, currentValue);
            RefreshTooltipIfHovered();
        }

        public void RefreshProgress()
        {
            if (milestoneData == null) return;
            if (progressionManager == null)
            {
                ApplyVisualState(false, 0, Mathf.Max(1, milestoneData.targetValue));
                return;
            }

            UpdateProgressUI(progressionManager);
        }

        public void UpdateProgressUI(IProgressionManager manager)
        {
            if (manager == null || milestoneData == null) return;

            int target = Mathf.Max(1, milestoneData.targetValue);
            isCompleted = manager.IsMilestoneCompleted(milestoneData.milestoneID);
            int rawProgress = manager.GetCurrentProgress(milestoneData.milestoneID);
            currentValue = (isCompleted || rawProgress < 0) ? target : Mathf.Clamp(rawProgress, 0, target);

            ApplyVisualState(isCompleted, currentValue, target);
            RefreshTooltipIfHovered();
        }

        private void ApplyVisualState(bool completed, int current, int target)
        {
            if (rowBackgroundImage != null)
            {
                Sprite rowSprite = completed ? rowDoneSprite : rowInProgressSprite;
                if (rowSprite != null) rowBackgroundImage.sprite = rowSprite;
                rowBackgroundImage.color = Color.white;
            }

            if (slotFrameImage != null)
            {
                Sprite slotSprite = completed ? slotDoneSprite : slotInProgressSprite;
                if (slotSprite != null) slotFrameImage.sprite = slotSprite;
                slotFrameImage.color = Color.white;
            }

            if (iconImage != null)
            {
                if (completed)
                {
                    iconImage.material = null;
                    iconImage.color = Color.white;
                }
                else
                {
                    iconImage.material = silhouetteMaterial;
                    iconImage.color = SilhouetteColor;
                }
            }

            if (titleText != null)
            {
                RectTransform rect = titleText.rectTransform;
                Vector2 pos = rect.anchoredPosition;
                pos.y = completed ? titleDoneY : titleProgressY;
                rect.anchoredPosition = pos;
            }

            if (conditionText != null)
            {
                RectTransform rect = conditionText.rectTransform;
                Vector2 pos = rect.anchoredPosition;
                pos.y = completed ? conditionDoneY : conditionProgressY;
                rect.anchoredPosition = pos;
            }

            if (progressBarRoot != null)
            {
                progressBarRoot.SetActive(!completed);
            }

            if (progressBarFillImage != null && !completed)
            {
                float ratio = target > 0 ? Mathf.Clamp01((float)current / target) : 0f;
                int pixelUnits = Mathf.FloorToInt(BarPixelSteps * ratio);
                progressBarFillImage.fillAmount = pixelUnits / (float)BarPixelSteps;
            }

            if (progressSlider != null)
            {
                progressSlider.maxValue = target;
                progressSlider.value = completed ? target : current;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isPointerOver = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HoverChanged?.Invoke(this, true);
#endif
            RefreshTooltipIfHovered();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isPointerOver = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            HoverChanged?.Invoke(this, false);
#endif
            if (tooltip != null)
            {
                tooltip.Hide(this);
            }
        }

        private void RefreshTooltipIfHovered()
        {
            if (!isPointerOver || milestoneData == null || tooltip == null || progressionManager == null)
                return;

            int targetVal = Mathf.Max(1, milestoneData.targetValue);
            bool completed = progressionManager.IsMilestoneCompleted(milestoneData.milestoneID);
            int rawVal = progressionManager.GetCurrentProgress(milestoneData.milestoneID);
            int currentVal = (completed || rawVal < 0) ? targetVal : Mathf.Clamp(rawVal, 0, targetVal);
            tooltip.Show(this, milestoneData, completed, currentVal, targetVal, silhouetteMaterial);
        }
    }
}
