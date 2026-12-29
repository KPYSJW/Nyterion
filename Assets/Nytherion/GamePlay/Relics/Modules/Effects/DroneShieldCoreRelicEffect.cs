using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 보호막 발생기(DroneShieldCore): 최대 체력 비례 전용 실드를 주기적으로 생성합니다.
    /// 발키리 장착 시 흡수량 증가·재생 대기 단축 및 드론 몸체 글로우 연출이 활성화됩니다.
    /// </summary>
    [Serializable, RelicDisplayName("드론 보호막 발생기")]
    public sealed class DroneShieldCoreRelicEffect : RelicEffectBase
    {
        public GameObject shieldVfxPrefab;

        [Tooltip("최대 체력 대비 기본 흡수량 비율 (0.15 = 15%)")]
        [Range(0.01f, 1f)] public float maxHealthShieldRatio = 0.15f;
        [Tooltip("레벨당 추가 흡수량 비율 (0.02 = +2%p)")]
        [Range(0f, 0.25f)] public float maxHealthShieldRatioPerLevel = 0.02f;

        [Tooltip("발키리 장착 시 흡수량 배율 (1.5 = +50%)")]
        [Min(1f)] public float mountedCapacityMultiplier = 1.5f;
        [Tooltip("(미사용: 발키리 장착 시에만 작동) 이전 비장착 재생성 대기 시간 호환 필드")]
        [Min(0.5f)] public float baseRegenDelay = 10f;
        [Tooltip("발키리 장착 시 재생성 대기 시간(초)")]
        [Min(0.5f)] public float mountedRegenDelay = 7f;

        [Header("HUD 및 피격 반응")]
        [Tooltip("체력바 위에 겹쳐 표시할 전용 보호막 바 스프라이트")]
        public Sprite shieldBarSprite;
        [Tooltip("보호막이 피해를 흡수할 때 표면에 재생할 피격 이펙트 프리팹")]
        public BubbleShieldHitEffect hitEffectPrefab;
        [Tooltip("보호막이 피해를 흡수할 때 재생할 타격 효과음")]
        public AudioClip hitSound;
        [Tooltip("보호막 타격 효과음 볼륨")]
        [Range(0f, 1f)] public float hitSoundVolume = 0.46f;
        [Tooltip("기본 보호막 스프라이트(128x128, 실제 지름 56px)의 테두리 반경 비율")]
        [Range(0.05f, 0.5f)] public float hitSurfaceRadius = 0.21875f;
        [Tooltip("추진기 강화 보호막 스프라이트(128x128, 실제 지름 68px)의 테두리 반경 비율")]
        [Range(0.05f, 0.5f)] public float boostHitSurfaceRadius = 0.265625f;
        [Tooltip("보호막 피격 이펙트 크기 배율")]
        [Min(0.1f)] public float hitEffectScale = 1.5f;

        [NonSerialized] private ValkyrieRelicRuntime runtime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            int levelSteps = Mathf.Max(0, level - 1);
            runtime = ValkyrieRelicRuntime.GetOrCreate(playerManager);
            runtime.ApplyShieldCore(
                this,
                shieldVfxPrefab,
                maxHealthShieldRatio + maxHealthShieldRatioPerLevel * levelSteps,
                mountedCapacityMultiplier,
                baseRegenDelay,
                mountedRegenDelay,
                shieldBarSprite,
                hitEffectPrefab,
                hitSound,
                hitSoundVolume,
                hitSurfaceRadius,
                boostHitSurfaceRadius,
                hitEffectScale);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveShieldCore(this);
            }
            runtime = null;
        }
    }
}
