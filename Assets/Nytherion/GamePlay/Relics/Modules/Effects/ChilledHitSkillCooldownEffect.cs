using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 냉기 상태의 적을 적중할 때 장착 중인 모든 스킬의 남은 재사용 대기시간을 줄입니다.
    /// </summary>
    [Serializable, RelicDisplayName("냉기 적중 시 스킬 쿨다운 감소")]
    public sealed class ChilledHitSkillCooldownEffect : RelicEffectBase
    {
        [Min(0.01f)] public float cooldownReductionSeconds = 0.2f;
        [Min(0f)] public float cooldownReductionPerLevel = 0.04f;
        [Min(1)] public int maxTriggersPerSecond = 3;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private EventManager events;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private PlayerSkillManager skillManager;
        [NonSerialized] private ChilledHitSkillCooldownRuntime rateLimitRuntime;
        [NonSerialized] private float effectiveReductionSeconds;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            events = playerManager.EventManager;
            health = playerManager.playerHealth != null
                ? playerManager.playerHealth
                : playerManager.GetComponent<PlayerHealth>();
            skillManager = playerManager.GetComponent<PlayerSkillManager>();
            rateLimitRuntime = playerManager.GetComponent<ChilledHitSkillCooldownRuntime>();
            if (rateLimitRuntime == null)
            {
                rateLimitRuntime = playerManager.gameObject.AddComponent<ChilledHitSkillCooldownRuntime>();
            }

            effectiveReductionSeconds = Mathf.Max(
                0f,
                cooldownReductionSeconds + cooldownReductionPerLevel * Mathf.Max(0, level - 1));

            if (events != null)
            {
                events.OnEnemyDamagedByPlayerDetailed += HandleHit;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (events != null)
            {
                events.OnEnemyDamagedByPlayerDetailed -= HandleHit;
            }

            events = null;
            health = null;
            skillManager = null;
            rateLimitRuntime = null;
            cachedPlayerManager = null;
        }

        private void HandleHit(PlayerDamageEventData hit)
        {
            if (cachedPlayerManager == null || skillManager == null || rateLimitRuntime == null) return;
            if (health != null && health.CurrentHealth <= 0f) return;
            if (effectiveReductionSeconds <= 0f) return;
            if (hit.Target == null || hit.DamageAmount <= 0f || hit.IsDamageOverTime || hit.IsChainDamage || !hit.TargetWasChilled)
                return;

            SkillBase[] equipped = skillManager.equippedSkills;
            if (equipped == null || equipped.Length == 0) return;

            if (!rateLimitRuntime.CanTrigger(this, maxTriggersPerSecond)) return;

            bool anyReduced = false;
            for (int i = 0; i < equipped.Length; i++)
            {
                SkillBase skill = equipped[i];
                if (skill != null && skill.ReduceRemainingCooldown(effectiveReductionSeconds))
                {
                    anyReduced = true;
                }
            }

            if (anyReduced)
            {
                rateLimitRuntime.RecordTrigger(this);
            }
        }
    }

    /// <summary>
    /// 유물 재적용이나 탈착 후 재장착으로 초당 최대 발동 횟수 제한이 초기화되지 않도록 플레이어에 유지합니다.
    /// </summary>
    public sealed class ChilledHitSkillCooldownRuntime : MonoBehaviour
    {
        private readonly Dictionary<ChilledHitSkillCooldownEffect, List<float>> triggerTimestamps =
            new Dictionary<ChilledHitSkillCooldownEffect, List<float>>();

        public bool CanTrigger(ChilledHitSkillCooldownEffect source, int maxPerSecond)
        {
            if (source == null) return false;
            int limit = Mathf.Max(1, maxPerSecond);
            List<float> timestamps = GetOrCreateTimestamps(source);
            PruneExpired(timestamps, Time.time);
            return timestamps.Count < limit;
        }

        public void RecordTrigger(ChilledHitSkillCooldownEffect source)
        {
            if (source == null) return;
            List<float> timestamps = GetOrCreateTimestamps(source);
            float now = Time.time;
            PruneExpired(timestamps, now);
            timestamps.Add(now);
        }

        private List<float> GetOrCreateTimestamps(ChilledHitSkillCooldownEffect source)
        {
            if (!triggerTimestamps.TryGetValue(source, out List<float> timestamps))
            {
                timestamps = new List<float>(4);
                triggerTimestamps[source] = timestamps;
            }
            return timestamps;
        }

        private static void PruneExpired(List<float> timestamps, float now)
        {
            while (timestamps.Count > 0 && now - timestamps[0] >= 1f)
            {
                timestamps.RemoveAt(0);
            }
        }
    }
}
