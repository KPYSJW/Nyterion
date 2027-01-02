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

        [Header("상점 결과 공개 연출")]
        [Tooltip("등급 공개 전 충전 단계에서 반복 재생할 스프라이트 프레임")]
        [SerializeField] private Sprite[] revealChargeFrames;
        [Tooltip("영웅 등급 공개 폭발 연출 스프라이트 프레임")]
        [SerializeField] private Sprite[] revealEpicFrames;
        [Tooltip("전설 등급 공개 전 균열 연출 스프라이트 프레임")]
        [SerializeField] private Sprite[] revealCrackFrames;
        [Tooltip("전설 등급 공개 폭발 연출 스프라이트 프레임")]
        [SerializeField] private Sprite[] revealLegendaryFrames;

        private ShopOrbPresentationView orbPresentationView;
        private ShopData currentShopData;
        private const float SELL_PRICE_RATIO = InventoryDataManager.EquipmentRefundRatio;
        private const float RerollInputCooldown = 0.3f;
        private const float RevealSkipGuardDuration = 0.35f;
        private const float PostRevealRerollGuardDuration = 0.45f;
        private const float RevealSlotPixelWidth = 24f;
        private const float RevealDimmerMaxAlpha = 0.78f;
        private const float RevealDimmerFadeInDuration = 0.15f;
        private const float RevealDimmerFadeOutDuration = 0.42f;
        private const float RevealLegendaryDimmerFadeOutDelay = 0.85f;
        private const float RevealChargeDuration = 0.9f;
        private const float RevealChargeFrameDuration = 0.06f;
        private const float RevealEpicBurstStart = 1.05f;
        private const float RevealLegendaryCrackStart = 1.0f;
        private const float RevealLegendaryBurstStart = 1.6f;
        private const float RevealCrackFrameDuration = 0.09f;
        private const float RevealBurstFrameDuration = 0.05f;
        private const int RevealEpicOpenFrameIndex = 2;
        private const int RevealLegendaryOpenFrameIndex = 3;
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly Color LegendaryHoldFlashColor = new Color(60f / 255f, 34f / 255f, 20f / 255f, 1f);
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
        private readonly List<Material> revealFlashMaterials = new List<Material>();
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
            this.orbPresentationView = gameSceneuiRefs.ShopOrbPresentationView;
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

            if (orbPresentationView != null)
            {
                orbPresentationView.OnDrawRequested -= HandleOrbDrawRequested;
                orbPresentationView.OnDrawRequested += HandleOrbDrawRequested;
                orbPresentationView.OnCloseRequested -= Close;
                orbPresentationView.OnCloseRequested += Close;
                orbPresentationView.OnSoundRequested -= PlayUISound;
                orbPresentationView.OnSoundRequested += PlayUISound;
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
            if (orbPresentationView != null)
            {
                orbPresentationView.ResetToIdle();
                SyncOrbEconomySnapshot();
            }
            else
            {
                RefreshShopUI();
            }
        }

        public override void Close()
        {
            CancelReveal();
            if (orbPresentationView != null)
            {
                orbPresentationView.Cleanup();
            }
            TooltipPanel.Instance?.HideTooltip();
            if (purchaseFeedbackText != null) purchaseFeedbackText.gameObject.SetActive(false);
            base.Close();
            ShopManager shopMgr = GetShopManager();
            if (shopMgr != null)
            {
                shopMgr.SetShopState(false);
                shopMgr.OnStockChanged -= RefreshShopUI;
            }
        }

        private void SyncOrbEconomySnapshot()
        {
            if (orbPresentationView == null) return;
            CurrencyDataManager currencyMgr = GetCurrencyDataManager();
            ShopManager shopMgr = GetShopManager();
            InventoryDataManager invMgr = GetInventoryDataManager();

            int gold = currencyMgr != null ? currencyMgr.GetCurrency(CurrencyType.Gold) : 0;
            int tokens = currencyMgr != null ? currencyMgr.GetCurrency(CurrencyType.Token) : 0;
            int goldCost = shopMgr != null ? shopMgr.CurrentRerollCost : 300;
            int tokenCost = shopMgr != null ? shopMgr.AdvancedRerollTokenCost : 1;
            bool enoughSpace = invMgr == null || !invMgr.IsInitialized || invMgr.GetEmptySlotCount() >= ShopManager.DrawCount;
            orbPresentationView.SetEconomySnapshot(gold, tokens, goldCost, tokenCost, enoughSpace);
        }

        private void HandleOrbDrawRequested(bool isAdvanced)
        {
            if (!IsOpen || orbPresentationView == null) return;
            ShopManager shopMgr = GetShopManager();
            if (shopMgr == null) return;

            ShopDrawResult result = shopMgr.DrawEquipment(isAdvanced);
            SyncOrbEconomySnapshot();

            if (result.Success)
            {
                PlayUISound(UISoundType.ShopTransaction);
                orbPresentationView.StartDrawPresentation(result.DrawnEquipment, isAdvanced);
            }
            else
            {
                PlayUISound(UISoundType.Error);
                switch (result.FailureReason)
                {
                    case ShopDrawFailureReason.InsufficientInventorySpace:
                        orbPresentationView.ShowFeedback(ShopOrbPresentationView.GetBagFullMessage());
                        break;
                    case ShopDrawFailureReason.InsufficientGold:
                        orbPresentationView.ShowFeedback(ShopOrbPresentationView.GetInsufficientGoldMessage());
                        break;
                    case ShopDrawFailureReason.InsufficientToken:
                        orbPresentationView.ShowFeedback(ShopOrbPresentationView.GetInsufficientTokenMessage());
                        break;
                }
            }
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

                currencyMgr.AddUnmodifiedCurrency(CurrencyType.Gold, totalPrice, excludeGoldGainBonuses: true);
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
            SyncOrbEconomySnapshot();
        }

        private void OnDestroy()
        {
            CancelReveal();
            if (orbPresentationView != null)
            {
                orbPresentationView.OnDrawRequested -= HandleOrbDrawRequested;
                orbPresentationView.OnCloseRequested -= Close;
                orbPresentationView.OnSoundRequested -= PlayUISound;
                orbPresentationView.Cleanup();
            }
            LocalizationText.LanguageChanged -= OnLanguageChanged;

            if (currencyDataManager != null)
            {
                currencyDataManager.OnDataChanged -= OnCurrencyDataChanged;
            }

            if (eventManager != null)
            {
                eventManager.OnInteraction -= HandleInteraction;
            }
        }

        private void OnLanguageChanged()
        {
            if (orbPresentationView != null)
            {
                orbPresentationView.RefreshLocalizedTexts();
                SyncOrbEconomySnapshot();
                return;
            }
            if (currentShopData == null)
            {
                return;
            }

            RefreshShopUI();
        }
        private void RefreshShopUI()
        {
            if (orbPresentationView != null)
            {
                SyncOrbEconomySnapshot();
                return;
            }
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
            concealedSlots.Clear();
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

            isRevealing = true;
            skipRevealRequested = false;
            revealSkipAllowedTime = Time.unscaledTime + RevealSkipGuardDuration;
            revealRoutine = StartCoroutine(RevealRoutine(flashShader));
        }

        private void TrySkipReveal()
        {
            if (!isRevealing || Time.unscaledTime < revealSkipAllowedTime) return;
            skipRevealRequested = true;
        }

        private sealed class RevealSlotState
        {
            public ShopSlotUI slot;
            public bool isLegendary;
            public Vector2 center;
            public float pixelScale;
            public Image cover;
            public Image iconCover;
            public Color coverOriginalColor;
            public Color iconOriginalColor;
            public Material flashMaterial;
            public Image chargeImage;
            public Image foregroundImage;
            public Sprite[] burstFrames;
            public float burstStart;
            public float burstDuration;
            public int revealOpenFrameIndex;
            public bool revealed;
            public bool coverHidden;
        }

        private IEnumerator RevealRoutine(Shader flashShader)
        {
            // 별도 화면 캔버스에 레이어 순서(암전 < 충전 < 슬롯 덮개 < 균열/폭발)를 맞춰 공개 연출을 구성한다.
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

            RectTransform chargeLayer = CreateRevealLayer("충전 이펙트 레이어", revealOverlay.transform);
            RectTransform coverLayer = CreateRevealLayer("슬롯 덮개 레이어", revealOverlay.transform);
            RectTransform foregroundLayer = CreateRevealLayer("전경 이펙트 레이어", revealOverlay.transform);
            Canvas.ForceUpdateCanvases();

            var states = new List<RevealSlotState>(concealedSlots.Count);
            var corners = new Vector3[4];
            bool hasLegendary = false;
            float lastBurstStart = 0f;
            float lastLegendaryBurstStart = 0f;

            foreach (ShopSlotUI slot in concealedSlots)
            {
                RectTransform slotRect = slot != null ? slot.transform as RectTransform : null;
                if (slotRect == null) continue;

                Canvas sourceCanvas = slot.GetComponentInParent<Canvas>();
                Camera sourceCamera = sourceCanvas != null && sourceCanvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? sourceCanvas.rootCanvas.worldCamera : null;
                slotRect.GetWorldCorners(corners);
                Vector2 min = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[0]);
                Vector2 max = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[2]);
                Vector2 slotSize = max - min;
                Vector2 center = (min + max) * 0.5f;
                float pixelScale = Mathf.Max(0f, slotSize.x) / RevealSlotPixelWidth;

                Rarity rarity = slot.CurrentItem != null && slot.CurrentItem.item is EquipmentData equipment
                    ? equipment.rarity
                    : Rarity.Epic;
                bool isLegendary = rarity >= Rarity.Legendary;

                Material flashMaterial = new Material(flashShader) { hideFlags = HideFlags.DontSave };
                flashMaterial.SetFloat(FlashAmountId, 1f);
                flashMaterial.SetColor(FlashColorId, new Color(0.25f, 0.25f, 0.25f, 1f));
                revealFlashMaterials.Add(flashMaterial);

                Image sourceSlotImage = slot.GetComponent<Image>();
                Color coverOriginalColor = sourceSlotImage != null ? sourceSlotImage.color : Color.white;
                Image cover = CreateRevealImage("등급 비공개 슬롯", coverLayer);
                cover.rectTransform.sizeDelta = slotSize;
                cover.rectTransform.position = center;
                CopyRevealSprite(sourceSlotImage, cover, flashMaterial);

                Image iconCover = null;
                Color iconOriginalColor = Color.white;
                Image sourceIcon = slot.RevealIconImage;
                if (sourceIcon != null && sourceIcon.enabled && sourceIcon.sprite != null)
                {
                    slot.RefreshIconLayout();
                    sourceIcon.rectTransform.GetWorldCorners(corners);
                    Vector2 iconMin = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[0]);
                    Vector2 iconMax = RectTransformUtility.WorldToScreenPoint(sourceCamera, corners[2]);
                    iconOriginalColor = sourceIcon.color;
                    iconCover = CreateRevealImage("상품 실루엣", cover.transform);
                    iconCover.rectTransform.sizeDelta = iconMax - iconMin;
                    iconCover.rectTransform.position = (iconMin + iconMax) * 0.5f;
                    CopyRevealSprite(sourceIcon, iconCover, flashMaterial);
                }

                Image chargeImage = CreateRevealImage("충전 이펙트", chargeLayer);
                chargeImage.enabled = false;
                Image foregroundImage = CreateRevealImage("공개 이펙트", foregroundLayer);
                foregroundImage.enabled = false;

                Sprite[] burstFrames = isLegendary ? revealLegendaryFrames : revealEpicFrames;
                int burstFrameCount = burstFrames != null ? burstFrames.Length : 0;
                float burstStart = isLegendary ? RevealLegendaryBurstStart : RevealEpicBurstStart;
                int targetOpenFrameIndex = isLegendary ? RevealLegendaryOpenFrameIndex : RevealEpicOpenFrameIndex;
                int revealOpenFrameIndex = burstFrameCount > 0
                    ? Mathf.Min(targetOpenFrameIndex, burstFrameCount)
                    : 0;

                states.Add(new RevealSlotState
                {
                    slot = slot,
                    isLegendary = isLegendary,
                    center = center,
                    pixelScale = pixelScale,
                    cover = cover,
                    iconCover = iconCover,
                    coverOriginalColor = coverOriginalColor,
                    iconOriginalColor = iconOriginalColor,
                    flashMaterial = flashMaterial,
                    chargeImage = chargeImage,
                    foregroundImage = foregroundImage,
                    burstFrames = burstFrames,
                    burstStart = burstStart,
                    burstDuration = burstFrameCount * RevealBurstFrameDuration,
                    revealOpenFrameIndex = revealOpenFrameIndex
                });

                lastBurstStart = Mathf.Max(lastBurstStart, burstStart);
                if (isLegendary)
                {
                    hasLegendary = true;
                    lastLegendaryBurstStart = Mathf.Max(lastLegendaryBurstStart, burstStart);
                }
                slot.SetRevealConcealed(true);
            }

            if (states.Count == 0)
            {
                revealRoutine = null;
                CancelReveal();
                yield break;
            }

            float dimmerFadeOutStart = hasLegendary
                ? lastLegendaryBurstStart + RevealLegendaryDimmerFadeOutDelay
                : lastBurstStart;

            float totalDuration = dimmerFadeOutStart + RevealDimmerFadeOutDuration;
            for (int i = 0; i < states.Count; i++)
            {
                totalDuration = Mathf.Max(totalDuration, states[i].burstStart + states[i].burstDuration);
            }

            float elapsed = 0f;
            while (elapsed < totalDuration && !skipRevealRequested)
            {
                float dimmerFadeIn = Mathf.Clamp01(elapsed / RevealDimmerFadeInDuration);
                float dimmerFadeOut = elapsed < dimmerFadeOutStart
                    ? 0f
                    : Mathf.Clamp01((elapsed - dimmerFadeOutStart) / RevealDimmerFadeOutDuration);
                float dimmerAlpha = RevealDimmerMaxAlpha * dimmerFadeIn * (1f - dimmerFadeOut);
                dimmer.color = new Color(0f, 0f, 0f, dimmerAlpha);

                for (int i = 0; i < states.Count; i++)
                {
                    UpdateRevealSlot(states[i], i, elapsed, dimmerAlpha);
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!skipRevealRequested)
            {
                // 큰 deltaTime으로 종료 시점을 한 번에 넘겼더라도 공개 처리를 보장한다.
                for (int i = 0; i < states.Count; i++)
                {
                    RevealSlotState state = states[i];
                    if (!state.revealed && state.slot != null && state.slot.IsRevealConcealed)
                    {
                        state.revealed = true;
                        state.slot.SetRevealConcealed(false, playRarityEffect: false);
                    }
                }
            }

            revealRoutine = null;
            CancelReveal();
            nextRerollAllowedTime = Mathf.Max(nextRerollAllowedTime, Time.unscaledTime + PostRevealRerollGuardDuration);
            RefreshShopUI();
        }

        private void UpdateRevealSlot(RevealSlotState state, int slotIndex, float elapsed, float dimmerAlpha)
        {
            if (elapsed < RevealChargeDuration)
            {
                // 0~0.9초 공통 충전 구간: 등급 차이를 드러내지 않고 흰 플래시, 흔들림, 충전 이펙트를 재생한다.
                float chargeProgress = Mathf.Clamp01(elapsed / RevealChargeDuration);
                float brightness = Mathf.SmoothStep(0.25f, 1f, chargeProgress);
                state.flashMaterial.SetColor(FlashColorId, new Color(brightness, brightness, brightness, 1f));

                float amplitude = Mathf.Lerp(1f, 5f, chargeProgress);
                state.cover.rectTransform.position = state.center + ComputeRevealShake(elapsed, slotIndex, amplitude);

                if (revealChargeFrames != null && revealChargeFrames.Length > 0)
                {
                    int chargeIndex = Mathf.FloorToInt(elapsed / RevealChargeFrameDuration) % revealChargeFrames.Length;
                    SetRevealEffectFrame(state.chargeImage, revealChargeFrames[chargeIndex], state.pixelScale, state.center);
                }
                else
                {
                    state.chargeImage.enabled = false;
                }

                state.foregroundImage.enabled = false;
                return;
            }

            state.chargeImage.enabled = false;

            if (elapsed < state.burstStart)
            {
                if (!state.isLegendary)
                {
                    // 영웅: 흰 덮개를 유지한 채 폭발 직전까지 흔들림을 이어간다.
                    state.flashMaterial.SetColor(FlashColorId, Color.white);
                    state.cover.rectTransform.position = state.center + ComputeRevealShake(elapsed, slotIndex, 5f);
                    state.foregroundImage.enabled = false;
                }
                else
                {
                    // 전설: 어두운 갈색 덮개로 전환 후 0.1초 정지했다가 균열 진행에 맞춰 흔들림을 강화한다.
                    state.flashMaterial.SetColor(FlashColorId, LegendaryHoldFlashColor);
                    if (elapsed < RevealLegendaryCrackStart)
                    {
                        state.cover.rectTransform.position = state.center;
                        state.foregroundImage.enabled = false;
                    }
                    else
                    {
                        float crackElapsed = elapsed - RevealLegendaryCrackStart;
                        float crackDuration = RevealLegendaryBurstStart - RevealLegendaryCrackStart;
                        float crackProgress = Mathf.Clamp01(crackElapsed / crackDuration);
                        float amplitude = Mathf.Lerp(1.5f, 7.5f, crackProgress);
                        Vector2 coverPosition = state.center + ComputeRevealShake(elapsed, slotIndex, amplitude);
                        state.cover.rectTransform.position = coverPosition;

                        if (revealCrackFrames != null && revealCrackFrames.Length > 0)
                        {
                            int crackIndex = Mathf.Min(
                                Mathf.FloorToInt(crackElapsed / RevealCrackFrameDuration),
                                revealCrackFrames.Length - 1);
                            SetRevealEffectFrame(state.foregroundImage, revealCrackFrames[crackIndex], state.pixelScale, coverPosition);
                        }
                        else
                        {
                            state.foregroundImage.enabled = false;
                        }
                    }
                }

                return;
            }

            // 폭발 구간: 흔들림을 멈추고 등급별 폭발 프레임을 순차 재생한다.
            state.cover.rectTransform.position = state.center;
            if (!state.revealed)
            {
                state.flashMaterial.SetColor(FlashColorId, state.isLegendary ? LegendaryHoldFlashColor : Color.white);
            }

            float burstElapsed = elapsed - state.burstStart;
            int burstIndex = Mathf.FloorToInt(burstElapsed / RevealBurstFrameDuration);

            if (!state.revealed && burstIndex >= state.revealOpenFrameIndex)
            {
                state.revealed = true;
                RestoreRevealSlotCover(state);
                if (state.slot != null && state.slot.IsRevealConcealed)
                {
                    state.slot.SetRevealConcealed(false, playRarityEffect: false);
                }
            }

            if (state.revealed && !state.coverHidden && dimmerAlpha <= 0f)
            {
                state.coverHidden = true;
                state.cover.gameObject.SetActive(false);
            }

            if (state.burstFrames != null && burstIndex >= 0 && burstIndex < state.burstFrames.Length)
            {
                SetRevealEffectFrame(state.foregroundImage, state.burstFrames[burstIndex], state.pixelScale, state.center);
            }
            else
            {
                state.foregroundImage.enabled = false;
            }
        }

        private static Vector2 ComputeRevealShake(float elapsed, int slotIndex, float amplitude)
        {
            if (amplitude <= 0f) return Vector2.zero;
            return new Vector2(
                Mathf.Sin(elapsed * 83f + slotIndex * 2f),
                Mathf.Sin(elapsed * 107f + slotIndex * 3f)) * amplitude;
        }

        private static void SetRevealEffectFrame(Image target, Sprite sprite, float pixelScale, Vector2 position)
        {
            if (target == null) return;
            if (sprite == null)
            {
                target.enabled = false;
                return;
            }

            target.sprite = sprite;
            target.rectTransform.sizeDelta = sprite.rect.size * pixelScale;
            target.rectTransform.position = position;
            target.enabled = true;
        }

        private static void RestoreRevealSlotCover(RevealSlotState state)
        {
            // 암전이 남아 있는 동안 먼저 공개된 슬롯이 어둡게 보이지 않도록 오버레이 덮개를 원래 색으로 유지한다.
            if (state.cover != null)
            {
                state.cover.material = null;
                state.cover.color = state.coverOriginalColor;
            }

            if (state.iconCover != null)
            {
                state.iconCover.material = null;
                state.iconCover.color = state.iconOriginalColor;
            }
        }

        private static RectTransform CreateRevealLayer(string objectName, Transform parent)
        {
            GameObject layerObject = new GameObject(objectName, typeof(RectTransform));
            layerObject.transform.SetParent(parent, false);
            RectTransform rect = layerObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image CreateRevealImage(string objectName, Transform parent)
        {
            GameObject visual = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            visual.transform.SetParent(parent, false);
            Image image = visual.GetComponent<Image>();
            image.raycastTarget = false;
            image.material = null;
            image.color = Color.white;
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.zero;
            return image;
        }

        private static void CopyRevealSprite(Image source, Image target, Material flashMaterial)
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
            target.color = source.color;
            target.material = flashMaterial;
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
            for (int i = 0; i < revealFlashMaterials.Count; i++)
            {
                if (revealFlashMaterials[i] != null) Destroy(revealFlashMaterials[i]);
            }
            revealFlashMaterials.Clear();
            skipRevealRequested = false;
            revealSkipAllowedTime = 0f;
            isRevealing = false;
        }

        private void OnDisable()
        {
            CancelReveal();
            orbPresentationView?.Cleanup();
            TooltipPanel.Instance?.HideTooltip();
        }
    }
}
