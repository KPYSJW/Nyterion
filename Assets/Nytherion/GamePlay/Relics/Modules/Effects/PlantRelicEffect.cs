using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 장착·해제·침묵·레벨 변경·씬 전환 수명에 맞춰 플레이어의 식물 런타임에 식물 데이터를 등록합니다.
    /// </summary>
    [Serializable, RelicDisplayName("식물 소환 효과")]
    public sealed class PlantRelicEffect : RelicEffectBase
    {
        public PlantTurretData plantData;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null || plantData == null) return;
            if (!playerManager.TryGetComponent(out PlantTurretRuntime runtime))
                runtime = playerManager.gameObject.AddComponent<PlantTurretRuntime>();
            runtime.SetPlant(this, plantData, level);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (playerManager != null && playerManager.TryGetComponent(out PlantTurretRuntime runtime))
                runtime.RemovePlant(this);
        }
    }
}
