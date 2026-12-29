using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 폭탄 투하기(DroneBombBay): 전투 중 주기적으로 폭탄 로봇을 투하합니다.
    /// 탑승 드론 장착 시 드론 몸체 아래에서 투하하며 동시 운용 상한이 증가합니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 폭탄 투하기")]
    public sealed class DroneBombBayRelicEffect : RelicEffectBase
    {
        public GameObject bombBotPrefab;
        public GameObject explosionVfxPrefab;

        [Tooltip("공격력 대비 폭발 피해 비율 (1.8 = 180%)")]
        [Min(0f)] public float damageRatio = 1.8f;
        [Tooltip("레벨당 추가 폭발 피해 비율 (0.2 = +20%p)")]
        [Min(0f)] public float damageRatioPerLevel = 0.2f;

        [Min(0.5f)] public float spawnInterval = 8f;
        [Min(1f)] public float botLifetime = 12f;
        [Min(0.5f)] public float enemySearchRadius = 5f;
        [Min(0.5f)] public float chaseLeashRadius = 7f;
        [Min(0.2f)] public float followStartDistance = 1.6f;
        [Min(0.1f)] public float followStopDistance = 0.9f;
        [Min(0.2f)] public float explosionRadius = 1.2f;
        [Min(0.05f)] public float armDuration = 0.55f;
        [Tooltip("(미사용: 탑승 드론 장착 시에만 작동) 이전 비장착 최대 로봇 수 호환 필드")]
        [Min(1)] public int maxActiveBots = 2;
        [Tooltip("탑승 드론 장착 시 동시 운용 가능한 최대 폭탄 로봇 수")]
        [Min(1)] public int mountedMaxActiveBots = 3;

        [NonSerialized] private RideDroneRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            runtime = RideDroneRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyBombBay(
                this,
                bombBotPrefab,
                explosionVfxPrefab,
                damageRatio + damageRatioPerLevel * levelSteps,
                spawnInterval,
                botLifetime,
                enemySearchRadius,
                chaseLeashRadius,
                followStartDistance,
                followStopDistance,
                explosionRadius,
                armDuration,
                maxActiveBots,
                mountedMaxActiveBots);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveBombBay(this);
            }
            runtime = null;
        }
    }
}
