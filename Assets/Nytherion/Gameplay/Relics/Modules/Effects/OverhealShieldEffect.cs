using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 최대 체력을 초과해 받은 회복량의 일부를 보호막으로 전환합니다.
    /// </summary>
    [Serializable, RelicDisplayName("초과 회복량 보호막 전환")]
    public sealed class OverhealShieldEffect : RelicEffectBase
    {
        [Range(0.05f, 1f)] public float conversionRatio = 0.5f;
        [Range(0f, 0.2f)] public float conversionRatioPerLevel = 0.05f;
        [Range(0.05f, 1f)] public float maxShieldHealthRatio = 0.3f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float effectiveConversion;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveConversion = Mathf.Min(1f, conversionRatio + conversionRatioPerLevel * Mathf.Max(0, level - 1));

            if (health != null)
            {
                health.Overhealed += HandleOverhealed;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null)
            {
                health.Overhealed -= HandleOverhealed;
            }
            health = null;
            cachedPlayerManager = null;
        }

        private void HandleOverhealed(float overflowAmount)
        {
            if (overflowAmount <= 0f || health == null || cachedPlayerManager == null) return;
            if (health.CurrentHealth <= 0f || health.MaxHealth <= 0f) return;

            float shieldGain = overflowAmount * effectiveConversion;
            float shieldCap = health.MaxHealth * Mathf.Clamp01(maxShieldHealthRatio);
            if (shieldGain > 0f && shieldCap > 0f)
            {
                health.AddShield(shieldGain, shieldCap, cachedPlayerManager);
            }
        }
    }
}
