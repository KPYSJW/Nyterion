using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 공군(AirForce) 세트 효과:
    /// 최고 단계 모듈만 활성화되는 세트 구조에 맞춰 각 단계가 이전 단계 효과를 누적 포함합니다.
    /// 발키리를 장착 중일 때만 이동 속도 증가와 호위 드론(1~2대)이 작동합니다.
    /// </summary>
    [Serializable, RelicDisplayName("공군 세트 효과")]
    public sealed class AirForceSetBonusEffect : RelicEffectBase
    {
        [Tooltip("발키리 탑승 중 이동 속도 증가 비율 (0.08 = +8%)")]
        [Min(0f)] public float mountedMoveSpeedBonus = 0.08f;

        [Tooltip("발키리 탑승 중 함께 공격하는 호위 드론 수 (0 / 1 / 2)")]
        [Range(0, 2)] public int escortDroneCount = 0;

        [Header("호위 드론 프리팹 참조")]
        public GameObject escortDronePrefab;
        public GameObject escortProjectilePrefab;
        public GameObject escortPlasmaProjectilePrefab;
        public GameObject escortMuzzlePrefab;
        public GameObject escortPlasmaMuzzlePrefab;

        [NonSerialized] private ValkyrieRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = ValkyrieRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyAirForceSetBonus(
                this,
                mountedMoveSpeedBonus,
                escortDroneCount,
                escortDronePrefab,
                escortProjectilePrefab,
                escortPlasmaProjectilePrefab,
                escortMuzzlePrefab,
                escortPlasmaMuzzlePrefab);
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
