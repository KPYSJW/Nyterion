using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 일정 쿨타임마다 적의 공격 피해를 1회 완전히 막아냅니다.
    /// </summary>
    [Serializable, RelicDisplayName("주기적 공격 1회 무효화")]
    public sealed class PeriodicDamageBlockEffect : RelicEffectBase
    {
        [Min(1f)] public float cooldownSeconds = 6f;
        [Min(0f)] public float cooldownReductionPerLevel = 0.4f;
        [Min(0.5f)] public float minCooldownSeconds = 2f;

        [NonSerialized] private PlayerManager cooldownOwner;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float effectiveCooldown;
        [NonSerialized] private float lastBlockTime = -Mathf.Infinity;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            if (cooldownOwner != playerManager)
            {
                cooldownOwner = playerManager;
                lastBlockTime = -Mathf.Infinity;
            }

            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveCooldown = Mathf.Max(
                minCooldownSeconds,
                cooldownSeconds - cooldownReductionPerLevel * Mathf.Max(0, level - 1));

            if (health != null)
            {
                health.RegisterDamageBlocker(TryBlockDamage);
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null)
            {
                health.UnregisterDamageBlocker(TryBlockDamage);
            }
            health = null;
        }

        private bool TryBlockDamage(float damage, Vector2 hitPoint)
        {
            if (damage <= 0f || Time.time < lastBlockTime + effectiveCooldown)
            {
                return false;
            }

            lastBlockTime = Time.time;
            return true;
        }
    }
}
