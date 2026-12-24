using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    [Serializable, RelicDisplayName("전투 행동 시 마나 회복")]
    public sealed class TriggeredManaEffect : RelicEffectBase
    {
        public enum Trigger { DamageTaken, Dash, ManaSpent }

        public Trigger trigger;
        [Min(1)] public int requiredCount = 1;
        [Min(0)] public float mana = 5f;
        [Min(0)] public float manaPerLevel = 1f;

        [NonSerialized] private PlayerSkillManager skills;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private EventManager events;
        [NonSerialized] private float recovery;
        [NonSerialized] private int count;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(playerManager, level);
            if (playerManager == null) return;
            skills = playerManager.GetComponent<PlayerSkillManager>();
            if (skills == null) return;
            health = playerManager.GetComponent<PlayerHealth>();
            events = playerManager.EventManager;
            recovery = mana + manaPerLevel * Mathf.Max(0, level - 1);
            switch (trigger)
            {
                case Trigger.DamageTaken:
                    if (health != null) health.DamageTaken += OnDamage;
                    break;
                case Trigger.Dash:
                    if (events != null) events.OnPlayerDashStarted += Advance;
                    break;
                case Trigger.ManaSpent:
                    skills.ManaSpent += Advance;
                    break;
            }
        }

        private void OnDamage(float amount)
        {
            if (amount > 0f) Advance();
        }

        private void Advance()
        {
            if (skills == null || !skills.isActiveAndEnabled || (health != null && health.CurrentHealth <= 0f)) return;
            if (++count < requiredCount) return;
            count = 0;
            skills.RestoreMana(recovery);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (health != null) health.DamageTaken -= OnDamage;
            if (events != null) events.OnPlayerDashStarted -= Advance;
            if (skills != null) skills.ManaSpent -= Advance;
            events = null;
            health = null;
            skills = null;
            count = 0;
        }
    }
}
