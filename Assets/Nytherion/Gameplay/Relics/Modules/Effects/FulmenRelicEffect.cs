using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Combat;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 적 사이로 전이되는 번개를 발사합니다.</summary>
    [Serializable, RelicDisplayName("풀멘 소환물 공격")]
    public sealed class FulmenRelicEffect : FollowerAttackRelicEffectBase
    {
        public ChainLightningVFX lightningEffectPrefab;

        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Chain;
        protected override string CompanionObjectName => "Fulmen Companion";

        protected override void AddProjectileTraits(List<EquipmentTrait> traits)
        {
            if (!traits.Contains(EquipmentTrait.Lightning))
            {
                traits.Add(EquipmentTrait.Lightning);
            }
        }
    }
}
