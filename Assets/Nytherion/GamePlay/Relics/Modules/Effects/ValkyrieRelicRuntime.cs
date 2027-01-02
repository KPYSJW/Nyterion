using System;
using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Dungeon;
using Nytherion.GamePlay.Skills;
using Nytherion.UI.HUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 발키리 전용 유물 4종(쌍발 추진기·폭탄 투하기·보호막 발생기·집속 수정)의
    /// 플레이어 단위 런타임 상태를 통합 관리합니다.
    /// 유물 레벨 변동이나 재계산으로 같은 프레임에 Remove→Apply가 호출되어도
    /// 쿨타임·실드 비율·활성 로봇이 공짜로 초기화되거나 중복되지 않게 유지합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieRelicRuntime : MonoBehaviour
    {
        private const float TeleportRoomResetDistanceSqr = 36f; // 6유닛 이상 순간이동 시 방 이동 정리 보조
        private const float CombatEnemyFallbackSearchRadius = 18f;
        private readonly List<Collider2D> combatCheckResults = new List<Collider2D>(32);

        private PlayerManager playerManager;
        private PlayerCombat playerCombat;
        private PlayerHealth playerHealth;
        private PlayerController playerController;
        private PlayerEightDirectionSprite eightDirectionSprite;
        private SpriteRenderer playerSprite;
        private SortingGroup playerSortingGroup;
        private DungeonManager dungeonManager;

        // 대상별 구독 상태를 따로 추적해 참조가 늦게 생기거나 교체돼도 이전 대상을 해제하고 새 대상을 구독합니다.
        private PlayerManager subscribedPlayerManager;
        private PlayerCombat subscribedPlayerCombat;
        private PlayerHealth subscribedShieldHealth;
        private PlayerHealth displayedShieldHealth;
        private DungeonManager subscribedDungeonManager;
        private bool subscribedPlayerDeath;
        private bool subscribedPlayerHealthChanged;
        private float lastObservedMaxHealth = -1f;

        private Vector3 lastPlayerPosition;
        private bool hasLastPlayerPosition;

        // === B1. 쌍발 추진기 (DroneThruster) ===
        private object thrusterSource;
        private bool thrusterActive;
        private bool thrusterPendingRemove;
        private float thrusterMoveSpeedPct;
        private float thrusterDashCooldownPct;
        private float thrusterMountedMoveSpeedPct;
        private float thrusterMountedDashDistancePct;
        private readonly List<StatModifier> appliedThrusterModifiers = new List<StatModifier>(4);

        // === B2. 폭탄 투하기 (DroneBombBay) ===
        private object bombBaySource;
        private bool bombBayActive;
        private bool bombBayPendingRemove;
        private GameObject bombBotPrefab;
        private GameObject bombExplosionPrefab;
        private float bombDamageRatio;
        private float bombSpawnInterval = 8f;
        private float bombLifetime = 12f;
        private float bombSearchRadius = 5f;
        private float bombLeashRadius = 7f;
        private float bombFollowStart = 1.6f;
        private float bombFollowStop = 0.9f;
        private float bombExplosionRadius = 1.2f;
        private float bombArmDuration = 0.55f;
        private int bombBaseMaxCount = 2;
        private int bombMountedMaxCount = 3;
        private float bombSpawnTimer;
        private int bombSpawnSideToggle;
        private readonly List<ValkyrieBombBot> activeBombBots = new List<ValkyrieBombBot>(4);

        // === B3. 보호막 발생기 (DroneShieldCore) ===
        private object shieldSource;
        private bool shieldEquipped;
        private bool shieldPendingRemove;
        private GameObject shieldVfxPrefab;
        private float shieldBaseMaxHpRatio;
        private float shieldMountedCapacityMult = 1.5f;
        private float shieldBaseRegenDelay = 10f;
        private float shieldMountedRegenDelay = 7f;
        private float shieldMax;
        private float shieldCurrent;
        private float shieldRegenRemaining;
        private float shieldActiveRegenTotal = 10f;
        private bool shieldIsUp;
        private ValkyrieShieldVFX shieldVfxInstance;
        private Sprite shieldBarSprite;
        private BubbleShieldHitEffect shieldHitEffectPrefab;
        private AudioClip shieldHitSound;
        private float shieldHitSoundVolume = 0.46f;
        private float shieldHitSurfaceRadius = 0.21875f;
        private float shieldBoostHitSurfaceRadius = 0.265625f;
        private float shieldHitEffectScale = 1.5f;
        private readonly List<BubbleShieldHitEffect> shieldHitEffects = new List<BubbleShieldHitEffect>(4);
        private AudioSource shieldHitAudioSource;
        private float lastShieldHitSoundTime = float.NegativeInfinity;
        private int shieldHitEffectPlayCount;

        // === B4. 집속 수정 (DroneFocusCrystal) ===
        private object crystalSource;
        private bool crystalActive;
        private bool crystalPendingRemove;
        private GameObject laserVfxPrefab;
        private float crystalBaseCooldown = 5f;
        private float crystalMountedCooldown = 3.5f;
        private float crystalBeamDuration = 0.6f;
        private float crystalTickInterval = 0.1f;
        private float crystalDamageRatio = 0.35f;
        private float crystalMountedDamageMult = 1.25f;
        private float crystalBeamLength = 7f;
        private float crystalBeamWidth = 0.4f;
        private float crystalUnmountedOffset = 0.4f;
        private float laserCooldownRemaining;
        private Vector2 lastLaserAimDirection = Vector2.right;
        private ValkyrieLaser laserInstance;
        private int laserFireCount;

        // === B5. 연발 급탄기 (DroneBurstFeeder) ===
        private object burstFeederSource;
        private bool burstFeederActive;
        private bool burstFeederPendingRemove;
        private int burstShotsPerMuzzle = 1;
        private float burstDamageMultiplier = 1f;
        private float burstBaseShotInterval = 0.045f;
        private float burstCooldownFillRatio = 0.8f;

        // === B6. 플라즈마 탄창 (DronePlasmaMagazine) ===
        private object plasmaMagazineSource;
        private bool plasmaMagazineActive;
        private bool plasmaMagazinePendingRemove;
        private GameObject plasmaProjectilePrefab;
        private GameObject plasmaMuzzlePrefab;
        private float plasmaDirectDamageMultiplier = 1f;
        private float plasmaExplosionDamageRatio;
        private float plasmaExplosionRadius = 0.8f;

        // === B7. 회전 총열 (DroneRotaryBarrel) ===
        private const float RotaryHeatSmokeInterval = 0.14f;
        private const float RotaryHeatSmokeStartYOffset = 0.15f;
        private const float RotaryHeatStageHysteresis = 0.03f;
        private static readonly float[] RotaryHeatStageThresholds = { 0.2f, 0.5f, 0.8f };

        private object rotaryBarrelSource;
        private bool rotaryBarrelActive;
        private bool rotaryBarrelPendingRemove;
        private GameObject gatlingProjectilePrefab;
        private GameObject gatlingMuzzlePrefab;
        private Sprite[] gatlingCasingFrames;
        private float rotaryDamageMultiplier = 1f;
        private float rotaryMaxFireRateMultiplier = 2.5f;
        private float rotarySpinUpDuration = 1.2f;
        private float rotarySpinDownDuration = 0.6f;
        private float rotaryHeatUpDuration = 5f;
        private float rotaryCoolDownDuration = 1.5f;
        private float rotaryOverheatDuration = 1.8f;
        private float rotaryMaxHeatDamageMultiplier = 1.3f;
        private Sprite[] rotaryHeatSmokeFrames;
        private GameObject rotaryHeatGaugeHudPrefab;
        private GameObject rotaryHeatBarPrefab;
        private float rotaryHeat;
        private bool rotaryOverheated;
        private float rotaryOverheatRemaining;
        private int rotaryHeatStage;
        private float rotaryTimeSinceLastShot = float.PositiveInfinity;
        private float rotaryHoldWindow = 0.25f;
        private float rotaryHeatSmokeTimer;
        private bool rotaryHeatSmokeNextLeft = true;
        private int rotaryHeatSmokeSetCounter;
        private ValkyrieHeatSmokeHost heatSmokeHost;
        private ValkyrieHeatGaugeHUD heatGaugeHudInstance;
        private ValkyrieHeatBar heatBarInstance;

        // === B8. 유도 미사일 (DroneGuidedMissile) ===
        private object guidedMissileSource;
        private bool guidedMissileActive;
        private bool guidedMissilePendingRemove;
        private GameObject guidedMissilePrefab;
        private GameObject guidedMissileExplosionPrefab;
        private Sprite[] guidedMissileSmokeFrames;
        private float missileDamageMultiplier = 1.5f;
        private float missileSalvoInterval = 5f;
        private int missileCountPerSalvo = 4;
        private float missileShotInterval = 0.1f;
        private float missileExplosionRadius = 0.6f;
        private float missileLifetime = 4f;
        private float missileCooldownTimer;
        private bool missilePodEmpty;
        private int missileSalvoRemaining;
        private int missileSalvoShotIndex;
        private float missileSalvoShotTimer;
        private readonly List<Transform> missileSalvoTargets = new List<Transform>(8);
        private readonly List<ValkyrieGuidedMissile> activeGuidedMissiles = new List<ValkyrieGuidedMissile>(8);
        private readonly List<EnemyBase> roomEnemyCandidates = new List<EnemyBase>(32);
        private ValkyrieMissileSmokeHost missileSmokeHost;
        private int totalGuidedMissilesFired;

        // === B9. 공군 세트 (AirForceSeries) ===
        private object airForceSetSource;
        private bool airForceSetActive;
        private bool airForceSetPendingRemove;
        private float airForceMoveSpeedBonus;
        private float airForceAttackDamageBonus;
        private StatModifier appliedAirForceMoveSpeedMod;
        private StatModifier appliedAirForceAttackDamageMod;

        // === B10. 조종기 (DroneController) ===
        private object droneControllerSource;
        private bool droneControllerActive;
        private bool droneControllerPendingRemove;
        private int droneControllerEscortCount;
        private float droneControllerDamageRatio = ValkyrieEscortDrone.BaseDamageRatio;
        private GameObject escortDronePrefab;
        private GameObject escortProjectilePrefab;
        private GameObject escortPlasmaProjectilePrefab;
        private GameObject escortMuzzlePrefab;
        private GameObject escortPlasmaMuzzlePrefab;
        private readonly List<ValkyrieEscortDrone> activeEscortDrones = new List<ValkyrieEscortDrone>(2);
        private bool escortsSnapPending;
        private Vector3 lastEscortPlayerPos;
        private bool hasLastEscortPlayerPos;
        private bool? verificationEscortAttackHeldOverride;
        private Vector3? verificationEscortAimWorldOverride;
        private ValkyrieEmergencyRuntime emergencyRuntime;

        private bool lastMountedState;

        private bool IsAirForcePreservedForEmergency
        {
            get
            {
                if (emergencyRuntime == null) emergencyRuntime = GetComponent<ValkyrieEmergencyRuntime>();
                return emergencyRuntime != null && emergencyRuntime.ShouldPreserveAirForce;
            }
        }

        private bool IsAirForceMoveSpeedEffective => airForceSetActive && (IsMounted || IsAirForcePreservedForEmergency);
        private bool IsAirForceAttackDamageEffective => airForceSetActive && IsMounted;
        private bool IsEscortDroneEffective => droneControllerActive && (IsMounted || IsAirForcePreservedForEmergency);

        public void NotifyEmergencyStateChanged()
        {
            RefreshAirForceModifiers();
            SyncEscortDrones();
            SyncRotaryHeatPresentation();
        }

        public void ResetMissileSalvoForEmergencyRemount()
        {
            DespawnAllGuidedMissilesWithoutExplosion();
            missileCooldownTimer = 0f;
            missilePodEmpty = false;
            SyncDroneVisuals();
        }

        public bool IsMounted => GetMountedDrone() != null;
        public bool IsThrusterActive => thrusterActive;
        public bool IsBombBayActive => bombBayActive;
        public bool IsShieldEquipped => shieldEquipped;
        public bool IsShieldUp => shieldEquipped && IsMounted && shieldIsUp && shieldCurrent > 0f;
        public float CurrentShield => shieldCurrent;
        public float MaxShield => shieldMax;
        public float ShieldRegenRemaining => shieldRegenRemaining;
        public int ActiveBombBotCount => activeBombBots.Count;
        public int EffectiveMaxBombBots => IsMounted ? bombMountedMaxCount : 0;
        public float BombSpawnTimer => bombSpawnTimer;
        public float LaserCooldownRemaining => laserCooldownRemaining;
        public int LaserFireCount => laserFireCount;
        public ValkyrieShieldVFX ShieldVfxInstance => shieldVfxInstance;
        public Sprite ShieldBarSprite => shieldBarSprite;
        public int ShieldHitEffectPlayCount => shieldHitEffectPlayCount;
        public IReadOnlyList<BubbleShieldHitEffect> ShieldHitEffects => shieldHitEffects;
        public ValkyrieLaser LaserInstance => laserInstance;
        public IReadOnlyList<ValkyrieBombBot> ActiveBombBots => activeBombBots;

        public bool IsBurstFeederActive => burstFeederActive;
        public int BurstShotsPerMuzzle => burstFeederActive ? burstShotsPerMuzzle : 1;
        public float BurstDamageMultiplier => burstFeederActive ? burstDamageMultiplier : 1f;
        public float BurstBaseShotInterval => burstBaseShotInterval;
        public float BurstCooldownFillRatio => burstCooldownFillRatio;

        public bool IsPlasmaMagazineActive => plasmaMagazineActive;
        public GameObject PlasmaProjectilePrefab => plasmaMagazineActive ? plasmaProjectilePrefab : null;
        public GameObject PlasmaMuzzlePrefab => plasmaMagazineActive ? plasmaMuzzlePrefab : null;
        public float PlasmaDirectDamageMultiplier => plasmaMagazineActive ? plasmaDirectDamageMultiplier : 1f;
        public float PlasmaExplosionDamageRatio => plasmaMagazineActive ? plasmaExplosionDamageRatio : 0f;
        public float PlasmaExplosionRadius => plasmaExplosionRadius;

        public bool IsRotaryBarrelActive => rotaryBarrelActive;
        public GameObject GatlingProjectilePrefab => rotaryBarrelActive ? gatlingProjectilePrefab : null;
        public GameObject GatlingMuzzlePrefab => rotaryBarrelActive ? gatlingMuzzlePrefab : null;
        public Sprite[] GatlingCasingFrames => rotaryBarrelActive ? gatlingCasingFrames : null;
        public float RotaryDamageMultiplier => rotaryBarrelActive ? rotaryDamageMultiplier : 1f;
        public float RotaryMaxFireRateMultiplier => rotaryMaxFireRateMultiplier;
        public float RotarySpinUpDuration => rotarySpinUpDuration;
        public float RotarySpinDownDuration => rotarySpinDownDuration;
        public float RotaryHeatUpDuration => rotaryHeatUpDuration;
        public float RotaryCoolDownDuration => rotaryCoolDownDuration;
        public float RotaryOverheatDuration => rotaryOverheatDuration;
        public float RotaryMaxHeatDamageMultiplier => rotaryMaxHeatDamageMultiplier;
        public float RotaryHeat => rotaryBarrelActive ? rotaryHeat : 0f;
        public bool IsRotaryOverheated => rotaryBarrelActive && rotaryOverheated;
        public float RotaryOverheatRemaining => rotaryBarrelActive && rotaryOverheated ? rotaryOverheatRemaining : 0f;
        public int RotaryHeatStage => rotaryBarrelActive ? rotaryHeatStage : 0;
        public float CurrentRotaryHeatDamageMultiplier => rotaryBarrelActive
            ? Mathf.Lerp(1f, rotaryMaxHeatDamageMultiplier, Mathf.Clamp01(rotaryHeat))
            : 1f;
        public ValkyrieHeatSmokeHost HeatSmokeHost => heatSmokeHost;
        public ValkyrieHeatGaugeHUD HeatGaugeHudInstance => heatGaugeHudInstance;
        public ValkyrieHeatBar HeatBarInstance => heatBarInstance;

        public bool IsGuidedMissileActive => guidedMissileActive;
        public bool IsMissilePodEmpty => guidedMissileActive && missilePodEmpty;
        public float MissileCooldownTimer => missileCooldownTimer;
        public int ActiveGuidedMissileCount => activeGuidedMissiles.Count;
        public IReadOnlyList<ValkyrieGuidedMissile> ActiveGuidedMissiles => activeGuidedMissiles;
        public ValkyrieMissileSmokeHost MissileSmokeHost => missileSmokeHost;
        public int TotalGuidedMissilesFired => totalGuidedMissilesFired;
        public int MissileSalvoRemaining => missileSalvoRemaining;

        public bool IsAirForceSetActive => airForceSetActive;
        public float AirForceMoveSpeedBonus => airForceSetActive ? airForceMoveSpeedBonus : 0f;
        public float AirForceAttackDamageBonus => airForceSetActive ? airForceAttackDamageBonus : 0f;
        public bool IsDroneControllerActive => droneControllerActive;
        public float DroneControllerDamageRatio => droneControllerActive ? droneControllerDamageRatio : 0f;
        public int TargetEscortDroneCount => IsEscortDroneEffective ? droneControllerEscortCount : 0;
        public int ActiveEscortDroneCount => activeEscortDrones.Count;
        public IReadOnlyList<ValkyrieEscortDrone> ActiveEscortDrones => activeEscortDrones;

        public static ValkyrieRelicRuntime GetOrCreate(PlayerManager owner)
        {
            if (owner == null) return null;
            ValkyrieRelicRuntime runtime = owner.GetComponent<ValkyrieRelicRuntime>();
            if (runtime == null) runtime = owner.gameObject.AddComponent<ValkyrieRelicRuntime>();
            runtime.BindOwner(owner);
            return runtime;
        }

        public static float GetPlayerAttackPower(PlayerManager owner)
        {
            if (owner == null) return 0f;
            WeaponBase weapon = owner.PlayerCombat != null ? owner.PlayerCombat.currentWeapon : null;
            if (weapon != null && weapon.weaponData != null && weapon.weaponData.damage > 0f)
            {
                return Mathf.Max(0f, weapon.weaponData.damage * weapon.CurrentDamageMultiplier);
            }
            return owner.currentPlayerData != null ? Mathf.Max(0f, owner.currentPlayerData.rangedDamage) : 0f;
        }

        public void BindOwner(PlayerManager owner)
        {
            if (owner == null) return;
            playerManager = owner;
            RefreshOwnerComponentReferences();

            if (!hasLastPlayerPosition)
            {
                lastPlayerPosition = owner.transform.position;
                hasLastPlayerPosition = true;
            }

            SyncSubscriptions();
            lastMountedState = IsMounted;
            GetMountedDrone()?.BindRelicRuntime(this);
        }

        private void RefreshOwnerComponentReferences()
        {
            if (playerManager == null) playerManager = GetComponent<PlayerManager>();
            if (playerManager == null) return;

            PlayerCombat resolvedCombat = playerManager.PlayerCombat != null
                ? playerManager.PlayerCombat
                : playerManager.GetComponent<PlayerCombat>();
            if (resolvedCombat != null) playerCombat = resolvedCombat;

            PlayerHealth resolvedHealth = playerManager.playerHealth != null
                ? playerManager.playerHealth
                : playerManager.GetComponent<PlayerHealth>();
            if (resolvedHealth != null) playerHealth = resolvedHealth;

            if (eightDirectionSprite == null) eightDirectionSprite = playerManager.GetComponent<PlayerEightDirectionSprite>();
            if (playerSprite == null) playerSprite = playerManager.GetComponent<SpriteRenderer>();
            if (playerController == null) playerController = playerManager.GetComponent<PlayerController>();
            if (playerSortingGroup == null) playerSortingGroup = playerManager.GetComponent<SortingGroup>();

            DungeonManager resolvedDungeon = playerManager.DungeonManager;
            if (resolvedDungeon != null) dungeonManager = resolvedDungeon;
        }

        /// <summary>
        /// 테스트나 외부 초기화에서 DungeonManager를 직접 주입할 때 즉시 재구독합니다.
        /// </summary>
        public void SetDungeonManager(DungeonManager targetDungeon)
        {
            dungeonManager = targetDungeon;
            SyncSubscriptions();
        }

        public void NotifyMountedWeaponVisualSync(ValkyrieWeapon drone)
        {
            if (drone == null || drone.IsCloneWeapon) return;
            drone.BindRelicRuntime(this);
            drone.SetThrusterVisualActive(thrusterActive);
            drone.SetShieldGlowActive(IsShieldUp);
            drone.SetArmsVisualState(rotaryBarrelActive, guidedMissileActive, IsMissilePodEmpty);
            drone.SetRotaryHeatStage(rotaryBarrelActive ? rotaryHeatStage : 0);
            SyncRotaryHeatPresentation();
        }

        // ============================================================
        // B1. 쌍발 추진기 (DroneThruster)
        // ============================================================
        public void ApplyThruster(
            object source,
            float moveSpeedPct,
            float dashCooldownPct,
            float mountedMoveSpeedPct,
            float mountedDashDistancePct)
        {
            thrusterSource = source;
            thrusterActive = true;
            thrusterPendingRemove = false;
            thrusterMoveSpeedPct = Mathf.Max(0f, moveSpeedPct);
            thrusterDashCooldownPct = Mathf.Max(0f, dashCooldownPct);
            thrusterMountedMoveSpeedPct = Mathf.Max(0f, mountedMoveSpeedPct);
            thrusterMountedDashDistancePct = Mathf.Max(0f, mountedDashDistancePct);

            RefreshThrusterModifiers();
            SyncDroneVisuals();
        }

        public void RequestRemoveThruster(object source)
        {
            if (thrusterSource != source) return;
            thrusterPendingRemove = true;
        }

        private void CompleteRemoveThruster()
        {
            thrusterSource = null;
            thrusterActive = false;
            thrusterPendingRemove = false;
            RefreshThrusterModifiers();
            SyncDroneVisuals();
        }

        private void RefreshThrusterModifiers()
        {
            if (playerManager == null) return;
            for (int i = 0; i < appliedThrusterModifiers.Count; i++)
            {
                playerManager.RemoveTemporaryStatModifier(appliedThrusterModifiers[i]);
            }
            appliedThrusterModifiers.Clear();

            // 쌍발 추진기는 발키리를 장착 중일 때만 작동합니다.
            if (!thrusterActive || !isActiveAndEnabled || !IsMounted) return;

            float totalMoveSpeed = thrusterMoveSpeedPct + thrusterMountedMoveSpeedPct;
            if (totalMoveSpeed > 0f)
            {
                AddThrusterModifier(StatType.MoveSpeed, totalMoveSpeed, true);
            }
            if (thrusterDashCooldownPct > 0f)
            {
                AddThrusterModifier(StatType.DashCooldown, -thrusterDashCooldownPct, true);
            }
            if (thrusterMountedDashDistancePct > 0f)
            {
                // PlayerManager.EffectiveDashDistance는 dashDuration 비율을 대시 거리에 반영합니다.
                AddThrusterModifier(StatType.DashDuration, thrusterMountedDashDistancePct, true);
            }
        }

        private void AddThrusterModifier(StatType stat, float value, bool isPercentage)
        {
            StatModifier mod = new StatModifier
            {
                stat = stat,
                value = value,
                isPercentage = isPercentage
            };
            appliedThrusterModifiers.Add(mod);
            playerManager.AddTemporaryStatModifier(mod);
        }

        // ============================================================
        // B2. 폭탄 투하기 (DroneBombBay)
        // ============================================================
        public void ApplyBombBay(
            object source,
            GameObject botPrefab,
            GameObject explosionPrefab,
            float damageRatio,
            float spawnInterval,
            float lifetime,
            float searchRadius,
            float leashRadius,
            float followStart,
            float followStop,
            float explosionRadius,
            float armDuration,
            int baseMaxCount,
            int mountedMaxCount)
        {
            bool wasActive = bombBayActive;
            bombBaySource = source;
            bombBayActive = true;
            bombBayPendingRemove = false;

            bombBotPrefab = botPrefab;
            bombExplosionPrefab = explosionPrefab;
            bombDamageRatio = Mathf.Max(0f, damageRatio);
            bombSpawnInterval = Mathf.Max(0.2f, spawnInterval);
            bombLifetime = Mathf.Max(0.5f, lifetime);
            bombSearchRadius = Mathf.Max(0.5f, searchRadius);
            bombLeashRadius = Mathf.Max(bombSearchRadius, leashRadius);
            bombFollowStart = Mathf.Max(0.2f, followStart);
            bombFollowStop = Mathf.Clamp(followStop, 0.1f, bombFollowStart);
            bombExplosionRadius = Mathf.Max(0.1f, explosionRadius);
            bombArmDuration = Mathf.Max(0.05f, armDuration);
            bombBaseMaxCount = Mathf.Max(1, baseMaxCount);
            bombMountedMaxCount = Mathf.Max(bombBaseMaxCount, mountedMaxCount);

            if (!wasActive)
            {
                // 레벨 변경/재계산이 아닌 신규 장착 시에만 스폰 타이머를 시작하되 공짜 즉시 생성을 막습니다.
                bombSpawnTimer = Mathf.Min(bombSpawnTimer, bombSpawnInterval);
            }
        }

        public void RequestRemoveBombBay(object source)
        {
            if (bombBaySource != source) return;
            bombBayPendingRemove = true;
        }

        private void CompleteRemoveBombBay()
        {
            bombBaySource = null;
            bombBayActive = false;
            bombBayPendingRemove = false;
            DespawnAllBombBotsWithoutExplosion();
        }

        public ValkyrieBombBot TrySpawnBombBot(bool forceIgnoreCombatCheck = false)
        {
            CleanupDeadBombBotReferences();
            if (!bombBayActive || !IsMounted || bombBotPrefab == null || playerManager == null) return null;
            if (activeBombBots.Count >= EffectiveMaxBombBots) return null;
            if (!forceIgnoreCombatCheck && !HasAliveEnemyInCurrentRoom()) return null;

            Vector3 playerPos = playerManager.transform.position;
            float verticalOffset = eightDirectionSprite != null && eightDirectionSprite.IsActive
                ? eightDirectionSprite.CurrentVerticalOffset : 0f;
            float sideOffset = (activeBombBots.Count % 2 == 0 ? -0.18f : 0.18f);
            Vector3 startPos = playerPos + new Vector3(0f, -0.10f + verticalOffset, 0f);
            Vector3 landPos = playerPos + new Vector3(sideOffset, -0.45f, 0f);

            ObjectPoolManager pool = ResolveObjectPool();
            GameObject botObj = pool != null
                ? pool.SpawnFromPool(bombBotPrefab, startPos, Quaternion.identity, 4)
                : Instantiate(bombBotPrefab, startPos, Quaternion.identity);
            if (botObj == null) return null;

            if (botObj.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(botObj, gameObject.scene);
            }

            ValkyrieBombBot bot = botObj.GetComponent<ValkyrieBombBot>();
            if (bot == null)
            {
                if (pool != null) pool.ReturnToPool(bombBotPrefab.name, botObj);
                else DestroySafe(botObj);
                return null;
            }

            float attackPower = GetPlayerAttackPower(playerManager);
            float explosionDamage = attackPower * bombDamageRatio;

            activeBombBots.Add(bot);
            bot.ConfigureAndLaunch(
                playerManager.transform,
                playerSprite,
                pool,
                bombBotPrefab.name,
                bombExplosionPrefab,
                startPos,
                landPos,
                explosionDamage,
                bombLifetime,
                bombSearchRadius,
                bombLeashRadius,
                bombFollowStart,
                bombFollowStop,
                bombExplosionRadius,
                bombArmDuration,
                HandleBombBotClosed);
            return bot;
        }

        public void DespawnAllBombBotsWithoutExplosion()
        {
            for (int i = activeBombBots.Count - 1; i >= 0; i--)
            {
                ValkyrieBombBot bot = activeBombBots[i];
                if (bot != null)
                {
                    bot.DespawnWithoutExplosion();
                }
            }
            activeBombBots.Clear();
        }

        private void HandleBombBotClosed(ValkyrieBombBot bot)
        {
            activeBombBots.Remove(bot);
        }

        private void CleanupDeadBombBotReferences()
        {
            for (int i = activeBombBots.Count - 1; i >= 0; i--)
            {
                if (activeBombBots[i] == null || !activeBombBots[i].gameObject.activeInHierarchy)
                {
                    activeBombBots.RemoveAt(i);
                }
            }
        }

        private bool HasAliveEnemyInCurrentRoom()
        {
            RefreshOwnerComponentReferences();
            SyncSubscriptions();

            if (dungeonManager != null && dungeonManager.CurrentPlayerRoom != null)
            {
                RoomFirstDungeonGenerator.Room currentRoom = dungeonManager.CurrentPlayerRoom;
                if (currentRoom.enemies != null)
                {
                    for (int i = 0; i < currentRoom.enemies.Count; i++)
                    {
                        EnemyBase enemy = currentRoom.enemies[i];
                        if (enemy != null && enemy.isActiveAndEnabled && !enemy.isDead)
                        {
                            return true;
                        }
                    }
                }

                // 방 목록에 빠진 소환 적·훈련용 허수아비 등은 현재 방 범위 안에 있을 때만 인정하고, 옆방 적은 제외합니다.
                return HasAliveExtraEnemyInsideRoom(currentRoom);
            }

            // DungeonManager 또는 현재 방 정보가 없을 때만 반경 탐색 폴백을 사용합니다.
            if (playerManager == null) return false;
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            combatCheckResults.Clear();
            int hitCount = Physics2D.OverlapCircle(
                playerManager.transform.position,
                CombatEnemyFallbackSearchRadius,
                filter,
                combatCheckResults);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = combatCheckResults[i];
                if (col == null || !CollisionObject.IsEnemyCollider(col)) continue;
                EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy != null && enemy.isActiveAndEnabled && !enemy.isDead)
                {
                    return true;
                }
            }
            return false;
        }

        private bool HasAliveExtraEnemyInsideRoom(RoomFirstDungeonGenerator.Room currentRoom)
        {
            if (currentRoom == null || playerManager == null) return false;

            float roomHalfDiagonal = ((Vector2)currentRoom.size).magnitude * 0.5f;
            float queryRadius = Mathf.Max(2f, roomHalfDiagonal + 1f);
            Vector2 queryCenter = currentRoom.size.sqrMagnitude > 0
                ? currentRoom.center
                : (Vector2)playerManager.transform.position;

            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            combatCheckResults.Clear();
            int hitCount = Physics2D.OverlapCircle(queryCenter, queryRadius, filter, combatCheckResults);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = combatCheckResults[i];
                if (col == null || !CollisionObject.IsEnemyCollider(col)) continue;
                EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.isDead) continue;

                if (IsEnemyInsideRoom(enemy, currentRoom))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsEnemyInsideRoom(EnemyBase enemy, RoomFirstDungeonGenerator.Room room)
        {
            if (enemy == null || room == null) return false;
            if (enemy.homeRoom != null)
            {
                return enemy.homeRoom == room;
            }

            Vector2 enemyPos = enemy.transform.position;
            Vector2Int tilePos = Vector2Int.FloorToInt(enemyPos);
            RoomFirstDungeonGenerator.Room foundByLookup = dungeonManager != null
                ? dungeonManager.FindRoomAt(tilePos)
                : null;
            if (foundByLookup != null)
            {
                return foundByLookup == room;
            }

            if (room.size.x > 0 && room.size.y > 0)
            {
                Vector2 half = (Vector2)room.size * 0.5f;
                return Mathf.Abs(enemyPos.x - room.center.x) <= half.x &&
                       Mathf.Abs(enemyPos.y - room.center.y) <= half.y;
            }

            return false;
        }

        // ============================================================
        // B3. 보호막 발생기 (DroneShieldCore)
        // ============================================================
        public void ApplyShieldCore(
            object source,
            GameObject vfxPrefab,
            float baseMaxHealthRatio,
            float mountedCapacityMultiplier,
            float baseRegenDelay,
            float mountedRegenDelay,
            Sprite barSprite = null,
            BubbleShieldHitEffect hitEffectPrefab = null,
            AudioClip hitSound = null,
            float hitSoundVolume = 0.46f,
            float hitSurfaceRadius = 0.21875f,
            float boostHitSurfaceRadius = 0.265625f,
            float hitEffectScale = 1.5f)
        {
            bool wasEquipped = shieldEquipped;

            shieldSource = source;
            shieldEquipped = true;
            shieldPendingRemove = false;
            shieldVfxPrefab = vfxPrefab;
            shieldBaseMaxHpRatio = Mathf.Max(0.01f, baseMaxHealthRatio);
            shieldMountedCapacityMult = Mathf.Max(1f, mountedCapacityMultiplier);
            shieldBaseRegenDelay = Mathf.Max(0.5f, baseRegenDelay);
            shieldMountedRegenDelay = Mathf.Max(0.5f, mountedRegenDelay);
            shieldBarSprite = barSprite;
            shieldHitEffectPrefab = hitEffectPrefab;
            shieldHitSound = hitSound;
            shieldHitSoundVolume = Mathf.Clamp01(hitSoundVolume);
            shieldHitSurfaceRadius = Mathf.Clamp(hitSurfaceRadius, 0.05f, 0.5f);
            shieldBoostHitSurfaceRadius = Mathf.Clamp(boostHitSurfaceRadius, 0.05f, 0.5f);
            shieldHitEffectScale = Mathf.Max(0.1f, hitEffectScale);

            RefreshOwnerComponentReferences();
            SyncSubscriptions();
            lastObservedMaxHealth = playerHealth != null ? playerHealth.MaxHealth : -1f;
            RecalculateShieldCapacity(wasEquipped);

            if (!wasEquipped)
            {
                // 장착 직후에도 대기 시간을 거쳐 생성해 탈착으로 즉시 재충전되지 않게 합니다.
                shieldIsUp = false;
                shieldCurrent = 0f;
                shieldActiveRegenTotal = GetCurrentShieldRegenDelay();
                shieldRegenRemaining = shieldActiveRegenTotal;
                DeactivateShieldHitEffects();
                shieldVfxInstance?.HideImmediate();
            }

            SyncShieldDisplay();
            SyncDroneVisuals();
        }

        public void RequestRemoveShieldCore(object source)
        {
            if (shieldSource != source) return;
            shieldPendingRemove = true;
        }

        private void CompleteRemoveShieldCore()
        {
            shieldSource = null;
            shieldEquipped = false;
            shieldPendingRemove = false;
            shieldIsUp = false;
            shieldCurrent = 0f;
            shieldMax = 0f;
            shieldRegenRemaining = 0f;
            SyncShieldAbsorberRegistration();
            DeactivateShieldHitEffects();
            shieldVfxInstance?.HideImmediate();
            SyncShieldDisplay();
            SyncDroneVisuals();
        }

        private float GetCurrentShieldRegenDelay() => shieldMountedRegenDelay;

        private float ComputeTargetShieldMax()
        {
            float maxHealth = playerHealth != null && playerHealth.MaxHealth > 0f
                ? playerHealth.MaxHealth
                : (playerManager != null && playerManager.currentPlayerData != null
                    ? playerManager.currentPlayerData.maxHealth : 100f);
            return Mathf.Max(1f, maxHealth * shieldBaseMaxHpRatio * shieldMountedCapacityMult);
        }

        private void RecalculateShieldCapacity(bool preserveState)
        {
            if (!shieldEquipped) return;

            // 항상 직전 실제 값(shieldMax, shieldActiveRegenTotal)을 기준으로 한 번만 보정합니다.
            float previousMax = shieldMax;
            float previousRegenTotal = shieldActiveRegenTotal;
            float newMax = ComputeTargetShieldMax();
            float newRegenDelay = GetCurrentShieldRegenDelay();

            if (preserveState)
            {
                if (shieldIsUp && previousMax > 0f && !Mathf.Approximately(previousMax, newMax))
                {
                    float ratio = Mathf.Clamp01(shieldCurrent / previousMax);
                    shieldCurrent = Mathf.Clamp(newMax * ratio, 0f, newMax);
                }
                else if (!shieldIsUp && previousRegenTotal > 0f && !Mathf.Approximately(previousRegenTotal, newRegenDelay))
                {
                    float progress = Mathf.Clamp01(1f - (shieldRegenRemaining / previousRegenTotal));
                    shieldRegenRemaining = Mathf.Max(0f, newRegenDelay * (1f - progress));
                }
            }

            shieldMax = newMax;
            shieldActiveRegenTotal = newRegenDelay;
            if (shieldVfxInstance != null)
            {
                shieldVfxInstance.SetBoostStyle(thrusterActive && IsMounted);
            }
            SyncShieldDisplay();
        }

        private float AbsorbIncomingDamage(float incomingDamage, Vector2 hitPoint)
        {
            if (!shieldEquipped || !IsMounted || !shieldIsUp || shieldCurrent <= 0f || incomingDamage <= 0f)
            {
                return incomingDamage;
            }

            float absorbed = Mathf.Min(shieldCurrent, incomingDamage);
            shieldCurrent = Mathf.Max(0f, shieldCurrent - absorbed);
            float remaining = Mathf.Max(0f, incomingDamage - absorbed);

            if (shieldCurrent <= 0.0001f)
            {
                shieldCurrent = 0f;
                shieldIsUp = false;
                shieldActiveRegenTotal = GetCurrentShieldRegenDelay();
                shieldRegenRemaining = shieldActiveRegenTotal;

                EnsureShieldVfxInstance();
                shieldVfxInstance?.PlayBreak(thrusterActive && IsMounted);
                SyncDroneVisuals();
            }

            PlayShieldHitFeedback(hitPoint);
            SyncShieldDisplay();

            return remaining;
        }

        private void SyncShieldDisplay()
        {
            PlayerHealth targetHealth = isActiveAndEnabled && shieldEquipped && !shieldPendingRemove && IsMounted
                ? playerHealth
                : null;

            if (displayedShieldHealth != null && displayedShieldHealth != targetHealth)
            {
                displayedShieldHealth.ClearCustomShieldDisplay();
                displayedShieldHealth = null;
            }

            if (targetHealth == null)
            {
                return;
            }

            displayedShieldHealth = targetHealth;
            if (shieldIsUp && shieldCurrent > 0f && shieldMax > 0f)
            {
                targetHealth.SetCustomShieldDisplay(shieldCurrent, shieldMax, shieldBarSprite);
            }
            else
            {
                targetHealth.ClearCustomShieldDisplay();
            }
        }

        private void ClearDisplayedShield()
        {
            if (displayedShieldHealth != null)
            {
                displayedShieldHealth.ClearCustomShieldDisplay();
                displayedShieldHealth = null;
            }
        }

        private void PlayShieldHitFeedback(Vector2 hitPoint)
        {
            PlayShieldHitSound();

            if (shieldHitEffectPrefab == null) return;
            EnsureShieldVfxInstance();
            if (shieldVfxInstance == null || shieldVfxInstance.Renderer == null || !shieldVfxInstance.Renderer.enabled)
            {
                return;
            }

            SyncShieldVfxTransform();
            Vector2 playerCenter = playerManager != null
                ? (Vector2)playerManager.transform.position
                : (Vector2)transform.position;
            Vector2 shieldCenter = shieldVfxInstance.transform.position;
            Vector2 direction;
            if ((hitPoint - playerCenter).sqrMagnitude < 0.0001f)
            {
                direction = Vector2.up;
            }
            else
            {
                direction = hitPoint - shieldCenter;
                if (direction.sqrMagnitude < 0.0001f)
                {
                    direction = Vector2.up;
                }
            }

            BubbleShieldHitEffect effect = null;
            for (int i = 0; i < shieldHitEffects.Count; i++)
            {
                BubbleShieldHitEffect candidate = shieldHitEffects[i];
                if (candidate != null && !candidate.gameObject.activeSelf)
                {
                    effect = candidate;
                    break;
                }
            }

            if (effect == null)
            {
                effect = Instantiate(shieldHitEffectPrefab, shieldVfxInstance.transform);
                if (effect.gameObject.scene != gameObject.scene)
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect.gameObject, gameObject.scene);
                }
                shieldHitEffects.Add(effect);
            }

            float surfaceRadius = shieldVfxInstance.IsUsingBoostSheet
                ? shieldBoostHitSurfaceRadius
                : shieldHitSurfaceRadius;
            effect.Play(shieldVfxInstance.Renderer, direction.normalized, surfaceRadius, shieldHitEffectScale);
            shieldHitEffectPlayCount++;
        }

        private void PlayShieldHitSound()
        {
            if (!isActiveAndEnabled || shieldHitSound == null || shieldHitSoundVolume <= 0f) return;
            if (Time.unscaledTime - lastShieldHitSoundTime < 0.1f) return;
            float sfxVolume = UserSettings.GetSfxVolume();
            if (sfxVolume <= 0f) return;

            if (shieldHitAudioSource == null)
            {
                GameObject audioObj = new GameObject("ValkyrieShieldHitAudio");
                audioObj.transform.SetParent(transform, false);
                shieldHitAudioSource = audioObj.AddComponent<AudioSource>();
                shieldHitAudioSource.playOnAwake = false;
                shieldHitAudioSource.loop = false;
                shieldHitAudioSource.spatialBlend = 0f;
                shieldHitAudioSource.dopplerLevel = 0f;
                shieldHitAudioSource.reverbZoneMix = 0f;
            }

            shieldHitAudioSource.volume = sfxVolume;
            lastShieldHitSoundTime = Time.unscaledTime;
            shieldHitAudioSource.PlayOneShot(shieldHitSound, Mathf.Clamp01(shieldHitSoundVolume));
        }

        private void DeactivateShieldHitEffects()
        {
            for (int i = 0; i < shieldHitEffects.Count; i++)
            {
                if (shieldHitEffects[i] != null)
                {
                    shieldHitEffects[i].gameObject.SetActive(false);
                }
            }
        }

        private void SyncShieldAbsorberRegistration()
        {
            PlayerHealth targetHealth = shieldEquipped && isActiveAndEnabled && IsMounted ? playerHealth : null;
            if (subscribedShieldHealth == targetHealth) return;

            if (subscribedShieldHealth != null)
            {
                subscribedShieldHealth.UnregisterDamageAbsorber(AbsorbIncomingDamage);
            }
            subscribedShieldHealth = targetHealth;
            if (subscribedShieldHealth != null)
            {
                subscribedShieldHealth.RegisterDamageAbsorber(AbsorbIncomingDamage);
            }
            SyncShieldDisplay();
        }

        private void EnsureShieldVfxInstance()
        {
            if (shieldVfxInstance != null || shieldVfxPrefab == null) return;
            GameObject vfxObj = Instantiate(shieldVfxPrefab);
            vfxObj.name = shieldVfxPrefab.name;
            if (vfxObj.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(vfxObj, gameObject.scene);
            }
            shieldVfxInstance = vfxObj.GetComponent<ValkyrieShieldVFX>();
        }

        // ============================================================
        // B4. 집속 수정 (DroneFocusCrystal)
        // ============================================================
        public void ApplyFocusCrystal(
            object source,
            GameObject vfxPrefab,
            float baseCooldown,
            float mountedCooldown,
            float beamDuration,
            float tickInterval,
            float damageRatio,
            float mountedDamageMultiplier,
            float beamLength,
            float beamWidth,
            float unmountedOriginOffset)
        {
            crystalSource = source;
            crystalActive = true;
            crystalPendingRemove = false;
            laserVfxPrefab = vfxPrefab;
            crystalBaseCooldown = Mathf.Max(0.2f, baseCooldown);
            crystalMountedCooldown = Mathf.Max(0.2f, mountedCooldown);
            crystalBeamDuration = Mathf.Max(0.05f, beamDuration);
            crystalTickInterval = Mathf.Max(0.02f, tickInterval);
            crystalDamageRatio = Mathf.Max(0f, damageRatio);
            crystalMountedDamageMult = Mathf.Max(1f, mountedDamageMultiplier);
            crystalBeamLength = Mathf.Max(0.5f, beamLength);
            crystalBeamWidth = Mathf.Max(0.05f, beamWidth);
            crystalUnmountedOffset = Mathf.Max(0f, unmountedOriginOffset);

            RefreshOwnerComponentReferences();
            SyncSubscriptions();
        }

        public void RequestRemoveFocusCrystal(object source)
        {
            if (crystalSource != source) return;
            crystalPendingRemove = true;
        }

        private void CompleteRemoveFocusCrystal()
        {
            crystalSource = null;
            crystalActive = false;
            crystalPendingRemove = false;
            laserInstance?.CancelImmediate();
        }

        private void HandlePlayerAttack(Vector2 direction, Vector3 targetPosition)
        {
            if (!crystalActive || !isActiveAndEnabled || !IsMounted) return;
            if (playerHealth != null && playerHealth.CurrentHealth <= 0f) return;
            if (laserCooldownRemaining > 0f) return;
            if (laserInstance != null && laserInstance.IsBusy) return;

            Vector2 aimDir = ResolveAttackAimDirection(direction, targetPosition);
            lastLaserAimDirection = aimDir;
            TriggerFocusLaser(aimDir);
        }

        public bool TriggerFocusLaser(Vector2 aimDirection)
        {
            if (!crystalActive || !IsMounted || playerManager == null) return false;
            if (laserCooldownRemaining > 0f) return false;
            if (laserInstance != null && laserInstance.IsBusy) return false;

            EnsureLaserInstance();
            if (laserInstance == null) return false;

            laserCooldownRemaining = crystalMountedCooldown;
            laserFireCount++;

            if (aimDirection.sqrMagnitude > 0.0001f) lastLaserAimDirection = aimDirection.normalized;
            float attackPower = GetPlayerAttackPower(playerManager);
            float tickDamage = attackPower * crystalDamageRatio * crystalMountedDamageMult;

            ResolveLaserOriginAndSorting(lastLaserAimDirection, out Vector2 origin, out int sortingLayerId, out int sortingOrder);
            laserInstance.BeginCharge(
                origin,
                lastLaserAimDirection,
                crystalBeamDuration,
                crystalTickInterval,
                tickDamage,
                crystalBeamLength,
                crystalBeamWidth,
                sortingLayerId,
                sortingOrder);
            return true;
        }

        private void EnsureLaserInstance()
        {
            if (laserInstance != null || laserVfxPrefab == null) return;
            GameObject obj = Instantiate(laserVfxPrefab);
            obj.name = laserVfxPrefab.name;
            if (obj.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj, gameObject.scene);
            }
            laserInstance = obj.GetComponent<ValkyrieLaser>();
        }

        private void ResolveLaserOriginAndSorting(Vector2 aimDir, out Vector2 origin, out int sortingLayerId, out int sortingOrder)
        {
            sortingLayerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int playerOrder = playerSprite != null ? playerSprite.sortingOrder : 2;

            ValkyrieWeapon mountedDrone = GetMountedDrone();
            if (mountedDrone != null)
            {
                origin = mountedDrone.GetLaserOriginWorldPosition(out bool drawBehindBody);
                // UpRight는 수정이 몸체 뒤이므로 몸체(Back=P-1) 뒤에, 그 외에는 몸체 앞에 그립니다.
                sortingOrder = drawBehindBody ? playerOrder - 2 : playerOrder + 3;
                return;
            }

            Vector2 playerPos = playerManager != null ? (Vector2)playerManager.transform.position : (Vector2)transform.position;
            Vector2 dir = aimDir.sqrMagnitude > 0.0001f ? aimDir.normalized : Vector2.right;
            origin = playerPos + dir * crystalUnmountedOffset;
            sortingOrder = playerOrder + 3;
        }

        private Vector2 ResolveAttackAimDirection(Vector2 fallbackDirection, Vector3 targetPosition)
        {
            Vector2 playerPos = playerManager != null ? (Vector2)playerManager.transform.position : (Vector2)transform.position;
            Vector2 toTarget = (Vector2)targetPosition - playerPos;
            if (toTarget.sqrMagnitude > 0.0001f) return toTarget.normalized;
            if (fallbackDirection.sqrMagnitude > 0.0001f) return fallbackDirection.normalized;
            return lastLaserAimDirection.sqrMagnitude > 0.0001f ? lastLaserAimDirection.normalized : Vector2.right;
        }

        private Vector2 ResolveLiveMouseAimDirection()
        {
            Camera mainCam = Camera.main;
            if (mainCam != null && Mouse.current != null && playerManager != null)
            {
                Vector2 mouseScreen = Mouse.current.position.ReadValue();
                Vector3 mouseWorld = mainCam.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, 0f));
                Vector2 aim = (Vector2)mouseWorld - (Vector2)playerManager.transform.position;
                if (aim.sqrMagnitude > 0.0001f)
                {
                    lastLaserAimDirection = aim.normalized;
                    return lastLaserAimDirection;
                }
            }
            return lastLaserAimDirection;
        }

        // ============================================================
        // B5. 연발 급탄기 (DroneBurstFeeder)
        // ============================================================
        public void ApplyBurstFeeder(
            object source,
            int shotsPerMuzzle,
            float damageMultiplier,
            float baseShotInterval,
            float cooldownFillRatio)
        {
            burstFeederSource = source;
            burstFeederActive = true;
            burstFeederPendingRemove = false;
            burstShotsPerMuzzle = Mathf.Max(1, shotsPerMuzzle);
            burstDamageMultiplier = Mathf.Max(0.01f, damageMultiplier);
            burstBaseShotInterval = Mathf.Max(0.005f, baseShotInterval);
            burstCooldownFillRatio = Mathf.Clamp(cooldownFillRatio, 0.1f, 1f);

            ValkyrieWeapon mountedDrone = GetMountedDrone();
            if (mountedDrone != null)
            {
                mountedDrone.BindRelicRuntime(this);
                mountedDrone.RequestPoolPrewarm();
            }
        }

        public void RequestRemoveBurstFeeder(object source)
        {
            if (burstFeederSource != source) return;
            burstFeederPendingRemove = true;
        }

        private void CompleteRemoveBurstFeeder()
        {
            burstFeederSource = null;
            burstFeederActive = false;
            burstFeederPendingRemove = false;
            burstShotsPerMuzzle = 1;
            burstDamageMultiplier = 1f;
        }

        // ============================================================
        // B6. 플라즈마 탄창 (DronePlasmaMagazine)
        // ============================================================
        public void ApplyPlasmaMagazine(
            object source,
            GameObject projectilePrefab,
            GameObject muzzlePrefab,
            float directDamageMultiplier,
            float explosionDamageRatio,
            float explosionRadius)
        {
            plasmaMagazineSource = source;
            plasmaMagazineActive = true;
            plasmaMagazinePendingRemove = false;
            plasmaProjectilePrefab = projectilePrefab;
            plasmaMuzzlePrefab = muzzlePrefab;
            plasmaDirectDamageMultiplier = Mathf.Max(0.01f, directDamageMultiplier);
            plasmaExplosionDamageRatio = Mathf.Max(0f, explosionDamageRatio);
            plasmaExplosionRadius = Mathf.Max(0.05f, explosionRadius);

            ValkyrieWeapon mountedDrone = GetMountedDrone();
            if (mountedDrone != null)
            {
                mountedDrone.BindRelicRuntime(this);
                mountedDrone.RequestPoolPrewarm();
            }
        }

        public void RequestRemovePlasmaMagazine(object source)
        {
            if (plasmaMagazineSource != source) return;
            plasmaMagazinePendingRemove = true;
        }

        private void CompleteRemovePlasmaMagazine()
        {
            plasmaMagazineSource = null;
            plasmaMagazineActive = false;
            plasmaMagazinePendingRemove = false;
            plasmaProjectilePrefab = null;
            plasmaMuzzlePrefab = null;
            plasmaDirectDamageMultiplier = 1f;
            plasmaExplosionDamageRatio = 0f;
        }

        // ============================================================
        // B7. 회전 총열 (DroneRotaryBarrel)
        // ============================================================
        public void ApplyRotaryBarrel(
            object source,
            GameObject projectilePrefab,
            GameObject muzzlePrefab,
            Sprite[] casingFrames,
            float damageMultiplier,
            float maxFireRateMultiplier,
            float spinUpDuration,
            float spinDownDuration,
            float heatUpDuration = 5f,
            float coolDownDuration = 1.5f,
            float overheatDuration = 1.8f,
            float maxHeatDamageMultiplier = 1.3f,
            Sprite[] heatSmokeFrames = null,
            GameObject heatGaugeHudPrefab = null,
            GameObject heatBarPrefab = null)
        {
            rotaryBarrelSource = source;
            rotaryBarrelActive = true;
            rotaryBarrelPendingRemove = false;
            gatlingProjectilePrefab = projectilePrefab;
            gatlingMuzzlePrefab = muzzlePrefab;
            gatlingCasingFrames = casingFrames;
            rotaryDamageMultiplier = Mathf.Max(0.01f, damageMultiplier);
            rotaryMaxFireRateMultiplier = Mathf.Max(1f, maxFireRateMultiplier);
            rotarySpinUpDuration = Mathf.Max(0.05f, spinUpDuration);
            rotarySpinDownDuration = Mathf.Max(0.05f, spinDownDuration);
            rotaryHeatUpDuration = Mathf.Max(0.1f, heatUpDuration);
            rotaryCoolDownDuration = Mathf.Max(0.1f, coolDownDuration);
            rotaryOverheatDuration = Mathf.Max(0.1f, overheatDuration);
            rotaryMaxHeatDamageMultiplier = Mathf.Max(1f, maxHeatDamageMultiplier);
            rotaryHeatSmokeFrames = heatSmokeFrames;
            rotaryHeatGaugeHudPrefab = heatGaugeHudPrefab;
            rotaryHeatBarPrefab = heatBarPrefab;

            SyncDroneVisuals();
            SyncRotaryHeatPresentation();
            ValkyrieWeapon mountedDrone = GetMountedDrone();
            if (mountedDrone != null)
            {
                mountedDrone.BindRelicRuntime(this);
                mountedDrone.RequestPoolPrewarm();
            }
        }

        public void RequestRemoveRotaryBarrel(object source)
        {
            if (rotaryBarrelSource != source) return;
            rotaryBarrelPendingRemove = true;
        }

        private void CompleteRemoveRotaryBarrel()
        {
            rotaryBarrelSource = null;
            rotaryBarrelActive = false;
            rotaryBarrelPendingRemove = false;
            gatlingProjectilePrefab = null;
            gatlingMuzzlePrefab = null;
            gatlingCasingFrames = null;
            rotaryHeatSmokeFrames = null;
            rotaryDamageMultiplier = 1f;
            ResetRotaryHeatState(clearSmoke: true);
            GetMountedDrone()?.ResetRotaryBarrelState();
            SyncDroneVisuals();
            SyncRotaryHeatPresentation();
        }

        public void NotifyRotaryShotFired(float holdWindow)
        {
            if (!rotaryBarrelActive || rotaryOverheated) return;
            rotaryTimeSinceLastShot = 0f;
            rotaryHoldWindow = Mathf.Max(0.05f, holdWindow);
        }

        public void NotifyAttackPressedWhileOverheated()
        {
            if (!crystalActive || !isActiveAndEnabled || !IsMounted || !IsRotaryOverheated) return;
            if (playerHealth != null && playerHealth.CurrentHealth <= 0f) return;
            if (laserCooldownRemaining > 0f) return;
            if (laserInstance != null && laserInstance.IsBusy) return;
            TriggerFocusLaser(ResolveLiveMouseAimDirection());
        }

        public static int EvaluateRotaryHeatStage(int currentStage, float heat)
        {
            int stage = Mathf.Clamp(currentStage, 0, RotaryHeatStageThresholds.Length);
            float clamped = Mathf.Clamp01(heat);
            while (stage < RotaryHeatStageThresholds.Length && clamped >= RotaryHeatStageThresholds[stage])
            {
                stage++;
            }
            while (stage > 0 && clamped < RotaryHeatStageThresholds[stage - 1] - RotaryHeatStageHysteresis)
            {
                stage--;
            }
            return stage;
        }

        public void ResetRotaryHeatState(bool clearSmoke = true)
        {
            rotaryHeat = 0f;
            rotaryOverheated = false;
            rotaryOverheatRemaining = 0f;
            rotaryHeatStage = 0;
            rotaryTimeSinceLastShot = float.PositiveInfinity;
            rotaryHeatSmokeTimer = 0f;
            rotaryHeatSmokeNextLeft = true;
            rotaryHeatSmokeSetCounter = 0;
            if (clearSmoke && heatSmokeHost != null)
            {
                heatSmokeHost.ClearAll();
            }
            GetMountedDrone()?.SetRotaryHeatStage(0);
            SyncRotaryHeatPresentation();
        }

        private void StepRotaryHeatSystem(float deltaTime, bool mounted)
        {
            if (!rotaryBarrelActive) return;

            if (!float.IsPositiveInfinity(rotaryTimeSinceLastShot))
            {
                rotaryTimeSinceLastShot += deltaTime;
            }

            bool triggeredOverheatThisStep = false;
            if (rotaryOverheated)
            {
                rotaryOverheatRemaining = Mathf.Max(0f, rotaryOverheatRemaining - deltaTime);
                rotaryHeat = rotaryOverheatDuration > 0f
                    ? Mathf.Clamp01(rotaryOverheatRemaining / rotaryOverheatDuration)
                    : 0f;

                if (rotaryOverheatRemaining <= 0f)
                {
                    rotaryOverheated = false;
                    rotaryHeat = 0f;
                    rotaryTimeSinceLastShot = float.PositiveInfinity;
                    rotaryHeatSmokeTimer = 0f;
                }
                else if (mounted)
                {
                    rotaryHeatSmokeTimer -= deltaTime;
                    while (rotaryHeatSmokeTimer <= 0.00001f)
                    {
                        SpawnRotaryOverheatSmokePuff();
                        rotaryHeatSmokeTimer += RotaryHeatSmokeInterval;
                    }
                }
            }
            else
            {
                bool isFiring = mounted && rotaryTimeSinceLastShot <= rotaryHoldWindow;
                if (isFiring)
                {
                    rotaryHeat = Mathf.Min(1f, rotaryHeat + deltaTime / Mathf.Max(0.1f, rotaryHeatUpDuration));
                    if (rotaryHeat >= 1f)
                    {
                        rotaryHeat = 1f;
                        rotaryOverheated = true;
                        rotaryOverheatRemaining = rotaryOverheatDuration;
                        rotaryTimeSinceLastShot = float.PositiveInfinity;
                        rotaryHeatSmokeTimer = RotaryHeatSmokeInterval;
                        triggeredOverheatThisStep = true;
                        GetMountedDrone()?.CancelPendingBurstForOverheat();
                        if (mounted)
                        {
                            SpawnRotaryOverheatSmokePuff();
                        }
                    }
                }
                else
                {
                    rotaryHeat = Mathf.Max(0f, rotaryHeat - deltaTime / Mathf.Max(0.1f, rotaryCoolDownDuration));
                }
            }

            int nextStage = EvaluateRotaryHeatStage(rotaryHeatStage, rotaryHeat);
            if (nextStage != rotaryHeatStage)
            {
                rotaryHeatStage = nextStage;
                GetMountedDrone()?.SetRotaryHeatStage(rotaryHeatStage);
            }

            SyncRotaryHeatPresentation(triggeredOverheatThisStep);
        }

        private void SpawnRotaryOverheatSmokePuff()
        {
            if (rotaryHeatSmokeFrames == null || rotaryHeatSmokeFrames.Length == 0) return;
            ValkyrieWeapon drone = GetMountedDrone();
            if (drone == null) return;

            Transform muzzle = rotaryHeatSmokeNextLeft ? drone.LeftMuzzle : drone.RightMuzzle;
            rotaryHeatSmokeNextLeft = !rotaryHeatSmokeNextLeft;
            if (muzzle == null) muzzle = drone.transform;

            EnsureHeatSmokeHost();
            if (heatSmokeHost == null) return;

            Vector3 startPos = muzzle.position + new Vector3(0f, RotaryHeatSmokeStartYOffset, 0f);
            int layerId = drone.FrontRenderer != null
                ? drone.FrontRenderer.sortingLayerID
                : (playerSprite != null ? playerSprite.sortingLayerID : 0);
            int order = drone.FrontRenderer != null
                ? Mathf.Max(5, drone.FrontRenderer.sortingOrder + 2)
                : (playerSprite != null ? playerSprite.sortingOrder + 3 : 5);

            int setIdx = rotaryHeatSmokeSetCounter & 1;
            rotaryHeatSmokeSetCounter++;
            heatSmokeHost.SpawnSmoke(startPos, rotaryHeatSmokeFrames, setIdx, layerId, order);
        }

        private void EnsureHeatSmokeHost()
        {
            if (heatSmokeHost != null) return;
            Material mat = playerSprite != null ? playerSprite.sharedMaterial : null;
            heatSmokeHost = ValkyrieHeatSmokeHost.Create(gameObject.scene, mat);
        }

        private void EnsureRotaryHeatUIInstances()
        {
            if (heatGaugeHudInstance == null && rotaryHeatGaugeHudPrefab != null)
            {
                GameObject hudObj = Instantiate(rotaryHeatGaugeHudPrefab);
                hudObj.name = rotaryHeatGaugeHudPrefab.name;
                if (hudObj.scene != gameObject.scene)
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hudObj, gameObject.scene);
                }
                heatGaugeHudInstance = hudObj.GetComponent<ValkyrieHeatGaugeHUD>();
                heatGaugeHudInstance?.SetVisible(false);
            }

            if (heatBarInstance == null && rotaryHeatBarPrefab != null)
            {
                GameObject barObj = Instantiate(rotaryHeatBarPrefab);
                barObj.name = rotaryHeatBarPrefab.name;
                if (barObj.scene != gameObject.scene)
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(barObj, gameObject.scene);
                }
                heatBarInstance = barObj.GetComponent<ValkyrieHeatBar>();
                if (heatBarInstance != null)
                {
                    heatBarInstance.Bind(playerManager != null ? playerManager.transform : transform);
                }
            }
        }

        private void SyncRotaryHeatPresentation(bool triggerOverheatFlash = false)
        {
            bool shouldShowGauge = isActiveAndEnabled && rotaryBarrelActive && !rotaryBarrelPendingRemove && IsMounted &&
                (playerHealth == null || playerHealth.CurrentHealth > 0f);

            if (shouldShowGauge)
            {
                EnsureRotaryHeatUIInstances();
                if (heatGaugeHudInstance != null)
                {
                    heatGaugeHudInstance.SetVisible(true);
                    heatGaugeHudInstance.SyncState(rotaryHeat, rotaryOverheated);
                    if (triggerOverheatFlash)
                    {
                        heatGaugeHudInstance.TriggerOverheatFlash();
                    }
                }

                if (heatBarInstance != null)
                {
                    if (rotaryOverheated)
                    {
                        heatBarInstance.ShowOverheatProgress(rotaryHeat);
                        if (triggerOverheatFlash)
                        {
                            heatBarInstance.TriggerOverheatFlash();
                        }
                    }
                    else
                    {
                        heatBarInstance.HideImmediate();
                    }
                }
            }
            else
            {
                heatGaugeHudInstance?.SetVisible(false);
                heatBarInstance?.HideImmediate();
            }
        }

        // ============================================================
        // B8. 유도 미사일 (DroneGuidedMissile)
        // ============================================================
        public void ApplyGuidedMissile(
            object source,
            GameObject missilePrefab,
            GameObject explosionPrefab,
            Sprite[] smokeFrames,
            float damageMultiplier,
            float salvoInterval,
            int countPerSalvo,
            float shotInterval,
            float explosionRadius,
            float lifetime)
        {
            bool wasActive = guidedMissileActive;
            guidedMissileSource = source;
            guidedMissileActive = true;
            guidedMissilePendingRemove = false;

            guidedMissilePrefab = missilePrefab;
            guidedMissileExplosionPrefab = explosionPrefab;
            guidedMissileSmokeFrames = smokeFrames;
            missileDamageMultiplier = Mathf.Max(0.01f, damageMultiplier);
            missileSalvoInterval = Mathf.Max(0.5f, salvoInterval);
            missileCountPerSalvo = Mathf.Max(1, countPerSalvo);
            missileShotInterval = Mathf.Max(0.01f, shotInterval);
            missileExplosionRadius = Mathf.Max(0.05f, explosionRadius);
            missileLifetime = Mathf.Max(0.5f, lifetime);

            if (!wasActive)
            {
                // 신규 장착 시 공짜 즉시 발사를 막고 타이머는 상한 이내로 유지합니다.
                missileCooldownTimer = Mathf.Min(missileCooldownTimer, missileSalvoInterval);
                missilePodEmpty = false;
            }

            SyncDroneVisuals();
        }

        public void RequestRemoveGuidedMissile(object source)
        {
            if (guidedMissileSource != source) return;
            guidedMissilePendingRemove = true;
        }

        private void CompleteRemoveGuidedMissile()
        {
            guidedMissileSource = null;
            guidedMissileActive = false;
            guidedMissilePendingRemove = false;
            missilePodEmpty = false;
            missileSalvoRemaining = 0;
            missileSalvoShotIndex = 0;
            missileSalvoShotTimer = 0f;
            missileSalvoTargets.Clear();
            DespawnAllGuidedMissilesWithoutExplosion();
            SyncDroneVisuals();
        }

        public void DespawnAllGuidedMissilesWithoutExplosion()
        {
            missileSalvoRemaining = 0;
            missileSalvoShotIndex = 0;
            missileSalvoShotTimer = 0f;
            missileSalvoTargets.Clear();

            for (int i = activeGuidedMissiles.Count - 1; i >= 0; i--)
            {
                ValkyrieGuidedMissile missile = activeGuidedMissiles[i];
                if (missile != null)
                {
                    missile.DespawnWithoutExplosion();
                }
            }
            activeGuidedMissiles.Clear();

            if (missileSmokeHost != null)
            {
                missileSmokeHost.ClearAll();
            }
        }

        private void StepGuidedMissileSystem(float deltaTime, bool forceCombat)
        {
            if (!guidedMissileActive) return;

            CleanupDeadGuidedMissileReferences();

            if (missileSalvoRemaining > 0)
            {
                missileCooldownTimer = Mathf.Min(missileCooldownTimer + deltaTime, missileSalvoInterval);
                missileSalvoShotTimer -= deltaTime;
                while (missileSalvoRemaining > 0 && missileSalvoShotTimer <= 0.00001f)
                {
                    LaunchSalvoShot(missileSalvoShotIndex);
                    missileSalvoShotIndex++;
                    missileSalvoRemaining--;
                    if (missileSalvoRemaining > 0)
                    {
                        missileSalvoShotTimer += missileShotInterval;
                    }
                    else
                    {
                        missileSalvoShotTimer = 0f;
                    }
                }
            }
            else
            {
                missileCooldownTimer += deltaTime;
                if (missileCooldownTimer >= missileSalvoInterval)
                {
                    if (forceCombat || HasAliveEnemyInCurrentRoom())
                    {
                        BeginGuidedMissileSalvo();
                        return;
                    }

                    // 적이 없으면 타이머를 상한에 고정해 전투 진입 직후 자연스럽게 발사되도록 유지
                    missileCooldownTimer = missileSalvoInterval;
                }
            }

            // 발사대 상태: 4발을 쏘는 순간부터 다음 발사 1초 전까지 빈 상자, 이후 장전
            if (missilePodEmpty && missileCooldownTimer + 0.0001f >= Mathf.Max(0f, missileSalvoInterval - 1f))
            {
                missilePodEmpty = false;
                SyncDroneVisuals();
            }
        }

        private void BeginGuidedMissileSalvo()
        {
            if (guidedMissilePrefab == null || playerManager == null) return;

            CollectSortedAliveEnemiesInCurrentRoom(playerManager.transform.position, roomEnemyCandidates);
            missileSalvoTargets.Clear();
            if (roomEnemyCandidates.Count > 0)
            {
                for (int i = 0; i < missileCountPerSalvo; i++)
                {
                    EnemyBase enemy = roomEnemyCandidates[i % roomEnemyCandidates.Count];
                    missileSalvoTargets.Add(enemy != null ? enemy.transform : null);
                }
            }

            missileCooldownTimer = 0f;
            missilePodEmpty = true;
            missileSalvoRemaining = missileCountPerSalvo;
            missileSalvoShotIndex = 0;
            missileSalvoShotTimer = 0f;
            SyncDroneVisuals();

            // 첫 발 즉시 발사
            LaunchSalvoShot(0);
            missileSalvoShotIndex = 1;
            missileSalvoRemaining--;
            missileSalvoShotTimer = missileSalvoRemaining > 0 ? missileShotInterval : 0f;
        }

        private void LaunchSalvoShot(int shotIndex)
        {
            if (guidedMissilePrefab == null || playerManager == null) return;

            ValkyrieWeapon drone = GetMountedDrone();
            Vector3 launchPos = drone != null
                ? drone.GetMissileLaunchWorldPosition(shotIndex)
                : playerManager.transform.position;

            ObjectPoolManager pool = ResolveObjectPool();
            GameObject missileObj = pool != null
                ? pool.SpawnFromPool(guidedMissilePrefab, launchPos, Quaternion.identity, 8)
                : Instantiate(guidedMissilePrefab, launchPos, Quaternion.identity);
            if (missileObj == null) return;

            if (missileObj.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(missileObj, gameObject.scene);
            }

            ValkyrieGuidedMissile missile = missileObj.GetComponent<ValkyrieGuidedMissile>();
            if (missile == null)
            {
                if (pool != null) pool.ReturnToPool(guidedMissilePrefab.name, missileObj);
                else DestroySafe(missileObj);
                return;
            }

            EnsureMissileSmokeHost();

            // 발키리 기본 한 발 피해(급탄기·플라즈마·회전 총열 배율 제외) × 레벨별 배율
            float baseShotDamage = GetPlayerAttackPower(playerManager);
            float finalDamage = baseShotDamage * missileDamageMultiplier;

            Transform assignedTarget = shotIndex < missileSalvoTargets.Count ? missileSalvoTargets[shotIndex] : null;
            if (assignedTarget == null)
            {
                assignedTarget = FindNearestAliveEnemyInCurrentRoom(launchPos);
            }

            // 수직(90도) 기준 ±8도 범위로 발사
            float spreadOffset = ((shotIndex & 1) == 0 ? -1f : 1f) * (2.5f + (shotIndex / 2) * 2.5f);
            float launchAngle = 90f + Mathf.Clamp(spreadOffset + UnityEngine.Random.Range(-2f, 2f), -8f, 8f);

            int layerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int missileOrder = drone != null && drone.FrontRenderer != null
                ? Mathf.Max(10, drone.FrontRenderer.sortingOrder + 2)
                : (playerSprite != null ? playerSprite.sortingOrder + 4 : 10);

            activeGuidedMissiles.Add(missile);
            totalGuidedMissilesFired++;
            missile.ConfigureAndLaunch(
                pool,
                guidedMissilePrefab.name,
                guidedMissileExplosionPrefab,
                missileSmokeHost,
                guidedMissileSmokeFrames,
                launchPos,
                launchAngle,
                assignedTarget,
                finalDamage,
                missileExplosionRadius,
                missileLifetime,
                layerId,
                missileOrder,
                FindNearestAliveEnemyInCurrentRoom,
                HandleGuidedMissileClosed);
        }

        private void HandleGuidedMissileClosed(ValkyrieGuidedMissile missile)
        {
            activeGuidedMissiles.Remove(missile);
        }

        private void CleanupDeadGuidedMissileReferences()
        {
            for (int i = activeGuidedMissiles.Count - 1; i >= 0; i--)
            {
                if (activeGuidedMissiles[i] == null || !activeGuidedMissiles[i].gameObject.activeInHierarchy)
                {
                    activeGuidedMissiles.RemoveAt(i);
                }
            }
        }

        private void EnsureMissileSmokeHost()
        {
            if (missileSmokeHost != null) return;
            Material mat = playerSprite != null ? playerSprite.sharedMaterial : null;
            missileSmokeHost = ValkyrieMissileSmokeHost.Create(gameObject.scene, mat);
        }

        private Transform FindNearestAliveEnemyInCurrentRoom(Vector2 fromPosition)
        {
            CollectSortedAliveEnemiesInCurrentRoom(fromPosition, roomEnemyCandidates);
            return roomEnemyCandidates.Count > 0 ? roomEnemyCandidates[0].transform : null;
        }

        private void CollectSortedAliveEnemiesInCurrentRoom(Vector2 referencePos, List<EnemyBase> output)
        {
            output.Clear();
            RefreshOwnerComponentReferences();

            if (dungeonManager != null && dungeonManager.CurrentPlayerRoom != null)
            {
                RoomFirstDungeonGenerator.Room currentRoom = dungeonManager.CurrentPlayerRoom;
                if (currentRoom.enemies != null)
                {
                    for (int i = 0; i < currentRoom.enemies.Count; i++)
                    {
                        EnemyBase enemy = currentRoom.enemies[i];
                        if (enemy != null && enemy.isActiveAndEnabled && !enemy.isDead && !output.Contains(enemy))
                        {
                            output.Add(enemy);
                        }
                    }
                }

                float roomHalfDiagonal = ((Vector2)currentRoom.size).magnitude * 0.5f;
                float queryRadius = Mathf.Max(2f, roomHalfDiagonal + 1f);
                Vector2 queryCenter = currentRoom.size.sqrMagnitude > 0
                    ? currentRoom.center
                    : referencePos;

                ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
                combatCheckResults.Clear();
                int hitCount = Physics2D.OverlapCircle(queryCenter, queryRadius, filter, combatCheckResults);
                for (int i = 0; i < hitCount; i++)
                {
                    Collider2D col = combatCheckResults[i];
                    if (col == null || !CollisionObject.IsEnemyCollider(col)) continue;
                    EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                    if (enemy == null || !enemy.isActiveAndEnabled || enemy.isDead) continue;
                    if (IsEnemyInsideRoom(enemy, currentRoom) && !output.Contains(enemy))
                    {
                        output.Add(enemy);
                    }
                }
            }
            else if (playerManager != null)
            {
                ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
                combatCheckResults.Clear();
                int hitCount = Physics2D.OverlapCircle(
                    playerManager.transform.position,
                    CombatEnemyFallbackSearchRadius,
                    filter,
                    combatCheckResults);
                for (int i = 0; i < hitCount; i++)
                {
                    Collider2D col = combatCheckResults[i];
                    if (col == null || !CollisionObject.IsEnemyCollider(col)) continue;
                    EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                    if (enemy != null && enemy.isActiveAndEnabled && !enemy.isDead && !output.Contains(enemy))
                    {
                        output.Add(enemy);
                    }
                }
            }

            if (output.Count > 1)
            {
                output.Sort((a, b) =>
                {
                    float da = ((Vector2)a.transform.position - referencePos).sqrMagnitude;
                    float db = ((Vector2)b.transform.position - referencePos).sqrMagnitude;
                    return da.CompareTo(db);
                });
            }
        }

        // ============================================================
        // B9. 공군 세트 (AirForceSeries)
        // ============================================================
        public void ApplyAirForceSetBonus(
            object source,
            float moveSpeedBonus,
            float attackDamageBonus = 0f)
        {
            airForceSetSource = source;
            airForceSetActive = true;
            airForceSetPendingRemove = false;
            airForceMoveSpeedBonus = Mathf.Max(0f, moveSpeedBonus);
            airForceAttackDamageBonus = Mathf.Max(0f, attackDamageBonus);

            RefreshAirForceModifiers();
        }

        public void RequestRemoveAirForceSetBonus(object source)
        {
            if (airForceSetSource != source) return;
            airForceSetPendingRemove = true;
        }

        private void CompleteRemoveAirForceSetBonus()
        {
            airForceSetSource = null;
            airForceSetActive = false;
            airForceSetPendingRemove = false;
            airForceMoveSpeedBonus = 0f;
            airForceAttackDamageBonus = 0f;
            RefreshAirForceModifiers();
        }

        // ============================================================
        // B10. 조종기 (DroneController)
        // ============================================================
        public void ApplyDroneController(
            object source,
            int escortCount,
            float damageRatio,
            GameObject dronePrefab,
            GameObject projectilePrefab,
            GameObject plasmaProjectilePrefab,
            GameObject muzzlePrefab,
            GameObject plasmaMuzzlePrefab)
        {
            droneControllerSource = source;
            droneControllerActive = true;
            droneControllerPendingRemove = false;
            droneControllerEscortCount = Mathf.Clamp(escortCount, 0, 2);
            droneControllerDamageRatio = Mathf.Max(0f, damageRatio);
            escortDronePrefab = dronePrefab;
            escortProjectilePrefab = projectilePrefab;
            escortPlasmaProjectilePrefab = plasmaProjectilePrefab;
            escortMuzzlePrefab = muzzlePrefab;
            escortPlasmaMuzzlePrefab = plasmaMuzzlePrefab;

            SyncEscortDrones();
        }

        public void RequestRemoveDroneController(object source)
        {
            if (droneControllerSource != source) return;
            droneControllerPendingRemove = true;
        }

        private void CompleteRemoveDroneController()
        {
            droneControllerSource = null;
            droneControllerActive = false;
            droneControllerPendingRemove = false;
            droneControllerEscortCount = 0;
            droneControllerDamageRatio = ValkyrieEscortDrone.BaseDamageRatio;
            escortDronePrefab = null;
            escortProjectilePrefab = null;
            escortPlasmaProjectilePrefab = null;
            escortMuzzlePrefab = null;
            escortPlasmaMuzzlePrefab = null;
            DespawnAllEscortDrones();
        }

        public void SetEscortVerificationOverrides(bool? attackHeld, Vector3? aimWorldPos)
        {
            verificationEscortAttackHeldOverride = attackHeld;
            verificationEscortAimWorldOverride = aimWorldPos;
        }

        private void RefreshAirForceModifiers()
        {
            if (playerManager == null) return;
            if (appliedAirForceMoveSpeedMod != null)
            {
                playerManager.RemoveTemporaryStatModifier(appliedAirForceMoveSpeedMod);
                appliedAirForceMoveSpeedMod = null;
            }
            if (appliedAirForceAttackDamageMod != null)
            {
                playerManager.RemoveTemporaryStatModifier(appliedAirForceAttackDamageMod);
                appliedAirForceAttackDamageMod = null;
            }

            if (!isActiveAndEnabled)
            {
                return;
            }

            if (IsAirForceMoveSpeedEffective && airForceMoveSpeedBonus > 0f)
            {
                appliedAirForceMoveSpeedMod = new StatModifier
                {
                    stat = StatType.MoveSpeed,
                    value = airForceMoveSpeedBonus,
                    isPercentage = true
                };
                playerManager.AddTemporaryStatModifier(appliedAirForceMoveSpeedMod);
            }

            if (IsAirForceAttackDamageEffective && airForceAttackDamageBonus > 0f)
            {
                appliedAirForceAttackDamageMod = new StatModifier
                {
                    stat = StatType.RangedDamage,
                    value = airForceAttackDamageBonus,
                    isPercentage = true
                };
                playerManager.AddTemporaryStatModifier(appliedAirForceAttackDamageMod);
            }
        }

        private void SyncEscortDrones()
        {
            // 해제 예약 중에는 그대로 두어 유물 재계산(Remove→Apply)으로 드론이 다시 생성되지 않게 합니다.
            int desired = (isActiveAndEnabled && IsEscortDroneEffective &&
                (playerHealth == null || playerHealth.CurrentHealth > 0f) && escortDronePrefab != null)
                ? droneControllerEscortCount
                : 0;

            for (int i = activeEscortDrones.Count - 1; i >= desired; i--)
            {
                ValkyrieEscortDrone excess = activeEscortDrones[i];
                activeEscortDrones.RemoveAt(i);
                if (excess != null)
                {
                    DestroySafe(excess.gameObject);
                }
            }

            if (desired <= 0)
            {
                return;
            }

            ValkyrieWeapon drone = GetMountedDrone();
            Vector3 playerPos = playerManager != null ? playerManager.transform.position : transform.position;
            ValkyrieFacing facing = drone != null ? drone.CurrentFacing : ValkyrieFacing.Right;
            bool flipX = drone != null && drone.CurrentFlipX;
            Vector2 aimDir = ResolveEscortAimDirection(playerPos, out _);

            while (activeEscortDrones.Count < desired)
            {
                int slotIdx = activeEscortDrones.Count;
                GameObject obj = Instantiate(escortDronePrefab, transform);
                obj.transform.SetParent(null, false);
                obj.name = $"{escortDronePrefab.name}_{slotIdx}";
                if (obj.scene != gameObject.scene)
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj, gameObject.scene);
                }
                ValkyrieEscortDrone escort = obj.GetComponent<ValkyrieEscortDrone>();
                if (escort == null)
                {
                    DestroySafe(obj);
                    break;
                }

                float phaseOffset = slotIdx == 0 ? 0f : Mathf.PI;
                escort.ConfigureSlot(phaseOffset, 0f);
                Vector2 offset = ValkyrieEscortDrone.ComputeSlotOffset(slotIdx, desired, aimDir, facing, flipX);
                escort.SnapToPosition(playerPos + (Vector3)offset, playerPos);
                activeEscortDrones.Add(escort);
            }
        }

        public void DespawnAllEscortDrones()
        {
            for (int i = activeEscortDrones.Count - 1; i >= 0; i--)
            {
                if (activeEscortDrones[i] != null)
                {
                    DestroySafe(activeEscortDrones[i].gameObject);
                }
            }
            activeEscortDrones.Clear();
        }

        private static void ResolveEightDirectionFacing(Vector2 aimDir, out ValkyrieFacing facing, out bool flipX)
        {
            if (aimDir.sqrMagnitude <= 0.0001f)
            {
                facing = ValkyrieFacing.Right;
                flipX = false;
                return;
            }

            float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
            int idx = Mathf.RoundToInt((angle + 90f) / 45f);
            idx = ((idx % 8) + 8) % 8;
            flipX = idx >= 5;
            switch (idx)
            {
                case 0: facing = ValkyrieFacing.Down; break;
                case 1:
                case 7: facing = ValkyrieFacing.DownRight; break;
                case 2:
                case 6: facing = ValkyrieFacing.Right; break;
                case 3:
                case 5: facing = ValkyrieFacing.UpRight; break;
                default: facing = ValkyrieFacing.Up; break;
            }
        }

        private void StepEscortDrones(float deltaTime, ValkyrieWeapon drone)
        {
            SyncEscortDrones();
            int count = activeEscortDrones.Count;
            if (count == 0 || playerManager == null) return;

            Nytherion.Data.ScriptableObjects.Weapons.WeaponData referenceValkyrieData = drone != null
                ? drone.weaponData
                : (emergencyRuntime != null ? emergencyRuntime.ActiveValkyrieWeaponData : null);
            if (drone == null && referenceValkyrieData == null) return;

            Vector3 playerPos = playerManager.transform.position;
            Vector2 aimDir = ResolveEscortAimDirection(playerPos, out Vector3 aimWorldPos);
            bool controlLocked = playerController != null && playerController.IsExternalControlLocked;
            bool attackHeld = verificationEscortAttackHeldOverride.HasValue
                ? verificationEscortAttackHeldOverride.Value
                : (!controlLocked && ((playerCombat != null && playerCombat.IsAttackActive) || (drone != null && drone.IsAttackHeld)));

            ValkyrieFacing facing;
            bool flipX;
            if (drone != null)
            {
                facing = drone.CurrentFacing;
                flipX = drone.CurrentFlipX;
            }
            else
            {
                ResolveEightDirectionFacing(aimDir, out facing, out flipX);
            }

            bool snapImmediate = escortsSnapPending ||
                (playerController != null && playerController.IsDashing) ||
                (hasLastEscortPlayerPos && (playerPos - lastEscortPlayerPos).sqrMagnitude >= 4f);
            escortsSnapPending = false;
            lastEscortPlayerPos = playerPos;
            hasLastEscortPlayerPos = true;

            int sortingLayerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int playerGroupOrder = playerSortingGroup != null ? playerSortingGroup.sortingOrder : 2;

            float attackSpeedMult = playerManager.currentPlayerData != null && playerManager.currentPlayerData.rangedSpeed > 0.01f
                ? playerManager.currentPlayerData.rangedSpeed
                : 1f;
            float baseCooldown = referenceValkyrieData != null
                ? Mathf.Max(0.02f, referenceValkyrieData.cooldown / attackSpeedMult)
                : 0.2f;
            float effectiveCooldown = rotaryBarrelActive
                ? Mathf.Max(0.02f, baseCooldown / ValkyrieEscortDrone.RotaryCooldownDivisor)
                : baseCooldown;

            float baseShotDamage = drone != null
                ? GetPlayerAttackPower(playerManager)
                : (referenceValkyrieData != null
                    ? Mathf.Max(0f, referenceValkyrieData.damage * playerManager.GetWeaponDamageMultiplier(referenceValkyrieData))
                    : GetPlayerAttackPower(playerManager));
            float shotDamage = baseShotDamage * droneControllerDamageRatio;
            if (rotaryBarrelActive) shotDamage *= rotaryDamageMultiplier;
            if (plasmaMagazineActive) shotDamage *= plasmaDirectDamageMultiplier;

            float projSpeed = referenceValkyrieData != null ? referenceValkyrieData.projectileSpeed : 12f;
            bool usePlasma = plasmaMagazineActive && escortPlasmaProjectilePrefab != null;
            GameObject projPrefab = usePlasma ? escortPlasmaProjectilePrefab : escortProjectilePrefab;
            GameObject muzPrefab = usePlasma ? escortPlasmaMuzzlePrefab : escortMuzzlePrefab;
            ObjectPoolManager pool = ResolveObjectPool();

            for (int i = 0; i < count; i++)
            {
                ValkyrieEscortDrone escort = activeEscortDrones[i];
                if (escort == null) continue;

                Vector2 slotOffset = ValkyrieEscortDrone.ComputeSlotOffset(i, count, aimDir, facing, flipX);
                Vector3 targetPos = playerPos + (Vector3)slotOffset;

                escort.StepMotionAndVisuals(
                    deltaTime,
                    playerPos,
                    targetPos,
                    snapImmediate,
                    facing,
                    flipX,
                    rotaryBarrelActive,
                    attackHeld,
                    sortingLayerId,
                    playerGroupOrder);

                bool fired = escort.StepAttack(
                    deltaTime,
                    attackHeld,
                    aimWorldPos,
                    effectiveCooldown,
                    shotDamage,
                    projSpeed,
                    plasmaMagazineActive,
                    plasmaExplosionDamageRatio,
                    plasmaExplosionRadius,
                    projPrefab,
                    muzPrefab,
                    pool,
                    playerManager.transform);

                if (fired && count == 2)
                {
                    // 한 대가 쏘면 다른 한 대는 최소 반 박자 뒤에 쏘게 해 엇갈린 박자를 유지합니다.
                    ValkyrieEscortDrone other = activeEscortDrones[1 - i];
                    if (other != null) other.HoldFireForHalfBeat(effectiveCooldown);
                }
            }
        }

        private Vector2 ResolveEscortAimDirection(Vector3 playerPos, out Vector3 aimWorldPos)
        {
            if (verificationEscortAimWorldOverride.HasValue)
            {
                aimWorldPos = verificationEscortAimWorldOverride.Value;
                Vector2 diff = (Vector2)(aimWorldPos - playerPos);
                if (diff.sqrMagnitude > 0.0001f) return diff.normalized;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null && Mouse.current != null)
            {
                Vector2 mouseScreen = Mouse.current.position.ReadValue();
                Vector3 mouseWorld = mainCam.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, 0f));
                mouseWorld.z = 0f;
                aimWorldPos = mouseWorld;
                Vector2 diff = (Vector2)(mouseWorld - playerPos);
                if (diff.sqrMagnitude > 0.0001f) return diff.normalized;
            }

            ValkyrieWeapon drone = GetMountedDrone();
            Vector2 fallback = drone != null && drone.CurrentFlipX ? Vector2.left : Vector2.right;
            aimWorldPos = playerPos + (Vector3)(fallback * 6f);
            return fallback;
        }

        // ============================================================
        // 공통 업데이트·무기 교체·방 이동·사망·정리
        // ============================================================
        public void FlushPendingRemovals()
        {
            if (thrusterPendingRemove) CompleteRemoveThruster();
            if (bombBayPendingRemove) CompleteRemoveBombBay();
            if (shieldPendingRemove) CompleteRemoveShieldCore();
            if (crystalPendingRemove) CompleteRemoveFocusCrystal();
            if (burstFeederPendingRemove) CompleteRemoveBurstFeeder();
            if (plasmaMagazinePendingRemove) CompleteRemovePlasmaMagazine();
            if (rotaryBarrelPendingRemove) CompleteRemoveRotaryBarrel();
            if (guidedMissilePendingRemove) CompleteRemoveGuidedMissile();
            if (airForceSetPendingRemove) CompleteRemoveAirForceSetBonus();
            if (droneControllerPendingRemove) CompleteRemoveDroneController();
        }

        public void StepSimulation(float deltaTime, bool forceCombatForBombSpawn = false, Vector2? overrideLaserAim = null)
        {
            RefreshOwnerComponentReferences();
            SyncSubscriptions();
            FlushPendingRemovals();
            CheckMountedStateChange();

            if (deltaTime <= 0f) return;

            if (playerHealth != null && playerHealth.CurrentHealth <= 0f)
            {
                return;
            }

            // 회전 총열 열/과열 시간은 다른 무기를 든 동안에도 흐릅니다(무기 교체로 공짜 해제를 막고 자연 냉각 유지).
            bool mounted = IsMounted;
            StepRotaryHeatSystem(deltaTime, mounted);

            // 드론 유물 4종은 발키리를 장착 중일 때만 타이머·투하·재생·쿨타임을 진행합니다.
            // 비장착 중에는 보호막 잔량·재생 대기·레이저 쿨타임·폭탄 타이머를 멈춘 채 보존합니다.
            // 비상 탈출 중 맨몸 전투에서는 공군 세트 호위 드론만 계속 추적·공격합니다.
            if (!mounted)
            {
                if (IsAirForcePreservedForEmergency)
                {
                    StepEscortDrones(deltaTime, null);
                }
                return;
            }

            // 1. 폭탄 투하기 스폰 타이머 (전투 중 + 최대 수 미만일 때만 생성)
            if (bombBayActive)
            {
                CleanupDeadBombBotReferences();
                if (activeBombBots.Count < EffectiveMaxBombBots)
                {
                    bombSpawnTimer += deltaTime;
                    if (bombSpawnTimer >= bombSpawnInterval)
                    {
                        if (TrySpawnBombBot(forceCombatForBombSpawn) != null)
                        {
                            bombSpawnTimer = 0f;
                        }
                        else
                        {
                            // 적이 없으면 타이머를 상한에 고정해 전투 진입 직후 자연스럽게 투하되도록 유지
                            bombSpawnTimer = bombSpawnInterval;
                        }
                    }
                }
            }

            // 2. 보호막 재생성 타이머 및 VFX 진행
            if (shieldEquipped)
            {
                if (!shieldIsUp)
                {
                    shieldRegenRemaining = Mathf.Max(0f, shieldRegenRemaining - deltaTime);
                    if (shieldRegenRemaining <= 0f)
                    {
                        shieldMax = ComputeTargetShieldMax();
                        shieldCurrent = shieldMax;
                        shieldIsUp = true;
                        EnsureShieldVfxInstance();
                        shieldVfxInstance?.PlaySpawn(thrusterActive);
                        SyncShieldDisplay();
                        SyncDroneVisuals();
                    }
                }

                if (shieldVfxInstance != null)
                {
                    shieldVfxInstance.Step(deltaTime);
                    SyncShieldVfxTransform();
                }
            }

            // 3. 집속 수정 쿨타임 및 레이저 진행
            if (laserCooldownRemaining > 0f)
            {
                laserCooldownRemaining = Mathf.Max(0f, laserCooldownRemaining - deltaTime);
            }

            // 과열 중 총 발사가 막혀 OnPlayerAttack이 발생하지 않아도 공격 입력이 유지되면 레이저는 정상 발사합니다.
            if (crystalActive && IsRotaryOverheated && laserCooldownRemaining <= 0f &&
                (laserInstance == null || !laserInstance.IsBusy))
            {
                ValkyrieWeapon mountedDrone = GetMountedDrone();
                bool attackInputActive = (playerCombat != null && playerCombat.IsAttackActive) ||
                    (mountedDrone != null && mountedDrone.IsAttackHeld);
                if (attackInputActive)
                {
                    Vector2 laserAim = overrideLaserAim.HasValue && overrideLaserAim.Value.sqrMagnitude > 0.0001f
                        ? overrideLaserAim.Value.normalized
                        : ResolveLiveMouseAimDirection();
                    TriggerFocusLaser(laserAim);
                }
            }

            if (laserInstance != null && laserInstance.IsBusy)
            {
                Vector2 aimDir = overrideLaserAim.HasValue && overrideLaserAim.Value.sqrMagnitude > 0.0001f
                    ? overrideLaserAim.Value.normalized
                    : ResolveLiveMouseAimDirection();
                ResolveLaserOriginAndSorting(aimDir, out Vector2 origin, out int layerId, out int order);
                laserInstance.Step(deltaTime, origin, aimDir, layerId, order);
            }

            // 4. 유도 미사일 발사 타이머 및 연사 진행
            StepGuidedMissileSystem(deltaTime, forceCombatForBombSpawn);

            // 5. 공군 세트 호위 드론 추적·애니메이션·공격 (발키리 과열 중에도 계속 공격)
            StepEscortDrones(deltaTime, GetMountedDrone());
        }

        private void Update()
        {
            if (shieldHitAudioSource != null && shieldHitAudioSource.isPlaying)
            {
                shieldHitAudioSource.volume = UserSettings.GetSfxVolume();
            }

            if (Time.timeScale <= 0f) return;

            RefreshOwnerComponentReferences();
            SyncSubscriptions();

            if (playerManager != null)
            {
                Vector3 currentPos = playerManager.transform.position;
                // DungeonManager가 없을 때만 순간이동 거리 보조 정리를 사용합니다.
                if (dungeonManager == null && hasLastPlayerPosition &&
                    (currentPos - lastPlayerPosition).sqrMagnitude >= TeleportRoomResetDistanceSqr)
                {
                    HandleRoomTransitionCleanup();
                }
                lastPlayerPosition = currentPos;
                hasLastPlayerPosition = true;
            }

            StepSimulation(Time.deltaTime);
        }

        private void LateUpdate()
        {
            FlushPendingRemovals();
            CheckMountedStateChange();

            if (!IsMounted) return;

            if (shieldVfxInstance != null && shieldVfxInstance.State != ValkyrieShieldVisualState.Hidden)
            {
                SyncShieldVfxTransform();
            }

            if (laserInstance != null && laserInstance.IsBusy)
            {
                Vector2 aimDir = ResolveLiveMouseAimDirection();
                ResolveLaserOriginAndSorting(aimDir, out Vector2 origin, out int layerId, out int order);
                laserInstance.SyncPoseAndSorting(origin, aimDir, layerId, order);
                laserInstance.RefreshVisualGeometry();
            }
        }

        private void SyncShieldVfxTransform()
        {
            if (shieldVfxInstance == null || playerManager == null) return;
            float verticalOffset = IsMounted && eightDirectionSprite != null && eightDirectionSprite.IsActive
                ? eightDirectionSprite.CurrentVerticalOffset
                : 0f;
            Vector3 center = playerManager.transform.position + new Vector3(0f, verticalOffset, 0f);
            shieldVfxInstance.SyncFollowAndSorting(center, playerSprite);
        }

        private void CheckMountedStateChange()
        {
            bool mounted = IsMounted;
            if (mounted == lastMountedState) return;

            lastMountedState = mounted;

            RefreshThrusterModifiers();
            RefreshAirForceModifiers();
            SyncShieldAbsorberRegistration();

            if (!mounted)
            {
                // 드론 해제/다른 무기 교체 시 즉시 로봇·미사일 무폭발 회수, 보호막 VFX 숨김(파괴 연출 없음), 진행 중 레이저 취소
                DespawnAllBombBotsWithoutExplosion();
                DespawnAllGuidedMissilesWithoutExplosion();
                if (!IsAirForcePreservedForEmergency)
                {
                    DespawnAllEscortDrones();
                }
                heatSmokeHost?.ClearAll();
                DeactivateShieldHitEffects();
                shieldVfxInstance?.HideImmediate();
                laserInstance?.CancelImmediate();
                SyncShieldDisplay();
                SyncRotaryHeatPresentation();
            }
            else
            {
                // 드론 재장착 시 보존된 보호막 잔량·재생 대기·타이머를 이어서 복원합니다.
                RecalculateShieldCapacity(preserveState: true);
                if (shieldEquipped && shieldIsUp && shieldCurrent > 0f)
                {
                    EnsureShieldVfxInstance();
                    if (shieldVfxInstance != null && shieldVfxInstance.State == ValkyrieShieldVisualState.Hidden)
                    {
                        shieldVfxInstance.PlaySpawn(thrusterActive);
                    }
                    SyncShieldVfxTransform();
                }
                SyncShieldDisplay();
                ValkyrieWeapon mountedDrone = GetMountedDrone();
                if (mountedDrone != null)
                {
                    mountedDrone.BindRelicRuntime(this);
                    mountedDrone.RequestPoolPrewarm();
                }
                SyncRotaryHeatPresentation();
                escortsSnapPending = true;
                SyncEscortDrones();
            }

            SyncDroneVisuals();
        }

        private void SyncDroneVisuals()
        {
            ValkyrieWeapon drone = GetMountedDrone();
            if (drone != null)
            {
                drone.SetThrusterVisualActive(thrusterActive);
                drone.SetShieldGlowActive(IsShieldUp);
                drone.SetArmsVisualState(rotaryBarrelActive, guidedMissileActive, IsMissilePodEmpty);
                drone.SetRotaryHeatStage(rotaryBarrelActive ? rotaryHeatStage : 0);
            }

            if (shieldVfxInstance != null)
            {
                shieldVfxInstance.SetBoostStyle(thrusterActive && IsMounted);
            }
        }

        private ValkyrieWeapon GetMountedDrone()
        {
            if (playerCombat == null && playerManager != null) playerCombat = playerManager.PlayerCombat;
            if (playerCombat != null &&
                playerCombat.currentWeapon is ValkyrieWeapon drone &&
                drone != null && !drone.IsCloneWeapon)
            {
                return drone;
            }
            return null;
        }

        private ObjectPoolManager ResolveObjectPool()
        {
            ObjectPoolManager pool = playerManager != null ? playerManager.ObjectPool : null;
            return pool != null ? pool : ObjectPoolManager.Instance;
        }

        private void SyncSubscriptions()
        {
            bool active = isActiveAndEnabled;

            PlayerManager targetPm = active ? playerManager : null;
            if (subscribedPlayerManager != targetPm)
            {
                if (subscribedPlayerManager != null)
                {
                    subscribedPlayerManager.OnPlayerStatsChanged -= HandlePlayerStatsChanged;
                }
                subscribedPlayerManager = targetPm;
                if (subscribedPlayerManager != null)
                {
                    subscribedPlayerManager.OnPlayerStatsChanged += HandlePlayerStatsChanged;
                }
            }

            PlayerCombat targetCombat = active ? playerCombat : null;
            if (subscribedPlayerCombat != targetCombat)
            {
                if (subscribedPlayerCombat != null)
                {
                    subscribedPlayerCombat.OnWeaponEquipped -= HandleWeaponEquipped;
                    subscribedPlayerCombat.OnPlayerAttack -= HandlePlayerAttack;
                }
                subscribedPlayerCombat = targetCombat;
                if (subscribedPlayerCombat != null)
                {
                    subscribedPlayerCombat.OnWeaponEquipped += HandleWeaponEquipped;
                    subscribedPlayerCombat.OnPlayerAttack += HandlePlayerAttack;
                }
            }

            DungeonManager targetDungeon = active ? dungeonManager : null;
            if (subscribedDungeonManager != targetDungeon)
            {
                if (subscribedDungeonManager != null)
                {
                    subscribedDungeonManager.PlayerEnteredRoom -= HandlePlayerEnteredRoom;
                }
                subscribedDungeonManager = targetDungeon;
                if (subscribedDungeonManager != null)
                {
                    subscribedDungeonManager.PlayerEnteredRoom += HandlePlayerEnteredRoom;
                }
            }

            if (active && !subscribedPlayerDeath)
            {
                PlayerHealth.OnPlayerDied += HandlePlayerDied;
                subscribedPlayerDeath = true;
            }
            else if (!active && subscribedPlayerDeath)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
                subscribedPlayerDeath = false;
            }

            if (active && !subscribedPlayerHealthChanged)
            {
                PlayerHealth.OnHealthChanged += HandlePlayerHealthChanged;
                subscribedPlayerHealthChanged = true;
            }
            else if (!active && subscribedPlayerHealthChanged)
            {
                PlayerHealth.OnHealthChanged -= HandlePlayerHealthChanged;
                subscribedPlayerHealthChanged = false;
            }

            SyncShieldAbsorberRegistration();
        }

        private void UnsubscribeEvents()
        {
            if (subscribedPlayerManager != null)
            {
                subscribedPlayerManager.OnPlayerStatsChanged -= HandlePlayerStatsChanged;
                subscribedPlayerManager = null;
            }
            if (subscribedPlayerCombat != null)
            {
                subscribedPlayerCombat.OnWeaponEquipped -= HandleWeaponEquipped;
                subscribedPlayerCombat.OnPlayerAttack -= HandlePlayerAttack;
                subscribedPlayerCombat = null;
            }
            if (subscribedDungeonManager != null)
            {
                subscribedDungeonManager.PlayerEnteredRoom -= HandlePlayerEnteredRoom;
                subscribedDungeonManager = null;
            }
            if (subscribedPlayerDeath)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
                subscribedPlayerDeath = false;
            }
            if (subscribedPlayerHealthChanged)
            {
                PlayerHealth.OnHealthChanged -= HandlePlayerHealthChanged;
                subscribedPlayerHealthChanged = false;
            }
            if (subscribedShieldHealth != null)
            {
                subscribedShieldHealth.UnregisterDamageAbsorber(AbsorbIncomingDamage);
                subscribedShieldHealth = null;
            }
        }

        private void HandleWeaponEquipped(WeaponBase weapon)
        {
            CheckMountedStateChange();
            if (weapon is ValkyrieWeapon drone && !drone.IsCloneWeapon)
            {
                NotifyMountedWeaponVisualSync(drone);
                drone.RequestPoolPrewarm();
            }
        }

        private void HandlePlayerStatsChanged()
        {
            if (shieldEquipped)
            {
                lastObservedMaxHealth = playerHealth != null ? playerHealth.MaxHealth : -1f;
                RecalculateShieldCapacity(preserveState: true);
            }
            GetMountedDrone()?.RequestPoolPrewarm();
        }

        private void HandlePlayerHealthChanged(float current, float max)
        {
            if (!shieldEquipped || playerHealth == null) return;
            if (Mathf.Approximately(lastObservedMaxHealth, playerHealth.MaxHealth)) return;
            lastObservedMaxHealth = playerHealth.MaxHealth;
            RecalculateShieldCapacity(preserveState: true);
        }

        private void HandlePlayerEnteredRoom(RoomFirstDungeonGenerator.Room current, RoomFirstDungeonGenerator.Room previous)
        {
            if (previous != null && current != previous)
            {
                HandleRoomTransitionCleanup();
            }
        }

        public void HandleRoomTransitionCleanup()
        {
            DespawnAllBombBotsWithoutExplosion();
            DespawnAllGuidedMissilesWithoutExplosion();
            escortsSnapPending = true;
            heatSmokeHost?.ClearAll();
            laserInstance?.CancelImmediate();
            ValkyrieWeapon drone = GetMountedDrone();
            drone?.ClearDashEffects();
            drone?.ClearCasings();
        }

        public void HandlePlayerDied()
        {
            DespawnAllBombBotsWithoutExplosion();
            DespawnAllGuidedMissilesWithoutExplosion();
            DespawnAllEscortDrones();
            ResetRotaryHeatState(clearSmoke: true);
            laserInstance?.CancelImmediate();
            ValkyrieWeapon drone = GetMountedDrone();
            drone?.ClearDashEffects();
            drone?.ClearCasings();

            // 사망 시 실드 상태와 몸체 글로우를 즉시 내리고 재생 대기부터 다시 시작합니다.
            if (shieldEquipped)
            {
                shieldIsUp = false;
                shieldCurrent = 0f;
                shieldActiveRegenTotal = GetCurrentShieldRegenDelay();
                shieldRegenRemaining = shieldActiveRegenTotal;
            }
            DeactivateShieldHitEffects();
            shieldVfxInstance?.HideImmediate();
            SyncShieldDisplay();
            SyncDroneVisuals();
        }

        private void OnEnable()
        {
            RefreshOwnerComponentReferences();
            SyncSubscriptions();
            lastObservedMaxHealth = playerHealth != null ? playerHealth.MaxHealth : -1f;
            lastMountedState = IsMounted;
            if (playerManager != null)
            {
                lastPlayerPosition = playerManager.transform.position;
                hasLastPlayerPosition = true;
            }

            if (thrusterActive && !thrusterPendingRemove)
            {
                RefreshThrusterModifiers();
            }
            if (airForceSetActive && !airForceSetPendingRemove)
            {
                RefreshAirForceModifiers();
            }
            if (droneControllerActive && !droneControllerPendingRemove)
            {
                escortsSnapPending = true;
                SyncEscortDrones();
            }

            // 비활성 후 재활성 시 드론 탑승 중이고 기존 실드가 켜져 있던 경우에만 시각 복구(꺼져 있던 실드는 재충전하지 않음)
            if (IsMounted && shieldEquipped && !shieldPendingRemove && shieldIsUp && shieldCurrent > 0f)
            {
                EnsureShieldVfxInstance();
                if (shieldVfxInstance != null && shieldVfxInstance.State == ValkyrieShieldVisualState.Hidden)
                {
                    shieldVfxInstance.PlaySpawn(thrusterActive);
                }
                SyncShieldVfxTransform();
            }

            SyncShieldDisplay();
            SyncDroneVisuals();
            ValkyrieWeapon mountedOnEnable = GetMountedDrone();
            if (mountedOnEnable != null)
            {
                mountedOnEnable.BindRelicRuntime(this);
                mountedOnEnable.RequestPoolPrewarm();
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
            ClearDisplayedShield();
            DeactivateShieldHitEffects();
            if (shieldHitAudioSource != null) shieldHitAudioSource.Stop();
            lastShieldHitSoundTime = float.NegativeInfinity;
            DespawnAllBombBotsWithoutExplosion();
            DespawnAllGuidedMissilesWithoutExplosion();
            DespawnAllEscortDrones();
            ResetRotaryHeatState(clearSmoke: true);
            if (heatGaugeHudInstance != null) heatGaugeHudInstance.SetVisible(false);
            heatBarInstance?.HideImmediate();
            laserInstance?.CancelImmediate();
            shieldVfxInstance?.HideImmediate();
            ValkyrieWeapon mountedDrone = GetMountedDrone();
            if (mountedDrone != null)
            {
                mountedDrone.SetThrusterVisualActive(false);
                mountedDrone.SetShieldGlowActive(false);
                mountedDrone.SetArmsVisualState(false, false, false);
                mountedDrone.ResetRotaryBarrelState();
            }
            if (playerManager != null)
            {
                for (int i = 0; i < appliedThrusterModifiers.Count; i++)
                {
                    playerManager.RemoveTemporaryStatModifier(appliedThrusterModifiers[i]);
                }
                if (appliedAirForceMoveSpeedMod != null)
                {
                    playerManager.RemoveTemporaryStatModifier(appliedAirForceMoveSpeedMod);
                    appliedAirForceMoveSpeedMod = null;
                }
                if (appliedAirForceAttackDamageMod != null)
                {
                    playerManager.RemoveTemporaryStatModifier(appliedAirForceAttackDamageMod);
                    appliedAirForceAttackDamageMod = null;
                }
            }
            appliedThrusterModifiers.Clear();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
            ClearDisplayedShield();
            DespawnAllBombBotsWithoutExplosion();
            DespawnAllGuidedMissilesWithoutExplosion();
            DespawnAllEscortDrones();
            shieldHitEffects.Clear();
            if (missileSmokeHost != null)
            {
                DestroySafe(missileSmokeHost.gameObject);
                missileSmokeHost = null;
            }
            if (heatSmokeHost != null)
            {
                DestroySafe(heatSmokeHost.gameObject);
                heatSmokeHost = null;
            }
            if (heatGaugeHudInstance != null)
            {
                DestroySafe(heatGaugeHudInstance.gameObject);
                heatGaugeHudInstance = null;
            }
            if (heatBarInstance != null)
            {
                DestroySafe(heatBarInstance.gameObject);
                heatBarInstance = null;
            }
            if (shieldHitAudioSource != null)
            {
                DestroySafe(shieldHitAudioSource.gameObject);
                shieldHitAudioSource = null;
            }
            if (shieldVfxInstance != null)
            {
                DestroySafe(shieldVfxInstance.gameObject);
                shieldVfxInstance = null;
            }
            if (laserInstance != null)
            {
                DestroySafe(laserInstance.gameObject);
                laserInstance = null;
            }
        }

        private static void DestroySafe(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
