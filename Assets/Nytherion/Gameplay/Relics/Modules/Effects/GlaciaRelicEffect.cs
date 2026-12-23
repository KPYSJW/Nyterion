using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 부채꼴로 얼음 파편을 발사합니다.</summary>
    [Serializable, RelicDisplayName("글레이시아 소환물 공격")]
    public sealed class GlaciaRelicEffect : FollowerAttackRelicEffectBase
    {
        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Fan;
        protected override string CompanionObjectName => "Glacia Companion";

        protected override void AddProjectileTraits(List<EquipmentTrait> traits)
        {
            if (!traits.Contains(EquipmentTrait.Ice))
            {
                traits.Add(EquipmentTrait.Ice);
            }
        }
    }
}
