using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 적 사이를 튕기는 독 투사체를 발사합니다.</summary>
    [Serializable, RelicDisplayName("베네누스 소환물 공격")]
    public sealed class VenenusRelicEffect : FollowerAttackRelicEffectBase
    {
        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Ricochet;
        protected override string CompanionObjectName => "Venenus Companion";

        protected override void AddProjectileTraits(List<EquipmentTrait> traits)
        {
            if (!traits.Contains(EquipmentTrait.Poison))
            {
                traits.Add(EquipmentTrait.Poison);
            }
        }
    }
}
