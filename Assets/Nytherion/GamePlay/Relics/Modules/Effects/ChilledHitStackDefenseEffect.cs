using System;
using System.Collections;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 냉기 상태의 적을 적중할 때마다 중첩되는 일시 방어력 버프를 부여합니다.
    /// </summary>
    [Serializable, RelicDisplayName("냉기 적중 중첩 방어력")]
    public sealed class ChilledHitStackDefenseEffect : RelicEffectBase
    {
        [Min(1)] public int maxStacks = 5;
        [Min(0.1f)] public float durationSeconds = 4f;
        [Min(0f)] public float defensePerStack = 2f;
        [Min(0f)] public float defensePerStackPerLevel = 0.4f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private EventManager events;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private Coroutine expirationCoroutine;
        [NonSerialized] private StatModifier activeModifier;
        [NonSerialized] private float effectiveDefensePerStack;
        [NonSerialized] private int currentStacks;
        [NonSerialized] private float expireAt;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            events = playerManager.EventManager;
            health = playerManager.playerHealth != null
                ? playerManager.playerHealth
                : playerManager.GetComponent<PlayerHealth>();
            effectiveDefensePerStack = Mathf.Max(
                0f,
                defensePerStack + defensePerStackPerLevel * Mathf.Max(0, level - 1));
            currentStacks = 0;
            expireAt = 0f;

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

            if (cachedPlayerManager != null && expirationCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(expirationCoroutine);
            }

            expirationCoroutine = null;
            ClearActiveModifier();
            events = null;
            health = null;
            cachedPlayerManager = null;
            currentStacks = 0;
            expireAt = 0f;
        }

        private void HandleHit(PlayerDamageEventData hit)
        {
            if (cachedPlayerManager == null || (health != null && health.CurrentHealth <= 0f)) return;
            if (hit.Target == null || hit.DamageAmount <= 0f || hit.IsDamageOverTime || hit.IsChainDamage || !hit.TargetWasChilled)
                return;

            int cap = Mathf.Max(1, maxStacks);
            int nextStacks = Mathf.Min(cap, currentStacks + 1);
            // 최대 중첩에서도 전체 중첩의 만료 시각은 갱신하되, 스탯 재계산은 중첩 변화 시에만 수행합니다.
            expireAt = Time.time + Mathf.Max(0.1f, durationSeconds);

            if (nextStacks != currentStacks)
            {
                currentStacks = nextStacks;
                ReplaceActiveModifier();
            }

            if (expirationCoroutine == null && cachedPlayerManager.isActiveAndEnabled)
            {
                expirationCoroutine = cachedPlayerManager.StartCoroutine(ExpirationRoutine());
            }
        }

        private IEnumerator ExpirationRoutine()
        {
            while (Time.time < expireAt)
            {
                yield return new WaitForSeconds(expireAt - Time.time);
            }

            expirationCoroutine = null;
            currentStacks = 0;
            ClearActiveModifier();
        }

        private void ReplaceActiveModifier()
        {
            if (cachedPlayerManager == null) return;

            ClearActiveModifier();
            float totalDefense = effectiveDefensePerStack * currentStacks;
            if (totalDefense <= 0f) return;

            activeModifier = new StatModifier
            {
                stat = StatType.Defense,
                value = totalDefense,
                valuePerLevel = 0f,
                isPercentage = false
            };
            cachedPlayerManager.AddTemporaryStatModifier(activeModifier);
        }

        private void ClearActiveModifier()
        {
            if (activeModifier == null) return;
            if (cachedPlayerManager != null)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(activeModifier);
            }
            activeModifier = null;
        }
    }
}
