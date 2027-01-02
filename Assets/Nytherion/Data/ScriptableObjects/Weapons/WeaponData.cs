using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.GamePlay.Combat;
using UnityEngine;
using Nytherion.Core.Enums;
using UnityEngine.Serialization;

 public enum WeaponType
        {
            Ranged,
            Melee
        };

namespace Nytherion.Data.ScriptableObjects.Weapons
{
    [System.Serializable]
    public struct WeaponTierVisual
    {
        public Rarity rarity;
        public Sprite weaponSprite;
        public Sprite icon;
        public Sprite storageIcon;
    }

    public enum StaffMotionType
    {
        Recoil = 0,
        HeavyRecoil = 1,
        Float = 2,
        Shock = 3
    }

    [CreateAssetMenu(fileName = "NewWeaponData", menuName = "Data/Item/Weapon")]

    
    public class WeaponData : EquipmentData
    {
        public string weaponName => itemName;

        [Tooltip("인벤토리 외 슬롯과 툴팁의 대각선 배치입니다. 드래그 아이콘은 출발 슬롯의 표시를 따릅니다.")]
        public bool useDiagonalIcon = true;

        [Tooltip("대각선 배치의 -45도에 더할 각도입니다. 5를 입력하면 -40도로 표시합니다. 기본 배치에는 적용되지 않습니다.")]
        public float iconRotationOffset;

        [Min(0.1f)]
        [Tooltip("장착·상점 등 인벤토리 외 슬롯과 툴팁의 아이콘 크기 배율입니다. 드래그 아이콘은 출발 슬롯의 표시를 따릅니다.")]
        public float iconSlotScale = 1.5f;

        [Min(0.1f)]
        [Tooltip("장착·보관함에서 1 이상은 투명 여백을 제외한 그림을 슬롯 안쪽에 맞춥니다. 1 미만은 기존 정수 픽셀 배율로 축소합니다.")]
        public float inventoryIconScale = 1f;

        [Min(0.1f)]
        [Tooltip("기존 인벤토리 아이콘 크기에 곱하는 미세 조절 배율입니다. 0.9는 10% 축소하며 슬롯 안쪽 크기까지만 확대합니다.")]
        public float inventoryIconSizeMultiplier = 1f;

        [Min(0f)]
        [Tooltip("인벤토리 본 화면 보관 칸의 고정 배율입니다. 0은 공통 규칙, 1은 원본 크기 그대로 표시합니다. 0보다 크면 장착 칸에서도 5배 대신 4배로 표시합니다.")]
        public float windowIconPixelScale;

        [Min(0f)]
        [Tooltip("보관 칸·툴팁·끌기 아이콘의 고정 배율 예외입니다. 0은 공통 규칙(및 windowIconPixelScale)을 따릅니다. 장착 칸 배율에는 영향을 주지 않습니다.")]
        public float storageIconPixelScale;

        [Tooltip("켜면 보관 칸·툴팁·끌기 아이콘 배율에 (1 + Clamp(92 / 긴 쪽, 1.4, 2.0)) / 2 규칙을 등급별로 적용합니다. 장착 칸 배율에는 영향을 주지 않습니다.")]
        public bool useMidpointStorageIconScale;

        [Header("Weapon Settings")]
        public float damage;
        public float range;
        public float cooldown;
        public WeaponType weaponType;
        [Tooltip("이 무기가 등장할 수 있는 최소 등급입니다. 기본값(Common)은 기존 동작과 같습니다.")]
        public Rarity minimumRarity = Rarity.Common;

        [Tooltip("제외된 무기는 상점, 가챠, 장착, 디버그 지급 및 저장 데이터 복원에서 제외합니다.")]
        public bool isDisabled;

        /// <summary>
        /// 제외된 무기와 근거리 무기 구현이 다시 활성화될 때까지 런타임 등장 후보에서 제외합니다.
        /// 에셋과 저장 ID는 유지해 기존 참조가 손상되지 않도록 합니다.
        /// </summary>
        public bool IsRuntimeAvailable => !isDisabled && weaponType != WeaponType.Melee;

        /// <summary>지정 등급이 이 무기의 최소 등장 등급 이상인지 여부를 반환합니다.</summary>
        public bool SupportsRarity(Rarity targetRarity) => targetRarity >= minimumRarity;

        /// <summary>지정 등급을 이 무기의 최소 등장 등급 이상으로 보정합니다.</summary>
        public Rarity ClampRarity(Rarity targetRarity) =>
            targetRarity < minimumRarity ? minimumRarity : targetRarity;

        [Header("Visual Settings")]
        public Sprite weaponSprite;
        [Tooltip("보관함·분해·툴팁·끌기 전용 무기 아이콘입니다. 비어 있으면 기본 아이콘을 사용합니다.")]
        public Sprite storageIcon;
        [Tooltip("등급별 무기 이미지입니다. Common부터 Legendary 순서이며, 비어 있는 등급은 기본 이미지를 사용합니다.")]
        public Sprite[] rarityWeaponSprites;
        [Tooltip("등급별 아이콘입니다. Common부터 Legendary 순서이며, 비어 있는 등급은 기본 아이콘을 사용합니다.")]
        public Sprite[] rarityIcons;
        [Tooltip("등급별 보관함 전용 아이콘입니다. Common부터 Legendary 순서이며, 비어 있는 등급은 기본 보관함 아이콘을 사용합니다.")]
        public Sprite[] rarityStorageIcons;
        [Tooltip("등급별 무기 스프라이트와 아이콘입니다. 해당 등급 항목이 있으면 등급 적용 시 외형과 아이콘을 교체합니다.")]
        public WeaponTierVisual[] tierVisuals;

        /// <summary>보관함·분해·툴팁·끌기 아이콘에 사용할 스프라이트입니다. 비어 있으면 기본 아이콘을 반환합니다.</summary>
        public Sprite StorageIcon => storageIcon != null ? storageIcon : icon;
        public Vector3 firePointOffset;
        [Tooltip("무기 이미지의 자체 회전 오프셋 (기본 이미지가 45도 상단을 향하면 -45)")]
        public float spriteRotationOffset = 0f;
        [Tooltip("무기 장착 위치 오프셋 (손잡이 위치 조절용)")]
        public Vector3 visualPositionOffset = Vector3.zero;
        [Min(0.01f)]
        [Tooltip("무기 외형의 균일 크기 배율")]
        public float visualScale = 1f;
        [Tooltip("플레이어 SpriteRenderer의 Sorting Order에 더할 무기 표시 순서 오프셋")]
        public int sortingOrderOffset = -1;
        [Tooltip("범용 원거리 무기의 착용 위치와 각도를 고정하고 캐릭터 방향에 따라 좌우 반전합니다.")]
        public bool useFixedFacingPose;

        [Header("Staff Recoil Settings")]
        [Tooltip("발사 시 Frenzy와 동일한 무기 반동을 적용합니다.")]
        public bool useStaffRecoil;

        [Tooltip("지팡이 발사 모션 종류입니다. useStaffRecoil이 켜져 있을 때만 적용됩니다.")]
        public StaffMotionType staffMotionType = StaffMotionType.Recoil;

        [Min(0f)]
        [Tooltip("새 모션(HeavyRecoil, Float, Shock)의 이동·회전량 배율입니다.")]
        public float staffMotionStrength = 1f;

        [Min(0f)]
        [Tooltip("새 모션의 지속 시간(초)입니다. 0이면 모션별 기본 시간을 사용합니다.")]
        public float staffMotionDuration = 0f;

        [Tooltip("무기 자체에 부착할 이펙트 프리팹 (예: 스태프의 파티클 시스템 등)")]
        public GameObject weaponEffectPrefab;

        [Tooltip("발사 시 재생할 이펙트 프리팹입니다. 무기 데이터 Inspector의 '발사 이미지 설정'에서 스프라이트 이미지로 생성·연결할 수 있습니다.")]
        public GameObject fireEffectPrefab;

        [Tooltip("차징 공격 전용 발사 이펙트입니다. 비어 있으면 일반 발사 이펙트를 사용합니다.")]
        public GameObject chargedFireEffectPrefab;

        [Tooltip("등급별 일반 발사 이펙트 프리팹입니다. Common부터 Legendary 순서이며, 비어 있으면 기본 발사 이펙트를 사용합니다.")]
        public GameObject[] rarityFireEffectPrefabs;

        [Tooltip("등급별 차징 발사 이펙트 프리팹입니다. Common부터 Legendary 순서이며, 비어 있으면 차징 기본 이펙트나 일반 발사 이펙트를 사용합니다.")]
        public GameObject[] rarityChargedFireEffectPrefabs;

        [Tooltip("차징(충전) 중 지속적으로 발생할 이펙트 프리팹 (예: 차징 기 축적 이펙트 등)")]
        public GameObject chargeEffectPrefab;

        [Tooltip("차징 이펙트의 초당 Z축 회전 각도 (0: 회전 없음, 음수: 반대 방향)")]
        public float chargeEffectRotationSpeed = 0f;

        [Header("발사 효과음")]
        [Tooltip("실제 발사 시 재생할 짧은 2D 효과음입니다.")]
        public AudioClip fireSound;
        [Tooltip("다중 발사 효과음 후보입니다. 2개 이상 지정하면 직전 재생 음을 제외하고 무작위로 선택합니다. 비어 있으면 fireSound를 사용합니다.")]
        public AudioClip[] fireSoundVariants;
        [Range(0f, 1f), Tooltip("사용자 효과음 볼륨에 곱할 무기별 음량입니다.")]
        public float fireSoundVolume = 0.65f;

        [Header("Animation Settings")]
        [Tooltip("무기 전용 애니메이터 컨트롤러 (Idle, Fire 애니메이션 연동용)")]
        public RuntimeAnimatorController animatorController;

        [Header("Projectile Settings")]
        public GameObject projectilePrefab;
        [Tooltip("차징 공격에 사용할 전용 투사체입니다. 비어 있으면 기본 투사체를 사용합니다.")]
        public GameObject chargedProjectilePrefab;
        [Tooltip("발사된 투사체마다 순환할 애니메이터입니다. 비어 있으면 프리팹의 애니메이션을 사용합니다.")]
        public RuntimeAnimatorController[] projectileAnimationVariants;
        [Tooltip("등급별 순환 투사체 외형입니다. Common부터 Legendary 순서로 등급마다 projectileAnimationVariants 길이만큼 평탄 배치하며, 비어 있으면 기본 순환 외형을 사용합니다.")]
        public RuntimeAnimatorController[] rarityProjectileAnimationVariants;
        [Tooltip("등급별 일반 투사체 외형입니다. Common부터 Legendary 순서이며, 비어 있으면 프리팹 외형을 사용합니다. 프리팹에 ProjectileRarityVisual이 필요합니다.")]
        public RuntimeAnimatorController[] rarityProjectileAnimators;
        [Tooltip("등급별 차징 투사체 외형입니다. Common부터 Legendary 순서이며, 비어 있으면 프리팹 외형을 사용합니다. 프리팹에 ProjectileRarityVisual이 필요합니다.")]
        public RuntimeAnimatorController[] rarityChargedProjectileAnimators;
        [Tooltip("투사체 이미지와 같은 순서로 연결할 시작 이펙트입니다. 원형 발사 시 이펙트를 한 번 재생한 뒤 대응하는 탄을 발사합니다.")]
        public GameObject[] projectileStartEffectVariants;
        public float projectileSpeed = 10f;
        [Tooltip("투사체 이미지의 자체 회전 오프셋 (기본 이미지가 왼쪽을 향하면 180)")]
        public float projectileRotationOffset = 0f;
        public ExtraProjectileMode extraProjectileMode = ExtraProjectileMode.Spread;
        public float maxChargeTime = 1.0f;
        [Min(1f), Tooltip("지원 무기의 최대 차징 공격 범위 배율입니다. 단절의 충전 비율에 따라 적용됩니다.")]
        public float fullChargeRangeMultiplier = 1f;
        [Min(1), Tooltip("최대 차징 시 추가 투사체를 포함한 전체 발사 수에 곱할 배율입니다.")]
        public int fullChargeProjectileCountMultiplier = 1;
        [Min(0f), Tooltip("최대 차징 원형 발사에서 다음 탄의 시작 연출을 생성할 간격입니다. 0이면 동시에 생성합니다.")]
        public float fullChargeProjectileInterval;
        [Min(0f), Tooltip("최대 차징 탄의 짧은 준비 연출 시간입니다. 0이면 원본 애니메이션 속도를 사용합니다.")]
        public float fullChargePreparationTime;
        [Tooltip("이 무기가 발사하는 투사체는 유도 유물이 없어도 기본 유도를 사용합니다.")]
        public bool hasHomingProjectiles;
        [Header("플레이어 주변 원형 발사")]
        [Tooltip("플레이어 주변 원의 서로 다른 지점을 무작위로 골라 투사체를 발사합니다.")]
        public bool usePlayerCircleSpawn;
        [Min(0.01f), Tooltip("플레이어 중심에서 발사 지점까지의 월드 거리")]
        public float playerCircleSpawnRadius = 0.65f;
        [Min(1), Tooltip("원 위에 균등하게 배치할 지점 수. 투사체가 더 많으면 해당 공격의 지점 수를 늘립니다.")]
        public int playerCircleSpawnPointCount = 12;
        [Header("유도 마법탄")]
        [Tooltip("목표 방향 기준으로 유도탄의 발사 각도를 배치합니다. 발사 수는 기본 발사 수와 투사체 증가 효과를 따릅니다.")]
        public bool useHomingLaunchAngles;
        [Tooltip("추가 탄이 생길 때 중앙부터 넓혀 사용할 각도 배치입니다. 기본 1발은 항상 0도로 출발합니다.")]
        public float[] homingLaunchAngles = { 30f, 15f, 0f, -15f, -30f };
        [Min(0f), Tooltip("초당 최대 회전 각도")]
        public float homingTurnSpeed = 180f;
        [Tooltip("유도 중에도 발사 속도를 유지하고 근거리에서는 회전 속도를 보정합니다.")]
        public bool useConstantHomingSpeed;
        [Min(0f), Tooltip("발사 시 살아 있는 적을 선택할 탐색 반경")]
        public float homingSearchRadius = 10f;
        [Min(0f), Tooltip("초기 방향을 유지한 뒤 유도를 시작할 시간")]
        public float homingLaunchDuration = 0.15f;
        [Min(0.01f), Tooltip("유도 마법탄의 수명(초)")]
        public float homingLifetime = 4f;
        [Tooltip("차징 판정이 시작되기까지 누르고 있어야 하는 최소 시간(초)")]
        public float chargeThresholdTime = 0.15f;
        [Tooltip("이 무기가 차징 무기로 활성화되기 위해 필요한 유물 ID (비어 있으면 항상 차징 가능)")]
        public string requiredRelicId = "";
        [Tooltip("적 충돌 시 발생할 피격 이펙트 프리팹 (예: 독 속성 이펙트 등)")]
        public GameObject hitEffectPrefab;
        
        [Header("Prefab Settings")]
        public WeaponBase weaponPrefab;
        
        [Header("Archive System")]
        [Tooltip("이 무기의 투사체가 랜덤 아카이브 무기의 풀에 포함될지 여부")]
        public bool isArchivable = true;

        [Tooltip("무기별 등급 공격 간격 배율(Common~Legendary 5개). 5개가 모두 0보다 클 때만 적용하며, 비어 있으면 공용 등급 간격 배율을 사용합니다.")]
        public float[] rarityCooldownMultipliers;

        [System.NonSerialized] private float originalDamage;
        [System.NonSerialized] private float originalCooldown;
        [System.NonSerialized] private int originalBaseValue;
        [System.NonSerialized] private Sprite originalWeaponSprite;
        [System.NonSerialized] private Sprite originalIcon;
        [System.NonSerialized] private Sprite originalStorageIcon;
        [System.NonSerialized] private bool isStatsCached = false;

        // 등급이 이미 적용된 런타임 인스턴스를 Instantiate로 복제해도 원본 수치를 유지합니다.
        [SerializeField, HideInInspector] private bool hasAppliedRarityStats;
        [SerializeField, HideInInspector] private float appliedOriginalDamage;
        [SerializeField, HideInInspector] private float appliedOriginalCooldown;
        [SerializeField, HideInInspector] private int appliedOriginalBaseValue;
        [SerializeField, HideInInspector] private Sprite appliedOriginalWeaponSprite;
        [SerializeField, HideInInspector] private Sprite appliedOriginalIcon;
        [SerializeField, HideInInspector] private Sprite appliedOriginalStorageIcon;

        public bool HasAppliedRarityStats => hasAppliedRarityStats;

        protected override void OnEnable()
        {
            base.OnEnable();
            CacheOriginalStats();
        }

        private void CacheOriginalStats()
        {
            if (isStatsCached) return;
            if (hasAppliedRarityStats)
            {
                originalDamage = appliedOriginalDamage;
                originalCooldown = appliedOriginalCooldown;
                originalBaseValue = appliedOriginalBaseValue;
                originalWeaponSprite = appliedOriginalWeaponSprite;
                originalIcon = appliedOriginalIcon;
                originalStorageIcon = appliedOriginalStorageIcon;
            }
            else
            {
                originalDamage = damage;
                originalCooldown = cooldown;
                originalBaseValue = baseValue;
                originalWeaponSprite = weaponSprite;
                originalIcon = icon;
                originalStorageIcon = storageIcon;
            }
            isStatsCached = true;
        }

        /// <summary>등급별 공용 피해 배율을 반환합니다.</summary>
        public static float GetDamageMultiplier(Rarity targetRarity)
        {
            switch (targetRarity)
            {
                case Rarity.Uncommon: return 1.2f;
                case Rarity.Rare: return 1.5f;
                case Rarity.Epic: return 1.95f;
                case Rarity.Legendary: return 2.5f;
                default: return 1.0f;
            }
        }

        /// <summary>등급별 공용 공격 간격 배율을 반환합니다.</summary>
        public static float GetCooldownMultiplier(Rarity targetRarity)
        {
            switch (targetRarity)
            {
                case Rarity.Uncommon: return 1.10f;
                case Rarity.Rare: return 1.07f;
                case Rarity.Epic: return 1.02f;
                case Rarity.Legendary: return 0.98f;
                default: return 1.15f;
            }
        }

        /// <summary>무기별 등급 공격 간격 배율 5개가 모두 0보다 크게 지정돼 있는지 반환합니다.</summary>
        public bool HasCustomRarityCooldownMultipliers()
        {
            if (rarityCooldownMultipliers == null || rarityCooldownMultipliers.Length != 5)
            {
                return false;
            }

            for (int i = 0; i < 5; i++)
            {
                if (rarityCooldownMultipliers[i] <= 0f)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>이 무기에 적용할 등급별 공격 간격 배율을 반환합니다. 개별 배율이 유효하면 우선 사용하고, 아니면 공용 배율을 사용합니다.</summary>
        public float ResolveCooldownMultiplier(Rarity targetRarity)
        {
            if (HasCustomRarityCooldownMultipliers())
            {
                int index = (int)targetRarity;
                if (index >= 0 && index < rarityCooldownMultipliers.Length)
                {
                    return rarityCooldownMultipliers[index];
                }
            }

            return GetCooldownMultiplier(targetRarity);
        }

        public bool TryGetTierVisual(Rarity targetRarity, out WeaponTierVisual visual)
        {
            if (tierVisuals != null)
            {
                for (int i = 0; i < tierVisuals.Length; i++)
                {
                    if (tierVisuals[i].rarity == targetRarity)
                    {
                        visual = tierVisuals[i];
                        return true;
                    }
                }
            }

            visual = default;
            return false;
        }

        /// <summary>현재 등급의 투사체 외형을 반환합니다. 지정하지 않은 무기나 등급은 null입니다.</summary>
        public RuntimeAnimatorController GetRarityProjectileAnimator(bool charged)
        {
            RuntimeAnimatorController[] animators = charged ? rarityChargedProjectileAnimators : rarityProjectileAnimators;
            int index = (int)rarity;
            return animators != null && index >= 0 && index < animators.Length ? animators[index] : null;
        }

        /// <summary>현재 등급과 공격 종류에 맞는 발사 이펙트 프리팹을 반환합니다. 지정 항목이 비어 있으면 기본 프리팹으로 대체합니다.</summary>
        public GameObject GetFireEffectPrefab(bool charged)
        {
            int index = (int)rarity;
            if (charged)
            {
                if (rarityChargedFireEffectPrefabs != null && index >= 0 && index < rarityChargedFireEffectPrefabs.Length &&
                    rarityChargedFireEffectPrefabs[index] != null)
                {
                    return rarityChargedFireEffectPrefabs[index];
                }

                if (chargedFireEffectPrefab != null)
                {
                    return chargedFireEffectPrefab;
                }
            }

            if (rarityFireEffectPrefabs != null && index >= 0 && index < rarityFireEffectPrefabs.Length &&
                rarityFireEffectPrefabs[index] != null)
            {
                return rarityFireEffectPrefabs[index];
            }

            return fireEffectPrefab;
        }

        /// <summary>현재 등급의 투사체 피격 이펙트를 반환합니다. 지정하지 않은 무기나 등급은 null입니다.</summary>
        public virtual GameObject GetRarityProjectileHitEffect() => null;

        /// <summary>현재 등급과 순환 인덱스에 맞는 투사체 애니메이터를 반환합니다. 등급별 항목이 없거나 null이면 기본 순환 외형으로 대체합니다.</summary>
        public RuntimeAnimatorController GetProjectileAnimationVariant(int index)
        {
            if (projectileAnimationVariants == null || projectileAnimationVariants.Length == 0 || index < 0)
            {
                return null;
            }

            int variantCount = projectileAnimationVariants.Length;
            int colorIndex = index % variantCount;
            if (rarityProjectileAnimationVariants != null && rarityProjectileAnimationVariants.Length > 0)
            {
                int rarityIndex = (int)rarity;
                if (rarityIndex >= 0)
                {
                    int flatIndex = rarityIndex * variantCount + colorIndex;
                    if (flatIndex >= 0 && flatIndex < rarityProjectileAnimationVariants.Length &&
                        rarityProjectileAnimationVariants[flatIndex] != null)
                    {
                        return rarityProjectileAnimationVariants[flatIndex];
                    }
                }
            }

            return projectileAnimationVariants[colorIndex];
        }

        public override void ApplyRarityStats(Rarity targetRarity)
        {
            targetRarity = ClampRarity(targetRarity);
            base.ApplyRarityStats(targetRarity);
            CacheOriginalStats();

            if (!hasAppliedRarityStats)
            {
                appliedOriginalDamage = originalDamage;
                appliedOriginalCooldown = originalCooldown;
                appliedOriginalBaseValue = originalBaseValue;
                appliedOriginalWeaponSprite = originalWeaponSprite;
                appliedOriginalIcon = originalIcon;
                appliedOriginalStorageIcon = originalStorageIcon;
                hasAppliedRarityStats = true;
            }

            float damageMultiplier = GetDamageMultiplier(targetRarity);
            float cooldownMultiplier = ResolveCooldownMultiplier(targetRarity);

            int minPrice = 140;
            int maxPrice = 160;

            switch (targetRarity)
            {
                case Rarity.Common:
                    minPrice = 140;
                    maxPrice = 160;
                    break;
                case Rarity.Uncommon:
                    minPrice = 260;
                    maxPrice = 300;
                    break;
                case Rarity.Rare:
                    minPrice = 480;
                    maxPrice = 560;
                    break;
                case Rarity.Epic:
                    minPrice = 900;
                    maxPrice = 1050;
                    break;
                case Rarity.Legendary:
                    minPrice = 1600;
                    maxPrice = 1850;
                    break;
            }

            damage = originalDamage * damageMultiplier;
            cooldown = originalCooldown * cooldownMultiplier;

            Sprite resolvedWeaponSprite = GetRaritySprite(rarityWeaponSprites, targetRarity, originalWeaponSprite);
            Sprite resolvedIcon = GetRaritySprite(rarityIcons, targetRarity, originalIcon);
            Sprite resolvedStorageIcon = GetRaritySprite(rarityStorageIcons, targetRarity, originalStorageIcon);
            if (TryGetTierVisual(targetRarity, out WeaponTierVisual tierVisual))
            {
                if (tierVisual.weaponSprite != null) resolvedWeaponSprite = tierVisual.weaponSprite;
                if (tierVisual.icon != null) resolvedIcon = tierVisual.icon;
                if (tierVisual.storageIcon != null) resolvedStorageIcon = tierVisual.storageIcon;
            }

            weaponSprite = resolvedWeaponSprite;
            icon = resolvedIcon;
            storageIcon = resolvedStorageIcon;

            int rawPrice = UnityEngine.Random.Range(minPrice, maxPrice + 1);
            baseValue = Mathf.RoundToInt(rawPrice / 10f) * 10;
        }

        private static Sprite GetRaritySprite(Sprite[] sprites, Rarity targetRarity, Sprite fallback)
        {
            int index = (int)targetRarity;
            return sprites != null && index >= 0 && index < sprites.Length && sprites[index] != null
                ? sprites[index]
                : fallback;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            equipmentType = EquipmentType.Weapon;
        }
#endif
    }
}
