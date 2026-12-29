using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 집속 수정(DroneFocusCrystal): 공격 시 쿨타임이 끝나 있으면 예열 후 마우스 방향 관통 레이저를 발사합니다.
    /// 탑승 드론 장착 시 쿨타임이 줄고 피해가 증가하며 수정 위치에서 발사됩니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 집속 수정")]
    public sealed class DroneFocusCrystalRelicEffect : RelicEffectBase
    {
        public GameObject laserVfxPrefab;

        [Tooltip("(미사용: 탑승 드론 장착 시에만 작동) 이전 비장착 쿨타임 호환 필드")]
        [Min(0.5f)] public float baseCooldown = 5f;
        [Tooltip("탑승 드론 장착 시 레이저 쿨타임(초)")]
        [Min(0.5f)] public float mountedCooldown = 3.5f;
        [Min(0.1f)] public float beamDuration = 0.6f;
        [Min(0.02f)] public float tickInterval = 0.1f;

        [Tooltip("틱당 공격력 대비 피해 비율 (0.35 = 35%)")]
        [Min(0f)] public float damageRatio = 0.35f;
        [Tooltip("레벨당 틱당 추가 피해 비율 (0.04 = +4%p)")]
        [Min(0f)] public float damageRatioPerLevel = 0.04f;
        [Tooltip("탑승 드론 장착 시 피해 배율 (1.25 = +25%)")]
        [Min(1f)] public float mountedDamageMultiplier = 1.25f;

        [Min(0.5f)] public float beamLength = 7f;
        [Min(0.05f)] public float beamWidth = 0.4f;
        [Tooltip("(미사용: 탑승 드론 장착 시에만 작동) 이전 비장착 발사 원점 오프셋 호환 필드")]
        [Min(0f)] public float unmountedOriginOffset = 0.4f;

        [NonSerialized] private RideDroneRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            runtime = RideDroneRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyFocusCrystal(
                this,
                laserVfxPrefab,
                baseCooldown,
                mountedCooldown,
                beamDuration,
                tickInterval,
                damageRatio + damageRatioPerLevel * levelSteps,
                mountedDamageMultiplier,
                beamLength,
                beamWidth,
                unmountedOriginOffset);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveFocusCrystal(this);
            }
            runtime = null;
        }
    }
}
