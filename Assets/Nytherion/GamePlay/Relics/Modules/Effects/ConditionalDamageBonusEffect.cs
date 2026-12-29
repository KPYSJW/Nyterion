using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    public enum ConditionalDamageTargetFilter
    {
        AnyEnemy,
        BossOnly
    }

    public enum HealthRatioComparison
    {
        None,
        AtLeast,
        AtMost
    }

    /// <summary>
    /// 대상 유형(보스 여부)과 타격 전 체력 비율 조건에 따라 직접 타격 피해를 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("조건부 피해 증가")]
    public sealed class ConditionalDamageBonusEffect : RelicEffectBase
    {
        public ConditionalDamageTargetFilter targetFilter = ConditionalDamageTargetFilter.AnyEnemy;
        public HealthRatioComparison healthComparison = HealthRatioComparison.None;
        [Range(0f, 1f)] public float healthRatioThreshold = 0.5f;
        [Min(0f)] public float bonusDamageRatio = 0.12f;
        [Min(0f)] public float bonusDamageRatioPerLevel = 0.024f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private ConditionalDamageBonusRuntime appliedRuntime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedRuntime = playerManager.GetComponent<ConditionalDamageBonusRuntime>();
            if (appliedRuntime == null)
            {
                appliedRuntime = playerManager.gameObject.AddComponent<ConditionalDamageBonusRuntime>();
            }

            float effectiveBonus = Mathf.Max(0f, bonusDamageRatio + bonusDamageRatioPerLevel * Mathf.Max(0, level - 1));
            appliedRuntime.SetBonus(this, targetFilter, healthComparison, healthRatioThreshold, effectiveBonus);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (appliedRuntime == null && playerManager != null)
            {
                appliedRuntime = playerManager.GetComponent<ConditionalDamageBonusRuntime>();
            }

            appliedRuntime?.RemoveBonus(this);
            appliedRuntime = null;
            cachedPlayerManager = null;
        }
    }

    /// <summary>
    /// 플레이어의 조건부 피해 증가 보너스를 합산(덧셈)해 EnemyBase.ApplyDamage에서 한 번만 곱하도록 집계합니다.
    /// </summary>
    public sealed class ConditionalDamageBonusRuntime : MonoBehaviour
    {
        private const float RatioEpsilon = 0.00001f;

        private readonly struct Entry
        {
            public readonly ConditionalDamageTargetFilter TargetFilter;
            public readonly HealthRatioComparison HealthComparison;
            public readonly float HealthRatioThreshold;
            public readonly float BonusRatio;

            public Entry(
                ConditionalDamageTargetFilter targetFilter,
                HealthRatioComparison healthComparison,
                float healthRatioThreshold,
                float bonusRatio)
            {
                TargetFilter = targetFilter;
                HealthComparison = healthComparison;
                HealthRatioThreshold = healthRatioThreshold;
                BonusRatio = bonusRatio;
            }
        }

        private readonly Dictionary<object, Entry> entries = new Dictionary<object, Entry>();

        public int ActiveSourceCount => entries.Count;

        public void SetBonus(
            object source,
            ConditionalDamageTargetFilter targetFilter,
            HealthRatioComparison healthComparison,
            float healthRatioThreshold,
            float bonusRatio)
        {
            if (source == null) return;
            entries[source] = new Entry(
                targetFilter,
                healthComparison,
                Mathf.Clamp01(healthRatioThreshold),
                Mathf.Max(0f, bonusRatio));
        }

        public void RemoveBonus(object source)
        {
            if (source == null) return;
            entries.Remove(source);
        }

        public float GetTotalBonusRatio(EnemyBase target, float preHitHealthRatio)
        {
            if (target == null || entries.Count == 0) return 0f;
            return GetTotalBonusRatio(target.IsBoss, preHitHealthRatio);
        }

        public float GetTotalBonusRatio(bool isBoss, float preHitHealthRatio)
        {
            if (entries.Count == 0) return 0f;

            float total = 0f;
            foreach (Entry entry in entries.Values)
            {
                if (IsConditionMet(isBoss, preHitHealthRatio, entry.TargetFilter, entry.HealthComparison, entry.HealthRatioThreshold))
                {
                    total += entry.BonusRatio;
                }
            }

            return total;
        }

        public float GetDamageMultiplier(EnemyBase target, float preHitHealthRatio)
        {
            return 1f + GetTotalBonusRatio(target, preHitHealthRatio);
        }

        public static bool IsConditionMet(
            bool isBoss,
            float preHitHealthRatio,
            ConditionalDamageTargetFilter targetFilter,
            HealthRatioComparison healthComparison,
            float threshold)
        {
            if (targetFilter == ConditionalDamageTargetFilter.BossOnly && !isBoss)
            {
                return false;
            }

            float clampedRatio = Mathf.Clamp01(preHitHealthRatio);
            switch (healthComparison)
            {
                case HealthRatioComparison.AtLeast:
                    return clampedRatio >= threshold - RatioEpsilon;
                case HealthRatioComparison.AtMost:
                    return clampedRatio <= threshold + RatioEpsilon;
                default:
                    return true;
            }
        }
    }
}
