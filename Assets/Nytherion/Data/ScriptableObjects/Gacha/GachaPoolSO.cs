using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;

namespace Nytherion.Data.ScriptableObjects.Gacha
{
    [CreateAssetMenu(fileName = "GachaPool", menuName = "Nytherion/Gacha/Gacha Pool")]
    public class GachaPoolSO : ScriptableObject
    {
        [Tooltip("이 뽑기 풀의 등급")]
        public Rarity rarity;

        [Tooltip("이 등급이 뽑힐 확률 가중치")]
        public int drawWeight;

        [Tooltip("이 풀에 포함된 아이템 목록과 각 아이템의 등장 확률 가중치")]
        public List<GachaItemRate> items;

        private bool IsItemAllowedInPool(ScriptableObject item, System.Func<ScriptableObject, bool> isValid)
        {
            if (item == null) return false;
            if (item is WeaponData weapon && !weapon.SupportsRarity(rarity)) return false;
            return isValid == null || isValid(item);
        }

        public bool HasValidItems(System.Func<ScriptableObject, bool> isValid = null)
        {
            if (items == null || items.Count == 0) return false;

            return items.Any(rate => IsItemAllowedInPool(rate.item, isValid));
        }

        public ScriptableObject GetRandomItem(System.Func<ScriptableObject, bool> isValid = null)
        {
            var validItems = items != null
                ? items.Where(rate => IsItemAllowedInPool(rate.item, isValid)).ToList()
                : null;

            if (validItems == null || validItems.Count == 0)
            {
                return null;
            }

            float totalWeight = validItems.Sum(itemRate => itemRate.weight);
            float randomPoint = Random.Range(0f, totalWeight);

            foreach (GachaItemRate itemRate in validItems)
            {
                if (randomPoint < itemRate.weight)
                {
                    return itemRate.item;
                }
                randomPoint -= itemRate.weight;
            }
            return validItems.Last().item;
        }
    }
}