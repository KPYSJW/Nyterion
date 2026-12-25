using UnityEngine;
using Nytherion.Core.Managers;
using Nytherion.Core.Enums;
using Nytherion.Core.Data;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Utils;
using System;
using System.Collections.Generic;
using Nytherion.Core.Systems;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 보유 골드량에 비례하여 공격력을 강화하는 효과
    /// </summary>
    [Serializable, RelicDisplayName("골드 비례 공격력 강화 효과")]
    public class GoldProportionalEffect : RelicEffectBase
    {
        [Tooltip("비례 기준이 되는 단위 골드량")]
        public int goldUnit = 100;

        [Tooltip("단위 골드당 증가시킬 공격력 수치")]
        public float damagePerUnit = 2f;

        [Tooltip("최대 공격력 증가 수치")]
        public float maxDamageIncrease = 10f;

        [Tooltip("공격력 증가치를 퍼센트 보정으로 적용할지 여부")]
        public bool isPercentage = false;

        private PlayerManager cachedPlayerManager;
        private CurrencyDataManager cachedCurrencyManager;
        private List<StatModifier> appliedModifiers = new List<StatModifier>();
        private bool isUpdating = false;
        private float lastAppliedDamage = float.NaN;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            cachedCurrencyManager = UnityEngine.Object.FindObjectOfType<CurrencyDataManager>();

            UpdateEffect();

            if (cachedCurrencyManager != null)
            {
                cachedCurrencyManager.OnDataChanged -= HandleCurrencyChanged;
                cachedCurrencyManager.OnDataChanged += HandleCurrencyChanged;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (cachedCurrencyManager != null)
            {
                cachedCurrencyManager.OnDataChanged -= HandleCurrencyChanged;
            }

            ClearModifiers();
        }

        private void HandleCurrencyChanged(CurrencyChangeData changeData)
        {
            if (changeData.currencyType == CurrencyType.Gold)
            {
                UpdateEffect();
            }
        }

        private void UpdateEffect()
        {
            if (cachedPlayerManager == null || cachedCurrencyManager == null) return;
            if (isUpdating) return;

            int currentGold = cachedCurrencyManager.GetGold();
            int units = currentGold / Mathf.Max(1, goldUnit);
            float damageIncrease = units * damagePerUnit;
            damageIncrease = Mathf.Min(damageIncrease, maxDamageIncrease);
            if (!float.IsNaN(lastAppliedDamage) && Mathf.Approximately(lastAppliedDamage, damageIncrease)) return;

            isUpdating = true;
            try
            {

                if (damageIncrease >= maxDamageIncrease)
                {
                    damageIncrease = maxDamageIncrease;

                    ProgressionManager progressionManager = DataLifetimeScope.Instance != null ? DataLifetimeScope.Instance.GetDataManager<ProgressionManager>() : null;
                    if (progressionManager != null)
                    {
                        progressionManager.ProcessAction(ProgressionType.MaxGoldSnoutBuff, 1);
                    }
                }

                ClearModifiers();

                StatModifier rangedMod = new StatModifier
                {
                    stat = StatType.RangedDamage,
                    value = damageIncrease,
                    valuePerLevel = 0f,
                    isPercentage = isPercentage
                };

                appliedModifiers.Add(rangedMod);

                cachedPlayerManager.AddTemporaryStatModifier(rangedMod);
                lastAppliedDamage = damageIncrease;

            }
            finally { isUpdating = false; }
        }

        private void ClearModifiers()
        {
            if (cachedPlayerManager == null || appliedModifiers == null) return;

            foreach (StatModifier modifier in appliedModifiers)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(modifier);
            }
            appliedModifiers.Clear();
            lastAppliedDamage = float.NaN;
        }
    }
}
