using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 연발 급탄기(DroneBurstFeeder): 탑승 드론 장착 시 한 번의 공격에서 같은 총구가 여러 발을 연달아 발사합니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 연발 급탄기")]
    public sealed class DroneBurstFeederRelicEffect : RelicEffectBase
    {
        [Tooltip("레벨별 총구당 발사 수 (인덱스 0 = 1레벨, 범위 밖은 양 끝 값으로 제한)")]
        public int[] shotsPerMuzzleByLevel = { 2, 2, 2, 3, 3, 3, 4 };

        [Tooltip("레벨별 한 발 피해 배율 (인덱스 0 = 1레벨, 범위 밖은 양 끝 값으로 제한)")]
        public float[] damageMultiplierByLevel = { 0.60f, 0.65f, 0.70f, 0.70f, 0.75f, 0.80f, 0.80f };

        [Tooltip("점사 탄 간격 기본값(초)")]
        [Min(0.005f)] public float baseShotInterval = 0.045f;

        [Tooltip("실제 공격 간격 대비 점사 묶음이 차지할 수 있는 최대 비율")]
        [Range(0.1f, 1f)] public float cooldownFillRatio = 0.8f;

        [NonSerialized] private RideDroneRelicRuntime runtime;

        public void EvaluateLevel(int level, out int shotsPerMuzzle, out float damageMultiplier)
        {
            if (shotsPerMuzzleByLevel != null && shotsPerMuzzleByLevel.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, shotsPerMuzzleByLevel.Length - 1);
                shotsPerMuzzle = Mathf.Max(1, shotsPerMuzzleByLevel[idx]);
            }
            else
            {
                shotsPerMuzzle = 2;
            }

            if (damageMultiplierByLevel != null && damageMultiplierByLevel.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, damageMultiplierByLevel.Length - 1);
                damageMultiplier = Mathf.Max(0.01f, damageMultiplierByLevel[idx]);
            }
            else
            {
                damageMultiplier = 0.60f;
            }
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            EvaluateLevel(level, out int shotsPerMuzzle, out float damageMultiplier);
            runtime = RideDroneRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyBurstFeeder(
                this,
                shotsPerMuzzle,
                damageMultiplier,
                baseShotInterval,
                cooldownFillRatio);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveBurstFeeder(this);
            }
            runtime = null;
        }
    }
}
