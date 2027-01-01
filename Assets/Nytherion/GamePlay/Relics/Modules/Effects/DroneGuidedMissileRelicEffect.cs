using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 유도 미사일(DroneGuidedMissile): 발키리 장착 중 전투 시 5초마다 적을 추적해 폭발하는 유도 미사일 4발을 발사합니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 유도 미사일")]
    public sealed class DroneGuidedMissileRelicEffect : RelicEffectBase
    {
        public GameObject missilePrefab;
        public GameObject explosionVfxPrefab;
        public Sprite[] smokeFrames;

        [Tooltip("레벨별 한 발 피해 배율 (발키리 기본 한 발 피해 기준, 인덱스 0 = 1레벨)")]
        public float[] damageMultiplierByLevel = { 1.5f, 1.7f, 1.9f, 2.1f, 2.3f, 2.5f, 2.7f };

        [Tooltip("일제 발사 주기(초)")]
        [Min(0.5f)] public float salvoInterval = 5f;

        [Tooltip("일제 발사 수량")]
        [Min(1)] public int missilesPerSalvo = 4;

        [Tooltip("미사일 간 발사 간격(초)")]
        [Min(0.01f)] public float shotInterval = 0.1f;

        [Tooltip("폭발 반경(월드 유닛)")]
        [Min(0.05f)] public float explosionRadius = 0.6f;

        [Tooltip("미사일 최대 수명(초)")]
        [Min(0.5f)] public float missileLifetime = 4f;

        [NonSerialized] private ValkyrieRelicRuntime runtime;

        public float EvaluateDamageMultiplier(int level)
        {
            if (damageMultiplierByLevel != null && damageMultiplierByLevel.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, damageMultiplierByLevel.Length - 1);
                return Mathf.Max(0.01f, damageMultiplierByLevel[idx]);
            }

            return 1.5f;
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            float damageMultiplier = EvaluateDamageMultiplier(level);
            runtime = ValkyrieRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyGuidedMissile(
                this,
                missilePrefab,
                explosionVfxPrefab,
                smokeFrames,
                damageMultiplier,
                salvoInterval,
                missilesPerSalvo,
                shotInterval,
                explosionRadius,
                missileLifetime);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveGuidedMissile(this);
            }
            runtime = null;
        }
    }
}
