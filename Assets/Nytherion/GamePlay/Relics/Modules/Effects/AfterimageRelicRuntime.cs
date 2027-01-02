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
    /// "잔상" 세트 효과와 "메트로놈"·"필름" 유물의 근접 공격 횟수·보너스를 플레이어 단위로 집계·관리합니다.
    /// 모든 효과는 근접 무기를 장착했을 때만 적용되며, 무기 교체·사망·비활성화 시 상태를 정리합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AfterimageRelicRuntime : MonoBehaviour
    {
        private readonly struct SetBonusEntry
        {
            public readonly float AttackDamageBonus;
            public readonly float AttackSpeedBonus;

            public SetBonusEntry(float attackDamageBonus, float attackSpeedBonus)
            {
                AttackDamageBonus = attackDamageBonus;
                AttackSpeedBonus = attackSpeedBonus;
            }
        }

        private readonly struct AfterimageFilmEntry
        {
            public readonly int AttackInterval;
            public readonly float DamageRatio;

            public AfterimageFilmEntry(int attackInterval, float damageRatio)
            {
                AttackInterval = attackInterval;
                DamageRatio = damageRatio;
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
        private readonly Dictionary<object, AfterimageFilmEntry> afterimageFilmEntries = new Dictionary<object, AfterimageFilmEntry>();
        private readonly Dictionary<object, MetronomeEntry> metronomeEntries = new Dictionary<object, MetronomeEntry>();

        // 집계 캐시
        private float setAttackDamageBonus;
        private float setAttackSpeedBonus;
        private int afterimageInterval;
        private float afterimageDamageRatio;
        private int metronomeInterval;
        private float metronomeDamageBonus;
        private float metronomeSizeBonus;

        // 근접 공격 횟수 및 추적 무기
        private int meleeAttackCount;
        private WeaponBase trackedWeapon;

        // 근접 장착 시에만 유지하는 세트 공격력·공격 속도 % 스탯 수정자
        private StatModifier activeSetAttackDamageModifier;
        private float activeSetAttackDamageValue;
        private StatModifier activeSetAttackSpeedModifier;
        private float activeSetAttackSpeedValue;

        public float SetAttackDamageBonus => setAttackDamageBonus;
        public float SetAttackSpeedBonus => setAttackSpeedBonus;
        public int AfterimageInterval => afterimageInterval;
        public float AfterimageDamageRatio => afterimageDamageRatio;
        public int MetronomeInterval => metronomeInterval;
        public float MetronomeDamageBonus => metronomeDamageBonus;
        public float MetronomeSizeBonus => metronomeSizeBonus;
        public int MeleeAttackCount => meleeAttackCount;
        public bool IsSetAttackDamageApplied => activeSetAttackDamageModifier != null;
        public float AppliedSetAttackDamageValue => activeSetAttackDamageModifier != null ? activeSetAttackDamageValue : 0f;
        public bool IsSetAttackSpeedApplied => activeSetAttackSpeedModifier != null;
        public float AppliedSetAttackSpeedValue => activeSetAttackSpeedModifier != null ? activeSetAttackSpeedValue : 0f;
        public bool HasAnyActiveEffect => setBonusEntries.Count > 0 || afterimageFilmEntries.Count > 0 || metronomeEntries.Count > 0;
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

        public void ApplySetBonus(object source, float attackDamageBonus, float attackSpeedBonus = 0f)
        {
            if (source == null) return;
            setBonusEntries[source] = new SetBonusEntry(
                Mathf.Max(0f, attackDamageBonus),
                Mathf.Max(0f, attackSpeedBonus));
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

        public void ApplyAfterimageFilm(object source, int interval, float damageRatio)
        {
            if (source == null) return;
            afterimageFilmEntries[source] = new AfterimageFilmEntry(
                Mathf.Max(1, interval),
                Mathf.Max(0f, damageRatio));
            RecalculateAggregates();
            SyncSubscriptions();
        }

        public void RemoveAfterimageFilm(object source)
        {
            if (source == null) return;
            if (afterimageFilmEntries.Remove(source))
            {
                RecalculateAggregates();
                if (!HasAnyActiveEffect)
                {
                    ResetAttackCount();
                }
                SyncSubscriptions();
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
            setAttackSpeedBonus = 0f;
            foreach (KeyValuePair<object, SetBonusEntry> pair in setBonusEntries)
            {
                SetBonusEntry entry = pair.Value;
                if (entry.AttackDamageBonus > setAttackDamageBonus)
                {
                    setAttackDamageBonus = entry.AttackDamageBonus;
                }
                if (entry.AttackSpeedBonus > setAttackSpeedBonus)
                {
                    setAttackSpeedBonus = entry.AttackSpeedBonus;
                }
            }

            afterimageInterval = 0;
            afterimageDamageRatio = 0f;
            foreach (KeyValuePair<object, AfterimageFilmEntry> pair in afterimageFilmEntries)
            {
                AfterimageFilmEntry entry = pair.Value;
                if (entry.AttackInterval > 0 &&
                    (afterimageInterval == 0 || entry.AttackInterval < afterimageInterval))
                {
                    afterimageInterval = entry.AttackInterval;
                }
                if (entry.DamageRatio > afterimageDamageRatio)
                {
                    afterimageDamageRatio = entry.DamageRatio;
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

            bool meleeEquipped = isActiveAndEnabled &&
                                 playerManager != null &&
                                 IsMeleeWeaponEquipped();

            bool shouldApplyDamage = meleeEquipped && setAttackDamageBonus > 0f;
            if (!shouldApplyDamage)
            {
                ClearSetAttackDamageModifierOnly();
            }
            else if (activeSetAttackDamageModifier == null ||
                     !Mathf.Approximately(activeSetAttackDamageValue, setAttackDamageBonus))
            {
                ClearSetAttackDamageModifierOnly();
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

            bool shouldApplySpeed = meleeEquipped && setAttackSpeedBonus > 0f;
            if (!shouldApplySpeed)
            {
                ClearSetAttackSpeedModifierOnly();
            }
            else if (activeSetAttackSpeedModifier == null ||
                     !Mathf.Approximately(activeSetAttackSpeedValue, setAttackSpeedBonus))
            {
                ClearSetAttackSpeedModifierOnly();
                activeSetAttackSpeedModifier = new StatModifier
                {
                    stat = StatType.RangedSpeed,
                    value = setAttackSpeedBonus,
                    valuePerLevel = 0f,
                    isPercentage = true
                };
                activeSetAttackSpeedValue = setAttackSpeedBonus;
                playerManager.AddTemporaryStatModifier(activeSetAttackSpeedModifier);
            }
        }

        private void ClearSetAttackDamageModifier()
        {
            ClearSetAttackDamageModifierOnly();
            ClearSetAttackSpeedModifierOnly();
        }

        private void ClearSetAttackDamageModifierOnly()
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

        private void ClearSetAttackSpeedModifierOnly()
        {
            if (activeSetAttackSpeedModifier != null)
            {
                if (playerManager != null)
                {
                    playerManager.RemoveTemporaryStatModifier(activeSetAttackSpeedModifier);
                }
                activeSetAttackSpeedModifier = null;
                activeSetAttackSpeedValue = 0f;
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
