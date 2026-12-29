using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 쌍발 추진기(DroneThruster): 이동 속도와 대시 재사용 대기시간을 보정하고,
    /// 탑승 드론 장착 시 추가 이동 속도·대시 거리 및 부스트 몸체·불꽃 연출을 활성화합니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 쌍발 추진기")]
    public sealed class DroneThrusterRelicEffect : RelicEffectBase
    {
        [Tooltip("기본 이동 속도 증가 비율 (0.08 = +8%)")]
        [Min(0f)] public float moveSpeedPercent = 0.08f;
        [Tooltip("레벨당 추가 이동 속도 증가 비율 (0.02 = +2%p)")]
        [Min(0f)] public float moveSpeedPercentPerLevel = 0.02f;

        [Tooltip("기본 대시 재사용 대기시간 감소 비율 (0.08 = -8%)")]
        [Min(0f)] public float dashCooldownReductionPercent = 0.08f;
        [Tooltip("레벨당 추가 대시 재사용 대기시간 감소 비율 (0.015 = -1.5%p)")]
        [Min(0f)] public float dashCooldownReductionPercentPerLevel = 0.015f;

        [Tooltip("탑승 드론 장착 시 추가 이동 속도 비율 (0.10 = +10%)")]
        [Min(0f)] public float mountedMoveSpeedBonusPercent = 0.10f;
        [Tooltip("탑승 드론 장착 시 추가 대시 거리 비율 (0.20 = +20%)")]
        [Min(0f)] public float mountedDashDistanceBonusPercent = 0.20f;

        [NonSerialized] private RideDroneRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            runtime = RideDroneRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyThruster(
                this,
                moveSpeedPercent + moveSpeedPercentPerLevel * levelSteps,
                dashCooldownReductionPercent + dashCooldownReductionPercentPerLevel * levelSteps,
                mountedMoveSpeedBonusPercent,
                mountedDashDistanceBonusPercent);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveThruster(this);
            }
            runtime = null;
        }
    }
}
