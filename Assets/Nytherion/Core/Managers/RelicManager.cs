using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Relics;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.Linq;
using Nytherion.Core.Data;
using Nytherion.Core.Interfaces;
using VContainer;
using VContainer.Unity;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Core.Systems;
using Nytherion.Core.Enums;

namespace Nytherion.Core.Managers
{
    public class RelicManager : BaseManager
    {
        public const int MaxEquippedRelics = 15;

        [Header("Database")]
        [SerializeField] private RelicDatabaseSO relicDatabaseSO;

        [Header("분해 보상")]
        [SerializeField] private RelicDismantleRewards dismantleRewards;
        private readonly HashSet<string> dismantleBlockIds = new HashSet<string>();
        private SaveLoadManager saveLoadManager;
        private CurrencyDataManager currencyDataManager;

        [Inject]
        public void Construct(SaveLoadManager saveLoadManager, CurrencyDataManager currencyDataManager)
        {
            this.saveLoadManager = saveLoadManager;
            this.currencyDataManager = currencyDataManager;
        }

        [Header("Grid Settings")]
        [SerializeField] private int gridRows = 5;
        [SerializeField] private int gridColumns = 5;
        public int GridRows => gridRows;
        public int GridColumns => gridColumns;
        public int EquippedRelicCount => placedBlockPositions?.Count ?? 0;

        public event Action OnRelicStateChanged;

        private RelicGrid logicGrid;
        private Dictionary<string, RelicData> relicDatabase;
        private List<RelicBlock> storageBlocks;
        private Dictionary<string, Vector2Int> placedBlockPositions;

        private RelicBlock currentlyDraggedBlock;
        private bool isDraggingFromGrid;
        private Vector2Int dragStartPosition;
        private int dragStartRotation;

        public bool IsBeingDragged(RelicBlock block) => block == currentlyDraggedBlock;

        public event Action<RelicData, bool> OnRelicEquippedStateChanged;

        protected override void Awake()
        {
            base.Awake();
            logicGrid = new RelicGrid(gridRows, gridColumns);
            relicDatabase = new Dictionary<string, RelicData>();
            storageBlocks = new List<RelicBlock>();
            placedBlockPositions = new Dictionary<string, Vector2Int>();
        }

        protected override void OnInitializeInternal()
        {
            LoadRelicDatabaseFromSO();
        }

        #region 드래그 앤 드롭 관리

        public void StartDraggingFromGrid(RelicBlock block, Vector2Int gridPosition)
        {
            if (block == null || currentlyDraggedBlock != null) return;
            currentlyDraggedBlock = block;
            isDraggingFromGrid = true;
            dragStartPosition = gridPosition;
            dragStartRotation = block.RotationState;

            logicGrid.ClearBlockAt(gridPosition.y, gridPosition.x);
            placedBlockPositions.Remove(block.BlockId);

            // 그리드 영향권에서 벗어나는 순간 상태 초기화
            block.ResetLevel();

            RefreshRelicLogic();

            if (block.SourceData != null)
            {
                OnRelicEquippedStateChanged?.Invoke(block.SourceData, false);
            }
            OnRelicStateChanged?.Invoke();
        }

        public void StartDraggingFromStorage(RelicBlock block)
        {
            if (block == null || currentlyDraggedBlock != null || !storageBlocks.Contains(block) || IsStagedForDismantle(block)) return;
            currentlyDraggedBlock = block;
            isDraggingFromGrid = false;
            dragStartRotation = block.RotationState;

            // 드롭이 확정될 때까지 목록에 남겨 원래 보관 슬롯과 저장 순서를 유지한다.

            // 혹시 남아있을 수 있는 상태 초기화
            block.ResetLevel();

            OnRelicStateChanged?.Invoke();
        }

        public bool UnequipFromGrid(RelicBlock block, Vector2Int gridPosition)
        {
            if (block == null || currentlyDraggedBlock != null || logicGrid == null) return false;

            RelicBlock placedBlock = logicGrid.GetBlockAt(gridPosition.y, gridPosition.x);
            if (placedBlock == null || placedBlock.BlockId != block.BlockId) return false;

            logicGrid.ClearBlockAt(gridPosition.y, gridPosition.x);
            placedBlockPositions.Remove(block.BlockId);

            block.ResetLevel();
            MoveToStorage(block);
            RefreshRelicLogic();

            if (block.SourceData != null)
            {
                OnRelicEquippedStateChanged?.Invoke(block.SourceData, false);
            }

            OnRelicStateChanged?.Invoke();
            return true;
        }

        public void EndDrag(Vector2Int? dropGridPosition, int? dropStorageIndex = null)
        {
            if (currentlyDraggedBlock == null) return;

            if (dropGridPosition.HasValue &&
                logicGrid.CanPlaceBlock(dropGridPosition.Value.y, dropGridPosition.Value.x) &&
                EquippedRelicCount < MaxEquippedRelics)
            {
                storageBlocks.Remove(currentlyDraggedBlock);
                PlaceBlockOnGrid(currentlyDraggedBlock, dropGridPosition.Value);
            }
            else if (!dropGridPosition.HasValue && dropStorageIndex.HasValue)
            {
                // 대상 슬롯의 순번에 삽입하고 기존 유물은 뒷순번으로 민다.
                storageBlocks.Remove(currentlyDraggedBlock);
                int index = Mathf.Clamp(dropStorageIndex.Value, 0, storageBlocks.Count);
                storageBlocks.Insert(index, currentlyDraggedBlock);
            }
            else
            {
                ReturnDraggedBlockToOrigin();
            }

            RefreshRelicLogic();
            currentlyDraggedBlock = null;
            OnRelicStateChanged?.Invoke();
        }
        public void RotateDraggedBlock()
        {
            if (currentlyDraggedBlock != null)
            {
                currentlyDraggedBlock.Rotate();
                OnRelicStateChanged?.Invoke();
            }
        }
        #endregion

        #region 내부 로직 메서드

        private void PlaceBlockOnGrid(RelicBlock block, Vector2Int position)
        {
            if (block == null || logicGrid == null) return;

            if (EquippedRelicCount >= MaxEquippedRelics)
            {
                MoveToStorage(block);
                return;
            }

            logicGrid.PlaceBlock(block, position.y, position.x);
            placedBlockPositions.Add(block.BlockId, position);

            if (block.SourceData != null)
            {
                OnRelicEquippedStateChanged?.Invoke(block.SourceData, true);
            }
        }

        private void ReturnDraggedBlockToOrigin()
        {
            currentlyDraggedBlock.SetRotationState(dragStartRotation);
            if (isDraggingFromGrid)
            {
                PlaceBlockOnGrid(currentlyDraggedBlock, dragStartPosition);
            }
            else
            {
                MoveToStorage(currentlyDraggedBlock);
            }
        }

        private void MoveToStorage(RelicBlock block)
        {
            if (!storageBlocks.Any(b => b.BlockId == block.BlockId))
            {
                storageBlocks.Add(block);
            }
        }

        public InfluenceType GetInfluenceAt(int row, int col)
        {
            return logicGrid?.GetInfluenceAt(row, col) ?? InfluenceType.None;
        }

        /// <summary>
        /// 보드에 장착된 각인 중 같은 시너지 시리즈에 속하는 개수를 반환한다.
        /// 배치 위치는 영향을 주지 않는다.
        /// </summary>
        public int GetEquippedSeriesRelicCount(string seriesId)
        {
            if (string.IsNullOrEmpty(seriesId) || placedBlockPositions == null || logicGrid == null)
            {
                return 0;
            }

            int count = 0;
            foreach (KeyValuePair<string, Vector2Int> pair in placedBlockPositions)
            {
                RelicBlock block = logicGrid.GetBlockAt(pair.Value.y, pair.Value.x);
                if (block != null && block.SourceData != null &&
                    string.Equals(block.SourceData.synergySeriesId, seriesId, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>
        /// 현재 유물 보드에 장착된 유물 데이터를 반환한다.
        /// 현황 UI와 초월 효과는 저장 상태를 추가하지 않고 이 목록에서 실시간으로 계산한다.
        /// </summary>
        public IEnumerable<RelicData> GetEquippedRelics()
        {
            if (placedBlockPositions == null || logicGrid == null) yield break;

            foreach (KeyValuePair<string, Vector2Int> pair in placedBlockPositions)
            {
                RelicBlock block = logicGrid.GetBlockAt(pair.Value.y, pair.Value.x);
                if (block?.SourceData != null)
                {
                    yield return block.SourceData;
                }
            }
        }

        #endregion

        #region 데이터 로드/저장 및 유틸리티

        private void LoadRelicDatabaseFromSO()
        {

            if (relicDatabaseSO == null)
            {
                Debug.LogError("[RelicManager] RelicDatabaseSO가 null입니다!");
                return;
            }


            // 획득 목록에서 빠진 유물도 기존 세이브에서는 복원한다.
            foreach (var relic in relicDatabaseSO.allRelics)
            {
                if (relic != null && !relic.isDisabled && !relicDatabase.ContainsKey(relic.relicName))
                {
                    relicDatabase.Add(relic.relicName, relic);
                }
            }

        }

        public IEnumerable<RelicBlock> GetStorageBlocks()
        {
            return storageBlocks;
        }

        public IEnumerable<RelicSetBonusData> GetAvailableSetBonuses()
        {
            if (relicDatabaseSO == null || relicDatabaseSO.allRelics == null)
                return Enumerable.Empty<RelicSetBonusData>();

            return relicDatabaseSO.allRelics
                .Where(relic => relic != null && relic.IsRuntimeAvailable && relic.synergySetBonusData != null)
                .Select(relic => relic.synergySetBonusData)
                .Distinct()
                .OrderBy(set => set.synergySeriesId);
        }

        #region 유물 분해

        public bool IsStagedForDismantle(RelicBlock block) => block != null && dismantleBlockIds.Contains(block.BlockId);

        public List<RelicBlock> GetDismantleBlocks() => storageBlocks.Where(IsStagedForDismantle).ToList();

        public bool StageForDismantle(RelicBlock block)
        {
            if (!IsInitialized || dismantleRewards == null || currentlyDraggedBlock != null ||
                block?.SourceData == null || !block.SourceData.IsRuntimeAvailable ||
                !storageBlocks.Contains(block) || placedBlockPositions.ContainsKey(block.BlockId) ||
                !dismantleBlockIds.Add(block.BlockId)) return false;

            // 원본 목록에 남겨 중복 획득을 막고 기존 저장 형식을 유지한다.
            OnRelicStateChanged?.Invoke();
            return true;
        }

        public int StageForDismantleUpToRarity(Rarity maxRarity, Predicate<RelicBlock> filter = null)
        {
            if (!IsInitialized || dismantleRewards == null || currentlyDraggedBlock != null ||
                maxRarity < Rarity.Common || maxRarity > Rarity.Legendary) return 0;
            int added = 0;
            foreach (RelicBlock block in storageBlocks)
            {
                if (block?.SourceData != null && block.SourceData.IsRuntimeAvailable &&
                    block.SourceData.rarity >= Rarity.Common && block.SourceData.rarity <= maxRarity &&
                    (filter == null || filter(block)) && !placedBlockPositions.ContainsKey(block.BlockId) &&
                    dismantleBlockIds.Add(block.BlockId)) added++;
            }
            if (added > 0) OnRelicStateChanged?.Invoke();
            return added;
        }

        public bool UnstageForDismantle(RelicBlock block)
        {
            if (block == null || !dismantleBlockIds.Remove(block.BlockId)) return false;
            OnRelicStateChanged?.Invoke();
            return true;
        }

        public void ResetDismantle()
        {
            if (dismantleBlockIds.Count == 0) return;
            dismantleBlockIds.Clear();
            OnRelicStateChanged?.Invoke();
        }

        public long GetDismantleGold()
        {
            long total = 0;
            if (dismantleRewards == null) return total;
            foreach (RelicBlock block in GetDismantleBlocks())
                if (block.SourceData != null) total += dismantleRewards.GetGold(block.SourceData.rarity);
            return total;
        }

        public bool DismantleRelics(CurrencyDataManager currency)
        {
            if (!IsInitialized || dismantleRewards == null || currentlyDraggedBlock != null ||
                currency == null || !currency.IsInitialized) return false;
            List<RelicBlock> blocks = GetDismantleBlocks();
            if (blocks.Count == 0 || blocks.Any(block => block.SourceData == null ||
                placedBlockPositions.ContainsKey(block.BlockId))) return false;
            long reward = GetDismantleGold();
            if (reward > int.MaxValue - (long)currency.GetGold()) return false;

            storageBlocks.RemoveAll(IsStagedForDismantle);
            dismantleBlockIds.Clear();
            // 통화 변경 즉시 자동 저장되므로 먼저 보유 목록에서 제거한다.
            if (reward > 0) currency.AddUnmodifiedCurrency(CurrencyType.Gold, (int)reward);
            OnRelicStateChanged?.Invoke();
            saveLoadManager?.SaveGame();
            return true;
        }

        #endregion

        /// <summary>보관함 전체를 높은 등급, 표시 이름순으로 정렬한다. 장착 상태와 유물 인스턴스는 유지한다.</summary>
        public bool SortStorageBlocks()
        {
            // 드래그 중에는 원래 슬롯과 드롭 대상의 순번을 유지한다.
            if (storageBlocks == null || currentlyDraggedBlock != null) return false;

            List<RelicBlock> sorted = storageBlocks
                .OrderByDescending(block => block?.SourceData != null ? (int)block.SourceData.rarity : -1)
                .ThenBy(block => block?.SourceData != null ? block.SourceData.DisplayName : string.Empty,
                    StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            if (storageBlocks.SequenceEqual(sorted)) return true;

            storageBlocks.Clear();
            storageBlocks.AddRange(sorted);
            OnRelicStateChanged?.Invoke();
            return true;
        }

        public IEnumerable<KeyValuePair<string, Vector2Int>> GetPlacedBlocks()
        {
            return placedBlockPositions;
        }

        public RelicBlock GetBlockByID(string id)
        {
            var blockInStorage = storageBlocks.FirstOrDefault(b => b.BlockId == id);
            if (blockInStorage != null) return blockInStorage;

            if (placedBlockPositions.TryGetValue(id, out var pos))
            {
                return logicGrid.GetBlockAt(pos.y, pos.x);
            }
            return null;
        }
        public RelicBlock GetBlockAt(int row, int col)
        {
            if (logicGrid == null) return null;
            return logicGrid.GetBlockAt(row, col);
        }
        public void AddNewRelicToStorage(RelicData data, bool refundDuplicateAsGold = true)
        {
            AddNewRelicToStorageWithResult(data, refundDuplicateAsGold, requestSave: true, out _, out _, out _);
        }

        public bool AddNewRelicToStorageWithResult(
            RelicData data,
            bool refundDuplicateAsGold,
            bool requestSave,
            out bool isNew,
            out int refundedGold,
            out RelicBlock addedBlock)
        {
            isNew = false;
            refundedGold = 0;
            addedBlock = null;
            if (data == null || !data.IsRuntimeAvailable) return false;

            if (HasRelicOwned(data.relicName))
            {
                if (refundDuplicateAsGold)
                {
                    refundedGold = RefundDuplicateRelicAsGold(data, requestSave);
                }
                return true;
            }

            var instanceData = Instantiate(data);
            var newBlock = new RelicBlock(instanceData);
            storageBlocks.Add(newBlock);

            isNew = true;
            addedBlock = newBlock;
            OnRelicStateChanged?.Invoke();
            return true;
        }

        public List<RelicBlock> SnapshotStorageBlocks()
        {
            return storageBlocks != null ? new List<RelicBlock>(storageBlocks) : new List<RelicBlock>();
        }

        public void RestoreStorageBlocksSnapshot(IReadOnlyList<RelicBlock> snapshot)
        {
            if (storageBlocks == null || snapshot == null) return;

            var kept = new HashSet<RelicBlock>(snapshot);
            bool changed = storageBlocks.Count != snapshot.Count;

            for (int i = storageBlocks.Count - 1; i >= 0; i--)
            {
                RelicBlock block = storageBlocks[i];
                if (block != null && !kept.Contains(block))
                {
                    changed = true;
                    if (block.SourceData != null)
                    {
                        if (Application.isPlaying) Destroy(block.SourceData);
                        else DestroyImmediate(block.SourceData);
                    }
                }
            }

            if (!changed)
            {
                for (int i = 0; i < snapshot.Count; i++)
                {
                    if (!ReferenceEquals(storageBlocks[i], snapshot[i])) { changed = true; break; }
                }
            }

            if (!changed) return;

            storageBlocks.Clear();
            for (int i = 0; i < snapshot.Count; i++)
            {
                storageBlocks.Add(snapshot[i]);
            }

            try
            {
                OnRelicStateChanged?.Invoke();
            }
            catch (Exception error)
            {
                Debug.LogError($"[RelicManager] 롤백 복원 알림 중 예외 무시: {error.Message}");
            }
        }

        private int RefundDuplicateRelicAsGold(RelicData data, bool requestSave = true)
        {
            if (dismantleRewards == null)
            {
                Debug.LogWarning($"[RelicManager] 중복 유물({data.relicName}) 골드 환급 실패: dismantleRewards가 할당되지 않았습니다.");
                return 0;
            }

            int gold = dismantleRewards.GetGold(data.rarity);
            if (gold <= 0) return 0;

            if (currencyDataManager == null || !currencyDataManager.IsInitialized)
            {
                Debug.LogWarning($"[RelicManager] 중복 유물({data.relicName}) 골드 환급 실패: CurrencyDataManager가 없거나 초기화되지 않았습니다.");
                return 0;
            }

            // 골드 상한을 넘지 않는 범위에서만 보정 없는 골드로 지급한다.
            int currentGold = currencyDataManager.GetCurrency(CurrencyType.Gold);
            int grantableGold = (int)Math.Min(gold, (long)int.MaxValue - currentGold);
            if (grantableGold <= 0) return 0;

            return currencyDataManager.AddUnmodifiedCurrency(
                CurrencyType.Gold,
                grantableGold,
                excludeGoldGainBonuses: false,
                requestSave: requestSave)
                ? grantableGold
                : 0;
        }

        public void AddAllRelicsToStorage()
        {
            if (relicDatabaseSO == null || relicDatabaseSO.allRelics == null) return;

            foreach (RelicData relic in relicDatabaseSO.allRelics)
            {
                if (relic != null && relic.IsRuntimeAvailable)
                {
                    AddNewRelicToStorage(relic, refundDuplicateAsGold: false);
                }
            }
        }

        /// <summary>유물 ID(relicName)로 데이터베이스의 원본 RelicData를 조회합니다.</summary>
        public RelicData FindRelicDataByName(string relicName)
        {
            if (string.IsNullOrEmpty(relicName)) return null;
            if (relicDatabase != null && relicDatabase.TryGetValue(relicName, out RelicData cached) && cached != null)
            {
                return cached;
            }
            if (relicDatabaseSO != null && relicDatabaseSO.allRelics != null)
            {
                for (int i = 0; i < relicDatabaseSO.allRelics.Count; i++)
                {
                    RelicData candidate = relicDatabaseSO.allRelics[i];
                    if (candidate != null && candidate.relicName == relicName)
                    {
                        return candidate;
                    }
                }
            }
            return null;
        }

        /// <summary>해당 ID의 유물을 보관함, 유물 보드 또는 드래그 중인 상태로 이미 보유 중인지 반환합니다.</summary>
        public bool HasRelicOwned(string relicName)
        {
            if (string.IsNullOrEmpty(relicName)) return false;
            if (currentlyDraggedBlock != null && currentlyDraggedBlock.RelicId == relicName)
            {
                return true;
            }
            if (storageBlocks != null && storageBlocks.Any(b => b != null && b.RelicId == relicName))
            {
                return true;
            }
            if (placedBlockPositions != null && logicGrid != null)
            {
                foreach (Vector2Int pos in placedBlockPositions.Values)
                {
                    RelicBlock block = logicGrid.GetBlockAt(pos.y, pos.x);
                    if (block != null && block.RelicId == relicName) return true;
                }
            }
            return false;
        }

        /// <summary>현재 보유한 유물의 기본 레벨을 테스트용으로 1 증가시킨다.</summary>
        public int IncreaseAllRelicLevelsForTest()
        {
            if (!IsInitialized || storageBlocks == null || placedBlockPositions == null ||
                logicGrid == null || currentlyDraggedBlock != null) return -1;

            int count = 0;
            foreach (RelicBlock block in storageBlocks)
            {
                if (block?.SourceData == null) continue;
                if (block.IncreaseBaseLevel()) count++;
            }

            foreach (Vector2Int position in placedBlockPositions.Values)
            {
                RelicBlock block = logicGrid.GetBlockAt(position.y, position.x);
                if (block?.SourceData == null) continue;
                if (block.IncreaseBaseLevel()) count++;
            }

            if (count > 0)
            {
                RefreshRelicLogic();
                OnRelicStateChanged?.Invoke();
            }
            return count;
        }

        private RelicGridState GetRelicsForSave()
        {
            var state = new RelicGridState();
            if (placedBlockPositions == null || logicGrid == null)
            {
                return state;
            }

            foreach (var pair in placedBlockPositions)
            {
                RelicBlock blockOnGrid = logicGrid.GetBlockAt(pair.Value.y, pair.Value.x);
                if (blockOnGrid != null)
                {
                    state.placedBlocks.Add(new RelicGridState.SavedRelicBlock
                    {
                        relicId = blockOnGrid.RelicId,
                        gridRow = pair.Value.y,
                        gridCol = pair.Value.x,
                        rotationState = blockOnGrid.RotationState
                    });
                }
            }
            foreach (var block in storageBlocks)
            {
                state.placedBlocks.Add(new RelicGridState.SavedRelicBlock
                {
                    relicId = block.RelicId,
                    gridRow = -1,
                    gridCol = -1,
                    rotationState = block.RotationState
                });
            }
            return state;
        }

        private void LoadDataFromSave(RelicGridState state)
        {
            dismantleBlockIds.Clear();
            currentlyDraggedBlock = null;
            storageBlocks.Clear();
            logicGrid.Clear();
            placedBlockPositions.Clear();

            if (state == null || state.placedBlocks.Count == 0)
            {
                OnRelicStateChanged?.Invoke();
                return;
            }

            foreach (var savedBlock in state.placedBlocks)
            {
                // 이름 변경 전 저장된 유물도 현재 ID로 복원합니다.
                string relicId = savedBlock.relicId == "ChargeRelic" ? "ManaCharger" : savedBlock.relicId;
                if (relicId == "Grimoire") relicId = "OrbOfGrudge";
                if (relicId == "CatEyes") relicId = "Sentinel";
                if (relicDatabase.TryGetValue(relicId, out RelicData originalData))
                {
                    var instanceData = Instantiate(originalData);
                    instanceData.saveOnly = false;
                    var newBlock = new RelicBlock(instanceData);
                    newBlock.SetRotationState(savedBlock.rotationState);

                    if (savedBlock.gridRow != -1)
                    {
                        var pos = new Vector2Int(savedBlock.gridCol, savedBlock.gridRow);
                        if (logicGrid.CanPlaceBlock(pos.y, pos.x))
                        {
                            PlaceBlockOnGrid(newBlock, pos);
                        }
                    }
                    else
                    {
                        storageBlocks.Add(newBlock);
                    }
                }
            }

            RefreshRelicLogic();
            OnRelicStateChanged?.Invoke();
        }

        private void RefreshRelicLogic()
        {
            if (logicGrid == null) return;
            logicGrid.RecalculateAllInfluences();
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            saveData.relicData = GetRelicsForSave();
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            LoadDataFromSave(saveData.relicData);
        }

        public bool IsRelicActive(string relicId)
        {
            if (placedBlockPositions == null || logicGrid == null || string.IsNullOrEmpty(relicId)) return false;

            string targetId = relicId.Trim();
            foreach (KeyValuePair<string, Vector2Int> pair in placedBlockPositions)
            {
                RelicBlock block = GetBlockByID(pair.Key);
                if (block == null)
                {
                    block = logicGrid.GetBlockAt(pair.Value.y, pair.Value.x);
                }

                if (block != null && block.SourceData != null && !block.SourceData.isDisabled)
                {
                    string blockRelicId = block.RelicId != null ? block.RelicId.Trim() : "";
                    string sourceDataName = block.SourceData.name != null ? block.SourceData.name.Trim() : "";
                    string sourceRelicName = block.SourceData.relicName != null ? block.SourceData.relicName.Trim() : "";

                    if (string.Equals(blockRelicId, targetId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(sourceDataName, targetId, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(sourceRelicName, targetId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }
        #endregion
    }
}
