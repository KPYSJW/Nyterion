using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 돌아오는 저주 투사체를 발사합니다.</summary>
    [Serializable, RelicDisplayName("말레우스 소환물 공격")]
    public sealed class MalleusRelicEffect : FollowerAttackRelicEffectBase
    {
        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Boomerang;
        protected override string CompanionObjectName => "Malleus Companion";

        protected override void AddProjectileTraits(List<EquipmentTrait> traits)
        {
            if (!traits.Contains(EquipmentTrait.Curse))
            {
                traits.Add(EquipmentTrait.Curse);
            }
        }
    }
}
