using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 피격 시 주변 적들에게 방어력과 최대 체력에 비례한 가시 피해를 반사합니다.
    /// </summary>
    [Serializable, RelicDisplayName("피격 시 주변 가시 반사")]
    public sealed class ThornsRetaliationEffect : RelicEffectBase
    {
        [Min(0.5f)] public float radius = 3.5f;
        [Min(0f)] public float baseDamage = 10f;
        [Min(0f)] public float defenseRatio = 0.8f;
        [Min(0f)] public float maxHealthRatio = 0.05f;
        [Min(0f)] public float levelScalingRatio = 0.2f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private int currentLevel;
        [NonSerialized] private HashSet<EnemyBase> visited;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            currentLevel = Mathf.Max(1, level);
            visited = new HashSet<EnemyBase>();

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
            cachedPlayerManager = null;
            visited?.Clear();
        }

        private void HandleDamageTaken(float damage)
        {
            if (damage <= 0f || cachedPlayerManager == null || health == null) return;

            float defense = cachedPlayerManager.currentPlayerData != null ? Mathf.Max(0f, cachedPlayerManager.currentPlayerData.defense) : 0f;
            float maxHp = Mathf.Max(0f, health.MaxHealth);
            float scale = 1f + levelScalingRatio * Mathf.Max(0, currentLevel - 1);
            float thornsDamage = (baseDamage + defense * defenseRatio + maxHp * maxHealthRatio) * scale;
            if (thornsDamage <= 0f) return;

            visited.Clear();
            Collider2D[] hits = Physics2D.OverlapCircleAll(
                cachedPlayerManager.transform.position,
                radius,
                LayerMask.GetMask("Enemy", "FlyingBody"));

            for (int i = 0; i < hits.Length; i++)
            {
                EnemyBase enemy = hits[i] != null ? hits[i].GetComponentInParent<EnemyBase>() : null;
                if (enemy == null || enemy.isDead || !enemy.isActiveAndEnabled || !visited.Add(enemy)) continue;
                enemy.TakeDamage(thornsDamage, true);
            }
        }
    }
}
