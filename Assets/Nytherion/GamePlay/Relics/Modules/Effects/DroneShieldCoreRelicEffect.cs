using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 보호막 발생기(DroneShieldCore): 최대 체력 비례 전용 실드를 주기적으로 생성합니다.
    /// 탑승 드론 장착 시 흡수량 증가·재생 대기 단축 및 드론 몸체 글로우 연출이 활성화됩니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 보호막 발생기")]
    public sealed class DroneShieldCoreRelicEffect : RelicEffectBase
    {
        public GameObject shieldVfxPrefab;

        [Tooltip("최대 체력 대비 기본 흡수량 비율 (0.15 = 15%)")]
        [Range(0.01f, 1f)] public float maxHealthShieldRatio = 0.15f;
        [Tooltip("레벨당 추가 흡수량 비율 (0.02 = +2%p)")]
        [Range(0f, 0.25f)] public float maxHealthShieldRatioPerLevel = 0.02f;

        [Tooltip("탑승 드론 장착 시 흡수량 배율 (1.5 = +50%)")]
        [Min(1f)] public float mountedCapacityMultiplier = 1.5f;
        [Tooltip("(미사용: 탑승 드론 장착 시에만 작동) 이전 비장착 재생성 대기 시간 호환 필드")]
        [Min(0.5f)] public float baseRegenDelay = 10f;
        [Tooltip("탑승 드론 장착 시 재생성 대기 시간(초)")]
        [Min(0.5f)] public float mountedRegenDelay = 7f;

        [NonSerialized] private RideDroneRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            runtime = RideDroneRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyShieldCore(
                this,
                shieldVfxPrefab,
                maxHealthShieldRatio + maxHealthShieldRatioPerLevel * levelSteps,
                mountedCapacityMultiplier,
                baseRegenDelay,
                mountedRegenDelay);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveShieldCore(this);
            }
            runtime = null;
        }
    }
}
