using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 냉기 상태의 적에게 직접 적중할 때 치명타 확률을 조건부로 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("냉기 대상 치명타 확률 증가")]
    public sealed class ChilledTargetCritEffect : RelicEffectBase
    {
        [Range(0f, 1f)] public float critChanceBonus = 0.15f;
        [Range(0f, 0.2f)] public float critChanceBonusPerLevel = 0.03f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private ChilledTargetCritRuntime appliedRuntime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedRuntime = playerManager.GetComponent<ChilledTargetCritRuntime>();
            if (appliedRuntime == null)
            {
                appliedRuntime = playerManager.gameObject.AddComponent<ChilledTargetCritRuntime>();
            }

            float effectiveBonus = Mathf.Max(0f, critChanceBonus + critChanceBonusPerLevel * Mathf.Max(0, level - 1));
            appliedRuntime.SetBonus(this, effectiveBonus);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (appliedRuntime == null && playerManager != null)
            {
                appliedRuntime = playerManager.GetComponent<ChilledTargetCritRuntime>();
            }

            appliedRuntime?.RemoveBonus(this);
            appliedRuntime = null;
            cachedPlayerManager = null;
        }
    }

    /// <summary>
    /// 냉기 상태의 적에 대한 조건부 치명타 확률 보너스를 플레이어 컴포넌트에 집계합니다.
    /// </summary>
    public sealed class ChilledTargetCritRuntime : MonoBehaviour
    {
        private readonly Dictionary<ChilledTargetCritEffect, float> bonuses =
            new Dictionary<ChilledTargetCritEffect, float>();

        public float CritChanceBonus { get; private set; }

        public void SetBonus(ChilledTargetCritEffect source, float bonus)
        {
            if (source == null) return;
            bonuses[source] = Mathf.Max(0f, bonus);
            Recalculate();
        }

        public void RemoveBonus(ChilledTargetCritEffect source)
        {
            if (source == null || !bonuses.Remove(source)) return;
            Recalculate();
        }

        private void Recalculate()
        {
            float total = 0f;
            foreach (float bonus in bonuses.Values)
            {
                total += bonus;
            }

            CritChanceBonus = total;
        }
    }
}
