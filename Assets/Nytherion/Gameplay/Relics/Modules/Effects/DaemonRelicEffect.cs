using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 적을 추적하는 마성 투사체를 발사합니다.</summary>
    [Serializable, RelicDisplayName("데몬 소환물 공격")]
    public sealed class DaemonRelicEffect : FollowerAttackRelicEffectBase
    {
        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Homing;
        protected override string CompanionObjectName => "Daemon Companion";

        protected override void AddProjectileTraits(List<EquipmentTrait> traits)
        {
            if (!traits.Contains(EquipmentTrait.Demonic))
            {
                traits.Add(EquipmentTrait.Demonic);
            }
        }
    }
}
