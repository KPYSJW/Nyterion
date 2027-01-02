using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Nytherion.UI.Shop
{
    public enum ShopOrbState
    {
        Idle,
        Drawing,
        OrbsReady,
        Opening,
        AllOpened
    }

    public class ShopOrbPresentationView : MonoBehaviour, IGachaSlotInteractionHandler
    {
        public const int SlotCount = 5;
        public const float DotScale = 8f;
        public const float UiDotScale = 5f;
        public const float RevealScale = 7.5f;
        public const float CardIconScale = 2f;
        public const float CardIconMaxVisiblePx = 140f;

        // 시간표 상수 (SPEC.md & preview.py 기준)
        public const float DrawPressTime = 0.8f;
        public const float CrystalFlightDuration = 0.45f;
        public const float GatherStartTime = 1.35f;
        public const float BurstTime = 2.9f;            // u
        public const float BeamDuration = 1.15f;
        public const float WhiteFlashDuration = 0.15f;
        public const float ShrineDropStart = 1.0f;      // u + 1.0
        public const float ShrineDropDuration = 0.5f;   // u + 1.0 ~ u + 1.5
        public const float FallStartOffset = 1.4f;      // d = u + 1.4
        public const float FallLandOffset = 0.25f;      // Fall 5번째 장 뒤(0.25초) 착지
        public const float LandedTime = BurstTime + FallStartOffset + 0.75f; // d + 0.75 = 5.05s
        public const float ResultBarShowTime = LandedTime + 0.1f;

        public const float OpenAllInterval = 0.13f;
        public const float LowShakeEnd = 0.18f;
        public const float LowCardShow = 0.30f;
        public const float LowPopDuration = 0.32f;
        public const float LowNameShow = 0.50f;
        public const float LowCompleteTime = 0.90f;

        public const float HighFrameDuration = 0.05f;
        public const float HighFrameEpsilon = 0.01f;
        public const float HighCardRevealDuration = 0.25f;
        public const float HighDimmerMaxAlpha = 0.74f;
        public const float HighDimmerFadeInDuration = 0.40f;
        public const float HighDimmerFadeOutLead = 0.45f;
        public const float HighDimmerFadeOutDuration = 0.42f;
        public const int OpenCoreStartBurstFrame = 3;
        public const int OpenCoreEndBurstFrame = 17; // 3~16번(14장)

        public static float ConvertDimmerAlphaForColorSpace(float gammaAlpha)
            => GachaPresentationCommon.ConvertDimmerAlphaForColorSpace(gammaAlpha);

        public static HighRevealTimings GetHighRevealTimings(Rarity rarity)
            => GachaPresentationCommon.GetHighRevealTimings(rarity);

        public static readonly int[] SmallOrbCenterDotsX = { 52, 86, 120, 154, 188 };
        public const int SmallOrbCenterDotY = 61;
        public static readonly int[] FallDelayOrder = { 1, 3, 0, 4, 2 };

        private static readonly Vector2Int[] LegendaryShakeDots =
        {
            new Vector2Int(0, 2), new Vector2Int(-2, -2), new Vector2Int(2, 1),
            new Vector2Int(-1, 2), new Vector2Int(1, -1), new Vector2Int(-1, 1),
            new Vector2Int(0, -1), new Vector2Int(0, 0)
        };

        private static readonly Vector2Int[] EpicShakeDots =
        {
            new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(0, -1), new Vector2Int(0, 0)
        };

        private static readonly Color TextPrimaryColor = new Color32(255, 244, 224, 255);
        private static readonly Color TextDisabledColor = new Color32(148, 98, 62, 255);      // #94623e
        private static readonly Color TextAdvancedColor = new Color32(217, 166, 255, 255);    // #d9a6ff
        private static readonly Color TextInsufficientColor = new Color32(255, 107, 87, 255); // #ff6b57
        private static readonly Color TextFeedbackColor = new Color32(255, 138, 112, 255);    // #ff8a70
        private static readonly Color TextSkipHintColor = new Color32(203, 191, 174, 255);    // #cbbfae
        private static readonly Color HighEpicFlashColor = new Color32(0xF3, 0xA8, 0xFF, 255);      // #f3a8ff
        private static readonly Color HighLegendaryFlashColor = new Color32(0xFF, 0xE8, 0x73, 255); // #ffe873

        private static readonly Color[] RarityTextColors =
        {
            new Color32(216, 212, 204, 255), // Common
            new Color32(126, 224, 129, 255), // Uncommon
            new Color32(108, 184, 255, 255), // Rare
            new Color32(199, 125, 255, 255), // Epic
            new Color32(255, 207, 74, 255)   // Legendary
        };

        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        [Serializable]
        public class SmallOrbSlotRefs
        {
            public RectTransform root;
            public Image floorImage;
            public Image fallImage;
            public Image ballGlowImage;
            public Image ballImage;
            public RectTransform cardRoot;
            public Image cardBgImage;
            public Image cardIconImage;
            public TextMeshProUGUI nameText;
            public Image popImage;
            public ShopOrbSlotInteractable interactable;
        }

        [Header("Root & Overlays")]
        [SerializeField] private RectTransform shakeRoot;
        [SerializeField] private Image backdropImage;
        [SerializeField] private Image animDimmerImage;
        [SerializeField] private Image whiteFlashImage;
        [SerializeField] private Button skipCatcherButton;
        [SerializeField] private TextMeshProUGUI skipHintText;

        [Header("Big Orb Layers")]
        [SerializeField] private Image shockImage;
        [SerializeField] private RectTransform shrineBackRoot;
        [SerializeField] private Image shrineGlowImage;
        [SerializeField] private Image shrineBackImage;
        [SerializeField] private Image bigOrbImage;
        [SerializeField] private Image beamImage;
        [SerializeField] private RectTransform shrineFrontRoot;
        [SerializeField] private Image shrineFrontImage;
        [SerializeField] private Image shrineGemImage;
        [SerializeField] private Image gatherImage;
        [SerializeField] private Image flecksImage;

        [Header("Small Orbs (5)")]
        [SerializeField] private SmallOrbSlotRefs[] slots = new SmallOrbSlotRefs[SlotCount];

        [Header("Epic/Legendary Reveal Overlay")]
        [SerializeField] private GameObject highRevealRoot;
        [SerializeField] private Image highRevealDimmer;
        [SerializeField] private Image[] highRevealChargeImages = new Image[SlotCount];
        [SerializeField] private Image[] highRevealOrbImages = new Image[SlotCount];
        [SerializeField] private Image[] highRevealForegroundImages = new Image[SlotCount];
        [SerializeField] private RectTransform[] highRevealCardRoots = new RectTransform[SlotCount];
        [SerializeField] private Image[] highRevealCardBgImages = new Image[SlotCount];
        [SerializeField] private Image[] highRevealCardIconImages = new Image[SlotCount];
        [SerializeField] private Image[] highRevealCoreImages = new Image[SlotCount];

        [Header("Idle UI")]
        [SerializeField] private GameObject idleUiRoot;
        [SerializeField] private Button goldDrawButton;
        [SerializeField] private Image goldDrawButtonImage;
        [SerializeField] private TextMeshProUGUI goldDrawLabel;
        [SerializeField] private TextMeshProUGUI goldDrawCostText;
        [SerializeField] private Button advancedDrawButton;
        [SerializeField] private Image advancedDrawButtonImage;
        [SerializeField] private TextMeshProUGUI advancedDrawLabel;
        [SerializeField] private TextMeshProUGUI advancedDrawCostText;
        [SerializeField] private TextMeshProUGUI idleOwnedGoldText;
        [SerializeField] private TextMeshProUGUI idleOwnedTokenText;
        [SerializeField] private Image flyingCurrencyImage;
        [SerializeField] private TextMeshProUGUI feedbackMessageText;

        [Header("Result Bar UI")]
        [SerializeField] private GameObject resultBarRoot;
        [SerializeField] private TextMeshProUGUI resultOwnedGoldText;
        [SerializeField] private Button openAllButton;
        [SerializeField] private Image openAllButtonImage;
        [SerializeField] private TextMeshProUGUI openAllLabel;
        [SerializeField] private GameObject drawAgainGroup;
        [SerializeField] private Button drawAgainGoldButton;
        [SerializeField] private Image drawAgainGoldButtonImage;
        [SerializeField] private TextMeshProUGUI drawAgainGoldLabel;
        [SerializeField] private TextMeshProUGUI drawAgainGoldCostText;
        [SerializeField] private Button drawAgainAdvancedButton;
        [SerializeField] private Image drawAgainAdvancedButtonImage;
        [SerializeField] private TextMeshProUGUI drawAgainAdvancedLabel;
        [SerializeField] private TextMeshProUGUI drawAgainAdvancedCostText;

        [Header("Close Button")]
        [SerializeField] private Button closeButton;

        [Header("Sprites - Shrine & Big Orb")]
        [SerializeField] private Sprite shrineBackSprite;
        [SerializeField] private Sprite shrineFrontSprite;
        [SerializeField] private Sprite shrineGlowBlue;
        [SerializeField] private Sprite shrineGlowPurple;
        [SerializeField] private Sprite shrineGlowGold;
        [SerializeField] private Sprite shrineGemBlue;
        [SerializeField] private Sprite shrineGemPurple;
        [SerializeField] private Sprite shrineGemGold;
        [SerializeField] private Sprite shrineGemDim;
        [SerializeField] private Sprite orbDimSprite;
        [SerializeField] private Sprite[] orbBlueFrames;
        [SerializeField] private Sprite[] orbBlueHot1Frames;
        [SerializeField] private Sprite[] orbBlueHot2Frames;
        [SerializeField] private Sprite[] orbBlueHot3Frames;
        [SerializeField] private Sprite[] orbPurpleFrames;
        [SerializeField] private Sprite[] orbPurpleHot1Frames;
        [SerializeField] private Sprite[] orbPurpleHot2Frames;
        [SerializeField] private Sprite[] orbPurpleHot3Frames;
        [SerializeField] private Sprite[] orbGoldFrames;
        [SerializeField] private Sprite[] orbGoldHot1Frames;
        [SerializeField] private Sprite[] orbGoldHot2Frames;
        [SerializeField] private Sprite[] orbGoldHot3Frames;

        [Header("Sprites - Draw FX")]
        [SerializeField] private Sprite[] gatherFrames;
        [SerializeField] private Sprite[] beamBlueFrames;
        [SerializeField] private Sprite[] beamPurpleFrames;
        [SerializeField] private Sprite[] beamGoldFrames;
        [SerializeField] private Sprite[] shockEpicFrames;
        [SerializeField] private Sprite[] shockLegendaryFrames;
        [SerializeField] private Sprite[] flecksEpicFrames;
        [SerializeField] private Sprite[] flecksLegendaryFrames;
        [SerializeField] private Sprite[] fallBlueFrames;
        [SerializeField] private Sprite[] fallPurpleFrames;
        [SerializeField] private Sprite[] fallGoldFrames;

        [Header("Sprites - Small Orbs & Cards")]
        [SerializeField] private Sprite[] ballClosedFrames;
        [SerializeField] private Sprite[] ballCommonFrames;
        [SerializeField] private Sprite[] ballUncommonFrames;
        [SerializeField] private Sprite[] ballRareFrames;
        [SerializeField] private Sprite[] ballEpicFrames;
        [SerializeField] private Sprite[] ballLegendaryFrames;
        [SerializeField] private Sprite ballWhiteSprite;
        [SerializeField] private Sprite floorBlueSprite;
        [SerializeField] private Sprite[] floorRaritySprites;      // 0..4
        [SerializeField] private Sprite[] ballGlowRaritySprites;   // 0..4
        [SerializeField] private Sprite[] cardRaritySprites;       // 0..4
        [SerializeField] private Sprite[] popCommonFrames;
        [SerializeField] private Sprite[] popUncommonFrames;
        [SerializeField] private Sprite[] popRareFrames;

        [Header("Sprites - Epic/Legendary Reveal")]
        [SerializeField] private Sprite[] revealChargeFrames;
        [SerializeField] private Sprite[] revealEpicFrames;
        [SerializeField] private Sprite[] revealCrackFrames;
        [SerializeField] private Sprite[] revealLegendaryFrames;
        [SerializeField] private Sprite[] openChargeEpicFrames;
        [SerializeField] private Sprite[] openChargeLegendaryFrames;
        [SerializeField] private Sprite[] openCoreLegendaryFrames;

        [Header("Sprites - Buttons & Currency")]
        [SerializeField] private Sprite btn82Normal;
        [SerializeField] private Sprite btn82On;
        [SerializeField] private Sprite btn82Off;
        [SerializeField] private Sprite btn100Normal;
        [SerializeField] private Sprite btn100On;
        [SerializeField] private Sprite btn100Off;
        [SerializeField] private Sprite crystalSprite;
        [SerializeField] private Sprite tokenSprite;

        // Runtime state
        private ShopOrbState state = ShopOrbState.Idle;
        private readonly EquipmentData[] drawnItems = new EquipmentData[SlotCount];
        private readonly bool[] slotOpenStarted = new bool[SlotCount];
        private readonly float[] slotOpenStartTimes = new float[SlotCount];
        private readonly bool[] slotOpenFinished = new bool[SlotCount];
        private readonly bool[] slotPointerInside = new bool[SlotCount];
        private readonly bool[] slotCardRevealed = new bool[SlotCount];
        private readonly Sprite[] slotAppliedCardSprites = new Sprite[SlotCount];
        private readonly bool[] slotCardIconApplied = new bool[SlotCount];
        private readonly Sprite[] slotOverlayAppliedCardSprites = new Sprite[SlotCount];
        private readonly bool[] slotOverlayCardIconApplied = new bool[SlotCount];

        private float simTime;
        private int highestTier; // 0 = Blue (<=Rare), 1 = Purple (Epic), 2 = Gold (Legendary)
        private bool currentDrawIsAdvanced;
        private bool openAllActive;
        private float openAllStartedAt;
        private int skipConsumedFrame = -1;
        private int tooltipShownSlotIndex = -1;
        private int tooltipShowCount;
        private int cardIconApplyCount;
        private bool burstSoundPlayed;
        private bool isLocalizationSubscribed;

        // Current economic snapshot for UI display
        private int currentGold;
        private int currentTokens;
        private int currentGoldCost;
        private int currentTokenCost = 1;
        private bool hasEnoughSpace = true;
        private string activeFeedbackMessage = string.Empty;

        // Temporary flash materials (cleaned up on Reset/Close/Disable/Destroy)
        private readonly Material[] smallOrbFlashMaterials = new Material[SlotCount];
        private readonly Material[] highRevealFlashMaterials = new Material[SlotCount];
        private Shader cachedFlashShader;

        // Events to ShopUI
        public event Action<bool> OnDrawRequested;
        public event Action OnCloseRequested;
        public event Action<UISoundType> OnSoundRequested;

        public ShopOrbState State => state;
        public float SimTime => simTime;
        public int HighestTier => highestTier;
        public bool IsSlotHovered(int index) => index >= 0 && index < SlotCount && slotPointerInside[index];
        public bool IsSlotOpened(int index) => index >= 0 && index < SlotCount && slotOpenFinished[index];
        public bool IsSlotCardVisible(int index) => index >= 0 && index < SlotCount && slotCardRevealed[index];
        public int TooltipShownSlotIndex => tooltipShownSlotIndex;
        public EquipmentData ActiveTooltipEquipment => tooltipShownSlotIndex >= 0 && tooltipShownSlotIndex < SlotCount ? drawnItems[tooltipShownSlotIndex] : null;
        public int TooltipShowCount => tooltipShowCount;
        public int CardIconApplyCount => cardIconApplyCount;

        private void Awake()
        {
            BindButtons();
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i]?.interactable != null)
                {
                    slots[i].interactable.Bind(this, i);
                }
            }
        }

        private void OnEnable()
        {
            LocalizationText.LanguageChanged -= HandleLanguageChanged;
            LocalizationText.LanguageChanged += HandleLanguageChanged;
            if (LocalizationText.IsConfigured && !isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged += HandleLocaleChanged;
                isLocalizationSubscribed = true;
            }
            RefreshLocalizedTexts();
        }

        private void OnDisable()
        {
            LocalizationText.LanguageChanged -= HandleLanguageChanged;
            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
                isLocalizationSubscribed = false;
            }
            Cleanup();
        }

        private void OnDestroy()
        {
            Cleanup();
        }

        private void BindButtons()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(HandleCloseClicked);
                closeButton.onClick.AddListener(HandleCloseClicked);
            }
            if (goldDrawButton != null)
            {
                goldDrawButton.onClick.RemoveListener(HandleGoldDrawClicked);
                goldDrawButton.onClick.AddListener(HandleGoldDrawClicked);
            }
            if (advancedDrawButton != null)
            {
                advancedDrawButton.onClick.RemoveListener(HandleAdvancedDrawClicked);
                advancedDrawButton.onClick.AddListener(HandleAdvancedDrawClicked);
            }
            if (drawAgainGoldButton != null)
            {
                drawAgainGoldButton.onClick.RemoveListener(HandleGoldDrawClicked);
                drawAgainGoldButton.onClick.AddListener(HandleGoldDrawClicked);
            }
            if (drawAgainAdvancedButton != null)
            {
                drawAgainAdvancedButton.onClick.RemoveListener(HandleAdvancedDrawClicked);
                drawAgainAdvancedButton.onClick.AddListener(HandleAdvancedDrawClicked);
            }
            if (openAllButton != null)
            {
                openAllButton.onClick.RemoveListener(HandleOpenAllClicked);
                openAllButton.onClick.AddListener(HandleOpenAllClicked);
            }
            if (skipCatcherButton != null)
            {
                skipCatcherButton.onClick.RemoveListener(HandleSkipClicked);
                skipCatcherButton.onClick.AddListener(HandleSkipClicked);
            }
        }

        public void SetEconomySnapshot(int gold, int tokens, int goldCost, int tokenCost, bool enoughSpace)
        {
            currentGold = gold;
            currentTokens = tokens;
            currentGoldCost = goldCost;
            currentTokenCost = tokenCost;
            hasEnoughSpace = enoughSpace;
            RefreshCurrencyAndButtons();
        }

        public void ShowFeedback(string message)
        {
            activeFeedbackMessage = message ?? string.Empty;
            if (feedbackMessageText != null)
            {
                feedbackMessageText.text = activeFeedbackMessage;
                feedbackMessageText.color = TextFeedbackColor;
                feedbackMessageText.gameObject.SetActive(!string.IsNullOrEmpty(activeFeedbackMessage));
            }
        }

        public void ClearFeedback()
        {
            ShowFeedback(string.Empty);
        }

        public void ResetToIdle()
        {
            Cleanup();
            state = ShopOrbState.Idle;
            simTime = 0f;
            highestTier = 0;
            openAllActive = false;
            burstSoundPlayed = false;
            skipConsumedFrame = -1;
            ClearFeedback();
            RefreshLocalizedTexts();
            RefreshCurrencyAndButtons();
            RenderFrame(0f);
        }

        public void Cleanup()
        {
            HideHoverTooltip();
            if (shakeRoot != null)
            {
                shakeRoot.anchoredPosition = Vector2.zero;
            }
            for (int i = 0; i < SlotCount; i++)
            {
                drawnItems[i] = null;
                slotOpenStarted[i] = false;
                slotOpenStartTimes[i] = 0f;
                slotOpenFinished[i] = false;
                slotPointerInside[i] = false;
                slotCardRevealed[i] = false;
                slotAppliedCardSprites[i] = null;
                slotCardIconApplied[i] = false;
                slotOverlayAppliedCardSprites[i] = null;
                slotOverlayCardIconApplied[i] = false;
                if (slots != null && i < slots.Length && slots[i]?.ballImage != null)
                {
                    slots[i].ballImage.material = null;
                }
                if (highRevealChargeImages != null && i < highRevealChargeImages.Length && highRevealChargeImages[i] != null)
                {
                    highRevealChargeImages[i].enabled = false;
                }
                if (highRevealOrbImages != null && i < highRevealOrbImages.Length && highRevealOrbImages[i] != null)
                {
                    highRevealOrbImages[i].material = null;
                    highRevealOrbImages[i].enabled = false;
                }
                if (highRevealForegroundImages != null && i < highRevealForegroundImages.Length && highRevealForegroundImages[i] != null)
                {
                    highRevealForegroundImages[i].enabled = false;
                }
                if (highRevealCoreImages != null && i < highRevealCoreImages.Length && highRevealCoreImages[i] != null)
                {
                    highRevealCoreImages[i].enabled = false;
                }
                if (highRevealCardBgImages != null && i < highRevealCardBgImages.Length && highRevealCardBgImages[i] != null)
                {
                    highRevealCardBgImages[i].material = null;
                }
                if (highRevealCardIconImages != null && i < highRevealCardIconImages.Length && highRevealCardIconImages[i] != null)
                {
                    highRevealCardIconImages[i].material = null;
                }
                if (highRevealCardRoots != null && i < highRevealCardRoots.Length && highRevealCardRoots[i] != null)
                {
                    highRevealCardRoots[i].gameObject.SetActive(false);
                }
                DestroyMaterialSafe(ref smallOrbFlashMaterials[i]);
                DestroyMaterialSafe(ref highRevealFlashMaterials[i]);
            }
            if (highRevealRoot != null) highRevealRoot.SetActive(false);
            if (whiteFlashImage != null) whiteFlashImage.color = Color.clear;
            if (animDimmerImage != null) animDimmerImage.color = Color.clear;
            if (flyingCurrencyImage != null) flyingCurrencyImage.enabled = false;
            if (skipHintText != null) skipHintText.gameObject.SetActive(false);
            if (skipCatcherButton != null) skipCatcherButton.gameObject.SetActive(false);
        }

        public void StartDrawPresentation(IReadOnlyList<EquipmentData> equipment, bool isAdvanced)
        {
            if (equipment == null || equipment.Count != SlotCount) return;

            Cleanup();
            ClearFeedback();
            currentDrawIsAdvanced = isAdvanced;
            highestTier = 0;
            for (int i = 0; i < SlotCount; i++)
            {
                drawnItems[i] = equipment[i];
                Rarity r = equipment[i] != null ? equipment[i].rarity : Rarity.Common;
                if (r >= Rarity.Legendary) highestTier = 2;
                else if (r >= Rarity.Epic && highestTier < 1) highestTier = 1;
            }

            state = ShopOrbState.Drawing;
            simTime = DrawPressTime; // 단추 누름 시점(0.8초)부터 즉시 시작
            openAllActive = false;
            burstSoundPlayed = false;
            RefreshCurrencyAndButtons();
            RenderFrame(simTime);
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;
            StepSimulation(Time.unscaledDeltaTime);
        }

        /// <summary>
        /// unscaledDeltaTime 기준으로 연출을 진행한다. 큰 프레임 점프에도 단계를 건너뛰지 않도록 분할 처리한다.
        /// </summary>
        public void StepSimulation(float unscaledDelta)
        {
            if (unscaledDelta <= 0f) return;
            skipConsumedFrame = -1;

            // 프레임이 크게 튀어도 최대 0.05초(20fps) 단위로 잘게 진행해 단계 누락을 방지한다.
            float remaining = Mathf.Min(unscaledDelta, 5f);
            while (remaining > 0f)
            {
                float step = Mathf.Min(remaining, 0.05f);
                remaining -= step;
                AdvanceSingleStep(step);
            }
            RenderFrame(simTime);
        }

        /// <summary>검증·캡처용: 특정 시각 t로 즉시 설정해 렌더 상태를 갱신한다.</summary>
        public void EvaluateAtTimeForVerification(float targetTime)
        {
            simTime = targetTime;
            if (state == ShopOrbState.Drawing && simTime >= LandedTime + 0.1f)
            {
                state = ShopOrbState.OrbsReady;
            }
            RenderFrame(simTime);
        }

        private void AdvanceSingleStep(float dt)
        {
            simTime += dt;

            if (state == ShopOrbState.Idle)
            {
                return;
            }

            if (state == ShopOrbState.Drawing)
            {
                if (!burstSoundPlayed && simTime >= BurstTime)
                {
                    burstSoundPlayed = true;
                    OnSoundRequested?.Invoke(UISoundType.Open);
                }

                if (simTime >= ResultBarShowTime)
                {
                    state = ShopOrbState.OrbsReady;
                    RefreshCurrencyAndButtons();
                }
                return;
            }

            if (state == ShopOrbState.OrbsReady || state == ShopOrbState.Opening)
            {
                bool anyActive = false;
                bool allDone = true;
                for (int i = 0; i < SlotCount; i++)
                {
                    if (!slotOpenStarted[i])
                    {
                        allDone = false;
                        continue;
                    }

                    float elapsed = simTime - slotOpenStartTimes[i];
                    if (elapsed < 0f)
                    {
                        anyActive = true;
                        allDone = false;
                        continue;
                    }

                    bool isHigh = IsHighRarity(i);
                    float completeDur = isHigh
                        ? GetHighRevealTimings(drawnItems[i].rarity).CompleteTime
                        : LowCompleteTime;
                    if (elapsed >= completeDur)
                    {
                        slotOpenFinished[i] = true;
                        slotCardRevealed[i] = true;
                    }
                    else
                    {
                        anyActive = true;
                        allDone = false;
                    }
                }

                if (allDone)
                {
                    state = ShopOrbState.AllOpened;
                    openAllActive = false;
                    RefreshCurrencyAndButtons();
                }
                else if (anyActive)
                {
                    state = ShopOrbState.Opening;
                }
                else
                {
                    state = ShopOrbState.OrbsReady;
                }
            }
        }

        public void HandleSkipClicked()
        {
            if (state == ShopOrbState.Drawing)
            {
                skipConsumedFrame = Time.frameCount;
                simTime = LandedTime + 0.6f;
                burstSoundPlayed = true;
                state = ShopOrbState.OrbsReady;
                RefreshCurrencyAndButtons();
                RenderFrame(simTime);
                return;
            }

            if (state == ShopOrbState.Opening)
            {
                bool skippedAny = false;
                for (int i = 0; i < SlotCount; i++)
                {
                    if (slotOpenStarted[i] && !slotOpenFinished[i])
                    {
                        float completeDur = IsHighRarity(i)
                            ? GetHighRevealTimings(drawnItems[i].rarity).CompleteTime
                            : LowCompleteTime;
                        slotOpenStartTimes[i] = simTime - completeDur - 0.1f;
                        slotOpenFinished[i] = true;
                        slotCardRevealed[i] = true;
                        skippedAny = true;
                    }
                }

                if (skippedAny)
                {
                    skipConsumedFrame = Time.frameCount;
                    bool allDone = true;
                    for (int i = 0; i < SlotCount; i++)
                    {
                        if (!slotOpenFinished[i]) { allDone = false; break; }
                    }
                    state = allDone ? ShopOrbState.AllOpened : ShopOrbState.OrbsReady;
                    if (allDone) openAllActive = false;
                    RefreshCurrencyAndButtons();
                    RenderFrame(simTime);
                }
            }
        }

        public void HandleSlotPointerEnter(int index)
        {
            if (index < 0 || index >= SlotCount) return;
            slotPointerInside[index] = true;

            bool highBlocking = IsHighRevealBlocking();
            if (slotCardRevealed[index] && drawnItems[index] != null && !highBlocking)
            {
                UpdateHoverTooltip(false);
                OnSoundRequested?.Invoke(UISoundType.Hover);
            }
            else if ((state == ShopOrbState.OrbsReady || state == ShopOrbState.Opening) &&
                     !slotOpenStarted[index] && !highBlocking)
            {
                OnSoundRequested?.Invoke(UISoundType.Hover);
                RenderFrame(simTime);
            }
        }

        public void HandleSlotPointerExit(int index)
        {
            if (index < 0 || index >= SlotCount) return;
            slotPointerInside[index] = false;
            if (tooltipShownSlotIndex == index)
            {
                HideHoverTooltip();
            }
            if (state == ShopOrbState.OrbsReady || state == ShopOrbState.Opening || state == ShopOrbState.AllOpened)
            {
                RenderFrame(simTime);
            }
        }

        public void HandleSlotPointerClick(int index)
        {
            if (Time.frameCount == skipConsumedFrame) return;
            if (index < 0 || index >= SlotCount) return;

            if (state == ShopOrbState.Drawing)
            {
                HandleSkipClicked();
                return;
            }

            if (IsHighRevealBlocking())
            {
                HandleSkipClicked();
                return;
            }

            if ((state == ShopOrbState.OrbsReady || state == ShopOrbState.Opening) && !slotOpenStarted[index])
            {
                OpenSingleSlot(index);
            }
        }

        public void OpenSingleSlot(int index)
        {
            if (index < 0 || index >= SlotCount || slotOpenStarted[index]) return;
            slotOpenStarted[index] = true;
            slotOpenStartTimes[index] = simTime;
            slotOpenFinished[index] = false;
            state = ShopOrbState.Opening;
            OnSoundRequested?.Invoke(UISoundType.Click);
            RenderFrame(simTime);
        }

        public void HandleOpenAllClicked()
        {
            if (Time.frameCount == skipConsumedFrame) return;
            if (state != ShopOrbState.OrbsReady && state != ShopOrbState.Opening) return;
            if (openAllActive) return;

            openAllActive = true;
            openAllStartedAt = simTime;

            // 남은 구슬을 0.13초 간격으로 예약하되, 영웅·전설은 함께 공개되도록 첫 고등급 시각에 맞춘다.
            int order = GachaPresentationCommon.ScheduleOpenAll(
                SlotCount,
                simTime,
                OpenAllInterval,
                lowFirst: false,
                highDelayAfterLow: 0f,
                IsHighRarity,
                slotOpenStarted,
                slotOpenStartTimes,
                slotOpenFinished);

            if (order > 0)
            {
                state = ShopOrbState.Opening;
                OnSoundRequested?.Invoke(UISoundType.Click);
                RefreshCurrencyAndButtons();
                RenderFrame(simTime);
            }
        }

        private void HandleGoldDrawClicked()
        {
            if (Time.frameCount == skipConsumedFrame) return;
            if (state != ShopOrbState.Idle && state != ShopOrbState.AllOpened) return;
            OnDrawRequested?.Invoke(false);
        }

        private void HandleAdvancedDrawClicked()
        {
            if (Time.frameCount == skipConsumedFrame) return;
            if (state != ShopOrbState.Idle && state != ShopOrbState.AllOpened) return;
            OnDrawRequested?.Invoke(true);
        }

        private void HandleCloseClicked()
        {
            OnCloseRequested?.Invoke();
        }

        private bool IsHighRarity(int index)
        {
            return index >= 0 && index < SlotCount &&
                   drawnItems[index] != null &&
                   drawnItems[index].rarity >= Rarity.Epic;
        }

        private bool IsHighRevealBlocking()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (IsHighRarity(i) && slotOpenStarted[i] && !slotOpenFinished[i])
                {
                    float e = simTime - slotOpenStartTimes[i];
                    float completeDur = GetHighRevealTimings(drawnItems[i].rarity).CompleteTime;
                    if (e >= 0f && e < completeDur) return true;
                }
            }
            return false;
        }

        private void RenderFrame(float t)
        {
            int f = Mathf.RoundToInt(t * 20f);
            bool isDrawing = state == ShopOrbState.Drawing;
            bool isIdle = state == ShopOrbState.Idle;

            // 1. 화면 흔들림 (u ~ u+0.35 전설, u ~ u+0.20 영웅)
            if (shakeRoot != null)
            {
                shakeRoot.anchoredPosition = GachaPresentationCommon.ComputeBurstShakePx(t, BurstTime, highestTier, isDrawing, DotScale);
            }

            // 2. 암전 (dim)
            if (animDimmerImage != null)
            {
                float dimAlpha = GachaPresentationCommon.ComputeDrawDimmerAlpha(
                    t, isDrawing, GatherStartTime, BurstTime, FallStartOffset, LandedTime);
                animDimmerImage.color = new Color(0f, 0f, 0f, dimAlpha);
            }

            // 3. 흰 번쩍임 (u ~ u+0.15)
            if (whiteFlashImage != null)
            {
                whiteFlashImage.color = GachaPresentationCommon.ComputeWhiteFlashColor(t, isDrawing, BurstTime);
            }

            // 4. 큰 구슬 / 제단 / 모으기 / 빛기둥 / 충격파 / 파편
            RenderBigOrb(t, f, isIdle, isDrawing);

            // 5. 날아가는 수정/토큰 (0.8 ~ 1.25s)
            if (flyingCurrencyImage != null)
            {
                if (isDrawing && t > DrawPressTime && t < DrawPressTime + CrystalFlightDuration)
                {
                    float u = (t - DrawPressTime) / CrystalFlightDuration;
                    float startX = currentDrawIsAdvanced ? 340f : 66f;
                    float startY = currentDrawIsAdvanced ? 153f : 152f;
                    float px = Mathf.Lerp(startX, 188f, u);
                    float py = Mathf.Lerp(startY, 74f, u) - 4f * 40f * u * (1f - u);
                    flyingCurrencyImage.sprite = currentDrawIsAdvanced ? tokenSprite : crystalSprite;
                    flyingCurrencyImage.rectTransform.anchoredPosition = new Vector2(px * UiDotScale, -py * UiDotScale);
                    flyingCurrencyImage.enabled = true;
                }
                else
                {
                    flyingCurrencyImage.enabled = false;
                }
            }

            // 6. Idle UI / Result Bar 가시성
            if (idleUiRoot != null)
            {
                idleUiRoot.SetActive(isIdle || (isDrawing && t < BurstTime));
            }
            if (resultBarRoot != null)
            {
                bool showResultBar = !isIdle && (!isDrawing || t > ResultBarShowTime);
                resultBarRoot.SetActive(showResultBar);
                if (showResultBar)
                {
                    bool allOpened = state == ShopOrbState.AllOpened;
                    if (openAllButton != null) openAllButton.gameObject.SetActive(!allOpened);
                    if (drawAgainGroup != null) drawAgainGroup.SetActive(allOpened);
                }
            }

            // 7. 작은 구슬 5개 & 카드
            RenderSmallOrbs(t, f, isIdle);

            // 8. 영웅·전설 공개 오버레이
            bool highActive = RenderHighRevealOverlay(t, f);

            // 9. 건너뛰기 안내 및 클릭 캐처
            bool canSkip = (isDrawing && t < LandedTime) || highActive;
            if (skipHintText != null)
            {
                skipHintText.gameObject.SetActive(canSkip);
            }
            if (skipCatcherButton != null)
            {
                skipCatcherButton.gameObject.SetActive(canSkip);
            }

            // 10. 포인터 아래 열린 카드 툴팁 갱신 (영웅·전설 건너뛰기 덮개가 켜진 동안에는 띄우지 않음)
            UpdateHoverTooltip(highActive);
        }

        private void UpdateHoverTooltip(bool highRevealBlocking)
        {
            if (highRevealBlocking || state == ShopOrbState.Idle || state == ShopOrbState.Drawing)
            {
                if (tooltipShownSlotIndex != -1)
                {
                    HideHoverTooltip();
                }
                return;
            }

            int targetSlot = -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (slotPointerInside[i] && slotCardRevealed[i] && drawnItems[i] != null)
                {
                    targetSlot = i;
                    break;
                }
            }

            if (targetSlot >= 0)
            {
                if (tooltipShownSlotIndex != targetSlot)
                {
                    tooltipShownSlotIndex = targetSlot;
                    tooltipShowCount++;
                    TooltipPanel.Instance?.ShowTooltip(drawnItems[targetSlot]);
                }
            }
            else if (tooltipShownSlotIndex != -1)
            {
                HideHoverTooltip();
            }
        }

        private void HideHoverTooltip()
        {
            tooltipShownSlotIndex = -1;
            TooltipPanel.Instance?.HideTooltip();
        }

        private void RenderBigOrb(float t, int f, bool isIdle, bool isDrawing)
        {
            bool showShrine = isIdle || (isDrawing && t < BurstTime + 1.6f);
            if (shrineBackRoot != null) shrineBackRoot.gameObject.SetActive(showShrine);
            if (shrineFrontRoot != null) shrineFrontRoot.gameObject.SetActive(showShrine);

            if (showShrine)
            {
                float dyDots = 0f;
                float orbShakeDotsX = 0f;
                float haloAlpha = 0.7f;
                int tierColor = 0; // 0=Blue, 1=Purple, 2=Gold, -1=Dim
                int hotLevel = 0;
                int orbFrame = (f / 4) % 8;

                if (isIdle)
                {
                    orbFrame = (f / 4) % 8;
                    haloAlpha = 0.7f;
                }
                else if (t < BurstTime)
                {
                    // 터지기 전에는 등급과 완전히 무관하게 파란 구슬만 표시
                    tierColor = 0;
                    if (t < 1.25f)
                    {
                        orbFrame = (f / 4) % 8;
                        haloAlpha = 0.7f;
                    }
                    else
                    {
                        float tp = Mathf.Clamp01((t - GatherStartTime) / (BurstTime - GatherStartTime));
                        orbFrame = Mathf.Abs((f - 25) / 2) % 8;
                        orbShakeDotsX = tp > 0.4f ? (((f / 2) % 2) * 2 - 1) : 0f;
                        haloAlpha = 0.6f + 0.4f * tp;
                        hotLevel = t < BurstTime - 0.55f ? 0 : t < BurstTime - 0.25f ? 1 : 2;
                    }
                }
                else
                {
                    float e = t - BurstTime;
                    float dropP = Mathf.Max(0f, (e - ShrineDropStart) / ShrineDropDuration);
                    dyDots = Mathf.Round(108f * dropP * dropP);
                    tierColor = e < 1.05f ? highestTier : -1;
                    orbFrame = (f / 2) % 8;
                    orbShakeDotsX = e < 0.25f ? ((f % 2) * 2 - 1) : 0f;
                    haloAlpha = e < 0.95f ? 1f : e < 1.05f ? 0.5f : 0f;
                    hotLevel = e < 0.9f ? 3 : e < 0.95f ? 2 : e < 1.05f ? 1 : 0;
                }

                Vector2 shrinePos = new Vector2(80f * DotScale, -(7f + dyDots) * DotScale);
                if (shrineBackRoot != null) shrineBackRoot.anchoredPosition = shrinePos;
                if (shrineFrontRoot != null) shrineFrontRoot.anchoredPosition = shrinePos;

                if (shrineGlowImage != null)
                {
                    shrineGlowImage.enabled = haloAlpha > 0f && tierColor >= 0;
                    shrineGlowImage.sprite = tierColor == 2 ? shrineGlowGold : tierColor == 1 ? shrineGlowPurple : shrineGlowBlue;
                    shrineGlowImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(haloAlpha));
                }

                if (shrineBackImage != null) shrineBackImage.sprite = shrineBackSprite;
                if (shrineFrontImage != null) shrineFrontImage.sprite = shrineFrontSprite;

                if (shrineGemImage != null)
                {
                    shrineGemImage.sprite = tierColor < 0 ? shrineGemDim
                        : tierColor == 2 ? shrineGemGold
                        : tierColor == 1 ? shrineGemPurple
                        : shrineGemBlue;
                }

                if (bigOrbImage != null)
                {
                    bigOrbImage.rectTransform.anchoredPosition = new Vector2(orbShakeDotsX * DotScale, 0f);
                    bigOrbImage.sprite = GetBigOrbSprite(tierColor, hotLevel, orbFrame);
                }
            }

            // Gather (1.35 ~ 2.9, 31장 @ 0.05초)
            if (gatherImage != null)
            {
                if (isDrawing && t >= GatherStartTime && t < BurstTime && gatherFrames != null && gatherFrames.Length > 0)
                {
                    int idx = Mathf.FloorToInt((t - GatherStartTime) / 0.05f);
                    if (idx >= 0 && idx < gatherFrames.Length && gatherFrames[idx] != null)
                    {
                        gatherImage.sprite = gatherFrames[idx];
                        gatherImage.enabled = true;
                    }
                    else
                    {
                        gatherImage.enabled = false;
                    }
                }
                else
                {
                    gatherImage.enabled = false;
                }
            }

            // Beam (u ~ u+1.15, 23장 @ 0.05초)
            if (beamImage != null)
            {
                if (isDrawing && t >= BurstTime && t < BurstTime + BeamDuration)
                {
                    Sprite[] frames = highestTier == 2 ? beamGoldFrames : highestTier == 1 ? beamPurpleFrames : beamBlueFrames;
                    int idx = Mathf.FloorToInt((t - BurstTime) / 0.05f);
                    if (frames != null && idx >= 0 && idx < frames.Length && frames[idx] != null)
                    {
                        beamImage.sprite = frames[idx];
                        beamImage.enabled = true;
                    }
                    else
                    {
                        beamImage.enabled = false;
                    }
                }
                else
                {
                    beamImage.enabled = false;
                }
            }

            // Shock (u부터, 영웅 10장 / 전설 13장 @ 0.05초)
            if (shockImage != null)
            {
                if (isDrawing && highestTier > 0 && t >= BurstTime)
                {
                    Sprite[] frames = highestTier == 2 ? shockLegendaryFrames : shockEpicFrames;
                    int idx = Mathf.FloorToInt((t - BurstTime) / 0.05f);
                    if (frames != null && idx >= 0 && idx < frames.Length && frames[idx] != null)
                    {
                        shockImage.sprite = frames[idx];
                        shockImage.enabled = true;
                    }
                    else
                    {
                        shockImage.enabled = false;
                    }
                }
                else
                {
                    shockImage.enabled = false;
                }
            }

            // Flecks (u부터, 영웅/전설 38장 @ 0.05초)
            if (flecksImage != null)
            {
                if (isDrawing && highestTier > 0 && t >= BurstTime)
                {
                    Sprite[] frames = highestTier == 2 ? flecksLegendaryFrames : flecksEpicFrames;
                    int idx = Mathf.FloorToInt((t - BurstTime) / 0.05f);
                    if (frames != null && idx >= 0 && idx < frames.Length && frames[idx] != null)
                    {
                        flecksImage.sprite = frames[idx];
                        flecksImage.enabled = true;
                    }
                    else
                    {
                        flecksImage.enabled = false;
                    }
                }
                else
                {
                    flecksImage.enabled = false;
                }
            }
        }

        private void RenderSmallOrbs(float t, int f, bool isIdle)
        {
            if (slots == null) return;

            float d0 = BurstTime + FallStartOffset;
            Sprite[] fallFrames = highestTier == 2 ? fallGoldFrames : highestTier == 1 ? fallPurpleFrames : fallBlueFrames;

            for (int i = 0; i < SlotCount && i < slots.Length; i++)
            {
                SmallOrbSlotRefs slot = slots[i];
                if (slot == null || slot.root == null) continue;

                if (isIdle || drawnItems[i] == null)
                {
                    slot.root.gameObject.SetActive(false);
                    continue;
                }

                float fallStart = d0 + 0.1f * FallDelayOrder[i];
                float landTime = fallStart + FallLandOffset;
                float e = t - landTime;

                if (t < fallStart)
                {
                    slot.root.gameObject.SetActive(false);
                    continue;
                }

                slot.root.gameObject.SetActive(true);
                EquipmentData eq = drawnItems[i];
                int rarityIdx = Mathf.Clamp((int)eq.rarity, 0, 4);
                bool isHigh = eq.rarity >= Rarity.Epic;

                // Fall 시트 (15장 @ 0.05초, 5번째 장 뒤(0.25초)에 착지)
                if (slot.fallImage != null)
                {
                    int fallFrame = Mathf.FloorToInt((t - fallStart) / 0.05f);
                    if (fallFrames != null && fallFrame >= 0 && fallFrame < fallFrames.Length && fallFrames[fallFrame] != null)
                    {
                        slot.fallImage.sprite = fallFrames[fallFrame];
                        slot.fallImage.enabled = true;
                    }
                    else
                    {
                        slot.fallImage.enabled = false;
                    }
                }

                if (e < 0f)
                {
                    SetSmallOrbHidden(slot);
                    continue;
                }

                float openElapsed = slotOpenStarted[i] ? (t - slotOpenStartTimes[i]) : -1f;
                bool openActive = slotOpenStarted[i] && openElapsed >= 0f;
                HighRevealTimings highTimings = isHigh ? GetHighRevealTimings(eq.rarity) : default;
                float cardShowTime = isHigh ? highTimings.CardShow : LowCardShow;
                float nameShowTime = isHigh ? highTimings.NameShow : LowNameShow;
                bool cardVisible = slotOpenFinished[i] || (openActive && openElapsed >= cardShowTime);
                bool nameVisible = slotOpenFinished[i] || (openActive && openElapsed >= nameShowTime);
                slotCardRevealed[i] = cardVisible;

                bool hovered = slotPointerInside[i] && !openActive && !slotOpenFinished[i] && state != ShopOrbState.Drawing;

                // Floor
                if (slot.floorImage != null)
                {
                    slot.floorImage.enabled = !cardVisible;
                    if (!cardVisible)
                    {
                        slot.floorImage.sprite = hovered && floorRaritySprites != null && rarityIdx < floorRaritySprites.Length
                            ? floorRaritySprites[rarityIdx]
                            : floorBlueSprite;
                    }
                }

                // Ball & BallGlow
                bool hideBall = cardVisible || (openActive && isHigh);
                if (hideBall)
                {
                    if (slot.ballImage != null) slot.ballImage.enabled = false;
                    if (slot.ballGlowImage != null) slot.ballGlowImage.enabled = false;
                }
                else
                {
                    float bobDots = (e > 0.6f && !openActive) ? Mathf.Round(Mathf.Sin(t * 2.4f + i * 1.3f) * 1.2f) : 0f;
                    float sxDots = (openActive && !isHigh) ? ((f % 2) * 2 - 1) : 0f;

                    if (slot.ballGlowImage != null)
                    {
                        slot.ballGlowImage.enabled = hovered && ballGlowRaritySprites != null && rarityIdx < ballGlowRaritySprites.Length;
                        if (slot.ballGlowImage.enabled)
                        {
                            slot.ballGlowImage.sprite = ballGlowRaritySprites[rarityIdx];
                            slot.ballGlowImage.rectTransform.anchoredPosition =
                                new Vector2((SmallOrbCenterDotsX[i] - 24) * DotScale, -(37f + bobDots) * DotScale);
                        }
                    }

                    if (slot.ballImage != null)
                    {
                        slot.ballImage.enabled = true;
                        slot.ballImage.rectTransform.anchoredPosition =
                            new Vector2((SmallOrbCenterDotsX[i] - 12 + sxDots) * DotScale, -(49f + bobDots) * DotScale);

                        int ballFrame = ((f / 3) + i * 2) % 8;
                        Sprite[] ballFrames = hovered ? GetRarityBallFrames(rarityIdx) : ballClosedFrames;
                        Sprite normalBall = ballFrames != null && ballFrames.Length > 0
                            ? ballFrames[ballFrame % ballFrames.Length]
                            : ballWhiteSprite;

                        if (e < 0.1f || (openActive && !isHigh && openElapsed > LowShakeEnd))
                        {
                            slot.ballImage.sprite = ballWhiteSprite;
                            ClearSmallOrbFlash(i, slot.ballImage);
                        }
                        else if (e < 0.2f)
                        {
                            slot.ballImage.sprite = normalBall;
                            ApplySmallOrbFlash(i, slot.ballImage, Color.white, 0.55f);
                        }
                        else
                        {
                            slot.ballImage.sprite = normalBall;
                            ClearSmallOrbFlash(i, slot.ballImage);
                        }
                    }
                }

                // Pop (낮은 등급: 0.30 ~ 0.62, 7장)
                if (slot.popImage != null)
                {
                    if (openActive && !isHigh && openElapsed >= LowCardShow && openElapsed < LowCardShow + LowPopDuration)
                    {
                        Sprite[] popFrames = rarityIdx == 2 ? popRareFrames : rarityIdx == 1 ? popUncommonFrames : popCommonFrames;
                        int popIdx = Mathf.FloorToInt(((openElapsed - LowCardShow) / LowPopDuration) * (popFrames != null ? popFrames.Length : 7));
                        if (popFrames != null && popIdx >= 0 && popIdx < popFrames.Length)
                        {
                            slot.popImage.sprite = popFrames[popIdx];
                            slot.popImage.enabled = true;
                        }
                        else
                        {
                            slot.popImage.enabled = false;
                        }
                    }
                    else
                    {
                        slot.popImage.enabled = false;
                    }
                }

                // Card (등급 카드 + 아이콘만, 가격표 없음)
                if (slot.cardRoot != null)
                {
                    if (!cardVisible)
                    {
                        if (slot.cardRoot.gameObject.activeSelf)
                        {
                            slot.cardRoot.gameObject.SetActive(false);
                        }
                        slotCardIconApplied[i] = false;
                        slotAppliedCardSprites[i] = null;
                    }
                    else
                    {
                        if (!slot.cardRoot.gameObject.activeSelf)
                        {
                            slot.cardRoot.gameObject.SetActive(true);
                        }
                        if (slot.cardBgImage != null && cardRaritySprites != null && rarityIdx < cardRaritySprites.Length)
                        {
                            slot.cardBgImage.sprite = cardRaritySprites[rarityIdx];
                        }
                        if (slot.cardIconImage != null && (!slotCardIconApplied[i] || slotAppliedCardSprites[i] != eq.icon))
                        {
                            slot.cardIconImage.sprite = eq.icon;
                            slot.cardIconImage.enabled = eq.icon != null;
                            slotCardIconApplied[i] = true;
                            slotAppliedCardSprites[i] = eq.icon;
                            if (eq.icon != null)
                            {
                                RectTransform container = slot.cardBgImage != null
                                    ? slot.cardBgImage.rectTransform
                                    : slot.cardRoot;
                                FixedScaleItemIcon.Apply(slot.cardIconImage, container, CardIconScale, CardIconMaxVisiblePx);
                                cardIconApplyCount++;
                            }
                        }
                    }
                }

                // Item Name
                if (slot.nameText != null)
                {
                    slot.nameText.gameObject.SetActive(nameVisible);
                    if (nameVisible)
                    {
                        slot.nameText.text = eq.itemName;
                        slot.nameText.color = RarityTextColors[rarityIdx];
                        FitTextToWidth(slot.nameText, 240f, 24f, 14f);
                    }
                }
            }
        }

        private bool RenderHighRevealOverlay(float t, int f)
        {
            if (highRevealRoot == null) return false;

            float earliestStart = float.MaxValue;
            float latestEnd = float.MinValue;
            bool anyHighActive = false;

            for (int i = 0; i < SlotCount; i++)
            {
                if (!IsHighRarity(i) || !slotOpenStarted[i] || slotOpenFinished[i]) continue;
                float start = slotOpenStartTimes[i];
                float e = t - start;
                float completeTime = GetHighRevealTimings(drawnItems[i].rarity).CompleteTime;
                if (e >= 0f && e < completeTime)
                {
                    anyHighActive = true;
                    if (start < earliestStart) earliestStart = start;
                    float end = start + completeTime;
                    if (end > latestEnd) latestEnd = end;
                }
            }

            if (!anyHighActive)
            {
                HideAllHighRevealElements();
                highRevealRoot.SetActive(false);
                return false;
            }

            // 동시 공개 중 먼저 끝난 영웅 슬롯의 시작 시각도 어두워지기 기준에 포함
            for (int i = 0; i < SlotCount; i++)
            {
                if (!IsHighRarity(i) || !slotOpenStarted[i] || !slotOpenFinished[i]) continue;
                float start = slotOpenStartTimes[i];
                float end = start + GetHighRevealTimings(drawnItems[i].rarity).CompleteTime;
                if (end > earliestStart && start < earliestStart)
                {
                    earliestStart = start;
                }
            }

            highRevealRoot.SetActive(true);

            // 암전: 가장 먼저 연 것 기준으로 0.4초 동안 ease-out-cubic(최대 0.74), 가장 늦게 끝나는 것 0.45초 전부터 0.42초 동안 밝아짐
            if (highRevealDimmer != null)
            {
                highRevealDimmer.color = new Color(0f, 0f, 0f,
                    GachaPresentationCommon.ComputeHighRevealDimmerAlpha(t, earliestStart, latestEnd));
            }

            for (int i = 0; i < SlotCount; i++)
            {
                Image chargeImg = highRevealChargeImages != null && i < highRevealChargeImages.Length ? highRevealChargeImages[i] : null;
                Image orbImg = highRevealOrbImages != null && i < highRevealOrbImages.Length ? highRevealOrbImages[i] : null;
                Image fgImg = highRevealForegroundImages != null && i < highRevealForegroundImages.Length ? highRevealForegroundImages[i] : null;
                Image coreImg = highRevealCoreImages != null && i < highRevealCoreImages.Length ? highRevealCoreImages[i] : null;
                RectTransform cardRoot = highRevealCardRoots != null && i < highRevealCardRoots.Length ? highRevealCardRoots[i] : null;
                Image cardBg = highRevealCardBgImages != null && i < highRevealCardBgImages.Length ? highRevealCardBgImages[i] : null;
                Image cardIcon = highRevealCardIconImages != null && i < highRevealCardIconImages.Length ? highRevealCardIconImages[i] : null;

                // 새 연출에서는 구슬 단독 이미지(Orb_i)를 쓰지 않는다.
                if (orbImg != null)
                {
                    orbImg.material = null;
                    orbImg.enabled = false;
                }

                if (!IsHighRarity(i) || !slotOpenStarted[i])
                {
                    HideHighRevealSlot(i, chargeImg, fgImg, coreImg, cardRoot, cardBg, cardIcon);
                    continue;
                }

                Sprite itemIcon = drawnItems[i].icon;
                Rarity rarity = drawnItems[i].rarity;
                bool isLeg = rarity >= Rarity.Legendary;
                int rarityIdx = isLeg ? 4 : 3;
                HighRevealTimings timings = GetHighRevealTimings(rarity);
                float start = slotOpenStartTimes[i];
                float e = t - start;

                // 동시 공개 중 먼저 끝난 영웅 슬롯은 전체 공개가 끝날 때까지 덮개 카드를 유지해 갑자기 어두워지지 않게 한다.
                bool activeNow = !slotOpenFinished[i] && e >= 0f && e < timings.CompleteTime;
                bool finishedDuringBatch = slotOpenFinished[i] && (start + timings.CompleteTime) > earliestStart && e >= timings.CardShow;
                if (!activeNow && !finishedDuringBatch)
                {
                    HideHighRevealSlot(i, chargeImg, fgImg, coreImg, cardRoot, cardBg, cardIcon);
                    continue;
                }

                Vector2 center = new Vector2(SmallOrbCenterDotsX[i] * DotScale + 4f, -(SmallOrbCenterDotY * DotScale + 4f));

                // 1) OpenCharge (배율 8, 0 ~ BurstStart)
                if (chargeImg != null)
                {
                    Sprite[] openChargeFrames = isLeg ? openChargeLegendaryFrames : openChargeEpicFrames;
                    if (activeNow && e < timings.BurstStart && openChargeFrames != null && openChargeFrames.Length > 0)
                    {
                        int cIdx = Mathf.FloorToInt(e / HighFrameDuration + HighFrameEpsilon);
                        if (cIdx >= 0 && cIdx < openChargeFrames.Length && openChargeFrames[cIdx] != null)
                        {
                            Sprite sp = openChargeFrames[cIdx];
                            chargeImg.sprite = sp;
                            chargeImg.rectTransform.anchoredPosition = center;
                            chargeImg.rectTransform.sizeDelta = sp.rect.size * DotScale;
                            chargeImg.enabled = true;
                        }
                        else
                        {
                            chargeImg.enabled = false;
                        }
                    }
                    else
                    {
                        chargeImg.enabled = false;
                    }
                }

                // 2) 덮개 카드 (막 위, CardShow 이후 표시 + 0.25초 드러남 물들임, 투명도 1)
                bool showOverlayCard = e >= timings.CardShow;
                RenderHighRevealOverlayCard(i, showOverlayCard, e, timings.CardShow, rarityIdx, isLeg, itemIcon, center, cardRoot, cardBg, cardIcon);

                // 3) 폭발 시트 (배율 7.5, BurstStart 이후) & 4) OpenCore_Legendary (배율 7.5, 폭발 프레임 3~16)
                GachaPresentationCommon.RenderHighRevealBurstAndCore(
                    activeNow, e, timings.BurstStart, isLeg, center,
                    fgImg, coreImg,
                    revealEpicFrames, revealLegendaryFrames, openCoreLegendaryFrames);
            }

            return true;
        }

        private void RenderHighRevealOverlayCard(
            int index,
            bool visible,
            float elapsed,
            float cardShowTime,
            int rarityIdx,
            bool isLegendary,
            Sprite itemIcon,
            Vector2 center,
            RectTransform cardRoot,
            Image cardBg,
            Image cardIcon)
        {
            if (cardRoot == null) return;

            if (!visible)
            {
                if (cardRoot.gameObject.activeSelf) cardRoot.gameObject.SetActive(false);
                ClearOverlayCardFlash(cardBg, cardIcon);
                slotOverlayCardIconApplied[index] = false;
                slotOverlayAppliedCardSprites[index] = null;
                return;
            }

            cardRoot.anchoredPosition = center;
            if (!cardRoot.gameObject.activeSelf) cardRoot.gameObject.SetActive(true);

            if (cardBg != null && cardRaritySprites != null && rarityIdx < cardRaritySprites.Length)
            {
                cardBg.sprite = cardRaritySprites[rarityIdx];
                cardBg.color = Color.white;
            }

            if (cardIcon != null && (!slotOverlayCardIconApplied[index] || slotOverlayAppliedCardSprites[index] != itemIcon))
            {
                cardIcon.sprite = itemIcon;
                cardIcon.color = Color.white;
                cardIcon.enabled = itemIcon != null;
                slotOverlayCardIconApplied[index] = true;
                slotOverlayAppliedCardSprites[index] = itemIcon;
                if (itemIcon != null)
                {
                    RectTransform container = cardBg != null ? cardBg.rectTransform : cardRoot;
                    FixedScaleItemIcon.Apply(cardIcon, container, CardIconScale, CardIconMaxVisiblePx);
                }
            }

            // 드러남 물들임 (0.25초, k=1->0, k*0.95, k>=0.6 흰색 / 이후 등급 밝은 색, 투명도 1)
            GachaPresentationCommon.ApplyOverlayCardFlash(
                elapsed, cardShowTime, isLegendary, cardBg, cardIcon,
                ref highRevealFlashMaterials[index], ref cachedFlashShader);
        }

        private static void ClearOverlayCardFlash(Image cardBg, Image cardIcon)
        {
            if (cardBg != null && cardBg.material != null) cardBg.material = null;
            if (cardIcon != null && cardIcon.material != null) cardIcon.material = null;
        }

        private void HideHighRevealSlot(
            int index,
            Image chargeImg,
            Image fgImg,
            Image coreImg,
            RectTransform cardRoot,
            Image cardBg,
            Image cardIcon)
        {
            if (chargeImg != null) chargeImg.enabled = false;
            if (fgImg != null) fgImg.enabled = false;
            if (coreImg != null) coreImg.enabled = false;
            ClearOverlayCardFlash(cardBg, cardIcon);
            if (cardRoot != null && cardRoot.gameObject.activeSelf) cardRoot.gameObject.SetActive(false);
            slotOverlayCardIconApplied[index] = false;
            slotOverlayAppliedCardSprites[index] = null;
        }

        private void HideAllHighRevealElements()
        {
            if (highRevealDimmer != null) highRevealDimmer.color = Color.clear;
            for (int i = 0; i < SlotCount; i++)
            {
                Image chargeImg = highRevealChargeImages != null && i < highRevealChargeImages.Length ? highRevealChargeImages[i] : null;
                Image orbImg = highRevealOrbImages != null && i < highRevealOrbImages.Length ? highRevealOrbImages[i] : null;
                Image fgImg = highRevealForegroundImages != null && i < highRevealForegroundImages.Length ? highRevealForegroundImages[i] : null;
                Image coreImg = highRevealCoreImages != null && i < highRevealCoreImages.Length ? highRevealCoreImages[i] : null;
                RectTransform cardRoot = highRevealCardRoots != null && i < highRevealCardRoots.Length ? highRevealCardRoots[i] : null;
                Image cardBg = highRevealCardBgImages != null && i < highRevealCardBgImages.Length ? highRevealCardBgImages[i] : null;
                Image cardIcon = highRevealCardIconImages != null && i < highRevealCardIconImages.Length ? highRevealCardIconImages[i] : null;
                if (orbImg != null)
                {
                    orbImg.material = null;
                    orbImg.enabled = false;
                }
                HideHighRevealSlot(i, chargeImg, fgImg, coreImg, cardRoot, cardBg, cardIcon);
            }
        }

        private void SetSmallOrbHidden(SmallOrbSlotRefs slot)
        {
            if (slot.floorImage != null) slot.floorImage.enabled = false;
            if (slot.ballGlowImage != null) slot.ballGlowImage.enabled = false;
            if (slot.ballImage != null) slot.ballImage.enabled = false;
            if (slot.cardRoot != null) slot.cardRoot.gameObject.SetActive(false);
            if (slot.nameText != null) slot.nameText.gameObject.SetActive(false);
            if (slot.popImage != null) slot.popImage.enabled = false;
        }

        private Sprite GetBigOrbSprite(int tierColor, int hotLevel, int frameIndex)
        {
            if (tierColor < 0) return orbDimSprite;

            Sprite[] frames;
            if (tierColor == 2)
            {
                frames = hotLevel >= 3 ? orbGoldHot3Frames
                    : hotLevel == 2 ? orbGoldHot2Frames
                    : hotLevel == 1 ? orbGoldHot1Frames
                    : orbGoldFrames;
            }
            else if (tierColor == 1)
            {
                frames = hotLevel >= 3 ? orbPurpleHot3Frames
                    : hotLevel == 2 ? orbPurpleHot2Frames
                    : hotLevel == 1 ? orbPurpleHot1Frames
                    : orbPurpleFrames;
            }
            else
            {
                frames = hotLevel >= 3 ? orbBlueHot3Frames
                    : hotLevel == 2 ? orbBlueHot2Frames
                    : hotLevel == 1 ? orbBlueHot1Frames
                    : orbBlueFrames;
            }

            if (frames == null || frames.Length == 0) return orbDimSprite;
            return frames[Mathf.Abs(frameIndex) % frames.Length];
        }

        private Sprite[] GetRarityBallFrames(int rarityIdx)
        {
            switch (rarityIdx)
            {
                case 0: return ballCommonFrames;
                case 1: return ballUncommonFrames;
                case 2: return ballRareFrames;
                case 3: return ballEpicFrames;
                case 4: return ballLegendaryFrames;
                default: return ballClosedFrames;
            }
        }

        public void RefreshCurrencyAndButtons()
        {
            string goldStr = $"{currentGold:N0}";
            string tokenStr = $"{currentTokens:N0}";
            string costStr = $"{currentGoldCost:N0}";
            string tokenCostStr = $"{currentTokenCost:N0}";

            if (idleOwnedGoldText != null) idleOwnedGoldText.text = goldStr;
            if (idleOwnedTokenText != null) idleOwnedTokenText.text = tokenStr;
            if (resultOwnedGoldText != null) resultOwnedGoldText.text = goldStr;

            bool canInteract = state == ShopOrbState.Idle || state == ShopOrbState.AllOpened;
            bool goldEnough = currentGold >= currentGoldCost;
            bool tokenEnough = currentTokens >= currentTokenCost;

            // Idle buttons
            if (goldDrawButton != null) goldDrawButton.interactable = canInteract && goldEnough;
            if (goldDrawButtonImage != null)
            {
                goldDrawButtonImage.sprite = (!canInteract || !goldEnough) ? btn82Off : btn82Normal;
            }
            if (goldDrawLabel != null) goldDrawLabel.color = canInteract ? TextPrimaryColor : TextDisabledColor;
            if (goldDrawCostText != null)
            {
                goldDrawCostText.text = costStr;
                goldDrawCostText.color = !goldEnough ? TextInsufficientColor : (canInteract ? TextPrimaryColor : TextDisabledColor);
            }

            if (advancedDrawButton != null) advancedDrawButton.interactable = canInteract && tokenEnough;
            if (advancedDrawButtonImage != null)
            {
                advancedDrawButtonImage.sprite = (!canInteract || !tokenEnough) ? btn82Off : btn82Normal;
            }
            if (advancedDrawLabel != null)
            {
                advancedDrawLabel.color = (canInteract && tokenEnough) ? TextAdvancedColor : TextDisabledColor;
            }
            if (advancedDrawCostText != null)
            {
                advancedDrawCostText.text = tokenCostStr;
                advancedDrawCostText.color = !tokenEnough ? TextInsufficientColor : (canInteract ? TextPrimaryColor : TextDisabledColor);
            }

            // Open All button
            bool canOpenAll = (state == ShopOrbState.OrbsReady || state == ShopOrbState.Opening) && !openAllActive;
            if (openAllButton != null) openAllButton.interactable = canOpenAll;
            if (openAllButtonImage != null) openAllButtonImage.sprite = canOpenAll ? btn100Normal : btn100Off;
            if (openAllLabel != null) openAllLabel.color = canOpenAll ? TextPrimaryColor : TextDisabledColor;

            // Draw Again buttons
            if (drawAgainGoldButton != null) drawAgainGoldButton.interactable = canInteract && goldEnough;
            if (drawAgainGoldButtonImage != null)
            {
                drawAgainGoldButtonImage.sprite = (!canInteract || !goldEnough) ? btn82Off : btn82Normal;
            }
            if (drawAgainGoldLabel != null) drawAgainGoldLabel.color = canInteract ? TextPrimaryColor : TextDisabledColor;
            if (drawAgainGoldCostText != null)
            {
                drawAgainGoldCostText.text = costStr;
                drawAgainGoldCostText.color = !goldEnough ? TextInsufficientColor : (canInteract ? TextPrimaryColor : TextDisabledColor);
            }

            if (drawAgainAdvancedButton != null) drawAgainAdvancedButton.interactable = canInteract && tokenEnough;
            if (drawAgainAdvancedButtonImage != null)
            {
                drawAgainAdvancedButtonImage.sprite = (!canInteract || !tokenEnough) ? btn82Off : btn82Normal;
            }
            if (drawAgainAdvancedLabel != null)
            {
                drawAgainAdvancedLabel.color = (canInteract && tokenEnough) ? TextAdvancedColor : TextDisabledColor;
            }
            if (drawAgainAdvancedCostText != null)
            {
                drawAgainAdvancedCostText.text = tokenCostStr;
                drawAgainAdvancedCostText.color = !tokenEnough ? TextInsufficientColor : (canInteract ? TextPrimaryColor : TextDisabledColor);
            }

            // 골드/토큰 부족 안내 문구 자동 갱신 (대기 상태에서 별도 빈칸 부족 문구가 없을 때)
            if (state == ShopOrbState.Idle && string.IsNullOrEmpty(activeFeedbackMessage) && !goldEnough)
            {
                if (feedbackMessageText != null)
                {
                    feedbackMessageText.text = GetInsufficientGoldMessage();
                    feedbackMessageText.color = TextFeedbackColor;
                    feedbackMessageText.gameObject.SetActive(true);
                }
            }
        }

        public void RefreshLocalizedTexts()
        {
            if (goldDrawLabel != null)
            {
                goldDrawLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.shop.draw", "뽑기", "Draw");
                FitTextToWidth(goldDrawLabel, 185f, 24f, 14f);
            }
            if (advancedDrawLabel != null)
            {
                advancedDrawLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.shop.draw_advanced", "고급 뽑기", "Advanced");
                FitTextToWidth(advancedDrawLabel, 215f, 24f, 14f);
            }
            if (openAllLabel != null)
            {
                openAllLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.shop.open_all", "전체 열기", "Open All");
                FitTextToWidth(openAllLabel, 440f, 24f, 14f);
            }
            if (drawAgainGoldLabel != null)
            {
                drawAgainGoldLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.shop.draw_again", "다시 뽑기", "Draw Again");
                FitTextToWidth(drawAgainGoldLabel, 185f, 24f, 14f);
            }
            if (drawAgainAdvancedLabel != null)
            {
                drawAgainAdvancedLabel.text = LocalizationText.Get(LocalizationTables.UI, "ui.shop.draw_advanced", "고급 뽑기", "Advanced");
                FitTextToWidth(drawAgainAdvancedLabel, 215f, 24f, 14f);
            }
            if (skipHintText != null)
            {
                skipHintText.text = LocalizationText.Get(LocalizationTables.UI, "ui.shop.skip_hint", "클릭하면 건너뛰기", "Click to skip");
                skipHintText.color = TextSkipHintColor;
            }
        }

        public static string GetInsufficientGoldMessage() =>
            LocalizationText.Get(LocalizationTables.UI, "ui.shop.not_enough_gold", "골드가 부족합니다.", "Not enough gold.");

        public static string GetInsufficientTokenMessage() =>
            LocalizationText.Get(LocalizationTables.UI, "ui.shop.not_enough_token", "토큰이 부족합니다.", "Not enough tokens.");

        public static string GetBagFullMessage() =>
            LocalizationText.Get(LocalizationTables.UI, "ui.shop.bag_full", "가방에 빈칸이 5개 필요합니다.", "Need 5 empty bag slots.");

        private static void FitTextToWidth(TextMeshProUGUI text, float maxWidth, float defaultSize, float minSize)
            => GachaPresentationCommon.FitTextToWidth(text, maxWidth, defaultSize, minSize);

        private void ApplySmallOrbFlash(int index, Image target, Color color, float amount)
        {
            Material mat = GachaPresentationCommon.EnsureFlashMaterial(ref smallOrbFlashMaterials[index], ref cachedFlashShader);
            if (mat == null) return;
            mat.SetColor(FlashColorId, color);
            mat.SetFloat(FlashAmountId, amount);
            target.material = mat;
        }

        private void ClearSmallOrbFlash(int index, Image target)
        {
            if (target != null && target.material != null)
            {
                target.material = null;
            }
        }

        private static void DestroyMaterialSafe(ref Material mat)
            => GachaPresentationCommon.DestroyMaterialSafe(ref mat);

        private void HandleLanguageChanged()
        {
            RefreshLocalizedTexts();
            RenderFrame(simTime);
        }

        private void HandleLocaleChanged(Locale _) => HandleLanguageChanged();
    }
}
