using System;
using System.Collections;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 일정 시간 동안 피해를 받지 않으면 매초 잃은 체력의 일정 비율을 회복합니다.
    /// </summary>
    [Serializable, RelicDisplayName("비피격 시 잃은 체력 재생")]
    public sealed class OutOfCombatRegenEffect : RelicEffectBase
    {
        [Min(0.5f)] public float noDamageDelaySeconds = 6f;
        [Range(0f, 0.5f)] public float missingHealthRatioPerSecond = 0.04f;
        [Range(0f, 0.1f)] public float ratioPerLevel = 0.008f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private Coroutine regenCoroutine;
        [NonSerialized] private float lastDamageTime = -Mathf.Infinity;
        [NonSerialized] private float effectiveRatio;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveRatio = Mathf.Max(0f, missingHealthRatioPerSecond + ratioPerLevel * Mathf.Max(0, level - 1));
            lastDamageTime = Time.time;

            if (health != null)
            {
                health.DamageTaken += HandleDamageTaken;
            }
            regenCoroutine = cachedPlayerManager.StartCoroutine(RegenRoutine());
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null)
            {
                health.DamageTaken -= HandleDamageTaken;
            }
            if (cachedPlayerManager != null && regenCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(regenCoroutine);
            }
            regenCoroutine = null;
            health = null;
            cachedPlayerManager = null;
        }

        private void HandleDamageTaken(float damage)
        {
            if (damage > 0f)
            {
                lastDamageTime = Time.time;
            }
        }

        private IEnumerator RegenRoutine()
        {
            WaitForSeconds wait = new WaitForSeconds(1f);
            while (cachedPlayerManager != null)
            {
                yield return wait;
                if (health == null || health.CurrentHealth <= 0f || health.CurrentHealth >= health.MaxHealth) continue;
                if (Time.time < lastDamageTime + noDamageDelaySeconds) continue;

                float missing = health.MaxHealth - health.CurrentHealth;
                float amount = missing * effectiveRatio;
                if (amount > 0f)
                {
                    health.Heal(amount);
                }
            }
        }
    }
}
