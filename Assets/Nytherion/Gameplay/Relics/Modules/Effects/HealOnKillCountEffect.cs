using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 일정 수의 적을 처치할 때마다 체력을 회복합니다.
    /// </summary>
    [Serializable, RelicDisplayName("적 처치 누적 시 체력 회복")]
    public sealed class HealOnKillCountEffect : RelicEffectBase
    {
        [Min(1)] public int requiredKills = 10;
        [Min(0f)] public float healAmount = 8f;
        [Min(0f)] public float healAmountPerLevel = 2f;

        [NonSerialized] private EventManager events;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float effectiveHeal;
        [NonSerialized] private int killCount;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            events = playerManager.EventManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveHeal = Mathf.Max(0f, healAmount + healAmountPerLevel * Mathf.Max(0, level - 1));
            killCount = 0;

            if (events != null && health != null)
            {
                events.OnEnemyDied += HandleEnemyDied;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (events != null)
            {
                events.OnEnemyDied -= HandleEnemyDied;
            }
            events = null;
            health = null;
            killCount = 0;
        }

        private void HandleEnemyDied(EnemyBase enemy)
        {
            if (enemy == null || !enemy.isDead || health == null || health.CurrentHealth <= 0f) return;
            if (++killCount < Mathf.Max(1, requiredKills)) return;

            killCount = 0;
            if (effectiveHeal > 0f)
            {
                health.Heal(effectiveHeal);
            }
        }
    }
}
