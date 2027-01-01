using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Nytherion.Core.Managers;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Relics;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using VContainer;
using VContainer.Unity;
using Nytherion.UI.Components;

namespace Nytherion.UI.RelicBoard
{
    public class RelicGridUI : MonoBehaviour
    {
        private const float PreviewInfluenceAmountFontSize = 30f;
        public const int StorageColumns = RelicWindowLayout.StorageColumns;
        public const int StorageRows = RelicWindowLayout.StorageRows;
        public const int StorageSlotsPerPage = StorageColumns * StorageRows;
        public const float StorageSlotSize = RelicWindowLayout.StorageSlotPx;
        public const float EquippedSlotSize = RelicWindowLayout.BoardCellPx;
        private static readonly Color32 WindowInfluenceUpTextColor = new Color32(0x4F, 0xD0, 0x8A, 0xFF);   // #4FD08A
        private static readonly Color32 WindowInfluenceDownTextColor = new Color32(0xE0, 0x60, 0x5C, 0xFF); // #E0605C
        private const float WindowInfluenceFrameSize = RelicWindowLayout.BoardInfluenceFramePx;

        private RelicManager relicManager;
        private IObjectResolver container;
        private CurrencyDataManager currency;
        private AudioManager uiAudio;
        private RelicTooltip tooltip;

        [Header("유물 분해")]
        [SerializeField] private Button storageDismantleButton;
        [SerializeField] private RelicDismantlePanel dismantlePanel;
        public RelicDismantlePanel DismantlePanel => dismantlePanel;

        [Inject]
        public void BindDismantle(CurrencyDataManager currency, AudioManager audio, RelicTooltip tooltip)
        {
            this.currency = currency;
            uiAudio = audio;
            this.tooltip = tooltip;
        }

        [Header("UI 구성요소")]
        [SerializeField] private GameObject slotCellPrefab;
        public RectTransform gridRoot;
        public RectTransform placedBlocksContainer;
        public RectTransform previewContainer;

        [Header("드래그 블럭 설정")]
        [SerializeField] private GameObject draggableBlockPrefab;
        public Canvas rootCanvas;

        [Header("보관소 설정")]
        [SerializeField] public RectTransform blockStorageParent;
        [SerializeField] public GameObject storageSlotPrefab;
        [Header("보관소 페이지 UI")]
        [SerializeField] private RectTransform paginationRoot;
        [SerializeField] private Button previousPageButton;
        [SerializeField] private Button nextPageButton;
        [SerializeField] private Button storageSortButton;
        [SerializeField] private RelicStorageFilterArt storageFilterArt;
        [SerializeField] private TextMeshProUGUI pageText;

        [Header("유물창 확정 디자인 UI")]
        [SerializeField] private bool useWindowLayout;
        [SerializeField] private RectTransform storagePanelRoot;
        [SerializeField] private RectTransform equippedCountPipsRoot;
        [SerializeField] private Image[] equippedCountPips;
        [SerializeField] private Sprite pipOnSprite;
        [SerializeField] private Sprite pipOffSprite;
        [SerializeField] private Button windowFilterButton;
        [SerializeField] private TextMeshProUGUI windowFilterButtonLabel;
        [SerializeField] private RelicWindowButtonVisual windowFilterButtonVisual;
        [SerializeField] private RectTransform windowFilterBackdrop;
        [SerializeField] private RectTransform windowFilterPanel;
        [SerializeField] private RelicWindowFilterArt windowFilterArt;
        [SerializeField] private RelicWindowButtonVisual dismantleButtonVisual;
        [SerializeField] private RelicWindowButtonVisual sortButtonVisual;
        [SerializeField] private Sprite influenceUpSprite;
        [SerializeField] private Sprite influenceDownSprite;
        [SerializeField] private Sprite influenceSilenceSprite;
        [SerializeField] private Sprite influenceCenterSprite;
        [SerializeField] private TMP_FontAsset windowBoldFont;

        public bool IsWindowMode => useWindowLayout;
        public int CurrentStoragePage => storagePage;
        public int StoragePageCount => storagePageCount;
        public Button PreviousPageButton => previousPageButton;
        public Button NextPageButton => nextPageButton;
        public string PageLabel => pageText != null ? pageText.text : string.Empty;
        public RectTransform StoragePanelRoot => storagePanelRoot;
        public RectTransform EquippedCountPipsRoot => equippedCountPipsRoot;
        internal RelicStorageFilter StorageFilter => storageFilter;

        [Header("장착 유물 수")]
        [Tooltip("현재 장착 유물 수를 표시할 텍스트입니다. 비어 있으면 같은 캔버스의 RelicCountText를 자동으로 찾습니다.")]
        [SerializeField] private TextMeshProUGUI relicCountText;
        private bool relicCountHiddenForDismantle;
        private bool relicCountWasActive;

        [Header("영향 범위 기즈모")]
        [Tooltip("레벨 업 효과를 표시할 프리팹")]
        [SerializeField] private GameObject levelUpGizmoPrefab;
        [Tooltip("레벨 다운 효과를 표시할 프리팹")]
        [SerializeField] private GameObject levelDownGizmoPrefab;
        [Tooltip("비활성화(Silence) 효과를 표시할 프리팹")]
        [SerializeField] private GameObject silenceGizmoPrefab;


        private RelicSlotCell[,] slotCells;
        private RelicSlotCell currentPointerOverCell;
        private readonly List<GameObject> storageSlots = new List<GameObject>();
        private Coroutine refreshRoutine;
        private int storagePage;
        private int storagePageCount = 1;
        private RelicStorageFilter storageFilter;
        private sealed class PreviewGizmo
        {
            public GameObject prefab;
            public GameObject instance;
            public RectTransform rectTransform;
            public Graphic graphic;
            public Color originalColor;
            public TextMeshProUGUI amountLabel;
        }

        private readonly Dictionary<GameObject, Stack<PreviewGizmo>> previewPools =
            new Dictionary<GameObject, Stack<PreviewGizmo>>();
        private readonly List<PreviewGizmo> activePreviewGizmos = new List<PreviewGizmo>();
        private sealed class WindowPreviewTile
        {
            public GameObject instance;
            public RectTransform rectTransform;
            public Image image;
            public TextMeshProUGUI amountLabel;
        }
        private readonly Stack<WindowPreviewTile> windowPreviewPool = new Stack<WindowPreviewTile>();
        private readonly List<WindowPreviewTile> activeWindowPreviews = new List<WindowPreviewTile>();
        public Vector2Int? CurrentGridPos => currentPointerOverCell?.GridPosition;

        private int rows;
        private int columns;
        private bool isLocalizationSubscribed;

        [Inject]
        public void Construct(RelicManager relicManager, IObjectResolver container)
        {
            this.relicManager = relicManager;
            this.container = container;
            if (isActiveAndEnabled)
            {
                relicManager.OnRelicStateChanged -= HandleRelicStateChanged;
                relicManager.OnRelicStateChanged += HandleRelicStateChanged;
            }
        }

        public IEnumerator Initialize()
        {

            if (relicManager == null)
            {
                Debug.LogError("[RelicGridUI] RelicManager를 찾을 수 없어 UI를 초기화할 수 없습니다.");
                yield break;
            }

            this.rows = relicManager.GridRows;
            this.columns = relicManager.GridColumns;

            if (slotCells == null) InitializeGridCells();
            InitializeStorageSlots();
            if (dismantlePanel != null && currency != null)
            {
                dismantlePanel.Initialize(relicManager, currency, this, uiAudio, tooltip);
                storageDismantleButton.onClick.RemoveListener(dismantlePanel.Toggle);
                storageDismantleButton.onClick.AddListener(dismantlePanel.Toggle);
            }
            HandleRelicStateChanged();
            yield return null;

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
            if (relicManager != null)
            {
                relicManager.OnRelicStateChanged -= HandleRelicStateChanged;
                relicManager.OnRelicStateChanged += HandleRelicStateChanged;
                HandleRelicStateChanged();
            }
            storageFilter?.OnLanguageChanged();
        }

        private void OnDisable()
        {
            LocalizationText.LanguageChanged -= HandleLanguageChanged;
            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= HandleLocaleChanged;
                isLocalizationSubscribed = false;
            }
            storageFilter?.Close();
            CancelActiveDrag();
            CloseDismantle();
            if (refreshRoutine != null) StopCoroutine(refreshRoutine);
            refreshRoutine = null;
            ClearPreview();
            if (relicManager != null)
            {
                relicManager.OnRelicStateChanged -= HandleRelicStateChanged;
            }
        }

        private void HandleLocaleChanged(Locale _) => HandleLanguageChanged();

        public void HandleLanguageChanged()
        {
            storageFilter?.OnLanguageChanged();
        }

        private void HandleRelicStateChanged()
        {
            if (gameObject.activeInHierarchy && relicManager != null && slotCells != null && refreshRoutine == null)
            {
                refreshRoutine = StartCoroutine(RefreshAllUICoroutine());
            }
        }

        /// <summary>다음 프레임에 장착판과 보관함을 다시 그린다.</summary>
        public void RequestRefresh() => HandleRelicStateChanged();

        private IEnumerator RefreshAllUICoroutine()
        {
            // 같은 프레임의 장착·회전·레벨 이벤트를 하나의 갱신으로 합친다.
            yield return null;
            RefreshAllUISync();
            refreshRoutine = null;
        }

        public void RefreshAllUISync()
        {
            if (relicManager == null || slotCells == null) return;

            // 첫 프레임 레이아웃 계산 전에도 칸 중심 좌표를 정확히 읽도록 먼저 갱신한다.
            if (gridRoot != null) LayoutRebuilder.ForceRebuildLayoutImmediate(gridRoot);

            ClearAllVisuals();

            List<RelicBlock> storageBlocks = relicManager.GetStorageBlocks().Where(IsStorageVisible).ToList();
            storageFilter?.UpdateCaption();
            storagePageCount = Mathf.Max(1, Mathf.CeilToInt(storageBlocks.Count / (float)StorageSlotsPerPage));
            storagePage = Mathf.Clamp(storagePage, 0, storagePageCount - 1);

            int firstIndex = storagePage * StorageSlotsPerPage;
            for (int i = 0; i < StorageSlotsPerPage && i < storageSlots.Count && firstIndex + i < storageBlocks.Count; i++)
            {
                RelicBlock block = storageBlocks[firstIndex + i];
                if (!relicManager.IsBeingDragged(block)) CreateBlockInStorage(block, storageSlots[i]);
            }

            var placedBlocks = relicManager.GetPlacedBlocks();

            foreach (KeyValuePair<string, Vector2Int> pair in placedBlocks)
            {
                RelicBlock block = relicManager.GetBlockByID(pair.Key);
                if (block != null)
                {
                    CreateBlockOnGrid(block, pair.Value);
                }
                else
                {
                    Debug.LogWarning($"[RelicGridUI] ID {pair.Key}에 해당하는 블록을 찾을 수 없습니다.");
                }
            }

            UpdateRelicCountText();
            UpdatePagination();
            if (storageSortButton != null)
            {
                storageSortButton.interactable = storageBlocks.Count > 1;
                sortButtonVisual?.Refresh();
            }
        }

        private void UpdateRelicCountText()
        {
            if (relicManager == null) return;

            if (equippedCountPips != null && equippedCountPips.Length > 0)
            {
                int equipped = relicManager.EquippedRelicCount;
                for (int i = 0; i < equippedCountPips.Length; i++)
                {
                    Image pip = equippedCountPips[i];
                    if (pip == null) continue;
                    pip.sprite = i < equipped ? pipOnSprite : pipOffSprite;
                    pip.type = Image.Type.Simple;
                    pip.preserveAspect = true;
                    pip.color = Color.white;
                }
            }

            ResolveRelicCountText();
            if (relicCountText == null) return;

            relicCountText.text = $"{relicManager.EquippedRelicCount}/{RelicManager.MaxEquippedRelics}";
        }

        private void ResolveRelicCountText()
        {
            if (relicCountText != null) return;

            Canvas searchCanvas = rootCanvas != null ? rootCanvas.rootCanvas : GetComponentInParent<Canvas>(true);
            if (searchCanvas == null) return;

            foreach (TextMeshProUGUI text in searchCanvas.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text.gameObject.name == "RelicCountText")
                {
                    relicCountText = text;
                    return;
                }
            }
        }

        public void SetRelicCountHiddenForDismantle(bool hidden)
        {
            dismantleButtonVisual?.SetOpen(hidden);
            if (relicCountHiddenForDismantle == hidden) return;

            if (equippedCountPipsRoot != null)
            {
                if (hidden) relicCountWasActive = equippedCountPipsRoot.gameObject.activeSelf;
                relicCountHiddenForDismantle = hidden;
                equippedCountPipsRoot.gameObject.SetActive(hidden ? false : relicCountWasActive);
                return;
            }

            ResolveRelicCountText();
            if (relicCountText == null) return;

            if (hidden) relicCountWasActive = relicCountText.gameObject.activeSelf;
            relicCountHiddenForDismantle = hidden;
            relicCountText.gameObject.SetActive(hidden ? false : relicCountWasActive);
        }

        private void InitializeGridCells()
        {
            RetireChildren(gridRoot);
            GridLayoutGroup layout = gridRoot.GetComponent<GridLayoutGroup>();
            if (layout != null && !useWindowLayout) layout.cellSize = Vector2.one * EquippedSlotSize;

            slotCells = new RelicSlotCell[rows, columns];

            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    GameObject cellGO = Instantiate(slotCellPrefab, gridRoot);
                    RelicSlotCell cell = cellGO.GetComponent<RelicSlotCell>();
                    if (cell == null)
                    {
                        Debug.LogError($"RelicSlotCell component not found on prefab for cell at ({x}, {y}).");
                        continue;
                    }
                    cell.Initialize(new Vector2Int(x, y));
                    if (useWindowLayout)
                    {
                        cell.GetComponent<RelicSlotVisual>()?.SetRarity(null);
                    }
                    else
                    {
                        Image equippedSlotFrame = cell.BackgroundImage;
                        PixelPerfectSlotFrame.Apply(equippedSlotFrame);
                    }
                    cell.OnCellPointerEnter += OnCellPointerEnter;
                    cell.OnCellPointerExit += OnCellPointerExit;
                    slotCells[y, x] = cell;
                }
            }
        }

        private void ClearAllVisuals()
        {
            RetireChildren(placedBlocksContainer);
            foreach (RelicSlotCell cell in slotCells)
            {
                if (cell == null) continue;
                cell.ClearCell();
                if (useWindowLayout) cell.GetComponent<RelicSlotVisual>()?.SetRarity(null);
            }
            foreach (GameObject slot in storageSlots)
            {
                slot.GetComponent<RelicSlotVisual>()?.SetRarity(null);
                foreach (RelicBlockDraggable draggable in slot.GetComponentsInChildren<RelicBlockDraggable>())
                    RetireVisual(draggable.gameObject);
                Image icon = slot.transform.Find("Icon")?.GetComponent<Image>();
                if (icon != null)
                {
                    icon.enabled = false;
                    icon.sprite = null;
                }
            }
            ClearPreview();
        }

        // 에디터에서는 즉시 삭제되어 순서가 당겨지므로 뒤에서부터 지운다.
        private static void RetireChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) RetireVisual(parent.GetChild(i).gameObject);
        }

        private static void RetireVisual(GameObject visual)
        {
            visual.GetComponent<RelicBlockDraggable>()?.NotifyRetired();
            visual.SetActive(false);
#if UNITY_EDITOR
            if (!Application.isPlaying) { DestroyImmediate(visual); return; }
#endif
            Destroy(visual);
        }

        private void InitializeStorageSlots()
        {
            if (storageSlots.Count == StorageSlotsPerPage) return;
            RetireChildren(blockStorageParent);
            storageSlots.Clear();
            if (!useWindowLayout) ConfigureStorageLayout(blockStorageParent);
            for (int i = 0; i < StorageSlotsPerPage; i++)
            {
                GameObject slot = Instantiate(storageSlotPrefab, blockStorageParent);
                slot.name = $"StorageSlot_{i + 1}";
                storageSlots.Add(slot);
                if (useWindowLayout)
                {
                    slot.GetComponent<RelicSlotVisual>()?.SetRarity(null);
                }
                else
                {
                    Image frame = slot.GetComponent<Image>();
                    PixelPerfectSlotFrame.Apply(frame);
                }
            }
            InitializePagination();
        }

        public static void ConfigureStorageLayout(RectTransform storageRoot)
        {
            GridLayoutGroup layout = storageRoot.GetComponent<GridLayoutGroup>();
            if (layout != null)
            {
                layout.cellSize = Vector2.one * StorageSlotSize;
                layout.spacing = Vector2.one * 5f;
                layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                layout.constraintCount = StorageColumns;
            }
            // 늘어나는 앵커와 고정 슬롯 크기가 충돌하지 않도록 상단 중앙을 기준으로 맞춘다.
            if (storageRoot.anchorMin != storageRoot.anchorMax)
            {
                storageRoot.anchorMin = storageRoot.anchorMax = new Vector2(0.5f, 1f);
                storageRoot.pivot = new Vector2(0.5f, 1f);
                storageRoot.anchoredPosition = Vector2.zero;
            }
            Vector2 spacing = layout != null ? layout.spacing : Vector2.one * 5f;
            float width = StorageSlotSize * StorageColumns + spacing.x * (StorageColumns - 1) +
                (layout != null ? layout.padding.horizontal : 0);
            float height = StorageSlotSize * StorageRows + spacing.y * (StorageRows - 1) +
                (layout != null ? layout.padding.vertical : 0);
            storageRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            storageRoot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        private void CreateBlockInStorage(RelicBlock blockData, GameObject slotObj, bool isDismantleStaged = false)
        {
            slotObj.GetComponent<RelicSlotVisual>()?.SetRarity(blockData.SourceData.rarity);
            try
            {
                GameObject blockObj = container.Instantiate(draggableBlockPrefab, slotObj.transform);

                RelicBlockDraggable draggable = blockObj.GetComponent<RelicBlockDraggable>();

                if (draggable != null)
                {
                    draggable.isPlaced = false;
                    draggable.isDismantleStaged = isDismantleStaged;
                    draggable.blockData = blockData;
                    draggable.BindStorageIcon(slotObj.transform.Find("Icon")?.GetComponent<Image>());
                    RectTransform blockRect = blockObj.GetComponent<RectTransform>();
                    blockRect.anchoredPosition = Vector2.zero;
                    blockRect.localScale = Vector3.one;
                    blockRect.sizeDelta = Vector2.one * (isDismantleStaged ? 128f : StorageSlotSize);
                    draggable.BuildVisualFromShape();
                    RelicSlotHoverRelay hoverRelay = slotObj.GetComponent<RelicSlotHoverRelay>();
                    if (hoverRelay != null && hoverRelay.IsHovered)
                    {
                        draggable.NotifyHovered();
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[RelicGridUI] 블록 생성 중 오류 발생: {e.Message}\n{e.StackTrace}");
            }
        }

        public GameObject CreateDismantleSlot(RelicBlock block, Transform parent)
        {
            GameObject slot = Instantiate(storageSlotPrefab, parent);
            if (!useWindowLayout) PixelPerfectSlotFrame.Apply(slot.GetComponent<Image>());
            CreateBlockInStorage(block, slot, true);
            RelicBlockDraggable draggable = slot.GetComponentInChildren<RelicBlockDraggable>();
            if (draggable != null)
            {
                GridLayoutGroup layout = parent.GetComponent<GridLayoutGroup>();
                if (layout != null) ((RectTransform)draggable.transform).sizeDelta = layout.cellSize;
            }
            return slot;
        }

        /// <summary>재사용 분해 슬롯에 유물을 바인딩하거나 빈 칸으로 초기화한다.</summary>
        public void BindReusableDismantleSlot(GameObject slotObj, RelicBlock block, float slotSize)
        {
            if (slotObj == null) return;
            RelicSlotVisual visual = slotObj.GetComponent<RelicSlotVisual>();
            Image icon = slotObj.transform.Find("Icon")?.GetComponent<Image>();
            RelicBlockDraggable draggable = slotObj.GetComponentInChildren<RelicBlockDraggable>(true);

            if (block == null || block.SourceData == null)
            {
                visual?.SetRarity(null);
                if (icon != null)
                {
                    icon.enabled = false;
                    icon.sprite = null;
                }
                if (draggable != null)
                {
                    draggable.blockData = null;
                    draggable.gameObject.SetActive(false);
                }
                return;
            }

            visual?.SetRarity(block.SourceData.rarity);
            if (draggable == null)
            {
                GameObject blockObj = container != null
                    ? container.Instantiate(draggableBlockPrefab, slotObj.transform)
                    : Instantiate(draggableBlockPrefab, slotObj.transform);
                draggable = blockObj.GetComponent<RelicBlockDraggable>();
            }

            if (draggable != null)
            {
                draggable.gameObject.SetActive(true);
                draggable.isPlaced = false;
                draggable.isDismantleStaged = true;
                draggable.blockData = block;
                draggable.BindStorageIcon(icon);
                RectTransform blockRect = draggable.GetComponent<RectTransform>();
                blockRect.anchorMin = blockRect.anchorMax = new Vector2(0.5f, 0.5f);
                blockRect.anchoredPosition = Vector2.zero;
                blockRect.localScale = Vector3.one;
                blockRect.sizeDelta = Vector2.one * slotSize;
                draggable.BuildVisualFromShape();
                RelicSlotHoverRelay hoverRelay = slotObj.GetComponent<RelicSlotHoverRelay>();
                if (hoverRelay != null && hoverRelay.IsHovered)
                {
                    draggable.NotifyHovered();
                }
            }
        }

        public void CloseDismantle() => dismantlePanel?.Close();
        public void CloseStorageFilter() => storageFilter?.Close();
        public void ToggleStorageFilter() => storageFilter?.Toggle();
        public bool IsStorageFilterOpen => storageFilter != null && storageFilter.IsOpen;
        public void SelectStorageFilterSetForTest(RelicSetBonusData set) => storageFilter?.SelectSetForTest(set);
        public void SelectStorageFilterKeywordForTest(RelicKeyword keyword) => storageFilter?.SelectKeywordForTest(keyword);
        public RelicKeyword SelectedStorageFilterKeyword => storageFilter != null ? storageFilter.SelectedKeyword : RelicKeyword.None;
        public RelicSetBonusData SelectedStorageFilterSet => storageFilter != null ? storageFilter.SelectedSet : null;
        public RelicFilterTab ActiveStorageFilterTab => storageFilter != null ? storageFilter.ActiveTab : RelicFilterTab.Set;
        public void SwitchStorageFilterTabForTest(RelicFilterTab tab) => storageFilter?.SwitchTab(tab);
        public void ScrollStorageFilterForTest(int delta) => storageFilter?.ScrollWindowRows(delta);
        public int StorageFilterScrollRow => storageFilter != null ? storageFilter.ScrollRow : 0;
        public int StorageFilterMaxScrollRow => storageFilter != null ? storageFilter.MaxScrollRow : 0;

        private void CreateBlockOnGrid(RelicBlock blockData, Vector2Int position)
        {
            if (useWindowLayout && slotCells != null &&
                position.y >= 0 && position.y < rows && position.x >= 0 && position.x < columns)
            {
                slotCells[position.y, position.x]?.GetComponent<RelicSlotVisual>()?.SetRarity(blockData.SourceData.rarity);
            }

            GameObject blockObj = container.Instantiate(draggableBlockPrefab, placedBlocksContainer);
            RelicBlockDraggable draggable = blockObj.GetComponent<RelicBlockDraggable>();

            draggable.isPlaced = true;
            draggable.gridPosition = position;
            draggable.blockData = blockData;
            draggable.BuildVisualFromShape();

            draggable.GetComponent<RectTransform>().sizeDelta = Vector2.one * EquippedSlotSize;
            draggable.GetComponent<RectTransform>().anchoredPosition = GetLocalPositionFromGridCell(position);
        }

        public void CancelActiveDrag()
        {
            if (rootCanvas == null) return;
            foreach (RelicBlockDraggable draggable in rootCanvas.rootCanvas.GetComponentsInChildren<RelicBlockDraggable>(true))
                draggable.CancelDrag();
        }

        public void ChangeStoragePage(int direction)
        {
            SetStoragePage(storagePage + direction);
        }

        public void SetStoragePage(int pageIndex)
        {
            int nextPage = Mathf.Clamp(pageIndex, 0, Mathf.Max(0, storagePageCount - 1));
            if (nextPage == storagePage) return;
            storagePage = nextPage;
            HandleRelicStateChanged();
        }

        public void SortStorage()
        {
            if (relicManager == null || !relicManager.SortStorageBlocks()) return;

            storagePage = 0;
            HandleRelicStateChanged();
        }

        private void InitializePagination()
        {
            if (useWindowLayout)
            {
                if (storageSortButton != null)
                {
                    storageSortButton.onClick.RemoveListener(SortStorage);
                    storageSortButton.onClick.AddListener(SortStorage);
                }

                BindPageButtons();

                if (storagePanelRoot != null)
                {
                    RelicWindowScrollRelay relay = storagePanelRoot.GetComponent<RelicWindowScrollRelay>();
                    if (relay == null) relay = storagePanelRoot.gameObject.AddComponent<RelicWindowScrollRelay>();
                    relay.Bind(ChangeStoragePage);
                }

                if (storageFilter == null && windowFilterButton != null && windowFilterPanel != null && windowFilterBackdrop != null)
                {
                    storageFilter = new RelicStorageFilter(
                        windowFilterButton,
                        windowFilterButtonLabel,
                        windowFilterButtonVisual,
                        windowFilterBackdrop,
                        windowFilterPanel,
                        windowFilterArt,
                        windowBoldFont,
                        relicManager,
                        OnFilterChanged);
                }
                return;
            }

            if (paginationRoot == null || previousPageButton == null || nextPageButton == null ||
                storageSortButton == null || pageText == null)
            {
                Debug.LogError("[RelicGridUI] 하이라키의 보관소 페이지 UI를 Inspector에 연결해 주세요.", this);
                return;
            }

            BindPageButtons();
            storageSortButton.onClick.RemoveListener(SortStorage);
            storageSortButton.onClick.AddListener(SortStorage);
            storageFilter ??= new RelicStorageFilter(paginationRoot, pageText.font, storageFilterArt, relicManager, OnFilterChanged);
        }

        private void BindPageButtons()
        {
            if (previousPageButton != null)
            {
                previousPageButton.onClick.RemoveListener(ShowPreviousStoragePage);
                previousPageButton.onClick.AddListener(ShowPreviousStoragePage);
            }
            if (nextPageButton != null)
            {
                nextPageButton.onClick.RemoveListener(ShowNextStoragePage);
                nextPageButton.onClick.AddListener(ShowNextStoragePage);
            }
        }

        public bool IsStorageVisible(RelicBlock block)
        {
            return block?.SourceData != null && block.SourceData.IsRuntimeAvailable &&
                   !relicManager.IsStagedForDismantle(block) &&
                   (storageFilter == null || storageFilter.Matches(block.SourceData));
        }

        private void OnFilterChanged()
        {
            storagePage = 0;
            tooltip?.Hide();
            HandleRelicStateChanged();
            dismantlePanel?.Refresh();
        }

        private void ShowPreviousStoragePage() => ChangeStoragePage(-1);
        private void ShowNextStoragePage() => ChangeStoragePage(1);

        private void UpdatePagination()
        {
            if (useWindowLayout)
            {
                // 한 쪽뿐이어도 쪽 표시는 그대로 두고, 못 넘기는 화살표만 흐리게 한다.
                RelicWindowTextUtility.SetPagerState(previousPageButton, nextPageButton, pageText, storagePage, storagePageCount);
                return;
            }

            if (paginationRoot == null || previousPageButton == null || nextPageButton == null ||
                pageText == null) return;
            // 정렬 버튼은 보관함이 한 페이지일 때도 표시한다.
            previousPageButton.gameObject.SetActive(storagePageCount > 1);
            nextPageButton.gameObject.SetActive(storagePageCount > 1);
            pageText.gameObject.SetActive(storagePageCount > 1);
            previousPageButton.interactable = storagePage > 0;
            nextPageButton.interactable = storagePage + 1 < storagePageCount;
            pageText.text = $"{storagePage + 1}/{storagePageCount}";
        }

        public void OnCellPointerEnter(RelicSlotCell cell) => currentPointerOverCell = cell;
        public void OnCellPointerExit(RelicSlotCell cell) { if (currentPointerOverCell == cell) currentPointerOverCell = null; }

        public void GetDropTarget(PointerEventData eventData, out Vector2Int? gridPosition, out int? storageIndex)
        {
            gridPosition = null;
            storageIndex = null;
            GameObject target = eventData.pointerCurrentRaycast.gameObject;
            if (target == null) return;

            for (int i = 0; i < storageSlots.Count; i++)
            {
                if (target.transform.IsChildOf(storageSlots[i].transform))
                {
                    List<RelicBlock> blocks = relicManager.GetStorageBlocks().ToList();
                    List<RelicBlock> visibleBlocks = blocks.Where(IsStorageVisible).ToList();
                    int visibleIndex = storagePage * StorageSlotsPerPage + i;
                    storageIndex = visibleIndex < visibleBlocks.Count
                        ? blocks.IndexOf(visibleBlocks[visibleIndex]) : blocks.Count;
                    return;
                }
            }

            RelicSlotCell cell = target.GetComponentInParent<RelicSlotCell>();
            if (cell != null && cell.transform.IsChildOf(gridRoot))
            {
                gridPosition = cell.GridPosition;
                return;
            }

            RelicBlockDraggable blockUI = target.GetComponentInParent<RelicBlockDraggable>();
            if (blockUI != null && blockUI.isPlaced && blockUI.transform.IsChildOf(placedBlocksContainer))
                gridPosition = blockUI.gridPosition;
        }

        public void ShowPlacementPreview(RelicBlock block, Vector2Int? gridPos)
        {
            ClearPreview();

            if (block == null || !gridPos.HasValue || slotCells == null || previewContainer == null) return;

            Vector2Int pos = gridPos.Value;
            if (useWindowLayout && influenceCenterSprite != null)
            {
                foreach (var zone in block.GetRotatedInfluenceZones())
                {
                    int targetRow = pos.y - zone.offset.y;
                    int targetCol = pos.x + zone.offset.x;
                    if (targetRow < 0 || targetRow >= rows || targetCol < 0 || targetCol >= columns) continue;

                    Sprite sprite = null;
                    string label = null;
                    Color32 labelColor = Color.white;
                    if (zone.type == InfluenceType.LevelUp)
                    {
                        sprite = influenceUpSprite;
                        label = $"+{zone.GetLevelAmount()}";
                        labelColor = WindowInfluenceUpTextColor;
                    }
                    else if (zone.type == InfluenceType.LevelDown)
                    {
                        sprite = influenceDownSprite;
                        label = $"-{zone.GetLevelAmount()}";
                        labelColor = WindowInfluenceDownTextColor;
                    }
                    else if (zone.type == InfluenceType.Silence)
                    {
                        sprite = influenceSilenceSprite;
                    }

                    if (sprite != null)
                    {
                        ShowWindowPreviewTile(targetRow, targetCol, sprite, label, labelColor);
                    }
                }

                // 가운데 칸(Influence_Center)은 이웃 1도트 겹침보다 항상 맨 위에 그린다.
                if (pos.y >= 0 && pos.y < rows && pos.x >= 0 && pos.x < columns)
                {
                    ShowWindowPreviewTile(pos.y, pos.x, influenceCenterSprite, null, Color.white);
                }
                return;
            }

            foreach (var zone in block.GetRotatedInfluenceZones())
            {
                int targetRow = pos.y - zone.offset.y;
                int targetCol = pos.x + zone.offset.x;

                if (targetRow >= 0 && targetRow < rows && targetCol >= 0 && targetCol < columns)
                {
                    GameObject prefabToUse = null;
                    bool isSilence = false;

                    if (zone.type == InfluenceType.LevelUp) prefabToUse = levelUpGizmoPrefab;
                    else if (zone.type == InfluenceType.LevelDown) prefabToUse = levelDownGizmoPrefab;
                    else if (zone.type == InfluenceType.Silence)
                    {
                        prefabToUse = silenceGizmoPrefab != null ? silenceGizmoPrefab : levelDownGizmoPrefab;
                        isSilence = true;
                    }

                    if (prefabToUse != null)
                    {
                        RectTransform targetCellRect = slotCells[targetRow, targetCol].GetComponent<RectTransform>();
                        PreviewGizmo preview = GetPreviewGizmo(prefabToUse);
                        GameObject gizmo = preview.instance;
                        RectTransform gizmoRect = preview.rectTransform;
                        gizmoRect.anchoredPosition = GetAnchoredPositionInContainer(previewContainer, targetCellRect);

                        Graphic graphic = preview.graphic;
                        if (graphic != null)
                        {
                            Color color;
                            if (isSilence && silenceGizmoPrefab == null) color = new Color(0.5f, 0, 0.5f);
                            else color = preview.originalColor;

                            color.a = 0.5f;
                            graphic.color = color;
                        }

                        UpdatePreviewInfluenceAmountText(preview, zone);
                        gizmo.SetActive(true);
                    }
                }
            }
        }

        private PreviewGizmo GetPreviewGizmo(GameObject prefab)
        {
            if (!previewPools.TryGetValue(prefab, out Stack<PreviewGizmo> pool))
            {
                pool = new Stack<PreviewGizmo>();
                previewPools.Add(prefab, pool);
            }

            PreviewGizmo preview;
            if (pool.Count > 0)
            {
                preview = pool.Pop();
            }
            else
            {
                GameObject instance = Instantiate(prefab, previewContainer);
                Graphic graphic = instance.GetComponent<Graphic>();
                preview = new PreviewGizmo
                {
                    prefab = prefab,
                    instance = instance,
                    rectTransform = instance.GetComponent<RectTransform>(),
                    graphic = graphic,
                    originalColor = graphic != null ? graphic.color : Color.white
                };
                instance.SetActive(false);
            }

            activePreviewGizmos.Add(preview);
            return preview;
        }

        private static void UpdatePreviewInfluenceAmountText(PreviewGizmo preview, InfluenceZone zone)
        {
            string amountText = GetInfluenceAmountText(zone);
            if (string.IsNullOrEmpty(amountText))
            {
                if (preview.amountLabel != null) preview.amountLabel.gameObject.SetActive(false);
                return;
            }

            if (preview.amountLabel != null)
            {
                preview.amountLabel.text = amountText;
                preview.amountLabel.gameObject.SetActive(true);
                return;
            }

            GameObject textObject = new GameObject("InfluenceAmount", typeof(RectTransform), typeof(CanvasRenderer));
            textObject.transform.SetParent(preview.instance.transform, false);

            RectTransform textTransform = textObject.GetComponent<RectTransform>();
            textTransform.anchorMin = new Vector2(0.5f, 0.5f);
            textTransform.anchorMax = new Vector2(0.5f, 0.5f);
            textTransform.sizeDelta = new Vector2(90f, 90f);
            textTransform.anchoredPosition = Vector2.zero;

            TextMeshProUGUI label = textObject.AddComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = PreviewInfluenceAmountFontSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            label.enableWordWrapping = false;
            label.text = amountText;
            preview.amountLabel = label;
        }

        private static string GetInfluenceAmountText(InfluenceZone zone)
        {
            if (zone.type == InfluenceType.LevelUp)
            {
                return $"+{zone.GetLevelAmount()}";
            }

            if (zone.type == InfluenceType.LevelDown)
            {
                return $"-{zone.GetLevelAmount()}";
            }

            return null;
        }

        public void ClearPreview()
        {
            foreach (PreviewGizmo preview in activePreviewGizmos)
            {
                if (preview.instance == null) continue;
                preview.instance.SetActive(false);
                previewPools[preview.prefab].Push(preview);
            }
            activePreviewGizmos.Clear();

            for (int i = 0; i < activeWindowPreviews.Count; i++)
            {
                WindowPreviewTile tile = activeWindowPreviews[i];
                if (tile.instance == null) continue;
                tile.instance.SetActive(false);
                windowPreviewPool.Push(tile);
            }
            activeWindowPreviews.Clear();
        }

        private void ShowWindowPreviewTile(int row, int col, Sprite sprite, string amountText, Color32 textColor)
        {
            WindowPreviewTile tile = windowPreviewPool.Count > 0 ? windowPreviewPool.Pop() : CreateWindowPreviewTile();
            RectTransform targetCellRect = slotCells[row, col].GetComponent<RectTransform>();
            tile.rectTransform.anchoredPosition = GetAnchoredPositionInContainer(previewContainer, targetCellRect);
            tile.image.sprite = sprite;
            tile.image.type = Image.Type.Simple;
            tile.image.preserveAspect = true;
            tile.image.color = Color.white;

            bool hasText = !string.IsNullOrEmpty(amountText);
            tile.amountLabel.gameObject.SetActive(hasText);
            if (hasText)
            {
                tile.amountLabel.text = amountText;
                tile.amountLabel.color = textColor;
            }

            tile.rectTransform.SetAsLastSibling();
            tile.instance.SetActive(true);
            activeWindowPreviews.Add(tile);
        }

        private WindowPreviewTile CreateWindowPreviewTile()
        {
            GameObject go = new GameObject("InfluenceFrame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = previewContainer.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(previewContainer, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(WindowInfluenceFrameSize, WindowInfluenceFrameSize);

            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;

            GameObject textObj = new GameObject("Amount", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObj.layer = go.layer;
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.SetParent(rt, false);
            // 24x24 프레임은 22x22 칸보다 사방 1도트 바깥이므로 칸 기준 (17, 4.5) = 프레임 기준 (18, 5.5)
            textRt.anchorMin = textRt.anchorMax = new Vector2(0f, 1f);
            textRt.pivot = new Vector2(0.5f, 0.5f);
            textRt.anchoredPosition = new Vector2(
                RelicWindowLayout.Dots(RelicWindowLayout.BoardInfluenceAmountOffsetXDots),
                -RelicWindowLayout.Dots(RelicWindowLayout.BoardInfluenceAmountOffsetYDots));
            textRt.sizeDelta = new Vector2(60f, 32f);

            TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
            tmp.font = windowBoldFont != null ? windowBoldFont : TMP_Settings.defaultFontAsset;
            tmp.fontSize = RelicWindowTextUtility.SmallFontSize;
            tmp.fontStyle = FontStyles.Normal;
            tmp.enableAutoSizing = false;
            tmp.enableWordWrapping = false;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            go.SetActive(false);
            return new WindowPreviewTile
            {
                instance = go,
                rectTransform = rt,
                image = img,
                amountLabel = tmp
            };
        }

        public Vector2 GetLocalPositionFromGridCell(Vector2Int gridPos)
        {
            if (slotCells == null || gridPos.y < 0 || gridPos.y >= rows || gridPos.x < 0 || gridPos.x >= columns) return Vector2.zero;

            RectTransform targetCellRect = slotCells[gridPos.y, gridPos.x].GetComponent<RectTransform>();
            return GetAnchoredPositionInContainer(placedBlocksContainer, targetCellRect);
        }

        /// <summary>컨테이너 피벗과 무관하게 (0.5, 0.5) 앵커 자식이 대상 칸 정중앙에 오도록 anchoredPosition을 계산한다.</summary>
        private static Vector2 GetAnchoredPositionInContainer(RectTransform container, RectTransform targetCellRect)
        {
            if (container == null || targetCellRect == null) return Vector2.zero;
            Vector3 cellWorldCenter = targetCellRect.TransformPoint(targetCellRect.rect.center);
            Vector2 localInContainer = container.InverseTransformPoint(cellWorldCenter);
            return localInContainer - container.rect.center;
        }

        public RelicSlotCell GetSlotCell(int row, int col)
        {
            if (slotCells == null || row < 0 || row >= rows || col < 0 || col >= columns) return null;
            return slotCells[row, col];
        }

        public IReadOnlyList<GameObject> GetStorageSlotObjects() => storageSlots;
    }
}
