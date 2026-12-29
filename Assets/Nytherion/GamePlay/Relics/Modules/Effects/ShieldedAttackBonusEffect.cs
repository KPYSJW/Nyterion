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
    /// 플레이어가 보호막을 보유하고 있는 동안 공격력을 비율로 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("보호막 보유 시 공격력 증가")]
    public sealed class ShieldedAttackBonusEffect : RelicEffectBase
    {
        [Range(0f, 2f)] public float attackBonusRatio = 0.15f;
        [Range(0f, 0.5f)] public float attackBonusRatioPerLevel = 0.03f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private StatModifier activeModifier;
        [NonSerialized] private float effectiveBonusRatio;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            health = playerManager.playerHealth != null
                ? playerManager.playerHealth
                : playerManager.GetComponent<PlayerHealth>();
            effectiveBonusRatio = Mathf.Max(
                0f,
                attackBonusRatio + attackBonusRatioPerLevel * Mathf.Max(0, level - 1));

            if (health != null)
            {
                health.ShieldChanged += HandleShieldChanged;
                // 장착 시점에 이미 보호막이 있다면 즉시 공격력 보너스를 적용합니다.
                SyncModifier(health.CurrentShield > 0f);
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null)
            {
                health.ShieldChanged -= HandleShieldChanged;
            }

            ClearActiveModifier();
            health = null;
            cachedPlayerManager = null;
        }

        private void HandleShieldChanged(float currentShield, float maxShield)
        {
            SyncModifier(currentShield > 0f);
        }

        private void SyncModifier(bool hasShield)
        {
            if (cachedPlayerManager == null) return;

            if (hasShield)
            {
                if (activeModifier != null || effectiveBonusRatio <= 0f) return;

                activeModifier = new StatModifier
                {
                    stat = StatType.RangedDamage,
                    value = effectiveBonusRatio,
                    valuePerLevel = 0f,
                    isPercentage = true
                };
                cachedPlayerManager.AddTemporaryStatModifier(activeModifier);
            }
            else
            {
                ClearActiveModifier();
            }
        }

        private void ClearActiveModifier()
        {
            if (activeModifier == null) return;
            if (cachedPlayerManager != null)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(activeModifier);
            }
            activeModifier = null;
        }
    }
}
