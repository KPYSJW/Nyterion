using System;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 잃은 체력 비율을 일정 단위로 내림 계산해 단계마다 능력치를 증가시킵니다(찢어진 깃발).
    /// 체력 변화에 즉시 반영됩니다.
    /// </summary>
    [Serializable, RelicDisplayName("잃은 체력 단계 비례 능력치 강화")]
    public sealed class MissingHealthStepsStatEffect : RelicEffectBase
    {
        public StatType targetStat = StatType.RangedDamage;
        [Range(1f, 50f)] public float missingHealthStepPercent = 10f;
        [Min(1)] public int maxSteps = 9;
        public float bonusPerStep = 0.04f;
        public float bonusPerStepPerLevel = 0.007f;
        public bool isPercentage = true;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private StatModifier activeModifier;
        [NonSerialized] private int appliedLevel;
        [NonSerialized] private int appliedSteps = -1;
        [NonSerialized] private bool isUpdating;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedLevel = level;
            appliedSteps = -1;

            PlayerHealth.OnHealthChanged -= HandleHealthChanged;
            PlayerHealth.OnHealthChanged += HandleHealthChanged;

            PlayerHealth health = cachedPlayerManager.playerHealth != null
                ? cachedPlayerManager.playerHealth
                : cachedPlayerManager.GetComponent<PlayerHealth>();
            if (health != null)
            {
                HandleHealthChanged(health.CurrentHealth, health.MaxHealth);
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            PlayerHealth.OnHealthChanged -= HandleHealthChanged;

            PlayerManager targetPlayer = cachedPlayerManager != null ? cachedPlayerManager : playerManager;
            if (targetPlayer != null && activeModifier != null)
            {
                targetPlayer.RemoveTemporaryStatModifier(activeModifier);
            }

            activeModifier = null;
            cachedPlayerManager = null;
            appliedSteps = -1;
            isUpdating = false;
        }

        private void HandleHealthChanged(float currentHealth, float maxHealth)
        {
            if (cachedPlayerManager == null || isUpdating) return;

            int steps = CalculateSteps(currentHealth, maxHealth, missingHealthStepPercent, maxSteps);
            if (steps == appliedSteps) return;

            isUpdating = true;
            try
            {
                if (activeModifier != null)
                {
                    cachedPlayerManager.RemoveTemporaryStatModifier(activeModifier);
                    activeModifier = null;
                }

                appliedSteps = steps;
                if (steps > 0)
                {
                    float perStep = bonusPerStep + bonusPerStepPerLevel * Mathf.Max(0, appliedLevel - 1);
                    float totalBonus = perStep * steps;
                    if (!Mathf.Approximately(totalBonus, 0f))
                    {
                        activeModifier = new StatModifier
                        {
                            stat = targetStat,
                            value = totalBonus,
                            valuePerLevel = 0f,
                            isPercentage = isPercentage
                        };
                        cachedPlayerManager.AddTemporaryStatModifier(activeModifier);
                    }
                }
            }
            finally
            {
                isUpdating = false;
            }
        }

        public static int CalculateSteps(float currentHealth, float maxHealth, float stepPercent, int maxStepCount)
        {
            if (maxHealth <= 0f || stepPercent <= 0f || maxStepCount <= 0) return 0;
            float missingPercent = Mathf.Clamp01(1f - (currentHealth / maxHealth)) * 100f;
            int steps = Mathf.FloorToInt((missingPercent + 0.0001f) / stepPercent);
            return Mathf.Clamp(steps, 0, maxStepCount);
        }
    }
}
