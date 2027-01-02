using System;
using System.Collections.Generic;
using UnityEngine;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Core.Systems;
using Nytherion.Core.Data;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Utils;
using Nytherion.Core.Enums;
using VContainer;

namespace Nytherion.Core.Managers
{
    /// <summary>
    /// 순수 인벤토리 데이터 관리 매니저
    /// UI 시스템과 분리되어 아이템의 추가, 제거, 이동, 저장 등의 로직 당담
    /// </summary>
    public class InventoryDataManager : BaseManager, IDataManager, IInventoryDataNotifier
    {
        public const int SlotsPerPage = 20;
        public const float EquipmentRefundRatio = 0.15f;

        // 마지막 페이지의 빈칸도 아이템을 보관할 수 있도록 페이지 단위로 확보한다.
        private static int GetPageSlotCapacity(int requiredSlots)
        {
            return Mathf.Max(1, Mathf.CeilToInt(requiredSlots / (float)SlotsPerPage)) * SlotsPerPage;
        }

        [Header("Inventory Settings")]
        [Tooltip("인벤토리의 최대 슬롯 개수를 지정")]
        [SerializeField] private int maxSlotCount = 100;

        public int MaxSlotCount => InventoryModel?.MaxSlots ?? maxSlotCount;

        /// <summary> 실제 인벤토리 데이터가 담겨있는 객체 </summary>
        public InventoryModel InventoryModel { get; private set; }

        /// <summary>
        /// 인벤토리 데이터에 변경이 발생하면 호출
        /// UI에서 활용하여 화면을 갱신
        /// </summary>
        public event Action<InventoryChangeData> OnDataChanged;

        private SaveLoadManager saveLoadManager;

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
            if (InventoryModel == null)
            {
                InventoryModel = new InventoryModel(GetPageSlotCapacity(maxSlotCount));
            }

            // InventoryModel의 이벤트를 데이터 변경 알림으로 변환
            InventoryModel.OnInventoryUpdated += HandleInventoryModelUpdate;
        }

        /// <summary>
        /// 모델이 확정한 변경 내용을 한 번만 전달한다.
        /// </summary>
        private void HandleInventoryModelUpdate(InventoryChangeData changeData)
        {
            NotifyDataChanged(changeData);
        }

        private void HandleInventoryModelUpdate()
        {
            // 일반적인 인벤토리 업데이트를 알림
            NotifyDataChanged(new InventoryChangeData
            {
                slotIndex = -1, // 전체 인벤토리 업데이트
                itemId = "",
                newCount = 0,
                changeType = InventoryChangeType.InventoryLoaded
            });
        }

        /* ==========================================================
         * 데이터 조작 메서드 (추가 / 제거 / 이동)
         * ========================================================== */

        /// <summary>
        /// 신규 아이템을 지급한다. 장비는 수량 전체를 수용할 때만 복제해 추가한다.
        /// </summary>
        /// <param name="itemData">추가할 아이템 데이터</param>
        /// <param name="count">추가할 수량</param>
        /// <returns>추가 성공 여부</returns>
        public bool AddItem(ItemData itemData, int count = 1)
        {
            if (!IsInitialized || itemData == null || count <= 0)
            {
                return false;
            }

            if (itemData is WeaponData weapon && !weapon.IsRuntimeAvailable)
            {
                return false;
            }
            
            // 장비 아이템인 경우 개별 복제본 생성하여 각각 추가
            if (itemData is EquipmentData equipmentAsset)
            {
                if (GetEmptySlotCount() < count) return false;

                var clones = new List<EquipmentData>(count);
                bool added = false;
                try
                {
                    for (int i = 0; i < count; i++)
                    {
                        EquipmentData clone = Instantiate(equipmentAsset);
                        clones.Add(clone);
                        clone.instanceId = Guid.NewGuid().ToString();
                        if (clone is WeaponData clonedWeapon)
                        {
                            clonedWeapon.ApplyRarityStats(clonedWeapon.ClampRarity(clonedWeapon.rarity));
                        }
                    }
                    added = InventoryModel.TryAddEquipmentInstancesWithoutNotify(clones);
                }
                finally
                {
                    if (!added)
                    {
                        foreach (EquipmentData clone in clones)
                        {
                            if (Application.isPlaying) Destroy(clone);
                            else DestroyImmediate(clone);
                        }
                    }
                }
                if (!added) return false;

                NotifyDataChanged(new InventoryChangeData
                {
                    slotIndex = -1,
                    itemId = itemData.ID,
                    newCount = count,
                    changeType = InventoryChangeType.ItemAdded
                });
                saveLoadManager?.SaveGame();
                return true;
            }

            // 중첩 가능한 일반 아이템 처리
            bool result = InventoryModel.AddItem(itemData, count);

            if (result)
            {
                if (saveLoadManager != null)
                {
                    saveLoadManager.SaveGame();
                }
            }
            return result;
        }

        /// <summary>
        /// 특정 슬롯에 아이템을 장제로 추가하거나 덮어쓴다
        /// </summary>
        public bool AddItemToSlot(ItemData itemData, int count, int slotIndex, bool forceOverwrite = false)
        {
            if (!IsInitialized || itemData == null) return false;
            if (itemData is WeaponData weapon && !weapon.IsRuntimeAvailable) return false;

            bool result = InventoryModel.AddItemToSlot(itemData, count, slotIndex, forceOverwrite);

            if (result)
            {
                if (saveLoadManager != null) saveLoadManager.SaveGame();
            }

            return result;
        }

        /// <summary>
        /// 아이템 ID를 기반으로 인벤토리에서 해당 아이템을 검색하여 제거
        /// </summary>
        /// <param name="itemId">제거할 아이템의 고유 ID</param>
        /// <param name="count">제거할 수량 (기본값 : 1)</param>
        /// <returns>제거 성공 여부</returns>
        public bool RemoveItem(string itemId, int count = 1)
        {
            if (!IsInitialized) return false;

            // ID로 아이템을 먼저 찾는다
            ItemData itemToRemove = null;
            for (int i = 0; i < InventoryModel.MaxSlots; i++)
            {
                (ItemData item, int count) slotData = InventoryModel.GetItemAt(i);
                if (slotData.item != null && slotData.item.ID == itemId)
                {
                    itemToRemove = slotData.item;
                    break;
                }
            }

            if (itemToRemove == null) return false;

            bool result = InventoryModel.RemoveItem(itemToRemove, count);

            if (result)
            {
                // 자동 저장 실행
                if (saveLoadManager != null)
                {
                    saveLoadManager.SaveGame();
                }
            }

            return result;
        }
        /// <summary>
        /// 특정 슬롯 인덱스를 지정하여 해당 슬롯의 아이템을 제거
        /// </summary>
        /// <param name="slotIndex">제거할 아이템이 있는 슬롯 인덱스</param>
        /// <param name="count">제거할 수량(기본값 : 1)</param>
        /// <returns>제거 성공 여부</returns>
        public bool RemoveItemFromSlot(int slotIndex, int count = 1)
        {
            if (!IsInitialized || count <= 0) return false;

            (ItemData item, int count) slot = InventoryModel.GetItemAt(slotIndex);
            if (slot.item == null || slot.count < count) return false;

            InventoryModel.RemoveItemFromSlot(slotIndex, count);

            return true;
        }

        
        /// <summary>
        /// 두 슬롯 간의 아이템 위치를 서로 바꾼다
        /// </summary>

        public bool SwapItems(int fromSlotIndex, int toSlotIndex)
        {
            if (!IsInitialized) return false;
            if (fromSlotIndex < 0 || fromSlotIndex >= InventoryModel.MaxSlots) return false;
            if (toSlotIndex < 0 || toSlotIndex >= InventoryModel.MaxSlots) return false;
            if (InventoryModel.IsDismantleReserved(fromSlotIndex) || InventoryModel.IsDismantleReserved(toSlotIndex)) return false;
            var source = InventoryModel.GetItemAt(fromSlotIndex);
            var target = InventoryModel.GetItemAt(toSlotIndex);
            if (fromSlotIndex == toSlotIndex || (source.item == target.item && source.count == target.count)) return false;

            InventoryModel.SwapItems(fromSlotIndex, toSlotIndex);

            return true;
        }

        /// <summary>
        /// 두 슬롯의 아이템 위치를 교환합니다.
        /// </summary>
        public bool MoveItem(int fromSlotIndex, int toSlotIndex)
        {
            return SwapItems(fromSlotIndex, toSlotIndex);
        }

        /// <summary> 인벤토리를 등급과 이름순으로 정렬하고 변경된 슬롯 순서를 저장한다. </summary>
        public bool SortItems()
        {
            if (!IsInitialized || InventoryModel == null) return false;
            if (!InventoryModel.SortByRarityAndName()) return false;

            if (saveLoadManager != null) saveLoadManager.SaveGame();
            return true;
        }

        public bool StageForDismantle(int slotIndex, ItemData expectedItem)
        {
            return IsInitialized && InventoryModel.StageForDismantle(slotIndex, expectedItem);
        }

        /// <summary> 선택한 등급 이하의 소지 장비를 분해 대기 칸에 추가한다. </summary>
        public int StageForDismantleUpToRarity(Rarity maxRarity)
        {
            return IsInitialized ? InventoryModel.StageForDismantleUpToRarity(maxRarity) : 0;
        }

        public List<(int slotIndex, EquipmentData item)> GetDismantleItems()
        {
            var items = new List<(int, EquipmentData)>();
            if (!IsInitialized) return items;
            foreach (int index in InventoryModel.DismantleSlots)
                if (InventoryModel.GetStoredItemAt(index).item is EquipmentData equipment) items.Add((index, equipment));
            return items;
        }

        public void ResetDismantle()
        {
            if (IsInitialized) InventoryModel.ResetDismantle();
        }

        public long GetDismantleGold(float valueRatio)
        {
            long total = 0;
            foreach (var entry in GetDismantleItems())
                total += Mathf.Max(0, Mathf.RoundToInt(entry.item.baseValue * valueRatio));
            return total;
        }

        public bool DismantleEquipment(CurrencyDataManager currencyManager, float valueRatio)
        {
            if (!IsInitialized || currencyManager == null || !currencyManager.IsInitialized ||
                GetDismantleItems().Count == 0 || float.IsNaN(valueRatio) || float.IsInfinity(valueRatio) || valueRatio < 0f)
                return false;
            long reward = GetDismantleGold(valueRatio);
            if (reward > int.MaxValue - (long)currencyManager.GetGold()) return false;

            InventoryModel.CompleteDismantleWithoutNotify();
            // 예상 금액과 실제 지급액을 일치시키고 골드 획득 유물·세트·초월 보정을 적용하지 않는다.
            if (reward > 0) currencyManager.AddUnmodifiedCurrency(CurrencyType.Gold, (int)reward, excludeGoldGainBonuses: true);
            HandleInventoryModelUpdate();
            saveLoadManager?.SaveGame();
            return true;
        }

        /* ==========================================================
         * 데이터 조회 메서드 (Get / 확인용)
         * ========================================================== */

        /// <summary> 특정 슬롯의 아이템 데이터와 수량을 반환 </summary>
        public (ItemData item, int count) GetSlot(int slotIndex)
        {
            return IsInitialized ? InventoryModel.GetItemAt(slotIndex) : (null, 0);
        }

        /// <summary> 특정 ID를 가진 아이템이 인벤토리에 총 몇개 있는지 계산하여 반환 </summary>
        public int GetItemCount(string itemId)
        {
            if (!IsInitialized) return 0;

            int totalCount = 0;
            for (int i = 0; i < InventoryModel.MaxSlots; i++)
            {
                var slot = InventoryModel.GetItemAt(i);
                if (slot.item != null && slot.item.ID == itemId)
                {
                    totalCount += slot.count;
                }
            }
            return totalCount;
        }
        /// <summary> 특정 아이템을 요구 수량 이상 보유하고 있는지 확인 </summary>
        public bool HasItem(string itemId, int requiredCount = 1)
        {
            return GetItemCount(itemId) >= requiredCount;
        }

        /// <summary> 비어있지 않은 모든 인벤토리 슬롯의 아이템 정보를 리스트로 반환 </summary>
        public List<(ItemData item, int count)> GetAllItems()
        {
            if (!IsInitialized) return new List<(ItemData, int)>();

            var items = new List<(ItemData, int)>();
            for (int i = 0; i < InventoryModel.MaxSlots; i++)
            {
                var slot = InventoryModel.GetItemAt(i);
                if (slot.item != null)
                {
                    items.Add(slot);
                }
            }
            return items;
        }

        /// <summary> 현재 아이템이 들어 있는 보관함 슬롯 개수를 반환 </summary>
        public int GetOccupiedSlotCount()
        {
            if (!IsInitialized || InventoryModel == null) return 0;

            int occupied = 0;
            for (int i = 0; i < InventoryModel.MaxSlots; i++)
            {
                if (InventoryModel.GetItemAt(i).item != null)
                {
                    occupied++;
                }
            }
            return occupied;
        }

        /// <summary> 현재 비어 있는 슬롯의 개수를 반환 </summary>
        public int GetEmptySlotCount()
        {
            if (!IsInitialized) return 0;

            int emptyCount = 0;
            for (int i = 0; i < InventoryModel.MaxSlots; i++)
            {
                var slot = InventoryModel.GetItemAt(i);
                if (slot.item == null && !InventoryModel.IsDismantleReserved(i))
                {
                    emptyCount++;
                }
            }
            return emptyCount;
        }

        /// <summary> 인벤토리가 가득 찼는지 여부를 반환 </summary>
        public bool IsFull()
        {
            return GetEmptySlotCount() == 0;
        }

        /// <summary> 테스트용 대량 지급 등에 필요한 인벤토리 공간을 확보한다. </summary>
        public void EnsureSlotCapacity(int requiredSlots)
        {
            if (!IsInitialized) return;
            InventoryModel.EnsureSlotCapacity(GetPageSlotCapacity(requiredSlots));
        }



        /* ==========================================================
         * 세이브 / 로드 관련 메서드
         * ========================================================== */
        public override void PopulateSaveData(SaveData saveData)
        {
            if (!IsInitialized) return;

            SaveLoadHelper.SafePopulateCollection(
                saveData,
                GetItemEntriesForSave(),
                (data, entries) => data.inventoryData = entries,
                nameof(InventoryDataManager)
            );
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            if(saveData?.inventoryData == null || !IsInitialized) return;

            // 확장 슬롯에 저장한 장비도 기존 세이브 형식 그대로 복원한다.
            int requiredSlots = MaxSlotCount;
            foreach (ItemEntry entry in saveData.inventoryData)
            {
                ItemData itemAsset = ItemDatabase.GetItemByID(entry.itemId);
                if (entry.slotIndex >= 0 && itemAsset != null &&
                    !(itemAsset is WeaponData weapon && !weapon.IsRuntimeAvailable))
                {
                    requiredSlots = Mathf.Max(requiredSlots, entry.slotIndex + 1);
                }
            }

            if (InventoryModel != null)
            {
                InventoryModel.OnInventoryUpdated -= HandleInventoryModelUpdate;
            }
            InventoryModel = new InventoryModel(GetPageSlotCapacity(requiredSlots));

            int loadedCount = 0;
            foreach (ItemEntry entry in saveData.inventoryData)
            {
                ItemData itemData = ItemDatabase.GetItemByID(entry.itemId);
                if (itemData is WeaponData disabledWeapon && !disabledWeapon.IsRuntimeAvailable)
                {
                    continue;
                }
                if (itemData != null && entry.slotIndex >= 0 && entry.slotIndex < MaxSlotCount)
                {
                    ItemData itemToLoad = itemData;

                    if (itemData is EquipmentData equipmentAsset)
                    {
                        EquipmentData clonedEquipment = Instantiate(equipmentAsset) as EquipmentData;
                        clonedEquipment.instanceId = entry.instanceId;
                        clonedEquipment.ApplyRarityStats(entry.rarity);
                        itemToLoad = clonedEquipment;
                    }

                    bool success = InventoryModel.AddItemToSlot(itemToLoad, entry.count, entry.slotIndex, true);
                    if (success)
                    {
                        loadedCount++;
                    }
                }
                else
                {
                    Debug.LogWarning($"[InventoryDataManager] 아이템 데이터 없음 또는 잘못된 슬롯: {entry.itemId}, 슬롯 {entry.slotIndex}");
                }
            }

            InventoryModel.OnInventoryUpdated += HandleInventoryModelUpdate;

            // 로드 완료 후 전체 UI 갱신 요청
            NotifyDataChanged(new InventoryChangeData
            {
                slotIndex = -1,
                itemId = "",
                newCount = 0,
                changeType = InventoryChangeType.InventoryLoaded
            });

        }

        /// <summary>
        /// 이미 등급과 스탯이 결정되어 생성된 장비 인스턴스를 그대로 인벤토리에 추가
        /// </summary>
        public bool AddEquipmentInstance(EquipmentData equipmentInstance)
        {
            if (!IsInitialized || equipmentInstance == null) return false;
            if (equipmentInstance is WeaponData weapon && !weapon.IsRuntimeAvailable) return false;
            if (equipmentInstance is WeaponData weaponData && !weaponData.HasAppliedRarityStats)
            {
                weaponData.ApplyRarityStats(weaponData.ClampRarity(weaponData.rarity));
            }
            if (string.IsNullOrEmpty(equipmentInstance.instanceId))
            {
                equipmentInstance.instanceId = System.Guid.NewGuid().ToString();
            }

            bool result = InventoryModel.AddItem(equipmentInstance, 1);
            if (result)
            {
                if (saveLoadManager != null) saveLoadManager.SaveGame();
            }
            return result;
        }

        /// <summary>
        /// 생성된 장비 인스턴스 여러 개를 한꺼번에 추가하고 필요 시 마지막에 한 번만 저장한다.
        /// 전부 추가하거나 전부 실패한다.
        /// </summary>
        public bool AddEquipmentInstances(
            IReadOnlyList<EquipmentData> equipmentInstances,
            out List<int> addedSlotIndices,
            bool saveImmediately = true,
            bool notify = true)
        {
            addedSlotIndices = new List<int>();
            if (!IsInitialized || equipmentInstances == null || equipmentInstances.Count == 0)
            {
                return false;
            }

            if (GetEmptySlotCount() < equipmentInstances.Count)
            {
                return false;
            }

            for (int i = 0; i < equipmentInstances.Count; i++)
            {
                EquipmentData equipmentInstance = equipmentInstances[i];
                if (equipmentInstance == null) return false;
                if (equipmentInstance is WeaponData weapon && !weapon.IsRuntimeAvailable) return false;
                if (equipmentInstance is WeaponData weaponData && !weaponData.HasAppliedRarityStats)
                {
                    weaponData.ApplyRarityStats(weaponData.ClampRarity(weaponData.rarity));
                }
                if (string.IsNullOrEmpty(equipmentInstance.instanceId))
                {
                    equipmentInstance.instanceId = System.Guid.NewGuid().ToString();
                }
            }

            if (!InventoryModel.TryAddEquipmentInstancesWithoutNotify(equipmentInstances, addedSlotIndices))
            {
                addedSlotIndices.Clear();
                return false;
            }

            if (notify)
            {
                NotifyDataChanged(new InventoryChangeData
                {
                    slotIndex = -1,
                    itemId = string.Empty,
                    newCount = equipmentInstances.Count,
                    changeType = InventoryChangeType.ItemAdded
                });
            }

            if (saveImmediately && saveLoadManager != null)
            {
                saveLoadManager.SaveGame();
            }

            return true;
        }

        /// <summary>
        /// 원자적 거래 도중 실패 시 방금 추가한 슬롯들을 되돌린다.
        /// </summary>
        internal void RollbackAddedEquipmentSlots(IReadOnlyList<int> slotIndices, bool notify = true)
        {
            if (!IsInitialized || InventoryModel == null || slotIndices == null || slotIndices.Count == 0)
            {
                return;
            }

            InventoryModel.ClearSlotsWithoutNotify(slotIndices);
            if (notify)
            {
                HandleInventoryModelUpdate();
            }
        }

        /// <summary> 인벤토리와 장착 데이터가 모두 확정된 뒤 한 번 알리고 저장한다. </summary>
        internal void CompleteEquipmentTransfer(int slotIndex)
        {
            try
            {
                var slot = GetSlot(slotIndex);
                NotifyDataChanged(new InventoryChangeData
                {
                    slotIndex = slotIndex,
                    itemId = slot.item?.ID ?? "",
                    newCount = slot.count,
                    changeType = slot.item == null ? InventoryChangeType.SlotCleared : InventoryChangeType.ItemAdded
                });
            }
            finally
            {
                // 연속 교체도 직전 저장 쿨다운에 막히지 않게 최종 상태를 기록한다.
                saveLoadManager?.ForceSaveGame();
            }
        }

        /// <summary>
        /// 세이브 시스템에 전달하기 위해 현재 인벤토리 상태를 리스트로 변환
        /// </summary>
        private List<ItemEntry> GetItemEntriesForSave()
        {
            List<ItemEntry> entries = new List<ItemEntry>();

            for (int i = 0; i < MaxSlotCount; i++)
            {
                // 분해를 확정하지 않은 장비는 기존 저장 형식으로 원래 슬롯에 보존한다.
                (ItemData item, int count) slot = InventoryModel.GetStoredItemAt(i);
                if (slot.item != null)
                {
                    string savedInstanceId = "";
                    Rarity savedRarity = Rarity.Common;
                    if (slot.item is EquipmentData equipmentData)
                    {
                        if (!string.IsNullOrEmpty(equipmentData.instanceId))
                        {
                            savedInstanceId = equipmentData.instanceId;
                        }
                        savedRarity = equipmentData.rarity;
                    }

                    entries.Add(new ItemEntry
                    {
                        slotIndex = i,
                        itemId = slot.item.ID,
                        count = slot.count,
                        instanceId = savedInstanceId,
                        rarity = savedRarity
                    });
                }
            }

            return entries;
        }

        /// <summary>
        /// 내부적으로 데이터 변경 이벤트를 발생
        /// </summary>
        private void NotifyDataChanged(InventoryChangeData changeData)
        {
            OnDataChanged?.Invoke(changeData);
        }

        protected override void OnDestroy()
        {
            if (InventoryModel != null)
            {
                InventoryModel.OnInventoryUpdated -= HandleInventoryModelUpdate;
            }
            base.OnDestroy();
        }
    }
}
