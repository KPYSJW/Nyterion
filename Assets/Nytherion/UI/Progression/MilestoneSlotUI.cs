using System;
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
    /// <summary>진열장 업적창의 개별 업적 칸(210x270)을 표시한다.</summary>
    public class MilestoneSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public const int StandBarPixelSteps = 17;
        public const float IconBaseX = 57f;
        public const float IconBaseTopY = -60f;
        public const float IconPadScale = 3f;

        private static readonly Color32 SilhouetteColor = new Color32(74, 56, 44, 255);      // #4a382c
        private static readonly Color32 TitleDoneColor = new Color32(42, 20, 8, 255);        // #2a1408
        private static readonly Color32 TitleInProgressColor = new Color32(224, 208, 184, 255); // #e0d0b8

        [Header("UI Components")]
        [SerializeField] private Image lightImage;
        [SerializeField] private Image standImage;
        [SerializeField] private GameObject standBarRoot;
        [SerializeField] private Image standBarFillImage;
        [SerializeField] private RectTransform outlineRoot;
        [SerializeField] private Image[] outlineImages;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image plateImage;
        [SerializeField] private TextMeshProUGUI titleText;

        [Header("Visual Assets")]
        [SerializeField] private Sprite standInProgressSprite;
        [SerializeField] private Sprite standDoneSprite;
        [SerializeField] private Sprite plateInProgressSprite;
        [SerializeField] private Sprite plateDoneSprite;
        [SerializeField] private Material silhouetteMaterial;

        [Header("Data")]
        [SerializeField] private MilestoneData milestoneData;

        private bool isCompleted;
        private int currentValue;
        private int targetValue = 1;
        private bool isSelected;
        private IProgressionManager progressionManager;
        private bool isLocalizationSubscribed;

        public MilestoneData MilestoneData => milestoneData;
        public Image LightImage => lightImage;
        public Image StandImage => standImage;
        public GameObject StandBarRoot => standBarRoot;
        public Image StandBarFillImage => standBarFillImage;
        public RectTransform OutlineRoot => outlineRoot;
        public Image[] OutlineImages => outlineImages;
        public Image IconImage => iconImage;
        public Image PlateImage => plateImage;
        public TextMeshProUGUI TitleText => titleText;
        public Material SilhouetteMaterial => silhouetteMaterial;
        public bool IsSelected => isSelected;
        public bool IsCompleted => isCompleted;
        public int CurrentValue => currentValue;
        public int TargetValue => targetValue;

        public event Action<MilestoneSlotUI> PointerEntered;
        public event Action<MilestoneSlotUI> StateChanged;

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
                SetSelected(false);
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            SetupUI();
            UpdateProgressUI(progressionManager ?? manager);
        }

        public void SetSelected(bool selected)
        {
            isSelected = selected;
            UpdateOutlineVisibility();
        }

        private void SetupUI()
        {
            if (milestoneData == null) return;

            RefreshTexts();

            Sprite displayIcon = milestoneData.DisplayIcon;
            float iconY = IconBaseTopY - milestoneData.iconBottomPadding * IconPadScale;

            if (iconImage != null)
            {
                iconImage.sprite = displayIcon;
                iconImage.preserveAspect = true;
                iconImage.rectTransform.anchoredPosition = new Vector2(IconBaseX, iconY);
                iconImage.gameObject.SetActive(displayIcon != null);
            }

            if (outlineRoot != null)
            {
                outlineRoot.anchoredPosition = new Vector2(IconBaseX, iconY);
            }

            if (outlineImages != null)
            {
                for (int i = 0; i < outlineImages.Length; i++)
                {
                    Image img = outlineImages[i];
                    if (img == null) continue;
                    img.sprite = displayIcon;
                    img.preserveAspect = true;
                    img.material = silhouetteMaterial;
                    img.color = Color.white;
                    img.raycastTarget = false;
                }
            }

            UpdateOutlineVisibility();
            RefreshProgress();
        }

        private void UpdateOutlineVisibility()
        {
            if (outlineRoot == null) return;
            bool visible = isSelected && milestoneData != null && milestoneData.DisplayIcon != null;
            outlineRoot.gameObject.SetActive(visible);
        }

        public void RefreshTexts()
        {
            if (milestoneData == null) return;

            if (titleText != null)
            {
                titleText.text = milestoneData.DisplayTitle;
                titleText.color = isCompleted ? TitleDoneColor : TitleInProgressColor;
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

        private void HandleProgressUpdated(string milestoneId, int currentProgress, int target)
        {
            if (milestoneData == null || milestoneData.milestoneID != milestoneId) return;

            targetValue = Mathf.Max(1, target);
            currentValue = isCompleted ? targetValue : Mathf.Clamp(currentProgress, 0, targetValue);
            ApplyVisualState(isCompleted, currentValue, targetValue);
            StateChanged?.Invoke(this);
        }

        private void HandleMilestoneCompleted(string completedId)
        {
            if (milestoneData == null || milestoneData.milestoneID != completedId) return;

            isCompleted = true;
            targetValue = Mathf.Max(1, milestoneData.targetValue);
            currentValue = targetValue;
            ApplyVisualState(true, currentValue, targetValue);
            StateChanged?.Invoke(this);
        }

        public void RefreshProgress()
        {
            if (milestoneData == null) return;
            if (progressionManager == null)
            {
                targetValue = Mathf.Max(1, milestoneData.targetValue);
                isCompleted = false;
                currentValue = 0;
                ApplyVisualState(false, 0, targetValue);
                return;
            }

            UpdateProgressUI(progressionManager);
        }

        public void UpdateProgressUI(IProgressionManager manager)
        {
            if (manager == null || milestoneData == null) return;

            targetValue = Mathf.Max(1, milestoneData.targetValue);
            isCompleted = manager.IsMilestoneCompleted(milestoneData.milestoneID);
            int rawProgress = manager.GetCurrentProgress(milestoneData.milestoneID);
            currentValue = (isCompleted || rawProgress < 0) ? targetValue : Mathf.Clamp(rawProgress, 0, targetValue);

            ApplyVisualState(isCompleted, currentValue, targetValue);
        }

        private void ApplyVisualState(bool completed, int current, int target)
        {
            if (lightImage != null)
            {
                lightImage.gameObject.SetActive(completed);
            }

            if (standImage != null)
            {
                Sprite standSprite = completed ? standDoneSprite : standInProgressSprite;
                if (standSprite != null) standImage.sprite = standSprite;
                standImage.color = Color.white;
            }

            bool showStandBar = !completed && current > 0;
            if (standBarRoot != null)
            {
                standBarRoot.SetActive(showStandBar);
            }

            if (standBarFillImage != null && showStandBar)
            {
                float ratio = target > 0 ? Mathf.Clamp01((float)current / target) : 0f;
                int pixelUnits = Mathf.FloorToInt(StandBarPixelSteps * ratio);
                standBarFillImage.fillAmount = pixelUnits / (float)StandBarPixelSteps;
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

            if (plateImage != null)
            {
                Sprite plateSprite = completed ? plateDoneSprite : plateInProgressSprite;
                if (plateSprite != null) plateImage.sprite = plateSprite;
                plateImage.color = Color.white;
            }

            if (titleText != null)
            {
                titleText.color = completed ? TitleDoneColor : TitleInProgressColor;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (milestoneData == null) return;
            PointerEntered?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // 칸에서 마우스가 벗어나도 마지막 선택을 유지한다.
        }
    }
}
