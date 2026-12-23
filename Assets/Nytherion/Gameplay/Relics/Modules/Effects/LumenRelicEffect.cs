using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 적을 관통하는 빛의 투사체를 발사합니다.</summary>
    [Serializable, RelicDisplayName("루멘 소환물 공격")]
    public sealed class LumenRelicEffect : FollowerAttackRelicEffectBase
    {
        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Pierce;
        protected override string CompanionObjectName => "Lumen Companion";

        protected override void AddProjectileTraits(List<EquipmentTrait> traits)
        {
            if (!traits.Contains(EquipmentTrait.Holy))
            {
                traits.Add(EquipmentTrait.Holy);
            }
        }
    }
}
