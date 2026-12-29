using System;
using Nytherion.Core.Enums;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Weapons
{
    [Serializable]
    public struct OutlawElementTierVisual
    {
        public Rarity rarity;
        public RuntimeAnimatorController projectileAnimator;
        public GameObject fireEffectPrefab;
        public GameObject hitEffectPrefab;
        public Sprite ammoFullSprite;
        public Sprite[] ammoSpendFrames;
        public Sprite[] ammoLoadFrames;
        public Sprite[] ammoShineFrames;
    }

    [Serializable]
    public sealed class OutlawElementEntry
    {
        public EquipmentTrait trait;
        public OutlawElementTierVisual[] tiers;
    }

    /// <summary>
    /// 무법자 리볼버의 속성별·등급별 투사체, 발사·피격 이펙트, 탄약 HUD 그림을 보관합니다.
    /// </summary>
    [CreateAssetMenu(fileName = "OutlawElementVisuals", menuName = "Data/Item/Outlaw Element Visuals")]
    public sealed class OutlawElementVisualData : ScriptableObject
    {
        [Tooltip("속성별·등급별 무법자 외형 및 탄약 HUD 목록입니다.")]
        public OutlawElementEntry[] elements;

        /// <summary>지정한 속성의 외형 항목이 등록되어 있는지 반환합니다.</summary>
        public bool HasElement(EquipmentTrait trait)
        {
            if (trait == EquipmentTrait.None || elements == null) return false;

            for (int i = 0; i < elements.Length; i++)
            {
                OutlawElementEntry entry = elements[i];
                if (entry != null && entry.trait == trait && entry.tiers != null && entry.tiers.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>지정한 속성과 등급에 대응하는 외형 항목을 찾습니다.</summary>
        public bool TryGet(EquipmentTrait trait, Rarity rarity, out OutlawElementTierVisual visual)
        {
            if (trait != EquipmentTrait.None && elements != null)
            {
                for (int i = 0; i < elements.Length; i++)
                {
                    OutlawElementEntry entry = elements[i];
                    if (entry == null || entry.trait != trait || entry.tiers == null) continue;

                    for (int j = 0; j < entry.tiers.Length; j++)
                    {
                        if (entry.tiers[j].rarity == rarity)
                        {
                            visual = entry.tiers[j];
                            return true;
                        }
                    }
                }
            }

            visual = default;
            return false;
        }
    }
}
