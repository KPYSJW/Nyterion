using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 플라즈마 탄창(DronePlasmaMagazine): 탑승 드론 장착 시 기본 총알을 폭발형 플라즈마탄으로 교체합니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 플라즈마 탄창")]
    public sealed class DronePlasmaMagazineRelicEffect : RelicEffectBase
    {
        public GameObject plasmaProjectilePrefab;
        public GameObject plasmaMuzzlePrefab;

        [Tooltip("직격 피해 증가 기본값 (0.15 = +15%)")]
        [Min(0f)] public float baseDirectDamageBonus = 0.15f;

        [Tooltip("레벨당 직격 피해 추가 증가 (0.04 = +4%p)")]
        [Min(0f)] public float directDamageBonusPerLevel = 0.04f;

        [Tooltip("주변 폭발 피해 비율 기본값 (0.35 = 35%)")]
        [Min(0f)] public float baseExplosionDamageRatio = 0.35f;

        [Tooltip("레벨당 폭발 피해 비율 추가 증가 (0.03 = +3%p)")]
        [Min(0f)] public float explosionDamageRatioPerLevel = 0.03f;

        [Tooltip("폭발 반경(월드 유닛)")]
        [Min(0.05f)] public float explosionRadius = 0.8f;

        [NonSerialized] private RideDroneRelicRuntime runtime;

        public void EvaluateLevel(int level, out float directDamageMultiplier, out float explosionDamageRatio)
        {
            int levelSteps = Mathf.Max(0, level - 1);
            directDamageMultiplier = 1f + Mathf.Max(0f, baseDirectDamageBonus) + Mathf.Max(0f, directDamageBonusPerLevel) * levelSteps;
            explosionDamageRatio = Mathf.Max(0f, baseExplosionDamageRatio) + Mathf.Max(0f, explosionDamageRatioPerLevel) * levelSteps;
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            EvaluateLevel(level, out float directDamageMultiplier, out float explosionDamageRatio);
            runtime = RideDroneRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyPlasmaMagazine(
                this,
                plasmaProjectilePrefab,
                plasmaMuzzlePrefab,
                directDamageMultiplier,
                explosionDamageRatio,
                explosionRadius);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemovePlasmaMagazine(this);
            }
            runtime = null;
        }
    }
}
