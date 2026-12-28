using System.Collections.Generic;
using System.Collections;
using Nytherion.UI.Components;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Nytherion.Data.ScriptableObjects.Shop;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.UI.Inventory;
using TMPro;
using Nytherion.Core.Utils;
using Nytherion.Core.Enums;
using Nytherion.UI.Shop;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Core.Interfaces;
using VContainer;
using VContainer.Unity;
using Nytherion.GamePlay.Relics;
using Nytherion.Core.Systems;

namespace Nytherion.UI.Controllers
{
    public class ShopUI : UIPanelBase, IInitializable
    {
        private GameSceneUIRefs gameSceneuiRefs;
        private ShopSlotUI[] shopSlots;
        private TextMeshProUGUI goldText;
        private Button closeButton;

        [Header("Reroll Settings UI")]
        private Button shopRerollButton;
        private TextMeshProUGUI shopRerollCostText;
        private Button shopAdvancedRerollButton;
        private TextMeshProUGUI shopAdvancedRerollCostText;

        private ShopData currentShopData;
        private const float SELL_PRICE_RATIO = 0.7f;
        private const float RerollInputCooldown = 0.3f;
        private const float RevealSkipGuardDuration = 0.35f;
        private const float PostRevealRerollGuardDuration = 0.45f;
        private InventoryDataManager inventoryDataManager;
        private CurrencyDataManager currencyDataManager;
        private EventManager eventManager;
        private ShopManager shopManager;
        //private SellSlotUI sellSlotUI;

        private GameObject emptyStateUI;

        private IObjectResolver container;

        private BuyPopupUI buyPopupUI;
        private SellPopupUI sellPopupUI;
        private TextMeshProUGUI purchaseFeedbackText;
        private float purchaseFeedbackUntil;
        private bool isRevealing;
        private bool skipRevealRequested;
        private float revealSkipAllowedTime;
        private float nextRerollAllowedTime;
        private Coroutine revealRoutine;
        private GameObject revealOverlay;
        private Material revealFlashMaterial;
        private readonly List<ShopSlotUI> concealedSlots = new List<ShopSlotUI>();

        private void Update()
        {
            if (purchaseFeedbackText != null && purchaseFeedbackText.gameObject.activeSelf &&
                Time.unscaledTime >= purchaseFeedbackUntil)
            {
                purchaseFeedbackText.gameObject.SetActive(false);
            }
        }

        private void ShowPurchaseError(string message)
        {
            Debug.LogWarning($"[ShopUI] {message}");
            PlayUISound(UISoundType.Error);

            if (controlledCanvasGroup == null) return;

            if (purchaseFeedbackText == null)
            {
                GameObject feedback = new GameObject("PurchaseFeedback", typeof(RectTransform));
                feedback.transform.SetParent(controlledCanvasGroup.transform, false);
                purchaseFeedbackText = feedback.AddComponent<TextMeshProUGUI>();
                if (goldText != null) purchaseFeedbackText.font = goldText.font;
                purchaseFeedbackText.fontSize = 24f;
                purchaseFeedbackText.alignment = TextAlignmentOptions.Center;
                purchaseFeedbackText.color = new Color(1f, 0.45f, 0.4f);
                purchaseFeedbackText.raycastTarget = false;
                RectTransform rect = purchaseFeedbackText.rectTransform;
                rect.anchorMin = new Vector2(0.1f, 0.05f);
                rect.anchorMax = new Vector2(0.9f, 0.15f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }

            purchaseFeedbackText.text = message;
            purchaseFeedbackText.gameObject.SetActive(true);
            purchaseFeedbackUntil = Time.unscaledTime + 3f;
        }

        private bool HasPurchaseSpace(ShopItemData shopItem)
        {
            InventoryDataManager inventoryMgr = GetInventoryDataManager();
            if (inventoryMgr == null || !inventoryMgr.IsInitialized) return false;

            bool canStack = shopItem.item.isStackable && inventoryMgr.GetItemCount(shopItem.item.ID) > 0;
            if (!canStack && inventoryMgr.GetEmptySlotCount() == 0)
            {
                ShowPurchaseError(LocalizationText.GetFallback(
                    "가방이 꽉 차서 구매할 수 없습니다.",
                    "Your bag is full. You cannot make a purchase."));
                return false;
            }
            return true;
        }

        [Inject]
        public void Construct(IObjectResolver container,
            GameSceneUIRefs gameSceneuiRefs,
            ShopManager shopManagerPrefab,
            CurrencyDataManager currencyDataManagerPrefab,
            EventManager eventManagerPrefab)
        {
            this.container = container;
            this.gameSceneuiRefs = gameSceneuiRefs;
            this.shopManager = shopManagerPrefab;
            this.currencyDataManager = currencyDataManagerPrefab;
            this.eventManager = eventManagerPrefab;
            this.closeButton = gameSceneuiRefs.ShopCloseButton;
            this.goldText = gameSceneuiRefs.ShopPlayerGoldText;
            this.shopSlots = gameSceneuiRefs.ShopSlots;
            this.controlledCanvasGroup = gameSceneuiRefs.ShopCanvasGroup;
            this.emptyStateUI = gameSceneuiRefs.ShopEmptyStateUI;
            this.buyPopupUI = gameSceneuiRefs.ShopBuyPopupUI;
            this.sellPopupUI = gameSceneuiRefs.ShopSellPopupUI;
            this.shopRerollButton = gameSceneuiRefs.ShopRerollButton;
            this.shopRerollCostText = gameSceneuiRefs.ShopRerollCostText;
            this.shopAdvancedRerollButton = gameSceneuiRefs.ShopAdvancedRerollButton;
            this.shopAdvancedRerollCostText = gameSceneuiRefs.ShopAdvancedRerollCostText;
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
                    Debug.LogError($"[ShopUI] Failed to resolve InventoryDataManager: {e.Message}");
                    return null;
                }
            }
            return inventoryDataManager;
        }

        private CurrencyDataManager GetCurrencyDataManager()
        {
            if (currencyDataManager == null && container != null)
            {
                try
                {
                    currencyDataManager = container.Resolve<CurrencyDataManager>();
                }
                catch (VContainerException e)
                {
                    Debug.LogError($"[ShopUI] Failed to resolve CurrencyDataManager: {e.Message}");
                    return null;
                }
            }
            return currencyDataManager;
        }

        private EventManager GetEventManager()
        {
            if (eventManager == null && container != null)
            {
                try
                {
                    eventManager = container.Resolve<EventManager>();
                }
                catch (VContainerException e)
                {
                    Debug.LogError($"[ShopUI] Failed to resolve EventManager: {e.Message}");
                    return null;
                }
            }
            return eventManager;
        }

        private ShopManager GetShopManager()
        {
            if (shopManager == null && container != null)
            {
                try
                {
                    shopManager = container.Resolve<ShopManager>();
                }
                catch (VContainerException e)
                {
                    Debug.LogError($"[ShopUI] Failed to resolve ShopManager: {e.Message}");
                    return null;
                }
            }
            return shopManager;
        }

        private void FindUIElements()
        {
            // UI 요소들을 동적으로 찾기
            if (controlledCanvasGroup == null)
                controlledCanvasGroup = GetComponent<CanvasGroup>();

            if (closeButton == null)
                closeButton = GetComponentInChildren<Button>();

            if (goldText == null)
                goldText = GetComponentInChildren<TextMeshProUGUI>();

        }

        protected override void Awake()
        {
            base.Awake();
        }
        public void Initialize()
        {

            LocalizationText.LanguageChanged += OnLanguageChanged;

            // UI 요소들 찾기
            FindUIElements();

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }

            if (shopRerollButton != null)
            {
                shopRerollButton.onClick.AddListener(HandleReroll);
            }

            if (shopAdvancedRerollButton != null)
            {
                shopAdvancedRerollButton.onClick.AddListener(HandleAdvancedReroll);
            }

            // SellSlotUI 이벤트 구독 처리
            //if (sellSlotUI != null)
            //{
            //    sellSlotUI.OnItemSold -= HandleSellItem;
            //    sellSlotUI.OnItemSold += HandleSellItem;
            //}
            //else
            //{
            //    Debug.LogError("[ShopUI] SellSlotUI is null, cannot subscribe to OnItemSold event");
            //}

            CurrencyDataManager currencyMgr = GetCurrencyDataManager();
            if (currencyMgr != null)
            {
                currencyMgr.OnDataChanged += OnCurrencyDataChanged;
            }

            EventManager eventMgr = GetEventManager();
            if (eventMgr != null)
            {
                eventMgr.OnInteraction += HandleInteraction;
            }
            Close();
        }

        private void HandleInteraction(InteractableType type)
        {
            if (IsOpen && type != InteractableType.ShopDealer)
            {
                Close();
            }
        }

        public void OpenShop(ShopData data)
        {
            currentShopData = data;
            PopulateShop();
            RefreshShopUI();

            CurrencyDataManager currencyMgr = GetCurrencyDataManager();
            if (currencyMgr != null)
            {
                UpdateCurrencyUI(CurrencyType.Gold, currencyMgr.GetCurrency(CurrencyType.Gold));
            }

            Open();
        }
        public void OpenSellPopup(ItemData item, int maxAmount)
        {
            int unitSellPrice = Mathf.RoundToInt(item.baseValue * SELL_PRICE_RATIO);

            if (sellPopupUI != null)
            {
                sellPopupUI.Setup(this, item, maxAmount, unitSellPrice);
            }
            else
            {
                QuickSellItem(item, maxAmount);
            }
        }

        public override void Open(bool closeOthers = true)
        {
            base.Open(closeOthers);
            ShopManager shopMgr = GetShopManager();
            if (shopMgr != null)
            {
                shopMgr.SetShopState(true);
                shopMgr.OnStockChanged += RefreshShopUI;
            }
            RefreshShopUI();
        }

        public override void Close()
        {
            CancelReveal();
            if (purchaseFeedbackText != null) purchaseFeedbackText.gameObject.SetActive(false);
            base.Close();
            ShopManager shopMgr = GetShopManager();
            if (shopMgr != null)
            {
                shopMgr.SetShopState(false);
                shopMgr.OnStockChanged -= RefreshShopUI;
            }

            //if (sellSlotUI != null) sellSlotUI.ClearSlot();
        }

        public void BuyItem(ShopSlotUI slot)
        {
            if (isRevealing) return;
            if (slot == null) return;
            var shopItem = slot.CurrentItem;
            if (shopItem == null || shopItem.item == null || (!shopItem.isUnlimited && shopItem.stock <= 0)) return;
            if (!HasPurchaseSpace(shopItem)) return;

            CurrencyDataManager currencyMgr = GetCurrencyDataManager();
            if (currencyMgr == null) return;

            int playerGold = currencyMgr.GetCurrency(CurrencyType.Gold);
            int maxAffordable = shopItem.price > 0 ? playerGold / shopItem.price : 99;

            if (maxAffordable <= 0)
            {
                Debug.Log("[ShopUI] 골드가 부족하여 1개도 살 수 없습니다.");
                PlayUISound(UISoundType.Error);
                return;
            }

            
            if (shopItem.item is Data.ScriptableObjects.Items.EquipmentData)
            {
                ConfirmPurchase(slot, 1);
            }
            else
            {
                if (buyPopupUI != null)
                {
                    buyPopupUI.Setup(this, slot, maxAffordable);
                }
                else
                {
                    ConfirmPurchase(slot, 1); 
                }
            }
        }

        public void ConfirmPurchase(ShopSlotUI slot, int amountToBuy)
        {
            if (isRevealing) return;
            if (slot == null || amountToBuy <= 0) return;
            ShopItemData shopItem = slot.CurrentItem;
            if (shopItem == null || shopItem.item == null ||
                (!shopItem.isUnlimited && shopItem.stock < amountToBuy)) return;
            if (!HasPurchaseSpace(shopItem)) return;
            CurrencyDataManager currencyMgr = GetCurrencyDataManager();
            InventoryDataManager inventoryMgr = GetInventoryDataManager();
            if (currencyMgr == null) return;

            int unitPrice = shopItem.price;

            // 쿠폰 조각 (CouponPiece) 유물 효과 적용: 상점 상품 가격 15% 할인
            RelicManager relicManager = UnityEngine.Object.FindObjectOfType<RelicManager>();
            if (relicManager != null)
            {
                foreach (KeyValuePair<string, Vector2Int> pair in relicManager.GetPlacedBlocks())
                {
                    RelicBlock block = relicManager.GetBlockAt(pair.Value.y, pair.Value.x);
                    if (block != null && block.RelicId == "CouponPiece" && !block.SourceData.isDisabled)
                    {
                        unitPrice = Mathf.RoundToInt(unitPrice * 0.85f);
                        break;
                    }
                }
            }

            int totalPrice = unitPrice * amountToBuy; 

            if (!currencyMgr.HasCurrency(CurrencyType.Gold, totalPrice))
            {
                PlayUISound(UISoundType.Error);
                return;
            }

            if (currencyMgr.SpendCurrency(CurrencyType.Gold, totalPrice))
            {
                bool addSuccess = false;
                if (shopItem.item is Data.ScriptableObjects.Items.EquipmentData eq)
                {
                    addSuccess = inventoryMgr.AddEquipmentInstance(eq);
                }
                else
                {
                    addSuccess = inventoryMgr.AddItem(shopItem.item, amountToBuy);
                }

                if (addSuccess) 
                {
                    if (purchaseFeedbackText != null) purchaseFeedbackText.gameObject.SetActive(false);
                    PlayUISound(UISoundType.ShopTransaction);
                    ShopManager shopMgr = GetShopManager();
                    if (shopMgr != null && !shopItem.isUnlimited)
                    {
                        shopMgr.RecordPurchase(currentShopData.shopName, shopItem.shopItemId, amountToBuy);
                    }

                    // 쿠폰 조각 (CouponPiece) 장착 상태로 상점 아이템 구매 업적 연동
                    bool hasCoupon = false;
                    if (relicManager != null)
                    {
                        foreach (KeyValuePair<string, Vector2Int> pair in relicManager.GetPlacedBlocks())
                        {
                            RelicBlock block = relicManager.GetBlockAt(pair.Value.y, pair.Value.x);
                            if (block != null && block.RelicId == "CouponPiece" && !block.SourceData.isDisabled)
                            {
                                hasCoupon = true;
                                break;
                            }
                        }
                    }

                    if (hasCoupon)
                    {
                        ProgressionManager progressionManager = DataLifetimeScope.Instance != null ? DataLifetimeScope.Instance.GetDataManager<ProgressionManager>() : null;
                        if (progressionManager != null)
                        {
                            progressionManager.ProcessAction(ProgressionType.BuyShopItem, amountToBuy);
                        }
                    }

                    if (shopItem.isUnlimited) slot.SetInteractable(true);

                }
                else
                {
                    currencyMgr.AddUnmodifiedCurrency(CurrencyType.Gold, totalPrice);
                    PlayUISound(UISoundType.Error);
                    slot.SetInteractable(true);
                }
            }

            slot.UpdateStockUI(); // 재고 UI 갱신 (선택 사항: RefreshShopUI()를 호출해도 좋습니다)
        }
        public void HandleSellItem(ItemData item, int amount)
        {

            InventoryDataManager inventoryMgr = GetInventoryDataManager();
            CurrencyDataManager currencyMgr = GetCurrencyDataManager();
            ShopManager shopMgr = GetShopManager();

            if (inventoryMgr == null || currencyMgr == null)
            {
                Debug.LogError("[ShopUI] 판매 처리에 필요한 매니저가 없습니다.");
                return;
            }

            // 현재 인벤토리에서 해당 아이템의 개수 확인
            int currentCount = inventoryMgr.GetItemCount(item.ID);

            if (currentCount < amount)
            {
                Debug.LogWarning($"[ShopUI] 판매 실패: 인벤토리에 충분한 아이템이 없습니다. 요청: {amount}, 보유: {currentCount}");
                PlayUISound(UISoundType.Error);
                return;
            }

            if (inventoryMgr.RemoveItem(item.ID, amount))
            {
                int unitSellPrice = Mathf.RoundToInt(item.baseValue * SELL_PRICE_RATIO);
                int totalPrice = unitSellPrice * amount;

                currencyMgr.AddCurrency(CurrencyType.Gold, totalPrice);
                PlayUISound(UISoundType.ShopTransaction);
            }
            else
            {
                Debug.LogWarning($"[ShopUI] '{item.itemName}' 판매 실패: 인벤토리에서 아이템 제거 실패");
                PlayUISound(UISoundType.Error);
            }
        }
        public void QuickSellItem(ItemData item, int amount)
        {
            HandleSellItem(item, amount);
        }
        //public void OpenSellPopup(ItemData item, int maxAmount)
        //{
        //    if (sellSlotUI != null)
        //    {
        //        sellSlotUI.gameObject.SetActive(true);
        //        sellSlotUI.SetItem(item, maxAmount);
        //    }
        //    else
        //    {
        //        Debug.LogWarning("SellslotUI가 할당되지 않았다");
        //    }
        //}
        private void PopulateShop()
        {
            if (currentShopData == null || shopSlots == null || shopSlots.Length == 0) return;

            ShopManager shopMgr = GetShopManager();
            if (shopMgr == null) return;

            List<ShopItemData> itemsToDisplay = shopMgr.GetShopItems(currentShopData.shopName);

            bool isEmpty = (itemsToDisplay == null || itemsToDisplay.Count == 0);
            if (emptyStateUI != null)
            {
                emptyStateUI.SetActive(isEmpty);

                TMPro.TextMeshProUGUI textUI = emptyStateUI.GetComponent<TMPro.TextMeshProUGUI>();
                if (textUI != null)
                {
                    textUI.text = LocalizationText.Get(
                        LocalizationTables.UI,
                        "ui.shop.no_items",
                        "판매 중인 아이템이 없습니다.",
                        "No items on sale.");
                }
            }

            for (int i = 0; i < shopSlots.Length; i++)
            {
                if (shopSlots[i] == null) continue;

                if (container != null)
                {
                    container.Inject(shopSlots[i]);
                }

                if (itemsToDisplay != null && i < itemsToDisplay.Count)
                {
                    shopSlots[i].gameObject.SetActive(true);
                    shopSlots[i].Setup(itemsToDisplay[i], currentShopData.shopName);
                }
                else
                {
                    shopSlots[i].gameObject.SetActive(false);
                }
            }
        }

        private void UpdateCurrencyUI(CurrencyType type, int amount)
        {
            if (type == CurrencyType.Gold && goldText != null)
            {
                goldText.text = $"{amount} G";
            }
        }

        // 새로운 DataManager 이벤트 핸들러들
        private void OnCurrencyDataChanged(CurrencyChangeData changeData)
        {
            UpdateCurrencyUI(changeData.currencyType, changeData.newAmount);
        }

        private void OnDestroy()
        {
            CancelReveal();
            LocalizationText.LanguageChanged -= OnLanguageChanged;

            if (currencyDataManager != null)
            {
                currencyDataManager.OnDataChanged -= OnCurrencyDataChanged;
            }

        }

        private void OnLanguageChanged()
        {
            if (currentShopData == null)
            {
                return;
            }

            RefreshShopUI();
        }
        private void RefreshShopUI()
        {
            if (isRevealing) return;
            PopulateShop();
            UpdateRerollUI();
        }

        private void UpdateRerollUI()
        {
            ShopManager shopMgr = GetShopManager();
            
            if (shopMgr != null)
            {
                bool isNormalShop = currentShopData != null;
                if (shopRerollButton != null)
                {
                    shopRerollButton.gameObject.SetActive(isNormalShop);
                }
                
                if (isNormalShop && shopRerollCostText != null)
                {
                    shopRerollCostText.text = $"{shopMgr.CurrentRerollCost}";
                }

                if (shopAdvancedRerollButton != null)
                {
                    shopAdvancedRerollButton.gameObject.SetActive(isNormalShop);
                }

                if (isNormalShop && shopAdvancedRerollCostText != null)
                {
                    shopAdvancedRerollCostText.text = $"{shopMgr.AdvancedRerollTokenCost}";
                }
            }
        }

        private bool CanRerollNow()
        {
            return !isRevealing && Time.unscaledTime >= nextRerollAllowedTime;
        }

        private void HandleReroll()
        {
            if (!CanRerollNow()) return;
            ShopManager shopMgr = GetShopManager();
            
            if (shopMgr == null || currentShopData == null) return;

            isRevealing = true;
            bool success = shopMgr.RerollShop(currentShopData.shopName, false);
            isRevealing = false;
            PlayUISound(success ? UISoundType.ShopTransaction : UISoundType.Error);
            Debug.Log($"[ShopUI] RerollShop 결과: {success}");

            if (success)
            {
                nextRerollAllowedTime = Time.unscaledTime + RerollInputCooldown;
                RefreshShopUI();
                BeginReveal();
            }
        }

        private void HandleAdvancedReroll()
        {
            if (!CanRerollNow()) return;
            ShopManager shopMgr = GetShopManager();

            if (shopMgr == null || currentShopData == null) return;

            isRevealing = true;
            bool success = shopMgr.RerollShopAdvanced(currentShopData.shopName, shopMgr.AdvancedRerollTokenCost);
            isRevealing = false;
            PlayUISound(success ? UISoundType.ShopTransaction : UISoundType.Error);

            if (success)
            {
                nextRerollAllowedTime = Time.unscaledTime + RerollInputCooldown;
                RefreshShopUI();
                BeginReveal();
            }
        }

        private void BeginReveal()
        {
            if (!IsOpen || !isActiveAndEnabled || shopSlots == null) return;
            foreach (ShopSlotUI slot in shopSlots)
            {
                if (slot != null && slot.gameObject.activeInHierarchy && slot.CanPlayReveal)
                    concealedSlots.Add(slot);
            }
            if (concealedSlots.Count == 0) return;
            Shader flashShader = Shader.Find("Custom/SpriteFlash");
            if (flashShader == null)
            {
                concealedSlots.Clear();
                return;
            }
            revealFlashMaterial = new Material(flashShader) { hideFlags = HideFlags.DontSave };
            revealFlashMaterial.SetFloat("_FlashAmount", 1f);
            isRevealing = true;
            skipRevealRequested = false;
            revealSkipAllowedTime = Time.unscaledTime + RevealSkipGuardDuration;
            revealRoutine = StartCoroutine(RevealRoutine());
        }

        private void TrySkipReveal()
        {
            if (!isRevealing || Time.unscaledTime < revealSkipAllowedTime) return;
            skipRevealRequested = true;
        }

        private IEnumerator RevealRoutine()
        {
            // 별도 화면 캔버스로 암전과 흰 슬롯만 표시하여 공개 전 등급 색상을 숨긴다.
            revealOverlay = new GameObject("상점 결과 공개", typeof(RectTransform), typeof(Canvas),
                typeof(GraphicRaycaster));
            Canvas overlayCanvas = revealOverlay.GetComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = short.MaxValue;
            Image dimmer = CreateRevealImage("암전", revealOverlay.transform);
            dimmer.rectTransform.anchorMin = Vector2.zero;
            dimmer.rectTransform.anchorMax = Vector2.one;
            dimmer.rectTransform.sizeDelta = Vector2.zero;
            dimmer.color = Color.clear;
            dimmer.raycastTarget = true;
            EventTrigger skipTrigger = dimmer.gameObject.AddComponent<EventTrigger>();
            EventTrigger.Entry pointerDownEntry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.PointerDown
            };
            pointerDownEntry.callback.AddListener(data =>
            {
                if (data is PointerEventData pointerEventData &&
                    pointerEventData.button == PointerEventData.InputButton.Left)
                {
                    TrySkipReveal();
                }
            });
            skipTrigger.triggers.Add(pointerDownEntry);
            Canvas.ForceUpdateCanvases();

            var covers = new List<Image>();
            var coverGroups = new List<CanvasGroup>();
            var lightRays = new List<List<RevealRayVisual>>();
            var centers = new List<Vector2>();
            var corners = new Vector3[4];
            foreach (ShopSlotUI slot in concealedSlots)
            {
                RectTransform slotRect = slot.transform as RectTransform;
                Canvas sourceCanvas = slot.GetComponentInParent<Canvas>();
                Camera sourceCamera = sourceCanvas != null && sourceCanvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? sourceCanvas.rootCanvas.worldCamera : null;
                slotRect.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[2]);
                Vector2 center = (min + max) * 0.5f;
                Image cover = CreateRevealImage("등급 비공개 슬롯", revealOverlay.transform);
                cover.rectTransform.sizeDelta = max - min;
                cover.rectTransform.position = center;
                CopyRevealSprite(slot.GetComponent<Image>(), cover);
                coverGroups.Add(cover.gameObject.AddComponent<CanvasGroup>());
                Image sourceIcon = slot.RevealIconImage;
                if (sourceIcon != null && sourceIcon.enabled && sourceIcon.sprite != null)
                {
                    slot.RefreshIconLayout();
                    sourceIcon.rectTransform.GetWorldCorners(corners);
                    Vector2 iconMin = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[0]);
                    Vector2 iconMax = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[2]);
                    Image iconCover = CreateRevealImage("상품 실루엣", cover.transform);
                    iconCover.rectTransform.sizeDelta = iconMax - iconMin;
                    iconCover.rectTransform.position = (iconMin + iconMax) * 0.5f;
                    CopyRevealSprite(sourceIcon, iconCover);
                }
                covers.Add(cover);
                lightRays.Add(CreateRevealRays(revealOverlay.transform, max - min));
                centers.Add(center);
                slot.SetRevealConcealed(true);
            }

            const float chargeDuration = 1.05f;
            const float peakHoldDuration = 0.72f;
            const float burstDuration = 0.5f;
            const float revealDelay = 0.06f;
            const float fadeDuration = 0.42f;
            const float burstStart = chargeDuration + peakHoldDuration;
            float elapsed = 0f;
            while (elapsed < burstStart + burstDuration && !skipRevealRequested)
            {
                float charge = Mathf.Clamp01(elapsed / chargeDuration);
                float burstTime = elapsed - burstStart;
                float burstProgress = Mathf.Clamp01(burstTime / burstDuration);
                float burstExpansion = 1f - Mathf.Pow(1f - burstProgress, 3f);
                float fade = Mathf.Clamp01((burstTime - revealDelay) / fadeDuration);
                float brightness = Mathf.SmoothStep(0.25f, 1f, charge);
                revealFlashMaterial.SetColor("_FlashColor", new Color(brightness, brightness, brightness, 1f));
                dimmer.color = new Color(0f, 0f, 0f, 0.78f * Mathf.Clamp01(elapsed / 0.15f) * (1f - fade));
                for (int i = 0; i < covers.Count; i++)
                {
                    float amplitude = burstTime < 0f ? Mathf.Lerp(1f, 5f, charge) : 0f;
                    Vector2 shake = new Vector2(Mathf.Sin(elapsed * 83f + i * 2f),
                        Mathf.Sin(elapsed * 107f + i * 3f)) * amplitude;
                    Vector2 position = centers[i] + shake;
                    covers[i].rectTransform.position = position;
                    coverGroups[i].alpha = 1f - fade;
                    UpdateRevealRays(lightRays[i], position, elapsed - chargeDuration,
                        burstTime, burstExpansion, burstProgress);
                    if (fade > 0f && concealedSlots[i] != null && concealedSlots[i].IsRevealConcealed)
                        concealedSlots[i].SetRevealConcealed(false, playRarityEffect: false);
                }
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            revealRoutine = null;
            CancelReveal();
            nextRerollAllowedTime = Mathf.Max(nextRerollAllowedTime, Time.unscaledTime + PostRevealRerollGuardDuration);
            RefreshShopUI();
        }

        private sealed class RevealRayVisual
        {
            public Image beam;
            public Image core;
            public Vector2 direction;
            public float delay;
            public float length;
            public float width;
            public float originRadius;
        }

        private static List<RevealRayVisual> CreateRevealRays(Transform parent, Vector2 slotSize)
        {
            const int rayCount = 8;
            var rays = new List<RevealRayVisual>(rayCount);
            float size = Mathf.Min(slotSize.x, slotSize.y);
            for (int i = 0; i < rayCount; i++)
            {
                // 서로 떨어진 방향으로 빛줄기를 차례로 추가한다.
                float angle = 18f + i * 137.5f;
                Vector2 direction = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad),
                    Mathf.Sin(angle * Mathf.Deg2Rad));
                Image beam = CreateRevealImage("공개 빛줄기", parent);
                Image core = CreateRevealImage("빛줄기 중심광", parent);
                foreach (Image image in new[] { beam, core })
                {
                    image.sprite = RarityLightEffect.GetGlowSprite();
                    image.rectTransform.pivot = new Vector2(0f, 0.5f);
                    image.rectTransform.localEulerAngles = new Vector3(0f, 0f, angle);
                    image.color = Color.clear;
                }
                rays.Add(new RevealRayVisual
                {
                    beam = beam,
                    core = core,
                    direction = direction,
                    delay = i * 0.08f,
                    length = size * (i % 2 == 0 ? 2.1f : 1.65f),
                    width = size * (i % 3 == 0 ? 0.12f : 0.075f),
                    originRadius = size * 0.08f
                });
            }
            return rays;
        }

        private static void UpdateRevealRays(List<RevealRayVisual> rays, Vector2 center,
            float rayTime, float burstTime, float burstExpansion, float burstProgress)
        {
            foreach (RevealRayVisual ray in rays)
            {
                float opening = Mathf.Clamp01((rayTime - ray.delay) / 0.14f);
                // 가느다란 빛줄기가 하나씩 뻗은 뒤, 폭발 순간 함께 굵어지고 밖으로 퍼진다.
                float length = ray.length * Mathf.Lerp(0.12f, 1f, opening) *
                    Mathf.Lerp(1f, 1.65f, burstExpansion);
                float width = ray.width * Mathf.Lerp(0.15f, 1f, opening) *
                    (burstTime < 0f ? 1f : Mathf.Lerp(3.5f, 1f, burstExpansion));
                float alpha = opening * (1f - Mathf.SmoothStep(0f, 1f, burstProgress));
                Vector2 origin = center + ray.direction * (ray.originRadius + burstExpansion * ray.length * 0.2f);
                ray.beam.rectTransform.position = origin;
                ray.core.rectTransform.position = origin;
                ray.beam.rectTransform.sizeDelta = new Vector2(length, width);
                ray.core.rectTransform.sizeDelta = new Vector2(length * 0.85f, width * 0.22f);
                ray.beam.color = new Color(1f, 1f, 1f, alpha * 0.75f);
                ray.core.color = new Color(1f, 1f, 1f, alpha);
            }
        }

        private static Image CreateRevealImage(string objectName, Transform parent)
        {
            GameObject visual = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            visual.transform.SetParent(parent, false);
            Image image = visual.GetComponent<Image>();
            image.raycastTarget = false;
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.zero;
            return image;
        }

        private void CopyRevealSprite(Image source, Image target)
        {
            // 원본 스프라이트의 알파와 UI 표시 방식을 유지하고 RGB만 플래시 색으로 대체한다.
            // 스프라이트가 없으면 사각형을 그리지 않는다.
            target.enabled = source != null && source.enabled && source.sprite != null;
            if (!target.enabled) return;
            target.sprite = source.sprite;
            target.type = source.type;
            target.preserveAspect = source.preserveAspect;
            target.fillCenter = source.fillCenter;
            target.fillMethod = source.fillMethod;
            target.fillAmount = source.fillAmount;
            target.fillClockwise = source.fillClockwise;
            target.fillOrigin = source.fillOrigin;
            target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
            target.material = revealFlashMaterial;
        }

        private void CancelReveal()
        {
            if (revealRoutine != null) StopCoroutine(revealRoutine);
            revealRoutine = null;
            foreach (ShopSlotUI slot in concealedSlots)
            {
                if (slot != null && slot.IsRevealConcealed) slot.SetRevealConcealed(false);
            }
            concealedSlots.Clear();
            if (revealOverlay != null)
            {
                revealOverlay.SetActive(false);
                Destroy(revealOverlay);
            }
            revealOverlay = null;
            if (revealFlashMaterial != null) Destroy(revealFlashMaterial);
            revealFlashMaterial = null;
            skipRevealRequested = false;
            revealSkipAllowedTime = 0f;
            isRevealing = false;
        }

        private void OnDisable()
        {
            CancelReveal();
        }
    }
}
