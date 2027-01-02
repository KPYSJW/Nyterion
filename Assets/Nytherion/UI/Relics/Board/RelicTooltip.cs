using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using TMPro;
using Nytherion.GamePlay.Relics;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Nytherion.UI.RelicBoard
{
    public class RelicTooltip : MonoBehaviour
{
    private const int EffectBadgesPerRow = 2;
    private const float EffectBadgeHeight = 48f;
    private const float EffectBadgeMinimumWidth = 64f;
    private const float EffectBadgeMaximumWidth = 176f;
    private const float EffectBadgeHorizontalBuffer = 8f;
    private const float EffectBadgePixelSnap = 4f;
    private const int EffectBadgeMinimumHorizontalPadding = 16;
    private const int EffectBadgeMinimumVerticalPadding = 8;
    private const float EffectBadgeMinFontSize = 11f;
    private const float EffectBadgeHorizontalSpacing = 8f;
    private const float EffectBadgeVerticalSpacing = 8f;
    private const int LevelIconCount = RelicBlock.MaxLevel;
    private const float LevelIconSpacing = 4f;

    public static RelicTooltip Instance { get; private set; }
    public event System.Action EffectPreviewChanged;
    public RelicSetBonusData PreviewSet { get; private set; }
    public bool IsDecreasePreview { get; private set; }
    public bool IsDraggingEffectPreview { get; private set; }
    private Component effectPreviewOwner;
    private Component currentHoverOwner;
    private bool isStandaloneClone;

    /// <summary>
    /// 유물 뽑기 등 별도 화면 전용 복제 툴팁으로 설정한다.
    /// 전역 싱글턴(Instance)을 덮어쓰거나 파괴되지 않도록 표시하고,
    /// 유물창 전용 세트/초월 툴팁 참조와 마우스 레이캐스트 차단을 비운다.
    /// </summary>
    public void ConfigureAsStandaloneClone()
    {
        isStandaloneClone = true;
        setEffectTooltip = null;
        transcendenceEffectTooltip = null;

        foreach (CanvasGroup cg in GetComponentsInChildren<CanvasGroup>(true))
        {
            cg.blocksRaycasts = false;
            cg.interactable = false;
        }

        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true))
        {
            graphic.raycastTarget = false;
        }
    }

    public bool IsFixedWindowPanel => useFixedWindowPanel;
    public RelicBlock CurrentBlock => currentBlock;
    public float CurrentDescriptionScrollOffset => windowDescScrollOffset;
    public float MaxDescriptionScrollOffset => windowDescMaxScroll;

    public void HideForOwner(Component owner)
    {
        if (owner != null && currentHoverOwner != null && currentHoverOwner != owner) return;
        Hide();
    }

    public void SetEffectPreview(RelicBlock block, Component owner, bool dragging, bool decrease = false)
    {
        if (IsDraggingEffectPreview && effectPreviewOwner != owner) return;
        effectPreviewOwner = owner;
        PreviewSet = block?.SourceData.synergySetBonusData;
        IsDecreasePreview = decrease;
        IsDraggingEffectPreview = dragging;
        EffectPreviewChanged?.Invoke();
    }

    public void ClearEffectPreview(Component owner)
    {
        if (effectPreviewOwner != owner) return;
        effectPreviewOwner = null;
        PreviewSet = null;
        IsDecreasePreview = false;
        IsDraggingEffectPreview = false;
        EffectPreviewChanged?.Invoke();
    }

    [SerializeField] private GameObject tooltipPanel;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private Sprite levelIcon;
    [SerializeField] private Sprite levelEmptyIcon;
    [FormerlySerializedAs("effectTypeText")]
    [SerializeField] private TextMeshProUGUI setText;
    [SerializeField] private Image setBadgeBackground;
    [SerializeField] private RectTransform setBadgeContainer;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private Image itemImage;

    [Header("하이라키 효과 현황 툴팁")]
    [SerializeField] private RelicEffectTooltip setEffectTooltip;
    [SerializeField] private RelicEffectTooltip transcendenceEffectTooltip;

    [Header("유물창 확정 디자인 설명창(떠 있는 툴팁)")]
    [SerializeField] private bool useFixedWindowPanel;
    [SerializeField] private GameObject windowContentRoot;
    [SerializeField] private Image windowBackground;
    [SerializeField] private Image windowIconFrame;
    [SerializeField] private Sprite[] windowIconFrames;
    [SerializeField] private Image windowItemImage;
    [SerializeField] private TextMeshProUGUI windowNameText;
    [SerializeField] private TextMeshProUGUI windowSubtitleText;
    [SerializeField] private Image[] windowLevelPips;
    [SerializeField] private Sprite windowPipOnSprite;
    [SerializeField] private Sprite windowPipOffSprite;
    [SerializeField] private RectTransform windowDescriptionViewport;
    [SerializeField] private TextMeshProUGUI windowDescriptionText;
    [SerializeField] private GameObject windowInfluenceSectionRoot;
    [SerializeField] private RectTransform windowInfluenceGrid3Root;
    [SerializeField] private RectTransform windowInfluenceGrid5Root;
    [SerializeField] private Sprite windowInfluenceCenter3Sprite;
    [SerializeField] private Sprite windowInfluenceCenter5Sprite;
    [SerializeField] private Sprite windowInfluenceEmpty3Sprite;
    [SerializeField] private Sprite windowInfluenceEmpty5Sprite;
    [SerializeField] private RectTransform windowLegendRoot;
    [SerializeField] private TextMeshProUGUI windowLegendUpText;
    [SerializeField] private TextMeshProUGUI windowLegendDownText;
    [SerializeField] private TMP_FontAsset windowBoldFont;

    private static readonly Color32 WindowCellUpColor = new Color32(0x1F, 0x5A, 0x38, 0xFF);      // #1F5A38
    private static readonly Color32 WindowCellUpTextColor = new Color32(0x9F, 0xF0, 0xB8, 0xFF);  // #9FF0B8
    private static readonly Color32 WindowCellDownColor = new Color32(0x6A, 0x24, 0x28, 0xFF);    // #6A2428
    private static readonly Color32 WindowCellDownTextColor = new Color32(0xFF, 0xA8, 0xA0, 0xFF);// #FFA8A0
    private static readonly Color32 WindowCellSilenceColor = new Color32(0x4A, 0x2F, 0x6A, 0xFF); // #4A2F6A
    private static readonly Color32 WindowNameColor = new Color32(0xE6, 0xF4, 0xF8, 0xFF);        // #E6F4F8
    private static readonly Color32 WindowDescColor = new Color32(0xE6, 0xDC, 0xCB, 0xFF);        // #E6DCCB
    private const float WindowNameMaxWidth = RelicWindowLayout.DescNameMaxWidthPx;
    private const float WindowDescWidth = RelicWindowLayout.DescWidthPx;
    private const float WindowDescScrollStep = RelicWindowLayout.DescLineStepPx;
    private const float AutoScrollStartDelay = 1.5f;
    private const float AutoScrollStepInterval = 1.0f;
    private const float AutoScrollEndDelay = 2.0f;

    private enum AutoScrollPhase { Idle, StartPause, Stepping, EndPause }

    private Image[] windowCells3;
    private TextMeshProUGUI[] windowTexts3;
    private Image[] windowCenterIcons3;
    private Image[] windowCells5;
    private TextMeshProUGUI[] windowTexts5;
    private Image[] windowCenterIcons5;
    private float windowDescScrollOffset;
    private float windowDescMaxScroll;
    private AutoScrollPhase autoScrollPhase;
    private float autoScrollTimer;

    [Header("Influence Grid")]
    [SerializeField] private Image[] influenceCells = new Image[9];
    [Tooltip("5×5 영향 범위에 사용할 배경 이미지입니다.")]
    [SerializeField] private Sprite expandedInfluenceGridBackground;
    [SerializeField] private Color centerColor = Color.yellow;
    [SerializeField] private Color levelUpColor = new Color(0.05f, 0.38f, 0.18f, 1f);
    [SerializeField] private Color levelDownColor = Color.red;
    [SerializeField] private Color neutralColor = new Color(50/255f, 50/255f, 50/255f, 200/255f);

    private const float InfluenceAmountFontSize = 22f;
    private const float InfluenceCellScale = 1.25f;
    private const float PreviousInfluenceCellScale = 1.125f;
    private const float InfluenceCellSpacing = 10f;
    private const float ExpandedInfluenceBackgroundAspect = 68f / 170f;
    private RectTransform rectTransform;
    private RectTransform influenceGridPanel;
    private Canvas canvas;
    private readonly Vector3[] tooltipCorners = new Vector3[4];
    private readonly List<EffectBadgeView> effectBadgeViews = new List<EffectBadgeView>();
    private readonly List<Image> levelIcons = new List<Image>();
    private Transform levelIconPanel;
    private Image[] expandedInfluenceCells;
    private readonly TextMeshProUGUI[] expandedInfluenceAmountTexts = new TextMeshProUGUI[25];
    private GameObject expandedInfluenceGrid;
    private bool missingInfluenceGridWarningIssued;
    private RectTransform influenceGridRect;
    private Image influenceGridBackground;
    private Sprite originalInfluenceGridBackground;
    private Vector2 originalInfluenceGridSize;
    private Vector2 originalInfluencePanelSize;
    private Vector2 originalInfluenceGridPosition;
    private Vector2 originalInfluencePanelPosition;
    private Vector2 descriptionBasePosition;
    private Vector2 descriptionBaseSize;
    private float nameBasePositionY;
    private RelicBlock currentBlock;
    private bool isLocalizationSubscribed;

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
        currentBlock = null;
        LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

        if (isLocalizationSubscribed)
        {
            LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
            isLocalizationSubscribed = false;
        }
    }

    private void Awake()
    {
        if (!isStandaloneClone)
        {
            if (Instance == null) Instance = this;
            else
            {
                Destroy(gameObject);
                return;
            }
        }

        if (useFixedWindowPanel)
        {
            InitializeWindowPanel();
            Hide();
            return;
        }

        rectTransform = tooltipPanel.GetComponent<RectTransform>();
        InitializeItemImage();
        InitializeLevelIcons();
        InitializeEffectBadgeViews();
        InitializeDescriptionTypography();
        CacheEffectBadgeLayout();
        Hide();
    }

    private void Start()
    {
        canvas = GetComponentInParent<Canvas>().rootCanvas;
    }

    private void Update()
    {
        if (!useFixedWindowPanel || currentBlock == null || windowDescMaxScroll <= 0.5f) return;
        AdvanceDescriptionAutoScroll(Time.unscaledDeltaTime);
    }

    /// <summary>넘치는 설명만 1.5초 대기 -> 1초마다 1줄(36px) 하강 -> 끝에서 2초 대기 후 처음으로 반복한다.</summary>
    public void AdvanceDescriptionAutoScroll(float unscaledDelta)
    {
        if (windowDescriptionText == null || windowDescMaxScroll <= 0.5f || unscaledDelta <= 0f) return;

        autoScrollTimer += unscaledDelta;
        if (autoScrollPhase == AutoScrollPhase.StartPause)
        {
            if (autoScrollTimer >= AutoScrollStartDelay)
            {
                autoScrollTimer -= AutoScrollStartDelay;
                StepAutoScrollLine();
            }
        }
        else if (autoScrollPhase == AutoScrollPhase.Stepping)
        {
            while (autoScrollPhase == AutoScrollPhase.Stepping && autoScrollTimer >= AutoScrollStepInterval)
            {
                autoScrollTimer -= AutoScrollStepInterval;
                StepAutoScrollLine();
            }
        }
        else if (autoScrollPhase == AutoScrollPhase.EndPause)
        {
            if (autoScrollTimer >= AutoScrollEndDelay)
            {
                autoScrollTimer -= AutoScrollEndDelay;
                windowDescScrollOffset = 0f;
                windowDescriptionText.rectTransform.anchoredPosition = Vector2.zero;
                autoScrollPhase = AutoScrollPhase.StartPause;
            }
        }
    }

    private void StepAutoScrollLine()
    {
        float next = Mathf.Min(windowDescScrollOffset + WindowDescScrollStep, windowDescMaxScroll);
        windowDescScrollOffset = next;
        windowDescriptionText.rectTransform.anchoredPosition = new Vector2(0f, windowDescScrollOffset);
        autoScrollPhase = (windowDescScrollOffset >= windowDescMaxScroll - 0.5f)
            ? AutoScrollPhase.EndPause
            : AutoScrollPhase.Stepping;
    }

    private void LateUpdate()
    {
        if (useFixedWindowPanel) return;
        if (!tooltipPanel.activeSelf || canvas == null) return;

        Vector2 mousePosition = Input.mousePosition;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 pivotPosition = RectTransformUtility.WorldToScreenPoint(uiCamera, rectTransform.position);
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        IncludeScreenBounds(rectTransform, uiCamera, ref min, ref max);

        if (influenceGridPanel == null) influenceGridPanel = FindInfluenceGridPanel();
        if (influenceGridPanel != null && influenceGridPanel.gameObject.activeInHierarchy)
        {
            IncludeScreenBounds(influenceGridPanel, uiCamera, ref min, ref max);
            if (influenceGridRect != null && influenceGridRect.gameObject.activeInHierarchy)
                IncludeScreenBounds(influenceGridRect, uiCamera, ref min, ref max);
            foreach (Image cell in influenceCells)
            {
                if (cell != null && cell.gameObject.activeInHierarchy && cell.transform.IsChildOf(influenceGridPanel))
                {
                    IncludeScreenBounds(cell.rectTransform, uiCamera, ref min, ref max);
                }
            }
        }

        Vector2 targetPivot = CalculateTooltipPosition(
            mousePosition, min - pivotPosition, max - pivotPosition, Screen.width, Screen.height);
        if (rectTransform.parent is RectTransform parentRect &&
            RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, targetPivot, uiCamera, out Vector3 worldPosition))
        {
            rectTransform.position = worldPosition;
        }
    }

    private static Vector2 CalculateTooltipPosition(
        Vector2 mousePosition, Vector2 minOffset, Vector2 maxOffset, float screenWidth, float screenHeight)
    {
        float width = maxOffset.x - minOffset.x;
        float height = maxOffset.y - minOffset.y;
        const float margin = 10f;
        const float cursorOffset = 15f;

        float left = mousePosition.x + cursorOffset;
        if (left + width > screenWidth - margin) left = mousePosition.x - cursorOffset - width;
        left = width <= screenWidth - margin * 2f
            ? Mathf.Clamp(left, margin, screenWidth - margin - width)
            : margin;

        float top = mousePosition.y - cursorOffset;
        if (top - height < margin) top = mousePosition.y + cursorOffset + height;
        top = height <= screenHeight - margin * 2f
            ? Mathf.Clamp(top, margin + height, screenHeight - margin)
            : screenHeight - margin;

        return new Vector2(left - minOffset.x, top - maxOffset.y);
    }

    private RectTransform FindInfluenceGridPanel()
    {
        RectTransform namedPanel = tooltipPanel.transform.Find("InfluenceGridPanel") as RectTransform;
        if (namedPanel != null) return namedPanel;

        foreach (Image cell in influenceCells)
        {
            if (cell == null) continue;
            Transform child = cell.transform;
            while (child.parent != null && child.parent != tooltipPanel.transform) child = child.parent;
            if (child.parent == tooltipPanel.transform) return child as RectTransform;
        }

        return null;
    }

    private void IncludeScreenBounds(RectTransform target, Camera uiCamera, ref Vector2 min, ref Vector2 max)
    {
        target.GetWorldCorners(tooltipCorners);
        foreach (Vector3 corner in tooltipCorners)
        {
            Vector2 point = RectTransformUtility.WorldToScreenPoint(uiCamera, corner);
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
    }

    public void Show(RelicBlock block) => Show(block, null);

    public void Show(RelicBlock block, Component owner)
    {
        if (block == null) return;

        setEffectTooltip?.Hide();
        transcendenceEffectTooltip?.Hide();
        currentBlock = block;
        currentHoverOwner = owner;

        if (useFixedWindowPanel)
        {
            ShowWindowPanel(block);
            return;
        }

        if (itemImage != null)
        {
            itemImage.sprite = block.SourceData.Image;
            itemImage.enabled = itemImage.sprite != null;
            itemImage.gameObject.SetActive(itemImage.sprite != null);
        }

        SetInfluenceGridVisible(true);

        nameText.text = block.SourceData.DisplayName;
        nameText.color = block.SourceData.rarity switch
        {
            Rarity.Common => new Color32(170, 170, 170, 255),
            Rarity.Uncommon => new Color32(39, 232, 106, 255),
            Rarity.Rare => new Color32(21, 154, 232, 255),
            Rarity.Epic => new Color32(181, 65, 238, 255),
            Rarity.Legendary => new Color32(255, 196, 0, 255),
            _ => Color.white
        };
        tooltipPanel.SetActive(true);
        UpdateLevelIcons(block.SourceData.level);
        bool hasSetBadge = UpdateEffectBadges(block);
        Vector2 namePosition = nameText.rectTransform.anchoredPosition;
        namePosition.y = hasSetBadge ? nameBasePositionY : -95f;
        nameText.rectTransform.anchoredPosition = namePosition;
        descriptionText.color = Color.white;
        descriptionText.text = RelicDescriptionFormatter.Format(block.SourceData.Description, block.SourceData.keywords);

        UpdateInfluenceGrid(block);

    }

    public void ShowStatus(string title, string description, bool isTranscendence = false,
        Color? titleColor = null, Sprite icon = null, IReadOnlyList<Sprite> requirementIcons = null,
        string countText = null, Sprite titleBase = null)
    {
        if (!useFixedWindowPanel)
        {
            Hide();
        }
        else
        {
            setEffectTooltip?.Hide();
            transcendenceEffectTooltip?.Hide();
        }

        RelicEffectTooltip effectTooltip = isTranscendence
            ? transcendenceEffectTooltip
            : setEffectTooltip;
        if (effectTooltip == null)
        {
            Debug.LogWarning("[RelicTooltip] 하이라키의 세트/초월 효과 툴팁 참조가 비어 있습니다.");
            return;
        }
        effectTooltip.Show(title, description, titleColor, icon, requirementIcons, countText, titleBase);
    }

    public void HideStatus()
    {
        setEffectTooltip?.Hide();
        transcendenceEffectTooltip?.Hide();
    }

    public void Hide()
    {
        if (useFixedWindowPanel)
        {
            setEffectTooltip?.Hide();
            transcendenceEffectTooltip?.Hide();
            currentBlock = null;
            currentHoverOwner = null;
            windowDescScrollOffset = 0f;
            windowDescMaxScroll = 0f;
            autoScrollPhase = AutoScrollPhase.Idle;
            autoScrollTimer = 0f;
            if (windowContentRoot != null) windowContentRoot.SetActive(false);
            return;
        }

        currentBlock = null;
        currentHoverOwner = null;
        tooltipPanel.SetActive(false);
        setEffectTooltip?.Hide();
        transcendenceEffectTooltip?.Hide();
    }

    private void OnLocaleChanged(Locale _)
    {
        if (useFixedWindowPanel)
        {
            UpdateWindowLegendLocalization();
            if (currentBlock != null) ShowWindowPanel(currentBlock);
            return;
        }

        if (tooltipPanel.activeSelf && currentBlock != null)
        {
            Show(currentBlock);
        }
    }

    private void InitializeWindowPanel()
    {
        EnsureWindowBoldFontRegistered();
        CacheWindowGrid(windowInfluenceGrid3Root, 3, out windowCells3, out windowTexts3, out windowCenterIcons3);
        CacheWindowGrid(windowInfluenceGrid5Root, 5, out windowCells5, out windowTexts5, out windowCenterIcons5);
        UpdateWindowLegendLocalization();
    }

    private void EnsureWindowBoldFontRegistered()
    {
        if (windowBoldFont != null)
        {
            MaterialReferenceManager.AddFontAsset(windowBoldFont);
        }
    }

    private void CacheWindowGrid(RectTransform gridRoot, int size, out Image[] cells, out TextMeshProUGUI[] texts, out Image[] centerIcons)
    {
        int total = size * size;
        cells = new Image[total];
        texts = new TextMeshProUGUI[total];
        centerIcons = new Image[total];
        if (gridRoot == null) return;

        for (int i = 0; i < total; i++)
        {
            Transform cellTransform = gridRoot.Find($"Cell_{i}");
            if (cellTransform == null) continue;
            cells[i] = cellTransform.GetComponent<Image>();
            texts[i] = cellTransform.Find("Label")?.GetComponent<TextMeshProUGUI>();
            centerIcons[i] = cellTransform.Find("CenterIcon")?.GetComponent<Image>();
        }
    }

    private void UpdateWindowLegendLocalization()
    {
        if (windowLegendUpText != null)
        {
            windowLegendUpText.text = LocalizationText.Get(
                LocalizationTables.UI, "ui.relic.legend_up", "레벨 상승", "Level Up");
        }
        if (windowLegendDownText != null)
        {
            windowLegendDownText.text = LocalizationText.Get(
                LocalizationTables.UI, "ui.relic.legend_down", "레벨 하락", "Level Down");
        }
    }

    private void ShowWindowPanel(RelicBlock block)
    {
        if (windowContentRoot != null) windowContentRoot.SetActive(true);
        UpdateWindowLegendLocalization();

        RelicData data = block.SourceData;
        if (windowIconFrame != null && windowIconFrames != null && windowIconFrames.Length >= 5)
        {
            int rarityIdx = Mathf.Clamp((int)data.rarity, 0, 4);
            windowIconFrame.sprite = windowIconFrames[rarityIdx];
            windowIconFrame.type = Image.Type.Simple;
            windowIconFrame.preserveAspect = true;
            windowIconFrame.color = Color.white;
        }

        if (windowItemImage != null)
        {
            windowItemImage.sprite = data.Image;
            windowItemImage.enabled = data.Image != null;
            windowItemImage.type = Image.Type.Simple;
            windowItemImage.preserveAspect = true;
            windowItemImage.color = Color.white;
        }

        if (windowNameText != null)
        {
            windowNameText.color = WindowNameColor;
            RelicWindowTextUtility.FitStepText(windowNameText, data.DisplayName, WindowNameMaxWidth, true);
        }

        if (windowSubtitleText != null)
        {
            string rarityLabel = RelicWindowTextUtility.GetRarityDisplayName(data.rarity);
            string setLabel = data.synergySetBonusData != null ? data.synergySetBonusData.DisplayName : null;
            string subtitle = string.IsNullOrEmpty(setLabel) ? rarityLabel : $"{rarityLabel} · {setLabel}";
            windowSubtitleText.color = RelicWindowTextUtility.GetRarityColor(data.rarity);
            RelicWindowTextUtility.FitStepText(windowSubtitleText, subtitle, WindowNameMaxWidth, false);
        }

        if (windowLevelPips != null)
        {
            int filled = Mathf.Clamp(data.level, 0, windowLevelPips.Length);
            for (int i = 0; i < windowLevelPips.Length; i++)
            {
                Image pip = windowLevelPips[i];
                if (pip == null) continue;
                pip.sprite = i < filled ? windowPipOnSprite : windowPipOffSprite;
                pip.type = Image.Type.Simple;
                pip.preserveAspect = true;
                pip.color = Color.white;
            }
        }

        bool hasInfluence = UpdateWindowInfluenceGrid(block, out bool is3x3Grid);
        UpdateWindowDescription(data.Description, data.keywords, hasInfluence, is3x3Grid);
        PlaceWindowPanel(currentHoverOwner);
    }

    /// <summary>설명창을 보드 칸이면 보드 오른쪽, 보관함 칸이면 칸 왼쪽, 분해 칸이면 칸 오른쪽에 놓고 화면 안으로 맞춘다.</summary>
    private void PlaceWindowPanel(Component owner)
    {
        if (windowContentRoot == null) return;
        RectTransform panel = (RectTransform)windowContentRoot.transform;
        RectTransform area = panel.parent as RectTransform;
        RectTransform slot = owner != null ? owner.transform as RectTransform : null;
        if (area == null || slot == null) return;

        RelicBlockDraggable draggable = owner as RelicBlockDraggable;
        bool placed = draggable != null && draggable.isPlaced;
        bool preferLeft = draggable != null && !draggable.isPlaced && !draggable.isDismantleStaged;
        Rect slotRect = GetRectInArea(slot, area);
        Rect avoid = placed && slot.parent is RectTransform board ? GetRectInArea(board, area) : slotRect;
        float gap = RelicWindowLayout.Dots(placed ? RelicWindowLayout.TipBoardGapDots : RelicWindowLayout.TipSlotGapDots);
        float margin = RelicWindowLayout.Dots(RelicWindowLayout.TipScreenMarginDots);
        Vector2 size = panel.sizeDelta;
        Rect bounds = area.rect;

        float right = avoid.xMax + gap;
        float left = avoid.xMin - gap - size.x;
        bool fitsRight = right + size.x <= bounds.xMax - margin;
        bool fitsLeft = left >= bounds.xMin + margin;
        float x = preferLeft ? (fitsLeft || !fitsRight ? left : right) : (fitsRight || !fitsLeft ? right : left);
        x = Mathf.Clamp(x, bounds.xMin + margin, Mathf.Max(bounds.xMin + margin, bounds.xMax - margin - size.x));

        // 설명창 아이콘(위에서 9도트)이 가리킨 칸과 나란히 오게 맞춘다.
        float top = slotRect.yMax + RelicWindowLayout.Dots(9f);
        top = Mathf.Clamp(top, Mathf.Min(bounds.yMin + margin + size.y, bounds.yMax - margin), bounds.yMax - margin);
        panel.anchoredPosition = new Vector2(Mathf.Round(x - bounds.xMin), Mathf.Round(top - bounds.yMax));
    }

    private Rect GetRectInArea(RectTransform target, RectTransform area)
    {
        target.GetWorldCorners(tooltipCorners);
        Vector3 min = area.InverseTransformPoint(tooltipCorners[0]);
        Vector3 max = area.InverseTransformPoint(tooltipCorners[2]);
        return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    private void UpdateWindowDescription(string rawDescription, RelicKeyword keywords, bool hasInfluence, bool is3x3Grid)
    {
        if (windowDescriptionText == null) return;

        EnsureWindowBoldFontRegistered();
        windowDescriptionText.color = WindowDescColor;
        windowDescriptionText.fontSize = RelicWindowTextUtility.SmallFontSize;
        windowDescriptionText.fontStyle = FontStyles.Normal;
        windowDescriptionText.enableAutoSizing = false;
        windowDescriptionText.enableWordWrapping = true;
        windowDescriptionText.richText = true;
        windowDescriptionText.lineSpacing = RelicWindowTextUtility.LineSpacing24To36;
        windowDescriptionText.paragraphSpacing = 0f;
        windowDescriptionText.text = RelicDescriptionFormatter.FormatForWindow(rawDescription, keywords);

        // 설명 줄 수만큼 창을 늘리고, 화면보다 커질 때만 온전한 줄 단위로 잘라 자동으로 넘긴다.
        float lineDots = WindowDescScrollStep / RelicWindowLayout.DotToPx;
        float gridDots = is3x3Grid ? RelicWindowLayout.TipGrid3Dots : RelicWindowLayout.TipGrid5Dots;
        float belowDots = RelicWindowLayout.TipBottomPaddingDots +
            (hasInfluence ? RelicWindowLayout.TipGridGapDots + gridDots : 0f);
        Vector2 preferred = windowDescriptionText.GetPreferredValues(windowDescriptionText.text, WindowDescWidth, Mathf.Infinity);
        int totalLines = Mathf.Max(1, Mathf.CeilToInt((preferred.y - 1f) / WindowDescScrollStep));
        int maxLines = Mathf.FloorToInt((RelicWindowLayout.TipMaxHeightDots - RelicWindowLayout.TipDescTopDots - belowDots) / lineDots);
        int visibleLines = Mathf.Min(totalLines, maxLines);
        float viewportHeight = visibleLines * WindowDescScrollStep;
        if (windowDescriptionViewport != null)
        {
            windowDescriptionViewport.sizeDelta = new Vector2(WindowDescWidth, viewportHeight);
        }

        float descBottomDots = Mathf.Ceil(RelicWindowLayout.TipDescTopDots + visibleLines * lineDots);
        float heightDots = descBottomDots + RelicWindowLayout.TipBottomPaddingDots;
        if (hasInfluence)
        {
            float gridTopDots = Mathf.Max(RelicWindowLayout.TipGridMinTopDots, descBottomDots + RelicWindowLayout.TipGridGapDots);
            heightDots = Mathf.Max(RelicWindowLayout.TipMinHeightDots, gridTopDots + gridDots + RelicWindowLayout.TipBottomPaddingDots);
            if (windowInfluenceSectionRoot != null)
            {
                ((RectTransform)windowInfluenceSectionRoot.transform).anchoredPosition =
                    new Vector2(0f, -RelicWindowLayout.Dots(gridTopDots));
            }
        }
        if (windowContentRoot != null)
        {
            ((RectTransform)windowContentRoot.transform).sizeDelta =
                new Vector2(RelicWindowLayout.Dots(RelicWindowLayout.TipWidthDots), RelicWindowLayout.Dots(heightDots));
        }
        ApplyWindowBackgroundScale();

        float textHeight = Mathf.Max(viewportHeight, preferred.y + 4f);
        windowDescriptionText.rectTransform.sizeDelta = new Vector2(WindowDescWidth, textHeight);
        windowDescScrollOffset = 0f;
        windowDescMaxScroll = (totalLines - visibleLines) * WindowDescScrollStep;
        windowDescriptionText.rectTransform.anchoredPosition = Vector2.zero;
        autoScrollTimer = 0f;
        autoScrollPhase = windowDescMaxScroll > 0.5f ? AutoScrollPhase.StartPause : AutoScrollPhase.Idle;
    }

    private void ApplyWindowBackgroundScale()
    {
        if (windowBackground == null || windowBackground.sprite == null) return;
        Canvas parentCanvas = windowBackground.canvas;
        if (parentCanvas == null) return;
        windowBackground.type = Image.Type.Sliced;
        windowBackground.pixelsPerUnitMultiplier =
            parentCanvas.rootCanvas.referencePixelsPerUnit / windowBackground.sprite.pixelsPerUnit / RelicWindowLayout.DotToPx;
    }

    private bool UpdateWindowInfluenceGrid(RelicBlock block, out bool use3x3)
    {
        use3x3 = true;
        List<InfluenceZone> zones = block.GetRotatedInfluenceZones();
        bool hasZones = zones != null && zones.Count > 0;
        if (windowInfluenceSectionRoot != null) windowInfluenceSectionRoot.SetActive(hasZones);
        if (!hasZones) return false;

        int minX = 0, maxX = 0, minY = 0, maxY = 0;
        for (int i = 0; i < zones.Count; i++)
        {
            InfluenceZone z = zones[i];
            minX = Mathf.Min(minX, z.offset.x);
            maxX = Mathf.Max(maxX, z.offset.x);
            minY = Mathf.Min(minY, z.offset.y);
            maxY = Mathf.Max(maxY, z.offset.y);
        }

        use3x3 = (maxX - minX <= 2) && (maxY - minY <= 2);
        int size = use3x3 ? 3 : 5;
        if (windowInfluenceGrid3Root != null) windowInfluenceGrid3Root.gameObject.SetActive(use3x3);
        if (windowInfluenceGrid5Root != null) windowInfluenceGrid5Root.gameObject.SetActive(!use3x3);

        Image[] cells = use3x3 ? windowCells3 : windowCells5;
        TextMeshProUGUI[] texts = use3x3 ? windowTexts3 : windowTexts5;
        Image[] centerIcons = use3x3 ? windowCenterIcons3 : windowCenterIcons5;
        Sprite centerSprite = use3x3 ? windowInfluenceCenter3Sprite : windowInfluenceCenter5Sprite;
        Sprite emptySprite = use3x3 ? windowInfluenceEmpty3Sprite : windowInfluenceEmpty5Sprite;

        if (cells == null || cells.Length < size * size) return true;

        int left = Mathf.Clamp(-(size / 2), maxX - size + 1, minX);
        int top = Mathf.Clamp(size / 2, maxY, minY + size - 1);

        for (int i = 0; i < size * size; i++)
        {
            if (cells[i] != null)
            {
                cells[i].sprite = emptySprite;
                cells[i].color = Color.white;
                cells[i].type = Image.Type.Simple;
            }
            if (texts[i] != null)
            {
                texts[i].gameObject.SetActive(false);
            }
            if (centerIcons[i] != null)
            {
                centerIcons[i].enabled = false;
                centerIcons[i].sprite = null;
            }
        }

        int centerIndex = top * size - left;
        if (centerIndex >= 0 && centerIndex < size * size)
        {
            if (cells[centerIndex] != null)
            {
                cells[centerIndex].sprite = centerSprite;
                cells[centerIndex].color = Color.white;
                cells[centerIndex].type = Image.Type.Simple;
                cells[centerIndex].preserveAspect = true;
            }
            if (centerIcons[centerIndex] != null)
            {
                centerIcons[centerIndex].sprite = block.SourceData.Image;
                centerIcons[centerIndex].enabled = block.SourceData.Image != null;
                centerIcons[centerIndex].type = Image.Type.Simple;
                centerIcons[centerIndex].preserveAspect = true;
                centerIcons[centerIndex].color = Color.white;
            }
        }

        for (int i = 0; i < zones.Count; i++)
        {
            InfluenceZone zone = zones[i];
            int row = top - zone.offset.y;
            int col = zone.offset.x - left;
            if (row < 0 || row >= size || col < 0 || col >= size) continue;
            int idx = row * size + col;
            if (cells[idx] == null) continue;

            if (zone.type == InfluenceType.LevelUp)
            {
                cells[idx].sprite = null;
                cells[idx].color = WindowCellUpColor;
                if (texts[idx] != null)
                {
                    texts[idx].text = $"+{zone.GetLevelAmount()}";
                    texts[idx].color = WindowCellUpTextColor;
                    texts[idx].gameObject.SetActive(true);
                }
            }
            else if (zone.type == InfluenceType.LevelDown)
            {
                cells[idx].sprite = null;
                cells[idx].color = WindowCellDownColor;
                if (texts[idx] != null)
                {
                    texts[idx].text = $"-{zone.GetLevelAmount()}";
                    texts[idx].color = WindowCellDownTextColor;
                    texts[idx].gameObject.SetActive(true);
                }
            }
            else if (zone.type == InfluenceType.Silence)
            {
                cells[idx].sprite = null;
                cells[idx].color = WindowCellSilenceColor;
                if (texts[idx] != null) texts[idx].gameObject.SetActive(false);
            }
        }

        if (windowLegendRoot != null)
        {
            windowLegendRoot.anchoredPosition = new Vector2(
                RelicWindowLayout.Dots(use3x3 ? RelicWindowLayout.TipLegend3XDots : RelicWindowLayout.TipLegend5XDots),
                -RelicWindowLayout.Dots(RelicWindowLayout.TipLegendYDots));
        }

        return true;
    }

    private void OnTemporaryLanguageChanged()
    {
        OnLocaleChanged(null);
    }

    private void InitializeDescriptionTypography()
    {
        if (nameText != null)
        {
            float baseNameFontSize = nameText.fontSize > 0f ? nameText.fontSize : 28f;
            nameText.enableWordWrapping = false;
            nameText.overflowMode = TextOverflowModes.Ellipsis;
            nameText.enableAutoSizing = true;
            nameText.fontSizeMax = baseNameFontSize;
            nameText.fontSizeMin = Mathf.Min(14f, baseNameFontSize);
        }

        if (descriptionText == null) return;

        descriptionText.alignment = TextAlignmentOptions.TopLeft;
        descriptionText.enableWordWrapping = true;
        descriptionText.richText = true;
        descriptionText.lineSpacing = 10f;
        descriptionText.paragraphSpacing = 6f;

        if (descriptionText.margin == Vector4.zero)
        {
            descriptionText.margin = new Vector4(6f, 4f, 6f, 4f);
        }

        float baseFontSize = descriptionText.fontSize > 0f ? descriptionText.fontSize : 22f;
        descriptionText.enableAutoSizing = true;
        descriptionText.fontSizeMax = baseFontSize;
        descriptionText.fontSizeMin = Mathf.Max(14f, baseFontSize - 6f);
    }

    private void InitializeItemImage()
    {
        Transform background = tooltipPanel.transform.Find("ItemImageBackground");
        if (background != null)
        {
            Image backgroundImage = background.GetComponent<Image>();
            if (backgroundImage != null) backgroundImage.enabled = false;
        }

        if (itemImage == null)
        {
            if (background == null) return;

            Transform icon = background.Find("ItemImage");
            if (icon != null)
            {
                itemImage = icon.GetComponent<Image>();
            }
            else
            {
                GameObject iconObject = new GameObject("ItemImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObject.layer = background.gameObject.layer;
                iconObject.transform.SetParent(background, false);
                RectTransform iconRect = (RectTransform)iconObject.transform;
                iconRect.anchorMin = Vector2.zero;
                iconRect.anchorMax = Vector2.one;
                iconRect.offsetMin = new Vector2(15f, 15f);
                iconRect.offsetMax = new Vector2(-15f, -15f);
                itemImage = iconObject.GetComponent<Image>();
            }
        }

        if (itemImage != null)
        {
            itemImage.preserveAspect = true;
            itemImage.raycastTarget = false;
        }
    }

    private void InitializeLevelIcons()
    {
        if (levelText != null) levelText.gameObject.SetActive(false);
        if (levelEmptyIcon == null)
        {
            Debug.LogWarning("[RelicTooltip] Level Empty Icon 스프라이트가 지정되지 않았습니다.");
        }

        Image template = null;
        foreach (Transform child in tooltipPanel.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == "LevelIconPanel") levelIconPanel = child;
            else if (child.name == "LevelIcon" && template == null) template = child.GetComponent<Image>();
        }

        if (levelIconPanel == null)
        {
            Debug.LogWarning("[RelicTooltip] LevelIconPanel 오브젝트를 찾을 수 없습니다.");
            return;
        }

        if (template != null)
        {
            if (levelIcon == null) levelIcon = template.sprite;
            if (template.transform.parent != levelIconPanel)
            {
                template.gameObject.SetActive(false);
                template = Instantiate(template, levelIconPanel, false);
                template.name = "LevelIcon_1";
            }
        }
        else
        {
            GameObject iconObject = new GameObject("LevelIcon_1", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObject.layer = levelIconPanel.gameObject.layer;
            iconObject.transform.SetParent(levelIconPanel, false);
            template = iconObject.GetComponent<Image>();
            Sprite referenceSprite = levelIcon != null ? levelIcon : levelEmptyIcon;
            float width = referenceSprite != null ? referenceSprite.rect.width : 16f;
            float height = referenceSprite != null ? referenceSprite.rect.height : 16f;
            template.rectTransform.sizeDelta = new Vector2(width, height);
        }

        template.raycastTarget = false;
        LayoutElement layoutElement = template.GetComponent<LayoutElement>();
        if (layoutElement == null) layoutElement = template.gameObject.AddComponent<LayoutElement>();
        layoutElement.enabled = true;
        layoutElement.ignoreLayout = true;
        levelIcons.Add(template);
        template.gameObject.SetActive(false);
    }

    private void UpdateLevelIcons(int level)
    {
        if (levelIcons.Count == 0) return;

        while (levelIcons.Count < LevelIconCount)
        {
            Image template = levelIcons[0];
            Image icon = Instantiate(template, levelIconPanel, false);
            icon.name = $"LevelIcon_{levelIcons.Count + 1}";
            levelIcons.Add(icon);
        }

        int filledCount = Mathf.Clamp(level, 0, LevelIconCount);
        RectTransform templateRect = levelIcons[0].rectTransform;
        Sprite referenceSprite = levelIcon != null ? levelIcon : levelEmptyIcon;
        Vector2 iconSize = templateRect.rect.size;
        if (iconSize.x <= 0f) iconSize.x = referenceSprite != null ? referenceSprite.rect.width : 16f;
        if (iconSize.y <= 0f) iconSize.y = referenceSprite != null ? referenceSprite.rect.height : 16f;
        float iconWidth = iconSize.x * Mathf.Abs(templateRect.localScale.x);
        for (int i = 0; i < levelIcons.Count; i++)
        {
            Image icon = levelIcons[i];
            icon.sprite = i < filledCount ? levelIcon : levelEmptyIcon;
            icon.enabled = true;
            icon.gameObject.SetActive(true);
            RectTransform iconRect = icon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = iconSize;
            iconRect.anchoredPosition = new Vector2(iconWidth * 0.5f + i * (iconWidth + LevelIconSpacing), 0f);
        }
    }

    private void UpdateInfluenceGrid(RelicBlock block)
    {
        List<InfluenceZone> zones = block.GetRotatedInfluenceZones();
        int minX = 0, maxX = 0, minY = 0, maxY = 0;
        foreach (InfluenceZone zone in zones)
        {
            minX = Mathf.Min(minX, zone.offset.x);
            maxX = Mathf.Max(maxX, zone.offset.x);
            minY = Mathf.Min(minY, zone.offset.y);
            maxY = Mathf.Max(maxY, zone.offset.y);
        }

        const int size = 5;
        EnsureExpandedInfluenceGrid();
        if (expandedInfluenceGrid == null || expandedInfluenceCells == null)
        {
            if (!missingInfluenceGridWarningIssued)
            {
                Debug.LogWarning("유물 툴팁의 영향 범위 셀 참조가 없어 5×5 격자를 표시할 수 없습니다.", this);
                missingInfluenceGridWarningIssued = true;
            }
            SetInfluenceGridVisible(false);
            return;
        }
        missingInfluenceGridWarningIssued = false;
        expandedInfluenceGrid.SetActive(true);
        SetInfluenceGridVisible(false);
        ResizeInfluenceGrid(size);

        Image[] cells = expandedInfluenceCells;
        TextMeshProUGUI[] amountTexts = expandedInfluenceAmountTexts;
        // 외곽 안에 유물과 모든 영향 칸을 포함하면서 원점을 가능한 가운데에 둡니다.
        int left = Mathf.Clamp(-(size / 2), maxX - size + 1, minX);
        int top = Mathf.Clamp(size / 2, maxY, minY + size - 1);

        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] != null) cells[i].color = neutralColor;
            SetInfluenceAmountText(cells, amountTexts, i, null);
        }

        int centerIndex = top * size - left;
        if (centerIndex >= 0 && centerIndex < cells.Length && cells[centerIndex] != null)
            cells[centerIndex].color = centerColor;

        foreach (InfluenceZone zone in zones)
        {
            int row = top - zone.offset.y;
            int column = zone.offset.x - left;
            if (row < 0 || row >= size || column < 0 || column >= size) continue;
            int index = row * size + column;
            if (index >= cells.Length || cells[index] == null) continue;

            if (zone.type == InfluenceType.LevelUp)
            {
                cells[index].color = levelUpColor;
                SetInfluenceAmountText(cells, amountTexts, index, $"+{zone.GetLevelAmount()}");
            }
            else if (zone.type == InfluenceType.LevelDown)
            {
                cells[index].color = levelDownColor;
                SetInfluenceAmountText(cells, amountTexts, index, $"-{zone.GetLevelAmount()}");
            }
            else if (zone.type == InfluenceType.Silence)
            {
                cells[index].color = new Color(0.5f, 0f, 0.5f, 1f);
            }
        }
    }

    private void EnsureExpandedInfluenceGrid()
    {
        if (expandedInfluenceGrid != null || influenceCells == null) return;
        Image template = null;
        foreach (Image cell in influenceCells)
        {
            if (cell == null) continue;
            template = cell;
            break;
        }
        if (template == null) return;
        RectTransform parent = template.transform.parent as RectTransform;
        if (parent == null) return;
        influenceGridRect = parent;
        originalInfluenceGridSize = parent.rect.size;
        originalInfluenceGridPosition = parent.anchoredPosition;
        if (influenceGridPanel == null) influenceGridPanel = FindInfluenceGridPanel();
        if (influenceGridPanel != null)
        {
            originalInfluencePanelSize = influenceGridPanel.rect.size;
            originalInfluencePanelPosition = influenceGridPanel.anchoredPosition;
            if (influenceGridPanel != influenceGridRect)
            {
                influenceGridBackground = influenceGridPanel.GetComponent<Image>();
                if (influenceGridBackground != null)
                    originalInfluenceGridBackground = influenceGridBackground.sprite;
            }
        }

        expandedInfluenceGrid = new GameObject("ExpandedInfluenceGrid", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
        expandedInfluenceGrid.layer = parent.gameObject.layer;
        RectTransform gridRect = expandedInfluenceGrid.GetComponent<RectTransform>();
        gridRect.SetParent(parent, false);
        gridRect.anchorMin = Vector2.zero;
        gridRect.anchorMax = Vector2.one;
        gridRect.offsetMin = Vector2.zero;
        gridRect.offsetMax = Vector2.zero;
        expandedInfluenceGrid.GetComponent<LayoutElement>().ignoreLayout = true;

        GridLayoutGroup layout = expandedInfluenceGrid.GetComponent<GridLayoutGroup>();
        GridLayoutGroup originalLayout = parent.GetComponent<GridLayoutGroup>();
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 5;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = new Vector2(InfluenceCellSpacing, InfluenceCellSpacing);
        if (originalLayout != null)
        {
            originalLayout.cellSize *= InfluenceCellScale;
            originalLayout.spacing = layout.spacing;
            layout.cellSize = originalLayout.cellSize;
            layout.padding = new RectOffset(originalLayout.padding.left, originalLayout.padding.right,
                originalLayout.padding.top, originalLayout.padding.bottom);
        }
        else
        {
            layout.cellSize = template.rectTransform.rect.size * InfluenceCellScale;
            foreach (Image cell in influenceCells)
            {
                if (cell != null) cell.rectTransform.sizeDelta = layout.cellSize;
            }
        }

        expandedInfluenceCells = new Image[25];
        for (int i = 0; i < expandedInfluenceCells.Length; i++)
        {
            GameObject cellObject = new GameObject($"InfluenceCell{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cellObject.layer = gridRect.gameObject.layer;
            cellObject.transform.SetParent(gridRect, false);
            Image cell = cellObject.GetComponent<Image>();
            cell.sprite = template.sprite;
            cell.material = template.material;
            cell.type = template.type;
            cell.preserveAspect = template.preserveAspect;
            cell.raycastTarget = false;
            expandedInfluenceCells[i] = cell;
        }
    }

    private void ResizeInfluenceGrid(int size)
    {
        GridLayoutGroup layout = expandedInfluenceGrid.GetComponent<GridLayoutGroup>();
        float width = layout.padding.horizontal + size * layout.cellSize.x + (size - 1) * layout.spacing.x;
        float height = layout.padding.vertical + size * layout.cellSize.y + (size - 1) * layout.spacing.y;
        Vector2 gridSize = new Vector2(Mathf.Max(originalInfluenceGridSize.x, width), Mathf.Max(originalInfluenceGridSize.y, height));
        float heightIncrease = gridSize.y - originalInfluenceGridSize.y;

        if (influenceGridPanel != null && influenceGridPanel != influenceGridRect)
        {
            float panelWidth = Mathf.Max(originalInfluencePanelSize.x, gridSize.x);
            float panelHeight = originalInfluencePanelSize.y + heightIncrease;
            bool useExpandedBackground = size == 5 && influenceGridBackground != null && expandedInfluenceGridBackground != null;
            if (influenceGridBackground != null)
            {
                influenceGridBackground.sprite = useExpandedBackground
                    ? expandedInfluenceGridBackground
                    : originalInfluenceGridBackground;
            }
            if (useExpandedBackground && expandedInfluenceGridBackground.rect.width > 0f)
            {
                float imageHeight = panelWidth * expandedInfluenceGridBackground.rect.height / expandedInfluenceGridBackground.rect.width;
                panelHeight = Mathf.Max(panelHeight, imageHeight);
            }
            else if (size == 5 && influenceGridBackground != null)
            {
                panelHeight = Mathf.Max(panelHeight, panelWidth * ExpandedInfluenceBackgroundAspect);
            }
            if (originalInfluenceGridBackground != null && originalInfluenceGridBackground.rect.width > 0f)
            {
                float pixelScale = panelWidth / originalInfluenceGridBackground.rect.width;
                panelHeight = Mathf.Ceil(panelHeight / pixelScale) * pixelScale;
            }
            float panelHeightIncrease = panelHeight - originalInfluencePanelSize.y;
            influenceGridPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, panelWidth);
            influenceGridPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelHeight);
            influenceGridPanel.anchoredPosition = originalInfluencePanelPosition - new Vector2(0f, panelHeightIncrease * (1f - influenceGridPanel.pivot.y));
        }

        influenceGridRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, gridSize.x);
        influenceGridRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, gridSize.y);
        // 별도 배경이 없는 격자는 윗변을 고정해 설명 영역과 겹치지 않게 합니다.
        influenceGridRect.anchoredPosition = influenceGridPanel == influenceGridRect
            ? originalInfluenceGridPosition - new Vector2(0f, heightIncrease * (1f - influenceGridRect.pivot.y))
            : originalInfluenceGridPosition;
    }

    private static void SetInfluenceAmountText(Image[] cells, TextMeshProUGUI[] amountTexts, int index, string value)
    {
        if (index < 0 || index >= cells.Length || index >= amountTexts.Length || cells[index] == null) return;

        TextMeshProUGUI amountText = amountTexts[index];
        if (amountText == null && !string.IsNullOrEmpty(value))
        {
            amountText = CreateInfluenceAmountText(cells[index].transform);
            amountText.enableAutoSizing = true;
            amountText.fontSizeMin = 8f;
            amountText.fontSizeMax = InfluenceAmountFontSize;
            amountTexts[index] = amountText;
        }

        if (amountText == null) return;
        bool hasValue = !string.IsNullOrEmpty(value);
        amountText.gameObject.SetActive(hasValue);
        if (hasValue) amountText.text = value;
    }

    private static TextMeshProUGUI CreateInfluenceAmountText(Transform parent)
    {
        GameObject textObject = new GameObject("InfluenceAmount", typeof(RectTransform), typeof(CanvasRenderer));
        textObject.layer = parent.gameObject.layer;
        textObject.transform.SetParent(parent, false);

        RectTransform textTransform = textObject.GetComponent<RectTransform>();
        // 자동 크기 조정의 기준 영역을 이전 칸 크기로 유지합니다.
        float inset = (1f - PreviousInfluenceCellScale / InfluenceCellScale) * 0.5f;
        textTransform.anchorMin = new Vector2(inset, inset);
        textTransform.anchorMax = new Vector2(1f - inset, 1f - inset);
        textTransform.offsetMin = Vector2.zero;
        textTransform.offsetMax = Vector2.zero;

        TextMeshProUGUI amountText = textObject.AddComponent<TextMeshProUGUI>();
        amountText.font = TMP_Settings.defaultFontAsset;
        amountText.fontSize = InfluenceAmountFontSize;
        amountText.fontStyle = FontStyles.Bold;
        amountText.alignment = TextAlignmentOptions.Center;
        amountText.color = Color.white;
        amountText.raycastTarget = false;
        amountText.enableWordWrapping = false;
        return amountText;
    }

    private void SetInfluenceGridVisible(bool isVisible)
    {
        if (influenceCells == null) return;
        foreach (Image cell in influenceCells)
        {
            if (cell != null)
            {
                cell.gameObject.SetActive(isVisible);
            }
        }
    }

    private void InitializeEffectBadgeViews()
    {
        effectBadgeViews.Clear();
        if (setText != null && setBadgeBackground != null)
        {
            effectBadgeViews.Add(new EffectBadgeView(
                setBadgeBackground.gameObject,
                setBadgeBackground,
                setText));
        }
    }

    private bool UpdateEffectBadges(RelicBlock block)
    {
        if (setText == null || effectBadgeViews.Count == 0) return false;

        List<EffectBadgeData> badges = new List<EffectBadgeData>();
        var setBonusData = block.SourceData.synergySetBonusData;

        if (setBonusData != null)
        {
            if (!string.IsNullOrEmpty(setBonusData.DisplayName))
            {
                badges.Add(new EffectBadgeData(
                    setBonusData.DisplayName,
                    setBonusData.badgeBackgroundColor,
                    setBonusData.badgeTextColor));
            }
        }

        BindEffectBadges(badges);
        return badges.Count > 0;
    }

    private void BindEffectBadges(IReadOnlyList<EffectBadgeData> badges)
    {
        if (effectBadgeViews.Count == 0) return;

        if (setBadgeContainer == null)
        {
            EffectBadgeView fallbackView = effectBadgeViews[0];
            List<string> labels = new List<string>();
            foreach (EffectBadgeData badge in badges)
            {
                labels.Add(badge.Label);
            }

            fallbackView.Text.text = string.Join(", ", labels);
            if (badges.Count > 0)
            {
                fallbackView.Background.color = badges[0].BackgroundColor;
                fallbackView.Text.color = badges[0].TextColor;
                FitSingleBadge(fallbackView, GetAvailableBadgeRowWidth());
            }
            fallbackView.Root.SetActive(badges.Count > 0);
            return;
        }

        GameObject template = effectBadgeViews[0].Root;
        while (effectBadgeViews.Count < badges.Count)
        {
            GameObject badgeObject = Instantiate(template, setBadgeContainer, false);
            badgeObject.name = $"SetBadge_{effectBadgeViews.Count + 1}";

            Image background = badgeObject.GetComponent<Image>();
            TextMeshProUGUI text = badgeObject.GetComponentInChildren<TextMeshProUGUI>(true);
            effectBadgeViews.Add(new EffectBadgeView(badgeObject, background, text));
        }

        for (int i = 0; i < effectBadgeViews.Count; i++)
        {
            bool isVisible = i < badges.Count;
            EffectBadgeView view = effectBadgeViews[i];
            view.Root.SetActive(isVisible);
            if (!isVisible) continue;

            EffectBadgeData badge = badges[i];
            view.Background.color = badge.BackgroundColor;
            view.Text.color = badge.TextColor;
            view.Text.text = badge.Label;
        }

        setBadgeContainer.gameObject.SetActive(badges.Count > 0);
        if (badges.Count > 0)
        {
            LayoutEffectBadges(badges.Count);
        }

        UpdateContentPositions(badges.Count);
    }

    private void SetEffectBadgesVisible(bool isVisible)
    {
        if (setBadgeContainer != null)
        {
            setBadgeContainer.gameObject.SetActive(isVisible);
            if (!isVisible)
            {
                UpdateContentPositions(0);
            }
        }
        else if (setBadgeBackground != null)
        {
            setBadgeBackground.gameObject.SetActive(isVisible);
        }
    }

    private void CacheEffectBadgeLayout()
    {
        if (nameText != null)
        {
            nameBasePositionY = nameText.rectTransform.anchoredPosition.y;
        }

        if (setBadgeContainer != null)
        {
            LayoutGroup previousLayoutGroup = setBadgeContainer.GetComponent<LayoutGroup>();
            if (previousLayoutGroup != null)
            {
                previousLayoutGroup.enabled = false;
            }

            ContentSizeFitter previousSizeFitter = setBadgeContainer.GetComponent<ContentSizeFitter>();
            if (previousSizeFitter != null)
            {
                previousSizeFitter.enabled = false;
            }
        }

        if (descriptionText != null)
        {
            descriptionBasePosition = descriptionText.rectTransform.anchoredPosition;
            descriptionBaseSize = descriptionText.rectTransform.sizeDelta;
        }
    }

    private float GetAvailableBadgeRowWidth()
    {
        float availableWidth = descriptionBaseSize.x > 0f ? descriptionBaseSize.x : 280f;
        if (rectTransform != null && rectTransform.rect.width > 0f)
        {
            availableWidth = Mathf.Min(availableWidth, Mathf.Max(EffectBadgeMaximumWidth, rectTransform.rect.width - 24f));
        }

        return Mathf.Max(EffectBadgeMaximumWidth, availableWidth);
    }

    private float FitSingleBadge(EffectBadgeView view, float maxBadgeWidth)
    {
        HorizontalLayoutGroup badgeLayout = view.Root.GetComponent<HorizontalLayoutGroup>();
        float horizontalPadding = EffectBadgeMinimumHorizontalPadding * 2f;
        if (badgeLayout != null)
        {
            if (badgeLayout.padding.left < EffectBadgeMinimumHorizontalPadding)
                badgeLayout.padding.left = EffectBadgeMinimumHorizontalPadding;
            if (badgeLayout.padding.right < EffectBadgeMinimumHorizontalPadding)
                badgeLayout.padding.right = EffectBadgeMinimumHorizontalPadding;
            if (badgeLayout.padding.top < EffectBadgeMinimumVerticalPadding)
                badgeLayout.padding.top = EffectBadgeMinimumVerticalPadding;
            if (badgeLayout.padding.bottom < EffectBadgeMinimumVerticalPadding)
                badgeLayout.padding.bottom = EffectBadgeMinimumVerticalPadding;
            horizontalPadding = badgeLayout.padding.horizontal;
            badgeLayout.childControlWidth = true;
            badgeLayout.childForceExpandWidth = true;
        }

        // 언어 전환 후에도 원래 폰트 크기 기준으로 텍스트 너비를 정확히 재측정합니다.
        view.Text.enableWordWrapping = false;
        view.Text.enableAutoSizing = false;
        view.Text.fontSize = view.BaseFontSize;
        view.Text.alignment = TextAlignmentOptions.Center;
        view.Text.ForceMeshUpdate(true, true);

        float preferredTextWidth = view.Text.GetPreferredValues(view.Text.text).x;
        float clampedMaxWidth = Mathf.Max(
            EffectBadgeMinimumWidth,
            Mathf.Floor(maxBadgeWidth / EffectBadgePixelSnap) * EffectBadgePixelSnap);
        float rawWidth = preferredTextWidth + horizontalPadding + EffectBadgeHorizontalBuffer;
        float snappedWidth = Mathf.Ceil(rawWidth / EffectBadgePixelSnap) * EffectBadgePixelSnap;
        float badgeWidth = Mathf.Clamp(snappedWidth, EffectBadgeMinimumWidth, clampedMaxWidth);

        view.RectTransform.sizeDelta = new Vector2(badgeWidth, EffectBadgeHeight);

        if (badgeLayout == null)
        {
            float innerWidth = Mathf.Max(16f, badgeWidth - horizontalPadding);
            view.Text.rectTransform.sizeDelta = new Vector2(innerWidth, view.Text.rectTransform.sizeDelta.y);
        }

        // 최대 폭에 닿는 매우 긴 이름은 배지 안에서만 자동 축소해 배경 밖으로 넘치지 않게 합니다.
        view.Text.enableAutoSizing = true;
        view.Text.fontSizeMax = view.BaseFontSize;
        view.Text.fontSizeMin = Mathf.Min(EffectBadgeMinFontSize, view.BaseFontSize);

        LayoutRebuilder.ForceRebuildLayoutImmediate(view.RectTransform);
        view.Text.ForceMeshUpdate(true, true);
        return badgeWidth;
    }

    private void LayoutEffectBadges(int badgeCount)
    {
        int rowCount = Mathf.CeilToInt(badgeCount / (float)EffectBadgesPerRow);
        float availableRowWidth = GetAvailableBadgeRowWidth();
        float[] badgeWidths = new float[badgeCount];
        float widestRow = 0f;

        for (int row = 0; row < rowCount; row++)
        {
            int firstIndex = row * EffectBadgesPerRow;
            int rowItemCount = Mathf.Min(EffectBadgesPerRow, badgeCount - firstIndex);
            float maxBadgeWidth = rowItemCount == 1
                ? availableRowWidth
                : Mathf.Max(
                    EffectBadgeMinimumWidth,
                    (availableRowWidth - EffectBadgeHorizontalSpacing * (rowItemCount - 1)) / rowItemCount);

            float rowWidth = 0f;
            for (int column = 0; column < rowItemCount; column++)
            {
                int badgeIndex = firstIndex + column;
                badgeWidths[badgeIndex] = FitSingleBadge(effectBadgeViews[badgeIndex], maxBadgeWidth);
                rowWidth += badgeWidths[badgeIndex];
            }
            rowWidth += EffectBadgeHorizontalSpacing * (rowItemCount - 1);
            widestRow = Mathf.Max(widestRow, rowWidth);

            float currentX = -rowWidth * 0.5f;
            for (int column = 0; column < rowItemCount; column++)
            {
                int badgeIndex = firstIndex + column;
                float badgeWidth = badgeWidths[badgeIndex];
                RectTransform badgeRectTransform = effectBadgeViews[badgeIndex].RectTransform;

                badgeRectTransform.anchorMin = new Vector2(0.5f, 1f);
                badgeRectTransform.anchorMax = new Vector2(0.5f, 1f);
                badgeRectTransform.pivot = new Vector2(0.5f, 1f);
                badgeRectTransform.anchoredPosition = new Vector2(
                    Mathf.Round(currentX + badgeWidth * 0.5f),
                    -row * (EffectBadgeHeight + EffectBadgeVerticalSpacing));

                LayoutRebuilder.ForceRebuildLayoutImmediate(badgeRectTransform);
                currentX += badgeWidth + EffectBadgeHorizontalSpacing;
            }
        }

        float containerHeight = rowCount * EffectBadgeHeight +
                                Mathf.Max(0, rowCount - 1) * EffectBadgeVerticalSpacing;
        setBadgeContainer.sizeDelta = new Vector2(widestRow, containerHeight);
    }

    private void UpdateContentPositions(int badgeCount)
    {
        int rowCount = Mathf.Max(1, Mathf.CeilToInt(badgeCount / (float)EffectBadgesPerRow));
        float additionalHeight = (rowCount - 1) *
                                 (EffectBadgeHeight + EffectBadgeVerticalSpacing);

        if (descriptionText != null)
        {
            float targetHeight = Mathf.Max(
                EffectBadgeHeight,
                descriptionBaseSize.y - additionalHeight);
            float reducedHeight = descriptionBaseSize.y - targetHeight;

            descriptionText.rectTransform.sizeDelta = new Vector2(
                descriptionBaseSize.x,
                targetHeight);
            descriptionText.rectTransform.anchoredPosition =
                descriptionBasePosition + Vector2.down * (reducedHeight * 0.5f);
        }
    }

    private sealed class EffectBadgeView
    {
        public GameObject Root { get; }
        public RectTransform RectTransform { get; }
        public Image Background { get; }
        public TextMeshProUGUI Text { get; }
        public float BaseFontSize { get; }

        public EffectBadgeView(GameObject root, Image background, TextMeshProUGUI text)
        {
            Root = root;
            RectTransform = root.transform as RectTransform;
            Background = background;
            Text = text;
            BaseFontSize = text != null && text.fontSize > 0f ? text.fontSize : 20f;
        }
    }

    private readonly struct EffectBadgeData
    {
        public string Label { get; }
        public Color BackgroundColor { get; }
        public Color TextColor { get; }

        public EffectBadgeData(string label, Color backgroundColor, Color textColor)
        {
            Label = label;
            BackgroundColor = backgroundColor;
            TextColor = textColor;
        }
    }
}
}
