using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 현재 체력이 일정 비율 이하로 떨어지면 쿨타임마다 최대 체력의 일정 비율을 즉시 회복합니다.
    /// </summary>
    [Serializable, RelicDisplayName("저체력 시 긴급 체력 회복")]
    public sealed class LowHealthBurstHealEffect : RelicEffectBase
    {
        [Range(0.05f, 0.9f)] public float triggerHealthRatio = 0.3f;
        [Range(0.05f, 1f)] public float healMaxHealthRatio = 0.25f;
        [Range(0f, 0.2f)] public float healMaxHealthRatioPerLevel = 0.04f;
        [Min(1f)] public float cooldownSeconds = 25f;

        [NonSerialized] private PlayerManager cooldownOwner;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float effectiveHealRatio;
        [NonSerialized] private float lastTriggerTime = -Mathf.Infinity;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            if (cooldownOwner != playerManager)
            {
                cooldownOwner = playerManager;
                lastTriggerTime = -Mathf.Infinity;
            }

            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveHealRatio = Mathf.Min(1f, healMaxHealthRatio + healMaxHealthRatioPerLevel * Mathf.Max(0, level - 1));

            if (health != null)
            {
                health.DamageTaken += HandleDamageTaken;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null)
            {
                health.DamageTaken -= HandleDamageTaken;
            }
            health = null;
        }

        private void HandleDamageTaken(float damage)
        {
            if (damage <= 0f || health == null || health.CurrentHealth <= 0f || health.MaxHealth <= 0f) return;
            if (health.CurrentHealth > health.MaxHealth * triggerHealthRatio) return;
            if (Time.time < lastTriggerTime + Mathf.Max(1f, cooldownSeconds)) return;

            lastTriggerTime = Time.time;
            health.Heal(health.MaxHealth * effectiveHealRatio);
        }
    }
}
