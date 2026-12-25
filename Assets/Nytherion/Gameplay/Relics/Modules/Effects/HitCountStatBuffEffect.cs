using System;
using System.Collections;
using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 직접 공격 적중 횟수가 누적될 때마다 일정 시간 동안 능력치 버프를 부여합니다.
    /// </summary>
    [Serializable, RelicDisplayName("적중 누적 시 일시 버프")]
    public sealed class HitCountStatBuffEffect : RelicEffectBase
    {
        [Min(1)] public int requiredHits = 5;
        [Min(0.5f)] public float durationSeconds = 4f;
        public List<StatModifier> buffModifiers = new List<StatModifier>();

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private EventManager events;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private Coroutine buffCoroutine;
        [NonSerialized] private readonly List<StatModifier> activeModifiers = new List<StatModifier>();
        [NonSerialized] private int currentLevel;
        [NonSerialized] private int hitCount;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            events = playerManager.EventManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            currentLevel = Mathf.Max(1, level);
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
            if (cachedPlayerManager != null && buffCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(buffCoroutine);
            }
            buffCoroutine = null;
            ClearActiveModifiers();
            events = null;
            health = null;
            cachedPlayerManager = null;
            hitCount = 0;
        }

        private void HandleHit(PlayerDamageEventData hit)
        {
            if (cachedPlayerManager == null || (health != null && health.CurrentHealth <= 0f)) return;
            if (hit.Target == null || hit.DamageAmount <= 0f || hit.IsDamageOverTime || hit.IsChainDamage) return;

            if (++hitCount < Mathf.Max(1, requiredHits)) return;
            hitCount = 0;

            if (buffCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(buffCoroutine);
            }
            buffCoroutine = cachedPlayerManager.StartCoroutine(BuffRoutine());
        }

        private IEnumerator BuffRoutine()
        {
            ApplyActiveModifiers();
            yield return new WaitForSeconds(Mathf.Max(0.5f, durationSeconds));
            ClearActiveModifiers();
            buffCoroutine = null;
        }

        private void ApplyActiveModifiers()
        {
            if (cachedPlayerManager == null || activeModifiers.Count > 0 || buffModifiers == null) return;

            int levelSteps = Mathf.Max(0, currentLevel - 1);
            for (int i = 0; i < buffModifiers.Count; i++)
            {
                StatModifier src = buffModifiers[i];
                if (src == null) continue;
                StatModifier applied = new StatModifier
                {
                    stat = src.stat,
                    value = src.value + src.valuePerLevel * levelSteps,
                    valuePerLevel = 0f,
                    isPercentage = src.isPercentage
                };
                activeModifiers.Add(applied);
                cachedPlayerManager.AddTemporaryStatModifier(applied);
            }
        }

        private void ClearActiveModifiers()
        {
            if (cachedPlayerManager != null)
            {
                for (int i = 0; i < activeModifiers.Count; i++)
                {
                    cachedPlayerManager.RemoveTemporaryStatModifier(activeModifiers[i]);
                }
            }
            activeModifiers.Clear();
        }
    }
}
