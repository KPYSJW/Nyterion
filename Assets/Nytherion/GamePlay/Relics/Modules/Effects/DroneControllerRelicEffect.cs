using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 조종기(DroneController): 발키리 탑승 중 함께 공격하는 호위 드론을 소환합니다.
    /// 1~3레벨 1대, 4레벨부터 2대이며 피해 비율은 레벨에 따라 증가합니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 조종기")]
    public sealed class DroneControllerRelicEffect : RelicEffectBase
    {
        [Tooltip("기본 호위 드론 수 (1~3레벨)")]
        [Range(1, 2)] public int baseEscortCount = 1;

        [Tooltip("호위 드론이 2대로 늘어나는 시작 레벨")]
        [Min(1)] public int twoDroneUnlockLevel = 4;

        [Tooltip("강화 호위 드론 수 (4레벨 이상)")]
        [Range(1, 2)] public int upgradedEscortCount = 2;

        [Tooltip("1레벨 드론 피해 비율 (0.30 = 본체 한 발의 30%)")]
        [Min(0f)] public float baseDamageRatio = 0.30f;

        [Tooltip("레벨당 드론 피해 비율 증가 (0.03 = +3%p)")]
        [Min(0f)] public float damageRatioPerLevel = 0.03f;

        [Header("호위 드론 프리팹 참조")]
        public GameObject escortDronePrefab;
        public GameObject escortProjectilePrefab;
        public GameObject escortPlasmaProjectilePrefab;
        public GameObject escortMuzzlePrefab;
        public GameObject escortPlasmaMuzzlePrefab;

        [NonSerialized] private ValkyrieRelicRuntime runtime;

        public int EvaluateEscortCount(int level)
        {
            int count = level >= twoDroneUnlockLevel ? upgradedEscortCount : baseEscortCount;
            return Mathf.Clamp(count, 0, 2);
        }

        public float EvaluateDamageRatio(int level)
        {
            int levelSteps = Mathf.Max(0, level - 1);
            return Mathf.Max(0f, baseDamageRatio + damageRatioPerLevel * levelSteps);
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = ValkyrieRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyDroneController(
                this,
                EvaluateEscortCount(level),
                EvaluateDamageRatio(level),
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
                runtime.RequestRemoveDroneController(this);
            }
            runtime = null;
        }
    }
}
