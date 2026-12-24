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
    /// 현재 마나 비율을 기준으로 강화(고마나) 또는 패널티(저마나) 상태를 전환합니다.
    /// </summary>
    [Serializable, RelicDisplayName("마나 임계치 태세 전환")]
    public sealed class ManaThresholdStanceEffect : RelicEffectBase
    {
        [Range(0.05f, 0.95f)] public float manaThresholdRatio = 0.5f;
        [Min(1f)] public float highManaCostMultiplier = 1.3f;
        [Min(0f)] public float highManaSkillDamageBonus = 0.35f;
        [Min(0f)] public float highManaSkillDamageBonusPerLevel = 0.07f;
        [Range(0f, 0.9f)] public float lowManaRegenPenalty = 0.35f;

        private enum Stance { None, High, Low }

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private PlayerSkillManager skills;
        [NonSerialized] private Stance currentStance;
        [NonSerialized] private StatModifier activeStatModifier;
        [NonSerialized] private float appliedCostMultiplier;
        [NonSerialized] private float effectiveDamageBonus;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            skills = playerManager.GetComponent<PlayerSkillManager>();
            if (skills == null) return;

            effectiveDamageBonus = highManaSkillDamageBonus + highManaSkillDamageBonusPerLevel * Mathf.Max(0, level - 1);
            skills.ManaChanged += HandleManaChanged;
            EvaluateStance(skills.CurrentMana, skills.MaxMana);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (skills != null)
            {
                skills.ManaChanged -= HandleManaChanged;
            }

            ClearActiveEffects();
            cachedPlayerManager = null;
            skills = null;
            currentStance = Stance.None;
        }

        private void HandleManaChanged(float currentMana, float maxMana)
        {
            EvaluateStance(currentMana, maxMana);
        }

        private void EvaluateStance(float currentMana, float maxMana)
        {
            if (cachedPlayerManager == null || skills == null) return;

            Stance desired = maxMana > 0f && currentMana >= maxMana * manaThresholdRatio
                ? Stance.High
                : Stance.Low;

            if (desired == currentStance) return;

            ClearActiveEffects();
            currentStance = desired;

            if (desired == Stance.High)
            {
                appliedCostMultiplier = Mathf.Max(1f, highManaCostMultiplier);
                skills.AddManaCostMultiplier(appliedCostMultiplier);

                activeStatModifier = new StatModifier
                {
                    stat = StatType.SkillDamage,
                    value = effectiveDamageBonus,
                    valuePerLevel = 0f,
                    isPercentage = true
                };
                cachedPlayerManager.AddTemporaryStatModifier(activeStatModifier);
            }
            else if (desired == Stance.Low)
            {
                activeStatModifier = new StatModifier
                {
                    stat = StatType.ManaRegenPerSecond,
                    value = -Mathf.Clamp(lowManaRegenPenalty, 0f, 0.9f),
                    valuePerLevel = 0f,
                    isPercentage = true
                };
                cachedPlayerManager.AddTemporaryStatModifier(activeStatModifier);
            }
        }

        private void ClearActiveEffects()
        {
            if (skills != null && appliedCostMultiplier > 0f)
            {
                skills.RemoveManaCostMultiplier(appliedCostMultiplier);
                appliedCostMultiplier = 0f;
            }

            if (cachedPlayerManager != null && activeStatModifier != null)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(activeStatModifier);
                activeStatModifier = null;
            }
        }
    }
}
