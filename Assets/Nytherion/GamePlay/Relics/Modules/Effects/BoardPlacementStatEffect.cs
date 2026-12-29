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
    public enum BoardPlacementMode
    {
        /// <summary>상하좌우 4칸이 모두 보드 안이고 모두 유물로 채워졌을 때 1, 아니면 0.</summary>
        AllFourOrthogonalFilled,
        /// <summary>대각선 4칸에 배치된 유물 수(0~4).</summary>
        DiagonalAdjacentCount,
        /// <summary>이 유물의 화면상 오른쪽(col+1 방향)으로 빈칸 없이 이어진 유물 수(자신 제외).</summary>
        ContiguousRightCount,
        /// <summary>주변 8칸에 배치된 유물 수(0~8).</summary>
        SurroundingEightCount,
        /// <summary>이 유물이 있는 가로줄·세로줄 중 끝까지 다 찬 줄의 수(0~2).</summary>
        CompletedRowAndColCount
    }

    /// <summary>
    /// 보드 위 배치 형태에 따라 능력치를 증가시키며, 다른 유물이 놓이거나 빠질 때도 즉시 재계산합니다.
    /// 퍼즐 조각, 삼각자, 도미노, 벌집, 큐브가 공용으로 사용합니다.
    /// </summary>
    [Serializable, RelicDisplayName("보드 배치 비례 능력치 강화")]
    public sealed class BoardPlacementStatEffect : RelicEffectBase
    {
        public BoardPlacementMode placementMode = BoardPlacementMode.SurroundingEightCount;
        public StatType targetStat = StatType.All;
        public float bonusPerUnit = 0.03f;
        public float bonusPerUnitPerLevel = 0.005f;
        public bool isPercentage = true;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private RelicManager subscribedRelicManager;
        [NonSerialized] private StatModifier activeModifier;
        [NonSerialized] private int appliedLevel;
        [NonSerialized] private int lastEvaluatedCount = -1;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedLevel = level;
            lastEvaluatedCount = -1;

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
            lastEvaluatedCount = -1;
        }

        private void HandleBoardStateChanged()
        {
            if (cachedPlayerManager == null) return;
            RefreshModifier();
        }

        private void RefreshModifier()
        {
            if (cachedPlayerManager == null) return;

            int unitCount = EvaluateBoardCount();
            if (unitCount == lastEvaluatedCount) return;

            if (activeModifier != null)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(activeModifier);
                activeModifier = null;
            }

            lastEvaluatedCount = unitCount;
            if (unitCount <= 0) return;

            float perUnit = bonusPerUnit + bonusPerUnitPerLevel * Mathf.Max(0, appliedLevel - 1);
            float totalBonus = perUnit * unitCount;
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

        private int EvaluateBoardCount()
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

                    return EvaluatePlacementCount(
                        placementMode,
                        pair.Value.y,
                        pair.Value.x,
                        relicManager.GridRows,
                        relicManager.GridColumns,
                        (r, c) => relicManager.GetBlockAt(r, c) != null);
                }
            }

            return 0;
        }

        /// <summary>
        /// 보드 좌표(row, col) 기준으로 배치 모드별 유효 유물 수 또는 충족 줄 수를 계산합니다.
        /// </summary>
        public static int EvaluatePlacementCount(
            BoardPlacementMode mode,
            int row,
            int col,
            int rows,
            int cols,
            Func<int, int, bool> hasBlockAt)
        {
            if (hasBlockAt == null || rows <= 0 || cols <= 0) return 0;
            if (row < 0 || row >= rows || col < 0 || col >= cols) return 0;

            switch (mode)
            {
                case BoardPlacementMode.AllFourOrthogonalFilled:
                {
                    int[] dr = { -1, 1, 0, 0 };
                    int[] dc = { 0, 0, -1, 1 };
                    for (int i = 0; i < 4; i++)
                    {
                        int nr = row + dr[i];
                        int nc = col + dc[i];
                        if (nr < 0 || nr >= rows || nc < 0 || nc >= cols || !hasBlockAt(nr, nc))
                        {
                            return 0;
                        }
                    }
                    return 1;
                }

                case BoardPlacementMode.DiagonalAdjacentCount:
                {
                    int[] dr = { -1, -1, 1, 1 };
                    int[] dc = { -1, 1, -1, 1 };
                    int count = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        int nr = row + dr[i];
                        int nc = col + dc[i];
                        if (nr >= 0 && nr < rows && nc >= 0 && nc < cols && hasBlockAt(nr, nc))
                        {
                            count++;
                        }
                    }
                    return count;
                }

                case BoardPlacementMode.ContiguousRightCount:
                {
                    int count = 0;
                    for (int nc = col + 1; nc < cols; nc++)
                    {
                        if (hasBlockAt(row, nc))
                        {
                            count++;
                        }
                        else
                        {
                            break;
                        }
                    }
                    return count;
                }

                case BoardPlacementMode.SurroundingEightCount:
                {
                    int count = 0;
                    for (int dr = -1; dr <= 1; dr++)
                    {
                        for (int dc = -1; dc <= 1; dc++)
                        {
                            if (dr == 0 && dc == 0) continue;
                            int nr = row + dr;
                            int nc = col + dc;
                            if (nr >= 0 && nr < rows && nc >= 0 && nc < cols && hasBlockAt(nr, nc))
                            {
                                count++;
                            }
                        }
                    }
                    return count;
                }

                case BoardPlacementMode.CompletedRowAndColCount:
                {
                    bool rowFull = true;
                    for (int c = 0; c < cols; c++)
                    {
                        if (!hasBlockAt(row, c))
                        {
                            rowFull = false;
                            break;
                        }
                    }

                    bool colFull = true;
                    for (int r = 0; r < rows; r++)
                    {
                        if (!hasBlockAt(r, col))
                        {
                            colFull = false;
                            break;
                        }
                    }

                    return (rowFull ? 1 : 0) + (colFull ? 1 : 0);
                }

                default:
                    return 0;
            }
        }
    }
}
