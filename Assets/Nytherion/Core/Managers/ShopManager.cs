using Nytherion.Core.Data;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Shop;
using Nytherion.Core.Systems;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;

namespace Nytherion.Core.Managers
{
    public class ShopManager : BaseManager
    {
        public bool IsShopOpen { get; private set; }
        [Header("Shop Settings")]
        [SerializeField] private List<ShopData> allShopDataAssets;

        private Dictionary<string, List<ShopItemData>> runtimeShopInventories = new();
        private bool hasLoadedSaveData = false;

        private CurrencyDataManager currencyDataManager;
        private SaveLoadManager saveLoadManager;
        private StageManager stageManager;
        private int rerollCount = 0;

        private static readonly int[] ChapterBaseRerollCosts = { 80, 160, 300, 500 };

        public int CurrentRerollCost
        {
            get
            {
                int currentChapter = stageManager != null && stageManager.CurrentStage != null ? stageManager.CurrentStage.chapterNumber : 1;
                int chapterIndex = Mathf.Clamp(currentChapter - 1, 0, ChapterBaseRerollCosts.Length - 1);
                int baseCost = ChapterBaseRerollCosts[chapterIndex];
                int increment = baseCost / 2;
                return baseCost + (rerollCount * increment);
            }
        }
        public int RerollCount => rerollCount;

        public event System.Action OnStockChanged;

        [Inject]
        public void Construct(CurrencyDataManager currencyDataManager, SaveLoadManager saveLoadManager, StageManager stageManager)
        {
            this.currencyDataManager = currencyDataManager;
            this.saveLoadManager = saveLoadManager;

            if (this.stageManager != null)
            {
                this.stageManager.OnChapterChanged -= ResetRerollCount;
            }
            this.stageManager = stageManager;
            if (this.stageManager != null)
            {
                this.stageManager.OnChapterChanged += ResetRerollCount;
            }
        }

        protected override void OnInitializeInternal()
        {
            InitializeShopInventories();
        }

        private void InitializeShopInventories(bool forceInit = false)
        {
            if (allShopDataAssets == null || allShopDataAssets.Count == 0)
            {
                return;
            }

            // 강제 초기화이거나 저장 데이터가 로드되지 않았을 때만 초기화
            if (forceInit || !hasLoadedSaveData)
            {
                runtimeShopInventories.Clear();

                try
                {
                    foreach (ShopData shopDataAsset in allShopDataAssets)
                    {
                        if (shopDataAsset == null)
                        {
                            continue;
                        }

                        // 최초 로딩 시 무료(isFree=true)로 5개 장비 무작위 리롤 생성하여 진열
                        RerollShop(shopDataAsset.shopName, true);
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[ShopManager] Error initializing shop inventories: {e.Message}");
                }
            }
        }

        public void ResetRerollCount()
        {
            rerollCount = 0;
            OnStockChanged?.Invoke();
        }

        public int AdvancedRerollTokenCost => 1;

        private Dictionary<Rarity, int> GetRarityWeightsForChapter(int chapter)
        {
            switch (chapter)
            {
                case 1:
                    return new Dictionary<Rarity, int>
                    {
                        { Rarity.Common, 55 },
                        { Rarity.Uncommon, 31 },
                        { Rarity.Rare, 10 },
                        { Rarity.Epic, 3 },
                        { Rarity.Legendary, 1 }
                    };
                case 2:
                    return new Dictionary<Rarity, int>
                    {
                        { Rarity.Common, 47 },
                        { Rarity.Uncommon, 33 },
                        { Rarity.Rare, 13 },
                        { Rarity.Epic, 5 },
                        { Rarity.Legendary, 2 }
                    };
                default:
                    return new Dictionary<Rarity, int>
                    {
                        { Rarity.Common, 40 },
                        { Rarity.Uncommon, 35 },
                        { Rarity.Rare, 15 },
                        { Rarity.Epic, 7 },
                        { Rarity.Legendary, 3 }
                    };
            }
        }

        public bool RerollShop(string shopName, bool isFree = false)
        {
            int currentChapter = stageManager != null && stageManager.CurrentStage != null ? stageManager.CurrentStage.chapterNumber : 1;
            Dictionary<Rarity, int> normalWeights = GetRarityWeightsForChapter(currentChapter);

            if (!isFree)
            {
                if (currencyDataManager == null)
                {
                    Debug.LogError("[ShopManager] CurrencyDataManager가 주입되지 않았습니다.");
                    return false;
                }

                int cost = CurrentRerollCost;
                if (currencyDataManager.GetCurrency(CurrencyType.Gold) < cost)
                {
                    Debug.LogWarning($"[ShopManager] 골드 부족. 현재 골드: {currencyDataManager.GetCurrency(CurrencyType.Gold)}, 필요 골드: {cost}");
                    return false;
                }

                currencyDataManager.SpendCurrency(CurrencyType.Gold, cost);
                rerollCount++;
            }

            return RerollShopWithWeights(shopName, normalWeights, isFree);
        }

        public bool RerollShopAdvanced(string shopName, int tokenCost = 1)
        {
            if (string.IsNullOrEmpty(shopName)) return false;

            if (currencyDataManager == null)
            {
                Debug.LogError("[ShopManager] CurrencyDataManager가 주입되지 않았습니다.");
                return false;
            }

            if (currencyDataManager.GetCurrency(CurrencyType.Token) < tokenCost)
            {
                Debug.LogWarning($"[ShopManager] 가챠 토큰 부족. 현재 토큰: {currencyDataManager.GetCurrency(CurrencyType.Token)}, 필요 토큰: {tokenCost}");
                return false;
            }

            currencyDataManager.SpendCurrency(CurrencyType.Token, tokenCost);

            // 고급 리롤 등급 확률 가중치 설정 (Common 0%, Uncommon 20%, Rare 45%, Epic 25%, Legendary 10%)
            Dictionary<Rarity, int> advancedWeights = new Dictionary<Rarity, int>
            {
                { Rarity.Common, 0 },
                { Rarity.Uncommon, 20 },
                { Rarity.Rare, 45 },
                { Rarity.Epic, 25 },
                { Rarity.Legendary, 10 }
            };

            return RerollShopWithWeights(shopName, advancedWeights, false);
        }

        private bool RerollShopWithWeights(string shopName, Dictionary<Rarity, int> rarityWeights, bool isFree)
        {
            if (string.IsNullOrEmpty(shopName)) return false;

            // 장비 아이템 데이터베이스 가져오기
            List<EquipmentData> equipmentPool = ItemDatabase.GetAllItems()
                .OfType<EquipmentData>()
                .Where(equipment => !(equipment is WeaponData weapon) || weapon.IsRuntimeAvailable)
                .ToList();

            if (equipmentPool.Count == 0)
            {
                Debug.LogError("[ShopManager] ItemDatabase에 사용 가능한 장비(EquipmentData)가 없습니다.");
                return false;
            }

            List<ShopItemData> newItems = new List<ShopItemData>();

            int totalWeight = 0;
            foreach (KeyValuePair<Rarity, int> pair in rarityWeights)
            {
                totalWeight += pair.Value;
            }

            // 상품 진열 시 중복 장비를 방지하기 위한 해시셋
            HashSet<int> selectedIndices = new HashSet<int>();

            for (int i = 0; i < 5; i++)
            {
                // 등급 추첨
                int randomVal = Random.Range(0, totalWeight);
                Rarity chosenRarity = Rarity.Common;
                int currentSum = 0;
                foreach (KeyValuePair<Rarity, int> pair in rarityWeights)
                {
                    currentSum += pair.Value;
                    if (randomVal < currentSum)
                    {
                        chosenRarity = pair.Key;
                        break;
                    }
                }

                // 추첨된 등급에 등장할 수 있는 장비만 후보로 추려 최소 등급 제약을 지킵니다.
                List<int> eligibleIndices = new List<int>(equipmentPool.Count);
                List<int> unselectedEligibleIndices = new List<int>(equipmentPool.Count);
                for (int idx = 0; idx < equipmentPool.Count; idx++)
                {
                    if (equipmentPool[idx] is WeaponData weapon && !weapon.SupportsRarity(chosenRarity))
                    {
                        continue;
                    }

                    eligibleIndices.Add(idx);
                    if (!selectedIndices.Contains(idx))
                    {
                        unselectedEligibleIndices.Add(idx);
                    }
                }

                int poolIndex;
                if (unselectedEligibleIndices.Count > 0)
                {
                    poolIndex = unselectedEligibleIndices[Random.Range(0, unselectedEligibleIndices.Count)];
                }
                else if (eligibleIndices.Count > 0)
                {
                    poolIndex = eligibleIndices[Random.Range(0, eligibleIndices.Count)];
                }
                else
                {
                    // 모든 장비의 최소 등급이 추첨 등급보다 높을 때만 전체 풀에서 보정합니다.
                    poolIndex = Random.Range(0, equipmentPool.Count);
                }

                selectedIndices.Add(poolIndex);
                EquipmentData originalEquipment = equipmentPool[poolIndex];

                // 장비 인스턴스 복제 및 등급별 스탯과 가격 보정 적용
                EquipmentData clonedEquipment = Instantiate(originalEquipment);
                clonedEquipment.instanceId = System.Guid.NewGuid().ToString();
                clonedEquipment.ApplyRarityStats(chosenRarity);

                ShopItemData shopItem = new ShopItemData
                {
                    shopItemId = System.Guid.NewGuid().ToString(),
                    item = clonedEquipment,
                    price = clonedEquipment.baseValue,
                    stock = 1,
                    isUnlimited = false
                };

                newItems.Add(shopItem);
            }

            runtimeShopInventories[shopName] = newItems;

            OnStockChanged?.Invoke();

            if (saveLoadManager != null && !isFree)
            {
                saveLoadManager.SaveGame();
            }

            return true;
        }

        public List<ShopItemData> GetShopItems(string shopName)
        {
            if (runtimeShopInventories.TryGetValue(shopName, out var items))
            {
                return items;
            }
            return null;
        }

        public void RecordPurchase(string shopName, string shopItemId, int amountToBuy = 1)
        {
            if (runtimeShopInventories.TryGetValue(shopName, out var items))
            {
                var shopItem = items.FirstOrDefault(i => i.shopItemId == shopItemId);
                if (shopItem == null)
                {
                    return;
                }

                if (shopItem.isUnlimited)
                {
                    return;
                }

                if (shopItem.stock > 0)
                {
                    shopItem.stock--;

                    OnStockChanged?.Invoke();

                    if (saveLoadManager != null)
                    {
                        saveLoadManager.SaveGame();
                    }
                }
                else
                {
                    Debug.LogWarning($"[ShopManager] '{shopItem.item.itemName}' 재고가 이미 0입니다. 구매 불가.");
                }
            }
        }

        private List<ShopStockState> GetShopStockForSave()
        {
            var stockStates = new List<ShopStockState>();
            foreach (var shopInventoryPair in runtimeShopInventories)
            {
                foreach (var item in shopInventoryPair.Value)
                {
                    stockStates.Add(new ShopStockState
                    {
                        shopName = shopInventoryPair.Key,
                        shopItemId = item.shopItemId,
                        itemId = item.item.ID,
                        rarity = (item.item is EquipmentData eq) ? eq.rarity : Rarity.Common,
                        price = item.price,
                        remainingStock = item.stock,
                        isUnlimited = item.isUnlimited
                    });
                }
            }
            return stockStates;
        }

        private void LoadShopStockFromSave(List<ShopStockState> savedStocks)
        {
            if (savedStocks == null || savedStocks.Count == 0)
            {
                Debug.Log("[ShopManager] LoadShopStockFromSave: savedStocks가 비어있음");
                return;
            }

            runtimeShopInventories.Clear();

            foreach (var savedItem in savedStocks)
            {
                if (string.IsNullOrEmpty(savedItem.shopName) || string.IsNullOrEmpty(savedItem.itemId))
                {
                    continue;
                }

                ItemData itemAsset = ItemDatabase.GetItemByID(savedItem.itemId);
                if (itemAsset == null)
                {
                    Debug.LogWarning($"[ShopManager] 로드 실패: ItemDatabase에 아이템({savedItem.itemId})이 없습니다.");
                    continue;
                }

                if (itemAsset is WeaponData weapon && !weapon.IsRuntimeAvailable)
                {
                    continue;
                }

                ItemData itemInstance = itemAsset;

                if (itemAsset is EquipmentData equipmentAsset)
                {
                    EquipmentData clonedEquipment = Instantiate(equipmentAsset);
                    clonedEquipment.instanceId = System.Guid.NewGuid().ToString();
                    clonedEquipment.ApplyRarityStats(savedItem.rarity);
                    itemInstance = clonedEquipment;
                }

                ShopItemData restoredItem = new ShopItemData
                {
                    shopItemId = savedItem.shopItemId,
                    item = itemInstance,
                    price = savedItem.price,
                    stock = savedItem.remainingStock,
                    isUnlimited = savedItem.isUnlimited
                };

                if (!runtimeShopInventories.ContainsKey(savedItem.shopName))
                {
                    runtimeShopInventories[savedItem.shopName] = new List<ShopItemData>();
                }
                runtimeShopInventories[savedItem.shopName].Add(restoredItem);
            }

            OnStockChanged?.Invoke();
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            saveData.shopRerollCount = rerollCount;
            var stockData = GetShopStockForSave();

            SaveLoadHelper.SafePopulateCollection(
                saveData,
                stockData,
                (data, stocks) => data.shopStockData = stocks,
                nameof(ShopManager)
            );
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            if (saveData != null)
            {
                rerollCount = saveData.shopRerollCount;
            }

            InitializeShopInventories(true);

            if (saveData?.shopStockData != null && saveData.shopStockData.Count > 0)
            {
                SaveLoadHelper.SafeLoadCollection(
                    saveData,
                    data => data?.shopStockData,
                    LoadShopStockFromSave,
                    nameof(ShopManager)
                );
            }

            hasLoadedSaveData = true;
        }

        public void SetShopState(bool isOpen)
        {
            IsShopOpen = isOpen;
        }

        public bool ShopExists(string shopName)
        {
            return !string.IsNullOrEmpty(shopName) && runtimeShopInventories.ContainsKey(shopName);
        }

        public List<string> GetAllShopNames()
        {
            return new List<string>(runtimeShopInventories.Keys);
        }

        public bool IsItemSoldOut(string shopName, string shopItemId)
        {
            if (!ShopExists(shopName)) return true;

            var shopItem = runtimeShopInventories[shopName]
                .FirstOrDefault(item => item.shopItemId == shopItemId);

            return shopItem != null && !shopItem.isUnlimited && shopItem.stock <= 0;
        }

        public override string GetStatusInfo()
        {
            int totalShops = runtimeShopInventories.Count;
            int totalItems = runtimeShopInventories.Values.Sum(items => items.Count);

            return $"{base.GetStatusInfo()}, Shops: {totalShops}, Total Items: {totalItems}";
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (stageManager != null)
            {
                stageManager.OnChapterChanged -= ResetRerollCount;
            }
            OnStockChanged = null;
            runtimeShopInventories?.Clear();
        }
    }
}
