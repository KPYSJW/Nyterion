using System;
using System.Collections.Generic;
using UnityEngine;
using Nytherion.Core.Data;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Enums;
using VContainer;
using Nytherion.GamePlay.Relics;
using Nytherion.Core.Systems;

namespace Nytherion.Core.Managers
{
    /// <summary>
    /// 순수 통화 데이터 관리 매니저
    /// UI 관련 기능 없이 데이터 로직만 담당
    /// </summary>
    public class CurrencyDataManager : BaseManager, IDataManager, ICurrencyDataNotifier
    {
        [Header("Currency Settings")]
        [SerializeField] private int initialGold = 100;
        [SerializeField] private int initialTokens = 3;

        private Dictionary<CurrencyType, int> currencies;

        private SaveLoadManager saveLoadManager;
        private RelicManager cachedRelicManager;

        private bool isLoadingFromSave = false;

        public event Action<CurrencyChangeData> OnDataChanged;

        protected override void Awake()
        {
            base.Awake();
        }

        [Inject]
        public void Construct(SaveLoadManager saveLoadManager)
        {
            this.saveLoadManager = saveLoadManager;
        }

        protected override void OnInitializeInternal()
        {
            InitializeCurrencies();
        }

        private void InitializeCurrencies()
        {
            currencies = new Dictionary<CurrencyType, int>
            {
                { CurrencyType.Gold, initialGold },
                { CurrencyType.Token, initialTokens }
            };
        }

        public bool AddCurrency(CurrencyType currencyType, int amount)
        {
            return AddCurrencyInternal(currencyType, amount, true, false, true, isLoadingFromSave);
        }

        /// <summary>
        /// 세트·초월 효과가 이미 계산한 추가 통화나 분해·판매 환급 통화를 지급한다.
        /// 기존 유물의 골드 획득 보정을 다시 적용하지 않아 보너스 재귀를 방지한다.
        /// </summary>
        public bool AddUnmodifiedCurrency(CurrencyType currencyType, int amount, bool excludeGoldGainBonuses = false, bool requestSave = true)
        {
            return AddCurrencyInternal(currencyType, amount, false, excludeGoldGainBonuses, requestSave, isLoadingFromSave);
        }

        /// <summary>
        /// 원자적 거래 롤백 시 차감한 재화를 저장·보너스·알림 부작용 없이 복구한다.
        /// </summary>
        public bool RefundCurrencyWithoutSave(CurrencyType currencyType, int amount)
        {
            return AddCurrencyInternal(currencyType, amount, false, true, false, true);
        }

        /// <summary>
        /// 원자적 거래 롤백 시 재화를 지정된 이전 값으로 저장·보너스·비무음 알림 없이 복원한다.
        /// </summary>
        public bool RestoreCurrencyWithoutSave(CurrencyType currencyType, int targetAmount)
        {
            if (!IsInitialized || targetAmount < 0) return false;

            int oldAmount = GetCurrency(currencyType);
            if (oldAmount == targetAmount) return true;

            currencies[currencyType] = targetAmount;

            try
            {
                NotifyDataChanged(new CurrencyChangeData
                {
                    currencyType = currencyType,
                    oldAmount = oldAmount,
                    newAmount = targetAmount,
                    changeAmount = targetAmount - oldAmount,
                    isSilent = true,
                    excludeGoldGainBonuses = true
                });
            }
            catch (Exception error)
            {
                Debug.LogError($"[CurrencyDataManager] 롤백 복원 알림 중 예외 무시: {error.Message}");
            }
            return true;
        }

        private bool AddCurrencyInternal(
            CurrencyType currencyType,
            int amount,
            bool applyRelicBonuses,
            bool excludeGoldGainBonuses,
            bool requestSave,
            bool silentNotification)
        {
            if (!IsInitialized || amount <= 0) return false;

            if (applyRelicBonuses && currencyType == CurrencyType.Gold && !isLoadingFromSave)
            {
                if (cachedRelicManager == null)
                    cachedRelicManager = UnityEngine.Object.FindObjectOfType<RelicManager>();
                RelicManager relicManager = cachedRelicManager;
                if (relicManager != null)
                {
                    RelicBlock gemPile = null;
                    RelicBlock treasureMap = null;
                    RelicBlock luckyCoin = null;
                    foreach (KeyValuePair<string, Vector2Int> pair in relicManager.GetPlacedBlocks())
                    {
                        RelicBlock block = relicManager.GetBlockAt(pair.Value.y, pair.Value.x);
                        if (block == null || block.SourceData == null || block.SourceData.isDisabled) continue;
                        switch (block.RelicId)
                        {
                            case "Gem Pile": if (gemPile == null) gemPile = block; break;
                            case "Treasure Map": if (treasureMap == null) treasureMap = block; break;
                            case "Lucky Coin": if (luckyCoin == null) luckyCoin = block; break;
                        }
                    }
                    // 1. 보석 무더기 (Gem Pile) 효과: 골드 획득 시 10% 확률로 획득량 2배
                    if (gemPile != null)
                    {
                        if (UnityEngine.Random.Range(0, 100) < 10)
                        {
                            amount *= 2;
                            if (GameManager.IsVerboseLogging()) Debug.Log("[CurrencyDataManager] 보석 무더기(Gem Pile) 효과 발동! 획득 골드 2배!");
                        }
                    }

                    // 2. 보물지도 (TreasureMap) 효과: 골드 획득 시 고정 추가 획득 (+5, 레벨당 +2)
                    if (treasureMap != null)
                    {
                        int extraGold = 5 + Mathf.Max(0, treasureMap.SourceData.level - 1) * 2;
                        amount += extraGold;
                        if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 보물지도(TreasureMap) 효과 발동! 골드 +{extraGold} 추가 획득!");
                    }

                    // 3. 행운의 주화 (LuckyCoin) 효과: 모든 골드 획득량 퍼센트 증가 (+25%, 레벨당 +5%)
                    if (luckyCoin != null)
                    {
                        float goldBonus = 0.25f + Mathf.Max(0, luckyCoin.SourceData.level - 1) * 0.05f;
                        float multiplier = 1f + Mathf.Min(goldBonus, 0.5f);
                        amount = Mathf.RoundToInt(amount * multiplier);
                        if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 행운의 주화(LuckyCoin) 효과 발동! 획득 골드 {multiplier * 100}%로 증가!");
                    }
                }
            }

            int oldAmount = GetCurrency(currencyType);
            int newAmount = oldAmount + amount;

            currencies[currencyType] = newAmount;

            NotifyDataChanged(new CurrencyChangeData
            {
                currencyType = currencyType,
                oldAmount = oldAmount,
                newAmount = newAmount,
                changeAmount = amount,
                isSilent = silentNotification,
                excludeGoldGainBonuses = excludeGoldGainBonuses
            });

            if (requestSave && saveLoadManager != null && !isLoadingFromSave)
            {
                saveLoadManager.RequestDeferredSave();
            }
            return true;
        }

        public bool SpendCurrency(CurrencyType currencyType, int amount, bool saveImmediately = true)
        {
            if (!IsInitialized || amount <= 0) return false;

            int oldAmount = GetCurrency(currencyType);

            if (oldAmount < amount)
            {
                Debug.LogWarning($"[CurrencyDataManager] {currencyType} 부족: 필요 {amount}, 보유 {oldAmount}");
                return false;
            }

            int newAmount = oldAmount - amount;
            currencies[currencyType] = newAmount;

            NotifyDataChanged(new CurrencyChangeData
            {
                currencyType = currencyType,
                oldAmount = oldAmount,
                newAmount = newAmount,
                changeAmount = -amount,
                isSilent = isLoadingFromSave
            });

            if (saveImmediately && saveLoadManager != null && !isLoadingFromSave)
            {
                saveLoadManager.SaveGame();
            }
            return true;
        }

        public bool SetCurrency(CurrencyType currencyType, int amount)
        {
            if (!IsInitialized || amount < 0) return false;

            int oldAmount = GetCurrency(currencyType);
            currencies[currencyType] = amount;

            NotifyDataChanged(new CurrencyChangeData
            {
                currencyType = currencyType,
                oldAmount = oldAmount,
                newAmount = amount,
                changeAmount = amount - oldAmount,
                isSilent = isLoadingFromSave
            });

            if (saveLoadManager != null && !isLoadingFromSave)
            {
                saveLoadManager.SaveGame();
            }
            return true;
        }

        public int GetCurrency(CurrencyType currencyType)
        {
            if (!IsInitialized || !currencies.ContainsKey(currencyType))
                return 0;

            return currencies[currencyType];
        }

        public bool HasCurrency(CurrencyType currencyType, int requiredAmount)
        {
            return IsInitialized && GetCurrency(currencyType) >= requiredAmount;
        }

        public Dictionary<CurrencyType, int> GetAllCurrencies()
        {
            return IsInitialized ? new Dictionary<CurrencyType, int>(currencies) : new Dictionary<CurrencyType, int>();
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            if (!IsInitialized) return;

            saveData.currencyTypes.Clear();
            saveData.currencyAmounts.Clear();

            if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 저장할 통화 데이터: {currencies.Count}개 항목");

            foreach (var kvp in currencies)
            {
                saveData.currencyTypes.Add(kvp.Key);
                saveData.currencyAmounts.Add(kvp.Value);

                if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 저장: {kvp.Key} = {kvp.Value}");
            }
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            isLoadingFromSave = true;

            try
            {
                if (saveData == null || saveData.currencyTypes == null || saveData.currencyAmounts == null || saveData.currencyTypes.Count == 0)
                {
                    if (GameManager.IsVerboseLogging()) Debug.Log("[CurrencyDataManager] 저장 데이터가 없어 초기값으로 설정");
                    InitializeCurrencies();
                }
                else
                {
                    if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 저장된 통화 데이터 로드: {saveData.currencyTypes.Count}개 항목");

                    currencies = new Dictionary<CurrencyType, int>();

                    for (int i = 0; i < saveData.currencyTypes.Count && i < saveData.currencyAmounts.Count; i++)
                    {
                        var currencyType = saveData.currencyTypes[i];
                        var amount = saveData.currencyAmounts[i];
                        currencies[currencyType] = amount;

                        if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 로드: {currencyType} = {amount}");
                    }

                    if (!currencies.ContainsKey(CurrencyType.Gold))
                    {
                        currencies[CurrencyType.Gold] = initialGold;
                        if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 골드 키가 없어 초기값 설정: {initialGold}");
                    }

                    if (!currencies.ContainsKey(CurrencyType.Token))
                    {
                        currencies[CurrencyType.Token] = initialTokens;
                        if (GameManager.IsVerboseLogging()) Debug.Log($"[CurrencyDataManager] 토큰 키가 없어 초기값 설정: {initialTokens}");
                    }
                }

                foreach (var kvp in currencies)
                {
                    NotifyDataChanged(new CurrencyChangeData
                    {
                        currencyType = kvp.Key,
                        oldAmount = 0,
                        newAmount = kvp.Value,
                        changeAmount = kvp.Value,
                        isSilent = true // 로딩 시에는 항상 silent
                    });
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[CurrencyDataManager] 로드 중 오류 발생: {e.Message}");
                InitializeCurrencies();
            }
            finally
            {
                isLoadingFromSave = false;
            }
        }

        public void AddGold(int amount) => AddCurrency(CurrencyType.Gold, amount);
        public void AddTokens(int amount) => AddCurrency(CurrencyType.Token, amount);
        public int GetGold() => GetCurrency(CurrencyType.Gold);
        public int GetTokens() => GetCurrency(CurrencyType.Token);

        /// <summary>
        /// 게임 오버(사망) 초기화 시 기본 재화(Gold)를 0으로 초기화
        /// 영구 재화(Token)는 초기화되지 않는다
        /// </summary>
        public void ResetBasicCurrencies()
        {
            if (!IsInitialized) return;

            SetCurrency(CurrencyType.Gold, 0);

            if (GameManager.IsVerboseLogging())
                Debug.Log("[CurrencyDataManager] 사망/재시작으로 인해 기본 재화(Gold)가 0으로 초기화되었습니다.");
        }

        private void NotifyDataChanged(CurrencyChangeData changeData)
        {
            OnDataChanged?.Invoke(changeData);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
        }
    }
}
