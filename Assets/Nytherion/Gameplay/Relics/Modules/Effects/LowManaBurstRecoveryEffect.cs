using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 현재 마나가 일정 비율 이하로 내려가면 쿨타임마다 최대 마나의 일정 비율을 즉시 회복합니다.
    /// </summary>
    [Serializable, RelicDisplayName("저마나 시 긴급 마나 회복")]
    public sealed class LowManaBurstRecoveryEffect : RelicEffectBase
    {
        [Range(0.05f, 0.9f)] public float triggerManaRatio = 0.25f;
        [Range(0.05f, 1f)] public float restoreMaxManaRatio = 0.3f;
        [Range(0f, 0.2f)] public float restoreMaxManaRatioPerLevel = 0.05f;
        [Min(1f)] public float cooldownSeconds = 20f;

        [NonSerialized] private PlayerManager cooldownOwner;
        [NonSerialized] private PlayerSkillManager skills;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private float effectiveRestoreRatio;
        [NonSerialized] private float lastTriggerTime = -Mathf.Infinity;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;

            if (cooldownOwner != playerManager)
            {
                cooldownOwner = playerManager;
                lastTriggerTime = -Mathf.Infinity;
            }

            skills = playerManager.GetComponent<PlayerSkillManager>();
            if (skills == null) return;

            health = playerManager.GetComponent<PlayerHealth>();
            effectiveRestoreRatio = Mathf.Min(1f, restoreMaxManaRatio + restoreMaxManaRatioPerLevel * Mathf.Max(0, level - 1));

            skills.ManaChanged += HandleManaChanged;
            HandleManaChanged(skills.CurrentMana, skills.MaxMana);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (skills != null)
            {
                skills.ManaChanged -= HandleManaChanged;
            }

            skills = null;
            health = null;
        }

        private void HandleManaChanged(float currentMana, float maxMana)
        {
            if (skills == null || !skills.isActiveAndEnabled) return;
            if (health != null && health.CurrentHealth <= 0f) return;
            if (maxMana <= 0f || currentMana > maxMana * triggerManaRatio) return;
            if (Time.time < lastTriggerTime + Mathf.Max(1f, cooldownSeconds)) return;

            lastTriggerTime = Time.time;
            skills.RestoreMana(maxMana * effectiveRestoreRatio);
        }
    }
}
