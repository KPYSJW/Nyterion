using System;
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
    /// "황야의 무법자" 세트 및 무법자 전용 유물들의 효과를 플레이어 단위로 집계·관리하는 런타임 컴포넌트입니다.
    /// OutlawWeaponData 원본을 수정하지 않고, OutlawWeapon이 이 컴포넌트의 집계 값을 읽어 동작합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OutlawRelicRuntime : MonoBehaviour
    {
        public const float MaxPonchoDamageReduction = 0.50f;

        private readonly struct SetBonusEntry
        {
            public readonly float ReloadDurationReduction;
            public readonly float ReloadAttackSpeedBonus;
            public readonly float ReloadAttackSpeedDuration;
            public readonly bool LastShotGuaranteedCrit;
            public readonly float LastShotDamageBonus;
            public readonly float AllShotsDamageBonus;

            public SetBonusEntry(
                float reloadDurationReduction,
                float reloadAttackSpeedBonus,
                float reloadAttackSpeedDuration,
                bool lastShotGuaranteedCrit,
                float lastShotDamageBonus,
                float allShotsDamageBonus)
            {
                ReloadDurationReduction = reloadDurationReduction;
                ReloadAttackSpeedBonus = reloadAttackSpeedBonus;
                ReloadAttackSpeedDuration = reloadAttackSpeedDuration;
                LastShotGuaranteedCrit = lastShotGuaranteedCrit;
                LastShotDamageBonus = lastShotDamageBonus;
                AllShotsDamageBonus = allShotsDamageBonus;
            }
        }

        private PlayerManager playerManager;
        private PlayerCombat playerCombat;
        private PlayerHealth playerHealth;

        private EventManager subscribedEventManager;
        private PlayerCombat subscribedPlayerCombat;

        private readonly Dictionary<object, float> whiskeyHealRatios = new Dictionary<object, float>();
        private readonly Dictionary<object, int> holsterAmmoCounts = new Dictionary<object, int>();
        private readonly Dictionary<object, float> cowboyHatBonuses = new Dictionary<object, float>();
        private readonly Dictionary<object, float> ponchoReductions = new Dictionary<object, float>();
        private readonly Dictionary<object, int> bandolierBonuses = new Dictionary<object, int>();
        private readonly Dictionary<object, SetBonusEntry> setBonusEntries = new Dictionary<object, SetBonusEntry>();

        // 집계 캐시
        private float totalReloadHealRatio;
        private int totalHolsterAmmoCount;
        private float totalFirstShotDamageBonus;
        private float totalPonchoDamageReduction;
        private int totalBonusMagazineSize;
        private float reloadDurationReductionRatio;
        private float reloadAttackSpeedBonus;
        private float reloadAttackSpeedDuration;
        private bool lastShotGuaranteedCrit;
        private float lastShotDamageBonus;
        private float allShotsDamageBonus;

        // 4세트 재장전 완료 공속 버프 상태
        private StatModifier activeReloadAttackSpeedModifier;
        private float activeReloadAttackSpeedValue;
        private float reloadAttackSpeedRemaining;

        // 판초 재장전 중 받는 피해 감소 상태
        private PlayerHealth appliedPonchoHealth;
        private float appliedPonchoMultiplier;

        public float TotalReloadHealRatio => totalReloadHealRatio;
        public int TotalHolsterAmmoCount => totalHolsterAmmoCount;
        public float FirstShotDamageBonus => totalFirstShotDamageBonus;
        public float PonchoDamageReduction => totalPonchoDamageReduction;
        public int BonusMagazineSize => totalBonusMagazineSize;
        public float ReloadDurationReductionRatio => reloadDurationReductionRatio;
        public float ReloadDurationMultiplier => Mathf.Clamp(1f - reloadDurationReductionRatio, 0.1f, 1f);
        public float ReloadAttackSpeedBonus => reloadAttackSpeedBonus;
        public float ReloadAttackSpeedDuration => reloadAttackSpeedDuration;
        public bool LastShotGuaranteedCrit => lastShotGuaranteedCrit;
        public float LastShotDamageBonus => lastShotDamageBonus;
        public float AllShotsDamageBonus => allShotsDamageBonus;
        public bool IsReloadAttackSpeedBuffActive => activeReloadAttackSpeedModifier != null && reloadAttackSpeedRemaining > 0f;
        public float ReloadAttackSpeedRemaining => IsReloadAttackSpeedBuffActive ? reloadAttackSpeedRemaining : 0f;
        public bool IsPonchoReductionApplied => appliedPonchoHealth != null && appliedPonchoMultiplier > 0f;
        public float AppliedPonchoDamageMultiplier => IsPonchoReductionApplied ? appliedPonchoMultiplier : 1f;

        public static OutlawRelicRuntime GetOrCreate(PlayerManager owner)
        {
            if (owner == null) return null;
            OutlawRelicRuntime runtime = owner.GetComponent<OutlawRelicRuntime>();
            if (runtime == null) runtime = owner.gameObject.AddComponent<OutlawRelicRuntime>();
            runtime.BindOwner(owner);
            return runtime;
        }

        public void BindOwner(PlayerManager owner)
        {
            if (owner == null) return;
            playerManager = owner;
            RefreshOwnerReferences();
            SyncSubscriptions();

            OutlawWeapon equipped = GetEquippedOutlawWeapon();
            if (equipped != null)
            {
                equipped.BindRelicRuntime(this);
            }
            SyncPonchoDamageReduction();
        }

        private void RefreshOwnerReferences()
        {
            if (playerManager == null) playerManager = GetComponent<PlayerManager>();
            if (playerManager == null) return;

            PlayerCombat resolvedCombat = playerManager.PlayerCombat != null
                ? playerManager.PlayerCombat
                : playerManager.GetComponent<PlayerCombat>();
            if (resolvedCombat != null) playerCombat = resolvedCombat;

            PlayerHealth resolvedHealth = playerManager.playerHealth != null
                ? playerManager.playerHealth
                : playerManager.GetComponent<PlayerHealth>();
            if (resolvedHealth != null) playerHealth = resolvedHealth;
        }

        private void SyncSubscriptions()
        {
            EventManager targetEventManager = isActiveAndEnabled && playerManager != null
                ? playerManager.EventManager
                : null;
            if (subscribedEventManager != targetEventManager)
            {
                if (subscribedEventManager != null)
                {
                    subscribedEventManager.OnPlayerDashStarted -= HandlePlayerDashStarted;
                }
                subscribedEventManager = targetEventManager;
                if (subscribedEventManager != null)
                {
                    subscribedEventManager.OnPlayerDashStarted += HandlePlayerDashStarted;
                }
            }

            PlayerCombat targetCombat = isActiveAndEnabled ? playerCombat : null;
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
        }

        private void UnsubscribeAll()
        {
            if (subscribedEventManager != null)
            {
                subscribedEventManager.OnPlayerDashStarted -= HandlePlayerDashStarted;
                subscribedEventManager = null;
            }

            if (subscribedPlayerCombat != null)
            {
                subscribedPlayerCombat.OnWeaponEquipped -= HandleWeaponEquipped;
                subscribedPlayerCombat = null;
            }
        }

        // ============================================================
        // 효과 등록 / 해제
        // ============================================================

        public void ApplyWhiskeyBottle(object source, float maxHealthHealRatio)
        {
            if (source == null) return;
            whiskeyHealRatios[source] = Mathf.Max(0f, maxHealthHealRatio);
            RecalculateAggregates();
        }

        public void RemoveWhiskeyBottle(object source)
        {
            if (source == null) return;
            if (whiskeyHealRatios.Remove(source))
            {
                RecalculateAggregates();
            }
        }

        public void ApplyHolster(object source, int ammoCount)
        {
            if (source == null) return;
            holsterAmmoCounts[source] = Mathf.Max(0, ammoCount);
            RecalculateAggregates();
            SyncSubscriptions();
        }

        public void RemoveHolster(object source)
        {
            if (source == null) return;
            if (holsterAmmoCounts.Remove(source))
            {
                RecalculateAggregates();
            }
        }

        public void ApplyCowboyHat(object source, float firstShotDamageBonus)
        {
            if (source == null) return;
            cowboyHatBonuses[source] = Mathf.Max(0f, firstShotDamageBonus);
            RecalculateAggregates();
        }

        public void RemoveCowboyHat(object source)
        {
            if (source == null) return;
            if (cowboyHatBonuses.Remove(source))
            {
                RecalculateAggregates();
            }
        }

        public void ApplyPoncho(object source, float damageReductionRatio)
        {
            if (source == null) return;
            ponchoReductions[source] = Mathf.Max(0f, damageReductionRatio);
            RecalculateAggregates();
            SyncPonchoDamageReduction();
        }

        public void RemovePoncho(object source)
        {
            if (source == null) return;
            if (ponchoReductions.Remove(source))
            {
                RecalculateAggregates();
                SyncPonchoDamageReduction();
            }
        }

        public void ApplyBandolier(object source, int bonusMagazineSize)
        {
            if (source == null) return;
            bandolierBonuses[source] = Mathf.Max(0, bonusMagazineSize);
            RecalculateAggregates();
            NotifyEquippedOutlawChanged();
        }

        public void RemoveBandolier(object source)
        {
            if (source == null) return;
            if (bandolierBonuses.Remove(source))
            {
                RecalculateAggregates();
                NotifyEquippedOutlawChanged();
            }
        }

        public void ApplySetBonus(
            object source,
            float reloadReduction,
            float attackSpeedBonus,
            float attackSpeedDuration,
            bool guaranteedCritLastShot,
            float lastShotBonus,
            float allShotsBonus = 0f)
        {
            if (source == null) return;
            setBonusEntries[source] = new SetBonusEntry(
                Mathf.Clamp(reloadReduction, 0f, 0.9f),
                Mathf.Max(0f, attackSpeedBonus),
                Mathf.Max(0f, attackSpeedDuration),
                guaranteedCritLastShot,
                Mathf.Max(0f, lastShotBonus),
                Mathf.Max(0f, allShotsBonus));
            RecalculateAggregates();
            if (reloadAttackSpeedBonus <= 0f || reloadAttackSpeedDuration <= 0f)
            {
                ClearReloadAttackSpeedBuff();
            }
            NotifyEquippedOutlawChanged();
        }

        public void RemoveSetBonus(object source)
        {
            if (source == null) return;
            if (setBonusEntries.Remove(source))
            {
                RecalculateAggregates();
                if (reloadAttackSpeedBonus <= 0f || reloadAttackSpeedDuration <= 0f)
                {
                    ClearReloadAttackSpeedBuff();
                }
                NotifyEquippedOutlawChanged();
            }
        }

        private void RecalculateAggregates()
        {
            totalReloadHealRatio = 0f;
            foreach (KeyValuePair<object, float> pair in whiskeyHealRatios)
            {
                totalReloadHealRatio += pair.Value;
            }

            totalHolsterAmmoCount = 0;
            foreach (KeyValuePair<object, int> pair in holsterAmmoCounts)
            {
                totalHolsterAmmoCount += pair.Value;
            }

            totalFirstShotDamageBonus = 0f;
            foreach (KeyValuePair<object, float> pair in cowboyHatBonuses)
            {
                totalFirstShotDamageBonus += pair.Value;
            }

            float ponchoSum = 0f;
            foreach (KeyValuePair<object, float> pair in ponchoReductions)
            {
                ponchoSum += pair.Value;
            }
            totalPonchoDamageReduction = Mathf.Clamp(ponchoSum, 0f, MaxPonchoDamageReduction);

            totalBonusMagazineSize = 0;
            foreach (KeyValuePair<object, int> pair in bandolierBonuses)
            {
                totalBonusMagazineSize += pair.Value;
            }

            reloadDurationReductionRatio = 0f;
            reloadAttackSpeedBonus = 0f;
            reloadAttackSpeedDuration = 0f;
            lastShotGuaranteedCrit = false;
            lastShotDamageBonus = 0f;
            allShotsDamageBonus = 0f;
            foreach (KeyValuePair<object, SetBonusEntry> pair in setBonusEntries)
            {
                SetBonusEntry entry = pair.Value;
                if (entry.ReloadDurationReduction > reloadDurationReductionRatio)
                    reloadDurationReductionRatio = entry.ReloadDurationReduction;
                if (entry.ReloadAttackSpeedBonus > reloadAttackSpeedBonus)
                    reloadAttackSpeedBonus = entry.ReloadAttackSpeedBonus;
                if (entry.ReloadAttackSpeedDuration > reloadAttackSpeedDuration)
                    reloadAttackSpeedDuration = entry.ReloadAttackSpeedDuration;
                if (entry.LastShotGuaranteedCrit)
                    lastShotGuaranteedCrit = true;
                if (entry.LastShotDamageBonus > lastShotDamageBonus)
                    lastShotDamageBonus = entry.LastShotDamageBonus;
                if (entry.AllShotsDamageBonus > allShotsDamageBonus)
                    allShotsDamageBonus = entry.AllShotsDamageBonus;
            }
        }

        // ============================================================
        // 발사·재장전·대시 연동
        // ============================================================

        public float EvaluateShotDamageMultiplier(bool isFirstShot, bool isLastShot)
        {
            float bonus = allShotsDamageBonus;
            if (isFirstShot) bonus += totalFirstShotDamageBonus;
            if (isLastShot) bonus += lastShotDamageBonus;
            return 1f + bonus;
        }

        public bool ShouldGuaranteeCrit(bool isLastShot)
        {
            return isLastShot && lastShotGuaranteedCrit;
        }

        /// <summary>
        /// OutlawWeapon.CompleteReload에서 실제로 1발 이상 채웠을 때만 호출됩니다.
        /// </summary>
        public void NotifyReloadCompleted(OutlawWeapon weapon, int loadedCount, int magazineSize)
        {
            if (weapon == null || weapon.IsCloneWeapon || loadedCount <= 0 || magazineSize <= 0)
            {
                return;
            }

            RefreshOwnerReferences();

            if (totalReloadHealRatio > 0f && playerHealth != null)
            {
                float maxHp = playerHealth.MaxHealth > 0f
                    ? playerHealth.MaxHealth
                    : (playerManager != null && playerManager.currentPlayerData != null
                        ? playerManager.currentPlayerData.maxHealth
                        : 0f);
                float fillRatio = Mathf.Clamp01((float)loadedCount / magazineSize);
                float healAmount = maxHp * totalReloadHealRatio * fillRatio;
                if (healAmount > 0f)
                {
                    playerHealth.Heal(healAmount);
                }
            }

            if (reloadAttackSpeedBonus > 0f && reloadAttackSpeedDuration > 0f && IsEquippedOutlaw(weapon))
            {
                ActivateOrRefreshReloadAttackSpeedBuff();
            }

            SyncPonchoDamageReduction();
        }

        public void NotifyReloadStateChanged(OutlawWeapon weapon, OutlawReloadState state)
        {
            if (weapon == null || weapon.IsCloneWeapon) return;
            SyncPonchoDamageReduction();
        }

        public void NotifyOutlawWeaponDisabled(OutlawWeapon weapon)
        {
            if (weapon == null || weapon.IsCloneWeapon) return;
            OutlawWeapon equipped = GetEquippedOutlawWeapon();
            if (equipped == null || equipped == weapon)
            {
                ClearReloadAttackSpeedBuff();
            }
            SyncPonchoDamageReduction();
        }

        private void ActivateOrRefreshReloadAttackSpeedBuff()
        {
            if (playerManager == null || reloadAttackSpeedBonus <= 0f || reloadAttackSpeedDuration <= 0f)
            {
                return;
            }

            reloadAttackSpeedRemaining = reloadAttackSpeedDuration;

            if (activeReloadAttackSpeedModifier != null &&
                Mathf.Approximately(activeReloadAttackSpeedValue, reloadAttackSpeedBonus))
            {
                return;
            }

            if (activeReloadAttackSpeedModifier != null)
            {
                playerManager.RemoveTemporaryStatModifier(activeReloadAttackSpeedModifier);
                activeReloadAttackSpeedModifier = null;
                activeReloadAttackSpeedValue = 0f;
            }

            activeReloadAttackSpeedModifier = new StatModifier
            {
                stat = StatType.RangedSpeed,
                value = reloadAttackSpeedBonus,
                valuePerLevel = 0f,
                isPercentage = true
            };
            activeReloadAttackSpeedValue = reloadAttackSpeedBonus;
            playerManager.AddTemporaryStatModifier(activeReloadAttackSpeedModifier);
        }

        public void ClearReloadAttackSpeedBuff()
        {
            reloadAttackSpeedRemaining = 0f;
            if (activeReloadAttackSpeedModifier != null)
            {
                if (playerManager != null)
                {
                    playerManager.RemoveTemporaryStatModifier(activeReloadAttackSpeedModifier);
                }
                activeReloadAttackSpeedModifier = null;
                activeReloadAttackSpeedValue = 0f;
            }
        }

        public void SyncPonchoDamageReduction()
        {
            RefreshOwnerReferences();

            OutlawWeapon equipped = GetEquippedOutlawWeapon();
            bool shouldApply = isActiveAndEnabled &&
                               totalPonchoDamageReduction > 0f &&
                               playerHealth != null &&
                               equipped != null &&
                               equipped.isActiveAndEnabled &&
                               IsReloadStateProtectedByPoncho(equipped.CurrentReloadState);

            float targetMultiplier = shouldApply ? Mathf.Clamp01(1f - totalPonchoDamageReduction) : 0f;
            PlayerHealth targetHealth = shouldApply ? playerHealth : null;

            if (appliedPonchoHealth == targetHealth &&
                Mathf.Approximately(appliedPonchoMultiplier, targetMultiplier))
            {
                return;
            }

            ClearPonchoDamageReduction();

            if (shouldApply && targetHealth != null && targetMultiplier > 0f)
            {
                targetHealth.AddIncomingDamageMultiplier(targetMultiplier);
                appliedPonchoHealth = targetHealth;
                appliedPonchoMultiplier = targetMultiplier;
            }
        }

        private void ClearPonchoDamageReduction()
        {
            if (appliedPonchoHealth != null && appliedPonchoMultiplier > 0f)
            {
                appliedPonchoHealth.RemoveIncomingDamageMultiplier(appliedPonchoMultiplier);
            }
            appliedPonchoHealth = null;
            appliedPonchoMultiplier = 0f;
        }

        private static bool IsReloadStateProtectedByPoncho(OutlawReloadState state)
        {
            return state == OutlawReloadState.PendingEmpty ||
                   state == OutlawReloadState.ReloadingEmpty ||
                   state == OutlawReloadState.ReloadingIdle;
        }

        private void HandlePlayerDashStarted()
        {
            if (!isActiveAndEnabled || totalHolsterAmmoCount <= 0) return;

            OutlawWeapon equipped = GetEquippedOutlawWeapon();
            if (equipped == null || equipped.IsCloneWeapon || !equipped.isActiveAndEnabled) return;

            equipped.TryLoadAmmoFromDash(totalHolsterAmmoCount);
        }

        private void HandleWeaponEquipped(WeaponBase weapon)
        {
            OutlawWeapon outlaw = weapon as OutlawWeapon;
            if (outlaw != null && !outlaw.IsCloneWeapon)
            {
                outlaw.BindRelicRuntime(this);
                outlaw.OnRelicRuntimeChanged();
            }
            else
            {
                ClearReloadAttackSpeedBuff();
            }

            SyncPonchoDamageReduction();
        }

        private void NotifyEquippedOutlawChanged()
        {
            OutlawWeapon equipped = GetEquippedOutlawWeapon();
            if (equipped != null && !equipped.IsCloneWeapon)
            {
                equipped.BindRelicRuntime(this);
                equipped.OnRelicRuntimeChanged();
            }
            SyncPonchoDamageReduction();
        }

        private OutlawWeapon GetEquippedOutlawWeapon()
        {
            RefreshOwnerReferences();
            if (playerCombat == null) return null;
            OutlawWeapon outlaw = playerCombat.currentWeapon as OutlawWeapon;
            return outlaw != null && !outlaw.IsCloneWeapon ? outlaw : null;
        }

        private bool IsEquippedOutlaw(OutlawWeapon weapon)
        {
            if (weapon == null || weapon.IsCloneWeapon) return false;
            OutlawWeapon equipped = GetEquippedOutlawWeapon();
            return equipped == null || equipped == weapon;
        }

        private void Update()
        {
            SyncSubscriptions();
            Tick(Time.deltaTime);
        }

        /// <summary>
        /// 4세트 재장전 공속 버프 타이머를 갱신합니다. 테스트에서도 결정적으로 호출할 수 있습니다.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (activeReloadAttackSpeedModifier == null) return;

            OutlawWeapon equipped = GetEquippedOutlawWeapon();
            if (equipped == null || !equipped.isActiveAndEnabled || reloadAttackSpeedBonus <= 0f)
            {
                ClearReloadAttackSpeedBuff();
                return;
            }

            if (deltaTime <= 0f) return;

            reloadAttackSpeedRemaining -= deltaTime;
            if (reloadAttackSpeedRemaining <= 0f)
            {
                ClearReloadAttackSpeedBuff();
            }
        }

        private void OnEnable()
        {
            RefreshOwnerReferences();
            SyncSubscriptions();
            SyncPonchoDamageReduction();
        }

        private void OnDisable()
        {
            UnsubscribeAll();
            ClearReloadAttackSpeedBuff();
            ClearPonchoDamageReduction();
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
            ClearReloadAttackSpeedBuff();
            ClearPonchoDamageReduction();
        }
    }
}
