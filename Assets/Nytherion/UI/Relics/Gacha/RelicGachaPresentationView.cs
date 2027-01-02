using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Relics;
using Nytherion.UI.Inventory;
using Nytherion.UI.RelicBoard;
using Nytherion.UI.Shop;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace Nytherion.UI.Relics.Gacha
{
    public class RelicGachaPresentationView : MonoBehaviour, IGachaSlotInteractionHandler
    {
        public const int MaxSlotCount = 10;
        public const float DotScale = GachaPresentationCommon.DotScale;       // 8
        public const float UiDotScale = GachaPresentationCommon.UiDotScale;   // 5
        public const float CardDotScale = 4f;                                 // 46x46 * 4 = 184px

        // 시간표 상수 (SPEC.md & preview.py 기준)
        public const float DrawPressTime = 0.8f;
        public const float TokenLaunchGap = 0.02f;
        public const float SingleTokenFlightDuration = 0.45f;
        public const float SingleLandTime = 1.25f;
        public const float TenMergeStartTime = 1.45f;
        public const float TenLandTime = 1.65f;
        public const float SocketImpactDropDuration = 0.05f;
        public const float SocketRawGemDuration = 0.10f;
        public const float FlowDelayAfterLand = 0.05f;
        public const float FlowDuration = 0.25f;
        public const float AwakeFlashDuration = 0.15f;
        public const float GatherDelayAfterFlow = 0.05f;
        public const float SingleBurstTime = 3.15f;
        public const float TenBurstTime = 3.55f;
        public const float BeamDuration = 1.15f;
        public const float SlabDropStart = 1.0f;
        public const float SlabDropDuration = 0.5f;
        public const float FallStartOffset = 1.4f;
        public const float FallLandOffset = 0.25f;

        public const float OpenAllInterval = 0.10f;
        public const float OpenAllHighDelayAfterLow = 0.60f;
        public const float LowShakeEnd = 0.18f;
        public const float LowCardShow = 0.30f;
        public const float LowPopDuration = 0.35f; // 7장 @ 0.05s
        public const float LowNameShow = 0.50f;
        public const float LowCompleteTime = 0.90f;
        public const float ReturnToIdleGuardSeconds = 0.35f;

        public static readonly Vector2Int SingleSlotCenterDot = new Vector2Int(120, 61);
        public static readonly Vector2Int[] TenSlotCenterDots =
        {
            new Vector2Int(52, 32), new Vector2Int(86, 32), new Vector2Int(120, 32), new Vector2Int(154, 32), new Vector2Int(188, 32),
            new Vector2Int(52, 78), new Vector2Int(86, 78), new Vector2Int(120, 78), new Vector2Int(154, 78), new Vector2Int(188, 78)
        };

        // 아랫줄 먼저 [1,3,0,4,2], 그다음 윗줄 [6,8,5,9,7] (0.07s 간격)
        public static readonly int[] TenFallOrder = { 6, 8, 5, 9, 7, 1, 3, 0, 4, 2 };
        public const float TenFallOrderStep = 0.07f;

        private static readonly Color TextPrimaryColor = new Color32(240, 244, 250, 255);
        private static readonly Color TextDisabledColor = new Color32(0x5D, 0x67, 0x79, 255);     // #5d6779
        private static readonly Color TextInsufficientColor = new Color32(0xFF, 0x6B, 0x57, 255); // #ff6b57
        private static readonly Color TextFeedbackColor = new Color32(0xFF, 0x8A, 0x70, 255);     // #ff8a70
        private static readonly Color TextTapHintColor = new Color32(0x98, 0xA2, 0xB6, 255);      // #98a2b6
        private static readonly Color TextDuplicateColor = new Color32(0xB9, 0xC3, 0xD3, 255);    // #b9c3d3
        private static readonly Color TextSkipHintColor = new Color32(0xAE, 0xB8, 0xC8, 255);     // #aeb8c8

        private static readonly Color[] RarityTextColors =
        {
            new Color32(0xB8, 0xC0, 0xC6, 255), // Common    #b8c0c6
            new Color32(0x5F, 0xE0, 0x93, 255), // Uncommon  #5fe093
            new Color32(0x6C, 0xC4, 0xFF, 255), // Rare      #6cc4ff
            new Color32(0xD0, 0x8C, 0xFF, 255), // Epic      #d08cff
            new Color32(0xFF, 0xCF, 0x5C, 255)  // Legendary #ffcf5c
        };

        [Serializable]
        public class StoneSlotRefs
        {
            public RectTransform root;
            public Image floorImage;
            public Image fallImage;
            public Image stoneGlowImage;
            public Image stoneImage;
            public RectTransform cardRoot;
            public Image cardBgImage;
            public Image cardIconImage;
            public TextMeshProUGUI nameText;
            public RectTransform duplicateRoot;
            public Image duplicateIconImage;
            public TextMeshProUGUI duplicateText;
            public Image popImage;
            public ShopOrbSlotInteractable interactable;
        }

        [Header("Root & Overlays")]
        [SerializeField] private RectTransform shakeRoot;
        [SerializeField] private Image backdropImage;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Image animDimmerImage;
        [SerializeField] private Image whiteFlashImage;
        [SerializeField] private Button skipCatcherButton;
        [SerializeField] private TextMeshProUGUI skipHintText;

        [Header("Slab Layers (Shock -> Glow -> Slab -> Beam -> Base -> Flow -> Gem -> Spark/Tokens -> Gather/Flecks)")]
        [SerializeField] private Image shockImage;
        [SerializeField] private RectTransform slabRoot;
        [SerializeField] private Image slabGlowImage;
        [SerializeField] private Image slabImage;
        [SerializeField] private Image slabBeamImage;
        [SerializeField] private Image slabBaseImage;
        [SerializeField] private Image slabFlowImage;
        [SerializeField] private Image slabGemImage;
        [SerializeField] private Image socketRawGemImage;
        [SerializeField] private Image gemMergeImage;
        [SerializeField] private Image gemSparkImage;
        [SerializeField] private Image[] flyingTokenImages = new Image[MaxSlotCount];
        [SerializeField] private Image gatherImage;
        [SerializeField] private Image flecksImage;

        [Header("Rune Stones (10)")]
        [SerializeField] private StoneSlotRefs[] slots = new StoneSlotRefs[MaxSlotCount];

        [Header("Epic/Legendary Reveal Overlay")]
        [SerializeField] private GameObject highRevealRoot;
        [SerializeField] private Image highRevealDimmer;
        [SerializeField] private Image[] highRevealChargeImages = new Image[MaxSlotCount];
        [SerializeField] private Image[] highRevealStoneImages = new Image[MaxSlotCount];
        [SerializeField] private RectTransform[] highRevealCardRoots = new RectTransform[MaxSlotCount];
        [SerializeField] private Image[] highRevealCardBgImages = new Image[MaxSlotCount];
        [SerializeField] private Image[] highRevealCardIconImages = new Image[MaxSlotCount];
        [SerializeField] private Image[] highRevealBurstImages = new Image[MaxSlotCount];
        [SerializeField] private Image[] highRevealCoreImages = new Image[MaxSlotCount];
        [SerializeField] private TextMeshProUGUI[] highRevealNameTexts = new TextMeshProUGUI[MaxSlotCount];
        [SerializeField] private RectTransform[] highRevealDupRoots = new RectTransform[MaxSlotCount];
        [SerializeField] private Image[] highRevealDupIcons = new Image[MaxSlotCount];
        [SerializeField] private TextMeshProUGUI[] highRevealDupTexts = new TextMeshProUGUI[MaxSlotCount];

        [Header("Top-Left Token HUD & Close")]
        [SerializeField] private GameObject ownedTokenRoot;
        [SerializeField] private TextMeshProUGUI ownedTokenText;
        [SerializeField] private Button closeButton;

        [Header("Idle UI")]
        [SerializeField] private GameObject idleUiRoot;
        [SerializeField] private Button draw1Button;
        [SerializeField] private Image draw1ButtonImage;
        [SerializeField] private TextMeshProUGUI draw1Label;
        [SerializeField] private TextMeshProUGUI draw1CostText;
        [SerializeField] private Button draw10Button;
        [SerializeField] private Image draw10ButtonImage;
        [SerializeField] private TextMeshProUGUI draw10Label;
        [SerializeField] private TextMeshProUGUI draw10CostText;
        [SerializeField] private TextMeshProUGUI feedbackMessageText;

        [Header("Result Bar UI")]
        [SerializeField] private GameObject resultBarRoot;
        [SerializeField] private Button openAllButton;
        [SerializeField] private Image openAllButtonImage;
        [SerializeField] private TextMeshProUGUI openAllLabel;
        [SerializeField] private TextMeshProUGUI tapToOpenText;
        [SerializeField] private GameObject drawAgainGroup;
        [SerializeField] private Button drawAgain1Button;
        [SerializeField] private Image drawAgain1ButtonImage;
        [SerializeField] private TextMeshProUGUI drawAgain1Label;
        [SerializeField] private TextMeshProUGUI drawAgain1CostText;
        [SerializeField] private Button drawAgain10Button;
        [SerializeField] private Image drawAgain10ButtonImage;
        [SerializeField] private TextMeshProUGUI drawAgain10Label;
        [SerializeField] private TextMeshProUGUI drawAgain10CostText;

        [Header("Sprites - Slab")]
        [SerializeField] private Sprite[] slabSleepFrames;      // 8
        [SerializeField] private Sprite[] slabIdleFrames;       // 8
        [SerializeField] private Sprite[] slabHotBlueFrames;    // 3
        [SerializeField] private Sprite[] slabHotPurpleFrames;  // 3
        [SerializeField] private Sprite[] slabHotGoldFrames;    // 3
        [SerializeField] private Sprite slabDimSprite;
        [SerializeField] private Sprite slabBaseSprite;
        [SerializeField] private Sprite slabGemBlueSprite;
        [SerializeField] private Sprite slabGemPurpleSprite;
        [SerializeField] private Sprite slabGemGoldSprite;
        [SerializeField] private Sprite[] slabFlowBlueFrames;   // 8
        [SerializeField] private Sprite slabFlowPurpleSprite;
        [SerializeField] private Sprite slabFlowGoldSprite;
        [SerializeField] private Sprite slabGlowBlueSprite;
        [SerializeField] private Sprite slabGlowPurpleSprite;
        [SerializeField] private Sprite slabGlowGoldSprite;
        [SerializeField] private Sprite gemMergedSprite;
        [SerializeField] private Sprite[] gemMergeFrames;       // 5
        [SerializeField] private Sprite[] gemSpark1Frames;      // 6
        [SerializeField] private Sprite[] gemSpark10Frames;     // 6
        [SerializeField] private Sprite[] slabBeamBlueFrames;   // 23
        [SerializeField] private Sprite[] slabBeamPurpleFrames; // 23
        [SerializeField] private Sprite[] slabBeamGoldFrames;   // 23

        [Header("Sprites - Shared Draw FX")]
        [SerializeField] private Sprite[] gatherFrames;         // 31 (existing)
        [SerializeField] private Sprite[] shockEpicFrames;      // 10 (existing)
        [SerializeField] private Sprite[] shockLegendaryFrames; // 13 (existing)
        [SerializeField] private Sprite[] flecksEpicFrames;     // 38 (existing)
        [SerializeField] private Sprite[] flecksLegendaryFrames;// 38 (existing)
        [SerializeField] private Sprite[] fallSingleBlueFrames; // 15 (existing Fall_Blue)
        [SerializeField] private Sprite[] fallSinglePurpleFrames;
        [SerializeField] private Sprite[] fallSingleGoldFrames;
        [SerializeField] private Sprite[] fallTopBlueFrames;    // 15
        [SerializeField] private Sprite[] fallTopPurpleFrames;
        [SerializeField] private Sprite[] fallTopGoldFrames;
        [SerializeField] private Sprite[] fallBottomBlueFrames; // 15
        [SerializeField] private Sprite[] fallBottomPurpleFrames;
        [SerializeField] private Sprite[] fallBottomGoldFrames;

        [Header("Sprites - RuneStones (each 36 = 6 rows x 6 cols)")]
        [SerializeField] private Sprite[] runeStone1Frames;
        [SerializeField] private Sprite[] runeStone2Frames;
        [SerializeField] private Sprite[] runeStone3Frames;
        [SerializeField] private Sprite[] runeStone4Frames;
        [SerializeField] private Sprite[] runeStone5Frames;

        [Header("Sprites - Floor, Glow, Cards, Pop, High Reveal")]
        [SerializeField] private Sprite floorBlueSprite;
        [SerializeField] private Sprite[] floorRaritySprites;      // 0..4
        [SerializeField] private Sprite[] ballGlowRaritySprites;   // 0..4
        [SerializeField] private Sprite[] relicCardRaritySprites;  // 0..4
        [SerializeField] private Sprite[] stonePopCommonFrames;    // 7
        [SerializeField] private Sprite[] stonePopUncommonFrames;  // 7
        [SerializeField] private Sprite[] stonePopRareFrames;      // 7
        [SerializeField] private Sprite[] stoneChargeEpicFrames;   // 24
        [SerializeField] private Sprite[] stoneChargeLegendaryFrames; // 30
        [SerializeField] private Sprite[] revealEpicFrames;        // 11 (existing ShopRevealEpic)
        [SerializeField] private Sprite[] revealLegendaryFrames;   // 26 (existing ShopRevealLegendary)
        [SerializeField] private Sprite[] openCoreLegendaryFrames; // 14 (existing OpenCore_Legendary)

        [Header("Sprites - Buttons & Currency")]
        [SerializeField] private Sprite btnDrawNormal;
        [SerializeField] private Sprite btnDrawOn;
        [SerializeField] private Sprite btnDrawOff;
        [SerializeField] private Sprite btnOpenAllNormal;
        [SerializeField] private Sprite btnOpenAllOn;
        [SerializeField] private Sprite btnOpenAllOff;
        [SerializeField] private Sprite tokenSprite;
        [SerializeField] private Sprite crystalSprite;

        // Runtime state
        private ShopOrbState state = ShopOrbState.Idle;
        private int activeSlotCount;
        private readonly RelicDrawEntry[] drawnEntries = new RelicDrawEntry[MaxSlotCount];
        private readonly bool[] slotOpenStarted = new bool[MaxSlotCount];
        private readonly float[] slotOpenStartTimes = new float[MaxSlotCount];
        private readonly bool[] slotOpenFinished = new bool[MaxSlotCount];
        private readonly bool[] slotPointerInside = new bool[MaxSlotCount];
        private readonly bool[] slotCardRevealed = new bool[MaxSlotCount];
        private readonly Sprite[] slotAppliedCardSprites = new Sprite[MaxSlotCount];
        private readonly bool[] slotCardIconApplied = new bool[MaxSlotCount];
        private readonly Sprite[] slotOverlayAppliedCardSprites = new Sprite[MaxSlotCount];
        private readonly bool[] slotOverlayCardIconApplied = new bool[MaxSlotCount];

        private float simTime;
        private int highestTier; // 0=Blue, 1=Purple, 2=Gold
        private bool openAllActive;
        private int skipConsumedFrame = -1;
        private float allOpenedAtUnscaledTime = float.NegativeInfinity;
        private string cachedSkipHintStr = "클릭하면 건너뛰기";
        private string cachedReturnHintStr = "빈 곳을 클릭하면 처음으로";
        private int tooltipShownSlotIndex = -1;
        private bool burstSoundPlayed;
        private bool isLocalizationSubscribed;

        private int currentTokens;
        private int tokensBeforeDraw;
        private string activeFeedbackMessage = string.Empty;
        private RelicTooltip boundTooltip;

        private readonly Material[] stoneFlashMaterials = new Material[MaxSlotCount];
        private readonly Material[] highRevealFlashMaterials = new Material[MaxSlotCount];
        private Shader cachedFlashShader;

        // Slab_Glow_*.png 원본 알파(62/255)의 Linear 색 공간 합성 보정 기준값
        private const float SlabGlowBurstBakedAlpha = 0.30f;

        // preview.py (random.seed(9), 22개) 기둥 옆 상승 세로 입자 사양 (CX=120, CY=47)
        private readonly struct BeamStreakSpec
        {
            public readonly float X;
            public readonly float Speed;
            public readonly float Delay;
            public readonly int Length;

            public BeamStreakSpec(float x, float speed, float delay, int length)
            {
                X = x;
                Speed = speed;
                Delay = delay;
                Length = length;
            }
        }

        private static readonly BeamStreakSpec[] BeamStreakSpecs =
        {
            new BeamStreakSpec(151.3427f, 136.3007f, 0.0652f, 4),
            new BeamStreakSpec(156.0556f, 157.6644f, 0.3144f, 5),
            new BeamStreakSpec( 79.4362f,  98.0815f, 0.0593f, 3),
            new BeamStreakSpec(149.1431f, 184.6215f, 0.0833f, 5),
            new BeamStreakSpec( 78.5158f, 101.0948f, 0.1343f, 4),
            new BeamStreakSpec( 75.6209f, 164.6095f, 0.0717f, 6),
            new BeamStreakSpec(163.7915f, 112.4301f, 0.2704f, 3),
            new BeamStreakSpec(151.6237f, 181.1379f, 0.2833f, 5),
            new BeamStreakSpec( 76.4125f, 109.9483f, 0.0192f, 4),
            new BeamStreakSpec(148.7829f, 127.8816f, 0.0829f, 3),
            new BeamStreakSpec( 74.7197f, 163.6234f, 0.0014f, 6),
            new BeamStreakSpec( 76.0939f, 166.4363f, 0.0711f, 4),
            new BeamStreakSpec( 91.3363f,  90.8253f, 0.3212f, 3),
            new BeamStreakSpec(156.7518f, 140.0803f, 0.0694f, 5),
            new BeamStreakSpec( 81.2256f,  96.8820f, 0.0327f, 4),
            new BeamStreakSpec( 75.2057f, 147.9800f, 0.2519f, 5),
            new BeamStreakSpec(157.1012f,  94.1200f, 0.2122f, 3),
            new BeamStreakSpec(160.7376f, 104.9304f, 0.2013f, 4),
            new BeamStreakSpec(165.0185f,  93.4238f, 0.0829f, 2),
            new BeamStreakSpec( 79.2801f, 151.1127f, 0.2960f, 5),
            new BeamStreakSpec( 76.6526f, 142.2059f, 0.0385f, 4),
            new BeamStreakSpec(155.0260f, 178.1709f, 0.1408f, 6)
        };

        private static readonly Color BeamStreakBlueHead = new Color32(134, 225, 255, 255);
        private static readonly Color BeamStreakBlueTail = new Color32(60, 134, 240, 255);
        private static readonly Color BeamStreakPurpleHead = new Color32(243, 168, 255, 255);
        private static readonly Color BeamStreakPurpleTail = new Color32(168, 76, 240, 255);
        private static readonly Color BeamStreakGoldHead = new Color32(255, 232, 115, 255);
        private static readonly Color BeamStreakGoldTail = new Color32(251, 181, 44, 255);

        private RectTransform beamStreaksRoot;
        private Image[] beamStreakHeadImages;
        private Image[] beamStreakTailImages;

        public event Action<int> OnDrawRequested;
        public event Action OnCloseRequested;
        public event Action<UISoundType> OnSoundRequested;

        public ShopOrbState State => state;
        public float SimTime => simTime;
        public int ActiveSlotCount => activeSlotCount;
        public int HighestTier => highestTier;
        public bool IsSlotHovered(int index) => index >= 0 && index < activeSlotCount && slotPointerInside[index];
        public bool IsSlotOpened(int index) => index >= 0 && index < activeSlotCount && slotOpenFinished[index];
        public bool IsSlotCardVisible(int index) => index >= 0 && index < activeSlotCount && slotCardRevealed[index];
        public int TooltipShownSlotIndex => tooltipShownSlotIndex;
        public RelicData ActiveTooltipRelic => tooltipShownSlotIndex >= 0 && tooltipShownSlotIndex < activeSlotCount ? drawnEntries[tooltipShownSlotIndex].Relic : null;

        public float CurrentLandTime => activeSlotCount == 1 ? SingleLandTime : TenLandTime;
        public float CurrentFlowStartTime => CurrentLandTime + FlowDelayAfterLand;
        public float CurrentFlowEndTime => CurrentFlowStartTime + FlowDuration;
        public float CurrentGatherStartTime => CurrentFlowEndTime + GatherDelayAfterFlow;
        public float CurrentBurstTime => activeSlotCount == 1 ? SingleBurstTime : TenBurstTime;
        public float CurrentFallBaseTime => CurrentBurstTime + FallStartOffset;
        public float CurrentLandedTime => activeSlotCount == 1
            ? CurrentFallBaseTime + 0.1f + FallLandOffset + 0.3f
            : CurrentFallBaseTime + 0.1f + 9 * TenFallOrderStep + FallLandOffset + 0.3f;
        public float CurrentResultBarShowTime => CurrentLandedTime + 0.1f;

        public static int GetStoneShapeIndex(int slotIndex) => (slotIndex * 2 + slotIndex / 5) % 5;

        public void BindTooltip(RelicTooltip tooltip)
        {
            boundTooltip = tooltip;
        }

        private void Awake()
        {
            BindButtons();
            if (slots != null)
            {
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i]?.interactable != null)
                    {
                        slots[i].interactable.Bind(this, i);
                    }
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
            if (draw1Button != null)
            {
                draw1Button.onClick.RemoveListener(HandleDraw1Clicked);
                draw1Button.onClick.AddListener(HandleDraw1Clicked);
            }
            if (draw10Button != null)
            {
                draw10Button.onClick.RemoveListener(HandleDraw10Clicked);
                draw10Button.onClick.AddListener(HandleDraw10Clicked);
            }
            if (drawAgain1Button != null)
            {
                drawAgain1Button.onClick.RemoveListener(HandleDraw1Clicked);
                drawAgain1Button.onClick.AddListener(HandleDraw1Clicked);
            }
            if (drawAgain10Button != null)
            {
                drawAgain10Button.onClick.RemoveListener(HandleDraw10Clicked);
                drawAgain10Button.onClick.AddListener(HandleDraw10Clicked);
            }
            if (openAllButton != null)
            {
                openAllButton.onClick.RemoveListener(HandleOpenAllClicked);
                openAllButton.onClick.AddListener(HandleOpenAllClicked);
            }
            if (backdropButton == null && backdropImage != null)
            {
                backdropButton = backdropImage.GetComponent<Button>();
            }
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(HandleBackdropClicked);
                backdropButton.onClick.AddListener(HandleBackdropClicked);
            }
            if (skipCatcherButton != null)
            {
                skipCatcherButton.onClick.RemoveListener(HandleSkipClicked);
                skipCatcherButton.onClick.AddListener(HandleSkipClicked);
            }
        }

        public void SetTokenSnapshot(int tokens)
        {
            currentTokens = Mathf.Max(0, tokens);
            if (state == ShopOrbState.Idle)
            {
                tokensBeforeDraw = currentTokens;
            }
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
            activeSlotCount = 0;
            simTime = 0f;
            highestTier = 0;
            openAllActive = false;
            burstSoundPlayed = false;
            skipConsumedFrame = -1;
            allOpenedAtUnscaledTime = float.NegativeInfinity;
            tokensBeforeDraw = currentTokens;
            ClearFeedback();
            RefreshLocalizedTexts();
            RefreshCurrencyAndButtons();
            RenderFrame(0f);
        }

        public void Cleanup()
        {
            HideHoverTooltip();
            if (shakeRoot != null) shakeRoot.anchoredPosition = Vector2.zero;

            for (int i = 0; i < MaxSlotCount; i++)
            {
                drawnEntries[i] = default;
                slotOpenStarted[i] = false;
                slotOpenStartTimes[i] = 0f;
                slotOpenFinished[i] = false;
                slotPointerInside[i] = false;
                slotCardRevealed[i] = false;
                slotAppliedCardSprites[i] = null;
                slotCardIconApplied[i] = false;
                slotOverlayAppliedCardSprites[i] = null;
                slotOverlayCardIconApplied[i] = false;

                if (slots != null && i < slots.Length && slots[i]?.stoneImage != null)
                {
                    slots[i].stoneImage.material = null;
                }
                if (flyingTokenImages != null && i < flyingTokenImages.Length && flyingTokenImages[i] != null)
                {
                    flyingTokenImages[i].enabled = false;
                }
                HideHighRevealSlot(i);
                GachaPresentationCommon.DestroyMaterialSafe(ref stoneFlashMaterials[i]);
                GachaPresentationCommon.DestroyMaterialSafe(ref highRevealFlashMaterials[i]);
            }

            if (highRevealRoot != null) highRevealRoot.SetActive(false);
            if (whiteFlashImage != null) whiteFlashImage.color = Color.clear;
            if (animDimmerImage != null) animDimmerImage.color = Color.clear;
            if (slabGemImage != null) slabGemImage.enabled = false;
            if (socketRawGemImage != null) socketRawGemImage.enabled = false;
            if (slabFlowImage != null) slabFlowImage.enabled = false;
            if (gemMergeImage != null) gemMergeImage.enabled = false;
            if (gemSparkImage != null) gemSparkImage.enabled = false;
            if (slabBeamImage != null) slabBeamImage.enabled = false;
            if (beamStreaksRoot != null) beamStreaksRoot.gameObject.SetActive(false);
            if (gatherImage != null) gatherImage.enabled = false;
            if (shockImage != null) shockImage.enabled = false;
            if (flecksImage != null) flecksImage.enabled = false;
            if (skipHintText != null) skipHintText.gameObject.SetActive(false);
            if (skipCatcherButton != null) skipCatcherButton.gameObject.SetActive(false);
        }

        public void StartDrawPresentation(IReadOnlyList<RelicDrawEntry> entries, int tokensBeforeThisDraw)
        {
            if (entries == null || (entries.Count != 1 && entries.Count != 10)) return;

            Cleanup();
            ClearFeedback();
            activeSlotCount = entries.Count;
            tokensBeforeDraw = Mathf.Max(entries.Count, tokensBeforeThisDraw);
            highestTier = 0;

            for (int i = 0; i < activeSlotCount; i++)
            {
                drawnEntries[i] = entries[i];
                Rarity r = entries[i].Relic != null ? entries[i].Relic.rarity : Rarity.Common;
                if (r >= Rarity.Legendary) highestTier = 2;
                else if (r >= Rarity.Epic && highestTier < 1) highestTier = 1;
            }

            ApplySlotLayoutForCount(activeSlotCount);

            state = ShopOrbState.Drawing;
            simTime = DrawPressTime;
            openAllActive = false;
            burstSoundPlayed = false;
            allOpenedAtUnscaledTime = float.NegativeInfinity;
            RefreshCurrencyAndButtons();
            RenderFrame(simTime);
        }

        private void ApplySlotLayoutForCount(int count)
        {
            if (slots == null) return;
            for (int i = 0; i < MaxSlotCount && i < slots.Length; i++)
            {
                StoneSlotRefs slot = slots[i];
                if (slot == null) continue;
                if (i >= count)
                {
                    if (slot.root != null) slot.root.gameObject.SetActive(false);
                    continue;
                }

                Vector2Int pos = GetSlotCenterDot(i);
                Vector2 centerPx = new Vector2(pos.x * DotScale + 4f, -(pos.y * DotScale + 4f));

                if (slot.floorImage != null)
                {
                    slot.floorImage.rectTransform.anchoredPosition =
                        new Vector2((pos.x - 13) * DotScale, -(pos.y + 14) * DotScale);
                }

                if (slot.fallImage != null)
                {
                    float fallH = count == 1 ? 96f : (i < 5 ? 67f : 113f);
                    slot.fallImage.rectTransform.anchoredPosition = new Vector2((pos.x - 37) * DotScale, 0f);
                    slot.fallImage.rectTransform.sizeDelta = new Vector2(75f * DotScale, fallH * DotScale);
                }

                if (slot.popImage != null)
                {
                    slot.popImage.rectTransform.anchoredPosition =
                        new Vector2((pos.x - 23) * DotScale, -(pos.y - 23) * DotScale);
                }

                if (slot.cardRoot != null)
                {
                    slot.cardRoot.anchoredPosition = centerPx;
                }

                if (slot.interactable != null)
                {
                    RectTransform hitRect = slot.interactable.transform as RectTransform;
                    if (hitRect != null) hitRect.anchoredPosition = centerPx;
                }

                float nameY = -(pos.y * 1.6f + 24.3f) * UiDotScale;
                if (slot.nameText != null)
                {
                    slot.nameText.rectTransform.anchoredPosition = new Vector2(centerPx.x, nameY);
                }

                float dupY = -(pos.y * 1.6f + 24.3f + 7.5f) * UiDotScale;
                if (slot.duplicateRoot != null)
                {
                    slot.duplicateRoot.anchoredPosition = new Vector2(centerPx.x, dupY);
                }

                if (highRevealNameTexts != null && i < highRevealNameTexts.Length && highRevealNameTexts[i] != null)
                {
                    highRevealNameTexts[i].rectTransform.anchoredPosition = new Vector2(centerPx.x, nameY);
                }

                if (highRevealDupRoots != null && i < highRevealDupRoots.Length && highRevealDupRoots[i] != null)
                {
                    highRevealDupRoots[i].anchoredPosition = new Vector2(centerPx.x, dupY);
                }
            }

            // 결과 바 Y 위치 (10회 192, 1회 180)
            float by = (count == 10 ? 192f : 180f) * UiDotScale;
            if (openAllButton != null)
            {
                ((RectTransform)openAllButton.transform).anchoredPosition = new Vector2(142f * UiDotScale, -by);
            }
            if (tapToOpenText != null)
            {
                tapToOpenText.rectTransform.anchoredPosition = new Vector2(192f * UiDotScale, -(by + 7.5f * UiDotScale));
            }
            if (drawAgain1Button != null)
            {
                ((RectTransform)drawAgain1Button.transform).anchoredPosition = new Vector2(104f * UiDotScale, -by);
            }
            if (drawAgain10Button != null)
            {
                ((RectTransform)drawAgain10Button.transform).anchoredPosition = new Vector2(198f * UiDotScale, -by);
            }
        }

        public Vector2Int GetSlotCenterDot(int index)
        {
            if (activeSlotCount == 1) return SingleSlotCenterDot;
            return TenSlotCenterDots[Mathf.Clamp(index, 0, TenSlotCenterDots.Length - 1)];
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy) return;
            StepSimulation(Time.unscaledDeltaTime);
        }

        public void StepSimulation(float unscaledDelta)
        {
            if (unscaledDelta <= 0f) return;
            skipConsumedFrame = -1;

            float remaining = Mathf.Min(unscaledDelta, 5f);
            while (remaining > 0f)
            {
                float step = Mathf.Min(remaining, 0.05f);
                remaining -= step;
                AdvanceSingleStep(step);
            }
            RenderFrame(simTime);
        }

        public void EvaluateAtTimeForVerification(float targetTime)
        {
            simTime = targetTime;
            if (state == ShopOrbState.Drawing && simTime >= CurrentResultBarShowTime)
            {
                state = ShopOrbState.OrbsReady;
            }
            RenderFrame(simTime);
        }

        private void AdvanceSingleStep(float dt)
        {
            simTime += dt;

            if (state == ShopOrbState.Idle) return;

            if (state == ShopOrbState.Drawing)
            {
                if (!burstSoundPlayed && simTime >= CurrentBurstTime)
                {
                    burstSoundPlayed = true;
                    OnSoundRequested?.Invoke(UISoundType.Open);
                }

                if (simTime >= CurrentResultBarShowTime)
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
                for (int i = 0; i < activeSlotCount; i++)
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

                    float completeDur = IsHighRarity(i)
                        ? GachaPresentationCommon.GetHighRevealTimings(drawnEntries[i].Relic.rarity).CompleteTime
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
                    if (state != ShopOrbState.AllOpened)
                    {
                        allOpenedAtUnscaledTime = Time.unscaledTime;
                    }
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
                simTime = CurrentLandedTime + 0.6f;
                burstSoundPlayed = true;
                state = ShopOrbState.OrbsReady;
                RefreshCurrencyAndButtons();
                RenderFrame(simTime);
                return;
            }

            if (state == ShopOrbState.Opening)
            {
                bool skippedAny = false;
                for (int i = 0; i < activeSlotCount; i++)
                {
                    if (slotOpenStarted[i] && !slotOpenFinished[i])
                    {
                        float completeDur = IsHighRarity(i)
                            ? GachaPresentationCommon.GetHighRevealTimings(drawnEntries[i].Relic.rarity).CompleteTime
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
                    for (int i = 0; i < activeSlotCount; i++)
                    {
                        if (!slotOpenFinished[i]) { allDone = false; break; }
                    }
                    if (allDone && state != ShopOrbState.AllOpened)
                    {
                        allOpenedAtUnscaledTime = Time.unscaledTime;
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
            if (index < 0 || index >= activeSlotCount) return;
            slotPointerInside[index] = true;

            bool highBlocking = IsHighRevealBlocking();
            if (slotCardRevealed[index] && drawnEntries[index].Relic != null && !highBlocking)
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
            if (index < 0 || index >= activeSlotCount) return;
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
            if (index < 0 || index >= activeSlotCount) return;

            if (state == ShopOrbState.Drawing || IsHighRevealBlocking())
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
            if (index < 0 || index >= activeSlotCount || slotOpenStarted[index]) return;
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
            if (openAllActive || activeSlotCount <= 1) return;

            int scheduled = GachaPresentationCommon.ScheduleOpenAll(
                activeSlotCount,
                simTime,
                OpenAllInterval,
                lowFirst: true,
                highDelayAfterLow: OpenAllHighDelayAfterLow,
                IsHighRarity,
                slotOpenStarted,
                slotOpenStartTimes,
                slotOpenFinished);

            if (scheduled > 0)
            {
                openAllActive = true;
                state = ShopOrbState.Opening;
                OnSoundRequested?.Invoke(UISoundType.Click);
                RefreshCurrencyAndButtons();
                RenderFrame(simTime);
            }
        }

        private void HandleDraw1Clicked()
        {
            if (Time.frameCount == skipConsumedFrame) return;
            if (state != ShopOrbState.Idle && state != ShopOrbState.AllOpened) return;
            OnDrawRequested?.Invoke(1);
        }

        private void HandleDraw10Clicked()
        {
            if (Time.frameCount == skipConsumedFrame) return;
            if (state != ShopOrbState.Idle && state != ShopOrbState.AllOpened) return;
            OnDrawRequested?.Invoke(10);
        }

        private void HandleCloseClicked()
        {
            OnCloseRequested?.Invoke();
        }

        /// <summary>
        /// 결과 화면(AllOpened)에서 빈 배경을 클릭하면 첫 화면(석판)으로 돌아간다.
        /// 마지막 카드 공개·건너뛰기 직후 실수 클릭을 막기 위해 0.35초(unscaled) 동안은 무시한다.
        /// </summary>
        public void HandleBackdropClicked()
        {
            if (Time.frameCount == skipConsumedFrame) return;
            if (state != ShopOrbState.AllOpened) return;
            if (Time.unscaledTime - allOpenedAtUnscaledTime < ReturnToIdleGuardSeconds) return;

            OnSoundRequested?.Invoke(UISoundType.Click);
            ResetToIdle();
        }

        private bool IsHighRarity(int index)
        {
            return index >= 0 && index < activeSlotCount &&
                   drawnEntries[index].Relic != null &&
                   drawnEntries[index].Relic.rarity >= Rarity.Epic;
        }

        private bool IsHighRevealBlocking()
        {
            for (int i = 0; i < activeSlotCount; i++)
            {
                if (IsHighRarity(i) && slotOpenStarted[i] && !slotOpenFinished[i])
                {
                    float e = simTime - slotOpenStartTimes[i];
                    float completeDur = GachaPresentationCommon.GetHighRevealTimings(drawnEntries[i].Relic.rarity).CompleteTime;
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
            float u0 = CurrentBurstTime;
            float g0 = CurrentGatherStartTime;
            float landed = CurrentLandedTime;

            // 1. 화면 흔들림
            if (shakeRoot != null)
            {
                shakeRoot.anchoredPosition = GachaPresentationCommon.ComputeBurstShakePx(t, u0, highestTier, isDrawing, DotScale);
            }

            // 2. 암전 (Linear 보정 적용)
            if (animDimmerImage != null)
            {
                float dimAlpha = GachaPresentationCommon.ComputeDrawDimmerAlpha(
                    t, isDrawing, g0, u0, FallStartOffset, landed);
                animDimmerImage.color = new Color(0f, 0f, 0f, dimAlpha);
            }

            // 3. 흰 번쩍임
            if (whiteFlashImage != null)
            {
                whiteFlashImage.color = GachaPresentationCommon.ComputeWhiteFlashColor(t, isDrawing, u0);
            }

            // 4. 달빛 룬 석판 & 받침 & 홈 & 빛길 & 토큰 비행 & 모으기/폭발
            RenderSlabAndTokens(t, f, isIdle, isDrawing);

            // 5. 보유 토큰 HUD 가시성 및 감소 연출
            if (ownedTokenRoot != null)
            {
                bool showToken = isIdle || (isDrawing && t < u0) || (!isDrawing && !isIdle) || (isDrawing && t > CurrentResultBarShowTime);
                ownedTokenRoot.SetActive(showToken);
                if (showToken && ownedTokenText != null)
                {
                    int displayedTokens = currentTokens;
                    if (isDrawing && t < u0)
                    {
                        if (t < DrawPressTime)
                        {
                            displayedTokens = tokensBeforeDraw;
                        }
                        else
                        {
                            int departed = Mathf.Min(activeSlotCount, Mathf.FloorToInt((t - DrawPressTime) / TokenLaunchGap) + 1);
                            displayedTokens = Mathf.Max(0, tokensBeforeDraw - departed);
                        }
                    }
                    ownedTokenText.text = displayedTokens.ToString("N0");
                }
            }

            // 6. Idle UI / Result Bar 가시성
            if (idleUiRoot != null)
            {
                idleUiRoot.SetActive(isIdle || (isDrawing && t < u0));
            }
            if (resultBarRoot != null)
            {
                bool showResultBar = !isIdle && (!isDrawing || t > CurrentResultBarShowTime);
                resultBarRoot.SetActive(showResultBar);
                if (showResultBar)
                {
                    bool allOpened = state == ShopOrbState.AllOpened;
                    if (drawAgainGroup != null) drawAgainGroup.SetActive(allOpened);
                    if (openAllButton != null) openAllButton.gameObject.SetActive(!allOpened && activeSlotCount == 10);
                    if (tapToOpenText != null)
                    {
                        bool showTapHint = !allOpened && activeSlotCount == 1 && !slotOpenStarted[0];
                        tapToOpenText.gameObject.SetActive(showTapHint);
                    }
                }
            }

            // 7. 룬 돌 및 카드
            RenderRuneStones(t, f, isIdle);

            // 8. 영웅·전설 공개 오버레이 (카드와 이름 모두 막 위)
            bool highActive = RenderHighRevealOverlay(t, f);

            // 9. 건너뛰기 안내 및 결과 화면 복귀 안내 / 클릭 캐처
            bool canSkip = (isDrawing && t < landed) || highActive;
            bool showReturnHint = state == ShopOrbState.AllOpened && !canSkip;
            if (skipHintText != null)
            {
                bool showHint = canSkip || showReturnHint;
                skipHintText.gameObject.SetActive(showHint);
                if (showHint)
                {
                    skipHintText.text = canSkip ? cachedSkipHintStr : cachedReturnHintStr;
                    skipHintText.color = TextSkipHintColor;
                }
            }
            if (skipCatcherButton != null) skipCatcherButton.gameObject.SetActive(canSkip);

            // 10. 유물 툴팁 (카드 공개 전 / 고등급 공개 중 표시 금지)
            UpdateHoverTooltip(highActive);
        }

        private void RenderSlabAndTokens(float t, int f, bool isIdle, bool isDrawing)
        {
            float la = CurrentLandTime;
            float f0 = CurrentFlowStartTime;
            float f1 = CurrentFlowEndTime;
            float g0 = CurrentGatherStartTime;
            float u0 = CurrentBurstTime;

            bool showSlab = isIdle || (isDrawing && t < u0 + 1.6f);
            if (slabRoot != null) slabRoot.gameObject.SetActive(showSlab);

            if (showSlab)
            {
                float dyDots = 0f;
                float dxDots = 0f;
                float byDots = 0f;
                float bobDots = 0f;
                float haloAlpha = 0.35f;
                int tierColor = 0; // 0=Blue, 1=Purple, 2=Gold, -1=Dim
                Sprite slabSprite = null;
                Sprite gemSprite = null;
                Sprite rawGemSprite = null;
                Vector2 rawGemPosDots = Vector2.zero;
                Sprite flowSprite = null;

                if (isIdle)
                {
                    bobDots = Mathf.Round(Mathf.Sin(t * 2.1f) * 1.3f);
                    slabSprite = GetLoopedFrame(slabSleepFrames, (f / 6) % 8);
                    haloAlpha = 0.35f;
                }
                else if (t < u0)
                {
                    byDots = (t >= la && t < la + SocketImpactDropDuration) ? 1f : 0f;

                    // 홈 보석: la 전 없음 -> la~la+0.1 원본 토큰/합쳐진 보석 -> la+0.1 이후 Slab_Gem_Blue
                    if (t >= la && t < la + SocketRawGemDuration)
                    {
                        if (activeSlotCount == 1)
                        {
                            rawGemSprite = tokenSprite;
                            rawGemPosDots = new Vector2(116f, 94f + byDots);
                        }
                        else
                        {
                            rawGemSprite = gemMergedSprite;
                            rawGemPosDots = new Vector2(115f, 93f + byDots);
                        }
                    }
                    else if (t >= la + SocketRawGemDuration)
                    {
                        gemSprite = slabGemBlueSprite;
                    }

                    // 빛길 (la+0.05 ~ la+0.30 -> 1..8단계, 이후 8단계 유지)
                    if (t >= f0 && slabFlowBlueFrames != null && slabFlowBlueFrames.Length > 0)
                    {
                        int flowIdx = t < f1
                            ? Mathf.Clamp(Mathf.CeilToInt(8f * (t - f0) / FlowDuration) - 1, 0, slabFlowBlueFrames.Length - 1)
                            : slabFlowBlueFrames.Length - 1;
                        flowSprite = slabFlowBlueFrames[flowIdx];
                    }

                    // 석판 상태
                    if (t < f1)
                    {
                        bobDots = Mathf.Round(Mathf.Sin(t * 2.1f) * 1.3f);
                        slabSprite = GetLoopedFrame(slabSleepFrames, (f / 6) % 8);
                        haloAlpha = 0.35f;
                    }
                    else
                    {
                        float tp = Mathf.Clamp01((t - g0) / Mathf.Max(0.0001f, u0 - g0));
                        dxDots = tp > 0.4f ? (((f / 2) % 2) * 2 - 1) : 0f;
                        haloAlpha = 0.6f + 0.4f * tp;

                        if (t < f1 + AwakeFlashDuration)
                        {
                            slabSprite = GetHotFrame(0, 0); // Hot_Blue 1단계 0.15초
                        }
                        else if (t < u0 - 0.75f)
                        {
                            bobDots = Mathf.Round(Mathf.Sin(t * 2.1f) * 1.3f);
                            slabSprite = GetLoopedFrame(slabIdleFrames, (f / 4) % 8);
                        }
                        else if (t < u0 - 0.30f)
                        {
                            slabSprite = GetHotFrame(0, 0); // Hot_Blue 1단계
                        }
                        else
                        {
                            slabSprite = GetHotFrame(0, 1); // Hot_Blue 2단계
                        }
                    }
                }
                else
                {
                    float e = t - u0;
                    float dropP = Mathf.Max(0f, (e - SlabDropStart) / SlabDropDuration);
                    dyDots = Mathf.Round(112f * dropP * dropP);
                    dxDots = e < 0.25f ? ((f % 2) * 2 - 1) : 0f;
                    haloAlpha = e < 0.95f ? 1f : e < 1.05f ? 0.5f : 0f;

                    if (e < 1.1f)
                    {
                        tierColor = highestTier;
                        int hotIdx = e < 0.9f ? 2 : e < 1.0f ? 1 : 0; // 3단계 -> 2단계 -> 1단계
                        slabSprite = GetHotFrame(tierColor, hotIdx);
                        gemSprite = tierColor == 2 ? slabGemGoldSprite : tierColor == 1 ? slabGemPurpleSprite : slabGemBlueSprite;
                        flowSprite = tierColor == 2 ? slabFlowGoldSprite
                            : tierColor == 1 ? slabFlowPurpleSprite
                            : (slabFlowBlueFrames != null && slabFlowBlueFrames.Length > 0 ? slabFlowBlueFrames[slabFlowBlueFrames.Length - 1] : null);
                    }
                    else
                    {
                        tierColor = -1;
                        slabSprite = slabDimSprite;
                        gemSprite = null;  // 홈이 빈다
                        flowSprite = null; // 빛길 꺼짐
                    }
                }

                Vector2 baseOrigin = new Vector2(70f * DotScale, -dyDots * DotScale);
                Vector2 socketOrigin = new Vector2(70f * DotScale, -(dyDots + byDots) * DotScale);

                if (slabGlowImage != null)
                {
                    bool showGlow = haloAlpha > 0f && tierColor >= 0;
                    slabGlowImage.enabled = showGlow;
                    if (showGlow)
                    {
                        slabGlowImage.sprite = tierColor == 2 ? slabGlowGoldSprite : tierColor == 1 ? slabGlowPurpleSprite : slabGlowBlueSprite;
                        slabGlowImage.rectTransform.anchoredPosition = baseOrigin;
                        // 폭발 구간(t>=u0)은 haloAlpha=1일 때도 PNG 내장 반투명 알파가 Linear에서 진해지므로 기존 보정 함수로 환산한다.
                        float adjustedAlpha = t >= u0
                            ? GachaPresentationCommon.ConvertGlowAlphaForColorSpace(haloAlpha * SlabGlowBurstBakedAlpha) / SlabGlowBurstBakedAlpha
                            : GachaPresentationCommon.ConvertGlowAlphaForColorSpace(haloAlpha);
                        slabGlowImage.color = new Color(1f, 1f, 1f, adjustedAlpha);
                    }
                }

                if (slabImage != null)
                {
                    slabImage.sprite = slabSprite ?? slabDimSprite;
                    slabImage.enabled = slabImage.sprite != null;
                    slabImage.rectTransform.anchoredPosition = new Vector2((70f + dxDots) * DotScale, -(dyDots + bobDots) * DotScale);
                }

                if (slabBaseImage != null)
                {
                    slabBaseImage.sprite = slabBaseSprite;
                    slabBaseImage.enabled = slabBaseSprite != null;
                    slabBaseImage.rectTransform.anchoredPosition = socketOrigin;
                }

                if (slabFlowImage != null)
                {
                    slabFlowImage.sprite = flowSprite;
                    slabFlowImage.enabled = flowSprite != null;
                    slabFlowImage.rectTransform.anchoredPosition = socketOrigin;
                }

                if (slabGemImage != null)
                {
                    slabGemImage.sprite = gemSprite;
                    slabGemImage.enabled = gemSprite != null;
                    slabGemImage.rectTransform.anchoredPosition = socketOrigin;
                }

                if (socketRawGemImage != null)
                {
                    if (rawGemSprite != null)
                    {
                        socketRawGemImage.sprite = rawGemSprite;
                        socketRawGemImage.rectTransform.anchoredPosition = new Vector2(rawGemPosDots.x * DotScale, -rawGemPosDots.y * DotScale);
                        socketRawGemImage.rectTransform.sizeDelta = rawGemSprite.rect.size * DotScale;
                        socketRawGemImage.enabled = true;
                    }
                    else
                    {
                        socketRawGemImage.enabled = false;
                    }
                }
            }

            // SlabBeam (u ~ u+1.15, 23장 @ 0.05s, 위치 (86,0))
            if (slabBeamImage != null)
            {
                if (isDrawing && t >= u0 && t < u0 + BeamDuration)
                {
                    Sprite[] frames = highestTier == 2 ? slabBeamGoldFrames : highestTier == 1 ? slabBeamPurpleFrames : slabBeamBlueFrames;
                    Sprite sp = GachaPresentationCommon.SampleFrameByTime(frames, t - u0, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                    slabBeamImage.sprite = sp;
                    slabBeamImage.enabled = sp != null;
                }
                else
                {
                    slabBeamImage.enabled = false;
                }
            }

            // 기둥 옆 상승 세로 입자 (preview.py: e < 1.15, 22개)
            RenderBeamStreaks(t, isDrawing, u0);

            // 날아가는 토큰 (1회: 포물선 / 10회: 고리 회전 -> 중심 합체)
            RenderFlyingTokens(t, isDrawing);

            // Gem_Merge (10회, 1.45 ~ 1.70, 5장 @ 0.05s, 위치 (96,24))
            if (gemMergeImage != null)
            {
                if (isDrawing && activeSlotCount == 10 && t >= TenMergeStartTime && t < TenMergeStartTime + 0.25f)
                {
                    Sprite sp = GachaPresentationCommon.SampleFrameByTime(gemMergeFrames, t - TenMergeStartTime, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                    gemMergeImage.sprite = sp;
                    gemMergeImage.enabled = sp != null;
                }
                else
                {
                    gemMergeImage.enabled = false;
                }
            }

            // Gem_Spark (la ~ la+0.30, 6장 @ 0.05s, 위치 (84,60))
            if (gemSparkImage != null)
            {
                if (isDrawing && t >= la && t < la + 0.30f)
                {
                    Sprite[] sparkFrames = activeSlotCount == 1 ? gemSpark1Frames : gemSpark10Frames;
                    Sprite sp = GachaPresentationCommon.SampleFrameByTime(sparkFrames, t - la, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                    gemSparkImage.sprite = sp;
                    gemSparkImage.enabled = sp != null;
                }
                else
                {
                    gemSparkImage.enabled = false;
                }
            }

            // Gather (g0 ~ u0, 31장 @ 0.05s)
            if (gatherImage != null)
            {
                if (isDrawing && t >= g0 && t < u0)
                {
                    Sprite sp = GachaPresentationCommon.SampleFrameByTime(gatherFrames, t - g0, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                    gatherImage.sprite = sp;
                    gatherImage.enabled = sp != null;
                }
                else
                {
                    gatherImage.enabled = false;
                }
            }

            // Shock (u0부터, 영웅 10장 / 전설 13장 @ 0.05s)
            if (shockImage != null)
            {
                if (isDrawing && highestTier > 0 && t >= u0)
                {
                    Sprite[] frames = highestTier == 2 ? shockLegendaryFrames : shockEpicFrames;
                    Sprite sp = GachaPresentationCommon.SampleFrameByTime(frames, t - u0, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                    shockImage.sprite = sp;
                    shockImage.enabled = sp != null;
                }
                else
                {
                    shockImage.enabled = false;
                }
            }

            // Flecks (u0부터, 38장 @ 0.05s)
            if (flecksImage != null)
            {
                if (isDrawing && highestTier > 0 && t >= u0 && t < u0 + 1.9f)
                {
                    Sprite[] frames = highestTier == 2 ? flecksLegendaryFrames : flecksEpicFrames;
                    Sprite sp = GachaPresentationCommon.SampleFrameByTime(frames, t - u0, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                    flecksImage.sprite = sp;
                    flecksImage.enabled = sp != null;
                }
                else
                {
                    flecksImage.enabled = false;
                }
            }
        }

        private void RenderBeamStreaks(float t, bool isDrawing, float u0)
        {
            if (!isDrawing || t < u0 || t >= u0 + BeamDuration)
            {
                if (beamStreaksRoot != null && beamStreaksRoot.gameObject.activeSelf)
                {
                    beamStreaksRoot.gameObject.SetActive(false);
                }
                return;
            }

            if (!EnsureBeamStreakImages())
            {
                return;
            }

            if (!beamStreaksRoot.gameObject.activeSelf)
            {
                beamStreaksRoot.gameObject.SetActive(true);
            }

            float e = t - u0;
            Color headColor = highestTier == 2 ? BeamStreakGoldHead : highestTier == 1 ? BeamStreakPurpleHead : BeamStreakBlueHead;
            Color tailColor = highestTier == 2 ? BeamStreakGoldTail : highestTier == 1 ? BeamStreakPurpleTail : BeamStreakBlueTail;

            // preview.py: CY=47, y = CY+20 - sp*(e - delay), visible when 0 < y < CY+18
            const float cy = 47f;
            for (int i = 0; i < BeamStreakSpecs.Length; i++)
            {
                BeamStreakSpec spec = BeamStreakSpecs[i];
                float y = (cy + 20f) - spec.Speed * (e - spec.Delay);
                bool visible = y > 0f && y < (cy + 18f);

                Image head = beamStreakHeadImages[i];
                Image tail = beamStreakTailImages[i];
                if (!visible)
                {
                    if (head != null) head.enabled = false;
                    if (tail != null) tail.enabled = false;
                    continue;
                }

                float rx = Mathf.Round(spec.X);
                float ry = Mathf.Round(y);
                int headDots = Mathf.Min(2, spec.Length);
                int tailDots = Mathf.Max(0, spec.Length - 2);

                if (head != null)
                {
                    head.enabled = headDots > 0;
                    head.color = headColor;
                    head.rectTransform.anchoredPosition = new Vector2(rx * DotScale, -ry * DotScale);
                    head.rectTransform.sizeDelta = new Vector2(DotScale, headDots * DotScale);
                }

                if (tail != null)
                {
                    tail.enabled = tailDots > 0;
                    if (tailDots > 0)
                    {
                        tail.color = tailColor;
                        tail.rectTransform.anchoredPosition = new Vector2(rx * DotScale, -(ry + headDots) * DotScale);
                        tail.rectTransform.sizeDelta = new Vector2(DotScale, tailDots * DotScale);
                    }
                }
            }
        }

        private bool EnsureBeamStreakImages()
        {
            if (beamStreaksRoot != null && beamStreakHeadImages != null && beamStreakTailImages != null)
            {
                return true;
            }

            Transform parent = slabRoot != null ? (Transform)slabRoot : (slabBeamImage != null ? slabBeamImage.transform.parent : null);
            if (parent == null)
            {
                return false;
            }

            var rootGo = new GameObject("BeamStreaks", typeof(RectTransform));
            rootGo.transform.SetParent(parent, false);
            beamStreaksRoot = rootGo.GetComponent<RectTransform>();
            beamStreaksRoot.anchorMin = Vector2.zero;
            beamStreaksRoot.anchorMax = Vector2.one;
            beamStreaksRoot.offsetMin = Vector2.zero;
            beamStreaksRoot.offsetMax = Vector2.zero;
            beamStreaksRoot.localScale = Vector3.one;

            // 석판 받침/보석 위, Gather/Flecks 아래에 위치시킨다.
            if (slabGemImage != null && slabGemImage.transform.parent == parent)
            {
                beamStreaksRoot.SetSiblingIndex(slabGemImage.transform.GetSiblingIndex() + 1);
            }
            else if (slabBeamImage != null && slabBeamImage.transform.parent == parent)
            {
                beamStreaksRoot.SetSiblingIndex(slabBeamImage.transform.GetSiblingIndex() + 1);
            }

            int count = BeamStreakSpecs.Length;
            beamStreakHeadImages = new Image[count];
            beamStreakTailImages = new Image[count];

            for (int i = 0; i < count; i++)
            {
                beamStreakHeadImages[i] = CreateBeamStreakSegment($"StreakHead_{i}", beamStreaksRoot);
                beamStreakTailImages[i] = CreateBeamStreakSegment($"StreakTail_{i}", beamStreaksRoot);
            }

            return true;
        }

        private static Image CreateBeamStreakSegment(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.localScale = Vector3.one;

            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        private void RenderFlyingTokens(float t, bool isDrawing)
        {
            if (flyingTokenImages == null) return;

            for (int k = 0; k < flyingTokenImages.Length; k++)
            {
                Image img = flyingTokenImages[k];
                if (img == null) continue;

                if (!isDrawing || tokenSprite == null)
                {
                    img.enabled = false;
                    continue;
                }

                if (activeSlotCount == 1)
                {
                    if (k == 0 && t > DrawPressTime && t < SingleLandTime)
                    {
                        float u = (t - DrawPressTime) / SingleTokenFlightDuration;
                        float x = 47.5f + 72.5f * u - 4f;
                        float y = Mathf.Round(97f + u - 52f * 4f * u * (1f - u) * 0.5f) - 4f;
                        img.sprite = tokenSprite;
                        img.rectTransform.anchoredPosition = new Vector2(x * DotScale, -y * DotScale);
                        img.enabled = true;
                    }
                    else
                    {
                        img.enabled = false;
                    }
                }
                else
                {
                    if (k < 10 && t < TenMergeStartTime)
                    {
                        float z = t - DrawPressTime - TokenLaunchGap * k;
                        if (z > 0f)
                        {
                            float vRaw = Mathf.Clamp01((t - 1.2f) / (TenMergeStartTime - 1.2f));
                            float v = vRaw * vRaw;
                            float an = k * 0.6283f + (t - DrawPressTime) * 3.2f + v * 1.6f;
                            float radius = 35f * (1f - v);
                            float targetX = 120f + Mathf.Cos(an) * radius;
                            float targetY = 48f + Mathf.Sin(an) * radius;
                            float u = GachaPresentationCommon.EaseOutCubic(z / 0.3f);
                            float px = 220f + (targetX - 220f) * u - 4f;
                            float py = 97f + (targetY - 97f) * u - 4f;
                            img.sprite = tokenSprite;
                            img.rectTransform.anchoredPosition = new Vector2(px * DotScale, -py * DotScale);
                            img.enabled = true;
                        }
                        else
                        {
                            img.enabled = false;
                        }
                    }
                    else
                    {
                        img.enabled = false;
                    }
                }
            }
        }

        private void RenderRuneStones(float t, int f, bool isIdle)
        {
            if (slots == null) return;

            float d0 = CurrentFallBaseTime;

            for (int i = 0; i < MaxSlotCount && i < slots.Length; i++)
            {
                StoneSlotRefs slot = slots[i];
                if (slot == null || slot.root == null) continue;

                if (isIdle || i >= activeSlotCount || drawnEntries[i].Relic == null)
                {
                    slot.root.gameObject.SetActive(false);
                    continue;
                }

                float fallDelay = activeSlotCount == 1 ? 0f : TenFallOrder[i] * TenFallOrderStep;
                float fallStart = d0 + 0.1f + fallDelay;
                float landTime = fallStart + FallLandOffset;
                float e = t - landTime;

                if (t < fallStart)
                {
                    slot.root.gameObject.SetActive(false);
                    continue;
                }

                slot.root.gameObject.SetActive(true);
                RelicDrawEntry entry = drawnEntries[i];
                RelicData relic = entry.Relic;
                int rarityIdx = Mathf.Clamp((int)relic.rarity, 0, 4);
                bool isHigh = relic.rarity >= Rarity.Epic;
                Vector2Int pos = GetSlotCenterDot(i);
                int shapeIdx = GetStoneShapeIndex(i);

                // Fall 시트 (15장 @ 0.05s)
                if (slot.fallImage != null)
                {
                    Sprite[] fallFrames = GetFallFrames(i);
                    Sprite sp = GachaPresentationCommon.SampleFrameByTime(fallFrames, t - fallStart, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                    slot.fallImage.sprite = sp;
                    slot.fallImage.enabled = sp != null;
                }

                if (e < 0f)
                {
                    SetSlotHidden(slot);
                    continue;
                }

                float openElapsed = slotOpenStarted[i] ? (t - slotOpenStartTimes[i]) : -1f;
                bool openActive = slotOpenStarted[i] && openElapsed >= 0f;
                HighRevealTimings highTimings = isHigh ? GachaPresentationCommon.GetHighRevealTimings(relic.rarity) : default;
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

                // RuneStone & Glow
                bool hideStone = cardVisible || (openActive && isHigh);
                if (hideStone)
                {
                    if (slot.stoneImage != null) slot.stoneImage.enabled = false;
                    if (slot.stoneGlowImage != null) slot.stoneGlowImage.enabled = false;
                }
                else
                {
                    float bobDots = (e > 0.6f && !openActive) ? Mathf.Round(Mathf.Sin(t * 2.4f + i * 1.3f) * 1.2f) : 0f;
                    float sxDots = (openActive && !isHigh) ? ((f % 2) * 2 - 1) : 0f;

                    if (slot.stoneGlowImage != null)
                    {
                        slot.stoneGlowImage.enabled = hovered && ballGlowRaritySprites != null && rarityIdx < ballGlowRaritySprites.Length;
                        if (slot.stoneGlowImage.enabled)
                        {
                            slot.stoneGlowImage.sprite = ballGlowRaritySprites[rarityIdx];
                            slot.stoneGlowImage.rectTransform.anchoredPosition =
                                new Vector2((pos.x - 24) * DotScale, -(pos.y - 24 + bobDots) * DotScale);
                        }
                    }

                    if (slot.stoneImage != null)
                    {
                        slot.stoneImage.enabled = true;
                        slot.stoneImage.rectTransform.anchoredPosition =
                            new Vector2((pos.x - 12 + sxDots) * DotScale, -(pos.y - 12 + bobDots) * DotScale);

                        Sprite whiteStone = GetRuneStoneSprite(shapeIdx, 0, 5);
                        int idleCol = ((f / 4 + i * 3) % 8 < 2) ? 1 : 0;
                        Sprite normalStone = hovered
                            ? GetRuneStoneSprite(shapeIdx, rarityIdx + 1, 2)
                            : GetRuneStoneSprite(shapeIdx, 0, idleCol);

                        if (openActive && !isHigh)
                        {
                            slot.stoneImage.sprite = openElapsed <= LowShakeEnd
                                ? GetRuneStoneSprite(shapeIdx, rarityIdx + 1, 3)
                                : whiteStone;
                            ClearStoneFlash(slot.stoneImage);
                        }
                        else if (e < 0.1f)
                        {
                            slot.stoneImage.sprite = whiteStone;
                            ClearStoneFlash(slot.stoneImage);
                        }
                        else if (e < 0.2f)
                        {
                            slot.stoneImage.sprite = normalStone;
                            ApplyStoneFlash(i, slot.stoneImage, Color.white, 0.55f);
                        }
                        else
                        {
                            slot.stoneImage.sprite = normalStone;
                            ClearStoneFlash(slot.stoneImage);
                        }
                    }
                }

                // StonePop (희귀 이하: 0.30 ~ 0.65, 7장 @ 0.05s)
                if (slot.popImage != null)
                {
                    if (openActive && !isHigh && openElapsed >= LowCardShow && openElapsed < LowCardShow + LowPopDuration)
                    {
                        Sprite[] popFrames = rarityIdx == 2 ? stonePopRareFrames : rarityIdx == 1 ? stonePopUncommonFrames : stonePopCommonFrames;
                        Sprite sp = GachaPresentationCommon.SampleFrameByTime(popFrames, openElapsed - LowCardShow, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                        slot.popImage.sprite = sp;
                        slot.popImage.enabled = sp != null;
                    }
                    else
                    {
                        slot.popImage.enabled = false;
                    }
                }

                // Card
                if (slot.cardRoot != null)
                {
                    if (!cardVisible)
                    {
                        if (slot.cardRoot.gameObject.activeSelf) slot.cardRoot.gameObject.SetActive(false);
                        slotCardIconApplied[i] = false;
                        slotAppliedCardSprites[i] = null;
                    }
                    else
                    {
                        if (!slot.cardRoot.gameObject.activeSelf) slot.cardRoot.gameObject.SetActive(true);
                        if (slot.cardBgImage != null && relicCardRaritySprites != null && rarityIdx < relicCardRaritySprites.Length)
                        {
                            slot.cardBgImage.sprite = relicCardRaritySprites[rarityIdx];
                        }
                        if (slot.cardIconImage != null && (!slotCardIconApplied[i] || slotAppliedCardSprites[i] != relic.Image))
                        {
                            ApplyRelicCardIcon(slot.cardIconImage, slot.cardBgImage != null ? slot.cardBgImage.rectTransform : slot.cardRoot, relic.Image);
                            slotCardIconApplied[i] = true;
                            slotAppliedCardSprites[i] = relic.Image;
                        }
                    }
                }

                // Name & Duplicate Refund
                if (slot.nameText != null)
                {
                    slot.nameText.gameObject.SetActive(nameVisible);
                    if (nameVisible)
                    {
                        slot.nameText.text = relic.DisplayName;
                        slot.nameText.color = RarityTextColors[rarityIdx];
                        GachaPresentationCommon.FitTextToWidth(slot.nameText, 250f, 22f, 13f);
                    }
                }

                UpdateDuplicateRow(slot.duplicateRoot, slot.duplicateIconImage, slot.duplicateText, nameVisible, entry);
            }
        }

        private bool RenderHighRevealOverlay(float t, int f)
        {
            if (highRevealRoot == null) return false;

            float earliestStart = float.MaxValue;
            float latestEnd = float.MinValue;
            bool anyHighActive = false;

            for (int i = 0; i < activeSlotCount; i++)
            {
                if (!IsHighRarity(i) || !slotOpenStarted[i] || slotOpenFinished[i]) continue;
                float start = slotOpenStartTimes[i];
                float e = t - start;
                float completeTime = GachaPresentationCommon.GetHighRevealTimings(drawnEntries[i].Relic.rarity).CompleteTime;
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

            for (int i = 0; i < activeSlotCount; i++)
            {
                if (!IsHighRarity(i) || !slotOpenStarted[i] || !slotOpenFinished[i]) continue;
                float start = slotOpenStartTimes[i];
                float end = start + GachaPresentationCommon.GetHighRevealTimings(drawnEntries[i].Relic.rarity).CompleteTime;
                if (end > earliestStart && start < earliestStart)
                {
                    earliestStart = start;
                }
            }

            highRevealRoot.SetActive(true);

            if (highRevealDimmer != null)
            {
                highRevealDimmer.color = new Color(0f, 0f, 0f,
                    GachaPresentationCommon.ComputeHighRevealDimmerAlpha(t, earliestStart, latestEnd));
            }

            for (int i = 0; i < MaxSlotCount; i++)
            {
                if (i >= activeSlotCount || !IsHighRarity(i) || !slotOpenStarted[i])
                {
                    HideHighRevealSlot(i);
                    continue;
                }

                RelicDrawEntry entry = drawnEntries[i];
                RelicData relic = entry.Relic;
                Rarity rarity = relic.rarity;
                bool isLeg = rarity >= Rarity.Legendary;
                int rarityIdx = isLeg ? 4 : 3;
                HighRevealTimings timings = GachaPresentationCommon.GetHighRevealTimings(rarity);
                float start = slotOpenStartTimes[i];
                float e = t - start;

                bool activeNow = !slotOpenFinished[i] && e >= 0f && e < timings.CompleteTime;
                bool finishedDuringBatch = slotOpenFinished[i] && (start + timings.CompleteTime) > earliestStart && e >= timings.CardShow;
                if (!activeNow && !finishedDuringBatch)
                {
                    HideHighRevealSlot(i);
                    continue;
                }

                Vector2Int pos = GetSlotCenterDot(i);
                Vector2 center = new Vector2(pos.x * DotScale + 4f, -(pos.y * DotScale + 4f));
                int shapeIdx = GetStoneShapeIndex(i);

                // 1) StoneCharge (배율 8, 0 ~ BurstStart)
                Image chargeImg = GetArr(highRevealChargeImages, i);
                if (chargeImg != null)
                {
                    Sprite[] chargeFrames = isLeg ? stoneChargeLegendaryFrames : stoneChargeEpicFrames;
                    if (activeNow && e < timings.BurstStart)
                    {
                        Sprite sp = GachaPresentationCommon.SampleFrameByTime(
                            chargeFrames, e, GachaPresentationCommon.HighFrameDuration, GachaPresentationCommon.HighFrameEpsilon);
                        if (sp != null)
                        {
                            chargeImg.sprite = sp;
                            chargeImg.rectTransform.anchoredPosition = center;
                            chargeImg.rectTransform.sizeDelta = sp.rect.size * DotScale;
                            chargeImg.enabled = true;
                        }
                        else chargeImg.enabled = false;
                    }
                    else chargeImg.enabled = false;
                }

                // 2) RuneStone ON TOP of StoneCharge (0 ~ BurstStart)
                Image stoneImg = GetArr(highRevealStoneImages, i);
                if (stoneImg != null)
                {
                    if (activeNow && e < timings.BurstStart)
                    {
                        int n = Mathf.FloorToInt(e * 20f + 0.01f);
                        float p = Mathf.Clamp01(e / timings.BurstStart);
                        int lv = p < 0.3f ? ((n / 3) % 2)
                            : p < 0.48f ? 1
                            : p < 0.7f ? 2
                            : p < 0.9f ? 3
                            : 4;
                        int shX = p < 0.35f ? 0 : ((n % 2) * 2 - 1);
                        int shY = p < 0.75f ? 0 : ((n / 2) % 2);
                        Sprite stSprite = GetRuneStoneSprite(shapeIdx, rarityIdx + 1, lv);
                        if (stSprite != null)
                        {
                            stoneImg.sprite = stSprite;
                            stoneImg.rectTransform.anchoredPosition = center + new Vector2(shX * DotScale, -shY * DotScale);
                            stoneImg.rectTransform.sizeDelta = stSprite.rect.size * DotScale;
                            stoneImg.enabled = true;
                        }
                        else stoneImg.enabled = false;
                    }
                    else stoneImg.enabled = false;
                }

                // 3) 덮개 카드 (막 위, CardShow 이후 + 0.25s 드러남 물들임)
                RectTransform cardRoot = GetArr(highRevealCardRoots, i);
                Image cardBg = GetArr(highRevealCardBgImages, i);
                Image cardIcon = GetArr(highRevealCardIconImages, i);
                bool showOverlayCard = e >= timings.CardShow;
                if (cardRoot != null)
                {
                    if (!showOverlayCard)
                    {
                        if (cardRoot.gameObject.activeSelf) cardRoot.gameObject.SetActive(false);
                        GachaPresentationCommon.ClearOverlayCardFlash(cardBg, cardIcon);
                        slotOverlayCardIconApplied[i] = false;
                        slotOverlayAppliedCardSprites[i] = null;
                    }
                    else
                    {
                        cardRoot.anchoredPosition = center;
                        if (!cardRoot.gameObject.activeSelf) cardRoot.gameObject.SetActive(true);
                        if (cardBg != null && relicCardRaritySprites != null && rarityIdx < relicCardRaritySprites.Length)
                        {
                            cardBg.sprite = relicCardRaritySprites[rarityIdx];
                            cardBg.color = Color.white;
                        }
                        if (cardIcon != null && (!slotOverlayCardIconApplied[i] || slotOverlayAppliedCardSprites[i] != relic.Image))
                        {
                            ApplyRelicCardIcon(cardIcon, cardBg != null ? cardBg.rectTransform : cardRoot, relic.Image);
                            slotOverlayCardIconApplied[i] = true;
                            slotOverlayAppliedCardSprites[i] = relic.Image;
                        }
                        GachaPresentationCommon.ApplyOverlayCardFlash(
                            e, timings.CardShow, isLeg, cardBg, cardIcon,
                            ref highRevealFlashMaterials[i], ref cachedFlashShader);
                    }
                }

                // 4) 폭발 시트 & OpenCore_Legendary (공용)
                GachaPresentationCommon.RenderHighRevealBurstAndCore(
                    activeNow, e, timings.BurstStart, isLeg, center,
                    GetArr(highRevealBurstImages, i),
                    GetArr(highRevealCoreImages, i),
                    revealEpicFrames, revealLegendaryFrames, openCoreLegendaryFrames);

                // 5) 이름 및 중복 표시는 어두운 막 위에 표시 (SPEC.md)
                bool showOverlayName = e >= timings.NameShow;
                TextMeshProUGUI ovName = GetArr(highRevealNameTexts, i);
                if (ovName != null)
                {
                    ovName.gameObject.SetActive(showOverlayName);
                    if (showOverlayName)
                    {
                        ovName.text = relic.DisplayName;
                        ovName.color = RarityTextColors[rarityIdx];
                        GachaPresentationCommon.FitTextToWidth(ovName, 250f, 22f, 13f);
                    }
                }
                UpdateDuplicateRow(
                    GetArr(highRevealDupRoots, i),
                    GetArr(highRevealDupIcons, i),
                    GetArr(highRevealDupTexts, i),
                    showOverlayName,
                    entry);
            }

            return true;
        }

        private void UpdateDuplicateRow(RectTransform dupRoot, Image dupIcon, TextMeshProUGUI dupText, bool visible, RelicDrawEntry entry)
        {
            if (dupRoot == null) return;
            bool showDup = visible && !entry.IsNew && entry.RefundGold > 0;
            dupRoot.gameObject.SetActive(showDup);
            if (!showDup) return;

            if (dupIcon != null)
            {
                dupIcon.sprite = crystalSprite;
                dupIcon.enabled = crystalSprite != null;
            }
            if (dupText != null)
            {
                string fmt = LocalizationText.Get(LocalizationTables.UI, "ui.relic_gacha.duplicate_refund", "중복 +{0}", "Dup +{0}");
                dupText.text = string.Format(fmt, entry.RefundGold);
                dupText.color = TextDuplicateColor;
                GachaPresentationCommon.FitTextToWidth(dupText, 210f, 20f, 13f);
            }
        }

        private void UpdateHoverTooltip(bool highRevealBlocking)
        {
            if (highRevealBlocking || state == ShopOrbState.Idle || state == ShopOrbState.Drawing)
            {
                if (tooltipShownSlotIndex != -1) HideHoverTooltip();
                return;
            }

            int targetSlot = -1;
            for (int i = 0; i < activeSlotCount; i++)
            {
                if (slotPointerInside[i] && slotCardRevealed[i] && drawnEntries[i].Relic != null)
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
                    RelicTooltip tip = boundTooltip != null ? boundTooltip : RelicTooltip.Instance;
                    if (tip != null)
                    {
                        Component owner = slots != null && targetSlot < slots.Length && slots[targetSlot]?.cardRoot != null
                            ? (Component)slots[targetSlot].cardRoot
                            : this;
                        tip.Show(new RelicBlock(drawnEntries[targetSlot].Relic), owner);
                    }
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
            RelicTooltip tip = boundTooltip != null ? boundTooltip : RelicTooltip.Instance;
            tip?.Hide();
        }

        private void HideHighRevealSlot(int i)
        {
            Image ch = GetArr(highRevealChargeImages, i);
            if (ch != null) ch.enabled = false;
            Image st = GetArr(highRevealStoneImages, i);
            if (st != null) st.enabled = false;
            Image bg = GetArr(highRevealCardBgImages, i);
            Image ic = GetArr(highRevealCardIconImages, i);
            GachaPresentationCommon.ClearOverlayCardFlash(bg, ic);
            RectTransform cr = GetArr(highRevealCardRoots, i);
            if (cr != null && cr.gameObject.activeSelf) cr.gameObject.SetActive(false);
            Image fg = GetArr(highRevealBurstImages, i);
            if (fg != null) fg.enabled = false;
            Image co = GetArr(highRevealCoreImages, i);
            if (co != null) co.enabled = false;
            TextMeshProUGUI nm = GetArr(highRevealNameTexts, i);
            if (nm != null && nm.gameObject.activeSelf) nm.gameObject.SetActive(false);
            RectTransform dr = GetArr(highRevealDupRoots, i);
            if (dr != null && dr.gameObject.activeSelf) dr.gameObject.SetActive(false);
            slotOverlayCardIconApplied[i] = false;
            slotOverlayAppliedCardSprites[i] = null;
        }

        private void HideAllHighRevealElements()
        {
            if (highRevealDimmer != null) highRevealDimmer.color = Color.clear;
            for (int i = 0; i < MaxSlotCount; i++) HideHighRevealSlot(i);
        }

        private static void SetSlotHidden(StoneSlotRefs slot)
        {
            if (slot.floorImage != null) slot.floorImage.enabled = false;
            if (slot.stoneGlowImage != null) slot.stoneGlowImage.enabled = false;
            if (slot.stoneImage != null) slot.stoneImage.enabled = false;
            if (slot.cardRoot != null) slot.cardRoot.gameObject.SetActive(false);
            if (slot.nameText != null) slot.nameText.gameObject.SetActive(false);
            if (slot.duplicateRoot != null) slot.duplicateRoot.gameObject.SetActive(false);
            if (slot.popImage != null) slot.popImage.enabled = false;
        }

        private static void ApplyRelicCardIcon(Image iconImage, RectTransform container, Sprite icon)
        {
            if (iconImage == null) return;
            iconImage.sprite = icon;
            iconImage.color = Color.white;
            iconImage.enabled = icon != null;
            if (icon != null && container != null)
            {
                int w = Mathf.Max(1, Mathf.RoundToInt(icon.rect.width));
                float scale = Mathf.Max(1, 128 / w); // 32px -> 4배, 24px -> 5배
                FixedScaleItemIcon.Apply(iconImage, container, scale, 0f);
            }
        }

        private Sprite GetRuneStoneSprite(int shapeIdx, int row, int col)
        {
            Sprite[] sheet = shapeIdx switch
            {
                0 => runeStone1Frames,
                1 => runeStone2Frames,
                2 => runeStone3Frames,
                3 => runeStone4Frames,
                _ => runeStone5Frames
            };
            if (sheet == null || sheet.Length == 0) return null;
            int idx = Mathf.Clamp(row, 0, 5) * 6 + Mathf.Clamp(col, 0, 5);
            return idx < sheet.Length ? sheet[idx] : sheet[0];
        }

        private Sprite[] GetFallFrames(int slotIndex)
        {
            if (activeSlotCount == 1)
            {
                return highestTier == 2 ? fallSingleGoldFrames : highestTier == 1 ? fallSinglePurpleFrames : fallSingleBlueFrames;
            }
            bool isTop = slotIndex < 5;
            if (isTop)
            {
                return highestTier == 2 ? fallTopGoldFrames : highestTier == 1 ? fallTopPurpleFrames : fallTopBlueFrames;
            }
            return highestTier == 2 ? fallBottomGoldFrames : highestTier == 1 ? fallBottomPurpleFrames : fallBottomBlueFrames;
        }

        private Sprite GetHotFrame(int tierColor, int hotIdx)
        {
            Sprite[] arr = tierColor == 2 ? slabHotGoldFrames : tierColor == 1 ? slabHotPurpleFrames : slabHotBlueFrames;
            if (arr == null || arr.Length == 0) return slabDimSprite;
            return arr[Mathf.Clamp(hotIdx, 0, arr.Length - 1)];
        }

        private static Sprite GetLoopedFrame(Sprite[] frames, int index)
        {
            if (frames == null || frames.Length == 0) return null;
            return frames[Mathf.Abs(index) % frames.Length];
        }

        private static T GetArr<T>(T[] arr, int index) where T : class
        {
            return arr != null && index >= 0 && index < arr.Length ? arr[index] : null;
        }

        private void ApplyStoneFlash(int index, Image target, Color color, float amount)
        {
            Material mat = GachaPresentationCommon.EnsureFlashMaterial(ref stoneFlashMaterials[index], ref cachedFlashShader);
            if (mat == null) return;
            mat.SetColor(GachaPresentationCommon.FlashColorId, color);
            mat.SetFloat(GachaPresentationCommon.FlashAmountId, amount);
            target.material = mat;
        }

        private static void ClearStoneFlash(Image target)
        {
            if (target != null && target.material != null) target.material = null;
        }

        public void RefreshCurrencyAndButtons()
        {
            if (ownedTokenText != null && state != ShopOrbState.Drawing)
            {
                ownedTokenText.text = currentTokens.ToString("N0");
            }

            bool canInteract = state == ShopOrbState.Idle || state == ShopOrbState.AllOpened;
            bool enough1 = currentTokens >= 1;
            bool enough10 = currentTokens >= 10;

            ApplyDrawButtonState(draw1Button, draw1ButtonImage, draw1Label, draw1CostText, canInteract, enough1, "1");
            ApplyDrawButtonState(draw10Button, draw10ButtonImage, draw10Label, draw10CostText, canInteract, enough10, "10");
            ApplyDrawButtonState(drawAgain1Button, drawAgain1ButtonImage, drawAgain1Label, drawAgain1CostText, canInteract, enough1, "1");
            ApplyDrawButtonState(drawAgain10Button, drawAgain10ButtonImage, drawAgain10Label, drawAgain10CostText, canInteract, enough10, "10");

            bool canOpenAll = (state == ShopOrbState.OrbsReady || state == ShopOrbState.Opening) && !openAllActive && activeSlotCount == 10;
            if (openAllButton != null) openAllButton.interactable = canOpenAll;
            if (openAllButtonImage != null) openAllButtonImage.sprite = canOpenAll ? btnOpenAllNormal : btnOpenAllOff;
            if (openAllLabel != null) openAllLabel.color = canOpenAll ? TextPrimaryColor : TextDisabledColor;

            // 첫 화면에서 토큰이 부족할 때 안내 문구 표시 (1회 또는 10회 부족 시: SPEC state_no_token.png 기준 토큰 < 10이면 표시)
            if (state == ShopOrbState.Idle && string.IsNullOrEmpty(activeFeedbackMessage))
            {
                if (feedbackMessageText != null)
                {
                    bool showLackMsg = !enough1 || !enough10;
                    feedbackMessageText.text = GetInsufficientTokenMessage();
                    feedbackMessageText.color = TextFeedbackColor;
                    feedbackMessageText.gameObject.SetActive(showLackMsg);
                }
            }
        }

        private void ApplyDrawButtonState(
            Button button,
            Image buttonImage,
            TextMeshProUGUI label,
            TextMeshProUGUI costText,
            bool canInteract,
            bool enoughTokens,
            string costDisplay)
        {
            bool active = canInteract && enoughTokens;
            if (button != null) button.interactable = active;
            if (buttonImage != null) buttonImage.sprite = active ? btnDrawNormal : btnDrawOff;
            if (label != null) label.color = active ? TextPrimaryColor : TextDisabledColor;
            if (costText != null)
            {
                costText.text = costDisplay;
                costText.color = !canInteract ? TextDisabledColor : (enoughTokens ? TextPrimaryColor : TextInsufficientColor);
            }
        }

        public void RefreshLocalizedTexts()
        {
            string draw1Str = LocalizationText.Get(LocalizationTables.UI, "ui.relic_gacha.draw_1", "1회 뽑기", "Draw x1");
            string draw10Str = LocalizationText.Get(LocalizationTables.UI, "ui.relic_gacha.draw_10", "10회 뽑기", "Draw x10");
            string openAllStr = LocalizationText.Get(LocalizationTables.UI, "ui.relic_gacha.open_all", "전체 열기", "Open All");
            string tapOpenStr = LocalizationText.Get(LocalizationTables.UI, "ui.relic_gacha.tap_to_open", "눌러서 열기", "Click to open");
            cachedSkipHintStr = LocalizationText.Get(LocalizationTables.UI, "ui.shop.skip_hint", "클릭하면 건너뛰기", "Click to skip");
            cachedReturnHintStr = LocalizationText.Get(LocalizationTables.UI, "ui.relic_gacha.return_hint", "빈 곳을 클릭하면 처음으로", "Click empty space to go back");

            SetFittedLabel(draw1Label, draw1Str, 195f, 22f, 13f);
            SetFittedLabel(draw10Label, draw10Str, 195f, 22f, 13f);
            SetFittedLabel(drawAgain1Label, draw1Str, 195f, 22f, 13f);
            SetFittedLabel(drawAgain10Label, draw10Str, 195f, 22f, 13f);
            SetFittedLabel(openAllLabel, openAllStr, 440f, 22f, 14f);

            if (tapToOpenText != null)
            {
                tapToOpenText.text = tapOpenStr;
                tapToOpenText.color = TextTapHintColor;
                GachaPresentationCommon.FitTextToWidth(tapToOpenText, 440f, 22f, 14f);
            }
            if (skipHintText != null)
            {
                skipHintText.text = state == ShopOrbState.AllOpened ? cachedReturnHintStr : cachedSkipHintStr;
                skipHintText.color = TextSkipHintColor;
            }
        }

        private static void SetFittedLabel(TextMeshProUGUI label, string text, float maxWidth, float defaultSize, float minSize)
        {
            if (label == null) return;
            label.text = text;
            GachaPresentationCommon.FitTextToWidth(label, maxWidth, defaultSize, minSize);
        }

        public static string GetInsufficientTokenMessage() =>
            LocalizationText.Get(LocalizationTables.UI, "ui.relic_gacha.not_enough_token", "토큰이 부족합니다.", "Not enough tokens.");

        private void HandleLanguageChanged()
        {
            RefreshLocalizedTexts();
            RefreshCurrencyAndButtons();
            RenderFrame(simTime);
        }

        private void HandleLocaleChanged(Locale _) => HandleLanguageChanged();
    }
}
