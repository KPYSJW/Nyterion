using System;
using System.Collections.Generic;
using UnityEngine;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Relics;
using VContainer;
using VContainer.Unity;

namespace Nytherion.Core.Managers
{
    public enum GachaType
    {
        Weapon,
        Relic
    }

    public enum RelicDrawFailureReason
    {
        None,
        InsufficientToken,
        EmptyPool,
        Busy,
        Other
    }

    public readonly struct RelicDrawEntry
    {
        public readonly RelicData Relic;
        public readonly bool IsNew;
        public readonly int RefundGold;

        public RelicDrawEntry(RelicData relic, bool isNew, int refundGold)
        {
            Relic = relic;
            IsNew = isNew;
            RefundGold = refundGold;
        }
    }

    public readonly struct RelicDrawResult
    {
        public readonly bool Success;
        public readonly RelicDrawFailureReason FailureReason;
        public readonly IReadOnlyList<RelicDrawEntry> Entries;
        public readonly int SpentTokens;

        public RelicDrawResult(
            bool success,
            RelicDrawFailureReason failureReason,
            IReadOnlyList<RelicDrawEntry> entries,
            int spentTokens)
        {
            Success = success;
            FailureReason = failureReason;
            Entries = entries;
            SpentTokens = spentTokens;
        }

        public static RelicDrawResult Failed(RelicDrawFailureReason reason)
        {
            return new RelicDrawResult(false, reason, Array.Empty<RelicDrawEntry>(), 0);
        }

        public static RelicDrawResult Succeeded(IReadOnlyList<RelicDrawEntry> entries, int spentTokens)
        {
            return new RelicDrawResult(true, RelicDrawFailureReason.None, entries, spentTokens);
        }
    }

    /// <summary>
    /// 무기와 각인(유물) 가챠를 전담하는 매니저 클래스 (스킬 가챠는 각인 시스템으로 통합되어 제거됨)
    /// </summary>
    public class GachaManager : BaseManager, IInitializable, ISaveable
    {
        [Header("장비 뽑기 테이블")]
        [SerializeField] private GachaTableSO weaponGachaTable;

        [Header("각인 뽑기 테이블")]
        [SerializeField] private GachaTableSO relicGachaTable;

        private CurrencyDataManager currencyDataManager;
        private InventoryDataManager inventoryDataManager;
        private RelicManager relicManager;
        private IProgressionManager progressionManager;
        private SaveLoadManager saveLoadManager;
        private bool isDrawing;

        /// <summary>테스트에서 지급 커밋 직전 실패를 주입하기 위한 내부 훅.</summary>
        internal Action BeforeCommitForTest;

        public bool IsDrawing => isDrawing;
        public GachaTableSO RelicGachaTable => relicGachaTable;

        [Inject]
        public void Construct(
            CurrencyDataManager currencyDataManager,
            InventoryDataManager inventoryDataManager,
            RelicManager relicManager,
            IProgressionManager progressionManager,
            SaveLoadManager saveLoadManager = null)
        {
            this.currencyDataManager = currencyDataManager;
            this.inventoryDataManager = inventoryDataManager;
            this.relicManager = relicManager;
            this.progressionManager = progressionManager;
            this.saveLoadManager = saveLoadManager;
        }

        public override void Initialize()
        {
            if (weaponGachaTable == null || relicGachaTable == null)
            {
                Debug.LogError("[GachaManager] GachaTables(Weapon/Relic)이 완전히 할당되지 않았습니다.");
            }
        }

        public override void PopulateSaveData(SaveData saveData) { }
        public override void LoadFromSaveData(SaveData saveData) { }

        /// <summary>
        /// 지정된 가챠 타입과 수량만큼 아이템을 가챠 테이블에서 추첨하여 지급
        /// </summary>
        public List<ScriptableObject> TryDrawItems(GachaType type, int count)
        {
            if (currencyDataManager.GetCurrency(CurrencyType.Token) < count)
            {
                Debug.LogWarning($"[GachaManager] 토큰 부족. 현재 토큰: {currencyDataManager.GetCurrency(CurrencyType.Token)}, 필요 토큰: {count}");
                return null;
            }

            if (type == GachaType.Weapon && inventoryDataManager.GetEmptySlotCount() < count)
            {
                Debug.LogWarning("[GachaManager] 인벤토리가 가득 찼습니다.");
                return null;
            }

            GachaTableSO currentTable = null;
            switch (type)
            {
                case GachaType.Weapon: currentTable = weaponGachaTable; break;
                case GachaType.Relic: currentTable = relicGachaTable; break;
            }

            if (currentTable == null)
            {
                Debug.LogError($"[GachaManager] Gacha Table({type})이 설정되지 않았습니다.");
                return null;
            }

            System.Func<ScriptableObject, bool> validationCheck = IsRuntimeAvailable;

            if (currentTable.DrawItem(validationCheck) == null)
            {
                Debug.LogWarning($"[GachaManager] {type} 풀에 해금된 아이템이 없어 뽑기를 진행할 수 없습니다. (토큰 미차감)");
                return null;
            }

            currencyDataManager.SpendCurrency(CurrencyType.Token, count);

            List<ScriptableObject> drawnItems = new List<ScriptableObject>();

            for (int i = 0; i < count; i++)
            {
                ScriptableObject item = currentTable.DrawItem(validationCheck);

                if (item != null)
                {
                    drawnItems.Add(item);
                    ProcessDrawnItem(item);
                }
            }

            return drawnItems;
        }

        /// <summary>
        /// 지정된 가챠 타입과 수량만큼 아이템을 가챠 테이블에서 추첨하여 반환 (인벤토리에 즉시 지급하지 않고 리스트만 반환)
        /// </summary>
        public List<ScriptableObject> TryDrawItemsOnly(GachaType type, int count)
        {
            if (currencyDataManager.GetCurrency(CurrencyType.Token) < count)
            {
                Debug.LogWarning($"[GachaManager] 토큰 부족. 현재 토큰: {currencyDataManager.GetCurrency(CurrencyType.Token)}, 필요 토큰: {count}");
                return null;
            }

            GachaTableSO currentTable = null;
            switch (type)
            {
                case GachaType.Weapon: currentTable = weaponGachaTable; break;
                case GachaType.Relic: currentTable = relicGachaTable; break;
            }

            if (currentTable == null)
            {
                Debug.LogError($"[GachaManager] Gacha Table({type})이 설정되지 않았습니다.");
                return null;
            }

            System.Func<ScriptableObject, bool> validationCheck = IsRuntimeAvailable;

            if (currentTable.DrawItem(validationCheck) == null)
            {
                Debug.LogWarning($"[GachaManager] {type} 풀에 해금된 아이템이 없어 뽑기를 진행할 수 없습니다. (토큰 미차감)");
                return null;
            }

            currencyDataManager.SpendCurrency(CurrencyType.Token, count);

            List<ScriptableObject> drawnItems = new List<ScriptableObject>();

            for (int i = 0; i < count; i++)
            {
                ScriptableObject item = currentTable.DrawItem(validationCheck);

                if (item != null)
                {
                    drawnItems.Add(item);
                }
            }

            return drawnItems;
        }

        /// <summary>
        /// 유물 n개를 한 번에 추첨해 즉시 보관함 지급(중복 시 골드 환급) 후 마지막에 한 번 저장한다.
        /// 추첨 실패 또는 지급 중 예외 발생 시 토큰·추가 유물·환급 골드를 모두 되돌리고 저장하지 않는다.
        /// </summary>
        public RelicDrawResult DrawRelics(int count)
        {
            if (isDrawing)
            {
                return RelicDrawResult.Failed(RelicDrawFailureReason.Busy);
            }

            if (count <= 0)
            {
                return RelicDrawResult.Failed(RelicDrawFailureReason.Other);
            }

            isDrawing = true;
            bool stateModified = false;
            int initialTokens = 0;
            int initialGold = 0;
            List<RelicBlock> initialStorageSnapshot = null;

            try
            {
                if (currencyDataManager == null || !currencyDataManager.IsInitialized ||
                    relicManager == null || !relicManager.IsInitialized ||
                    relicGachaTable == null)
                {
                    Debug.LogError("[GachaManager] 유물 뽑기에 필요한 매니저 또는 테이블이 초기화되지 않았습니다.");
                    return RelicDrawResult.Failed(RelicDrawFailureReason.Other);
                }

                // 1. 토큰 보유량 확인
                if (!currencyDataManager.HasCurrency(CurrencyType.Token, count))
                {
                    return RelicDrawResult.Failed(RelicDrawFailureReason.InsufficientToken);
                }

                // 2. 토큰을 쓰기 전에 n개를 모두 추첨 (하나라도 비면 아무것도 바꾸지 않고 실패)
                var rolledRelics = new List<RelicData>(count);
                for (int i = 0; i < count; i++)
                {
                    ScriptableObject item = relicGachaTable.DrawItem(
                        candidate => candidate is RelicData && IsRuntimeAvailable(candidate));
                    if (!(item is RelicData relic))
                    {
                        return RelicDrawResult.Failed(RelicDrawFailureReason.EmptyPool);
                    }
                    rolledRelics.Add(relic);
                }

                // 지급 직전 전체 상태 스냅샷 (알림 리스너 예외 포함 모든 중단 지점에서 완전 복구)
                initialTokens = currencyDataManager.GetCurrency(CurrencyType.Token);
                initialGold = currencyDataManager.GetCurrency(CurrencyType.Gold);
                initialStorageSnapshot = relicManager.SnapshotStorageBlocks();

                // 3. 토큰 차감 (저장 보류)
                stateModified = true;
                if (!currencyDataManager.SpendCurrency(CurrencyType.Token, count, saveImmediately: false))
                {
                    stateModified = false;
                    return RelicDrawResult.Failed(RelicDrawFailureReason.InsufficientToken);
                }

                // 4. n개 순차 지급 및 중복 환급 (저장 보류)
                var entries = new List<RelicDrawEntry>(count);
                for (int i = 0; i < rolledRelics.Count; i++)
                {
                    RelicData relic = rolledRelics[i];
                    if (!relicManager.AddNewRelicToStorageWithResult(
                        relic,
                        refundDuplicateAsGold: true,
                        requestSave: false,
                        out bool isNew,
                        out int refundGold,
                        out _))
                    {
                        throw new InvalidOperationException($"유물 지급 실패: {relic?.relicName}");
                    }

                    entries.Add(new RelicDrawEntry(relic, isNew, refundGold));
                }

                // 테스트 실패 주입 지점 (지급 직후 예외 발생 시 완전 롤백 검증용)
                BeforeCommitForTest?.Invoke();

                // 5. 마지막에 저장 한 번
                saveLoadManager?.SaveGame();

                return RelicDrawResult.Succeeded(entries, count);
            }
            catch (Exception error)
            {
                Debug.LogError($"[GachaManager] 유물 뽑기 처리 중 오류로 롤백합니다: {error.Message}");

                if (stateModified)
                {
                    relicManager?.RestoreStorageBlocksSnapshot(initialStorageSnapshot);
                    currencyDataManager?.RestoreCurrencyWithoutSave(CurrencyType.Gold, initialGold);
                    currencyDataManager?.RestoreCurrencyWithoutSave(CurrencyType.Token, initialTokens);
                }

                return RelicDrawResult.Failed(RelicDrawFailureReason.Other);
            }
            finally
            {
                isDrawing = false;
            }
        }

        public List<ScriptableObject> DrawFreeBossRelics(int count)
        {
            var result = new List<ScriptableObject>();
            if (relicGachaTable == null) return result;
            for (int i = 0; i < Mathf.Clamp(count, 1, 3); i++)
            {
                var item = relicGachaTable.DrawItem(candidate => candidate is RelicData && IsRuntimeAvailable(candidate));
                if (item == null) return new List<ScriptableObject>();
                result.Add(item);
            }
            return result;
        }

        public RelicData FindBossRewardRelic(string id)
        {
            if (relicGachaTable?.gachaPools == null) return null;
            foreach (var pool in relicGachaTable.gachaPools)
            {
                if (pool?.items == null) continue;
                foreach (var entry in pool.items)
                    if (entry.item is RelicData relic && relic.relicName == id) return relic;
            }
            return null;
        }

        private void ProcessDrawnItem(ScriptableObject item)
        {
            if (item is WeaponData weapon)
            {
                inventoryDataManager.AddItem(weapon);
            }
            else if (item is RelicData relic)
            {
                relicManager.AddNewRelicToStorage(relic);
            }
        }

        private bool IsRuntimeAvailable(ScriptableObject item)
        {
            if (item is Nytherion.Data.ScriptableObjects.Skill.SkillData skill)
            {
                return skill.IsRuntimeAvailable;
            }

            if (item is WeaponData weapon)
            {
                return weapon.IsRuntimeAvailable;
            }

            if (item is RelicData relic)
            {
                return relic.IsRuntimeAvailable && progressionManager != null && progressionManager.IsRelicUnlocked(relic);
            }

            return item != null;
        }
    }
}
