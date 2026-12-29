using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Combat;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 플레이어가 근접 무기(ComboMeleeWeapon 또는 MeleeWeapon)를 장착하고 있을 때 발동합니다.
    /// </summary>
    [Serializable, RelicDisplayName("근접 무기 조건")]
    public sealed class MeleeWeaponCondition : RelicConditionBase
    {
        public override bool IsConditionMet(PlayerManager playerManager, int level)
        {
            if (playerManager == null || playerManager.PlayerCombat == null)
            {
                return false;
            }

            WeaponBase currentWeapon = playerManager.PlayerCombat.currentWeapon;
            return currentWeapon is ComboMeleeWeapon || currentWeapon is MeleeWeapon;
        }
    }
}
