using System;
using UnityEngine;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Relics;
using VContainer;
using System.Collections.Generic;
using Nytherion.GamePlay.Relics;

namespace Nytherion.Core.Managers
{
    public interface IProgressionManager
    {
        bool IsSkillUnlocked(SkillData skillData);
        bool IsSkillUnlocked(string skillId);
        void UnlockSkill(SkillData skillData);
        void LockSkill(SkillData skillData);
        void LockSkill(string skillId);
        bool IsMilestoneCompleted(string milestoneId);
        bool IsRelicUnlocked(RelicData relicData);
        void CompleteMilestone(string milestoneId);
        void CompleteMilestone(MilestoneData milestone);
        bool IsMilestoneAvailable(MilestoneData milestone);

        int GetCurrentProgress(string milestoneId);
        void AddProgress(MilestoneData milestone, int amount = 1);
        void SetProgress(MilestoneData milestone, int value);
        void SetBestProgress(ProgressionType type, int value);
        void ProcessAction(ProgressionType type, int amount = 1);
        void ResetRunProgress();
        int RunSkillUseCount { get; }
        string RunFirstKillWeaponId { get; }
        bool RunWeaponChanged { get; }
        int IncrementRunSkillUseCount();
        void RecordRunKillWeapon(string weaponId);

        event Action<string, int, int> OnMilestoneProgressUpdated;

        event Action<SkillData> OnSkillUnlocked;
        event Action<SkillData> OnSkillLocked;
        event Action<string> OnMilestoneCompleted;

        void RecordProjectile(GameObject projectilePrefab);
        System.Collections.Generic.List<GameObject> GetUnlockedProjectilePrefabs();
        void RecordProjectile(string projectileTag);
        System.Collections.Generic.List<string> GetUnlockedProjectiles();
        System.Collections.Generic.List<MilestoneData> GetAllMilestones();
    }

    public class ProgressionManager : BaseManager, IProgressionManager, ISaveable 
    {
        [Header("Databases")]
        [SerializeField] private MilestoneDatabaseSO milestoneDatabase;

        private ProgressionState state = new ProgressionState();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private ProgressionState debugTestBackupState;
        public bool IsDebugTestSessionActive => debugTestBackupState != null;
#endif
        private System.Collections.Generic.List<GameObject> unlockedProjectilePrefabs = new System.Collections.Generic.List<GameObject>();

        private System.Collections.Generic.Dictionary<string, MilestoneData> milestoneLookup = new System.Collections.Generic.Dictionary<string, MilestoneData>();
        private System.Collections.Generic.Dictionary<ProgressionType, System.Collections.Generic.List<MilestoneData>> milestonesByType = new System.Collections.Generic.Dictionary<ProgressionType, System.Collections.Generic.List<MilestoneData>>();
        private System.Collections.Generic.Dictionary<string, int> skillUnlockRefCount = new System.Collections.Generic.Dictionary<string, int>();

        private CurrencyDataManager currencyDataManager;
        private InventoryDataManager inventoryDataManager;
        private RelicManager relicManager;
        private EventManager eventManager;
        private IObjectResolver container;

        [Inject]
        public void Construct(IObjectResolver container, RelicManager relicManager)
        {
            this.container = container;
            this.relicManager = relicManager;

            InitializeMilestoneLookup();
        }

        protected override void OnInitializeInternal()
        {
            if (container != null)
            {
                currencyDataManager = container.Resolve<CurrencyDataManager>();
                inventoryDataManager = container.Resolve<InventoryDataManager>();
            }
            
            if (RootLifetimeScope.Instance != null && RootLifetimeScope.Instance.Container != null)
            {
                eventManager = RootLifetimeScope.Instance.Container.Resolve<EventManager>();
            }
            else
            {
                eventManager = FindObjectOfType<EventManager>();
            }

            SubscribeToEvents();
        }

        private float playTimeAccumulator = 0f;

        private void Update()
        {
            if (!IsInitialized) return;

            playTimeAccumulator += Time.deltaTime;
            if (playTimeAccumulator >= 1.0f)
            {
                int seconds = (int)playTimeAccumulator;
                ProcessAction(ProgressionType.TotalPlayTime, seconds);
                playTimeAccumulator -= seconds;
            }
        }

        private void SubscribeToEvents()
        {
            if (eventManager != null)
            {
                eventManager.OnEnemyDamagedByPlayer += HandleEnemyDamagedByPlayer;
            }

            if (currencyDataManager != null)
            {
                currencyDataManager.OnDataChanged += HandleCurrencyChanged;
            }
        }

        private void OnDestroy()
        {
            if (eventManager != null)
            {
                eventManager.OnEnemyDamagedByPlayer -= HandleEnemyDamagedByPlayer;
            }

            if (currencyDataManager != null)
            {
                currencyDataManager.OnDataChanged -= HandleCurrencyChanged;
            }
        }

        private void HandleEnemyDamagedByPlayer(float damage)
        {
            ProcessAction(ProgressionType.DealDamage, (int)damage);
        }

        private void HandleCurrencyChanged(CurrencyChangeData data)
        {
            // 로딩 중이거나 지출/설정(변화량 0이하)인 경우는 진척도에 반영하지 않음
            if (data.isSilent || data.changeAmount <= 0) return;

            if (data.currencyType == CurrencyType.Gold)
            {
                ProcessAction(ProgressionType.CollectGold, data.changeAmount);
            }
            else if (data.currencyType == CurrencyType.Token)
            {
                ProcessAction(ProgressionType.EarnToken, data.changeAmount);
            }
        }

        private void InitializeMilestoneLookup()
        {
            if (milestoneDatabase == null)
            {
                Debug.LogError("[ProgressionManager] milestoneDatabase가 Null입니다! 프리팹 또는 인스펙터 바인딩을 확인하세요.");
                return;
            }
            if (milestoneDatabase.allMilestones == null)
            {
                Debug.LogError("[ProgressionManager] milestoneDatabase.allMilestones가 Null입니다!");
                return;
            }

            milestoneLookup.Clear();
            milestonesByType.Clear();

            foreach (MilestoneData milestone in milestoneDatabase.allMilestones)
            {
                if (milestone == null) continue;

                if (!milestoneLookup.ContainsKey(milestone.milestoneID))
                {
                    milestoneLookup.Add(milestone.milestoneID, milestone);
                }

                if (!milestonesByType.ContainsKey(milestone.progressionType))
                {
                    milestonesByType.Add(milestone.progressionType, new System.Collections.Generic.List<MilestoneData>());
                }
                milestonesByType[milestone.progressionType].Add(milestone);
            }
        }

        public event Action<SkillData> OnSkillUnlocked;
        public event Action<SkillData> OnSkillLocked;
        public event Action<string> OnMilestoneCompleted;
        public event Action<string, int, int> OnMilestoneProgressUpdated;
        public event Action OnProgressionDataLoaded;
        
        public bool IsSkillUnlocked(SkillData skillData)
        {
            return skillData != null && skillData.IsRuntimeAvailable && state.unlockedSkills.Contains(skillData.skillID);
        }

        public bool IsSkillUnlocked(string skillId)
        {
            return !string.IsNullOrEmpty(skillId) && state.unlockedSkills.Contains(skillId);
        }

        public void UnlockSkill(SkillData skillData)
        {
            if (skillData == null || !skillData.IsRuntimeAvailable || string.IsNullOrEmpty(skillData.skillID)) return;

            string skillId = skillData.skillID;
            if (!skillUnlockRefCount.ContainsKey(skillId))
            {
                skillUnlockRefCount[skillId] = 0;
            }

            skillUnlockRefCount[skillId]++;

            if (!state.unlockedSkills.Contains(skillId))
            {
                state.unlockedSkills.Add(skillId);
                OnSkillUnlocked?.Invoke(skillData);
            }
        }

        public void LockSkill(SkillData skillData)
        {
            if (skillData == null || string.IsNullOrEmpty(skillData.skillID)) return;
            LockSkill(skillData.skillID, skillData);
        }

        public void LockSkill(string skillId)
        {
            LockSkill(skillId, null);
        }

        private void LockSkill(string skillId, SkillData skillData)
        {
            if (string.IsNullOrEmpty(skillId)) return;

            if (skillUnlockRefCount.ContainsKey(skillId))
            {
                skillUnlockRefCount[skillId]--;
                if (skillUnlockRefCount[skillId] <= 0)
                {
                    skillUnlockRefCount.Remove(skillId);
                    if (state.unlockedSkills.Contains(skillId))
                    {
                        state.unlockedSkills.Remove(skillId);
                        OnSkillLocked?.Invoke(skillData);
                    }
                }
            }
            else
            {
                if (state.unlockedSkills.Contains(skillId))
                {
                    state.unlockedSkills.Remove(skillId);
                    OnSkillLocked?.Invoke(skillData);
                }
            }
        }

        // --- 투사체 기록 로직 ---
        public void RecordProjectile(GameObject projectilePrefab)
        {
            if (projectilePrefab == null) return;

            string projectileTag = projectilePrefab.name;
            if (!state.unlockedProjectiles.Contains(projectileTag))
            {
                state.unlockedProjectiles.Add(projectileTag);
                if (!unlockedProjectilePrefabs.Contains(projectilePrefab))
                {
                    unlockedProjectilePrefabs.Add(projectilePrefab);
                }
            }
        }

        public void RecordProjectile(string projectileTag)
        {
            if (!string.IsNullOrEmpty(projectileTag) && !state.unlockedProjectiles.Contains(projectileTag))
            {
                state.unlockedProjectiles.Add(projectileTag);
                Debug.Log($"[Progression] 새로운 투사체 태그 기록됨: {projectileTag}");
            }
        }

        public System.Collections.Generic.List<GameObject> GetUnlockedProjectilePrefabs()
        {
            return new System.Collections.Generic.List<GameObject>(unlockedProjectilePrefabs);
        }

        public System.Collections.Generic.List<string> GetUnlockedProjectiles()
        {
            return new System.Collections.Generic.List<string>(state.unlockedProjectiles);
        }
        // ------------------------------
        
        public bool IsMilestoneCompleted(string milestoneId)
        {
            return state.completedMilestones.Contains(milestoneId);
        }

        public bool IsRelicUnlocked(RelicData relicData)
        {
            if (relicData == null || !relicData.IsRuntimeAvailable) return false;

            // 이전 해금 업적의 완료 기록도 유지합니다.
            if (!string.IsNullOrEmpty(relicData.unlockMilestoneID) &&
                IsMilestoneCompleted(relicData.unlockMilestoneID)) return true;

            bool hasUnlockReward = false;
            foreach (MilestoneData milestone in milestoneLookup.Values)
            {
                if (milestone.rewards == null) continue;
                foreach (RewardData reward in milestone.rewards)
                {
                    if (reward == null || reward.rewardType != RewardType.RelicUnlock ||
                        reward.relicData != relicData) continue;

                    hasUnlockReward = true;
                    // 같은 유물을 해금하는 업적이 여러 개면 하나만 완료해도 해금합니다.
                    if (IsMilestoneCompleted(milestone.milestoneID)) return true;
                }
            }

            // 완료 업적 기록을 그대로 사용하므로 기존 저장 파일에도 즉시 적용됩니다.
            return !hasUnlockReward && string.IsNullOrEmpty(relicData.unlockMilestoneID);
        }

        public void CompleteMilestone(string milestoneId)
        {
            if (!state.completedMilestones.Contains(milestoneId))
            {
                state.completedMilestones.Add(milestoneId);
                Debug.Log($"[Progression] 마일스톤 완료: {milestoneId}");

                OnMilestoneCompleted?.Invoke(milestoneId);
            }
        }

        public void CompleteMilestone(MilestoneData milestone)
        {
            if (milestone == null) return;

            if (!state.completedMilestones.Contains(milestone.milestoneID))
            {
                state.completedMilestones.Add(milestone.milestoneID);

                if (milestone.rewards != null)
                {
                    foreach (var reward in milestone.rewards)
                    {
                        GiveReward(reward);
                    }
                }

                OnMilestoneCompleted?.Invoke(milestone.milestoneID);
            }
        }

        private void GiveReward(RewardData reward)
        {
            if (reward == null) return;
            switch (reward.rewardType)
            {
                case RewardType.Skill:
                    if (reward.skillData != null) UnlockSkill(reward.skillData);
                    break;
                case RewardType.Gold:
                    if (currencyDataManager != null) currencyDataManager.AddCurrency(CurrencyType.Gold, reward.amount);
                    break;
                case RewardType.Token:
                    if (currencyDataManager != null) currencyDataManager.AddCurrency(CurrencyType.Token, reward.amount);
                    break;
                case RewardType.Item:
                    if (inventoryDataManager != null && reward.itemData != null) inventoryDataManager.AddItem(reward.itemData, reward.amount);
                    break;
                case RewardType.Relic:
                    // 해금 조건이 준비되지 않은 기존 보상은 유물을 지급하거나 뽑기를 잠그지 않습니다.
                    break;
                case RewardType.RelicUnlock:
                    // 업적 완료 기록으로 뽑기 해금을 판정합니다.
                    break;
            }
        }
        
        public bool IsMilestoneAvailable(MilestoneData milestone)
        {
            if (milestone == null) return false;

            if (IsMilestoneCompleted(milestone.milestoneID)) return false;

            if (milestone.requiredMilestones != null)
            {
                foreach (var req in milestone.requiredMilestones)
                {
                    if (req != null && !IsMilestoneCompleted(req.milestoneID))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public int GetCurrentProgress(string milestoneId)
        {
            if (IsMilestoneCompleted(milestoneId)) return -1; 

            var progress = state.activeProgresses.Find(p => p.milestoneID == milestoneId);
            return progress != null ? progress.currentValue : 0;
        }

        public void AddProgress(MilestoneData milestone, int amount = 1)
        {
            if (milestone == null || IsMilestoneCompleted(milestone.milestoneID)) return;

            var progress = state.activeProgresses.Find(p => p.milestoneID == milestone.milestoneID);
            if (progress == null)
            {
                progress = new MilestoneProgressEntry { milestoneID = milestone.milestoneID, currentValue = 0 };
                state.activeProgresses.Add(progress);
            }

            progress.currentValue += amount;

            if (progress.currentValue > milestone.targetValue)
                progress.currentValue = milestone.targetValue;


            OnMilestoneProgressUpdated?.Invoke(milestone.milestoneID, progress.currentValue, milestone.targetValue);

            if (progress.currentValue >= milestone.targetValue)
            {
                CompleteMilestone(milestone); 

                state.activeProgresses.Remove(progress);
            }
        }

        public int RunSkillUseCount => state.runSkillUseCount;
        public string RunFirstKillWeaponId => state.runFirstKillWeaponId ?? string.Empty;
        public bool RunWeaponChanged => state.runWeaponChanged;

        public void SetProgress(MilestoneData milestone, int value)
        {
            if (milestone == null || IsMilestoneCompleted(milestone.milestoneID)) return;

            int clamped = Mathf.Clamp(value, 0, milestone.targetValue);
            var progress = state.activeProgresses.Find(p => p.milestoneID == milestone.milestoneID);
            if (progress == null)
            {
                if (clamped <= 0) return;
                progress = new MilestoneProgressEntry { milestoneID = milestone.milestoneID, currentValue = 0 };
                state.activeProgresses.Add(progress);
            }

            if (progress.currentValue == clamped) return;

            progress.currentValue = clamped;
            OnMilestoneProgressUpdated?.Invoke(milestone.milestoneID, progress.currentValue, milestone.targetValue);

            if (progress.currentValue >= milestone.targetValue)
            {
                CompleteMilestone(milestone);
                state.activeProgresses.Remove(progress);
            }
            else if (progress.currentValue <= 0)
            {
                state.activeProgresses.Remove(progress);
            }
        }

        public void SetBestProgress(ProgressionType type, int value)
        {
            if (!milestonesByType.TryGetValue(type, out List<MilestoneData> milestones)) return;

            foreach (MilestoneData milestone in milestones)
            {
                if (!IsMilestoneAvailable(milestone)) continue;
                int current = GetCurrentProgress(milestone.milestoneID);
                if (value > current)
                {
                    SetProgress(milestone, value);
                }
            }
        }

        public int IncrementRunSkillUseCount()
        {
            state.runSkillUseCount++;
            if (milestonesByType.TryGetValue(ProgressionType.UseSkillInRun, out List<MilestoneData> milestones))
            {
                foreach (MilestoneData milestone in milestones)
                {
                    if (IsMilestoneAvailable(milestone))
                    {
                        SetProgress(milestone, state.runSkillUseCount);
                    }
                }
            }
            return state.runSkillUseCount;
        }

        public void RecordRunKillWeapon(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return;
            if (string.IsNullOrEmpty(state.runFirstKillWeaponId))
            {
                state.runFirstKillWeaponId = weaponId;
            }
            else if (!string.Equals(state.runFirstKillWeaponId, weaponId, StringComparison.Ordinal))
            {
                state.runWeaponChanged = true;
            }
        }

        public void ResetRunProgress()
        {
            state.runSkillUseCount = 0;
            state.runFirstKillWeaponId = string.Empty;
            state.runWeaponChanged = false;

            if (milestonesByType.TryGetValue(ProgressionType.UseSkillInRun, out List<MilestoneData> milestones))
            {
                foreach (MilestoneData milestone in milestones)
                {
                    if (milestone != null && !IsMilestoneCompleted(milestone.milestoneID))
                    {
                        SetProgress(milestone, 0);
                    }
                }
            }
        }

        public void ProcessAction(ProgressionType type, int amount = 1)
        {
            if (!milestonesByType.ContainsKey(type)) return;

            System.Collections.Generic.List<MilestoneData> milestones = milestonesByType[type];
            foreach (MilestoneData milestone in milestones)
            {
                if (IsMilestoneAvailable(milestone))
                {
                    AddProgress(milestone, amount);
                }
            }
        }

        public System.Collections.Generic.List<MilestoneData> GetAllMilestones()
        {
            return milestoneDatabase != null && milestoneDatabase.allMilestones != null 
                ? new System.Collections.Generic.List<MilestoneData>(milestoneDatabase.allMilestones) 
                : new System.Collections.Generic.List<MilestoneData>();
        }
        // --- ISaveable ---
        public override void PopulateSaveData(SaveData saveData)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            saveData.progressionState = debugTestBackupState != null
                ? CloneProgressionState(debugTestBackupState)
                : this.state;
#else
            saveData.progressionState = this.state;
#endif
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            debugTestBackupState = null;
#endif
            if (saveData.progressionState != null)
            {
                this.state = saveData.progressionState;
                this.state.unlockedSkills ??= new List<string>();
                this.state.completedMilestones ??= new List<string>();
                this.state.activeProgresses ??= new List<MilestoneProgressEntry>();
                this.state.unlockedProjectiles ??= new List<string>();
                this.state.runFirstKillWeaponId ??= string.Empty;
                if (this.state.runSkillUseCount < 0) this.state.runSkillUseCount = 0;
                OnProgressionDataLoaded?.Invoke();
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // 임시 업적 테스트(F11)용 상태 보관·복원 (정식 빌드 제외)
        public void BeginDebugTestSessionIfNeeded()
        {
            if (debugTestBackupState == null)
            {
                debugTestBackupState = CloneProgressionState(state);
            }
        }

        public bool RevertDebugTestSession()
        {
            if (debugTestBackupState == null) return false;
            state = CloneProgressionState(debugTestBackupState);
            debugTestBackupState = null;
            OnProgressionDataLoaded?.Invoke();
            return true;
        }

        private static ProgressionState CloneProgressionState(ProgressionState source)
        {
            var clone = new ProgressionState();
            if (source == null) return clone;

            if (source.unlockedSkills != null)
                clone.unlockedSkills = new List<string>(source.unlockedSkills);
            if (source.completedMilestones != null)
                clone.completedMilestones = new List<string>(source.completedMilestones);
            if (source.unlockedProjectiles != null)
                clone.unlockedProjectiles = new List<string>(source.unlockedProjectiles);

            clone.activeProgresses = new List<MilestoneProgressEntry>();
            if (source.activeProgresses != null)
            {
                for (int i = 0; i < source.activeProgresses.Count; i++)
                {
                    MilestoneProgressEntry entry = source.activeProgresses[i];
                    if (entry != null)
                    {
                        clone.activeProgresses.Add(new MilestoneProgressEntry
                        {
                            milestoneID = entry.milestoneID,
                            currentValue = entry.currentValue
                        });
                    }
                }
            }

            clone.runSkillUseCount = source.runSkillUseCount;
            clone.runFirstKillWeaponId = source.runFirstKillWeaponId ?? string.Empty;
            clone.runWeaponChanged = source.runWeaponChanged;
            return clone;
        }
#endif
    }
}
