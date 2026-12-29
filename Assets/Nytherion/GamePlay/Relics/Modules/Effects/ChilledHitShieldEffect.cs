using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 냉기 상태의 적을 일정 횟수 적중할 때마다 최대 체력 비례 보호막을 부여합니다.
    /// </summary>
    [Serializable, RelicDisplayName("냉기 적중 누적 보호막")]
    public sealed class ChilledHitShieldEffect : RelicEffectBase
    {
        [Min(1)] public int requiredHits = 8;
        [Range(0.01f, 1f)] public float shieldHealthRatio = 0.08f;
        [Range(0f, 0.2f)] public float shieldHealthRatioPerLevel = 0.016f;
        [Range(0.05f, 1f)] public float maxShieldHealthRatio = 0.24f;
        [Min(0f)] public float cooldownSeconds = 5f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private EventManager events;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private ChilledHitShieldCooldownRuntime cooldownRuntime;
        [NonSerialized] private float effectiveShieldRatio;
        [NonSerialized] private int hitCount;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            events = playerManager.EventManager;
            health = playerManager.playerHealth != null
                ? playerManager.playerHealth
                : playerManager.GetComponent<PlayerHealth>();
            cooldownRuntime = playerManager.GetComponent<ChilledHitShieldCooldownRuntime>();
            if (cooldownRuntime == null)
            {
                cooldownRuntime = playerManager.gameObject.AddComponent<ChilledHitShieldCooldownRuntime>();
            }

            effectiveShieldRatio = Mathf.Max(0f, shieldHealthRatio + shieldHealthRatioPerLevel * Mathf.Max(0, level - 1));
            hitCount = 0;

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
            cooldownRuntime = null;
            cachedPlayerManager = null;
            hitCount = 0;
        }

        private void HandleHit(PlayerDamageEventData hit)
        {
            if (cachedPlayerManager == null || health == null || cooldownRuntime == null) return;
            if (health.CurrentHealth <= 0f || health.MaxHealth <= 0f) return;
            if (hit.Target == null || hit.DamageAmount <= 0f || hit.IsDamageOverTime || hit.IsChainDamage || !hit.TargetWasChilled)
                return;

            // 재발동 대기시간 중에는 적중 횟수를 누적하지 않습니다.
            if (cooldownRuntime.IsOnCooldown(this)) return;

            if (++hitCount < Mathf.Max(1, requiredHits)) return;
            hitCount = 0;

            float shieldGain = health.MaxHealth * effectiveShieldRatio;
            float shieldCap = health.MaxHealth * Mathf.Clamp01(maxShieldHealthRatio);
            if (shieldGain > 0f && shieldCap > 0f)
            {
                health.AddShield(shieldGain, shieldCap, cachedPlayerManager);
            }

            cooldownRuntime.StartCooldown(this, cooldownSeconds);
        }
    }

    /// <summary>
    /// 유물 재적용이나 탈착 후 재장착으로 재발동 대기시간이 초기화되지 않도록 플레이어에 유지합니다.
    /// </summary>
    public sealed class ChilledHitShieldCooldownRuntime : MonoBehaviour
    {
        private readonly Dictionary<ChilledHitShieldEffect, float> nextTriggerTimes =
            new Dictionary<ChilledHitShieldEffect, float>();

        public bool IsOnCooldown(ChilledHitShieldEffect source)
        {
            return source != null &&
                   nextTriggerTimes.TryGetValue(source, out float nextTriggerTime) &&
                   Time.time < nextTriggerTime;
        }

        public void StartCooldown(ChilledHitShieldEffect source, float durationSeconds)
        {
            if (source == null || durationSeconds <= 0f) return;
            nextTriggerTimes[source] = Time.time + durationSeconds;
        }
    }
}
