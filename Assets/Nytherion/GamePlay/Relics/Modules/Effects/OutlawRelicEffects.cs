using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 위스키 병(WhiskeyBottle): 무법자 재장전을 마칠 때 채운 탄 비율만큼 최대 체력을 회복합니다.
    /// </summary>
    [Serializable, RelicDisplayName("무법자 재장전 체력 회복")]
    public sealed class OutlawWhiskeyBottleRelicEffect : RelicEffectBase
    {
        [Tooltip("기본 최대 체력 회복 비율 (0.02 = 2%)")]
        [Min(0f)] public float baseMaxHealthHealRatio = 0.02f;

        [Tooltip("레벨당 추가 최대 체력 회복 비율 (0.004 = +0.4%)")]
        [Min(0f)] public float maxHealthHealRatioPerLevel = 0.004f;

        [NonSerialized] private OutlawRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            float ratio = Mathf.Max(0f, baseMaxHealthHealRatio + maxHealthHealRatioPerLevel * levelSteps);
            runtime = OutlawRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyWhiskeyBottle(this, ratio);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemoveWhiskeyBottle(this);
            }
            runtime = null;
        }
    }

    /// <summary>
    /// 총집(Holster): 대시를 시작하면 무법자 탄약을 즉시 장전합니다.
    /// </summary>
    [Serializable, RelicDisplayName("무법자 대시 탄약 장전")]
    public sealed class OutlawHolsterRelicEffect : RelicEffectBase
    {
        [Tooltip("레벨별 대시 장전 탄 수 (인덱스 0 = 1레벨, 범위 밖은 양 끝 값으로 제한)")]
        public int[] ammoLoadedByLevel = { 2, 2, 2, 3, 3, 3, 4 };

        [NonSerialized] private OutlawRelicRuntime runtime;

        public int EvaluateAmmoCount(int level)
        {
            if (ammoLoadedByLevel != null && ammoLoadedByLevel.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, ammoLoadedByLevel.Length - 1);
                return Mathf.Max(0, ammoLoadedByLevel[idx]);
            }
            return 2;
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = OutlawRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyHolster(this, EvaluateAmmoCount(level));
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemoveHolster(this);
            }
            runtime = null;
        }
    }

    /// <summary>
    /// 카우보이 모자(CowboyHat): 가득 찬 탄창에서 쏘는 첫 발의 피해를 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("무법자 첫 발 피해 증가")]
    public sealed class OutlawCowboyHatRelicEffect : RelicEffectBase
    {
        [Tooltip("기본 첫 발 피해 증가 비율 (0.50 = +50%)")]
        [Min(0f)] public float baseFirstShotDamageBonus = 0.50f;

        [Tooltip("레벨당 추가 첫 발 피해 증가 비율 (0.10 = +10%)")]
        [Min(0f)] public float firstShotDamageBonusPerLevel = 0.10f;

        [NonSerialized] private OutlawRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            float bonus = Mathf.Max(0f, baseFirstShotDamageBonus + firstShotDamageBonusPerLevel * levelSteps);
            runtime = OutlawRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyCowboyHat(this, bonus);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemoveCowboyHat(this);
            }
            runtime = null;
        }
    }

    /// <summary>
    /// 판초(Poncho): 무법자 재장전 중 받는 피해를 감소시킵니다(최대 50%).
    /// </summary>
    [Serializable, RelicDisplayName("무법자 재장전 중 피해 감소")]
    public sealed class OutlawPonchoRelicEffect : RelicEffectBase
    {
        [Tooltip("기본 받는 피해 감소 비율 (0.20 = 20%)")]
        [Range(0f, 0.5f)] public float baseDamageReduction = 0.20f;

        [Tooltip("레벨당 추가 받는 피해 감소 비율 (0.03 = +3%)")]
        [Min(0f)] public float damageReductionPerLevel = 0.03f;

        [Tooltip("받는 피해 감소 상한 (0.50 = 50%)")]
        [Range(0f, 0.9f)] public float maxDamageReduction = 0.50f;

        [NonSerialized] private OutlawRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            float reduction = Mathf.Clamp(
                baseDamageReduction + damageReductionPerLevel * levelSteps,
                0f,
                Mathf.Min(maxDamageReduction, OutlawRelicRuntime.MaxPonchoDamageReduction));
            runtime = OutlawRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyPoncho(this, reduction);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemovePoncho(this);
            }
            runtime = null;
        }
    }

    /// <summary>
    /// 탄띠(Bandolier): 무법자 탄창 크기를 증가시킵니다.
    /// </summary>
    [Serializable, RelicDisplayName("무법자 탄창 크기 증가")]
    public sealed class OutlawBandolierRelicEffect : RelicEffectBase
    {
        [Tooltip("레벨별 추가 탄창 크기 (인덱스 0 = 1레벨, 범위 밖은 양 끝 값으로 제한)")]
        public int[] bonusMagazineSizeByLevel = { 2, 2, 2, 3, 3, 3, 4 };

        [NonSerialized] private OutlawRelicRuntime runtime;

        public int EvaluateBonusMagazineSize(int level)
        {
            if (bonusMagazineSizeByLevel != null && bonusMagazineSizeByLevel.Length > 0)
            {
                int idx = Mathf.Clamp(level - 1, 0, bonusMagazineSizeByLevel.Length - 1);
                return Mathf.Max(0, bonusMagazineSizeByLevel[idx]);
            }
            return 2;
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = OutlawRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyBandolier(this, EvaluateBonusMagazineSize(level));
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RemoveBandolier(this);
            }
            runtime = null;
        }
    }

    /// <summary>
    /// 황야의 무법자(WildOutlaw) 세트 효과:
    /// 최고 단계 모듈만 활성화되는 세트 구조에 맞춰 각 단계가 이전 단계 효과를 누적 포함합니다.
    /// </summary>
    [Serializable, RelicDisplayName("황야의 무법자 세트 효과")]
    public sealed class WildOutlawSetBonusEffect : RelicEffectBase
    {
        [Tooltip("무법자 재장전 시간 감소 비율 (0.20 = -20%)")]
        [Range(0f, 0.9f)] public float reloadDurationReductionRatio = 0.20f;

        [Tooltip("재장전 완료 시 공격 속도 증가 비율 (0.20 = +20%)")]
        [Min(0f)] public float reloadAttackSpeedBonus = 0f;

        [Tooltip("재장전 완료 공격 속도 버프 지속 시간(초)")]
        [Min(0f)] public float reloadAttackSpeedDuration = 0f;

        [Tooltip("탄창 마지막 발 확정 치명타 여부")]
        public bool lastShotGuaranteedCrit = false;

        [Tooltip("탄창 마지막 발 추가 피해 비율 (1.0 = +100%)")]
        [Min(0f)] public float lastShotDamageBonus = 0f;

        [Tooltip("무법자 모든 탄 공격 피해 증가 비율 (0.20 = +20%)")]
        [Min(0f)] public float allShotsDamageBonus = 0f;

        [NonSerialized] private OutlawRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = OutlawRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplySetBonus(
                this,
                reloadDurationReductionRatio,
                reloadAttackSpeedBonus,
                reloadAttackSpeedDuration,
                lastShotGuaranteedCrit,
                lastShotDamageBonus,
                allShotsDamageBonus);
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
}
