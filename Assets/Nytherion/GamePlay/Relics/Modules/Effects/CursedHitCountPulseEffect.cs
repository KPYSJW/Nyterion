using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 저주 상태의 적을 직접 타격으로 일정 횟수 적중시킬 때마다
    /// 그 적 주변 반경 안의 저주 걸린 적 모두(그 적 포함)에게 공격력 비례 추가 피해를 줍니다(무당방울).
    /// </summary>
    [Serializable, RelicDisplayName("저주 적중 누적 파동")]
    public sealed class CursedHitCountPulseEffect : RelicEffectBase
    {
        [Min(1)] public int hitsRequired = 8;
        [Min(0.1f)] public float pulseRadius = 5f;
        [Min(0f)] public float attackDamageRatio = 0.80f;
        [Min(0f)] public float attackDamageRatioPerLevel = 0.10f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private EventManager subscribedEvents;
        [NonSerialized] private float effectiveRatio;
        [NonSerialized] private int currentHits;
        [NonSerialized] private readonly HashSet<EnemyBase> pulseTargets = new HashSet<EnemyBase>();

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            subscribedEvents = playerManager.EventManager;
            effectiveRatio = Mathf.Max(0f, attackDamageRatio + attackDamageRatioPerLevel * Mathf.Max(0, level - 1));
            currentHits = 0;

            if (subscribedEvents != null)
            {
                subscribedEvents.OnEnemyDamagedByPlayerDetailed -= HandleEnemyDamaged;
                subscribedEvents.OnEnemyDamagedByPlayerDetailed += HandleEnemyDamaged;
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (subscribedEvents != null)
            {
                subscribedEvents.OnEnemyDamagedByPlayerDetailed -= HandleEnemyDamaged;
                subscribedEvents = null;
            }

            cachedPlayerManager = null;
            currentHits = 0;
            pulseTargets.Clear();
        }

        private void HandleEnemyDamaged(PlayerDamageEventData hit)
        {
            if (hit.IsChainDamage || hit.IsDamageOverTime || hit.Target == null || hit.DamageAmount <= 0f) return;
            if (!hit.TargetWasCursed) return;

            currentHits++;
            int threshold = Mathf.Max(1, hitsRequired);
            if (currentHits < threshold) return;

            currentHits = 0;
            TriggerCursePulse(hit.Target, hit.DamageAmount);
        }

        private void TriggerCursePulse(EnemyBase centerTarget, float fallbackHitDamage)
        {
            if (centerTarget == null) return;

            float baseAttack = cachedPlayerManager != null && cachedPlayerManager.currentPlayerData != null
                ? cachedPlayerManager.currentPlayerData.rangedDamage
                : fallbackHitDamage;
            float pulseDamage = baseAttack * effectiveRatio;
            if (pulseDamage <= 0f) return;

            Vector2 center = centerTarget.transform.position;
            pulseTargets.Clear();

            // 중심 대상이 아직 살아 있고 저주 상태라면 반경 판정에 포함합니다.
            if (!centerTarget.isDead && HasCurse(centerTarget))
            {
                pulseTargets.Add(centerTarget);
            }

            Collider2D[] hits = Physics2D.OverlapCircleAll(center, Mathf.Max(0.1f, pulseRadius));
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null) continue;
                EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.isDead || !HasCurse(enemy)) continue;
                pulseTargets.Add(enemy);
            }

            foreach (EnemyBase target in pulseTargets)
            {
                if (target != null && !target.isDead)
                {
                    target.TakeDamage(pulseDamage, true);
                }
            }

            pulseTargets.Clear();
        }

        private static bool HasCurse(EnemyBase enemy)
        {
            return enemy != null &&
                   enemy.TryGetComponent(out StatusEffectManager statusManager) &&
                   statusManager.TryGetEffect(out CurseEffect _);
        }
    }
}
