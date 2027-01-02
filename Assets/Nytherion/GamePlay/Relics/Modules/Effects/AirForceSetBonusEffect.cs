using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 공군(AirForce) 세트 효과:
    /// 최고 단계 모듈만 활성화되는 세트 구조에 맞춰 각 단계가 이전 단계 효과를 누적 포함합니다.
    /// 이동 속도는 발키리 탑승 중(비상 탈출 유지 포함), 공격력은 발키리 실제 탑승 중에만 적용됩니다.
    /// </summary>
    [Serializable, RelicDisplayName("공군 세트 효과")]
    public sealed class AirForceSetBonusEffect : RelicEffectBase
    {
        [Tooltip("발키리 탑승 중 이동 속도 증가 비율 (0.08 = +8%)")]
        [Min(0f)] public float mountedMoveSpeedBonus = 0.08f;

        [Tooltip("발키리 탑승 중 공격력 증가 비율 (0 = +0%, 0.12 = +12%, 0.20 = +20%)")]
        [Min(0f)] public float mountedAttackDamageBonus = 0f;

        [NonSerialized] private ValkyrieRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = ValkyrieRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyAirForceSetBonus(
                this,
                mountedMoveSpeedBonus,
                mountedAttackDamageBonus);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveAirForceSetBonus(this);
            }
            runtime = null;
        }
    }
}
