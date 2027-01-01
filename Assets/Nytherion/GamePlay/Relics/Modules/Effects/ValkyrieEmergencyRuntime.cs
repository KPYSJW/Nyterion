using System;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Dungeon;
using Nytherion.UI.HUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Nytherion.Gameplay.Relics.Modules
{
    public enum ValkyrieEmergencyState
    {
        Ready = 0,
        Ejecting = 1,
        OnFoot = 2,
        Remounting = 3
    }

    /// <summary>
    /// 발키리 유물 "비상 버튼"의 런타임 상태(탈출·부서진 드론·맨몸 권총 전투·게이지·재탑승·쿨타임)를 관리합니다.
    /// 유물 재계산(Remove→Apply)이나 탈착으로 진행 중인 비상 상태·게이지·쿨타임이 초기화되지 않습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieEmergencyRuntime : MonoBehaviour
    {
        public const int DeathPreventerPriority = 100;
        private const float TeleportRoomResetDistanceSqr = 36f;
        private const float PlayerColliderProbeRadius = 0.28f;
        private const float RetreatSafetyMargin = 0.14f;
        private const float DescendingDroneStartHeight = 5.2f;
        private const float RemountHopHeight = 0.36f;
        private const float PlayerParachuteShoulderOffsetY = 0.36f;
        private const float DroneParachuteRimOffsetY = 0.22f;
        private const float WreckShakeAmplitude = 0.045f;
        private const float WreckShakeFrequency = 46f;
        private const float WreckSmokeInterval = 0.08f;

        private struct ChunkSlot
        {
            public bool Active;
            public SpriteRenderer Renderer;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Height;
            public float VerticalVelocity;
            public float Elapsed;
            public float Lifetime;
        }

        private static readonly Vector2[] ChunkBaseDirections =
        {
            new Vector2(-1.0f, 0.45f),
            new Vector2(-0.55f, -0.75f),
            new Vector2(0.15f, 0.90f),
            new Vector2(0.70f, -0.60f),
            new Vector2(1.0f, 0.35f)
        };

        private static readonly float[] ChunkSpeeds = { 2.35f, 1.95f, 1.75f, 2.15f, 2.50f };
        private static readonly float[] ChunkLaunchHeights = { 2.4f, 1.9f, 2.7f, 2.0f, 2.3f };

        private readonly RaycastHit2D[] retreatCastHits = new RaycastHit2D[8];
        private readonly ChunkSlot[] chunkSlots = new ChunkSlot[5];

        private PlayerManager playerManager;
        private PlayerCombat playerCombat;
        private PlayerHealth playerHealth;
        private PlayerController playerController;
        private PlayerEightDirectionSprite eightDirectionSprite;
        private SpriteRenderer playerSprite;
        private SortingGroup playerSortingGroup;
        private Rigidbody2D playerRigidbody;
        private DungeonManager dungeonManager;
        private ValkyrieRelicRuntime relicRuntime;

        private PlayerHealth subscribedHealth;
        private PlayerCombat subscribedCombat;
        private EventManager subscribedEvents;
        private DungeonManager subscribedDungeon;
        private bool subscribedDeath;

        // 유물 설정
        private object effectSource;
        private bool relicEquipped;
        private bool relicPendingRemove;
        private int relicLevel = 1;
        private float cooldownDuration = 120f;
        private float surviveHealthRatio = 0.20f;
        private float ejectInvulnerabilitySeconds = 1.0f;
        private float ejectDuration = 0.90f;
        private float retreatDistance = 1.9f;
        private float ejectPeakHeight = 1.4f;
        private float parachuteOpenProgress = 0.16f;
        private float wreckDropDuration = 0.25f;
        private float wreckDropDistance = 0.15f;
        private float wreckExplosionDelay = 0.45f;
        private float wreckExplosionFrameDuration = 0.05f;
        private int wreckBurstFrameNumber = 6;
        private float wreckChunkLifetime = 1.0f;
        private float wreckExplosionOffsetY = -0.58f;
        private float wreckChunkGroundOffsetY = -0.55f;
        private float wreckShadowOffsetY = -0.50f;
        private float descendingShadowOffsetY = -0.50f;
        private float remountSmokeOffsetY = -0.50f;
        private float ejectPlayerShadowOffsetY = -0.40f;
        private float onFootMoveSpeedBonus = 0.10f;
        private float passiveGaugeFillSeconds = 20f;
        private float targetPistolHitFillSeconds = 9f;
        private float minGaugeFillSeconds = 6f;
        private float remountDescentDuration = 0.80f;
        private float remountHopDuration = 0.25f;
        private float remountHealRatio = 0.20f;
        private float remountInvulnerabilitySeconds = 0.5f;

        private WeaponData emergencyPistolData;
        private GameObject rescueBarPrefab;
        private Sprite[] wreckFrames;
        private Sprite[] wreckExplosionFrames;
        private Sprite[] wreckChunkFrames;
        private Sprite[] playerParachuteFrames;
        private Sprite[] droneParachuteFrames;
        private Sprite[] smokeFrames;
        private Sprite shadowSprite;
        private Sprite descendingDroneBackSprite;
        private Sprite descendingDroneFrontSprite;

        // 상태 머신
        private ValkyrieEmergencyState state = ValkyrieEmergencyState.Ready;
        private float cooldownRemaining;
        private float rescueGauge;
        private float damageGaugeBucket;
        private bool hasFlashedFullGauge;
        private WeaponData savedValkyrieData;
        private bool holdingOtherWeaponDuringEmergency;

        // 탈출 상태
        private float ejectElapsed;
        private Vector3 ejectStartPos;
        private Vector3 ejectTargetPos;
        private float playerParachuteFoldElapsed;
        private bool isPlayerParachuteFolding;

        // 재탑승 상태
        private float remountElapsed;
        private bool isDroneParachuteDetached;
        private float detachedParachuteElapsed;
        private Vector3 detachedParachutePos;
        private float detachedParachuteDriftSign = 1f;

        // 부서진 드론 상태
        private bool wreckSequenceActive;
        private float wreckElapsed;
        private Vector3 wreckBasePos;
        private float wreckStartYOffset;
        private ValkyrieFacing wreckFacing = ValkyrieFacing.Right;
        private bool wreckFlipX;
        private bool wreckExplosionStarted;
        private bool wreckBurstTriggered;
        private float wreckSmokeTimer;
        private int wreckSmokeCounter;

        // 스탯·표시 인스턴스
        private StatModifier onFootMoveSpeedMod;
        private ValkyrieHeatBar rescueBarInstance;
        private ValkyrieHeatSmokeHost smokeHost;
        private GameObject visualRoot;
        private SpriteRenderer playerGroundShadowRenderer;
        private SpriteRenderer playerParachuteRenderer;
        private SpriteRenderer wreckShadowRenderer;
        private SpriteRenderer wreckBodyRenderer;
        private SpriteRenderer wreckExplosionRenderer;
        private SpriteRenderer descendingShadowRenderer;
        private SpriteRenderer descendingDroneBackRenderer;
        private SpriteRenderer descendingDroneFrontRenderer;
        private SpriteRenderer droneParachuteRenderer;

        private Vector3 lastPlayerPosition;
        private bool hasLastPlayerPosition;
        private Vector2? verificationAimDirectionOverride;
        private int triggerCount;
        private int remountCount;

        public ValkyrieEmergencyState State => state;
        public bool IsRelicEquipped => relicEquipped;
        public bool IsEmergencyActive => state != ValkyrieEmergencyState.Ready;
        public float CooldownRemaining => cooldownRemaining;
        public float CooldownDuration => cooldownDuration;
        public float RescueGauge => rescueGauge;
        public bool IsWreckSequenceActive => wreckSequenceActive;
        public bool IsWreckExplosionPlaying => wreckSequenceActive && wreckExplosionStarted;
        public bool IsWreckBodyVisible => wreckBodyRenderer != null && wreckBodyRenderer.enabled;
        public int ActiveChunkCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < chunkSlots.Length; i++)
                {
                    if (chunkSlots[i].Active) count++;
                }
                return count;
            }
        }
        public bool IsPlayerParachuteVisible => playerParachuteRenderer != null && playerParachuteRenderer.enabled;
        public bool IsDroneParachuteVisible => droneParachuteRenderer != null && droneParachuteRenderer.enabled;
        public float DroneParachuteAlpha => droneParachuteRenderer != null ? droneParachuteRenderer.color.a : 0f;
        public bool IsDescendingDroneVisible => descendingDroneFrontRenderer != null && descendingDroneFrontRenderer.enabled;
        public ValkyrieHeatBar RescueBarInstance => rescueBarInstance;
        public WeaponData ActiveValkyrieWeaponData => savedValkyrieData;
        public int TriggerCount => triggerCount;
        public int RemountCount => remountCount;

        /// <summary>맨몸 비상 전투(다른 무기로 교체하지 않은 동안)에서 공군 세트 이동 속도와 호위 드론을 유지할지 여부입니다.</summary>
        public bool ShouldPreserveAirForce => IsEmergencyActive && !holdingOtherWeaponDuringEmergency;

        public static ValkyrieEmergencyRuntime GetOrCreate(PlayerManager owner)
        {
            if (owner == null) return null;
            ValkyrieEmergencyRuntime runtime = owner.GetComponent<ValkyrieEmergencyRuntime>();
            if (runtime == null) runtime = owner.gameObject.AddComponent<ValkyrieEmergencyRuntime>();
            runtime.BindOwner(owner);
            return runtime;
        }

        public void BindOwner(PlayerManager owner)
        {
            if (owner == null) return;
            playerManager = owner;
            RefreshOwnerReferences();
            SyncSubscriptions();
            if (!hasLastPlayerPosition)
            {
                lastPlayerPosition = owner.transform.position;
                hasLastPlayerPosition = true;
            }
        }

        public void SetDungeonManager(DungeonManager targetDungeon)
        {
            dungeonManager = targetDungeon;
            SyncSubscriptions();
        }

        public void SetVerificationAimOverride(Vector2? aimDirection)
        {
            verificationAimDirectionOverride = aimDirection;
        }

        public void ApplyEmergencyButton(DroneEmergencyButtonRelicEffect effect, int level)
        {
            if (effect == null) return;
            effectSource = effect;
            relicEquipped = true;
            relicPendingRemove = false;
            relicLevel = Mathf.Max(1, level);

            cooldownDuration = effect.EvaluateCooldown(relicLevel);
            surviveHealthRatio = Mathf.Clamp(effect.surviveHealthRatio, 0.05f, 1f);
            ejectInvulnerabilitySeconds = Mathf.Max(0.1f, effect.ejectInvulnerabilitySeconds);
            ejectDuration = Mathf.Max(0.2f, effect.ejectDuration);
            retreatDistance = Mathf.Max(0f, effect.retreatDistance);
            ejectPeakHeight = Mathf.Max(0.1f, effect.ejectPeakHeight);
            parachuteOpenProgress = Mathf.Clamp(effect.parachuteOpenProgress, 0.05f, 0.5f);
            wreckDropDuration = Mathf.Max(0.05f, effect.wreckDropDuration);
            wreckDropDistance = Mathf.Max(0f, effect.wreckDropDistance);
            wreckExplosionDelay = Mathf.Max(0.1f, effect.wreckExplosionDelay);
            wreckExplosionFrameDuration = Mathf.Max(0.01f, effect.wreckExplosionFrameDuration);
            wreckBurstFrameNumber = Mathf.Max(1, effect.wreckBurstFrameNumber);
            wreckChunkLifetime = Mathf.Max(0.2f, effect.wreckChunkLifetime);
            wreckExplosionOffsetY = effect.wreckExplosionOffsetY;
            wreckChunkGroundOffsetY = effect.wreckChunkGroundOffsetY;
            wreckShadowOffsetY = effect.wreckShadowOffsetY;
            descendingShadowOffsetY = effect.descendingShadowOffsetY;
            remountSmokeOffsetY = effect.remountSmokeOffsetY;
            ejectPlayerShadowOffsetY = effect.ejectPlayerShadowOffsetY;
            onFootMoveSpeedBonus = Mathf.Max(0f, effect.onFootMoveSpeedBonus);
            passiveGaugeFillSeconds = Mathf.Max(1f, effect.passiveGaugeFillSeconds);
            targetPistolHitFillSeconds = Mathf.Max(1f, effect.targetPistolHitFillSeconds);
            minGaugeFillSeconds = Mathf.Max(1f, effect.minGaugeFillSeconds);
            remountDescentDuration = Mathf.Max(0.2f, effect.remountDescentDuration);
            remountHopDuration = Mathf.Clamp(effect.remountHopDuration, 0.05f, remountDescentDuration);
            remountHealRatio = Mathf.Clamp(effect.remountHealRatio, 0.05f, 1f);
            remountInvulnerabilitySeconds = Mathf.Max(0.1f, effect.remountInvulnerabilitySeconds);

            emergencyPistolData = effect.emergencyPistolData;
            rescueBarPrefab = effect.rescueBarPrefab;
            wreckFrames = effect.wreckFrames;
            wreckExplosionFrames = effect.wreckExplosionFrames;
            wreckChunkFrames = effect.wreckChunkFrames;
            playerParachuteFrames = effect.playerParachuteFrames;
            droneParachuteFrames = effect.droneParachuteFrames;
            smokeFrames = effect.smokeFrames;
            shadowSprite = effect.shadowSprite;
            descendingDroneBackSprite = effect.descendingDroneBackSprite;
            descendingDroneFrontSprite = effect.descendingDroneFrontSprite;

            // 진행 중 쿨타임이 레벨 상승으로 줄어든 새 상한보다 크면 상한에 맞춥니다(초기화는 금지).
            if (cooldownRemaining > cooldownDuration)
            {
                cooldownRemaining = cooldownDuration;
            }

            RefreshOwnerReferences();
            SyncSubscriptions();
        }

        public void RequestRemoveEmergencyButton(object source)
        {
            if (effectSource != source) return;
            relicPendingRemove = true;
        }

        public void FlushPendingRemovals()
        {
            if (!relicPendingRemove) return;
            relicPendingRemove = false;
            relicEquipped = false;
            effectSource = null;
            // 이미 시작된 비상 상태와 남은 쿨타임은 유지합니다.
        }

        /// <summary>
        /// PlayerManager.SynchronizeWeapon이 호출될 때, 비상 상태에서 발키리를 되돌려 장착하지 않고
        /// 비상 권총을 유지하거나(다른 무기로 바꾸면 그 무기를 허용) 복귀하도록 중재합니다.
        /// </summary>
        public bool TryResolveSynchronizedWeaponOverride(
            WeaponData equippedSlotWeapon,
            out WeaponBase overridePrefab,
            out WeaponData overrideData)
        {
            overridePrefab = null;
            overrideData = null;

            if (!IsEmergencyActive || emergencyPistolData == null || emergencyPistolData.weaponPrefab == null)
            {
                return false;
            }

            bool slotIsValkyrie = IsValkyrieWeaponData(equippedSlotWeapon);
            if (!slotIsValkyrie)
            {
                holdingOtherWeaponDuringEmergency = true;
                if (state == ValkyrieEmergencyState.Remounting)
                {
                    CancelRemountToFullGaugeOnFoot();
                }
                SyncOnFootMoveSpeedModifier();
                SyncRescueBarPresentation(false);
                relicRuntime?.NotifyEmergencyStateChanged();
                return false;
            }

            // 발키리 슬롯을 다시 선택했거나 유지 중인 경우
            holdingOtherWeaponDuringEmergency = false;
            savedValkyrieData = equippedSlotWeapon;
            SyncOnFootMoveSpeedModifier();
            SyncRescueBarPresentation(false);
            relicRuntime?.NotifyEmergencyStateChanged();

            if (state == ValkyrieEmergencyState.OnFoot && rescueGauge >= 1f)
            {
                StartRemountDescent();
            }

            overridePrefab = emergencyPistolData.weaponPrefab;
            overrideData = emergencyPistolData;
            return true;
        }

        public bool CanTriggerEmergency()
        {
            if (!isActiveAndEnabled || !relicEquipped || state != ValkyrieEmergencyState.Ready) return false;
            if (cooldownRemaining > 0f) return false;
            return GetMountedValkyrie() != null;
        }

        private bool TryPreventDeath()
        {
            FlushPendingRemovals();
            if (!CanTriggerEmergency()) return false;

            ValkyrieWeapon drone = GetMountedValkyrie();
            if (drone == null || playerHealth == null || playerHealth.MaxHealth <= 0f) return false;

            TriggerEmergencyEjection(drone);
            return true;
        }

        private void TriggerEmergencyEjection(ValkyrieWeapon drone)
        {
            triggerCount++;
            savedValkyrieData = drone.weaponData;
            holdingOtherWeaponDuringEmergency = false;
            state = ValkyrieEmergencyState.Ejecting;
            ejectElapsed = 0f;
            rescueGauge = 0f;
            damageGaugeBucket = 0f;
            hasFlashedFullGauge = false;
            isPlayerParachuteFolding = false;
            playerParachuteFoldElapsed = 0f;

            // 체력 20% 복구 + 무적 1초
            float surviveHealth = Mathf.Max(1f, playerHealth.MaxHealth * surviveHealthRatio);
            playerHealth.ReviveWithHealth(surviveHealth);
            playerHealth.GrantTemporaryInvulnerability(ejectInvulnerabilitySeconds);

            // 이동·공격·대시 입력 잠금 (누른 상태는 유지되어 착지 뒤 정상 동작)
            playerController?.SetExternalControlLock(this, true);

            // 조준 반대쪽 안전 거리 계산
            Vector3 startPos = playerManager != null ? playerManager.transform.position : transform.position;
            Vector2 aimDir = ResolveAimDirection(startPos, drone);
            Vector2 retreatDir = aimDir.sqrMagnitude > 0.0001f ? -aimDir.normalized : Vector2.left;
            ejectStartPos = startPos;
            ejectTargetPos = ComputeSafeRetreatPosition(startPos, retreatDir, retreatDistance);

            // 부서진 드론 연출 시작
            StartWreckSequence(startPos, drone.CurrentVerticalOffset, drone.CurrentFacing, drone.CurrentFlipX);

            // 비상 권총 장착 (장비 칸과 저장 데이터에는 발키리 유지)
            EquipEmergencyPistol();

            // 공군 세트(이속 +8%, 호위 드론) 유지 통지
            relicRuntime?.NotifyEmergencyStateChanged();

            EnsureVisualObjects();
            SetCurrentWeaponRenderersVisible(false);
            SyncEjectionVisuals(0f);
            SyncRescueBarPresentation(false);
        }

        private void EquipEmergencyPistol()
        {
            if (playerCombat == null || emergencyPistolData == null || emergencyPistolData.weaponPrefab == null) return;
            playerCombat.EquipWeapon(emergencyPistolData.weaponPrefab, emergencyPistolData);
            if (playerCombat.currentWeapon is ValkyrieEmergencyPistolWeapon pistol)
            {
                pistol.BindValkyrieReference(savedValkyrieData);
            }
        }

        private void FinishEjectionAndEnterOnFoot()
        {
            if (state != ValkyrieEmergencyState.Ejecting) return;

            if (playerManager != null)
            {
                playerManager.transform.position = ejectTargetPos;
            }
            if (playerRigidbody != null)
            {
                playerRigidbody.position = ejectTargetPos;
                playerRigidbody.velocity = Vector2.zero;
            }

            eightDirectionSprite?.ClearExternalVerticalOffset(this);
            if (playerGroundShadowRenderer != null) playerGroundShadowRenderer.enabled = false;
            playerController?.SetExternalControlLock(this, false);

            state = ValkyrieEmergencyState.OnFoot;
            SetCurrentWeaponRenderersVisible(true);
            isPlayerParachuteFolding = true;
            playerParachuteFoldElapsed = 0f;

            SyncOnFootMoveSpeedModifier();
            SyncRescueBarPresentation(false);
            relicRuntime?.NotifyEmergencyStateChanged();
        }

        private void StartRemountDescent()
        {
            if (state != ValkyrieEmergencyState.OnFoot) return;
            if (holdingOtherWeaponDuringEmergency || !TryResolveRemountValkyrieData(out _)) return;
            state = ValkyrieEmergencyState.Remounting;
            remountElapsed = 0f;
            isDroneParachuteDetached = false;
            detachedParachuteElapsed = 0f;
            EnsureVisualObjects();
            if (droneParachuteRenderer != null)
            {
                droneParachuteRenderer.color = Color.white;
            }
            SyncRemountVisuals(0f);
        }

        private void CancelRemountToFullGaugeOnFoot()
        {
            if (state != ValkyrieEmergencyState.Remounting) return;
            state = ValkyrieEmergencyState.OnFoot;
            remountElapsed = 0f;
            rescueGauge = 1f;
            eightDirectionSprite?.ClearExternalVerticalOffset(this);
            if (descendingShadowRenderer != null) descendingShadowRenderer.enabled = false;
            if (descendingDroneBackRenderer != null) descendingDroneBackRenderer.enabled = false;
            if (descendingDroneFrontRenderer != null) descendingDroneFrontRenderer.enabled = false;
            if (droneParachuteRenderer != null)
            {
                droneParachuteRenderer.enabled = false;
                droneParachuteRenderer.color = Color.white;
            }
        }

        private bool TryResolveRemountValkyrieData(out WeaponData targetValkyrie)
        {
            targetValkyrie = null;
            EquipmentDataManager equipMgr = playerManager != null ? playerManager.EquipmentDataManager : null;
            if (equipMgr != null)
            {
                WeaponData slotWeapon = equipMgr.GetEquipment(EquipmentSlotType.Weapon) as WeaponData;
                if (!IsValkyrieWeaponData(slotWeapon))
                {
                    return false;
                }
                targetValkyrie = slotWeapon;
                savedValkyrieData = slotWeapon;
                return true;
            }

            if (IsValkyrieWeaponData(savedValkyrieData))
            {
                targetValkyrie = savedValkyrieData;
                return true;
            }
            return false;
        }

        private void FinishRemount()
        {
            if (state != ValkyrieEmergencyState.Remounting) return;

            if (holdingOtherWeaponDuringEmergency || !TryResolveRemountValkyrieData(out WeaponData valkyrieToEquip))
            {
                holdingOtherWeaponDuringEmergency = true;
                CancelRemountToFullGaugeOnFoot();
                SyncOnFootMoveSpeedModifier();
                SyncRescueBarPresentation(false);
                relicRuntime?.NotifyEmergencyStateChanged();
                return;
            }

            remountCount++;
            eightDirectionSprite?.ClearExternalVerticalOffset(this);
            if (playerGroundShadowRenderer != null) playerGroundShadowRenderer.enabled = false;
            if (descendingShadowRenderer != null) descendingShadowRenderer.enabled = false;
            if (descendingDroneBackRenderer != null) descendingDroneBackRenderer.enabled = false;
            if (descendingDroneFrontRenderer != null) descendingDroneFrontRenderer.enabled = false;

            // 낙하산 분리 후 옆으로 날아가며 접힘 연출
            Vector3 playerPos = playerManager != null ? playerManager.transform.position : transform.position;
            isDroneParachuteDetached = true;
            detachedParachuteElapsed = 0f;
            detachedParachutePos = playerPos + new Vector3(0f, DroneParachuteRimOffsetY, 0f);
            detachedParachuteDriftSign = (playerSprite != null && playerSprite.flipX) ? 1f : -1f;
            if (droneParachuteRenderer != null)
            {
                droneParachuteRenderer.color = Color.white;
            }

            // 착지 바닥 연기 좌우 확산
            SpawnRemountLandingSmoke(playerPos);

            // 맨몸 이동 속도 버프 제거 및 게이지 바 숨김
            state = ValkyrieEmergencyState.Ready;
            holdingOtherWeaponDuringEmergency = false;
            rescueGauge = 0f;
            damageGaugeBucket = 0f;
            hasFlashedFullGauge = false;
            SyncOnFootMoveSpeedModifier();
            SyncRescueBarPresentation(false);

            // 현재 장비 칸의 발키리(또는 동일 발키리)로 복귀 장착
            if (playerCombat != null && valkyrieToEquip != null && valkyrieToEquip.weaponPrefab != null)
            {
                playerCombat.EquipWeapon(valkyrieToEquip.weaponPrefab, valkyrieToEquip);
            }

            // 체력 20% 회복 + 무적 0.5초
            if (playerHealth != null && playerHealth.CurrentHealth > 0f)
            {
                playerHealth.Heal(playerHealth.MaxHealth * remountHealRatio);
                playerHealth.GrantTemporaryInvulnerability(remountInvulnerabilitySeconds);
            }

            // 과열·미사일 연사 상태 초기화
            if (relicRuntime != null)
            {
                relicRuntime.ResetRotaryHeatState(clearSmoke: true);
                relicRuntime.ResetMissileSalvoForEmergencyRemount();
                relicRuntime.NotifyEmergencyStateChanged();
            }

            // 재탑승 시점부터 쿨타임 시작
            cooldownRemaining = cooldownDuration;
        }

        private void HandleEnemyDamagedByPlayer(float damageAmount)
        {
            if (state != ValkyrieEmergencyState.OnFoot || holdingOtherWeaponDuringEmergency) return;
            if (damageAmount <= 0f || rescueGauge >= 1f) return;

            float pistolDps = ResolveCurrentPistolDps();
            if (pistolDps <= 0.001f) return;

            // 기준: 권총을 쉬지 않고 맞히면 targetPistolHitFillSeconds(9초)에 가득
            // passiveFill(9s) = 9/20 = 0.45, damageFill(9s) = 0.55 => rate = (1 - target/passive) / target
            float passiveFractionAtTarget = Mathf.Clamp01(targetPistolHitFillSeconds / Mathf.Max(1f, passiveGaugeFillSeconds));
            float damageRatePerDpsSecond = Mathf.Max(0f, (1f - passiveFractionAtTarget) / Mathf.Max(0.1f, targetPistolHitFillSeconds));
            float rawGain = (damageAmount / pistolDps) * damageRatePerDpsSecond;

            float allowedGain = Mathf.Min(rawGain, Mathf.Max(0f, damageGaugeBucket));
            if (allowedGain <= 0f) return;

            damageGaugeBucket -= allowedGain;
            AddRescueGauge(allowedGain);
        }

        private float ResolveCurrentPistolDps()
        {
            if (playerCombat != null && playerCombat.currentWeapon is ValkyrieEmergencyPistolWeapon pistol)
            {
                return pistol.CurrentPistolDps;
            }

            if (savedValkyrieData != null && savedValkyrieData.damage > 0f && savedValkyrieData.cooldown > 0f)
            {
                float valkMult = playerManager != null ? playerManager.GetWeaponDamageMultiplier(savedValkyrieData) : 1f;
                float attackSpeed = playerManager != null && playerManager.currentPlayerData != null
                    ? Mathf.Max(0.1f, playerManager.currentPlayerData.rangedSpeed) : 1f;
                float valkCd = Mathf.Max(0.02f, savedValkyrieData.cooldown / attackSpeed);
                return (savedValkyrieData.damage * valkMult / valkCd) * 0.5f;
            }

            return 12.5f;
        }

        private void AddRescueGauge(float amount)
        {
            if (amount <= 0f || rescueGauge >= 1f) return;
            rescueGauge = Mathf.Clamp01(rescueGauge + amount);

            bool justFilled = rescueGauge >= 1f && !hasFlashedFullGauge;
            if (justFilled)
            {
                hasFlashedFullGauge = true;
            }

            SyncRescueBarPresentation(justFilled);

            if (rescueGauge >= 1f && state == ValkyrieEmergencyState.OnFoot && !holdingOtherWeaponDuringEmergency)
            {
                StartRemountDescent();
            }
        }

        public void StepSimulation(float deltaTime)
        {
            RefreshOwnerReferences();
            SyncSubscriptions();
            FlushPendingRemovals();

            if (deltaTime <= 0f) return;

            // 부서진 드론/파편 및 분리된 낙하산 연출은 상태와 무관하게 끝까지 재생
            if (wreckSequenceActive) StepWreckSequence(deltaTime);
            if (isPlayerParachuteFolding) StepPlayerParachuteFold(deltaTime);
            if (isDroneParachuteDetached) StepDetachedDroneParachute(deltaTime);
            if (smokeHost != null) smokeHost.Step(deltaTime);
            if (rescueBarInstance != null && rescueBarInstance.IsVisible)
            {
                rescueBarInstance.TickVisuals(deltaTime);
                rescueBarInstance.UpdateTransformAndSorting();
            }

            if (playerHealth != null && playerHealth.CurrentHealth <= 0f)
            {
                return;
            }

            if (state == ValkyrieEmergencyState.Ready)
            {
                if (cooldownRemaining > 0f)
                {
                    cooldownRemaining = Mathf.Max(0f, cooldownRemaining - deltaTime);
                }
                return;
            }

            if (state == ValkyrieEmergencyState.Ejecting)
            {
                ejectElapsed += deltaTime;
                float progress = Mathf.Clamp01(ejectElapsed / Mathf.Max(0.05f, ejectDuration));
                SyncEjectionVisuals(progress);
                if (ejectElapsed >= ejectDuration)
                {
                    FinishEjectionAndEnterOnFoot();
                }
                return;
            }

            if (state == ValkyrieEmergencyState.OnFoot)
            {
                // 초당 피해 게이지 상한 버킷 충전 (최소 minGaugeFillSeconds(6초) 보장)
                float passiveRate = 1f / Mathf.Max(1f, passiveGaugeFillSeconds);
                float maxTotalRate = 1f / Mathf.Max(1f, minGaugeFillSeconds);
                float maxDamageRate = Mathf.Max(0f, maxTotalRate - passiveRate);
                float bucketCap = maxDamageRate * 0.35f;
                damageGaugeBucket = Mathf.Min(bucketCap, damageGaugeBucket + maxDamageRate * deltaTime);

                // 가만히 있어도 20초에 가득
                AddRescueGauge(passiveRate * deltaTime);
                SyncRescueBarPresentation(false);
                return;
            }

            if (state == ValkyrieEmergencyState.Remounting)
            {
                remountElapsed += deltaTime;
                float progress = Mathf.Clamp01(remountElapsed / Mathf.Max(0.05f, remountDescentDuration));
                SyncRemountVisuals(progress);
                if (remountElapsed >= remountDescentDuration)
                {
                    FinishRemount();
                }
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            RefreshOwnerReferences();
            SyncSubscriptions();

            if (playerManager != null)
            {
                Vector3 currentPos = playerManager.transform.position;
                if (dungeonManager == null && hasLastPlayerPosition &&
                    (currentPos - lastPlayerPosition).sqrMagnitude >= TeleportRoomResetDistanceSqr)
                {
                    HandleRoomTransition();
                }
                lastPlayerPosition = currentPos;
                hasLastPlayerPosition = true;
            }

            StepSimulation(Time.deltaTime);
        }

        private void LateUpdate()
        {
            FlushPendingRemovals();
            if (state == ValkyrieEmergencyState.Ejecting)
            {
                float progress = Mathf.Clamp01(ejectElapsed / Mathf.Max(0.05f, ejectDuration));
                SyncEjectionVisuals(progress);
            }
            else if (state == ValkyrieEmergencyState.Remounting)
            {
                float progress = Mathf.Clamp01(remountElapsed / Mathf.Max(0.05f, remountDescentDuration));
                SyncRemountVisuals(progress);
            }
        }

        // ============================================================
        // 탈출·재탑승·부서진 드론 연출
        // ============================================================
        private void SyncEjectionVisuals(float progress)
        {
            EnsureVisualObjects();
            Vector3 groundPos = Vector3.Lerp(ejectStartPos, ejectTargetPos, EaseOutCubic(progress));
            if (playerManager != null)
            {
                playerManager.transform.position = groundPos;
            }
            if (playerRigidbody != null)
            {
                playerRigidbody.position = groundPos;
                playerRigidbody.velocity = Vector2.zero;
            }

            // 처음 25% 구간에서 빠르게 솟구치고, 이후 낙하산으로 천천히 하강
            float height;
            if (progress < 0.25f)
            {
                float riseT = progress / 0.25f;
                height = Mathf.Sin(riseT * Mathf.PI * 0.5f) * ejectPeakHeight;
            }
            else
            {
                float fallT = (progress - 0.25f) / 0.75f;
                height = Mathf.Cos(fallT * Mathf.PI * 0.5f) * ejectPeakHeight;
            }

            eightDirectionSprite?.SetExternalVerticalOffset(this, height);

            int layerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int playerOrder = playerSprite != null ? playerSprite.sortingOrder : 2;

            if (playerGroundShadowRenderer != null)
            {
                playerGroundShadowRenderer.sprite = shadowSprite;
                playerGroundShadowRenderer.transform.position = new Vector3(groundPos.x, groundPos.y + ejectPlayerShadowOffsetY, 0f);
                float scale = Mathf.Lerp(0.55f, 0.32f, Mathf.Clamp01(height / Mathf.Max(0.1f, ejectPeakHeight)));
                playerGroundShadowRenderer.transform.localScale = new Vector3(scale, scale, 1f);
                playerGroundShadowRenderer.sortingLayerID = layerId;
                playerGroundShadowRenderer.sortingOrder = playerOrder - 2;
                playerGroundShadowRenderer.enabled = shadowSprite != null;
            }

            if (playerParachuteRenderer != null)
            {
                if (progress >= parachuteOpenProgress && playerParachuteFrames != null && playerParachuteFrames.Length >= 4)
                {
                    float openT = Mathf.Clamp01((progress - parachuteOpenProgress) / 0.18f);
                    int frame = Mathf.Clamp(Mathf.FloorToInt(openT * 4f), 0, 3);
                    playerParachuteRenderer.sprite = playerParachuteFrames[frame];
                    playerParachuteRenderer.transform.position = new Vector3(
                        groundPos.x,
                        groundPos.y + height + PlayerParachuteShoulderOffsetY,
                        0f);
                    playerParachuteRenderer.sortingLayerID = layerId;
                    playerParachuteRenderer.sortingOrder = playerOrder - 1;
                    playerParachuteRenderer.enabled = true;
                }
                else
                {
                    playerParachuteRenderer.enabled = false;
                }
            }
        }

        private void StepPlayerParachuteFold(float deltaTime)
        {
            playerParachuteFoldElapsed += deltaTime;
            if (playerParachuteRenderer == null || playerParachuteFrames == null || playerParachuteFrames.Length < 6)
            {
                isPlayerParachuteFolding = false;
                if (playerParachuteRenderer != null) playerParachuteRenderer.enabled = false;
                return;
            }

            const float FoldDuration = 0.22f;
            if (playerParachuteFoldElapsed >= FoldDuration)
            {
                isPlayerParachuteFolding = false;
                playerParachuteRenderer.enabled = false;
                return;
            }

            Vector3 playerPos = playerManager != null ? playerManager.transform.position : transform.position;
            int frame = playerParachuteFoldElapsed < FoldDuration * 0.5f ? 4 : 5;
            playerParachuteRenderer.sprite = playerParachuteFrames[frame];
            playerParachuteRenderer.transform.position = new Vector3(
                playerPos.x,
                playerPos.y + PlayerParachuteShoulderOffsetY * (1f - playerParachuteFoldElapsed / FoldDuration * 0.4f),
                0f);
            playerParachuteRenderer.enabled = true;
        }

        private void SyncRemountVisuals(float progress)
        {
            EnsureVisualObjects();
            Vector3 playerPos = playerManager != null ? playerManager.transform.position : transform.position;
            int layerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int playerOrder = playerSprite != null ? playerSprite.sortingOrder : 2;

            float droneHeight = Mathf.Lerp(DescendingDroneStartHeight, 0f, EaseInOutQuad(progress));
            Vector3 dronePos = new Vector3(playerPos.x, playerPos.y + droneHeight, 0f);

            if (descendingShadowRenderer != null)
            {
                descendingShadowRenderer.sprite = shadowSprite;
                descendingShadowRenderer.transform.position = new Vector3(playerPos.x, playerPos.y + descendingShadowOffsetY, 0f);
                float shadowScale = Mathf.Lerp(0.25f, 1.0f, progress);
                descendingShadowRenderer.transform.localScale = new Vector3(shadowScale, shadowScale, 1f);
                descendingShadowRenderer.sortingLayerID = layerId;
                descendingShadowRenderer.sortingOrder = playerOrder - 2;
                descendingShadowRenderer.enabled = shadowSprite != null;
            }

            if (descendingDroneBackRenderer != null)
            {
                descendingDroneBackRenderer.sprite = descendingDroneBackSprite;
                descendingDroneBackRenderer.transform.position = dronePos;
                descendingDroneBackRenderer.sortingLayerID = layerId;
                descendingDroneBackRenderer.sortingOrder = playerOrder - 1;
                descendingDroneBackRenderer.enabled = descendingDroneBackSprite != null;
            }

            if (descendingDroneFrontRenderer != null)
            {
                descendingDroneFrontRenderer.sprite = descendingDroneFrontSprite;
                descendingDroneFrontRenderer.transform.position = dronePos;
                descendingDroneFrontRenderer.sortingLayerID = layerId;
                descendingDroneFrontRenderer.sortingOrder = playerOrder + 2;
                descendingDroneFrontRenderer.enabled = descendingDroneFrontSprite != null;
            }

            if (droneParachuteRenderer != null && droneParachuteFrames != null && droneParachuteFrames.Length >= 2)
            {
                int swayFrame = (Mathf.FloorToInt(remountElapsed / 0.16f) & 1);
                droneParachuteRenderer.sprite = droneParachuteFrames[swayFrame];
                droneParachuteRenderer.color = Color.white;
                droneParachuteRenderer.transform.position = new Vector3(dronePos.x, dronePos.y + DroneParachuteRimOffsetY, 0f);
                droneParachuteRenderer.sortingLayerID = layerId;
                droneParachuteRenderer.sortingOrder = playerOrder + 3;
                droneParachuteRenderer.enabled = true;
            }

            // 마지막 0.25초에 캐릭터가 살짝 뛰어올라 탑승
            float hopStart = Mathf.Max(0f, remountDescentDuration - remountHopDuration);
            if (remountElapsed >= hopStart && remountHopDuration > 0.01f)
            {
                float hopT = Mathf.Clamp01((remountElapsed - hopStart) / remountHopDuration);
                float hopHeight = Mathf.Sin(hopT * Mathf.PI) * RemountHopHeight;
                eightDirectionSprite?.SetExternalVerticalOffset(this, hopHeight);
            }
            else
            {
                eightDirectionSprite?.ClearExternalVerticalOffset(this);
            }
        }

        private void StepDetachedDroneParachute(float deltaTime)
        {
            detachedParachuteElapsed += deltaTime;
            const float DetachDuration = 0.45f;
            if (droneParachuteRenderer == null || droneParachuteFrames == null || droneParachuteFrames.Length < 4 ||
                detachedParachuteElapsed >= DetachDuration)
            {
                isDroneParachuteDetached = false;
                if (droneParachuteRenderer != null) droneParachuteRenderer.enabled = false;
                return;
            }

            float t = detachedParachuteElapsed / DetachDuration;
            detachedParachutePos += new Vector3(detachedParachuteDriftSign * 1.4f * deltaTime, (0.45f - t * 0.9f) * deltaTime, 0f);
            droneParachuteRenderer.transform.position = detachedParachutePos;
            droneParachuteRenderer.sprite = droneParachuteFrames[t < 0.5f ? 2 : 3];
            Color c = droneParachuteRenderer.color;
            c.a = Mathf.Lerp(1f, 0f, Mathf.Clamp01((t - 0.5f) * 2f));
            droneParachuteRenderer.color = c;
            droneParachuteRenderer.enabled = true;
        }

        private void StartWreckSequence(Vector3 startPos, float startVerticalOffset, ValkyrieFacing facing, bool flipX)
        {
            EnsureVisualObjects();
            wreckSequenceActive = true;
            wreckElapsed = 0f;
            wreckBasePos = new Vector3(startPos.x, startPos.y, 0f);
            wreckStartYOffset = startVerticalOffset;
            wreckFacing = facing;
            wreckFlipX = flipX;
            wreckExplosionStarted = false;
            wreckBurstTriggered = false;
            wreckSmokeTimer = 0f;
            wreckSmokeCounter = 0;

            int layerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int playerOrder = playerSprite != null ? playerSprite.sortingOrder : 2;
            int dirRow = ToWreckDirectionRow(facing);

            if (wreckShadowRenderer != null)
            {
                wreckShadowRenderer.sprite = shadowSprite;
                wreckShadowRenderer.transform.position = new Vector3(wreckBasePos.x, wreckBasePos.y + wreckShadowOffsetY, 0f);
                wreckShadowRenderer.transform.localScale = Vector3.one;
                wreckShadowRenderer.sortingLayerID = layerId;
                wreckShadowRenderer.sortingOrder = playerOrder - 2;
                wreckShadowRenderer.enabled = shadowSprite != null;
            }

            if (wreckBodyRenderer != null)
            {
                Sprite sp = (wreckFrames != null && dirRow >= 0 && dirRow < wreckFrames.Length)
                    ? wreckFrames[dirRow] : null;
                wreckBodyRenderer.sprite = sp;
                wreckBodyRenderer.flipX = flipX;
                wreckBodyRenderer.transform.position = new Vector3(wreckBasePos.x, wreckBasePos.y + wreckStartYOffset, 0f);
                wreckBodyRenderer.sortingLayerID = layerId;
                wreckBodyRenderer.sortingOrder = playerOrder;
                wreckBodyRenderer.enabled = sp != null;
            }

            if (wreckExplosionRenderer != null)
            {
                wreckExplosionRenderer.enabled = false;
            }
            HideAllChunks();
        }

        private void StepWreckSequence(float deltaTime)
        {
            wreckElapsed += deltaTime;

            int layerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int playerOrder = playerSprite != null ? playerSprite.sortingOrder : 2;

            // 1. 기체 낙하(0.25초, -0.28유닛) + 좌우 흔들림 + 연기
            if (!wreckBurstTriggered)
            {
                float dropT = Mathf.Clamp01(wreckElapsed / Mathf.Max(0.05f, wreckDropDuration));
                float dropY = Mathf.Lerp(wreckStartYOffset, -wreckDropDistance, EaseInQuad(dropT));
                float shakeX = Mathf.Sin(wreckElapsed * WreckShakeFrequency) * WreckShakeAmplitude;
                if (wreckBodyRenderer != null)
                {
                    wreckBodyRenderer.transform.position = new Vector3(wreckBasePos.x + shakeX, wreckBasePos.y + dropY, 0f);
                }

                wreckSmokeTimer -= deltaTime;
                if (wreckSmokeTimer <= 0f)
                {
                    wreckSmokeTimer = WreckSmokeInterval;
                    SpawnSmokePuff(new Vector3(wreckBasePos.x + shakeX, wreckBasePos.y + dropY + 0.1f, 0f), layerId, playerOrder + 2);
                }
            }

            // 2. 발동 0.45초 뒤 폭발 시트 재생 (피해·밀치기 없음)
            float explosionTotalDuration = wreckExplosionFrames != null
                ? wreckExplosionFrames.Length * wreckExplosionFrameDuration
                : 0f;
            if (wreckElapsed >= wreckExplosionDelay && wreckExplosionFrames != null && wreckExplosionFrames.Length > 0)
            {
                wreckExplosionStarted = true;
                float expElapsed = wreckElapsed - wreckExplosionDelay;
                int expFrame = Mathf.FloorToInt(expElapsed / Mathf.Max(0.005f, wreckExplosionFrameDuration));

                // 폭발 6번째 칸(index 5 = 0.25초)에서 기체 숨김 + 파편 5개 발사
                if (!wreckBurstTriggered && expFrame >= wreckBurstFrameNumber - 1)
                {
                    wreckBurstTriggered = true;
                    if (wreckBodyRenderer != null) wreckBodyRenderer.enabled = false;
                    if (wreckShadowRenderer != null) wreckShadowRenderer.enabled = false;
                    LaunchWreckChunks(layerId, playerOrder + 1);
                }

                if (wreckExplosionRenderer != null)
                {
                    if (expFrame >= 0 && expFrame < wreckExplosionFrames.Length)
                    {
                        wreckExplosionRenderer.sprite = wreckExplosionFrames[expFrame];
                        // 피벗(바닥 중심)을 기체 아래 바닥 높이에 맞춤
                        wreckExplosionRenderer.transform.position = new Vector3(wreckBasePos.x, wreckBasePos.y + wreckExplosionOffsetY, 0f);
                        wreckExplosionRenderer.sortingLayerID = layerId;
                        wreckExplosionRenderer.sortingOrder = playerOrder + 4;
                        wreckExplosionRenderer.enabled = true;
                    }
                    else
                    {
                        wreckExplosionRenderer.enabled = false;
                    }
                }
            }

            // 3. 파편 5개 물리 및 깜빡임 소멸
            bool anyChunkAlive = StepWreckChunks(deltaTime);

            if (wreckExplosionStarted && wreckElapsed >= wreckExplosionDelay + explosionTotalDuration && !anyChunkAlive)
            {
                wreckSequenceActive = false;
                if (wreckExplosionRenderer != null) wreckExplosionRenderer.enabled = false;
                if (wreckBodyRenderer != null) wreckBodyRenderer.enabled = false;
                if (wreckShadowRenderer != null) wreckShadowRenderer.enabled = false;
            }
        }

        private void LaunchWreckChunks(int layerId, int sortingOrder)
        {
            if (wreckChunkFrames == null || wreckChunkFrames.Length == 0) return;
            Vector2 chunkGroundOrigin = new Vector2(wreckBasePos.x, wreckBasePos.y + wreckChunkGroundOffsetY);
            for (int i = 0; i < chunkSlots.Length; i++)
            {
                ref ChunkSlot slot = ref chunkSlots[i];
                if (slot.Renderer == null) continue;
                slot.Active = true;
                slot.Position = chunkGroundOrigin;
                slot.Velocity = ChunkBaseDirections[i].normalized * ChunkSpeeds[i];
                slot.Height = 0.25f;
                slot.VerticalVelocity = ChunkLaunchHeights[i];
                slot.Elapsed = 0f;
                slot.Lifetime = wreckChunkLifetime;
                slot.Renderer.sprite = wreckChunkFrames[i % wreckChunkFrames.Length];
                slot.Renderer.sortingLayerID = layerId;
                slot.Renderer.sortingOrder = sortingOrder;
                slot.Renderer.transform.position = new Vector3(slot.Position.x, slot.Position.y + slot.Height, 0f);
                slot.Renderer.enabled = true;
            }
        }

        private bool StepWreckChunks(float deltaTime)
        {
            bool anyAlive = false;
            const float Gravity = 9.5f;
            for (int i = 0; i < chunkSlots.Length; i++)
            {
                ref ChunkSlot slot = ref chunkSlots[i];
                if (!slot.Active || slot.Renderer == null) continue;

                slot.Elapsed += deltaTime;
                if (slot.Elapsed >= slot.Lifetime)
                {
                    slot.Active = false;
                    slot.Renderer.enabled = false;
                    continue;
                }

                anyAlive = true;
                slot.Position += slot.Velocity * deltaTime;
                slot.Velocity *= Mathf.Max(0f, 1f - 2.2f * deltaTime);
                slot.VerticalVelocity -= Gravity * deltaTime;
                slot.Height += slot.VerticalVelocity * deltaTime;
                if (slot.Height < 0f)
                {
                    slot.Height = 0f;
                    slot.VerticalVelocity = Mathf.Abs(slot.VerticalVelocity) * 0.35f;
                    slot.Velocity *= 0.65f;
                }

                slot.Renderer.transform.position = new Vector3(slot.Position.x, slot.Position.y + slot.Height, 0f);

                // 후반 40% 구간에서 깜빡이며 사라짐
                float norm = slot.Elapsed / Mathf.Max(0.1f, slot.Lifetime);
                bool visible = norm < 0.6f || ((Mathf.FloorToInt(slot.Elapsed * 20f) & 1) == 0);
                slot.Renderer.enabled = visible;
            }
            return anyAlive;
        }

        private void HideAllChunks()
        {
            for (int i = 0; i < chunkSlots.Length; i++)
            {
                chunkSlots[i].Active = false;
                if (chunkSlots[i].Renderer != null) chunkSlots[i].Renderer.enabled = false;
            }
        }

        private void SpawnRemountLandingSmoke(Vector3 groundPos)
        {
            int layerId = playerSprite != null ? playerSprite.sortingLayerID : 0;
            int playerOrder = playerSprite != null ? playerSprite.sortingOrder : 2;
            float smokeY = groundPos.y + remountSmokeOffsetY;
            SpawnSmokePuff(new Vector3(groundPos.x - 0.42f, smokeY, 0f), layerId, playerOrder + 1);
            SpawnSmokePuff(new Vector3(groundPos.x - 0.20f, smokeY - 0.04f, 0f), layerId, playerOrder + 1);
            SpawnSmokePuff(new Vector3(groundPos.x + 0.20f, smokeY - 0.04f, 0f), layerId, playerOrder + 1);
            SpawnSmokePuff(new Vector3(groundPos.x + 0.42f, smokeY, 0f), layerId, playerOrder + 1);
        }

        private void SpawnSmokePuff(Vector3 worldPos, int layerId, int order)
        {
            if (smokeFrames == null || smokeFrames.Length == 0) return;
            if (smokeHost == null)
            {
                Material mat = playerSprite != null ? playerSprite.sharedMaterial : null;
                smokeHost = ValkyrieHeatSmokeHost.Create(gameObject.scene, mat);
            }
            if (smokeHost == null) return;
            int setIdx = wreckSmokeCounter & 1;
            wreckSmokeCounter++;
            smokeHost.SpawnSmoke(worldPos, smokeFrames, setIdx, layerId, order);
        }

        // ============================================================
        // 안전 후퇴 거리·보조 로직
        // ============================================================
        public Vector3 ComputeSafeRetreatPosition(Vector3 origin, Vector2 direction, float maxDistance)
        {
            if (maxDistance <= 0.01f || direction.sqrMagnitude <= 0.0001f) return origin;
            Vector2 dir = direction.normalized;
            int obstacleMask = LayerMask.GetMask("Wall", "Obstacle", "PlayerOnlyObstacle", "Water");

            float safeDist = maxDistance;
            if (obstacleMask != 0)
            {
                int hitCount = Physics2D.CircleCastNonAlloc(
                    origin,
                    PlayerColliderProbeRadius,
                    dir,
                    retreatCastHits,
                    maxDistance,
                    obstacleMask);
                for (int i = 0; i < hitCount; i++)
                {
                    Collider2D col = retreatCastHits[i].collider;
                    if (col == null || col.isTrigger) continue;
                    float hitDist = Mathf.Max(0f, retreatCastHits[i].distance - RetreatSafetyMargin);
                    if (hitDist < safeDist) safeDist = hitDist;
                }
            }

            // 방 경계 밖으로 나가지 않게 보정
            RoomFirstDungeonGenerator.Room currentRoom = dungeonManager != null ? dungeonManager.CurrentPlayerRoom : null;
            if (currentRoom != null && safeDist > 0f)
            {
                const int Steps = 12;
                float clamped = 0f;
                for (int s = 1; s <= Steps; s++)
                {
                    float candidateDist = safeDist * (s / (float)Steps);
                    Vector2 candidate = (Vector2)origin + dir * candidateDist;
                    if (IsInsideRoom(candidate, currentRoom))
                    {
                        clamped = candidateDist;
                    }
                    else
                    {
                        break;
                    }
                }
                safeDist = clamped;
            }

            if (safeDist < 0.05f) return origin;
            return origin + (Vector3)(dir * safeDist);
        }

        private bool IsInsideRoom(Vector2 point, RoomFirstDungeonGenerator.Room room)
        {
            if (room == null) return true;
            if (dungeonManager != null)
            {
                RoomFirstDungeonGenerator.Room found = dungeonManager.FindRoomAt(Vector2Int.FloorToInt(point));
                if (found != null) return found == room;
            }
            if (room.size.x > 0 && room.size.y > 0)
            {
                Vector2 half = (Vector2)room.size * 0.5f - new Vector2(0.5f, 0.5f);
                return Mathf.Abs(point.x - room.center.x) <= Mathf.Max(0.2f, half.x) &&
                       Mathf.Abs(point.y - room.center.y) <= Mathf.Max(0.2f, half.y);
            }
            return true;
        }

        private Vector2 ResolveAimDirection(Vector3 playerPos, ValkyrieWeapon drone)
        {
            if (verificationAimDirectionOverride.HasValue && verificationAimDirectionOverride.Value.sqrMagnitude > 0.0001f)
            {
                return verificationAimDirectionOverride.Value.normalized;
            }

            Camera cam = Camera.main;
            if (cam != null && Mouse.current != null)
            {
                Vector2 mouseScreen = Mouse.current.position.ReadValue();
                Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, 0f));
                mouseWorld.z = 0f;
                Vector2 diff = (Vector2)(mouseWorld - playerPos);
                if (diff.sqrMagnitude > 0.0001f) return diff.normalized;
            }

            if (drone != null)
            {
                return drone.CurrentFlipX ? Vector2.left : Vector2.right;
            }
            return Vector2.right;
        }

        private void SyncOnFootMoveSpeedModifier()
        {
            if (playerManager == null) return;
            if (onFootMoveSpeedMod != null)
            {
                playerManager.RemoveTemporaryStatModifier(onFootMoveSpeedMod);
                onFootMoveSpeedMod = null;
            }

            bool shouldApply = isActiveAndEnabled &&
                (state == ValkyrieEmergencyState.OnFoot || state == ValkyrieEmergencyState.Remounting) &&
                !holdingOtherWeaponDuringEmergency &&
                onFootMoveSpeedBonus > 0f;

            if (!shouldApply) return;

            onFootMoveSpeedMod = new StatModifier
            {
                stat = StatType.MoveSpeed,
                value = onFootMoveSpeedBonus,
                isPercentage = true
            };
            playerManager.AddTemporaryStatModifier(onFootMoveSpeedMod);
        }

        private void SyncRescueBarPresentation(bool triggerFlash)
        {
            // 탈출(Ejecting) 중에는 몸을 가로지르지 않도록 숨기고 착지(OnFoot) 이후부터 표시합니다.
            bool shouldShow = isActiveAndEnabled &&
                (state == ValkyrieEmergencyState.OnFoot || state == ValkyrieEmergencyState.Remounting) &&
                !holdingOtherWeaponDuringEmergency &&
                (playerHealth == null || playerHealth.CurrentHealth > 0f);

            if (shouldShow)
            {
                EnsureRescueBarInstance();
                if (rescueBarInstance != null)
                {
                    rescueBarInstance.ShowOverheatProgress(rescueGauge);
                    if (triggerFlash)
                    {
                        rescueBarInstance.TriggerOverheatFlash();
                    }
                }
            }
            else
            {
                rescueBarInstance?.HideImmediate();
            }
        }

        private void EnsureRescueBarInstance()
        {
            if (rescueBarInstance != null || rescueBarPrefab == null) return;
            GameObject obj = Instantiate(rescueBarPrefab);
            obj.name = rescueBarPrefab.name;
            if (obj.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj, gameObject.scene);
            }
            rescueBarInstance = obj.GetComponent<ValkyrieHeatBar>();
            if (rescueBarInstance != null)
            {
                rescueBarInstance.Bind(playerManager != null ? playerManager.transform : transform);
            }
        }

        private void EnsureVisualObjects()
        {
            if (visualRoot != null) return;
            Material mat = playerSprite != null ? playerSprite.sharedMaterial : null;
            visualRoot = new GameObject("ValkyrieEmergencyVisuals");
            if (visualRoot.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(visualRoot, gameObject.scene);
            }

            SpriteRenderer MakeRenderer(string childName)
            {
                GameObject go = new GameObject(childName);
                go.transform.SetParent(visualRoot.transform, false);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                if (mat != null) sr.sharedMaterial = mat;
                sr.enabled = false;
                return sr;
            }

            playerGroundShadowRenderer = MakeRenderer("PlayerGroundShadow");
            playerParachuteRenderer = MakeRenderer("PlayerParachute");
            wreckShadowRenderer = MakeRenderer("WreckShadow");
            wreckBodyRenderer = MakeRenderer("WreckBody");
            wreckExplosionRenderer = MakeRenderer("WreckExplosion");
            descendingShadowRenderer = MakeRenderer("DescendingShadow");
            descendingDroneBackRenderer = MakeRenderer("DescendingDroneBack");
            descendingDroneFrontRenderer = MakeRenderer("DescendingDroneFront");
            droneParachuteRenderer = MakeRenderer("DroneParachute");

            for (int i = 0; i < chunkSlots.Length; i++)
            {
                chunkSlots[i].Renderer = MakeRenderer($"WreckChunk_{i}");
            }
        }

        private void HideAllVisuals()
        {
            wreckSequenceActive = false;
            isPlayerParachuteFolding = false;
            isDroneParachuteDetached = false;
            if (playerGroundShadowRenderer != null) playerGroundShadowRenderer.enabled = false;
            if (playerParachuteRenderer != null) playerParachuteRenderer.enabled = false;
            if (wreckShadowRenderer != null) wreckShadowRenderer.enabled = false;
            if (wreckBodyRenderer != null) wreckBodyRenderer.enabled = false;
            if (wreckExplosionRenderer != null) wreckExplosionRenderer.enabled = false;
            if (descendingShadowRenderer != null) descendingShadowRenderer.enabled = false;
            if (descendingDroneBackRenderer != null) descendingDroneBackRenderer.enabled = false;
            if (descendingDroneFrontRenderer != null) descendingDroneFrontRenderer.enabled = false;
            if (droneParachuteRenderer != null)
            {
                droneParachuteRenderer.enabled = false;
                droneParachuteRenderer.color = Color.white;
            }
            HideAllChunks();
            smokeHost?.ClearAll();
        }

        // ============================================================
        // 무기 변경·방 이동·사망·정리
        // ============================================================
        private void HandleWeaponEquipped(WeaponBase weapon)
        {
            if (!IsEmergencyActive) return;

            if (weapon is ValkyrieEmergencyPistolWeapon pistol)
            {
                pistol.BindValkyrieReference(savedValkyrieData);
                holdingOtherWeaponDuringEmergency = false;
                SetCurrentWeaponRenderersVisible(state != ValkyrieEmergencyState.Ejecting);
                SyncOnFootMoveSpeedModifier();
                SyncRescueBarPresentation(false);
                relicRuntime?.NotifyEmergencyStateChanged();
                return;
            }

            if (weapon is ValkyrieWeapon drone && !drone.IsCloneWeapon)
            {
                // 꼼수 방지: 비상 상태(게이지 미충족)에서 발키리가 다시 장착되면 즉시 비상 권총으로 복귀
                savedValkyrieData = drone.weaponData;
                holdingOtherWeaponDuringEmergency = false;
                if (state == ValkyrieEmergencyState.OnFoot && rescueGauge >= 1f)
                {
                    StartRemountDescent();
                    EquipEmergencyPistol();
                }
                else
                {
                    EquipEmergencyPistol();
                    if (state == ValkyrieEmergencyState.Ejecting)
                    {
                        SetCurrentWeaponRenderersVisible(false);
                    }
                }
                SyncOnFootMoveSpeedModifier();
                SyncRescueBarPresentation(false);
                relicRuntime?.NotifyEmergencyStateChanged();
                return;
            }

            // 다른 무기(또는 빈 칸)로 변경한 경우: 강하 중이면 강하 취소 후 게이지 만충 OnFoot으로 전환
            holdingOtherWeaponDuringEmergency = true;
            if (state == ValkyrieEmergencyState.Remounting)
            {
                CancelRemountToFullGaugeOnFoot();
            }
            if (weapon != null)
            {
                SetCurrentWeaponRenderersVisible(true);
            }
            SyncOnFootMoveSpeedModifier();
            SyncRescueBarPresentation(false);
            relicRuntime?.NotifyEmergencyStateChanged();
        }

        private void HandlePlayerEnteredRoom(RoomFirstDungeonGenerator.Room current, RoomFirstDungeonGenerator.Room previous)
        {
            if (previous != null && current != previous)
            {
                HandleRoomTransition();
            }
        }

        public void HandleRoomTransition()
        {
            // 연출은 즉시 끝내고 결과 상태로 넘김
            wreckSequenceActive = false;
            isPlayerParachuteFolding = false;
            isDroneParachuteDetached = false;
            if (wreckShadowRenderer != null) wreckShadowRenderer.enabled = false;
            if (wreckBodyRenderer != null) wreckBodyRenderer.enabled = false;
            if (wreckExplosionRenderer != null) wreckExplosionRenderer.enabled = false;
            if (playerParachuteRenderer != null) playerParachuteRenderer.enabled = false;
            if (droneParachuteRenderer != null)
            {
                droneParachuteRenderer.enabled = false;
                droneParachuteRenderer.color = Color.white;
            }
            HideAllChunks();
            smokeHost?.ClearAll();

            if (state == ValkyrieEmergencyState.Ejecting)
            {
                // 방 이동으로 이미 새 방에 위치했으므로 현재 위치를 유지한 채 탈출 완료 처리
                ejectTargetPos = playerManager != null ? playerManager.transform.position : transform.position;
                FinishEjectionAndEnterOnFoot();
            }
            else if (state == ValkyrieEmergencyState.Remounting)
            {
                if (holdingOtherWeaponDuringEmergency || !TryResolveRemountValkyrieData(out _))
                {
                    holdingOtherWeaponDuringEmergency = true;
                    CancelRemountToFullGaugeOnFoot();
                    SyncOnFootMoveSpeedModifier();
                    SyncRescueBarPresentation(false);
                    relicRuntime?.NotifyEmergencyStateChanged();
                }
                else
                {
                    FinishRemount();
                }
            }
        }

        public void HandlePlayerDied()
        {
            playerController?.SetExternalControlLock(this, false);
            eightDirectionSprite?.ClearExternalVerticalOffset(this);
            SetCurrentWeaponRenderersVisible(true);
            HideAllVisuals();
            rescueBarInstance?.HideImmediate();

            state = ValkyrieEmergencyState.Ready;
            holdingOtherWeaponDuringEmergency = false;
            rescueGauge = 0f;
            damageGaugeBucket = 0f;
            hasFlashedFullGauge = false;
            cooldownRemaining = 0f;
            SyncOnFootMoveSpeedModifier();
            relicRuntime?.NotifyEmergencyStateChanged();
        }

        private void SetCurrentWeaponRenderersVisible(bool visible)
        {
            if (playerCombat == null || playerCombat.currentWeapon == null) return;
            SpriteRenderer[] renderers = playerCombat.currentWeapon.GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = visible;
            }
        }

        private ValkyrieWeapon GetMountedValkyrie()
        {
            if (playerCombat == null && playerManager != null) playerCombat = playerManager.PlayerCombat;
            if (playerCombat != null && playerCombat.currentWeapon is ValkyrieWeapon drone &&
                drone != null && !drone.IsCloneWeapon)
            {
                return drone;
            }
            return null;
        }

        private static bool IsValkyrieWeaponData(WeaponData data)
        {
            if (data == null || data.weaponPrefab == null) return false;
            return data.weaponPrefab is ValkyrieWeapon || data.weaponPrefab.GetComponent<ValkyrieWeapon>() != null;
        }

        private void RefreshOwnerReferences()
        {
            if (playerManager == null) playerManager = GetComponent<PlayerManager>();
            if (playerManager == null) return;

            playerCombat = playerManager.PlayerCombat != null ? playerManager.PlayerCombat : playerManager.GetComponent<PlayerCombat>();
            playerHealth = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            if (playerController == null) playerController = playerManager.GetComponent<PlayerController>();
            if (eightDirectionSprite == null) eightDirectionSprite = playerManager.GetComponent<PlayerEightDirectionSprite>();
            if (playerSprite == null) playerSprite = playerManager.GetComponent<SpriteRenderer>();
            if (playerSortingGroup == null) playerSortingGroup = playerManager.GetComponent<SortingGroup>();
            if (playerRigidbody == null) playerRigidbody = playerManager.GetComponent<Rigidbody2D>();
            if (relicRuntime == null) relicRuntime = playerManager.GetComponent<ValkyrieRelicRuntime>();
            DungeonManager resolvedDungeon = playerManager.DungeonManager;
            if (resolvedDungeon != null) dungeonManager = resolvedDungeon;
        }

        private void SyncSubscriptions()
        {
            bool active = isActiveAndEnabled;

            PlayerHealth targetHealth = active ? playerHealth : null;
            if (subscribedHealth != targetHealth)
            {
                if (subscribedHealth != null) subscribedHealth.UnregisterDeathPreventer(TryPreventDeath);
                subscribedHealth = targetHealth;
                if (subscribedHealth != null) subscribedHealth.RegisterDeathPreventer(TryPreventDeath, DeathPreventerPriority);
            }

            PlayerCombat targetCombat = active ? playerCombat : null;
            if (subscribedCombat != targetCombat)
            {
                if (subscribedCombat != null) subscribedCombat.OnWeaponEquipped -= HandleWeaponEquipped;
                subscribedCombat = targetCombat;
                if (subscribedCombat != null) subscribedCombat.OnWeaponEquipped += HandleWeaponEquipped;
            }

            EventManager targetEvents = active && playerManager != null ? playerManager.EventManager : null;
            if (subscribedEvents != targetEvents)
            {
                if (subscribedEvents != null) subscribedEvents.OnEnemyDamagedByPlayer -= HandleEnemyDamagedByPlayer;
                subscribedEvents = targetEvents;
                if (subscribedEvents != null) subscribedEvents.OnEnemyDamagedByPlayer += HandleEnemyDamagedByPlayer;
            }

            DungeonManager targetDungeon = active ? dungeonManager : null;
            if (subscribedDungeon != targetDungeon)
            {
                if (subscribedDungeon != null) subscribedDungeon.PlayerEnteredRoom -= HandlePlayerEnteredRoom;
                subscribedDungeon = targetDungeon;
                if (subscribedDungeon != null) subscribedDungeon.PlayerEnteredRoom += HandlePlayerEnteredRoom;
            }

            if (active && !subscribedDeath)
            {
                PlayerHealth.OnPlayerDied += HandlePlayerDied;
                subscribedDeath = true;
            }
            else if (!active && subscribedDeath)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
                subscribedDeath = false;
            }
        }

        private void UnsubscribeAll()
        {
            if (subscribedHealth != null)
            {
                subscribedHealth.UnregisterDeathPreventer(TryPreventDeath);
                subscribedHealth = null;
            }
            if (subscribedCombat != null)
            {
                subscribedCombat.OnWeaponEquipped -= HandleWeaponEquipped;
                subscribedCombat = null;
            }
            if (subscribedEvents != null)
            {
                subscribedEvents.OnEnemyDamagedByPlayer -= HandleEnemyDamagedByPlayer;
                subscribedEvents = null;
            }
            if (subscribedDungeon != null)
            {
                subscribedDungeon.PlayerEnteredRoom -= HandlePlayerEnteredRoom;
                subscribedDungeon = null;
            }
            if (subscribedDeath)
            {
                PlayerHealth.OnPlayerDied -= HandlePlayerDied;
                subscribedDeath = false;
            }
        }

        private void OnEnable()
        {
            RefreshOwnerReferences();
            SyncSubscriptions();
            if (playerManager != null)
            {
                lastPlayerPosition = playerManager.transform.position;
                hasLastPlayerPosition = true;
            }
        }

        private void OnDisable()
        {
            UnsubscribeAll();
            playerController?.SetExternalControlLock(this, false);
            eightDirectionSprite?.ClearExternalVerticalOffset(this);
            HideAllVisuals();
            rescueBarInstance?.HideImmediate();
            if (playerManager != null && onFootMoveSpeedMod != null)
            {
                playerManager.RemoveTemporaryStatModifier(onFootMoveSpeedMod);
                onFootMoveSpeedMod = null;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
            playerController?.SetExternalControlLock(this, false);
            eightDirectionSprite?.ClearExternalVerticalOffset(this);
            if (rescueBarInstance != null)
            {
                DestroySafe(rescueBarInstance.gameObject);
                rescueBarInstance = null;
            }
            if (smokeHost != null)
            {
                DestroySafe(smokeHost.gameObject);
                smokeHost = null;
            }
            if (visualRoot != null)
            {
                DestroySafe(visualRoot);
                visualRoot = null;
            }
        }

        private static int ToWreckDirectionRow(ValkyrieFacing facing)
        {
            switch (facing)
            {
                case ValkyrieFacing.Down: return 0;
                case ValkyrieFacing.DownRight: return 1;
                case ValkyrieFacing.Right: return 2;
                case ValkyrieFacing.UpRight: return 3;
                case ValkyrieFacing.Up: return 4;
                default: return 2;
            }
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static float EaseInQuad(float t)
        {
            float c = Mathf.Clamp01(t);
            return c * c;
        }

        private static float EaseInOutQuad(float t)
        {
            float c = Mathf.Clamp01(t);
            return c < 0.5f ? 2f * c * c : 1f - Mathf.Pow(-2f * c + 2f, 2f) * 0.5f;
        }

        private static void DestroySafe(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}
