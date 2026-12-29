using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Gameplay.Relics.Modules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nytherion.GamePlay.Combat
{
    public enum RideDroneFacing
    {
        DownRight = 0,
        Right = 1,
        UpRight = 2,
        Down = 3,
        Up = 4
    }

    /// <summary>
    /// 플레이어가 조종석형 드론에 탑승해 양옆 총을 번갈아 쏘는 전설 원거리 무기입니다.
    /// </summary>
    [DefaultExecutionOrder(-90)] // PlayerEightDirectionSprite(-100) 직후에 같은 프레임의 방향과 둥실거림을 동기화합니다.
    public class RideDroneWeapon : RangedWeapon
    {
        private enum RecoilSide
        {
            None = 0,
            Left = 1,
            Right = 2
        }

        private const int FlameIdleStart = 0;
        private const int FlameMoveStart = 6;
        private const int FlameDashStart = 12;
        private const int FlameStateFrameCount = 6;
        // 근거리에서 두 총구 중점이 치우쳐도 기준 발사 방향이 플레이어→마우스 방향에서 15도를 넘지 않게 제한합니다.
        private const float MaxBaseAimDeviationDegrees = 15f;
        // Renderer2D CustomAxis(0,1,0) 정렬에서 동일 sortingOrder 내 순서를 확정하기 위한 미세 Y 오프셋(약 0.003px)
        private const float SubOrderYEpsilon = 0.0001f;

        public const int MaxProjectilePoolTarget = 64;
        public const int MaxHitEffectPoolTarget = 24;
        public const int MaxMuzzleEffectPoolTarget = 12;
        private const float DefaultProjectileLifetimeSeconds = 2f;
        private const float DefaultHitEffectDurationSeconds = 0.24f;
        private const float DefaultMuzzleEffectDurationSeconds = 0.14f;

        // 오른쪽 방향 기준 총구 로컬 좌표 (flipX 시 X 부호 반전)
        private static readonly Vector2 LeftMuzzleDown = new Vector2(0.3375f, -0.4986f);
        private static readonly Vector2 RightMuzzleDown = new Vector2(-0.3375f, -0.4986f);
        private static readonly Vector2 LeftMuzzleDownRight = new Vector2(0.6167f, -0.2731f);
        private static readonly Vector2 RightMuzzleDownRight = new Vector2(0.1151f, -0.5512f);
        private static readonly Vector2 LeftMuzzleRight = new Vector2(0.5469f, 0.0458f);
        private static readonly Vector2 RightMuzzleRight = new Vector2(0.5469f, -0.3697f);
        private static readonly Vector2 LeftMuzzleUpRight = new Vector2(0.1151f, 0.2273f);
        private static readonly Vector2 RightMuzzleUpRight = new Vector2(0.6167f, -0.0508f);
        private static readonly Vector2 LeftMuzzleUp = new Vector2(-0.3375f, 0.1748f);
        private static readonly Vector2 RightMuzzleUp = new Vector2(0.3375f, 0.1748f);

        // 오른쪽 방향 기준 집속 수정 레이저 발사 로컬 좌표 (flipX 시 X 부호 반전)
        private static readonly Vector2 LaserOriginDown = new Vector2(0f, -0.343f);
        private static readonly Vector2 LaserOriginDownRight = new Vector2(0.299f, -0.278f);
        private static readonly Vector2 LaserOriginRight = new Vector2(0.466f, -0.074f);
        private static readonly Vector2 LaserOriginUpRight = new Vector2(0.340f, 0.100f);
        private static readonly Vector2 LaserOriginUp = new Vector2(0f, 0.180f);

        [Header("드론 렌더러 및 총구")]
        [SerializeField] private SpriteRenderer shadowRenderer;
        [SerializeField] private SpriteRenderer flameRenderer;
        [SerializeField] private SpriteRenderer backRenderer;
        [SerializeField] private SpriteRenderer shieldGlowBackRenderer;
        [SerializeField] private SpriteRenderer frontRenderer;
        [SerializeField] private SpriteRenderer shieldGlowFrontRenderer;
        [SerializeField] private Transform leftMuzzle;
        [SerializeField] private Transform rightMuzzle;

        [Header("기본 몸체 스프라이트 (0:대기, 1~2:왼총 반동, 3~4:오른총 반동)")]
        [SerializeField] private Sprite shadowSprite;
        [SerializeField] private Sprite[] backDownFrames;
        [SerializeField] private Sprite[] backDownRightFrames;
        [SerializeField] private Sprite[] backRightFrames;
        [SerializeField] private Sprite[] backUpRightFrames;
        [SerializeField] private Sprite[] backUpFrames;
        [SerializeField] private Sprite[] frontDownFrames;
        [SerializeField] private Sprite[] frontDownRightFrames;
        [SerializeField] private Sprite[] frontRightFrames;
        [SerializeField] private Sprite[] frontUpRightFrames;
        [SerializeField] private Sprite[] frontUpFrames;

        [Header("추진기(Boost) 몸체 및 불꽃 스프라이트")]
        [SerializeField] private Sprite[] boostBackDownFrames;
        [SerializeField] private Sprite[] boostBackDownRightFrames;
        [SerializeField] private Sprite[] boostBackRightFrames;
        [SerializeField] private Sprite[] boostBackUpRightFrames;
        [SerializeField] private Sprite[] boostBackUpFrames;
        [SerializeField] private Sprite[] boostFrontDownFrames;
        [SerializeField] private Sprite[] boostFrontDownRightFrames;
        [SerializeField] private Sprite[] boostFrontRightFrames;
        [SerializeField] private Sprite[] boostFrontUpRightFrames;
        [SerializeField] private Sprite[] boostFrontUpFrames;
        [SerializeField] private Sprite[] flameDownFrames;
        [SerializeField] private Sprite[] flameDownRightFrames;
        [SerializeField] private Sprite[] flameRightFrames;
        [SerializeField] private Sprite[] flameUpRightFrames;
        [SerializeField] private Sprite[] flameUpFrames;
        [SerializeField, Min(0.01f)] private float flameFrameDuration = 0.07f;

        [Header("보호막 몸체 글로우 스프라이트")]
        [SerializeField] private Sprite[] shieldGlowBaseBackDownFrames;
        [SerializeField] private Sprite[] shieldGlowBaseBackDownRightFrames;
        [SerializeField] private Sprite[] shieldGlowBaseBackRightFrames;
        [SerializeField] private Sprite[] shieldGlowBaseBackUpRightFrames;
        [SerializeField] private Sprite[] shieldGlowBaseBackUpFrames;
        [SerializeField] private Sprite[] shieldGlowBaseFrontDownFrames;
        [SerializeField] private Sprite[] shieldGlowBaseFrontDownRightFrames;
        [SerializeField] private Sprite[] shieldGlowBaseFrontRightFrames;
        [SerializeField] private Sprite[] shieldGlowBaseFrontUpRightFrames;
        [SerializeField] private Sprite[] shieldGlowBaseFrontUpFrames;
        [SerializeField] private Sprite[] shieldGlowBoostBackDownFrames;
        [SerializeField] private Sprite[] shieldGlowBoostBackDownRightFrames;
        [SerializeField] private Sprite[] shieldGlowBoostBackRightFrames;
        [SerializeField] private Sprite[] shieldGlowBoostBackUpRightFrames;
        [SerializeField] private Sprite[] shieldGlowBoostBackUpFrames;
        [SerializeField] private Sprite[] shieldGlowBoostFrontDownFrames;
        [SerializeField] private Sprite[] shieldGlowBoostFrontDownRightFrames;
        [SerializeField] private Sprite[] shieldGlowBoostFrontRightFrames;
        [SerializeField] private Sprite[] shieldGlowBoostFrontUpRightFrames;
        [SerializeField] private Sprite[] shieldGlowBoostFrontUpFrames;

        [Header("탑승 전용 대시 이펙트 (A3)")]
        [SerializeField] private Sprite[] dashBurstBaseFrames;
        [SerializeField] private Sprite[] dashBurstBoostFrames;
        [SerializeField] private Sprite[] dashGhostBaseDownFrames;
        [SerializeField] private Sprite[] dashGhostBaseDownRightFrames;
        [SerializeField] private Sprite[] dashGhostBaseRightFrames;
        [SerializeField] private Sprite[] dashGhostBaseUpRightFrames;
        [SerializeField] private Sprite[] dashGhostBaseUpFrames;
        [SerializeField] private Sprite[] dashGhostBoostDownFrames;
        [SerializeField] private Sprite[] dashGhostBoostDownRightFrames;
        [SerializeField] private Sprite[] dashGhostBoostRightFrames;
        [SerializeField] private Sprite[] dashGhostBoostUpRightFrames;
        [SerializeField] private Sprite[] dashGhostBoostUpFrames;
        [SerializeField, Min(0.005f)] private float dashGhostFrameDuration = 0.04f;
        [SerializeField, Min(0.005f)] private float dashBurstFrameDuration = 0.028f;

        [Header("반동 및 조준 설정")]
        [SerializeField, Min(0.01f)] private float recoilFrameDuration = 0.05f;
        [SerializeField, Min(0f)] private float minMuzzleAimDistance = 0.6f;
        [Tooltip("두 총의 탄이 만나는 거리. 0이면 완전 평행")]
        [SerializeField, Min(0f)] private float shotConvergeDistance = 36f;

        [Header("탑승 둥실거림 설정")]
        [SerializeField, Min(0f)] private float bobAmplitude = 0.045f;
        [SerializeField, Min(0.1f)] private float bobPeriod = 1.6f;
        [SerializeField, Range(0f, 0.2f)] private float shadowMaxShrink = 0.06f;

        private PlayerEightDirectionSprite eightDirectionSprite;
        private PlayerCombat ownerCombat;
        private PlayerController ownerController;
        private Rigidbody2D ownerRigidbody;
        private SpriteRenderer ownerSpriteRenderer;
        private RideDroneWeapon cloneMuzzleOwner;
        private RideDroneDashEffectHost dashEffectHost;

        private bool initialized;
        private bool isDeathSubscribed;
        private bool nextFireLeft = true;
        private bool lastFiredLeft;
        private RideDroneFacing currentFacing = RideDroneFacing.Right;
        private bool currentFlipX;
        private RecoilSide recoilSide = RecoilSide.None;
        private float recoilElapsed;
        private float currentVerticalOffset;

        private bool isThrusterVisualActive;
        private bool isShieldGlowActive;
        private float flameElapsed;
        private int lastFlameStateBand = -1;
        private bool hasCachedFlameBaseOrder;
        private int flameBaseRelativeToBackOrder;

        private bool isDashGhostTracking;
        private Vector2 dashStartPosition;
        private float dashTotalDistance;
        private int dashNextGhostIndex;
        private bool dashUsesBoost;

        private int pendingBurstShots;
        private float burstShotTimer;
        private float currentBurstInterval;
        private bool burstFireLeft;
        private Vector2 burstFallbackDirection;
        private Vector3 burstTargetPosition;
        private float burstDamageMultiplier = 1f;

        private RideDroneRelicRuntime cachedRelicRuntime;
        private Transform cachedRuntimeSearchRoot;
        private bool hasSearchedRelicRuntime;
        private PlayerManager subscribedStatsPlayerManager;
        private GameObject lastPrewarmProjPrefab;
        private GameObject lastPrewarmMuzzlePrefab;
        private GameObject lastPrewarmHitPrefab;
        private int lastPrewarmProjTarget;
        private int lastPrewarmHitTarget;
        private int lastPrewarmMuzzleTarget;

        public override bool OverrideRotation => true;
        public override bool AimsDirectlyAtMouse => true;
        public override bool SupportsGenericCharging => false;
        protected override bool ShouldPlayFireAnimation() => false;
        protected override bool ShouldSpawnFireEffect() => !IsCloneWeapon;

        public int PendingBurstShots => pendingBurstShots;
        public float CurrentBurstInterval => currentBurstInterval;

        public SpriteRenderer ShadowRenderer => shadowRenderer;
        public SpriteRenderer FlameRenderer => flameRenderer;
        public SpriteRenderer BackRenderer => backRenderer;
        public SpriteRenderer ShieldGlowBackRenderer => shieldGlowBackRenderer;
        public SpriteRenderer FrontRenderer => frontRenderer;
        public SpriteRenderer ShieldGlowFrontRenderer => shieldGlowFrontRenderer;
        public Transform LeftMuzzle => leftMuzzle;
        public Transform RightMuzzle => rightMuzzle;
        public RideDroneFacing CurrentFacing => currentFacing;
        public bool CurrentFlipX => currentFlipX;
        public bool NextFireLeft => nextFireLeft;
        public bool LastFiredLeft => lastFiredLeft;
        public int CurrentFrameIndex => EvaluateRecoilFrameIndex();
        public float CurrentVerticalOffset => currentVerticalOffset;
        public float BobAmplitude => bobAmplitude;
        public float BobPeriod => bobPeriod;
        public bool IsThrusterVisualActive => isThrusterVisualActive;
        public bool IsShieldGlowActive => isShieldGlowActive;
        public float DashGhostFrameDuration => dashGhostFrameDuration;
        public float DashBurstFrameDuration => dashBurstFrameDuration;
        public float ShotConvergeDistance => shotConvergeDistance;
        public int CurrentFlameStateBand => ResolveFlameStateBand();
        public RideDroneDashEffectHost DashEffectHost => dashEffectHost;

        public static void GetMuzzleLocalOffsets(RideDroneFacing facing, bool flipX, out Vector2 leftOffset, out Vector2 rightOffset)
        {
            switch (facing)
            {
                case RideDroneFacing.Down:
                    leftOffset = LeftMuzzleDown;
                    rightOffset = RightMuzzleDown;
                    break;
                case RideDroneFacing.DownRight:
                    leftOffset = LeftMuzzleDownRight;
                    rightOffset = RightMuzzleDownRight;
                    break;
                case RideDroneFacing.UpRight:
                    leftOffset = LeftMuzzleUpRight;
                    rightOffset = RightMuzzleUpRight;
                    break;
                case RideDroneFacing.Up:
                    leftOffset = LeftMuzzleUp;
                    rightOffset = RightMuzzleUp;
                    break;
                default:
                    leftOffset = LeftMuzzleRight;
                    rightOffset = RightMuzzleRight;
                    break;
            }

            if (flipX)
            {
                leftOffset.x = -leftOffset.x;
                rightOffset.x = -rightOffset.x;
            }
        }

        public static Vector2 GetLaserLocalOffset(RideDroneFacing facing, bool flipX)
        {
            Vector2 offset;
            switch (facing)
            {
                case RideDroneFacing.Down:
                    offset = LaserOriginDown;
                    break;
                case RideDroneFacing.DownRight:
                    offset = LaserOriginDownRight;
                    break;
                case RideDroneFacing.UpRight:
                    offset = LaserOriginUpRight;
                    break;
                case RideDroneFacing.Up:
                    offset = LaserOriginUp;
                    break;
                default:
                    offset = LaserOriginRight;
                    break;
            }

            if (flipX) offset.x = -offset.x;
            return offset;
        }

        public Vector2 GetLaserOriginWorldPosition(out bool drawBehindBody)
        {
            drawBehindBody = currentFacing == RideDroneFacing.UpRight || currentFacing == RideDroneFacing.Up;
            Vector2 local = GetLaserLocalOffset(currentFacing, currentFlipX);
            local.y += currentVerticalOffset;
            return transform.TransformPoint(new Vector3(local.x, local.y, 0f));
        }

        public void BindCloneMuzzleOwner(RideDroneWeapon owner)
        {
            cloneMuzzleOwner = owner != null && owner != this ? owner : null;
            InvalidateRelicRuntimeCache();
        }

        public void BindRelicRuntime(RideDroneRelicRuntime runtime)
        {
            cachedRelicRuntime = runtime;
            cachedRuntimeSearchRoot = ResolveRuntimeSearchRoot();
            hasSearchedRelicRuntime = runtime != null;
        }

        public void InvalidateRelicRuntimeCache()
        {
            cachedRelicRuntime = null;
            cachedRuntimeSearchRoot = null;
            hasSearchedRelicRuntime = false;
        }

        /// <summary>
        /// 현재 장착된 탄종·점사 수·공격 속도·추가 투사체 기준으로 투사체·총구·피격 이펙트 풀을 미리 채웁니다.
        /// 분신 무기나 드론 미장착 상태에서는 호출해도 채우지 않습니다.
        /// </summary>
        public void RequestPoolPrewarm()
        {
            if (IsCloneWeapon || !isActiveAndEnabled || weaponData == null) return;

            ObjectPoolManager pool = playerManager != null && playerManager.ObjectPool != null
                ? playerManager.ObjectPool
                : ObjectPoolManager.Instance;
            if (pool == null) return;

            EstimatePoolPrewarmTargets(
                out GameObject projPrefab,
                out GameObject muzzlePrefab,
                out GameObject hitPrefab,
                out int projTarget,
                out int hitTarget,
                out int muzzleTarget);

            if (projPrefab == lastPrewarmProjPrefab &&
                muzzlePrefab == lastPrewarmMuzzlePrefab &&
                hitPrefab == lastPrewarmHitPrefab &&
                projTarget <= lastPrewarmProjTarget &&
                hitTarget <= lastPrewarmHitTarget &&
                muzzleTarget <= lastPrewarmMuzzleTarget)
            {
                return;
            }

            lastPrewarmProjPrefab = projPrefab;
            lastPrewarmMuzzlePrefab = muzzlePrefab;
            lastPrewarmHitPrefab = hitPrefab;
            lastPrewarmProjTarget = projTarget;
            lastPrewarmHitTarget = hitTarget;
            lastPrewarmMuzzleTarget = muzzleTarget;

            if (projPrefab != null) pool.PrewarmPool(projPrefab, projTarget);
            if (hitPrefab != null) pool.PrewarmPool(hitPrefab, hitTarget);
            if (muzzlePrefab != null) pool.PrewarmPool(muzzlePrefab, muzzleTarget);
        }

        public void EstimatePoolPrewarmTargets(
            out GameObject projPrefab,
            out GameObject muzzlePrefab,
            out GameObject hitPrefab,
            out int projTarget,
            out int hitTarget,
            out int muzzleTarget)
        {
            projPrefab = GetProjectilePrefab(false);
            muzzlePrefab = GetFireEffectPrefab();
            hitPrefab = null;
            if (projPrefab != null && projPrefab.TryGetComponent(out CollisionObject col) && col.hitEffectPrefab != null)
            {
                hitPrefab = col.hitEffectPrefab;
            }
            else if (weaponData != null)
            {
                hitPrefab = weaponData.hitEffectPrefab;
            }

            RideDroneRelicRuntime runtime = ResolveRelicRuntime();
            int shotsPerMuzzle = runtime != null && runtime.IsBurstFeederActive
                ? Mathf.Max(1, runtime.BurstShotsPerMuzzle)
                : 1;
            int extra = playerManager != null && playerManager.currentPlayerData != null
                ? Mathf.Max(0, Mathf.FloorToInt(playerManager.currentPlayerData.extraProjectiles))
                : 0;

            float cooldown = EffectiveCooldown > 0.001f ? EffectiveCooldown : 0.2f;
            float attacksPerSecond = 1f / cooldown;
            int projectilesPerAttack = shotsPerMuzzle + extra;

            float projectileLifetime = DefaultProjectileLifetimeSeconds;

            projTarget = Mathf.Clamp(
                Mathf.CeilToInt(attacksPerSecond * projectilesPerAttack * projectileLifetime) + projectilesPerAttack,
                10,
                MaxProjectilePoolTarget);
            hitTarget = Mathf.Clamp(
                Mathf.CeilToInt(attacksPerSecond * projectilesPerAttack * DefaultHitEffectDurationSeconds * 1.5f) + projectilesPerAttack,
                8,
                MaxHitEffectPoolTarget);
            muzzleTarget = Mathf.Clamp(
                Mathf.CeilToInt(attacksPerSecond * shotsPerMuzzle * DefaultMuzzleEffectDurationSeconds * 1.5f) + 2,
                6,
                MaxMuzzleEffectPoolTarget);
        }

        public void SetThrusterVisualActive(bool active)
        {
            if (IsCloneWeapon) return;
            isThrusterVisualActive = active;
            if (flameRenderer != null)
            {
                flameRenderer.enabled = active;
            }
            ApplyVisualFrame();
        }

        public void SetShieldGlowActive(bool active)
        {
            if (IsCloneWeapon) return;
            isShieldGlowActive = active;
            if (shieldGlowBackRenderer != null) shieldGlowBackRenderer.enabled = active;
            if (shieldGlowFrontRenderer != null) shieldGlowFrontRenderer.enabled = active;
            ApplyVisualFrame();
        }

        public void PlayMountedDashEffect(Vector2 direction, float distance, float duration)
        {
            if (IsCloneWeapon) return;

            CacheOwnerReferences();
            // 대시 시작 프레임에 LateUpdate보다 먼저 호출되어도 첫 잔상이 마우스 시선 기준으로 찍히도록 동기화합니다.
            eightDirectionSprite?.SyncDirectionNow();
            SyncPoseAndVisuals(0f);

            EnsureDashEffectHost();
            if (dashEffectHost == null) return;

            bool useBoost = isThrusterVisualActive;
            Vector2 ownerPos = ResolveOwnerPosition();
            Vector3 droneCenter = new Vector3(ownerPos.x, ownerPos.y + currentVerticalOffset, 0f);
            int sortingLayerId = ownerSpriteRenderer != null ? ownerSpriteRenderer.sortingLayerID : 0;
            int playerSortingOrder = ownerSpriteRenderer != null ? ownerSpriteRenderer.sortingOrder : 2;

            Sprite[] burstFrames = useBoost && dashBurstBoostFrames != null && dashBurstBoostFrames.Length > 0
                ? dashBurstBoostFrames
                : dashBurstBaseFrames;
            dashEffectHost.SpawnBurst(
                droneCenter,
                direction,
                burstFrames,
                dashBurstFrameDuration,
                sortingLayerId,
                playerSortingOrder);

            // 대시 진행 거리 0 지점의 첫 번째 잔상 즉시 생성
            SpawnDashGhostAtCurrentPose(useBoost, sortingLayerId, playerSortingOrder);

            isDashGhostTracking = true;
            dashStartPosition = ownerPos;
            dashTotalDistance = Mathf.Max(0.01f, distance);
            dashNextGhostIndex = 1;
            dashUsesBoost = useBoost;
        }

        public void StopMountedDashSpawning()
        {
            isDashGhostTracking = false;
        }

        public void ClearDashEffects()
        {
            isDashGhostTracking = false;
            if (dashEffectHost != null)
            {
                dashEffectHost.ClearAll();
            }
        }

        protected override void Awake()
        {
            base.Awake();
            CacheOwnerReferences();
            CacheChildReferences();
        }

        private void Start()
        {
            if (!initialized && !IsCloneWeapon && weaponData != null)
            {
                Initialize(weaponData);
            }
        }

        public override void Initialize(WeaponData data)
        {
            CacheOwnerReferences();
            CacheChildReferences();

            // WeaponBase.Initialize는 첫 번째 자식 SpriteRenderer에 weaponSprite(아이콘)를 덮어씁니다.
            // 호출 전에 그림자 원본을 보존하고 호출 직후 드론 스프라이트로 복원합니다.
            Sprite preservedShadow = shadowSprite != null
                ? shadowSprite
                : (shadowRenderer != null ? shadowRenderer.sprite : null);
            Transform sharedCloneFirePoint = IsCloneWeapon ? firePoint : null;

            base.Initialize(data);

            if (preservedShadow != null)
            {
                shadowSprite = preservedShadow;
            }

            initialized = true;
            nextFireLeft = true;
            lastFiredLeft = false;
            recoilSide = RecoilSide.None;
            recoilElapsed = 0f;
            currentVerticalOffset = 0f;
            flameElapsed = 0f;
            lastFlameStateBand = -1;
            isDashGhostTracking = false;
            ClearPendingBurst();

            if (IsCloneWeapon)
            {
                // 분신 복제본은 본체 드론의 좌우 총구를 참조하되 본체 상태와 렌더러·탑승 자세를 건드리지 않습니다.
                if (sharedCloneFirePoint != null)
                {
                    firePoint = sharedCloneFirePoint;
                    if (cloneMuzzleOwner == null)
                    {
                        RideDroneWeapon inferredOwner = sharedCloneFirePoint.GetComponentInParent<RideDroneWeapon>();
                        if (inferredOwner != null && inferredOwner != this)
                        {
                            cloneMuzzleOwner = inferredOwner;
                        }
                    }
                }
                else if (firePoint == null)
                {
                    firePoint = leftMuzzle != null ? leftMuzzle : transform;
                }
                return;
            }

            if (leftMuzzle != null)
            {
                firePoint = leftMuzzle;
            }

            if (shadowRenderer != null && shadowSprite != null)
            {
                shadowRenderer.sprite = shadowSprite;
            }

            if (flameRenderer != null) flameRenderer.enabled = isThrusterVisualActive;
            if (shieldGlowBackRenderer != null) shieldGlowBackRenderer.enabled = isShieldGlowActive;
            if (shieldGlowFrontRenderer != null) shieldGlowFrontRenderer.enabled = isShieldGlowActive;

            EnforceLocalOriginPose();
            SubscribePlayerDeath();
            SubscribePlayerStatsChanged();
            AcquireMountPose();
            InvalidateRelicRuntimeCache();
            RideDroneRelicRuntime runtime = ResolveRelicRuntime();
            runtime?.NotifyMountedWeaponVisualSync(this);
            SyncPoseAndVisuals(0f);
            RequestPoolPrewarm();
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!initialized && !IsCloneWeapon && weaponData != null)
            {
                Initialize(weaponData);
            }

            if (!CanAttack()) return;

            ClearPendingBurst();

            bool fireLeft = nextFireLeft;
            lastFiredLeft = fireLeft;
            nextFireLeft = !fireLeft;
            lastAttackTime = Time.time;

            RideDroneRelicRuntime runtime = ResolveRelicRuntime();
            int shotsPerMuzzle = 1;
            float burstDmgMult = 1f;
            float shotInterval = 0f;
            if (runtime != null && runtime.IsBurstFeederActive)
            {
                shotsPerMuzzle = Mathf.Max(1, runtime.BurstShotsPerMuzzle);
                burstDmgMult = Mathf.Max(0.01f, runtime.BurstDamageMultiplier);
                if (shotsPerMuzzle > 1)
                {
                    float baseInterval = runtime.BurstBaseShotInterval;
                    float maxInterval = EffectiveCooldown > 0f
                        ? (EffectiveCooldown * runtime.BurstCooldownFillRatio) / shotsPerMuzzle
                        : baseInterval;
                    shotInterval = Mathf.Max(0.001f, Mathf.Min(baseInterval, maxInterval));
                }
            }

            float plasmaDmgMult = runtime != null && runtime.IsPlasmaMagazineActive
                ? runtime.PlasmaDirectDamageMultiplier
                : 1f;

            FireSingleMuzzleShot(
                fireLeft,
                direction,
                targetPosition,
                burstDmgMult * plasmaDmgMult,
                includeExtraProjectiles: true,
                triggerRangedAttackEvent: true);

            if (shotsPerMuzzle > 1)
            {
                pendingBurstShots = shotsPerMuzzle - 1;
                burstShotTimer = shotInterval;
                currentBurstInterval = shotInterval;
                burstFireLeft = fireLeft;
                burstFallbackDirection = direction;
                burstTargetPosition = targetPosition;
                burstDamageMultiplier = burstDmgMult;
            }
        }

        private void FireSingleMuzzleShot(
            bool fireLeft,
            Vector2 fallbackDirection,
            Vector3 targetPosition,
            float shotDamageMultiplier,
            bool includeExtraProjectiles,
            bool triggerRangedAttackEvent)
        {
            Transform activeMuzzle;

            if (IsCloneWeapon)
            {
                if (cloneMuzzleOwner != null)
                {
                    activeMuzzle = fireLeft ? cloneMuzzleOwner.LeftMuzzle : cloneMuzzleOwner.RightMuzzle;
                    if (activeMuzzle == null) activeMuzzle = cloneMuzzleOwner.transform;
                }
                else
                {
                    activeMuzzle = firePoint != null
                        ? firePoint
                        : (fireLeft ? leftMuzzle : rightMuzzle) ?? transform;
                }
                // 분신 자신의 firePoint만 교체해 본체의 교대 순서와 firePoint에 영향을 주지 않습니다.
                firePoint = activeMuzzle;
            }
            else
            {
                SyncPoseAndVisuals(0f);
                activeMuzzle = fireLeft ? leftMuzzle : rightMuzzle;
                if (activeMuzzle == null) activeMuzzle = transform;
                firePoint = activeMuzzle;
            }

            Vector2 shotDirection = ResolveShotDirection(fallbackDirection, targetPosition, activeMuzzle);

            if (!IsCloneWeapon && activeMuzzle != null)
            {
                float angle = Mathf.Atan2(shotDirection.y, shotDirection.x) * Mathf.Rad2Deg;
                activeMuzzle.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
            }

            if (!IsCloneWeapon)
            {
                recoilSide = fireLeft ? RecoilSide.Left : RecoilSide.Right;
                recoilElapsed = 0f;
                ApplyVisualFrame();
            }

            FireProjectiles(
                shotDirection,
                1,
                projectileDamageMultiplier: shotDamageMultiplier,
                aimPoint: targetPosition,
                includeExtraProjectiles: includeExtraProjectiles,
                triggerRangedAttackEvent: triggerRangedAttackEvent);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            StepBurst(Time.deltaTime);
        }

        /// <summary>
        /// 연발 급탄기 점사 대기 탄을 경과 시간만큼 진행합니다. (런타임 Update 및 편집 모드 검증 공용)
        /// </summary>
        public void StepBurst(float deltaTime)
        {
            if (pendingBurstShots <= 0 || deltaTime <= 0f) return;
            if (!isActiveAndEnabled)
            {
                ClearPendingBurst();
                return;
            }

            burstShotTimer -= deltaTime;
            while (pendingBurstShots > 0 && burstShotTimer <= 0.00001f)
            {
                pendingBurstShots--;
                RideDroneRelicRuntime runtime = ResolveRelicRuntime();
                float plasmaDmgMult = runtime != null && runtime.IsPlasmaMagazineActive
                    ? runtime.PlasmaDirectDamageMultiplier
                    : 1f;

                FireSingleMuzzleShot(
                    burstFireLeft,
                    burstFallbackDirection,
                    burstTargetPosition,
                    burstDamageMultiplier * plasmaDmgMult,
                    includeExtraProjectiles: false,
                    triggerRangedAttackEvent: false);

                if (pendingBurstShots > 0)
                {
                    burstShotTimer += currentBurstInterval;
                }
                else
                {
                    burstShotTimer = 0f;
                    currentBurstInterval = 0f;
                }
            }
        }

        public override void AttackEnd()
        {
        }

        protected override GameObject GetProjectilePrefab(bool useChargedProjectile)
        {
            RideDroneRelicRuntime runtime = ResolveRelicRuntime();
            if (runtime != null && runtime.IsPlasmaMagazineActive && runtime.PlasmaProjectilePrefab != null)
            {
                return runtime.PlasmaProjectilePrefab;
            }
            return base.GetProjectilePrefab(useChargedProjectile);
        }

        protected override GameObject GetFireEffectPrefab()
        {
            RideDroneRelicRuntime runtime = ResolveRelicRuntime();
            if (runtime != null && runtime.IsPlasmaMagazineActive && runtime.PlasmaMuzzlePrefab != null)
            {
                return runtime.PlasmaMuzzlePrefab;
            }
            return base.GetFireEffectPrefab();
        }

        protected override string GetProjectilePoolTag()
        {
            RideDroneRelicRuntime runtime = ResolveRelicRuntime();
            if (runtime != null && runtime.IsPlasmaMagazineActive && runtime.PlasmaProjectilePrefab != null)
            {
                return runtime.PlasmaProjectilePrefab.name;
            }
            return base.GetProjectilePoolTag();
        }

        protected override void CancelPendingProjectileSpawns()
        {
            base.CancelPendingProjectileSpawns();
            ClearPendingBurst();
        }

        private void ClearPendingBurst()
        {
            pendingBurstShots = 0;
            burstShotTimer = 0f;
            currentBurstInterval = 0f;
            burstDamageMultiplier = 1f;
        }

        private RideDroneRelicRuntime ResolveRelicRuntime()
        {
            if (IsCloneWeapon && cloneMuzzleOwner != null)
            {
                return cloneMuzzleOwner.ResolveRelicRuntime();
            }

            Transform searchRoot = ResolveRuntimeSearchRoot();
            if (cachedRelicRuntime != null)
            {
                if (cachedRuntimeSearchRoot == searchRoot)
                {
                    return cachedRelicRuntime.isActiveAndEnabled ? cachedRelicRuntime : null;
                }
                cachedRelicRuntime = null;
                hasSearchedRelicRuntime = false;
            }

            if (!hasSearchedRelicRuntime || cachedRuntimeSearchRoot != searchRoot)
            {
                cachedRuntimeSearchRoot = searchRoot;
                hasSearchedRelicRuntime = true;
                cachedRelicRuntime = FindRelicRuntimeUncached();
            }

            return cachedRelicRuntime != null && cachedRelicRuntime.isActiveAndEnabled ? cachedRelicRuntime : null;
        }

        private Transform ResolveRuntimeSearchRoot()
        {
            if (playerManager != null) return playerManager.transform;
            return transform.parent != null ? transform.parent : transform;
        }

        private RideDroneRelicRuntime FindRelicRuntimeUncached()
        {
            RideDroneRelicRuntime runtime = GetComponentInParent<RideDroneRelicRuntime>();
            if (runtime == null && playerManager != null)
            {
                runtime = playerManager.GetComponent<RideDroneRelicRuntime>();
            }
            return runtime;
        }

        private void SubscribePlayerStatsChanged()
        {
            if (IsCloneWeapon) return;
            PlayerManager target = playerManager;
            if (subscribedStatsPlayerManager == target) return;
            UnsubscribePlayerStatsChanged();
            subscribedStatsPlayerManager = target;
            if (subscribedStatsPlayerManager != null)
            {
                subscribedStatsPlayerManager.OnPlayerStatsChanged += HandlePlayerStatsChanged;
            }
        }

        private void UnsubscribePlayerStatsChanged()
        {
            if (subscribedStatsPlayerManager != null)
            {
                subscribedStatsPlayerManager.OnPlayerStatsChanged -= HandlePlayerStatsChanged;
                subscribedStatsPlayerManager = null;
            }
        }

        private void HandlePlayerStatsChanged()
        {
            RequestPoolPrewarm();
        }

        protected override void ConfigureSpawnedProjectile(GameObject projectile, Vector2 direction, float chargePercent)
        {
            if (projectile == null) return;
            if (frontRenderer != null && projectile.TryGetComponent(out SpriteRenderer projSprite))
            {
                projSprite.sortingLayerID = frontRenderer.sortingLayerID;
                projSprite.sortingOrder = Mathf.Max(10, frontRenderer.sortingOrder + 1);
            }

            if (projectile.TryGetComponent(out PlasmaExplosionModifier plasmaModifier))
            {
                RideDroneRelicRuntime runtime = ResolveRelicRuntime();
                if (runtime != null && runtime.IsPlasmaMagazineActive)
                {
                    plasmaModifier.Configure(runtime.PlasmaExplosionDamageRatio, runtime.PlasmaExplosionRadius);
                }
                else
                {
                    plasmaModifier.ResetState();
                }
            }
        }

        private void LateUpdate()
        {
            if (IsCloneWeapon) return;

            if (Time.timeScale <= 0f)
            {
                if (dashEffectHost != null && dashEffectHost.TotalActiveCount > 0)
                {
                    ClearDashEffects();
                }
                SyncPoseAndVisuals(0f);
                return;
            }

            SyncPoseAndVisuals(Time.deltaTime);
        }

        /// <summary>
        /// 현재 플레이어 방향·둥실거림 오프셋·반동·추진기 불꽃·대시 잔상 진행을 동기화합니다.
        /// </summary>
        public void SyncPoseAndVisuals(float deltaTime)
        {
            if (IsCloneWeapon) return;

            EnforceLocalOriginPose();
            AdvanceRecoil(deltaTime);
            UpdateFacingFromOwnerOrMouse();
            AdvanceFlameAnimation(deltaTime);
            ApplySyncedTransformAndVisuals();
            UpdateDashGhostProgress();
        }

        /// <summary>
        /// 지정한 8방향 인덱스로 드론 시트·flipX·총구 좌표를 갱신합니다. (편집 모드 검증 및 수동 동기화용)
        /// </summary>
        public void ApplyDirectionIndex(int directionIndex)
        {
            if (IsCloneWeapon) return;

            EnforceLocalOriginPose();
            currentFacing = MapDirectionIndexToFacing(directionIndex, ref currentFlipX);
            ApplySyncedTransformAndVisuals();
        }

        /// <summary>
        /// 지정한 경과 시간만큼 반동 애니메이션을 진행하고 Back/Front 프레임을 갱신합니다.
        /// </summary>
        public void StepRecoil(float deltaTime)
        {
            if (IsCloneWeapon) return;
            AdvanceRecoil(deltaTime);
            ApplyVisualFrame();
        }

        /// <summary>
        /// 편집 모드 검증에서 대시 진행 거리에 따른 잔상 생성 및 재생을 단계적으로 점검합니다.
        /// </summary>
        public void StepDashEffectForVerification(float deltaTime)
        {
            if (IsCloneWeapon) return;
            UpdateDashGhostProgress();
            dashEffectHost?.Step(deltaTime);
        }

        private void AdvanceRecoil(float deltaTime)
        {
            if (recoilSide == RecoilSide.None || deltaTime <= 0f) return;

            recoilElapsed += deltaTime;
            if (recoilElapsed >= recoilFrameDuration * 2f)
            {
                recoilSide = RecoilSide.None;
                recoilElapsed = 0f;
            }
        }

        private void AdvanceFlameAnimation(float deltaTime)
        {
            if (!isThrusterVisualActive) return;

            int band = ResolveFlameStateBand();
            if (band != lastFlameStateBand)
            {
                lastFlameStateBand = band;
                flameElapsed = 0f;
            }
            else if (deltaTime > 0f)
            {
                flameElapsed += deltaTime;
            }
        }

        private int ResolveFlameStateBand()
        {
            if (ownerRigidbody == null || ownerRigidbody.velocity.sqrMagnitude <= 0.01f)
            {
                return FlameIdleStart;
            }

            Vector2 moveDir = ownerRigidbody.velocity.normalized;
            Vector2 facingDir = GetFacingUnitVector(currentFacing, currentFlipX);
            float alignment = Vector2.Dot(facingDir, moveDir);

            // 뒤로 이동·대시(-0.3 미만)는 대기 불꽃, 측면(-0.3~0.3)은 이동 불꽃, 전방(0.3 초과)은 이동/대시 불꽃을 사용합니다.
            if (alignment < -0.3f) return FlameIdleStart;
            if (alignment > 0.3f && ownerController != null && ownerController.IsDashing) return FlameDashStart;
            return FlameMoveStart;
        }

        private static Vector2 GetFacingUnitVector(RideDroneFacing facing, bool flipX)
        {
            const float diag = 0.70710678f;
            Vector2 dir;
            switch (facing)
            {
                case RideDroneFacing.Down:
                    dir = Vector2.down;
                    break;
                case RideDroneFacing.DownRight:
                    dir = new Vector2(diag, -diag);
                    break;
                case RideDroneFacing.UpRight:
                    dir = new Vector2(diag, diag);
                    break;
                case RideDroneFacing.Up:
                    dir = Vector2.up;
                    break;
                default:
                    dir = Vector2.right;
                    break;
            }

            if (flipX) dir.x = -dir.x;
            return dir;
        }

        private void UpdateDashGhostProgress()
        {
            if (!isDashGhostTracking || dashEffectHost == null) return;

            Vector2 currentPos = ResolveOwnerPosition();
            float traveled = Vector2.Distance(dashStartPosition, currentPos);
            int sortingLayerId = ownerSpriteRenderer != null ? ownerSpriteRenderer.sortingLayerID : 0;
            int playerSortingOrder = ownerSpriteRenderer != null ? ownerSpriteRenderer.sortingOrder : 2;

            while (dashNextGhostIndex < 3)
            {
                float threshold = dashTotalDistance * (dashNextGhostIndex / 3f);
                if (traveled + 0.0001f < threshold) break;
                SpawnDashGhostAtCurrentPose(dashUsesBoost, sortingLayerId, playerSortingOrder);
                dashNextGhostIndex++;
            }

            if (dashNextGhostIndex >= 3)
            {
                isDashGhostTracking = false;
            }
        }

        private void SpawnDashGhostAtCurrentPose(bool useBoost, int sortingLayerId, int playerSortingOrder)
        {
            if (dashEffectHost == null) return;
            Vector2 ownerPos = ResolveOwnerPosition();
            Vector3 ghostWorldPos = new Vector3(ownerPos.x, ownerPos.y + currentVerticalOffset, 0f);
            Sprite[] ghostFrames = GetDashGhostFrames(useBoost, currentFacing);
            dashEffectHost.SpawnGhost(
                ghostWorldPos,
                currentFlipX,
                ghostFrames,
                dashGhostFrameDuration,
                sortingLayerId,
                playerSortingOrder);
        }

        private void UpdateFacingFromOwnerOrMouse()
        {
            if (eightDirectionSprite != null && eightDirectionSprite.IsActive)
            {
                currentFacing = MapDirectionIndexToFacing(eightDirectionSprite.DirectionIndex, ref currentFlipX);
                return;
            }

            Camera mainCamera = Camera.main;
            if (mainCamera == null || Mouse.current == null) return;

            Vector2 mouseScreen = Mouse.current.position.ReadValue();
            Vector3 mouseWorld = mainCamera.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, 0f));
            Vector2 aim = (Vector2)mouseWorld - ResolveOwnerPosition();
            if (aim.sqrMagnitude < 0.0001f) return;

            float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            int index = ToDirectionIndex(angle);
            currentFacing = MapDirectionIndexToFacing(index, ref currentFlipX);
        }

        private void ApplySyncedTransformAndVisuals()
        {
            bool hasActiveMountBob = eightDirectionSprite != null &&
                eightDirectionSprite.IsActive &&
                eightDirectionSprite.IsMountPoseActive;

            currentVerticalOffset = hasActiveMountBob
                ? eightDirectionSprite.CurrentVerticalOffset
                : 0f;

            Vector3 bodyLocalPos = new Vector3(0f, currentVerticalOffset, 0f);
            if (backRenderer != null) backRenderer.transform.localPosition = bodyLocalPos;
            if (frontRenderer != null) frontRenderer.transform.localPosition = bodyLocalPos;
            if (flameRenderer != null)
            {
                bool flameInFront = currentFacing == RideDroneFacing.UpRight || currentFacing == RideDroneFacing.Up;
                ApplyFlameSortingAndPosition(flameInFront);
            }
            if (shieldGlowBackRenderer != null)
            {
                shieldGlowBackRenderer.transform.localPosition = new Vector3(0f, currentVerticalOffset - SubOrderYEpsilon, 0f);
            }
            if (shieldGlowFrontRenderer != null)
            {
                shieldGlowFrontRenderer.transform.localPosition = bodyLocalPos;
            }

            if (shadowRenderer != null)
            {
                shadowRenderer.transform.localPosition = Vector3.zero;
                float shadowScale = 1f;
                if (hasActiveMountBob && bobAmplitude > 0.0001f)
                {
                    float lift01 = Mathf.Clamp01((currentVerticalOffset + bobAmplitude) / (2f * bobAmplitude));
                    shadowScale = 1f - Mathf.Clamp(shadowMaxShrink, 0f, 0.2f) * lift01 * eightDirectionSprite.CurrentBobBlend;
                }
                shadowRenderer.transform.localScale = new Vector3(shadowScale, shadowScale, 1f);
                if (shadowSprite != null) shadowRenderer.sprite = shadowSprite;
            }

            GetMuzzleLocalOffsets(currentFacing, currentFlipX, out Vector2 leftBase, out Vector2 rightBase);
            if (leftMuzzle != null)
            {
                leftMuzzle.localPosition = new Vector3(leftBase.x, leftBase.y + currentVerticalOffset, 0f);
            }
            if (rightMuzzle != null)
            {
                rightMuzzle.localPosition = new Vector3(rightBase.x, rightBase.y + currentVerticalOffset, 0f);
            }

            ApplyVisualFrame();
        }

        private void ApplyVisualFrame()
        {
            int frameIndex = EvaluateRecoilFrameIndex();
            Sprite[] backFrames = GetBackFrames(currentFacing, isThrusterVisualActive);
            Sprite[] frontFrames = GetFrontFrames(currentFacing, isThrusterVisualActive);

            if (backRenderer != null && backFrames != null && backFrames.Length > 0)
            {
                int safeIndex = Mathf.Clamp(frameIndex, 0, backFrames.Length - 1);
                if (backFrames[safeIndex] != null) backRenderer.sprite = backFrames[safeIndex];
                backRenderer.flipX = currentFlipX;
            }

            if (frontRenderer != null && frontFrames != null && frontFrames.Length > 0)
            {
                int safeIndex = Mathf.Clamp(frameIndex, 0, frontFrames.Length - 1);
                if (frontFrames[safeIndex] != null) frontRenderer.sprite = frontFrames[safeIndex];
                frontRenderer.flipX = currentFlipX;
            }

            if (flameRenderer != null)
            {
                if (isThrusterVisualActive)
                {
                    Sprite[] flameFrames = GetFlameFrames(currentFacing);
                    if (flameFrames != null && flameFrames.Length > 0)
                    {
                        int band = ResolveFlameStateBand();
                        int frameOffset = Mathf.FloorToInt(flameElapsed / Mathf.Max(0.01f, flameFrameDuration)) % FlameStateFrameCount;
                        int safeFlame = Mathf.Clamp(band + frameOffset, 0, flameFrames.Length - 1);
                        if (flameFrames[safeFlame] != null) flameRenderer.sprite = flameFrames[safeFlame];
                    }
                    flameRenderer.flipX = currentFlipX;
                }
                if (!IsCloneWeapon) flameRenderer.enabled = isThrusterVisualActive;
            }

            if (shieldGlowBackRenderer != null)
            {
                if (isShieldGlowActive)
                {
                    Sprite[] glowBack = GetShieldGlowBackFrames(currentFacing, isThrusterVisualActive);
                    if (glowBack != null && glowBack.Length > 0)
                    {
                        int safeGlow = Mathf.Clamp(frameIndex, 0, glowBack.Length - 1);
                        if (glowBack[safeGlow] != null) shieldGlowBackRenderer.sprite = glowBack[safeGlow];
                    }
                    shieldGlowBackRenderer.flipX = currentFlipX;
                }
                if (!IsCloneWeapon) shieldGlowBackRenderer.enabled = isShieldGlowActive;
            }

            if (shieldGlowFrontRenderer != null)
            {
                if (isShieldGlowActive)
                {
                    Sprite[] glowFront = GetShieldGlowFrontFrames(currentFacing, isThrusterVisualActive);
                    if (glowFront != null && glowFront.Length > 0)
                    {
                        int safeGlow = Mathf.Clamp(frameIndex, 0, glowFront.Length - 1);
                        if (glowFront[safeGlow] != null) shieldGlowFrontRenderer.sprite = glowFront[safeGlow];
                    }
                    shieldGlowFrontRenderer.flipX = currentFlipX;
                }
                if (!IsCloneWeapon) shieldGlowFrontRenderer.enabled = isShieldGlowActive;
            }
        }

        private int EvaluateRecoilFrameIndex()
        {
            switch (recoilSide)
            {
                case RecoilSide.Left:
                    return recoilElapsed < recoilFrameDuration ? 1 : 2;
                case RecoilSide.Right:
                    return recoilElapsed < recoilFrameDuration ? 3 : 4;
                default:
                    return 0;
            }
        }

        private static Sprite[] SelectNonEmpty(Sprite[] primary, Sprite[] fallback)
        {
            return primary != null && primary.Length > 0 ? primary : fallback;
        }

        private Sprite[] GetBackFrames(RideDroneFacing facing, bool boost)
        {
            Sprite[] boostFrames = null;
            if (boost)
            {
                switch (facing)
                {
                    case RideDroneFacing.Down: boostFrames = SelectNonEmpty(boostBackDownFrames, boostBackDownRightFrames); break;
                    case RideDroneFacing.DownRight: boostFrames = boostBackDownRightFrames; break;
                    case RideDroneFacing.UpRight: boostFrames = boostBackUpRightFrames; break;
                    case RideDroneFacing.Up: boostFrames = SelectNonEmpty(boostBackUpFrames, boostBackUpRightFrames); break;
                    default: boostFrames = boostBackRightFrames; break;
                }
            }
            if (boostFrames != null && boostFrames.Length > 0) return boostFrames;

            switch (facing)
            {
                case RideDroneFacing.Down: return SelectNonEmpty(backDownFrames, backDownRightFrames);
                case RideDroneFacing.DownRight: return backDownRightFrames;
                case RideDroneFacing.UpRight: return backUpRightFrames;
                case RideDroneFacing.Up: return SelectNonEmpty(backUpFrames, backUpRightFrames);
                default: return backRightFrames;
            }
        }

        private Sprite[] GetFrontFrames(RideDroneFacing facing, bool boost)
        {
            Sprite[] boostFrames = null;
            if (boost)
            {
                switch (facing)
                {
                    case RideDroneFacing.Down: boostFrames = SelectNonEmpty(boostFrontDownFrames, boostFrontDownRightFrames); break;
                    case RideDroneFacing.DownRight: boostFrames = boostFrontDownRightFrames; break;
                    case RideDroneFacing.UpRight: boostFrames = boostFrontUpRightFrames; break;
                    case RideDroneFacing.Up: boostFrames = SelectNonEmpty(boostFrontUpFrames, boostFrontUpRightFrames); break;
                    default: boostFrames = boostFrontRightFrames; break;
                }
            }
            if (boostFrames != null && boostFrames.Length > 0) return boostFrames;

            switch (facing)
            {
                case RideDroneFacing.Down: return SelectNonEmpty(frontDownFrames, frontDownRightFrames);
                case RideDroneFacing.DownRight: return frontDownRightFrames;
                case RideDroneFacing.UpRight: return frontUpRightFrames;
                case RideDroneFacing.Up: return SelectNonEmpty(frontUpFrames, frontUpRightFrames);
                default: return frontRightFrames;
            }
        }

        private Sprite[] GetFlameFrames(RideDroneFacing facing)
        {
            switch (facing)
            {
                case RideDroneFacing.Down: return SelectNonEmpty(flameDownFrames, flameDownRightFrames);
                case RideDroneFacing.DownRight: return flameDownRightFrames;
                case RideDroneFacing.UpRight: return flameUpRightFrames;
                case RideDroneFacing.Up: return SelectNonEmpty(flameUpFrames, flameUpRightFrames);
                default: return flameRightFrames;
            }
        }

        private Sprite[] GetShieldGlowBackFrames(RideDroneFacing facing, bool boost)
        {
            if (boost)
            {
                switch (facing)
                {
                    case RideDroneFacing.Down: return SelectNonEmpty(shieldGlowBoostBackDownFrames, shieldGlowBoostBackDownRightFrames);
                    case RideDroneFacing.DownRight: return shieldGlowBoostBackDownRightFrames;
                    case RideDroneFacing.UpRight: return shieldGlowBoostBackUpRightFrames;
                    case RideDroneFacing.Up: return SelectNonEmpty(shieldGlowBoostBackUpFrames, shieldGlowBoostBackUpRightFrames);
                    default: return shieldGlowBoostBackRightFrames;
                }
            }

            switch (facing)
            {
                case RideDroneFacing.Down: return SelectNonEmpty(shieldGlowBaseBackDownFrames, shieldGlowBaseBackDownRightFrames);
                case RideDroneFacing.DownRight: return shieldGlowBaseBackDownRightFrames;
                case RideDroneFacing.UpRight: return shieldGlowBaseBackUpRightFrames;
                case RideDroneFacing.Up: return SelectNonEmpty(shieldGlowBaseBackUpFrames, shieldGlowBaseBackUpRightFrames);
                default: return shieldGlowBaseBackRightFrames;
            }
        }

        private Sprite[] GetShieldGlowFrontFrames(RideDroneFacing facing, bool boost)
        {
            if (boost)
            {
                switch (facing)
                {
                    case RideDroneFacing.Down: return SelectNonEmpty(shieldGlowBoostFrontDownFrames, shieldGlowBoostFrontDownRightFrames);
                    case RideDroneFacing.DownRight: return shieldGlowBoostFrontDownRightFrames;
                    case RideDroneFacing.UpRight: return shieldGlowBoostFrontUpRightFrames;
                    case RideDroneFacing.Up: return SelectNonEmpty(shieldGlowBoostFrontUpFrames, shieldGlowBoostFrontUpRightFrames);
                    default: return shieldGlowBoostFrontRightFrames;
                }
            }

            switch (facing)
            {
                case RideDroneFacing.Down: return SelectNonEmpty(shieldGlowBaseFrontDownFrames, shieldGlowBaseFrontDownRightFrames);
                case RideDroneFacing.DownRight: return shieldGlowBaseFrontDownRightFrames;
                case RideDroneFacing.UpRight: return shieldGlowBaseFrontUpRightFrames;
                case RideDroneFacing.Up: return SelectNonEmpty(shieldGlowBaseFrontUpFrames, shieldGlowBaseFrontUpRightFrames);
                default: return shieldGlowBaseFrontRightFrames;
            }
        }

        private Sprite[] GetDashGhostFrames(bool boost, RideDroneFacing facing)
        {
            if (boost)
            {
                switch (facing)
                {
                    case RideDroneFacing.Down: return SelectNonEmpty(dashGhostBoostDownFrames, dashGhostBoostDownRightFrames);
                    case RideDroneFacing.DownRight: return dashGhostBoostDownRightFrames;
                    case RideDroneFacing.UpRight: return dashGhostBoostUpRightFrames;
                    case RideDroneFacing.Up: return SelectNonEmpty(dashGhostBoostUpFrames, dashGhostBoostUpRightFrames);
                    default: return dashGhostBoostRightFrames;
                }
            }

            switch (facing)
            {
                case RideDroneFacing.Down: return SelectNonEmpty(dashGhostBaseDownFrames, dashGhostBaseDownRightFrames);
                case RideDroneFacing.DownRight: return dashGhostBaseDownRightFrames;
                case RideDroneFacing.UpRight: return dashGhostBaseUpRightFrames;
                case RideDroneFacing.Up: return SelectNonEmpty(dashGhostBaseUpFrames, dashGhostBaseUpRightFrames);
                default: return dashGhostBaseRightFrames;
            }
        }

        private void EnsureDashEffectHost()
        {
            if (dashEffectHost != null) return;
            Material mat = backRenderer != null ? backRenderer.sharedMaterial : null;
            dashEffectHost = RideDroneDashEffectHost.Create(
                new RideDroneDashEffectHost.SceneReferenceAnchor(gameObject.scene),
                mat);
        }

        private void DestroyDashEffectHost()
        {
            isDashGhostTracking = false;
            if (dashEffectHost == null) return;
            dashEffectHost.ClearAll();
            if (Application.isPlaying) Destroy(dashEffectHost.gameObject);
            else DestroyImmediate(dashEffectHost.gameObject);
            dashEffectHost = null;
        }

        private Vector2 ResolveShotDirection(Vector2 fallbackDirection, Vector3 targetPosition, Transform activeMuzzle)
        {
            Vector2 fallback = fallbackDirection.sqrMagnitude > 0.0001f
                ? fallbackDirection.normalized
                : (currentFlipX ? Vector2.left : Vector2.right);

            Vector2 playerPos = ResolveOwnerPosition();
            Vector2 playerToMouse = (Vector2)targetPosition - playerPos;
            if (playerToMouse.sqrMagnitude <= 0.0001f)
            {
                return fallback;
            }

            Vector2 playerToMouseDir = playerToMouse.normalized;
            Vector2 muzzleCenter = ResolveMuzzleMidpoint(playerPos);
            Vector2 centerToMouse = (Vector2)targetPosition - muzzleCenter;
            float centerToMouseDist = centerToMouse.magnitude;

            bool tooClose = centerToMouseDist <= minMuzzleAimDistance;
            bool oppositeDirection = Vector2.Dot(centerToMouse, playerToMouseDir) <= 0f;
            Vector2 baseDir = (tooClose || oppositeDirection) ? playerToMouseDir : (centerToMouse / centerToMouseDist);

            float signedDeviation = Vector2.SignedAngle(playerToMouseDir, baseDir);
            if (Mathf.Abs(signedDeviation) > MaxBaseAimDeviationDegrees)
            {
                float clampedRad = Mathf.Sign(signedDeviation) * MaxBaseAimDeviationDegrees * Mathf.Deg2Rad;
                float cos = Mathf.Cos(clampedRad);
                float sin = Mathf.Sin(clampedRad);
                baseDir = new Vector2(
                    playerToMouseDir.x * cos - playerToMouseDir.y * sin,
                    playerToMouseDir.x * sin + playerToMouseDir.y * cos).normalized;
            }

            if (shotConvergeDistance <= 0.0001f)
            {
                return baseDir;
            }

            float convergeDist = Mathf.Max(shotConvergeDistance, centerToMouseDist);
            Vector2 convergeTarget = muzzleCenter + baseDir * convergeDist;
            Vector2 muzzlePos = activeMuzzle != null ? (Vector2)activeMuzzle.position : muzzleCenter;
            Vector2 muzzleToTarget = convergeTarget - muzzlePos;
            if (muzzleToTarget.sqrMagnitude <= 0.0001f || Vector2.Dot(muzzleToTarget, baseDir) <= 0f)
            {
                return baseDir;
            }

            return muzzleToTarget.normalized;
        }

        private Vector2 ResolveMuzzleMidpoint(Vector2 fallbackPos)
        {
            Transform left = IsCloneWeapon && cloneMuzzleOwner != null ? cloneMuzzleOwner.LeftMuzzle : leftMuzzle;
            Transform right = IsCloneWeapon && cloneMuzzleOwner != null ? cloneMuzzleOwner.RightMuzzle : rightMuzzle;
            if (left != null && right != null)
            {
                return ((Vector2)left.position + (Vector2)right.position) * 0.5f;
            }
            if (left != null) return left.position;
            if (right != null) return right.position;
            return fallbackPos;
        }

        private Vector2 ResolveOwnerPosition()
        {
            if (ownerCombat != null) return ownerCombat.transform.position;
            if (playerManager != null) return playerManager.transform.position;
            return transform.position;
        }

        private void EnforceLocalOriginPose()
        {
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        private void CacheOwnerReferences()
        {
            if (ownerCombat == null) ownerCombat = GetComponentInParent<PlayerCombat>();
            if (eightDirectionSprite == null) eightDirectionSprite = GetComponentInParent<PlayerEightDirectionSprite>();
            if (ownerController == null) ownerController = GetComponentInParent<PlayerController>();
            if (ownerRigidbody == null) ownerRigidbody = GetComponentInParent<Rigidbody2D>();
            if (ownerSpriteRenderer == null && ownerCombat != null)
            {
                ownerSpriteRenderer = ownerCombat.GetComponent<SpriteRenderer>();
            }
        }

        private void CacheChildReferences()
        {
            if (shadowRenderer == null)
            {
                Transform child = transform.Find("Shadow");
                if (child != null) shadowRenderer = child.GetComponent<SpriteRenderer>();
            }
            if (flameRenderer == null)
            {
                Transform child = transform.Find("Flame");
                if (child != null) flameRenderer = child.GetComponent<SpriteRenderer>();
            }
            if (backRenderer == null)
            {
                Transform child = transform.Find("Back");
                if (child != null) backRenderer = child.GetComponent<SpriteRenderer>();
            }
            if (shieldGlowBackRenderer == null)
            {
                Transform child = transform.Find("ShieldGlowBack");
                if (child != null) shieldGlowBackRenderer = child.GetComponent<SpriteRenderer>();
            }
            if (frontRenderer == null)
            {
                Transform child = transform.Find("Front");
                if (child != null) frontRenderer = child.GetComponent<SpriteRenderer>();
            }
            if (shieldGlowFrontRenderer == null)
            {
                Transform child = transform.Find("ShieldGlowFront");
                if (child != null) shieldGlowFrontRenderer = child.GetComponent<SpriteRenderer>();
            }
            if (leftMuzzle == null) leftMuzzle = transform.Find("LeftMuzzle");
            if (rightMuzzle == null) rightMuzzle = transform.Find("RightMuzzle");
            if (shadowSprite == null && shadowRenderer != null) shadowSprite = shadowRenderer.sprite;
            CacheFlameBaseOrderIfNeeded();
        }

        private void CacheFlameBaseOrderIfNeeded()
        {
            if (hasCachedFlameBaseOrder || flameRenderer == null || backRenderer == null) return;
            flameBaseRelativeToBackOrder = flameRenderer.sortingOrder - backRenderer.sortingOrder;
            hasCachedFlameBaseOrder = true;
        }

        private void ApplyFlameSortingAndPosition(bool flameInFront)
        {
            if (flameRenderer == null) return;
            CacheFlameBaseOrderIfNeeded();

            if (flameInFront)
            {
                int frontTopOrder = backRenderer != null ? backRenderer.sortingOrder : flameRenderer.sortingOrder;
                if (frontRenderer != null && frontRenderer.sortingOrder > frontTopOrder)
                {
                    frontTopOrder = frontRenderer.sortingOrder;
                }
                if (shieldGlowFrontRenderer != null && shieldGlowFrontRenderer.sortingOrder > frontTopOrder)
                {
                    frontTopOrder = shieldGlowFrontRenderer.sortingOrder;
                }
                flameRenderer.sortingOrder = frontTopOrder + 1;
                flameRenderer.transform.localPosition = new Vector3(0f, currentVerticalOffset, 0f);
            }
            else
            {
                if (backRenderer != null)
                {
                    flameRenderer.sortingOrder = backRenderer.sortingOrder + flameBaseRelativeToBackOrder;
                }
                flameRenderer.transform.localPosition = new Vector3(0f, currentVerticalOffset + SubOrderYEpsilon, 0f);
            }
        }

        private void AcquireMountPose()
        {
            if (IsCloneWeapon) return;
            CacheOwnerReferences();
            eightDirectionSprite?.SetMountPose(this, true, bobAmplitude, bobPeriod);
        }

        private void ReleaseMountPose()
        {
            if (IsCloneWeapon) return;
            eightDirectionSprite?.SetMountPose(this, false);
        }

        private void SubscribePlayerDeath()
        {
            if (IsCloneWeapon || isDeathSubscribed) return;
            PlayerHealth.OnPlayerDied += HandlePlayerDied;
            isDeathSubscribed = true;
        }

        private void UnsubscribePlayerDeath()
        {
            if (!isDeathSubscribed) return;
            PlayerHealth.OnPlayerDied -= HandlePlayerDied;
            isDeathSubscribed = false;
        }

        private void HandlePlayerDied()
        {
            if (this == null)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
                isDeathSubscribed = false;
                return;
            }
            if (IsCloneWeapon) return;
            CancelPendingProjectileSpawns();
            recoilSide = RecoilSide.None;
            recoilElapsed = 0f;
            currentVerticalOffset = 0f;
            ClearDashEffects();
            ReleaseMountPose();
        }

        private void OnEnable()
        {
            if (IsCloneWeapon || !initialized) return;
            SubscribePlayerDeath();
            SubscribePlayerStatsChanged();
            AcquireMountPose();
            InvalidateRelicRuntimeCache();
            ResolveRelicRuntime()?.NotifyMountedWeaponVisualSync(this);
            SyncPoseAndVisuals(0f);
            RequestPoolPrewarm();
        }

        private void OnDisable()
        {
            CancelPendingProjectileSpawns();
            recoilSide = RecoilSide.None;
            recoilElapsed = 0f;
            currentVerticalOffset = 0f;
            ClearDashEffects();
            UnsubscribePlayerDeath();
            UnsubscribePlayerStatsChanged();
            InvalidateRelicRuntimeCache();
            lastPrewarmProjPrefab = null;
            lastPrewarmMuzzlePrefab = null;
            lastPrewarmHitPrefab = null;
            lastPrewarmProjTarget = 0;
            lastPrewarmHitTarget = 0;
            lastPrewarmMuzzleTarget = 0;
            ReleaseMountPose();
        }

        private void OnDestroy()
        {
            DestroyDashEffectHost();
            UnsubscribePlayerDeath();
            UnsubscribePlayerStatsChanged();
            InvalidateRelicRuntimeCache();
            ReleaseMountPose();
        }

        public static RideDroneFacing MapDirectionIndexToFacing(int directionIndex, ref bool flipX)
        {
            int normalized = ((directionIndex % 8) + 8) % 8;
            switch (normalized)
            {
                case 0:
                    flipX = false;
                    return RideDroneFacing.Down;
                case 1:
                    flipX = false;
                    return RideDroneFacing.DownRight;
                case 2:
                    flipX = false;
                    return RideDroneFacing.Right;
                case 3:
                    flipX = false;
                    return RideDroneFacing.UpRight;
                case 4:
                    flipX = false;
                    return RideDroneFacing.Up;
                case 5:
                    flipX = true;
                    return RideDroneFacing.UpRight;
                case 6:
                    flipX = true;
                    return RideDroneFacing.Right;
                default: // 7 (좌하)
                    flipX = true;
                    return RideDroneFacing.DownRight;
            }
        }

        private static int ToDirectionIndex(float angle)
        {
            int index = Mathf.RoundToInt((angle + 90f) / 45f);
            return ((index % 8) + 8) % 8;
        }
    }
}
