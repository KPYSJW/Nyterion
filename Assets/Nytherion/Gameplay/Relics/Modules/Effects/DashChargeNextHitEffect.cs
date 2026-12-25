using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 대시할 때마다 충전을 누적하고, 다음 직접 적중 시 스택에 비례한 추가 피해를 입힙니다.
    /// </summary>
    [Serializable, RelicDisplayName("대시 충전 후 다음 공격 강화")]
    public sealed class DashChargeNextHitEffect : RelicEffectBase
    {
        [Min(1)] public int maxStacks = 3;
        [Min(0f)] public float bonusDamageRatioPerStack = 0.35f;
        [Min(0f)] public float bonusDamageRatioPerLevel = 0.05f;

        [NonSerialized] private EventManager events;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float effectiveRatio;
        [NonSerialized] private int stacks;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            events = playerManager.EventManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveRatio = Mathf.Max(0f, bonusDamageRatioPerStack + bonusDamageRatioPerLevel * Mathf.Max(0, level - 1));
            stacks = 0;

            if (events != null)
            {
                events.OnPlayerDashStarted += HandleDashStarted;
                events.OnEnemyDamagedByPlayerDetailed += HandleHit;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (events != null)
            {
                events.OnPlayerDashStarted -= HandleDashStarted;
                events.OnEnemyDamagedByPlayerDetailed -= HandleHit;
            }
            events = null;
            health = null;
            stacks = 0;
        }

        private void HandleDashStarted()
        {
            if (health != null && health.CurrentHealth <= 0f) return;
            stacks = Mathf.Min(Mathf.Max(1, maxStacks), stacks + 1);
        }

        private void HandleHit(PlayerDamageEventData hit)
        {
            if (stacks <= 0 || hit.Target == null || hit.Target.isDead) return;
            if (hit.DamageAmount <= 0f || hit.IsDamageOverTime || hit.IsChainDamage) return;

            int consumed = stacks;
            stacks = 0;
            float extraDamage = hit.DamageAmount * effectiveRatio * consumed;
            if (extraDamage > 0f)
            {
                hit.Target.TakeDamage(extraDamage, true);
            }
        }
    }
}
