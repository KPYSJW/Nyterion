using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 플레이어가 받는 체력 회복량을 일정 비율 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("받는 체력 회복량 증가")]
    public sealed class HealMultiplierEffect : RelicEffectBase
    {
        [Min(0f)] public float bonusRatio = 0.15f;
        [Min(0f)] public float bonusRatioPerLevel = 0.03f;

        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float appliedMultiplier;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            if (health == null) return;

            appliedMultiplier = 1f + Mathf.Max(0f, bonusRatio + bonusRatioPerLevel * Mathf.Max(0, level - 1));
            health.AddHealMultiplier(appliedMultiplier);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null && appliedMultiplier > 0f)
            {
                health.RemoveHealMultiplier(appliedMultiplier);
            }
            appliedMultiplier = 0f;
            health = null;
        }
    }
}
