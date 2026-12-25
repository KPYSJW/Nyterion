using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 적중 시 폭발하는 화염탄을 발사합니다.</summary>
    [Serializable, RelicDisplayName("이그니스 소환물 공격")]
    public sealed class IgnisRelicEffect : FollowerAttackRelicEffectBase
    {
        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Explosion;
        protected override string CompanionObjectName => "Ignis Companion";

        protected override void AddProjectileTraits(List<EquipmentTrait> traits)
        {
            if (!traits.Contains(EquipmentTrait.Fire))
            {
                traits.Add(EquipmentTrait.Fire);
            }
        }
    }
}
