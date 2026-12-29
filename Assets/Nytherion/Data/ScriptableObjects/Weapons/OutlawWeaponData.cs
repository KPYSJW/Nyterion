using System;
using Nytherion.Core.Enums;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Weapons
{
    [Serializable]
    public struct OutlawTierConfig
    {
        public Rarity rarity;
        public Sprite[] reloadFrames;
        public Vector3 firePointOffset;
        public GameObject fireEffectPrefab;
        public GameObject hitEffectPrefab;
        public Sprite ammoFullSprite;
        public Sprite ammoEmptySprite;
        public Sprite[] ammoSpendFrames;
        public Sprite[] ammoLoadFrames;
        public Sprite[] ammoShineFrames;
    }

    [CreateAssetMenu(fileName = "NewOutlawWeaponData", menuName = "Data/Item/Outlaw Weapon")]
    public class OutlawWeaponData : WeaponData
    {
        private static readonly float[] DefaultReloadFrameWeights =
        {
            0.05f, 0.05f, 0.07f, 0.08f, 0.08f, 0.08f,
            0.09f, 0.06f, 0.07f,
            0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f,
            0.06f, 0.08f
        };

        [Header("탄창 및 장전 설정")]
        [Min(1), Tooltip("한 탄창에 들어가는 최대 탄 수입니다.")]
        public int magazineSize = 6;

        [Min(0.05f), Tooltip("장전에 걸리는 전체 시간(초)입니다. 변경 시 장전 프레임 간격이 비율에 맞춰 함께 조정됩니다.")]
        public float reloadDuration = 1.1f;

        [Min(0f), Tooltip("잔탄이 남아 있을 때 공격하지 않으면 자동 장전을 시작하기까지의 대기 시간(초)입니다.")]
        public float idleReloadDelay = 1.5f;

        [Min(0f), Tooltip("탄이 0발이 된 뒤 자동 장전을 시작하기까지의 지연 시간(초)입니다.")]
        public float emptyReloadDelay = 0.2f;

        [Header("손 축 조준 설정")]
        [Tooltip("오른쪽 조준 기준 플레이어 원점 대비 손 위치 오프셋입니다.")]
        public Vector2 handPivotOffset = new Vector2(0.26f, -0.10f);

        [Min(0f), Tooltip("정면 위/아래 조준 시 좌우 반전 떨림을 방지하는 X축 이력 폭입니다.")]
        public float handPivotFacingHysteresis = 0.08f;

        [Min(0f), Tooltip("마우스가 손에 너무 가까울 때 현재 조준 각도를 유지하는 반경입니다.")]
        public float handPivotDeadZoneRadius = 0.15f;

        [Header("등급별 장전 모션 및 총구 위치")]
        [Tooltip("등급별 18프레임 장전 스프라이트와 무기 로컬 기준 총구 위치입니다.")]
        public OutlawTierConfig[] tierConfigs;

        [Tooltip("장전 18프레임의 기준 시간 비율입니다.")]
        public float[] reloadFrameWeights =
        {
            0.05f, 0.05f, 0.07f, 0.08f, 0.08f, 0.08f,
            0.09f, 0.06f, 0.07f,
            0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f,
            0.06f, 0.08f
        };

        [Header("장전 바 및 탄약 HUD 프리팹")]
        [Tooltip("플레이어 머리 위에 표시되는 월드 장전 바 프리팹입니다.")]
        public GameObject reloadBarPrefab;

        [Tooltip("화면 오른쪽 아래에 표시되는 탄약 HUD 프리팹입니다.")]
        public GameObject ammoHudPrefab;

        [Header("속성탄 외형 데이터")]
        [Tooltip("속성별·등급별 투사체, 발사·피격 이펙트, 탄약 HUD 그림 데이터입니다. 비어 있으면 기본 등급 외형을 사용합니다.")]
        public OutlawElementVisualData elementVisuals;

        [NonSerialized] private Vector3 originalFirePointOffset;
        [NonSerialized] private GameObject originalFireEffectPrefab;
        [NonSerialized] private GameObject originalHitEffectPrefab;
        [NonSerialized] private bool isOutlawStatsCached;

        // 등급이 이미 적용된 무법자 인스턴스를 Instantiate로 복제해도 원본 총구·이펙트 참조를 유지합니다.
        [SerializeField, HideInInspector] private bool hasAppliedOutlawRarityStats;
        [SerializeField, HideInInspector] private Vector3 appliedOriginalFirePointOffset;
        [SerializeField, HideInInspector] private GameObject appliedOriginalFireEffectPrefab;
        [SerializeField, HideInInspector] private GameObject appliedOriginalHitEffectPrefab;

        protected override void OnEnable()
        {
            base.OnEnable();
            CacheOutlawOriginalStats();
        }

        private void CacheOutlawOriginalStats()
        {
            if (isOutlawStatsCached) return;
            if (hasAppliedOutlawRarityStats)
            {
                originalFirePointOffset = appliedOriginalFirePointOffset;
                originalFireEffectPrefab = appliedOriginalFireEffectPrefab;
                originalHitEffectPrefab = appliedOriginalHitEffectPrefab;
            }
            else
            {
                originalFirePointOffset = firePointOffset;
                originalFireEffectPrefab = fireEffectPrefab;
                originalHitEffectPrefab = hitEffectPrefab;
            }
            isOutlawStatsCached = true;
        }

        public override void ApplyRarityStats(Rarity targetRarity)
        {
            CacheOutlawOriginalStats();
            base.ApplyRarityStats(targetRarity);

            if (!hasAppliedOutlawRarityStats)
            {
                appliedOriginalFirePointOffset = originalFirePointOffset;
                appliedOriginalFireEffectPrefab = originalFireEffectPrefab;
                appliedOriginalHitEffectPrefab = originalHitEffectPrefab;
                hasAppliedOutlawRarityStats = true;
            }

            Vector3 resolvedFirePointOffset = originalFirePointOffset;
            GameObject resolvedFireEffectPrefab = originalFireEffectPrefab;
            GameObject resolvedHitEffectPrefab = originalHitEffectPrefab;

            if (TryGetTierConfig(rarity, out OutlawTierConfig tier))
            {
                if (tier.firePointOffset != Vector3.zero) resolvedFirePointOffset = tier.firePointOffset;
                if (tier.fireEffectPrefab != null) resolvedFireEffectPrefab = tier.fireEffectPrefab;
                if (tier.hitEffectPrefab != null) resolvedHitEffectPrefab = tier.hitEffectPrefab;
            }

            firePointOffset = resolvedFirePointOffset;
            fireEffectPrefab = resolvedFireEffectPrefab;
            hitEffectPrefab = resolvedHitEffectPrefab;
        }

        public override GameObject GetRarityProjectileHitEffect()
        {
            if (TryGetTierConfig(rarity, out OutlawTierConfig tier) && tier.hitEffectPrefab != null)
            {
                return tier.hitEffectPrefab;
            }

            return null;
        }

        public bool TryGetTierConfig(Rarity targetRarity, out OutlawTierConfig config)
        {
            if (tierConfigs != null)
            {
                for (int i = 0; i < tierConfigs.Length; i++)
                {
                    if (tierConfigs[i].rarity == targetRarity)
                    {
                        config = tierConfigs[i];
                        return true;
                    }
                }
            }

            config = default;
            return false;
        }

        public Sprite[] GetReloadFrames(Rarity targetRarity)
        {
            if (TryGetTierConfig(targetRarity, out OutlawTierConfig config) &&
                config.reloadFrames != null && config.reloadFrames.Length > 0)
            {
                return config.reloadFrames;
            }

            if (TryGetTierConfig(Rarity.Common, out OutlawTierConfig commonConfig) &&
                commonConfig.reloadFrames != null && commonConfig.reloadFrames.Length > 0)
            {
                return commonConfig.reloadFrames;
            }

            if (tierConfigs != null)
            {
                for (int i = 0; i < tierConfigs.Length; i++)
                {
                    if (tierConfigs[i].reloadFrames != null && tierConfigs[i].reloadFrames.Length > 0)
                    {
                        return tierConfigs[i].reloadFrames;
                    }
                }
            }

            return Array.Empty<Sprite>();
        }

        /// <summary>
        /// 장전 진행률(0~1)에 대응하는 프레임 인덱스를 기준 시간 비율에 따라 계산합니다.
        /// </summary>
        public int EvaluateReloadFrameIndex(float normalizedProgress, int frameCount)
        {
            if (frameCount <= 1) return 0;

            float clamped = Mathf.Clamp01(normalizedProgress);
            float[] weights = reloadFrameWeights != null && reloadFrameWeights.Length >= frameCount
                ? reloadFrameWeights
                : DefaultReloadFrameWeights;

            if (weights == null || weights.Length < frameCount)
            {
                return Mathf.Clamp(Mathf.FloorToInt(clamped * frameCount), 0, frameCount - 1);
            }

            float totalWeight = 0f;
            for (int i = 0; i < frameCount; i++)
            {
                totalWeight += Mathf.Max(0.0001f, weights[i]);
            }

            float target = clamped * totalWeight;
            float accumulated = 0f;
            for (int i = 0; i < frameCount - 1; i++)
            {
                accumulated += Mathf.Max(0.0001f, weights[i]);
                if (target < accumulated)
                {
                    return i;
                }
            }

            return frameCount - 1;
        }
    }
}
