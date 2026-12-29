using System;
using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Relics;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 보드에서 상하좌우에 인접한 유물 수에 비례해 능력치를 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("인접 유물 수 비례 능력치 강화")]
    public sealed class AdjacentRelicsStatEffect : RelicEffectBase
    {
        public StatType targetStat = StatType.All;
        public float bonusPerAdjacent = 0.03f;
        public float bonusPerAdjacentPerLevel = 0.005f;
        public bool isPercentage = true;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private RelicManager subscribedRelicManager;
        [NonSerialized] private StatModifier activeModifier;
        [NonSerialized] private int appliedLevel;
        [NonSerialized] private int lastAdjacentCount = -1;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedLevel = level;
            lastAdjacentCount = -1;

            subscribedRelicManager = UnityEngine.Object.FindObjectOfType<RelicManager>();
            if (subscribedRelicManager != null)
            {
                subscribedRelicManager.OnRelicStateChanged -= HandleBoardStateChanged;
                subscribedRelicManager.OnRelicStateChanged += HandleBoardStateChanged;
            }

            RefreshModifier();
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (subscribedRelicManager != null)
            {
                subscribedRelicManager.OnRelicStateChanged -= HandleBoardStateChanged;
                subscribedRelicManager = null;
            }

            PlayerManager targetPlayer = cachedPlayerManager != null ? cachedPlayerManager : playerManager;
            if (targetPlayer != null && activeModifier != null)
            {
                targetPlayer.RemoveTemporaryStatModifier(activeModifier);
            }

            activeModifier = null;
            cachedPlayerManager = null;
            lastAdjacentCount = -1;
        }

        private void HandleBoardStateChanged()
        {
            if (cachedPlayerManager == null) return;
            RefreshModifier();
        }

        private void RefreshModifier()
        {
            if (cachedPlayerManager == null) return;

            int adjacentCount = CountAdjacentRelics();
            if (adjacentCount == lastAdjacentCount) return;

            if (activeModifier != null)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(activeModifier);
                activeModifier = null;
            }

            lastAdjacentCount = adjacentCount;
            if (adjacentCount <= 0) return;

            float perUnit = bonusPerAdjacent + bonusPerAdjacentPerLevel * Mathf.Max(0, appliedLevel - 1);
            float totalBonus = perUnit * adjacentCount;
            if (Mathf.Approximately(totalBonus, 0f)) return;

            activeModifier = new StatModifier
            {
                stat = targetStat,
                value = totalBonus,
                valuePerLevel = 0f,
                isPercentage = isPercentage
            };
            cachedPlayerManager.AddTemporaryStatModifier(activeModifier);
        }

        private int CountAdjacentRelics()
        {
            RelicManager relicManager = subscribedRelicManager != null
                ? subscribedRelicManager
                : UnityEngine.Object.FindObjectOfType<RelicManager>();
            if (relicManager == null) return 0;

            foreach (KeyValuePair<string, Vector2Int> pair in relicManager.GetPlacedBlocks())
            {
                RelicBlock block = relicManager.GetBlockAt(pair.Value.y, pair.Value.x);
                if (block == null || block.SourceData == null || block.SourceData.effectModules == null) continue;

                foreach (RelicEffectModule module in block.SourceData.effectModules)
                {
                    if (module == null || module.effects == null || !module.effects.Contains(this)) continue;

                    int r = pair.Value.y;
                    int c = pair.Value.x;
                    int count = 0;
                    int[] dr = { -1, 1, 0, 0 };
                    int[] dc = { 0, 0, -1, 1 };
                    for (int i = 0; i < 4; i++)
                    {
                        int nr = r + dr[i];
                        int nc = c + dc[i];
                        if (nr >= 0 && nr < relicManager.GridRows && nc >= 0 && nc < relicManager.GridColumns &&
                            relicManager.GetBlockAt(nr, nc) != null)
                        {
                            count++;
                        }
                    }
                    return count;
                }
            }
            return 0;
        }
    }
}
