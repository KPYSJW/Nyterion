using System;
using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Systems;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Shop;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Relics;
using UnityEngine;
using VContainer;

namespace Nytherion.Core.Managers
{
    public enum ShopDrawFailureReason
    {
        None,
        InsufficientInventorySpace,
        InsufficientGold,
        InsufficientToken,
        Busy,
        Other
    }

    public readonly struct ShopDrawResult
    {
        public readonly bool Success;
        public readonly ShopDrawFailureReason FailureReason;
        public readonly IReadOnlyList<EquipmentData> DrawnEquipment;
        public readonly int SpentAmount;
        public readonly CurrencyType SpentCurrency;
        public readonly bool CouponApplied;

        public ShopDrawResult(
            bool success,
            ShopDrawFailureReason failureReason,
            IReadOnlyList<EquipmentData> drawnEquipment,
            int spentAmount,
            CurrencyType spentCurrency,
            bool couponApplied)
        {
            Success = success;
            FailureReason = failureReason;
            DrawnEquipment = drawnEquipment;
            SpentAmount = spentAmount;
            SpentCurrency = spentCurrency;
            CouponApplied = couponApplied;
        }

        public static ShopDrawResult Failed(ShopDrawFailureReason reason)
        {
            return new ShopDrawResult(false, reason, Array.Empty<EquipmentData>(), 0, CurrencyType.Gold, false);
        }

        public static ShopDrawResult Succeeded(
            IReadOnlyList<EquipmentData> drawnEquipment,
            int spentAmount,
            CurrencyType spentCurrency,
            bool couponApplied)
        {
            return new ShopDrawResult(true, ShopDrawFailureReason.None, drawnEquipment, spentAmount, spentCurrency, couponApplied);
        }
    }

    public class ShopManager : BaseManager
    {
        public const int DrawCount = 5;
        public const float CouponDiscountRatio = 0.15f;
        public const int RerollCostIncrement = 50;
        public const string CouponRelicId = "CouponPiece";

        private static readonly int[] ChapterBaseRerollCosts = { 300, 400, 500, 600 };

        public bool IsShopOpen { get; private set; }
        [Header("Shop Settings")]
        [SerializeField] private List<ShopData> allShopDataAssets;

        private readonly Dictionary<string, List<ShopItemData>> runtimeShopInventories = new();
        private bool hasLoadedSaveData = false;
        private bool isDrawing = false;

        private CurrencyDataManager currencyDataManager;
        private SaveLoadManager saveLoadManager;
        private StageManager stageManager;
        private InventoryDataManager inventoryDataManager;
        private RelicManager relicManager;
        private IProgressionManager progressionManager;
        private int rerollCount = 0;

        /// <summary>테스트에서 지급 커밋 직전 실패를 주입하기 위한 내부 훅.</summary>
        internal Action BeforeCommitForTest;

        public int CurrentChapter => stageManager != null && stageManager.CurrentStage != null
            ? stageManager.CurrentStage.chapterNumber
            : 1;

        public int CurrentRerollCost => GetGoldDrawCost(CurrentChapter, rerollCount, HasActiveCouponRelic());
        public int CurrentBaseRerollCost => GetGoldDrawCost(CurrentChapter, rerollCount, false);
        public int RerollCount => rerollCount;
        public int AdvancedRerollTokenCost => 1;
        public bool IsDrawing => isDrawing;

        public event Action OnStockChanged;

        [Inject]
        public void Construct(
            CurrencyDataManager currencyDataManager,
            SaveLoadManager saveLoadManager,
            StageManager stageManager,
            InventoryDataManager inventoryDataManager,
            RelicManager relicManager,
            IProgressionManager progressionManager)
        {
            this.currencyDataManager = currencyDataManager;
            this.saveLoadManager = saveLoadManager;
            this.inventoryDataManager = inventoryDataManager;
            this.relicManager = relicManager;
            this.progressionManager = progressionManager;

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

        public static int GetGoldDrawCost(int chapterNumber, int drawRerollCount, bool hasCoupon)
        {
            int chapterIndex = Mathf.Clamp(chapterNumber - 1, 0, ChapterBaseRerollCosts.Length - 1);
            int baseCost = ChapterBaseRerollCosts[chapterIndex] + Mathf.Max(0, drawRerollCount) * RerollCostIncrement;
            return hasCoupon ? Mathf.RoundToInt(baseCost * (1f - CouponDiscountRatio)) : baseCost;
        }

        public bool HasActiveCouponRelic()
        {
            RelicManager activeRelicManager = relicManager != null
                ? relicManager
                : DataLifetimeScope.Instance?.GetDataManager<RelicManager>();

            if (activeRelicManager == null)
            {
                return false;
            }

            foreach (KeyValuePair<string, Vector2Int> pair in activeRelicManager.GetPlacedBlocks())
            {
                RelicBlock block = activeRelicManager.GetBlockAt(pair.Value.y, pair.Value.x);
                if (block != null &&
                    block.RelicId == CouponRelicId &&
                    block.SourceData != null &&
                    !block.SourceData.isDisabled)
                {
                    return true;
                }
            }

            return false;
        }

        protected override void OnInitializeInternal()
        {
            InitializeShopInventories();
        }

        private void InitializeShopInventories(bool forceInit = false)
        {
            // 무료 진열을 제거해 시작·불러오기 시 공짜 장비를 생성하지 않는다.
            if (forceInit || !hasLoadedSaveData)
            {
                runtimeShopInventories.Clear();
            }
        }

        public void ResetRerollCount()
        {
            rerollCount = 0;
            OnStockChanged?.Invoke();
        }

        internal Dictionary<Rarity, int> GetRarityWeightsForChapter(int chapter)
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

        internal static Dictionary<Rarity, int> GetAdvancedRarityWeights()
        {
            return new Dictionary<Rarity, int>
            {
                { Rarity.Common, 0 },
                { Rarity.Uncommon, 20 },
                { Rarity.Rare, 45 },
                { Rarity.Epic, 25 },
                { Rarity.Legendary, 10 }
            };
        }

        public ShopDrawResult DrawEquipment(bool isAdvanced)
        {
            if (isDrawing)
            {
                return ShopDrawResult.Failed(ShopDrawFailureReason.Busy);
            }

            isDrawing = true;
            List<EquipmentData> drawnEquipment = null;
            List<int> addedSlotIndices = null;
            bool currencySpent = false;
            int spentAmount = 0;
            CurrencyType spentCurrency = isAdvanced ? CurrencyType.Token : CurrencyType.Gold;
            int previousRerollCount = rerollCount;

            try
            {
                if (inventoryDataManager == null || !inventoryDataManager.IsInitialized ||
                    currencyDataManager == null || !currencyDataManager.IsInitialized)
                {
                    Debug.LogError("[ShopManager] 뽑기에 필요한 인벤토리 또는 재화 매니저가 초기화되지 않았습니다.");
                    return ShopDrawResult.Failed(ShopDrawFailureReason.Other);
                }

                // 1. 빈칸 5개 확인
                if (inventoryDataManager.GetEmptySlotCount() < DrawCount)
                {
                    return ShopDrawResult.Failed(ShopDrawFailureReason.InsufficientInventorySpace);
                }

                // 2. 재화 확인 (쿠폰 할인 적용은 한곳에서만 계산)
                bool hasCoupon = HasActiveCouponRelic();
                if (isAdvanced)
                {
                    spentAmount = AdvancedRerollTokenCost;
                    if (!currencyDataManager.HasCurrency(CurrencyType.Token, spentAmount))
                    {
                        return ShopDrawResult.Failed(ShopDrawFailureReason.InsufficientToken);
                    }
                }
                else
                {
                    spentAmount = GetGoldDrawCost(CurrentChapter, rerollCount, hasCoupon);
                    if (!currencyDataManager.HasCurrency(CurrencyType.Gold, spentAmount))
                    {
                        return ShopDrawResult.Failed(ShopDrawFailureReason.InsufficientGold);
                    }
                }

                // 3. 장비 5개 생성
                Dictionary<Rarity, int> weights = isAdvanced
                    ? GetAdvancedRarityWeights()
                    : GetRarityWeightsForChapter(CurrentChapter);

                drawnEquipment = RollEquipmentWithWeights(weights, DrawCount);
                if (drawnEquipment == null || drawnEquipment.Count != DrawCount)
                {
                    DestroyEquipmentClones(drawnEquipment);
                    return ShopDrawResult.Failed(ShopDrawFailureReason.Other);
                }

                // 4. 재화 차감(저장 보류) + 장비 5개 일괄 추가(저장 보류)
                if (!currencyDataManager.SpendCurrency(spentCurrency, spentAmount, saveImmediately: false))
                {
                    DestroyEquipmentClones(drawnEquipment);
                    return ShopDrawResult.Failed(isAdvanced
                        ? ShopDrawFailureReason.InsufficientToken
                        : ShopDrawFailureReason.InsufficientGold);
                }
                currencySpent = true;

                if (!inventoryDataManager.AddEquipmentInstances(drawnEquipment, out addedSlotIndices, saveImmediately: false))
                {
                    currencyDataManager.RefundCurrencyWithoutSave(spentCurrency, spentAmount);
                    currencySpent = false;
                    DestroyEquipmentClones(drawnEquipment);
                    return ShopDrawResult.Failed(ShopDrawFailureReason.InsufficientInventorySpace);
                }

                // 테스트 실패 주입 지점 (추가·차감 직후 예외 발생 시 완전 롤백 검증용)
                BeforeCommitForTest?.Invoke();

                if (!isAdvanced)
                {
                    rerollCount++;
                }

                // 쿠폰 조각 장착 상태로 뽑기 성공 시(골드·고급 모두) 받은 장비 수만큼 업적 집계
                if (hasCoupon)
                {
                    progressionManager?.ProcessAction(ProgressionType.BuyShopItem, drawnEquipment.Count);
                }

                OnStockChanged?.Invoke();

                // 5. 마지막에 저장 한 번
                saveLoadManager?.SaveGame();

                return ShopDrawResult.Succeeded(drawnEquipment, spentAmount, spentCurrency, !isAdvanced && hasCoupon);
            }
            catch (Exception error)
            {
                Debug.LogError($"[ShopManager] 장비 뽑기 처리 중 오류로 롤백합니다: {error.Message}");
                rerollCount = previousRerollCount;

                if (addedSlotIndices != null && addedSlotIndices.Count > 0)
                {
                    inventoryDataManager?.RollbackAddedEquipmentSlots(addedSlotIndices);
                }

                if (currencySpent && spentAmount > 0)
                {
                    currencyDataManager?.RefundCurrencyWithoutSave(spentCurrency, spentAmount);
                }

                DestroyEquipmentClones(drawnEquipment);
                return ShopDrawResult.Failed(ShopDrawFailureReason.Other);
            }
            finally
            {
                isDrawing = false;
            }
        }

        internal List<EquipmentData> RollEquipmentWithWeights(Dictionary<Rarity, int> rarityWeights, int count = DrawCount)
        {
            if (rarityWeights == null || count <= 0) return null;

            List<EquipmentData> equipmentPool = ItemDatabase.GetAllItems()
                .OfType<EquipmentData>()
                .Where(equipment => !(equipment is WeaponData weapon) || weapon.IsRuntimeAvailable)
                .ToList();

            if (equipmentPool.Count == 0)
            {
                Debug.LogError("[ShopManager] ItemDatabase에 사용 가능한 장비(EquipmentData)가 없습니다.");
                return null;
            }

            int totalWeight = 0;
            foreach (KeyValuePair<Rarity, int> pair in rarityWeights)
            {
                totalWeight += pair.Value;
            }

            if (totalWeight <= 0)
            {
                Debug.LogError("[ShopManager] 등급 가중치 합계가 0 이하입니다.");
                return null;
            }

            List<EquipmentData> rolled = new List<EquipmentData>(count);
            HashSet<int> selectedIndices = new HashSet<int>();

            try
            {
                for (int i = 0; i < count; i++)
                {
                    int randomVal = UnityEngine.Random.Range(0, totalWeight);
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
                        poolIndex = unselectedEligibleIndices[UnityEngine.Random.Range(0, unselectedEligibleIndices.Count)];
                    }
                    else if (eligibleIndices.Count > 0)
                    {
                        poolIndex = eligibleIndices[UnityEngine.Random.Range(0, eligibleIndices.Count)];
                    }
                    else
                    {
                        poolIndex = UnityEngine.Random.Range(0, equipmentPool.Count);
                    }

                    selectedIndices.Add(poolIndex);
                    EquipmentData originalEquipment = equipmentPool[poolIndex];

                    EquipmentData clonedEquipment = Instantiate(originalEquipment);
                    clonedEquipment.instanceId = Guid.NewGuid().ToString();
                    clonedEquipment.ApplyRarityStats(chosenRarity);
                    rolled.Add(clonedEquipment);
                }

                return rolled;
            }
            catch
            {
                DestroyEquipmentClones(rolled);
                throw;
            }
        }

        private static void DestroyEquipmentClones(List<EquipmentData> clones)
        {
            if (clones == null) return;
            for (int i = 0; i < clones.Count; i++)
            {
                if (clones[i] == null) continue;
                if (Application.isPlaying) Destroy(clones[i]);
                else DestroyImmediate(clones[i]);
            }
            clones.Clear();
        }

        public bool RerollShop(string shopName, bool isFree = false)
        {
            if (isFree)
            {
                return false;
            }

            return DrawEquipment(false).Success;
        }

        public bool RerollShopAdvanced(string shopName, int tokenCost = 1)
        {
            return DrawEquipment(true).Success;
        }

        public List<ShopItemData> GetShopItems(string shopName)
        {
            if (!string.IsNullOrEmpty(shopName) && runtimeShopInventories.TryGetValue(shopName, out var items))
            {
                return items;
            }
            return null;
        }

        public void RecordPurchase(string shopName, string shopItemId, int amountToBuy = 1)
        {
            if (string.IsNullOrEmpty(shopName)) return;
            if (runtimeShopInventories.TryGetValue(shopName, out var items))
            {
                var shopItem = items.FirstOrDefault(i => i.shopItemId == shopItemId);
                if (shopItem == null || shopItem.isUnlimited) return;

                if (shopItem.stock > 0)
                {
                    shopItem.stock--;
                    OnStockChanged?.Invoke();
                    saveLoadManager?.SaveGame();
                }
            }
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            saveData.shopRerollCount = rerollCount;

            SaveLoadHelper.SafePopulateCollection(
                saveData,
                new List<ShopStockState>(),
                (data, stocks) => data.shopStockData = stocks,
                nameof(ShopManager)
            );
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            if (saveData != null)
            {
                rerollCount = Mathf.Max(0, saveData.shopRerollCount);
            }

            runtimeShopInventories.Clear();
            // 옛 저장의 shopStockData는 오류 없이 읽고 버리며 아무것도 지급하지 않는다.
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

            return $"{base.GetStatusInfo()}, Shops: {totalShops}, Total Items: {totalItems}, RerollCount: {rerollCount}";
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
