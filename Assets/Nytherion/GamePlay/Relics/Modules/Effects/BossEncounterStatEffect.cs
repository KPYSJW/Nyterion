using System;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 살아 있는 보스가 활성 상태인 보스전 동안 능력치를 증가시키고,
    /// 보스 처치·소멸·씬 이동 시 즉시 해제합니다(족쇄).
    /// </summary>
    [Serializable, RelicDisplayName("보스전 능력치 강화")]
    public sealed class BossEncounterStatEffect : RelicEffectBase
    {
        public StatType targetStat = StatType.Defense;
        public float bonusValue = 15f;
        public float bonusValuePerLevel = 3f;
        public bool isPercentage = false;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private StatModifier activeModifier;
        [NonSerialized] private int appliedLevel;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedLevel = level;
            EnemyBase.OnActiveBossStateChanged -= HandleBossStateChanged;
            EnemyBase.OnActiveBossStateChanged += HandleBossStateChanged;

            HandleBossStateChanged(EnemyBase.HasActiveBoss);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            EnemyBase.OnActiveBossStateChanged -= HandleBossStateChanged;

            PlayerManager targetPlayer = cachedPlayerManager != null ? cachedPlayerManager : playerManager;
            if (targetPlayer != null && activeModifier != null)
            {
                targetPlayer.RemoveTemporaryStatModifier(activeModifier);
            }

            activeModifier = null;
            cachedPlayerManager = null;
        }

        private void HandleBossStateChanged(bool hasActiveBoss)
        {
            if (cachedPlayerManager == null) return;

            if (hasActiveBoss)
            {
                if (activeModifier != null) return;
                float value = bonusValue + bonusValuePerLevel * Mathf.Max(0, appliedLevel - 1);
                if (Mathf.Approximately(value, 0f)) return;

                activeModifier = new StatModifier
                {
                    stat = targetStat,
                    value = value,
                    valuePerLevel = 0f,
                    isPercentage = isPercentage
                };
                cachedPlayerManager.AddTemporaryStatModifier(activeModifier);
            }
            else if (activeModifier != null)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(activeModifier);
                activeModifier = null;
            }
        }
    }
}
