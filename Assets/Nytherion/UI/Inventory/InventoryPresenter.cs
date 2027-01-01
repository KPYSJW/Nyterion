using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Nytherion.UI.Components;
using Nytherion.Core.Managers;
using Nytherion.Core.Interfaces;
using Nytherion.UI.Inventory;
using VContainer;

namespace Nytherion.UI.Presenters
{
    public class InventoryPresenter : MonoBehaviour
    {
        [Header("UI Settings")]
        [SerializeField] private Color storageBackgroundColor = new Color(0.055f, 0.045f, 0.07f, 0.88f);
        [SerializeField] private Sprite storageBackgroundSprite;
        private const int StorageColumns = 5;
        private const int SlotsPerPage = InventoryDataManager.SlotsPerPage;
        private const float StorageSlotSize = 108.8f;
        private const float StorageSlotSpacing = 10f;
        private const float StorageGridSize = StorageSlotSize * StorageColumns + StorageSlotSpacing * (StorageColumns - 1);
        private const float StorageBackgroundSize = 700f;
        private const float StoragePadding = (StorageBackgroundSize - StorageGridSize) * 0.5f;
        private int storagePage;
        private Button previousPageButton;
        private Button nextPageButton;
        private TMP_Text pageText;
        private ScrollRect storageScroll;
        private RectTransform storageBackgroundRect;
        private Sprite roundedBackground;
        private Texture2D roundedTexture;
        private Transform slotParent;

        private GameObject slotPrefab;

        private List<InventorySlotUI> slotPool = new List<InventorySlotUI>();
        private InventoryDataManager inventoryDataManager;
        private InventoryWindowController windowController;
        private bool isInitialized = false;
        public bool IsInitialized => isInitialized;
        private IObjectResolver container;
        private ObjectPoolManager objectPoolManager;

        [Inject]
        public void Construct(IObjectResolver container, GameSceneUIRefs gameSceneuiRefs, ObjectPoolManager objectPoolManager)
        {
            this.container = container;
            this.objectPoolManager = objectPoolManager;
            this.slotParent = gameSceneuiRefs.InventorySlotParent;
            this.slotPrefab = gameSceneuiRefs.InventorySlotPrefab;
            previousPageButton = gameSceneuiRefs.InventoryPreviousPageButton;
            nextPageButton = gameSceneuiRefs.InventoryNextPageButton;
            pageText = gameSceneuiRefs.InventoryPageText;
            windowController = gameSceneuiRefs.InventoryWindowController;
        }

        private InventoryDataManager GetInventoryDataManager()
        {
            if (inventoryDataManager == null && container != null)
            {
                try
                {
                    inventoryDataManager = container.Resolve<InventoryDataManager>();
                }
                catch (VContainerException e)
                {
                    Debug.LogError($"[InventoryPresenter] Failed to resolve InventoryDataManager: {e.Message}");
                    return null;
                }
            }
            return inventoryDataManager;
        }

        public void Initialize()
        {
            InventoryDataManager manager = GetInventoryDataManager();
            if (manager == null || isInitialized || slotParent == null)
            {
                if (slotParent == null) Debug.LogError("[InventoryPresenter] slotParent가 null입니다. GameSceneUIRefs를 확인하세요.");
                return;
            }

            if (windowController == null)
            {
                ApplyStorageBackground();
            }
            else if (windowController.StorageScrollRelay != null)
            {
                windowController.StorageScrollRelay.Bind(ChangeStoragePage);
            }
            BindPagination();

            // 프리팹이 없는 수동 테스트 UI는 배치된 슬롯을 그대로 사용한다.
            if (slotPrefab == null)
            {
                slotPool = new List<InventorySlotUI>(slotParent.GetComponentsInChildren<InventorySlotUI>(true));
                for (int i = 0; i < slotPool.Count; i++) slotPool[i].Initialize(i);
            }
            else
            {
                for (int i = slotParent.childCount - 1; i >= 0; i--)
                    objectPoolManager.ReturnToPool(slotPrefab.name, slotParent.GetChild(i).gameObject);
                slotPool.Clear();
            }

            EnsureSlotPoolCapacity(manager.MaxSlotCount);

            manager.OnDataChanged += OnInventoryDataChanged;
            UpdateSlotsUI();
            isInitialized = true;
        }

        private void ApplyStorageBackground()
        {
            storageScroll = slotParent.GetComponentInParent<ScrollRect>(true);
            if (storageScroll == null || !storageScroll.TryGetComponent(out Image background)) return;

            if (roundedBackground == null) CreateRoundedBackground();
            // 영역 전체를 칠하지 않고 슬롯 격자와 같은 크기의 배경을 별도로 둔다.
            background.color = Color.clear;
            if (storageBackgroundRect == null)
            {
                storageBackgroundRect = CreateUIRect("InventoryStorageBackground", storageScroll.transform);
                storageBackgroundRect.SetAsFirstSibling();
                storageBackgroundRect.anchorMin = storageBackgroundRect.anchorMax = new Vector2(0.5f, 1f);
                storageBackgroundRect.pivot = new Vector2(0.5f, 1f);
                Image storageBackground = storageBackgroundRect.gameObject.AddComponent<Image>();
                // 지정한 픽셀 배경은 원본 모서리와 색상을 유지한 채 전체 크기로 표시한다.
                storageBackground.sprite = storageBackgroundSprite != null ? storageBackgroundSprite : roundedBackground;
                storageBackground.type = storageBackgroundSprite != null ? Image.Type.Simple : Image.Type.Sliced;
                storageBackground.color = storageBackgroundSprite != null ? Color.white : storageBackgroundColor;
                storageBackground.raycastTarget = false;
            }

            // 슬롯 영역과 배경 아래 페이지 버튼에 사용할 공간을 확보한다.
            storageScroll.StopMovement();
            storageScroll.horizontal = storageScroll.vertical = false;
            if (storageScroll.horizontalScrollbar != null)
                storageScroll.horizontalScrollbar.gameObject.SetActive(false);
            if (storageScroll.verticalScrollbar != null)
                storageScroll.verticalScrollbar.gameObject.SetActive(false);
            storageScroll.horizontalScrollbar = storageScroll.verticalScrollbar = null;
            storageScroll.enabled = false;
            RectTransform viewport = storageScroll.viewport;
            if (viewport != null)
            {
                viewport.anchorMin = viewport.anchorMax = new Vector2(0.5f, 1f);
                viewport.pivot = new Vector2(0.5f, 1f);
                viewport.anchoredPosition = new Vector2(0f, -StoragePadding);
                viewport.sizeDelta = Vector2.one * StorageGridSize;
            }
            if (slotParent.TryGetComponent(out ContentSizeFitter fitter)) fitter.enabled = false;
            RectTransform content = (RectTransform)slotParent;
            content.anchorMin = Vector2.zero;
            content.anchorMax = Vector2.one;
            content.offsetMin = content.offsetMax = Vector2.zero;

            Canvas.ForceUpdateCanvases();
            ConfigureStorageGrid();
        }

        private void ConfigureStorageGrid()
        {
            if (storageScroll == null || !slotParent.TryGetComponent(out GridLayoutGroup grid)) return;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = StorageColumns;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset();
            // 배경 크기를 바꿔도 슬롯 크기와 간격은 유지한다.
            grid.spacing = Vector2.one * StorageSlotSpacing;
            grid.cellSize = Vector2.one * StorageSlotSize;

            // 700×700 배경 안에서 네 방향 여백을 동일하게 유지한다.
            if (storageBackgroundRect != null)
                storageBackgroundRect.sizeDelta = Vector2.one * StorageBackgroundSize;
        }

        private void CreateRoundedBackground()
        {
            const int size = 64;
            const float radius = 20f;
            roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "InventoryStorageRoundedBackground",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 edge = new Vector2(Mathf.Abs(x + 0.5f - size * 0.5f),
                    Mathf.Abs(y + 0.5f - size * 0.5f)) - Vector2.one * (size * 0.5f - radius);
                float distance = new Vector2(Mathf.Max(edge.x, 0f), Mathf.Max(edge.y, 0f)).magnitude
                    + Mathf.Min(Mathf.Max(edge.x, edge.y), 0f) - radius;
                pixels[y * size + x] = new Color32(255, 255, 255,
                    (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - distance) * 255f));
            }
            roundedTexture.SetPixels32(pixels);
            roundedTexture.Apply(false, true);
            roundedBackground = Sprite.Create(roundedTexture, new Rect(0f, 0f, size, size),
                Vector2.one * 0.5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
            roundedBackground.hideFlags = HideFlags.HideAndDontSave;
        }

        private void BindPagination()
        {
            // 위치·크기·폰트는 씬 설정을 사용하고 페이지 전환 이벤트만 연결한다.
            if (previousPageButton != null)
            {
                previousPageButton.onClick.RemoveListener(ShowPreviousPage);
                previousPageButton.onClick.AddListener(ShowPreviousPage);
            }
            if (nextPageButton != null)
            {
                nextPageButton.onClick.RemoveListener(ShowNextPage);
                nextPageButton.onClick.AddListener(ShowNextPage);
            }
        }

        private RectTransform CreateUIRect(string objectName, Transform parent)
        {
            GameObject obj = new GameObject(objectName, typeof(RectTransform));
            obj.layer = parent.gameObject.layer;
            obj.transform.SetParent(parent, false);
            return (RectTransform)obj.transform;
        }

        private void ShowPreviousPage() => ChangeStoragePage(-1);
        private void ShowNextPage() => ChangeStoragePage(1);

        public void ChangeStoragePage(int direction)
        {
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(inventoryDataManager.MaxSlotCount / (float)SlotsPerPage));
            int next = Mathf.Clamp(storagePage + direction, 0, pageCount - 1);
            if (next == storagePage) return;
            TooltipPanel.Instance?.HideTooltip();
            storagePage = next;
            UpdateSlotsUI();
        }

        private void EnsureSlotPoolCapacity(int requiredSlots)
        {
            for (int i = slotPool.Count; i < requiredSlots; i++)
            {
                if (slotPrefab != null)
                {
                    // 오브젝트 풀에서 슬롯 가져오기
                    var slotObj = objectPoolManager.SpawnFromPool(slotPrefab, Vector3.zero, Quaternion.identity);
                    slotObj.transform.SetParent(slotParent, false);
                    slotObj.SetActive(true);

                    if (slotObj.TryGetComponent(out InventorySlotUI slot))
                    {
                        slot.Initialize(i);
                        slotPool.Add(slot);
                    }
                }
            }

        }

        private void OnDestroy()
        {
            if (previousPageButton != null) previousPageButton.onClick.RemoveListener(ShowPreviousPage);
            if (nextPageButton != null) nextPageButton.onClick.RemoveListener(ShowNextPage);
            if (roundedBackground != null) Destroy(roundedBackground);
            if (roundedTexture != null) Destroy(roundedTexture);
            // 파괴 순서에 따라 참조가 먼저 사라져도 새 매니저를 Resolve하지 않는다.
            if (inventoryDataManager != null)
            {
                inventoryDataManager.OnDataChanged -= OnInventoryDataChanged;
            }
        }

        public void Cleanup()
        {
            if (inventoryDataManager != null)
            {
                inventoryDataManager.OnDataChanged -= OnInventoryDataChanged;
            }
            isInitialized = false;
        }

        private void OnInventoryDataChanged(InventoryChangeData changeData)
        {
            EnsureSlotPoolCapacity(inventoryDataManager.MaxSlotCount);
            UpdatePagination();
            if (changeData.slotIndex < 0)
            {
                UpdateSlotsUI();
                return;
            }
            UpdateSlotUI(changeData.slotIndex);
            if (changeData.changeType == InventoryChangeType.SlotsSwapped)
                UpdateSlotUI(changeData.otherSlotIndex);
        }

        public void RefreshUI()
        {
            if (!isInitialized) Initialize();
            else UpdateSlotsUI();
        }

        private void UpdateSlotUI(int index)
        {
            if (index < 0 || index >= slotPool.Count) return;
            var (item, count) = inventoryDataManager.GetSlot(index);
            InventorySlotUI slot = slotPool[index];
            // 전체 갱신에서도 내용이 같은 슬롯은 다시 그리지 않는다.
            if (slot.CurrentItem != item || slot.CurrentCount != count) slot.SetItem(item, count);
        }

        private void UpdateSlotsUI()
        {
            InventoryDataManager manager = GetInventoryDataManager();
            if (manager == null || slotPool == null)
            {
                Debug.LogWarning($"[InventoryPresenter] UpdateSlotsUI 실패 - manager: {manager?.GetType().Name ?? "null"}, slotPool: {slotPool?.Count ?? 0}");
                return;
            }

            EnsureSlotPoolCapacity(manager.MaxSlotCount);
            if (windowController == null)
            {
                ConfigureStorageGrid();
            }

            for (int i = 0; i < slotPool.Count; i++)
            {
                UpdateSlotUI(i);
            }
            UpdatePagination();
        }

        private void UpdatePagination()
        {
            int maxSlots = inventoryDataManager.MaxSlotCount;
            int pageCount = Mathf.Max(1, Mathf.CeilToInt(maxSlots / (float)SlotsPerPage));
            storagePage = Mathf.Clamp(storagePage, 0, pageCount - 1);
            int firstIndex = storagePage * SlotsPerPage;
            for (int i = 0; i < slotPool.Count; i++)
                slotPool[i].gameObject.SetActive(i >= firstIndex && i < firstIndex + SlotsPerPage && i < maxSlots);
            if (previousPageButton != null) previousPageButton.interactable = storagePage > 0;
            if (nextPageButton != null) nextPageButton.interactable = storagePage + 1 < pageCount;
            if (pageText != null)
            {
                pageText.text = windowController != null
                    ? $"{storagePage + 1} / {pageCount}"
                    : (storagePage + 1).ToString();
            }
            if (windowController != null)
            {
                windowController.UpdateStorageCount(inventoryDataManager.GetOccupiedSlotCount(), maxSlots);
            }
        }
    }
}
