using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Data.ScriptableObjects.Skill;
using UnityEngine;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Core.Data;
using Nytherion.Core.Interfaces;
using System;
using VContainer;
using System.Collections.Generic;
using Nytherion.Core.Systems;


namespace Nytherion.Core.Managers
{
    public class PlayerManager : BaseManager, ISaveable
    {
        public PlayerHealth playerHealth { get; private set; }
        public PlayerCombat PlayerCombat { get; private set; }
        public PlayerRelicManager playerRelicManager { get; private set; }

        private EquipmentDataManager equipmentDataManager;
        private InputManager inputManager;
        private EventManager eventManager;
        private RelicManager relicManager;
        private SkillDataManager skillDataManager;
        private PlayerController playerController;
        public EventManager EventManager => eventManager;
        public EquipmentDataManager EquipmentDataManager => equipmentDataManager;
        private IObjectResolver objectResolver;
        public ObjectPoolManager ObjectPool => objectResolver != null &&
            objectResolver.TryResolve<ObjectPoolManager>(out var pool) ? pool : null;
        public Nytherion.GamePlay.Dungeon.DungeonManager DungeonManager => objectResolver != null &&
            objectResolver.TryResolve<Nytherion.GamePlay.Dungeon.DungeonManager>(out var dungeon) ? dungeon : null;

        [Header("Player Data")]
        [SerializeField] private PlayerData basePlayerData;
        public PlayerData currentPlayerData;
        /// <summary>대시 속도 유물이 적용될 여유를 두면서 물리 오작동을 막는 상한입니다.</summary>
        private const float MaxDashSpeed = 15f;

        /// <summary>기본 대시 거리에 대시 지속 시간 증가 비율을 반영한 실제 대시 거리입니다.</summary>
        public float EffectiveDashDistance
        {
            get
            {
                if (currentPlayerData == null) return 0f;
                float baseDuration = basePlayerData != null ? basePlayerData.dashDuration : 0f;
                float ratio = baseDuration > 0f ? Mathf.Max(0f, currentPlayerData.dashDuration / baseDuration) : 1f;
                return currentPlayerData.dashDistance * ratio;
            }
        }

        public float BaseMoveSpeed => basePlayerData != null ? Mathf.Max(0f, basePlayerData.moveSpeed) : 0f;
        public event Action OnPlayerStatsChanged;

        public int CurrentRunKillCount { get; private set; }

        private int luckyCloverResetCountInBattle = 0;

        public void ResetLuckyCloverResetCount()
        {
            luckyCloverResetCountInBattle = 0;
        }

        [Inject]
        public void Construct(
            EquipmentDataManager equipmentDataManager,
            InputManager inputManager,
            EventManager eventManager,
            RelicManager relicManager,
            SkillDataManager skillDataManager = null,
            IObjectResolver objectResolver = null)
        {
            UnsubscribeEquipmentChanges();
            this.equipmentDataManager = equipmentDataManager;
            this.inputManager = inputManager;
            this.eventManager = eventManager;
            this.relicManager = relicManager;
            this.skillDataManager = skillDataManager;
            this.objectResolver = objectResolver;
            if (isActiveAndEnabled)
            {
                SubscribeEquipmentChanges();
                if (IsInitialized) SynchronizeEquipment();
            }
        }

        public int GetSkillLevel(SkillData skill)
        {
            if (skill == null) return 1;
            if (skillDataManager != null && !string.IsNullOrEmpty(skill.skillID) &&
                skillDataManager.skillStates.TryGetValue(skill.skillID, out SkillState state))
                return Mathf.Max(1, state.level);
            return Mathf.Max(1, skill.skillLevel);
        }

        protected override void OnInitializeInternal()
        {
            
            playerHealth = GetComponent<PlayerHealth>();
            PlayerCombat = GetComponent<PlayerCombat>();
            playerRelicManager = GetComponent<PlayerRelicManager>();
            playerController = GetComponent<PlayerController>();

            if (playerRelicManager != null)
            {
                playerRelicManager.Construct(eventManager, relicManager);
                playerRelicManager.OnRelicsChanged += RecalculateStats;
            }

            RelicEffectController relicEffects = GetComponent<RelicEffectController>();
            if (relicEffects != null) relicEffects.Construct(relicManager);

            if (basePlayerData == null)
            {
                return;
            }

            currentPlayerData = Instantiate(basePlayerData);

            GetComponent<PlayerSkillManager>()?.InitializeMana(currentPlayerData.maxMana, currentPlayerData.manaRegenPerSecond);

            if (playerHealth != null)
            {
                playerHealth.InitializeHealth(currentPlayerData.maxHealth);
                PlayerHealth.OnPlayerDied += HandlePlayerDied;
            }

            if (playerController != null && inputManager != null)
            {
                playerController.Construct(inputManager, this);
            }
            if (PlayerCombat != null && inputManager != null)
            {
                PlayerCombat.Construct(inputManager);
            }

            if (eventManager != null)
            {
                eventManager.OnEnemyDamagedByPlayerWithCrit += HandleEnemyDamagedWithCrit;
                eventManager.OnEnemyDied += HandleEnemyDied;
            }

            CurrentRunKillCount = 0;
            SubscribeEquipmentChanges();
            // 타이틀에서 먼저 로드된 장비는 변경 알림을 다시 보내지 않으므로 현재 상태를 반영한다.
            SynchronizeEquipment();
        }

        private void HandlePlayerDied()
        {
            if (this == null) return;
            CurrentRunKillCount = 0;
            ClearStatueBonuses();
        }

        private void HandleEnemyDamagedWithCrit(float damageAmount, bool isCritical)
        {
            if (currentPlayerData != null && currentPlayerData.lifesteal > 0 && playerHealth != null)
            {
                float healAmount = damageAmount * currentPlayerData.lifesteal;
                if (healAmount > 0)
                {
                    playerHealth.Heal(healAmount);
                }
            }

            // 네잎클로버 (LuckyClover) 유물 효과 적용: 치명타 적중 시 5% 확률로 대쉬 쿨타임 초기화
            if (isCritical && playerRelicManager != null && playerRelicManager.IsRelicActive("LuckyClover"))
            {
                if (UnityEngine.Random.Range(0, 100) < 5)
                {
                    if (playerController != null)
                    {
                        playerController.LastDashTime = -999f;
                        Debug.Log("[PlayerManager] 치명타 적중! 네잎클로버(LuckyClover) 효과 발동! 대쉬 쿨타임 초기화!");

                        luckyCloverResetCountInBattle++;
                    }
                }
            }
        }

        private void HandleEnemyDied(Nytherion.GamePlay.Characters.Enemy.EnemyBase enemy)
        {
            CurrentRunKillCount++;
            OnPlayerStatsChanged?.Invoke(); // Notify to recalculate growth relics if needed
        }

        private void OnEnable()
        {
            SubscribeEquipmentChanges();
            if (IsInitialized) SynchronizeEquipment();
        }

        private void SubscribeEquipmentChanges()
        {
            if (equipmentDataManager != null)
            {
                UnsubscribeEquipmentChanges();
                equipmentDataManager.OnEquipmentChanged += HandleEquipmentChanged;
            }
        }

        private void UnsubscribeEquipmentChanges()
        {
            if (equipmentDataManager != null)
            {
                equipmentDataManager.OnEquipmentChanged -= HandleEquipmentChanged;
            }
        }

        private void OnDisable()
        {
            UnsubscribeEquipmentChanges();
            if (playerRelicManager != null)
            {
                playerRelicManager.OnRelicsChanged -= RecalculateStats;
            }
            if (playerHealth != null)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
            }
            if (eventManager != null)
            {
                eventManager.OnEnemyDamagedByPlayerWithCrit -= HandleEnemyDamagedWithCrit;
                eventManager.OnEnemyDied -= HandleEnemyDied;
            }
        }

        private void HandleEquipmentChanged(EquipmentSlotType slotType, EquipmentData newItem, EquipmentData oldItem)
        {
            if (!IsInitialized) return;
            RecalculateStats();
            if (slotType == EquipmentSlotType.Weapon) SynchronizeWeapon();
        }

        private void SynchronizeEquipment()
        {
            RecalculateStats();
            SynchronizeWeapon();
        }

        private void SynchronizeWeapon()
        {
            if (PlayerCombat == null || equipmentDataManager == null) return;
            var weaponData = equipmentDataManager.GetEquipment(EquipmentSlotType.Weapon) as WeaponData;
            var emergencyRuntime = GetComponent<Nytherion.Gameplay.Relics.Modules.ValkyrieEmergencyRuntime>();
            if (emergencyRuntime != null &&
                emergencyRuntime.TryResolveSynchronizedWeaponOverride(weaponData, out Nytherion.GamePlay.Combat.WeaponBase overridePrefab, out WeaponData overrideData))
            {
                if (overridePrefab != null &&
                    (PlayerCombat.currentWeapon == null || PlayerCombat.currentWeapon.weaponData != overrideData))
                {
                    PlayerCombat.EquipWeapon(overridePrefab, overrideData);
                }
                return;
            }

            if (weaponData == null)
            {
                if (PlayerCombat.currentWeapon != null) PlayerCombat.EquipWeapon(null);
            }
            else if (PlayerCombat.currentWeapon == null || PlayerCombat.currentWeapon.weaponData != weaponData)
                PlayerCombat.EquipWeapon(weaponData.weaponPrefab, weaponData);
        }

        private List<StatModifier> temporaryModifiers = new List<StatModifier>();
        private readonly List<StatModifier> statueBonuses = new();

        public void GrantStatueBonus(StatType stat, float value)
        {
            if (value <= 0f || float.IsNaN(value) || float.IsInfinity(value)) return;
            float previousMax = playerHealth != null ? playerHealth.MaxHealth : 0f;
            var bonus = statueBonuses.Find(entry => entry.stat == stat);
            if (bonus == null)
                statueBonuses.Add(new StatModifier { stat = stat, value = value, isPercentage = true });
            else bonus.value += value;
            RecalculateStats();
            if (stat == StatType.MaxHealth && playerHealth != null)
                playerHealth.Heal(Mathf.Max(0f, playerHealth.MaxHealth - previousMax));
            SyncStatueBonuses();
        }

        public void ClearStatueBonuses()
        {
            statueBonuses.Clear();
            if (currentPlayerData != null) RecalculateStats();
            SyncStatueBonuses();
        }

        private void SyncStatueBonuses()
        {
            var saves = FindObjectOfType<SaveLoadManager>();
            if (saves == null) return;
            PopulateSaveData(saves.CurrentSaveData);
            saves.RequestDeferredSave();
        }
        private bool debugGuaranteedCritical;
        private WeaponData appliedRangedWeaponData;
        private float cachedNonWeaponFlatRangedDamage;
        private float cachedRangedDamagePercentMultiplier = 1f;

        /// <summary>
        /// 장착된 무기의 기본 피해에 플레이어 공격력 보정(고정·퍼센트)을 반영한 최종 배율을 반환합니다.
        /// 수동 테스트 씬 등 EquipmentDataManager를 거치지 않은 무기에도 동일 보정을 적용합니다.
        /// </summary>
        public float GetWeaponDamageMultiplier(WeaponData weapon)
        {
            if (weapon == null || weapon.damage <= 0f || currentPlayerData == null)
            {
                return 1f;
            }

            if (appliedRangedWeaponData == weapon)
            {
                return Mathf.Max(0f, currentPlayerData.rangedDamage / weapon.damage);
            }

            float baseRanged = basePlayerData != null ? basePlayerData.rangedDamage : 0f;
            float effectiveDamage = (baseRanged + weapon.damage + cachedNonWeaponFlatRangedDamage) * cachedRangedDamagePercentMultiplier;
            return Mathf.Max(0f, effectiveDamage / weapon.damage);
        }

        public void SetDebugGuaranteedCritical(bool active)
        {
            if (debugGuaranteedCritical == active) return;
            debugGuaranteedCritical = active;
            if (currentPlayerData != null) RecalculateStats();
        }
        
        // 특성별 감소 능력치 완화·반전 비율 출처 목록 (동일 장비에 여러 비율이 겹치면 최댓값 적용)
        private readonly Dictionary<EquipmentTrait, Dictionary<object, float>> traitInversionSources =
            new Dictionary<EquipmentTrait, Dictionary<object, float>>();

        public void AddTraitInversion(EquipmentTrait trait, float ratio, object source = null)
        {
            object key = source ?? trait;
            float clampedRatio = Mathf.Max(0f, ratio);
            if (!traitInversionSources.TryGetValue(trait, out Dictionary<object, float> sources))
            {
                sources = new Dictionary<object, float>();
                traitInversionSources[trait] = sources;
            }

            if (sources.TryGetValue(key, out float existingRatio) && Mathf.Approximately(existingRatio, clampedRatio))
            {
                return;
            }

            sources[key] = clampedRatio;
            RecalculateStats();
        }

        public void RemoveTraitInversion(EquipmentTrait trait, object source = null)
        {
            if (!traitInversionSources.TryGetValue(trait, out Dictionary<object, float> sources))
            {
                return;
            }

            object key = source ?? trait;
            if (!sources.Remove(key))
            {
                return;
            }

            if (sources.Count == 0)
            {
                traitInversionSources.Remove(trait);
            }

            RecalculateStats();
        }

        public float GetTraitInversionRatio(EquipmentTrait trait)
        {
            if (!traitInversionSources.TryGetValue(trait, out Dictionary<object, float> sources) || sources.Count == 0)
            {
                return 0f;
            }

            float maxRatio = 0f;
            foreach (float ratio in sources.Values)
            {
                if (ratio > maxRatio) maxRatio = ratio;
            }
            return maxRatio;
        }

        public float GetMaxTraitInversionRatio(IEnumerable<EquipmentTrait> traits)
        {
            if (traits == null) return 0f;

            float maxRatio = 0f;
            foreach (EquipmentTrait trait in traits)
            {
                float ratio = GetTraitInversionRatio(trait);
                if (ratio > maxRatio) maxRatio = ratio;
            }
            return maxRatio;
        }

        public bool IsTraitInverted(EquipmentTrait trait)
        {
            return GetTraitInversionRatio(trait) > 0f;
        }

        public void AddTemporaryStatModifier(StatModifier modifier)
        {
            temporaryModifiers.Add(modifier);
            RecalculateStats();
        }

        public void RemoveTemporaryStatModifier(StatModifier modifier)
        {
            temporaryModifiers.Remove(modifier);
            RecalculateStats();
        }

        private void RecalculateStats()
        {
            if (currentPlayerData == null)
            {
                currentPlayerData = Instantiate(basePlayerData);
            }
            else
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(basePlayerData), currentPlayerData);
            }

            List<StatModifier> allModifiers = new List<StatModifier>();
            appliedRangedWeaponData = null;

            if (equipmentDataManager != null)
            {
                foreach (var equippedItem in equipmentDataManager.EquippedItems.Values)
                {
                    if (equippedItem != null)
                    {
                        if (equippedItem is WeaponData weaponData && weaponData.IsRuntimeAvailable)
                        {
                            appliedRangedWeaponData = weaponData;
                            allModifiers.Add(new StatModifier { stat = StatType.RangedDamage, value = weaponData.damage, isPercentage = false });
                        }

                        if (equippedItem.statModifiers != null)
                        {
                            // 장비 특성들에 해당하는 반전 비율 중 가장 큰 값 하나만 적용한다.
                            float inversionRatio = GetMaxTraitInversionRatio(equippedItem.traits);

                            foreach (var mod in equippedItem.statModifiers)
                            {
                                // 반전 대상 장비이면서 감소(-) 스탯인 경우에만 비율식을 적용한다.
                                float finalValue = mod.value;
                                if (inversionRatio > 0f && finalValue < 0f)
                                {
                                    finalValue = finalValue * (1f - inversionRatio);
                                }

                                allModifiers.Add(new StatModifier 
                                { 
                                    stat = mod.stat, 
                                    value = finalValue, 
                                    isPercentage = mod.isPercentage 
                                });
                            }
                        }
                    }
                }
            }

            if (temporaryModifiers != null)
            {
                allModifiers.AddRange(temporaryModifiers);
            }
            allModifiers.AddRange(statueBonuses);

            // 고정 수치 먼저 적용
            float nonWeaponFlatRangedDamage = 0f;
            foreach (var mod in allModifiers)
            {
                if (!mod.isPercentage)
                {
                    if (mod.stat == StatType.All)
                    {
                        nonWeaponFlatRangedDamage += mod.value;
                        foreach (StatType st in Enum.GetValues(typeof(StatType)))
                        {
                            if (st != StatType.All) ApplyModifierToPlayer(st, mod.value, false);
                        }
                    }
                    else
                    {
                        if (mod.stat == StatType.RangedDamage)
                        {
                            nonWeaponFlatRangedDamage += mod.value;
                        }
                        ApplyModifierToPlayer(mod.stat, mod.value, false);
                    }
                }
            }
            if (appliedRangedWeaponData != null)
            {
                nonWeaponFlatRangedDamage -= appliedRangedWeaponData.damage;
            }
            cachedNonWeaponFlatRangedDamage = nonWeaponFlatRangedDamage;

            // 퍼센트 증가치 합산 후 적용
            Dictionary<StatType, float> percentageSums = new Dictionary<StatType, float>();
            float allStatsPercentage = 0f;

            foreach (var mod in allModifiers)
            {
                if (mod.isPercentage)
                {
                    if (mod.stat == StatType.All)
                    {
                        allStatsPercentage += mod.value;
                    }
                    else
                    {
                        if (!percentageSums.ContainsKey(mod.stat))
                            percentageSums[mod.stat] = 0f;
                        percentageSums[mod.stat] += mod.value;
                    }
                }
            }

            // 모든 StatType에 대해 (All 제외) 합산된 퍼센트 적용
            foreach (StatType st in Enum.GetValues(typeof(StatType)))
            {
                if (st == StatType.All) continue;

                float specificSum = percentageSums.ContainsKey(st) ? percentageSums[st] : 0f;
                bool excludeAllStats = st == StatType.SkillCooldown || st == StatType.DashCooldown;
                float totalSum = specificSum + (excludeAllStats ? 0f : allStatsPercentage);

                if (totalSum != 0)
                {
                    ApplyModifierToPlayer(st, totalSum, true);
                }
            }

            float rangedPctSum = (percentageSums.ContainsKey(StatType.RangedDamage) ? percentageSums[StatType.RangedDamage] : 0f) + allStatsPercentage;
            cachedRangedDamagePercentMultiplier = Mathf.Max(0f, 1f + rangedPctSum);

            // 테스트 중에도 장비 변경이나 능력치 재계산 후 치명타 확률을 정확히 100%로 유지한다.
            if (debugGuaranteedCritical) currentPlayerData.critChance = 1f;

            // 유리 칼 (Glass Sword) 유물 효과 적용: 최대 체력 50 고정
            if (playerRelicManager != null && playerRelicManager.IsRelicActive("Glass Sword"))
            {
                currentPlayerData.maxHealth = 50f;
            }

            // 밸런스 및 물리 안정성을 위한 스탯 안전 상한·하한(Hard Cap) 적용
            currentPlayerData.maxHealth = Mathf.Max(1f, currentPlayerData.maxHealth);
            currentPlayerData.maxMana = Mathf.Max(0f, currentPlayerData.maxMana);
            currentPlayerData.manaRegenPerSecond = Mathf.Max(0f, currentPlayerData.manaRegenPerSecond);
            currentPlayerData.rangedDamage = Mathf.Max(0f, currentPlayerData.rangedDamage);
            currentPlayerData.rangedSpeed = Mathf.Clamp(currentPlayerData.rangedSpeed, 0.1f, 3.0f);
            currentPlayerData.skillDamageMultiplier = Mathf.Max(0f, currentPlayerData.skillDamageMultiplier);
            currentPlayerData.skillCooldownMultiplier = Mathf.Clamp(currentPlayerData.skillCooldownMultiplier, 0.35f, 3.0f);
            currentPlayerData.critChance = Mathf.Clamp01(currentPlayerData.critChance);
            currentPlayerData.critDamageMultiplier = Mathf.Max(1f, currentPlayerData.critDamageMultiplier);
            currentPlayerData.lifesteal = Mathf.Clamp(currentPlayerData.lifesteal, 0f, 0.2f);
            currentPlayerData.chargeTimeReduction = Mathf.Clamp(currentPlayerData.chargeTimeReduction, 0f, 0.75f);
            currentPlayerData.extraProjectiles = Mathf.Clamp(currentPlayerData.extraProjectiles, 0f, 5f);
            currentPlayerData.dashCooldown = Mathf.Max(0.2f, currentPlayerData.dashCooldown);

            if (playerHealth != null) playerHealth.UpdateMaxHealth(currentPlayerData.maxHealth);
            GetComponent<PlayerSkillManager>()?.UpdateManaStats(currentPlayerData.maxMana, currentPlayerData.manaRegenPerSecond);

            // 이동 속도 및 대시 속도 최대치 상한선(Safety Cap) 적용하여 물리 엔진 오작동 방지
            currentPlayerData.moveSpeed = Mathf.Clamp(currentPlayerData.moveSpeed, 0f, 8.0f);
            currentPlayerData.dashSpeed = Mathf.Clamp(currentPlayerData.dashSpeed, 0f, MaxDashSpeed);

            OnPlayerStatsChanged?.Invoke();
        }

        private void ApplyModifierToPlayer(StatType stat, float value, bool isPercentage)
        {
            // 구형 데이터에 남은 근접 보정과 전체 능력치 효과가 폐기된 능력치를 변경하지 않게 합니다.
            if (stat.IsRetired()) return;

            switch (stat)
            {
                case StatType.MaxHealth:
                    if (isPercentage) currentPlayerData.maxHealth *= (1 + value);
                    else currentPlayerData.maxHealth += value;
                    break;
                case StatType.MaxMana:
                    if (isPercentage) currentPlayerData.maxMana *= (1 + value);
                    else currentPlayerData.maxMana += value;
                    break;
                case StatType.ManaRegenPerSecond:
                    if (isPercentage) currentPlayerData.manaRegenPerSecond *= (1 + value);
                    else currentPlayerData.manaRegenPerSecond += value;
                    break;
                case StatType.SkillDamage:
                    if (isPercentage) currentPlayerData.skillDamageMultiplier *= (1 + value);
                    else currentPlayerData.skillDamageMultiplier += value;
                    break;
                case StatType.SkillCooldown:
                    if (isPercentage) currentPlayerData.skillCooldownMultiplier *= (1 + value);
                    else currentPlayerData.skillCooldownMultiplier += value;
                    break;
                case StatType.Defense:
                    if (isPercentage) currentPlayerData.defense *= (1 + value);
                    else currentPlayerData.defense += value;
                    break;
                case StatType.MoveSpeed:
                    if (isPercentage) currentPlayerData.moveSpeed *= (1 + value);
                    else currentPlayerData.moveSpeed += value;
                    break;
                case StatType.RangedDamage:
                    if (isPercentage) currentPlayerData.rangedDamage *= (1 + value);
                    else currentPlayerData.rangedDamage += value;
                    break;
                case StatType.RangedSpeed:
                    if (isPercentage) currentPlayerData.rangedSpeed *= (1 + value);
                    else currentPlayerData.rangedSpeed += value;
                    break;
                case StatType.DashSpeed:
                    if (isPercentage) currentPlayerData.dashSpeed *= (1 + value);
                    else currentPlayerData.dashSpeed += value;
                    break;
                case StatType.DashDuration:
                    if (isPercentage) currentPlayerData.dashDuration *= (1 + value);
                    else currentPlayerData.dashDuration += value;
                    break;
                case StatType.DashCooldown:
                    if (isPercentage) currentPlayerData.dashCooldown *= (1 + value);
                    else currentPlayerData.dashCooldown += value;
                    break;
                case StatType.ExtraProjectiles:
                    if (isPercentage) currentPlayerData.extraProjectiles *= (1 + value);
                    else currentPlayerData.extraProjectiles += value;
                    break;
                case StatType.ProjectileSize:
                    if (isPercentage) currentPlayerData.projectileSizeMultiplier *= (1 + value);
                    else currentPlayerData.projectileSizeMultiplier += value;
                    break;
                case StatType.ChargeTimeReduction:
                    if (isPercentage) currentPlayerData.chargeTimeReduction *= (1 + value);
                    else currentPlayerData.chargeTimeReduction += value;
                    break;
                case StatType.CritChance:
                    if (isPercentage) currentPlayerData.critChance *= (1 + value);
                    else currentPlayerData.critChance += value;
                    break;
                case StatType.CritDamage:
                    if (isPercentage) currentPlayerData.critDamageMultiplier *= (1 + value);
                    else currentPlayerData.critDamageMultiplier += value;
                    break;
                case StatType.Lifesteal:
                    if (isPercentage) currentPlayerData.lifesteal *= (1 + value);
                    else currentPlayerData.lifesteal += value;
                    break;
                default:
                    Debug.LogError($"[PlayerManager] Invalid stat type: {stat}");
                    break;
            }
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            if (saveData == null) return;
            saveData.statueBonuses = statueBonuses.ConvertAll(bonus => new StatModifier
                { stat = bonus.stat, value = bonus.value, isPercentage = true });
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            if (saveData == null) return;
            statueBonuses.Clear();
            foreach (var bonus in saveData.statueBonuses ?? new List<StatModifier>())
                if (bonus != null && bonus.value > 0f && !float.IsNaN(bonus.value) && !float.IsInfinity(bonus.value) &&
                    (bonus.stat == StatType.RangedDamage || bonus.stat == StatType.MaxHealth || bonus.stat == StatType.RangedSpeed))
                    statueBonuses.Add(new StatModifier { stat = bonus.stat, value = bonus.value, isPercentage = true });
            if (currentPlayerData != null) RecalculateStats();
        }
    }
}
