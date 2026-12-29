using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 플레이어가 지정된 무기 고유 ID(WeaponData.uniqueID) 중 하나를 장착하고 있을 때 발동합니다.
    /// </summary>
    [Serializable, RelicDisplayName("무기 ID 조건")]
    public sealed class WeaponIdCondition : RelicConditionBase
    {
        [Tooltip("조건을 만족하는 무기 고유 ID(WeaponData.uniqueID) 목록")]
        public List<string> requiredWeaponIds = new List<string>();

        public override bool IsConditionMet(PlayerManager playerManager, int level)
        {
            if (playerManager == null || playerManager.PlayerCombat == null || requiredWeaponIds == null || requiredWeaponIds.Count == 0)
            {
                return false;
            }

            var currentWeapon = playerManager.PlayerCombat.currentWeapon;
            if (currentWeapon == null || currentWeapon.weaponData == null) return false;

            string equippedId = currentWeapon.weaponData.ID;
            if (string.IsNullOrEmpty(equippedId)) return false;

            for (int i = 0; i < requiredWeaponIds.Count; i++)
            {
                string requiredId = requiredWeaponIds[i];
                if (!string.IsNullOrEmpty(requiredId) &&
                    string.Equals(equippedId, requiredId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
