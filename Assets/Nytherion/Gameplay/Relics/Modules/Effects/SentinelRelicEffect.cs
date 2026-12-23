using System;
using UnityEngine.Scripting.APIUpdating;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>전투 중 고속 직선 투사체를 연사합니다.</summary>
    [MovedFrom(true, sourceNamespace: "Nytherion.Gameplay.Relics.Modules", sourceAssembly: "Assembly-CSharp", sourceClassName: "CatEyesRelicEffect")]
    [Serializable, RelicDisplayName("감시자 소환물 공격")]
    public sealed class SentinelRelicEffect : FollowerAttackRelicEffectBase
    {
        internal override FollowerAttackPattern Pattern => FollowerAttackPattern.Straight;
        protected override string CompanionObjectName => "Sentinel Companion";
    }
}
