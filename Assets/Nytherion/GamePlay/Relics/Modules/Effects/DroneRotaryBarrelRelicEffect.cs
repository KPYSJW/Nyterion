using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 회전 총열(DroneRotaryBarrel): 발키리의 두 총을 개틀링으로 교체해 지속 발사 시 최대 2.5배까지 연사가 빨라집니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 회전 총열")]
    public sealed class DroneRotaryBarrelRelicEffect : RelicEffectBase
    {
        public GameObject gatlingProjectilePrefab;
        public GameObject gatlingMuzzlePrefab;
        public Sprite[] casingFrames;

        [Tooltip("레벨별 한 발 피해 배율 (인덱스 0 = 1레벨, 범위 밖은 양 끝 값으로 제한)")]
        public float[] damageMultiplierByLevel = { 0.55f, 0.60f, 0.65f, 0.70f, 0.75f, 0.80f, 0.85f };

        [Tooltip("최대 회전 시 연사 배율")]
        [Min(1f)] public float maxFireRateMultiplier = 2.5f;

        [Tooltip("최대 연사까지 가속되는 시간(초)")]
        [Min(0.05f)] public float spinUpDuration = 1.2f;

        [Tooltip("발사 중단 시 기본 연사로 감속되는 시간(초)")]
        [Min(0.05f)] public float spinDownDuration = 0.6f;

        [Header("과열 시스템")]
        [Tooltip("지속 발사 시 열이 0에서 1까지 차오르는 시간(초)")]
        [Min(0.1f)] public float heatUpDuration = 5f;

        [Tooltip("발사 중단 시 열이 1에서 0까지 식는 시간(초)")]
        [Min(0.1f)] public float coolDownDuration = 1.5f;

        [Tooltip("과열 시 발사 불가 및 완전 냉각까지 걸리는 시간(초)")]
        [Min(0.1f)] public float overheatDuration = 1.8f;

        [Tooltip("열 최대(1.0) 시 개틀링 직격 피해 배율")]
        [Min(1f)] public float maxHeatDamageMultiplier = 1.3f;

        [Header("과열 연출 및 HUD")]
        public Sprite[] heatSmokeFrames;
        public GameObject heatGaugeHudPrefab;
        public GameObject heatBarPrefab;

        [NonSerialized] private ValkyrieRelicRuntime runtime;

        public float EvaluateDamageMultiplier(int level)
        {
            if (damageMultiplierByLevel != null && damageMultiplierByLevel.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, damageMultiplierByLevel.Length - 1);
                return Mathf.Max(0.01f, damageMultiplierByLevel[idx]);
            }

            return 0.55f;
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            float damageMultiplier = EvaluateDamageMultiplier(level);
            runtime = ValkyrieRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyRotaryBarrel(
                this,
                gatlingProjectilePrefab,
                gatlingMuzzlePrefab,
                casingFrames,
                damageMultiplier,
                maxFireRateMultiplier,
                spinUpDuration,
                spinDownDuration,
                heatUpDuration,
                coolDownDuration,
                overheatDuration,
                maxHeatDamageMultiplier,
                heatSmokeFrames,
                heatGaugeHudPrefab,
                heatBarPrefab);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveRotaryBarrel(this);
            }
            runtime = null;
        }
    }
}
