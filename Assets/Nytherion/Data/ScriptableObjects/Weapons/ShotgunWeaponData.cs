using System;
using Nytherion.Core.Enums;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Weapons
{
    [Serializable]
    public struct ShotgunTierConfig
    {
        public Rarity rarity;
        public Sprite weaponSprite;
        public Sprite icon;
        public Sprite storageIcon;
        public Vector3 firePointOffset;
        [Min(0.1f)] public float rangeMultiplier;
        [Min(0.1f)] public float coneAngleMultiplier;
        public GameObject fireEffectPrefab;
        [Min(0f)] public float blastVisualLength;
    }

    [CreateAssetMenu(fileName = "NewShotgunWeaponData", menuName = "Data/Item/Shotgun Weapon")]
    public class ShotgunWeaponData : WeaponData
    {
        [Header("산탄 공격 설정")]
        [Range(5f, 90f), Tooltip("조준 방향 기준 부채꼴 판정의 절반 각도(도)입니다.")]
        public float coneHalfAngle = 28f;

        [Min(0f), Tooltip("총구 바로 앞에 밀착한 적을 각도와 무관하게 적중 처리할 근거리 반경입니다.")]
        public float closeRangeRadius = 0.6f;

        [Min(0.1f), Tooltip("원본 발사 이펙트 스프라이트(스케일 1 기준)의 화염 길이(월드 단위)입니다.")]
        public float blastVisualLength = 2.78f;

        [Min(0f), Tooltip("발사 이펙트 시작점을 조준 반대 방향(총구 안쪽)으로 당기는 거리(월드 단위)입니다.")]
        public float blastPullback = 0f;

        [Min(0f), Tooltip("피격 이펙트가 적 중심에서 무작위로 벗어나는 최대 거리입니다.")]
        public float hitEffectOffsetRadius = 0.15f;

        [Tooltip("산탄을 가로막는 장애물 레이어입니다. 0이면 벽 판정을 무시합니다.")]
        public LayerMask obstructionLayers;

        [Header("등급별 외형 및 범위 설정")]
        [Tooltip("등급별 무기 스프라이트, 아이콘, 총구 위치, 범위 배율을 정의합니다.")]
        public ShotgunTierConfig[] tierConfigs;

        [NonSerialized] private float originalRange;
        [NonSerialized] private float originalConeHalfAngle;
        [NonSerialized] private Sprite originalWeaponSprite;
        [NonSerialized] private Sprite originalIcon;
        [NonSerialized] private Vector3 originalFirePointOffset;
        [NonSerialized] private GameObject originalFireEffectPrefab;
        [NonSerialized] private float originalBlastVisualLength;
        [NonSerialized] private bool isShotgunStatsCached;

        // 등급이 이미 적용된 산탄총 인스턴스를 Instantiate로 복제해도 원본 범위·외형을 유지합니다.
        [SerializeField, HideInInspector] private bool hasAppliedShotgunRarityStats;
        [SerializeField, HideInInspector] private float appliedOriginalRange;
        [SerializeField, HideInInspector] private float appliedOriginalConeHalfAngle;
        [SerializeField, HideInInspector] private Sprite appliedShotgunOriginalWeaponSprite;
        [SerializeField, HideInInspector] private Sprite appliedShotgunOriginalIcon;
        [SerializeField, HideInInspector] private Vector3 appliedOriginalFirePointOffset;
        [SerializeField, HideInInspector] private GameObject appliedOriginalFireEffectPrefab;
        [SerializeField, HideInInspector] private float appliedOriginalBlastVisualLength;

        public float BaseRange => isShotgunStatsCached && originalRange > 0f ? originalRange : range;
        public float CurrentRangeScale => BaseRange > 0f ? range / BaseRange : 1f;

        protected override void OnEnable()
        {
            base.OnEnable();
            CacheShotgunOriginalStats();
        }

        private void CacheShotgunOriginalStats()
        {
            if (isShotgunStatsCached) return;
            if (hasAppliedShotgunRarityStats)
            {
                originalRange = appliedOriginalRange;
                originalConeHalfAngle = appliedOriginalConeHalfAngle;
                originalWeaponSprite = appliedShotgunOriginalWeaponSprite;
                originalIcon = appliedShotgunOriginalIcon;
                originalFirePointOffset = appliedOriginalFirePointOffset;
                originalFireEffectPrefab = appliedOriginalFireEffectPrefab;
                originalBlastVisualLength = appliedOriginalBlastVisualLength > 0f ? appliedOriginalBlastVisualLength : blastVisualLength;
            }
            else
            {
                originalRange = range;
                originalConeHalfAngle = coneHalfAngle;
                originalWeaponSprite = weaponSprite;
                originalIcon = icon;
                originalFirePointOffset = firePointOffset;
                originalFireEffectPrefab = fireEffectPrefab;
                originalBlastVisualLength = blastVisualLength > 0f ? blastVisualLength : 2.78f;
            }
            isShotgunStatsCached = true;
        }

        public override void ApplyRarityStats(Rarity targetRarity)
        {
            CacheShotgunOriginalStats();
            base.ApplyRarityStats(targetRarity);

            if (!hasAppliedShotgunRarityStats)
            {
                appliedOriginalRange = originalRange;
                appliedOriginalConeHalfAngle = originalConeHalfAngle;
                appliedShotgunOriginalWeaponSprite = originalWeaponSprite;
                appliedShotgunOriginalIcon = originalIcon;
                appliedOriginalFirePointOffset = originalFirePointOffset;
                appliedOriginalFireEffectPrefab = originalFireEffectPrefab;
                appliedOriginalBlastVisualLength = originalBlastVisualLength;
                hasAppliedShotgunRarityStats = true;
            }

            float rangeMultiplier = GetDefaultRangeMultiplier(rarity);
            float coneAngleMultiplier = GetDefaultConeAngleMultiplier(rarity);
            Sprite resolvedWeaponSprite = originalWeaponSprite;
            Sprite resolvedIcon = originalIcon;
            Sprite resolvedStorageIcon = storageIcon;
            Vector3 resolvedFirePointOffset = originalFirePointOffset;
            GameObject resolvedFireEffectPrefab = originalFireEffectPrefab;
            float resolvedBlastVisualLength = originalBlastVisualLength > 0f ? originalBlastVisualLength : 2.78f;

            if (TryGetTierConfig(rarity, out ShotgunTierConfig tier))
            {
                if (tier.rangeMultiplier > 0f) rangeMultiplier = tier.rangeMultiplier;
                if (tier.coneAngleMultiplier > 0f) coneAngleMultiplier = tier.coneAngleMultiplier;
                if (tier.weaponSprite != null) resolvedWeaponSprite = tier.weaponSprite;
                if (tier.icon != null) resolvedIcon = tier.icon;
                if (tier.storageIcon != null) resolvedStorageIcon = tier.storageIcon;
                if (tier.firePointOffset != Vector3.zero) resolvedFirePointOffset = tier.firePointOffset;
                if (tier.fireEffectPrefab != null) resolvedFireEffectPrefab = tier.fireEffectPrefab;
                if (tier.blastVisualLength > 0f) resolvedBlastVisualLength = tier.blastVisualLength;
            }

            range = Mathf.Max(0.1f, originalRange * rangeMultiplier);
            coneHalfAngle = Mathf.Clamp(originalConeHalfAngle * coneAngleMultiplier, 5f, 90f);
            weaponSprite = resolvedWeaponSprite;
            icon = resolvedIcon;
            storageIcon = resolvedStorageIcon;
            firePointOffset = resolvedFirePointOffset;
            fireEffectPrefab = resolvedFireEffectPrefab;
            blastVisualLength = Mathf.Max(0.1f, resolvedBlastVisualLength);
        }

        public bool TryGetTierConfig(Rarity targetRarity, out ShotgunTierConfig config)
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

        public static float GetDefaultRangeMultiplier(Rarity targetRarity)
        {
            switch (targetRarity)
            {
                case Rarity.Uncommon: return 1.20f;
                case Rarity.Rare: return 1.45f;
                case Rarity.Epic: return 1.70f;
                case Rarity.Legendary: return 2.00f;
                default: return 1.0f;
            }
        }

        public static float GetDefaultConeAngleMultiplier(Rarity targetRarity)
        {
            switch (targetRarity)
            {
                case Rarity.Uncommon: return 1.04f;
                case Rarity.Rare: return 1.08f;
                case Rarity.Epic: return 1.14f;
                case Rarity.Legendary: return 1.20f;
                default: return 1.0f;
            }
        }
    }
}
