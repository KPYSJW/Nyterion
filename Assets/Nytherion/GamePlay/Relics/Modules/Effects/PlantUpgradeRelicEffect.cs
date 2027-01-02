using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    public enum PlantUpgradeType
    {
        MaxPlantCount = 0,
        BonusSeed = 1
    }

    /// <summary>
    /// 모든 식물 유물에 함께 적용되는 강화(전체 최대 수, 추가 씨앗)를 플레이어의 식물 런타임에 등록합니다.
    /// </summary>
    [Serializable, RelicDisplayName("식물 강화 효과")]
    public sealed class PlantUpgradeRelicEffect : RelicEffectBase
    {
        public PlantUpgradeType upgradeType;
        [Min(0), Tooltip("늘어나는 전체 최대 수 또는 한 번에 더 던지는 씨앗 수입니다.")]
        public int additionalCount = 1;
        [Min(1), Tooltip("추가 씨앗 전용: 식물 유물마다 이 횟수째 던질 때 씨앗을 더 던집니다.")]
        public int throwsPerBonus = 2;
        [Min(0f), Tooltip("추가 씨앗 전용: 함께 던진 씨앗 사이의 거리입니다.")]
        public float bonusSeedSpacing = 0.6f;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            if (!playerManager.TryGetComponent(out PlantTurretRuntime runtime))
                runtime = playerManager.gameObject.AddComponent<PlantTurretRuntime>();
            runtime.SetUpgrade(this);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (playerManager != null && playerManager.TryGetComponent(out PlantTurretRuntime runtime))
                runtime.RemoveUpgrade(this);
        }
    }
}
