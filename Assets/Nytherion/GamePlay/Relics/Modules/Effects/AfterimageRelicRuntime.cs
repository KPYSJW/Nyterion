using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 근접 공격 1회 시작 시 메트로놈과 잔상 세트의 발동 판정 결과를 담습니다.
    /// </summary>
    public readonly struct MeleeAttackTriggerResult
    {
        public static readonly MeleeAttackTriggerResult None = new MeleeAttackTriggerResult(0, false, 1f, 1f, false, 0f);

        public readonly int AttackCount;
        public readonly bool TriggerMetronome;
        public readonly float MetronomeDamageMultiplier;
        public readonly float MetronomeSizeMultiplier;
        public readonly bool TriggerAfterimage;
        public readonly float AfterimageDamageRatio;

        public MeleeAttackTriggerResult(
            int attackCount,
            bool triggerMetronome,
            float metronomeDamageMultiplier,
            float metronomeSizeMultiplier,
            bool triggerAfterimage,
            float afterimageDamageRatio)
        {
            AttackCount = attackCount;
            TriggerMetronome = triggerMetronome;
            MetronomeDamageMultiplier = metronomeDamageMultiplier;
            MetronomeSizeMultiplier = metronomeSizeMultiplier;
            TriggerAfterimage = triggerAfterimage;
            AfterimageDamageRatio = afterimageDamageRatio;
        }
    }

    /// <summary>
    /// "잔상" 세트 효과와 "메트로놈" 유물의 근접 공격 횟수·보너스를 플레이어 단위로 집계·관리합니다.
    /// 모든 효과는 근접 무기를 장착했을 때만 적용되며, 무기 교체·사망·비활성화 시 상태를 정리합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AfterimageRelicRuntime : MonoBehaviour
    {
        private readonly struct SetBonusEntry
        {
            public readonly float AttackDamageBonus;
            public readonly int AfterimageInterval;
            public readonly float AfterimageDamageRatio;

            public SetBonusEntry(float attackDamageBonus, int afterimageInterval, float afterimageDamageRatio)
            {
                AttackDamageBonus = attackDamageBonus;
                AfterimageInterval = afterimageInterval;
                AfterimageDamageRatio = afterimageDamageRatio;
            }
        }

        private readonly struct MetronomeEntry
        {
            public readonly int AttackInterval;
            public readonly float DamageBonus;
            public readonly float SizeBonus;

            public MetronomeEntry(int attackInterval, float damageBonus, float sizeBonus)
            {
                AttackInterval = attackInterval;
                DamageBonus = damageBonus;
                SizeBonus = sizeBonus;
            }
        }

        private PlayerManager playerManager;
        private PlayerCombat playerCombat;
        private PlayerCombat subscribedPlayerCombat;
        private bool subscribedPlayerDied;

        private readonly Dictionary<object, SetBonusEntry> setBonusEntries = new Dictionary<object, SetBonusEntry>();
        private readonly Dictionary<object, MetronomeEntry> metronomeEntries = new Dictionary<object, MetronomeEntry>();

        // 집계 캐시
        private float setAttackDamageBonus;
        private int afterimageInterval;
        private float afterimageDamageRatio;
        private int metronomeInterval;
        private float metronomeDamageBonus;
        private float metronomeSizeBonus;

        // 근접 공격 횟수 및 추적 무기
        private int meleeAttackCount;
        private WeaponBase trackedWeapon;

        // 근접 장착 시에만 유지하는 세트 공격력 % 스탯 수정자
        private StatModifier activeSetAttackDamageModifier;
        private float activeSetAttackDamageValue;

        public float SetAttackDamageBonus => setAttackDamageBonus;
        public int AfterimageInterval => afterimageInterval;
        public float AfterimageDamageRatio => afterimageDamageRatio;
        public int MetronomeInterval => metronomeInterval;
        public float MetronomeDamageBonus => metronomeDamageBonus;
        public float MetronomeSizeBonus => metronomeSizeBonus;
        public int MeleeAttackCount => meleeAttackCount;
        public bool IsSetAttackDamageApplied => activeSetAttackDamageModifier != null;
        public float AppliedSetAttackDamageValue => activeSetAttackDamageModifier != null ? activeSetAttackDamageValue : 0f;
        public bool HasAnyActiveEffect => setBonusEntries.Count > 0 || metronomeEntries.Count > 0;
        public bool HasSubscribedEvents => subscribedPlayerCombat != null || subscribedPlayerDied;

        public static AfterimageRelicRuntime GetOrCreate(PlayerManager owner)
        {
            if (owner == null) return null;
            AfterimageRelicRuntime runtime = owner.GetComponent<AfterimageRelicRuntime>();
            if (runtime == null) runtime = owner.gameObject.AddComponent<AfterimageRelicRuntime>();
            runtime.BindOwner(owner);
            return runtime;
        }

        public static bool IsMeleeWeapon(WeaponBase weapon)
        {
            return weapon is ComboMeleeWeapon || weapon is MeleeWeapon;
        }

        public void BindOwner(PlayerManager owner)
        {
            if (owner == null) return;
            playerManager = owner;
            RefreshOwnerReferences();
            SyncSubscriptions();
            SyncSetAttackDamageModifier();
        }

        private void RefreshOwnerReferences()
        {
            if (playerManager == null) playerManager = GetComponent<PlayerManager>();
            if (playerManager == null) return;

            PlayerCombat resolvedCombat = playerManager.PlayerCombat != null
                ? playerManager.PlayerCombat
                : playerManager.GetComponent<PlayerCombat>();
            if (resolvedCombat != null) playerCombat = resolvedCombat;
        }

        private void SyncSubscriptions()
        {
            bool shouldSubscribe = isActiveAndEnabled && HasAnyActiveEffect;

            PlayerCombat targetCombat = shouldSubscribe ? playerCombat : null;
            if (subscribedPlayerCombat != targetCombat)
            {
                if (subscribedPlayerCombat != null)
                {
                    subscribedPlayerCombat.OnWeaponEquipped -= HandleWeaponEquipped;
                }
                subscribedPlayerCombat = targetCombat;
                if (subscribedPlayerCombat != null)
                {
                    subscribedPlayerCombat.OnWeaponEquipped += HandleWeaponEquipped;
                }
            }

            if (shouldSubscribe && !subscribedPlayerDied)
            {
                PlayerHealth.OnPlayerDied += HandlePlayerDied;
                subscribedPlayerDied = true;
            }
            else if (!shouldSubscribe && subscribedPlayerDied)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
                subscribedPlayerDied = false;
            }
        }

        private void UnsubscribeAll()
        {
            if (subscribedPlayerCombat != null)
            {
                subscribedPlayerCombat.OnWeaponEquipped -= HandleWeaponEquipped;
                subscribedPlayerCombat = null;
            }

            if (subscribedPlayerDied)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
                subscribedPlayerDied = false;
            }
        }

        // ============================================================
        // 효과 등록 / 해제
        // ============================================================

        public void ApplySetBonus(object source, float attackDamageBonus, int interval, float damageRatio)
        {
            if (source == null) return;
            setBonusEntries[source] = new SetBonusEntry(
                Mathf.Max(0f, attackDamageBonus),
                Mathf.Max(0, interval),
                Mathf.Max(0f, damageRatio));
            RecalculateAggregates();
            SyncSubscriptions();
            SyncSetAttackDamageModifier();
        }

        public void RemoveSetBonus(object source)
        {
            if (source == null) return;
            if (setBonusEntries.Remove(source))
            {
                RecalculateAggregates();
                if (!HasAnyActiveEffect)
                {
                    ResetAttackCount();
                }
                SyncSubscriptions();
                SyncSetAttackDamageModifier();
            }
        }

        public void ApplyMetronome(object source, int interval, float damageBonus, float sizeBonus)
        {
            if (source == null) return;
            metronomeEntries[source] = new MetronomeEntry(
                Mathf.Max(1, interval),
                Mathf.Max(0f, damageBonus),
                Mathf.Max(0f, sizeBonus));
            RecalculateAggregates();
            SyncSubscriptions();
        }

        public void RemoveMetronome(object source)
        {
            if (source == null) return;
            if (metronomeEntries.Remove(source))
            {
                RecalculateAggregates();
                if (!HasAnyActiveEffect)
                {
                    ResetAttackCount();
                }
                SyncSubscriptions();
            }
        }

        private void RecalculateAggregates()
        {
            setAttackDamageBonus = 0f;
            afterimageInterval = 0;
            afterimageDamageRatio = 0f;
            foreach (KeyValuePair<object, SetBonusEntry> pair in setBonusEntries)
            {
                SetBonusEntry entry = pair.Value;
                if (entry.AttackDamageBonus > setAttackDamageBonus)
                {
                    setAttackDamageBonus = entry.AttackDamageBonus;
                }
                if (entry.AfterimageInterval > 0 &&
                    (afterimageInterval == 0 || entry.AfterimageInterval < afterimageInterval))
                {
                    afterimageInterval = entry.AfterimageInterval;
                }
                if (entry.AfterimageDamageRatio > afterimageDamageRatio)
                {
                    afterimageDamageRatio = entry.AfterimageDamageRatio;
                }
            }

            metronomeInterval = 0;
            metronomeDamageBonus = 0f;
            metronomeSizeBonus = 0f;
            foreach (KeyValuePair<object, MetronomeEntry> pair in metronomeEntries)
            {
                MetronomeEntry entry = pair.Value;
                if (entry.AttackInterval > 0 &&
                    (metronomeInterval == 0 || entry.AttackInterval < metronomeInterval))
                {
                    metronomeInterval = entry.AttackInterval;
                }
                metronomeDamageBonus += entry.DamageBonus;
                metronomeSizeBonus += entry.SizeBonus;
            }
        }

        // ============================================================
        // 공격 횟수 판정 및 무기 교체 동기화
        // ============================================================

        /// <summary>
        /// 플레이어 근접 무기의 BeginStep이 실제로 시작될 때 1회 호출합니다.
        /// 세트와 메트로놈이 같은 공격 횟수를 공유합니다.
        /// </summary>
        public MeleeAttackTriggerResult RegisterMeleeAttack(WeaponBase weapon)
        {
            if (weapon == null || weapon.IsCloneWeapon || !isActiveAndEnabled || !IsMeleeWeapon(weapon))
            {
                return MeleeAttackTriggerResult.None;
            }

            if (!HasAnyActiveEffect)
            {
                return MeleeAttackTriggerResult.None;
            }

            if (trackedWeapon != weapon)
            {
                trackedWeapon = weapon;
                meleeAttackCount = 0;
            }

            meleeAttackCount++;

            bool triggerMetronome = metronomeInterval > 0 &&
                                    (metronomeDamageBonus > 0f || metronomeSizeBonus > 0f) &&
                                    meleeAttackCount % metronomeInterval == 0;
            float metronomeDmgMult = triggerMetronome ? 1f + metronomeDamageBonus : 1f;
            float metronomeSzMult = triggerMetronome ? 1f + metronomeSizeBonus : 1f;

            bool triggerAfterimage = afterimageInterval > 0 &&
                                     afterimageDamageRatio > 0f &&
                                     meleeAttackCount % afterimageInterval == 0;
            float ratio = triggerAfterimage ? afterimageDamageRatio : 0f;

            return new MeleeAttackTriggerResult(
                meleeAttackCount,
                triggerMetronome,
                metronomeDmgMult,
                metronomeSzMult,
                triggerAfterimage,
                ratio);
        }

        public void ResetAttackCount()
        {
            meleeAttackCount = 0;
            trackedWeapon = null;
        }

        public void SyncSetAttackDamageModifier()
        {
            RefreshOwnerReferences();

            bool shouldApply = isActiveAndEnabled &&
                               setAttackDamageBonus > 0f &&
                               playerManager != null &&
                               IsMeleeWeaponEquipped();

            if (!shouldApply)
            {
                ClearSetAttackDamageModifier();
                return;
            }

            if (activeSetAttackDamageModifier != null &&
                Mathf.Approximately(activeSetAttackDamageValue, setAttackDamageBonus))
            {
                return;
            }

            ClearSetAttackDamageModifier();

            activeSetAttackDamageModifier = new StatModifier
            {
                stat = StatType.RangedDamage,
                value = setAttackDamageBonus,
                valuePerLevel = 0f,
                isPercentage = true
            };
            activeSetAttackDamageValue = setAttackDamageBonus;
            playerManager.AddTemporaryStatModifier(activeSetAttackDamageModifier);
        }

        private void ClearSetAttackDamageModifier()
        {
            if (activeSetAttackDamageModifier != null)
            {
                if (playerManager != null)
                {
                    playerManager.RemoveTemporaryStatModifier(activeSetAttackDamageModifier);
                }
                activeSetAttackDamageModifier = null;
                activeSetAttackDamageValue = 0f;
            }
        }

        private bool IsMeleeWeaponEquipped()
        {
            if (playerCombat == null) return false;
            WeaponBase current = playerCombat.currentWeapon;
            return current != null && !current.IsCloneWeapon && IsMeleeWeapon(current);
        }

        private void HandleWeaponEquipped(WeaponBase weapon)
        {
            meleeAttackCount = 0;
            trackedWeapon = weapon;
            SyncSetAttackDamageModifier();
        }

        private void HandlePlayerDied()
        {
            ResetAttackCount();
        }

        private void OnEnable()
        {
            RefreshOwnerReferences();
            SyncSubscriptions();
            SyncSetAttackDamageModifier();
        }

        private void OnDisable()
        {
            UnsubscribeAll();
            ClearSetAttackDamageModifier();
            ResetAttackCount();
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
            ClearSetAttackDamageModifier();
            ResetAttackCount();
        }
    }
}
