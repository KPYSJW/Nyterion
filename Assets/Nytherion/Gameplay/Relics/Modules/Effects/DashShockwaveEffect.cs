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
    /// 대시 시작 시 주변 적들에게 이동 속도에 비례한 돌풍 충격파 피해를 입힙니다.
    /// </summary>
    [Serializable, RelicDisplayName("대시 시 주변 돌풍 충격파")]
    public sealed class DashShockwaveEffect : RelicEffectBase
    {
        [Min(0.5f)] public float radius = 3.5f;
        [Min(0f)] public float baseDamage = 15f;
        [Min(0f)] public float moveSpeedRatio = 3f;
        [Min(0f)] public float levelScalingRatio = 0.2f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private EventManager events;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private int currentLevel;
        [NonSerialized] private HashSet<EnemyBase> visited;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            events = playerManager.EventManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            currentLevel = Mathf.Max(1, level);
            visited = new HashSet<EnemyBase>();

            if (events != null)
            {
                events.OnPlayerDashStarted += HandleDashStarted;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (events != null)
            {
                events.OnPlayerDashStarted -= HandleDashStarted;
            }
            events = null;
            health = null;
            cachedPlayerManager = null;
            visited?.Clear();
        }

        private void HandleDashStarted()
        {
            if (cachedPlayerManager == null || (health != null && health.CurrentHealth <= 0f)) return;

            float moveSpeed = cachedPlayerManager.currentPlayerData != null
                ? Mathf.Max(0f, cachedPlayerManager.currentPlayerData.moveSpeed)
                : 0f;
            float scale = 1f + levelScalingRatio * Mathf.Max(0, currentLevel - 1);
            float damage = (baseDamage + moveSpeed * moveSpeedRatio) * scale;
            if (damage <= 0f) return;

            visited.Clear();
            Collider2D[] hits = Physics2D.OverlapCircleAll(
                cachedPlayerManager.transform.position,
                radius,
                LayerMask.GetMask("Enemy", "FlyingBody"));

            for (int i = 0; i < hits.Length; i++)
            {
                EnemyBase enemy = hits[i] != null ? hits[i].GetComponentInParent<EnemyBase>() : null;
                if (enemy == null || enemy.isDead || !enemy.isActiveAndEnabled || !visited.Add(enemy)) continue;
                enemy.TakeDamage(damage, true);
            }
        }
    }
}
