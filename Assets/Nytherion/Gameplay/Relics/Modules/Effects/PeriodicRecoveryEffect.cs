using System;
using System.Collections;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 일정 주기마다 플레이어의 체력 또는 마나를 회복합니다.
    /// </summary>
    [Serializable, RelicDisplayName("주기적 체력/마나 회복")]
    public sealed class PeriodicRecoveryEffect : RelicEffectBase
    {
        public enum ResourceKind { Health, Mana }

        public ResourceKind resourceKind = ResourceKind.Health;
        [Min(0.5f)] public float intervalSeconds = 5f;
        [Min(0f)] public float amount = 3f;
        [Min(0f)] public float amountPerLevel = 1f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private Coroutine recoveryCoroutine;
        [NonSerialized] private float effectiveAmount;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            effectiveAmount = Mathf.Max(0f, amount + amountPerLevel * Mathf.Max(0, level - 1));
            recoveryCoroutine = cachedPlayerManager.StartCoroutine(RecoverRoutine());
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (cachedPlayerManager != null && recoveryCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(recoveryCoroutine);
            }
            recoveryCoroutine = null;
            cachedPlayerManager = null;
        }

        private IEnumerator RecoverRoutine()
        {
            WaitForSeconds wait = new WaitForSeconds(Mathf.Max(0.5f, intervalSeconds));
            while (cachedPlayerManager != null)
            {
                yield return wait;
                if (cachedPlayerManager == null || effectiveAmount <= 0f) continue;

                PlayerHealth health = cachedPlayerManager.playerHealth;
                if (health == null || health.CurrentHealth <= 0f) continue;

                if (resourceKind == ResourceKind.Health)
                {
                    if (health.CurrentHealth < health.MaxHealth)
                    {
                        health.Heal(effectiveAmount);
                    }
                }
                else
                {
                    PlayerSkillManager skills = cachedPlayerManager.GetComponent<PlayerSkillManager>();
                    if (skills != null && skills.isActiveAndEnabled)
                    {
                        skills.RestoreMana(effectiveAmount);
                    }
                }
            }
        }
    }
}
