using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Stage;
using Nytherion.Data.ScriptableObjects.Synergy;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.Core.Data;
using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;

namespace Nytherion.Core.Managers
{
    public readonly struct PlayerDamageEventData
    {
        public EnemyBase Target { get; }
        public float DamageAmount { get; }
        public bool IsCritical { get; }
        public bool IsChainDamage { get; }
        public bool IsDamageOverTime { get; }
        public IReadOnlyList<EquipmentTrait> AttackTraits { get; }
        public bool TargetWasChilled { get; }
        public bool TargetWasCursed { get; }

        public PlayerDamageEventData(
            EnemyBase target,
            float damageAmount,
            bool isCritical,
            bool isChainDamage,
            bool isDamageOverTime = false,
            IReadOnlyList<EquipmentTrait> attackTraits = null,
            bool targetWasChilled = false,
            bool targetWasCursed = false)
        {
            Target = target;
            DamageAmount = damageAmount;
            IsCritical = isCritical;
            IsChainDamage = isChainDamage;
            IsDamageOverTime = isDamageOverTime;
            AttackTraits = attackTraits;
            TargetWasChilled = targetWasChilled;
            TargetWasCursed = targetWasCursed;
        }

        public bool HasAttackTrait(EquipmentTrait trait)
        {
            if (AttackTraits == null) return false;
            for (int i = 0; i < AttackTraits.Count; i++)
                if (AttackTraits[i] == trait) return true;
            return false;
        }
    }

    public class EventManager : BaseManager
    {
        public event Action<EnemyBase> OnEnemySpawned;
        public event Action<EnemyBase> OnEnemyDied;
        public event Action OnStatueTrialCompleted;
        public event Action OnCrystalDefenseSucceeded;
        public event Action<float> OnEnemyDamagedByPlayer;
        public event Action<float, bool> OnEnemyDamagedByPlayerWithCrit;
        public event Action<PlayerDamageEventData> OnEnemyDamagedByPlayerDetailed;
        public event Action<StageData> OnBossClearedEvent;
        public event Action<WeaponData, RelicData, WeaponRelicSynergyData> OnSynergyEvaluated;

        public event Action<Vector2, int, float, Transform, string> OnPlayerRangedAttack;
        public event Action OnPlayerDashStarted;

        public event Action<InteractableType> OnInteraction;

        public event Action OnOpenInventoryForShop;
        public event Action OnCloseInventoryForShop;

        public void TriggerPlayerRangedAttack(Vector2 direction, int projectileCount, float baseDamage, Transform firePoint, string poolTag)
        {
            OnPlayerRangedAttack?.Invoke(direction, projectileCount, baseDamage, firePoint, poolTag);
        }

        public void TriggerPlayerDashStarted()
        {
            OnPlayerDashStarted?.Invoke();
        }

        public void TriggerInteractionEvent(InteractableType type)
        {
            OnInteraction?.Invoke(type);
        }
        public void TriggerEnemyDamagedByPlayer(float damageAmount)
        {
            OnEnemyDamagedByPlayer?.Invoke(damageAmount);
            OnEnemyDamagedByPlayerWithCrit?.Invoke(damageAmount, false);
        }
        public void TriggerEnemyDamagedByPlayerWithCrit(float damageAmount, bool isCritical)
        {
            OnEnemyDamagedByPlayerWithCrit?.Invoke(damageAmount, isCritical);
        }
        public void TriggerEnemyDamagedByPlayerWithCrit(
            float damageAmount,
            bool isCritical,
            EnemyBase target,
            bool isChainDamage,
            bool isDamageOverTime = false,
            IReadOnlyList<EquipmentTrait> attackTraits = null,
            bool targetWasChilled = false,
            bool targetWasCursed = false)
        {
            OnEnemyDamagedByPlayerWithCrit?.Invoke(damageAmount, isCritical);
            OnEnemyDamagedByPlayerDetailed?.Invoke(new PlayerDamageEventData(
                target,
                damageAmount,
                isCritical,
                isChainDamage,
                isDamageOverTime,
                attackTraits,
                targetWasChilled,
                targetWasCursed));
        }
        public void TriggerOpenInventoryForShop()
        {
            OnOpenInventoryForShop?.Invoke();
        }
         public void TriggerCloseInventoryForShop()
        {
            OnCloseInventoryForShop?.Invoke();
        }
        public void TriggerEnemySpawned(EnemyBase enemy)
        {
            OnEnemySpawned?.Invoke(enemy);
        }
        public void TriggerEnemyDeathEvent(EnemyBase enemy)
        {
            OnEnemyDied?.Invoke(enemy);
        }
        public void TriggerStatueTrialCompleted()
        {
            OnStatueTrialCompleted?.Invoke();
        }
        public void TriggerCrystalDefenseSucceeded()
        {
            OnCrystalDefenseSucceeded?.Invoke();
        }
        public void TriggerBossClearedEvent(StageData stage)
        {
            OnBossClearedEvent?.Invoke(stage);
        }
        public void RegisterEnemyDeathListener(Action<EnemyBase> listener) 
        {
            OnEnemyDied += listener;
        }

        public void UnregisterEnemyDeathListener(Action<EnemyBase> listener) 
        {
            OnEnemyDied -= listener;
        }
        public void RegisterBossClearedListener(Action<StageData> listener)
        {
            OnBossClearedEvent += listener;
        }
        public void UnregisterBossClearedListener(Action<StageData> listener)
        {
            OnBossClearedEvent -= listener;
        }
        public void TriggerSynergyEvaluated(WeaponData weapon, RelicData relic, WeaponRelicSynergyData synergy)
        {
            OnSynergyEvaluated?.Invoke(weapon, relic, synergy);
        }

        public void TriggerEvent(string eventName, object eventData = null)
        {
            // TODO: Implement generic event system if needed
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            // EventManager는 저장할 데이터가 없음
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            // EventManager는 로드할 데이터가 없음
        }
    }
}
