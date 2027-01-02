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
        [Tooltip("근접 무기 장착 시 공격력 증가 비율 (0.08 = +8%, 0.12 = +12%, 0.18 = +18%)")]
        [Min(0f)] public float attackDamageBonus = 0.08f;

        [Tooltip("근접 무기 장착 시 공격 속도 증가 비율 (0 = +0%, 0.08 = +8%, 0.12 = +12%)")]
        [Min(0f)] public float attackSpeedBonus = 0f;

        [NonSerialized] private AfterimageRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = AfterimageRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplySetBonus(this, attackDamageBonus, attackSpeedBonus);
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
    /// 필름(Film): 근접 공격 3회마다 잔상이 같은 범위에 원래 피해의 일정 비율을 입힙니다.
    /// </summary>
    [Serializable, RelicDisplayName("필름 잔상 효과")]
    public sealed class AfterimageFilmRelicEffect : RelicEffectBase
    {
        [Tooltip("잔상이 발동하는 근접 공격 간격 (기본 3)")]
        [Min(1)] public int attackInterval = 3;

        [Tooltip("1레벨 잔상 피해 비율 (0.40 = 40%)")]
        [Min(0f)] public float baseDamageRatio = 0.40f;

        [Tooltip("레벨당 추가 잔상 피해 비율 (0.05 = +5%p)")]
        [Min(0f)] public float damageRatioPerLevel = 0.05f;

        [NonSerialized] private AfterimageRelicRuntime runtime;

        public float EvaluateDamageRatio(int level)
        {
            int levelSteps = Mathf.Max(0, level - 1);
            return Mathf.Max(0f, baseDamageRatio + damageRatioPerLevel * levelSteps);
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = AfterimageRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyAfterimageFilm(this, Mathf.Max(1, attackInterval), EvaluateDamageRatio(level));
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemoveAfterimageFilm(this);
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
