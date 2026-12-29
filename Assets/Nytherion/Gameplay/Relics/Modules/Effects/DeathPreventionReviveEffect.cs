using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 치명적인 피해를 받았을 때 쿨타임마다 1회 사망을 방지하고 체력 회복과 무적을 부여합니다.
    /// </summary>
    [Serializable, RelicDisplayName("치명 피해 시 부활 및 무적")]
    public sealed class DeathPreventionReviveEffect : RelicEffectBase
    {
        [Range(0.05f, 1f)] public float reviveHealthRatio = 0.3f;
        [Range(0f, 0.2f)] public float reviveHealthRatioPerLevel = 0.05f;
        [Min(0.1f)] public float invulnerabilitySeconds = 2f;
        [Min(1f)] public float cooldownSeconds = 60f;

        [NonSerialized] private PlayerManager cooldownOwner;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float effectiveReviveRatio;
        [NonSerialized] private float lastReviveTime = -Mathf.Infinity;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            if (cooldownOwner != playerManager)
            {
                cooldownOwner = playerManager;
                lastReviveTime = -Mathf.Infinity;
            }

            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveReviveRatio = Mathf.Min(1f, reviveHealthRatio + reviveHealthRatioPerLevel * Mathf.Max(0, level - 1));

            if (health != null)
            {
                health.RegisterDeathPreventer(TryPreventDeath);
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null)
            {
                health.UnregisterDeathPreventer(TryPreventDeath);
            }
            health = null;
        }

        private bool TryPreventDeath()
        {
            if (health == null || health.MaxHealth <= 0f) return false;
            if (Time.time < lastReviveTime + Mathf.Max(1f, cooldownSeconds)) return false;

            lastReviveTime = Time.time;
            health.Heal(Mathf.Max(1f, health.MaxHealth * effectiveReviveRatio));
            health.GrantTemporaryInvulnerability(invulnerabilitySeconds);
            return true;
        }
    }
}
