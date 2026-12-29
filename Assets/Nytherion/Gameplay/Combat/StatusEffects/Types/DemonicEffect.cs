using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    public class DemonicEffect : StatusEffect
    {
        public override string EffectId => "Demonic";

        private const float BaseDefenseReduction = 0.10f; // 방어 감소 10% (적이 받는 피해 10% 증가)
        private const float BaseExtraCritDamageMultiplier = 0.20f; // 치명타 피해 20%p 증가
        private const float MaxDefenseReduction = 0.8f;

        private float defenseReduction = BaseDefenseReduction;
        private float extraCritDamageMultiplier = BaseExtraCritDamageMultiplier;

        public float DefenseReduction => defenseReduction;
        public float ExtraCritDamageMultiplier => extraCritDamageMultiplier;

        public DemonicEffect(float duration)
        {
            this.Duration = duration;
        }

        public override void OnApply()
        {
            if (manager != null)
            {
                manager.PlayVFX(EffectId);
            }
        }

        public override void ApplyRelicModifiers(CombatModifierSnapshot modifiers)
        {
            // 활성 어둠 계열 유물 중 방어 감소와 치명타 피해 보너스를 각각 최댓값으로 적용한다.
            float maxBonusDefense = 0f;
            float maxBonusCrit = 0f;

            AccumulateMaxBonus(modifiers.GetActiveLevel("Fiend Scripture"), 0.1f, 0.03f, 0.2f, 0.05f, ref maxBonusDefense, ref maxBonusCrit);
            AccumulateMaxBonus(modifiers.GetActiveLevel("Demon Talon"), 0.15f, 0.04f, 0.3f, 0.07f, ref maxBonusDefense, ref maxBonusCrit);
            AccumulateMaxBonus(modifiers.GetActiveLevel("Eye of the Archdemon"), 0.25f, 0.05f, 0.4f, 0.1f, ref maxBonusDefense, ref maxBonusCrit);

            defenseReduction = Mathf.Min(MaxDefenseReduction, BaseDefenseReduction + maxBonusDefense);
            extraCritDamageMultiplier = BaseExtraCritDamageMultiplier + maxBonusCrit;
        }

        private static void AccumulateMaxBonus(
            int level,
            float defenseBase,
            float defensePerLevel,
            float critBase,
            float critPerLevel,
            ref float maxBonusDefense,
            ref float maxBonusCrit)
        {
            if (level <= 0) return;

            float bonusDefense = defenseBase + (level - 1) * defensePerLevel;
            float bonusCrit = critBase + (level - 1) * critPerLevel;

            if (bonusDefense > maxBonusDefense) maxBonusDefense = bonusDefense;
            if (bonusCrit > maxBonusCrit) maxBonusCrit = bonusCrit;
        }

        public override void OnUpdate(float deltaTime)
        {
        }

        public override void OnRemove()
        {
            if (manager != null)
            {
                manager.StopVFX(EffectId);
            }
        }
    }
}
