using System;
using Nytherion.Core.Enums;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Weapons
{
    /// <summary>
    /// 근접 콤보 무기에 속성이 부여되었을 때 기본 공격 이펙트를 대체할 속성별 프레임 목록입니다.
    /// </summary>
    [CreateAssetMenu(fileName = "NewMeleeElementEffects", menuName = "Data/Item/Melee Element Effects")]
    public sealed class MeleeElementEffectData : ScriptableObject
    {
        [Serializable]
        public sealed class ElementEffects
        {
            [Tooltip("대체 이펙트를 적용할 속성입니다.")]
            public EquipmentTrait trait;

            [Tooltip("기본 이펙트의 첫 프레임과 대응하는 속성 이펙트 목록입니다.")]
            public Clip[] clips;
        }

        [Serializable]
        public sealed class Clip
        {
            [Tooltip("기본 공격 이펙트의 첫 프레임입니다.")]
            public Sprite source;

            [Tooltip("기본 이펙트 대신 재생할 속성 이펙트 프레임입니다.")]
            public Sprite[] frames;
        }

        [Tooltip("속성별 대체 공격 이펙트 목록입니다.")]
        [SerializeField] private ElementEffects[] elements;

        /// <summary>지정한 속성의 대체 이펙트가 등록되어 있는지 반환합니다.</summary>
        public bool HasElement(EquipmentTrait trait)
        {
            if (trait == EquipmentTrait.None || elements == null) return false;

            for (int i = 0; i < elements.Length; i++)
            {
                ElementEffects entry = elements[i];
                if (entry != null && entry.trait == trait && entry.clips != null && entry.clips.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 기본 이펙트의 첫 프레임과 일치하는 속성 이펙트 프레임을 반환합니다.
        /// 일치하는 항목이 없거나 입력이 비어 있으면 기본 프레임을 그대로 돌려줍니다.
        /// </summary>
        public Sprite[] GetFrames(EquipmentTrait trait, Sprite[] original)
        {
            if (trait == EquipmentTrait.None || original == null || original.Length == 0 || elements == null)
            {
                return original;
            }

            Sprite firstFrame = original[0];
            if (firstFrame == null) return original;

            for (int i = 0; i < elements.Length; i++)
            {
                ElementEffects entry = elements[i];
                if (entry == null || entry.trait != trait || entry.clips == null) continue;

                for (int j = 0; j < entry.clips.Length; j++)
                {
                    Clip clip = entry.clips[j];
                    if (clip != null && clip.source == firstFrame && clip.frames != null && clip.frames.Length > 0)
                    {
                        return clip.frames;
                    }
                }
            }

            return original;
        }
    }
}
