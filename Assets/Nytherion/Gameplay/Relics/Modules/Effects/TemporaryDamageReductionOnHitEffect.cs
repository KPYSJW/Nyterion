using System;
using System.Collections;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 피격 시 일정 시간 동안 받는 피해를 비율만큼 감소시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("피격 시 일시 피해 감소")]
    public sealed class TemporaryDamageReductionOnHitEffect : RelicEffectBase
    {
        [Min(0.5f)] public float durationSeconds = 3f;
        [Range(0f, 0.8f)] public float damageReductionRatio = 0.15f;
        [Range(0f, 0.1f)] public float ratioPerLevel = 0.02f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private Coroutine expireCoroutine;
        [NonSerialized] private float appliedMultiplier;
        [NonSerialized] private float effectiveReduction;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveReduction = Mathf.Clamp(damageReductionRatio + ratioPerLevel * Mathf.Max(0, level - 1), 0f, 0.8f);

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
            if (cachedPlayerManager != null && expireCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(expireCoroutine);
            }
            expireCoroutine = null;
            ClearReduction();
            health = null;
            cachedPlayerManager = null;
        }

        private void HandleDamageTaken(float damage)
        {
            if (damage <= 0f || cachedPlayerManager == null || health == null || health.CurrentHealth <= 0f) return;

            if (appliedMultiplier <= 0f && effectiveReduction > 0f)
            {
                appliedMultiplier = Mathf.Clamp01(1f - effectiveReduction);
                health.AddIncomingDamageMultiplier(appliedMultiplier);
            }

            if (expireCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(expireCoroutine);
            }
            expireCoroutine = cachedPlayerManager.StartCoroutine(ExpireRoutine());
        }

        private IEnumerator ExpireRoutine()
        {
            yield return new WaitForSeconds(Mathf.Max(0.5f, durationSeconds));
            ClearReduction();
            expireCoroutine = null;
        }

        private void ClearReduction()
        {
            if (health != null && appliedMultiplier > 0f)
            {
                health.RemoveIncomingDamageMultiplier(appliedMultiplier);
            }
            appliedMultiplier = 0f;
        }
    }
}
