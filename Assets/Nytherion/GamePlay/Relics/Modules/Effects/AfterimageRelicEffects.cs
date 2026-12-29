using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 잔상(Afterimage) 세트 효과:
    /// 최고 단계 모듈만 활성화되는 세트 구조에 맞춰 각 단계가 전체 효과 값을 가집니다.
    /// 모든 효과는 근접 무기를 장착했을 때만 적용됩니다.
    /// </summary>
    [Serializable, RelicDisplayName("잔상 세트 효과")]
    public sealed class AfterimageSetBonusEffect : RelicEffectBase
    {
        [Tooltip("근접 무기 장착 시 공격력 증가 비율 (0.08 = +8%, 0.12 = +12%, 0.15 = +15%)")]
        [Min(0f)] public float attackDamageBonus = 0.08f;

        [Tooltip("잔상이 발동하는 근접 공격 간격 (0이면 미발동, 4세트 = 3, 6세트 = 2)")]
        [Min(0)] public int afterimageInterval = 0;

        [Tooltip("잔상 판정의 원래 피해 대비 비율 (4세트 = 0.40, 6세트 = 0.50)")]
        [Min(0f)] public float afterimageDamageRatio = 0f;

        [NonSerialized] private AfterimageRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = AfterimageRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplySetBonus(this, attackDamageBonus, afterimageInterval, afterimageDamageRatio);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemoveSetBonus(this);
            }
            runtime = null;
        }
    }

    /// <summary>
    /// 메트로놈(Metronome): 근접 공격 4회마다 네 번째 공격의 피해와 범위를 크게 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("메트로놈 효과")]
    public sealed class MetronomeRelicEffect : RelicEffectBase
    {
        [Tooltip("강화 공격이 발동하는 근접 공격 간격 (기본 4)")]
        [Min(1)] public int attackInterval = 4;

        [Tooltip("기본 추가 피해 비율 (1.0 = +100%)")]
        [Min(0f)] public float baseDamageBonus = 1.00f;

        [Tooltip("레벨당 추가 피해 비율 (0.15 = +15%)")]
        [Min(0f)] public float damageBonusPerLevel = 0.15f;

        [Tooltip("강화 공격 범위 증가 비율 (0.30 = +30%)")]
        [Min(0f)] public float sizeBonus = 0.30f;

        [NonSerialized] private AfterimageRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            float damageBonus = Mathf.Max(0f, baseDamageBonus + damageBonusPerLevel * levelSteps);
            runtime = AfterimageRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyMetronome(this, Mathf.Max(1, attackInterval), damageBonus, Mathf.Max(0f, sizeBonus));
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemoveMetronome(this);
            }
            runtime = null;
        }
    }
}
