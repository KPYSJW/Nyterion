using System;
using System.Collections.Generic;
using UnityEngine;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 특정 특성을 가진 장비의 감소 능력치를 비율에 따라 완화하거나 증가로 전환한다.
    /// </summary>
    [Serializable, RelicDisplayName("특성 반전 효과")]
    public class InvertTraitModifierEffect : RelicEffectBase
    {
        [Tooltip("감소 능력치를 완화·반전시킬 대상 장비의 특성(태그)")]
        public EquipmentTrait targetTrait;

        [Tooltip("1레벨 기준 감소 능력치 완화·반전 비율 (0.5 = 50% 완화, 1.0 = 무효화, 1.0 초과 = 증가로 전환)")]
        public float ratio = 1f;

        [Tooltip("레벨당 추가되는 완화·반전 비율")]
        public float ratioPerLevel = 0f;

        public float GetEffectiveRatio(int level)
        {
            return Mathf.Max(0f, ratio + Mathf.Max(0, level - 1) * ratioPerLevel);
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;

            float effectiveRatio = GetEffectiveRatio(level);
            playerManager.AddTraitInversion(targetTrait, effectiveRatio, this);
            Debug.Log($"[InvertTraitEffect] {targetTrait} 장비의 감소 능력치에 비율 {effectiveRatio:0.##} 적용.");
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;

            playerManager.RemoveTraitInversion(targetTrait, this);
            Debug.Log($"[InvertTraitEffect] {targetTrait} 장비의 감소 능력치 완화·반전이 해제되었습니다.");
        }
    }
}