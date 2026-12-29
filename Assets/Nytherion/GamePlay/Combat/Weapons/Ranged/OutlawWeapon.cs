using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.HUD;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    public enum OutlawReloadState
    {
        Ready,
        PendingEmpty,
        ReloadingEmpty,
        ReloadingIdle
    }

    /// <summary>
    /// 6발 탄창과 자동 장전·유휴 장전(공격 시 즉시 취소)을 지원하는 리볼버 무기 "무법자(Outlaw)"입니다.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class OutlawWeapon : RangedWeapon
    {
        private static readonly Vector2 DefaultHandPivotOffset = new Vector2(0.26f, -0.10f);

        private OutlawWeaponData outlawData;
        private PlayerCombat ownerCombat;
        private SpriteRenderer weaponRenderer;
        private Sprite baseTierSprite;
        private Sprite[] currentReloadFrames;

        private OutlawReloadBar reloadBarInstance;
        private OutlawAmmoHUD ammoHudInstance;

        private OutlawReloadState reloadState = OutlawReloadState.Ready;
        private int currentAmmo;
        private float stateTimer;
        private float idleTimer;
        private bool initialized;
        private Rarity appliedHudRarity;
        private bool hasAppliedHudTier;

        private readonly List<EquipmentTrait> elementCandidates = new List<EquipmentTrait>(8);
        private EquipmentTrait[] chamberElements = Array.Empty<EquipmentTrait>();
        private EquipmentTrait lastAssignedElement = EquipmentTrait.None;
        private EquipmentTrait currentShotElement = EquipmentTrait.None;
        private bool hasFiredSinceInitialize;
        private bool needsInitialElementRefresh;
        private OutlawRelicRuntime cachedRelicRuntime;
        private bool currentShotGuaranteedCrit;

        public override bool UseHandPivotAim => true;
        public override Vector2 HandPivotOffset => outlawData != null ? outlawData.handPivotOffset : DefaultHandPivotOffset;
        public override float HandPivotFacingHysteresis => outlawData != null ? outlawData.handPivotFacingHysteresis : 0.08f;
        public override float HandPivotDeadZoneRadius => outlawData != null ? outlawData.handPivotDeadZoneRadius : 0.15f;

        public int MagazineSize
        {
            get
            {
                int baseSize = outlawData != null ? Mathf.Max(1, outlawData.magazineSize) : 6;
                if (IsCloneWeapon) return baseSize;
                OutlawRelicRuntime runtime = ResolveRelicRuntime();
                int bonus = runtime != null ? runtime.BonusMagazineSize : 0;
                return Mathf.Max(1, baseSize + bonus);
            }
        }

        public float ReloadDuration
        {
            get
            {
                float baseDuration = outlawData != null ? Mathf.Max(0.05f, outlawData.reloadDuration) : 1.1f;
                if (IsCloneWeapon) return baseDuration;
                OutlawRelicRuntime runtime = ResolveRelicRuntime();
                float multiplier = runtime != null ? runtime.ReloadDurationMultiplier : 1f;
                return Mathf.Max(0.05f, baseDuration * multiplier);
            }
        }
        public float IdleReloadDelay => outlawData != null ? Mathf.Max(0f, outlawData.idleReloadDelay) : 1.5f;
        public float EmptyReloadDelay => outlawData != null ? Mathf.Max(0f, outlawData.emptyReloadDelay) : 0.2f;

        public int CurrentAmmo => currentAmmo;
        public OutlawReloadState CurrentReloadState => reloadState;
        public bool IsReloading => reloadState == OutlawReloadState.ReloadingEmpty || reloadState == OutlawReloadState.ReloadingIdle;
        public bool HasReloadBarInstance => reloadBarInstance != null;
        public bool HasAmmoHudInstance => ammoHudInstance != null;
        public OutlawReloadBar ReloadBarInstance => reloadBarInstance;
        public OutlawAmmoHUD AmmoHudInstance => ammoHudInstance;
        public EquipmentTrait CurrentShotElement => currentShotElement;

        /// <summary>아래에서부터 센 탄 번호(0이 맨 아래, currentAmmo - 1이 다음 발사 탄)의 속성을 반환합니다.</summary>
        public EquipmentTrait GetChamberElement(int bulletIndex)
        {
            return bulletIndex >= 0 && bulletIndex < chamberElements.Length
                ? chamberElements[bulletIndex]
                : EquipmentTrait.None;
        }

        protected override void Awake()
        {
            base.Awake();
            ownerCombat = GetComponentInParent<PlayerCombat>();
            weaponRenderer = GetComponent<SpriteRenderer>();
            if (weaponRenderer == null)
            {
                weaponRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        private void Start()
        {
            // WeaponItem.Use()처럼 Initialize 없이 장착된 경우에도 탄창과 HUD를 보장합니다.
            if (!initialized && !IsCloneWeapon && weaponData != null)
            {
                Initialize(weaponData);
            }
        }

        public override void Initialize(WeaponData data)
        {
            base.Initialize(data);

            if (ownerCombat == null) ownerCombat = GetComponentInParent<PlayerCombat>();
            if (weaponRenderer == null)
            {
                weaponRenderer = GetComponent<SpriteRenderer>();
                if (weaponRenderer == null) weaponRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            outlawData = data as OutlawWeaponData;
            baseTierSprite = data != null && data.weaponSprite != null
                ? data.weaponSprite
                : (weaponRenderer != null ? weaponRenderer.sprite : null);
            currentReloadFrames = outlawData != null
                ? outlawData.GetReloadFrames(outlawData.rarity)
                : Array.Empty<Sprite>();

            if (firePoint != null && outlawData != null)
            {
                if (outlawData.TryGetTierConfig(outlawData.rarity, out OutlawTierConfig tierConfig) &&
                    tierConfig.firePointOffset != Vector3.zero)
                {
                    firePoint.localPosition = tierConfig.firePointOffset;
                }
                else
                {
                    firePoint.localPosition = outlawData.firePointOffset;
                }
            }

            reloadState = OutlawReloadState.Ready;
            stateTimer = 0f;
            idleTimer = 0f;
            int magazineSize = MagazineSize;
            currentAmmo = magazineSize;
            lastAssignedElement = EquipmentTrait.None;
            currentShotElement = EquipmentTrait.None;
            currentShotGuaranteedCrit = false;
            hasFiredSinceInitialize = false;
            needsInitialElementRefresh = !IsCloneWeapon;
            AssignChamberElements(0, magazineSize);
            initialized = true;

            RestoreBaseWeaponSprite();

            if (IsCloneWeapon)
            {
                CleanupUIInstances();
                return;
            }

            ResolveRelicRuntime()?.NotifyReloadStateChanged(this, reloadState);

            EnsureUIInstances();
            if (reloadBarInstance != null)
            {
                reloadBarInstance.Bind(ResolveOwnerTransform());
                reloadBarInstance.HideImmediate();
            }

            if (ammoHudInstance != null)
            {
                ApplyAmmoHudTierSprites();
                ammoHudInstance.SetVisible(isActiveAndEnabled);
                ammoHudInstance.SyncAmmo(currentAmmo, magazineSize, true);
                ApplyAmmoHudSlotSprites(magazineSize);
            }
        }

        public override bool CanAttack()
        {
            if (IsCloneWeapon)
            {
                return base.CanAttack();
            }

            if (reloadState == OutlawReloadState.PendingEmpty ||
                reloadState == OutlawReloadState.ReloadingEmpty ||
                currentAmmo <= 0)
            {
                return false;
            }

            return base.CanAttack();
        }

        public override void SetAttackHeld(bool held)
        {
            base.SetAttackHeld(held);
            if (!IsCloneWeapon && held && reloadState == OutlawReloadState.ReloadingIdle)
            {
                CancelIdleReload();
            }
        }

        public override void OnGenericChargePressStarted()
        {
            if (!IsCloneWeapon && reloadState == OutlawReloadState.ReloadingIdle)
            {
                CancelIdleReload();
            }
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (IsCloneWeapon)
            {
                if (!base.CanAttack()) return;
                CollectElementCandidates();
                currentShotElement = NextCycledElement();
                FireProjectiles(direction, 1, aimPoint: targetPosition);
                lastAttackTime = Time.time;
                return;
            }

            if (!initialized && weaponData != null)
            {
                Initialize(weaponData);
            }

            if (!CanAttack()) return;

            if (reloadState == OutlawReloadState.ReloadingIdle)
            {
                CancelIdleReload();
            }

            if (currentAmmo <= 0) return;

            int magazineSize = MagazineSize;
            EnsureChamberCapacity(magazineSize);
            bool isFirstShot = currentAmmo == magazineSize;
            bool isLastShot = currentAmmo == 1;
            OutlawRelicRuntime relicRuntime = ResolveRelicRuntime();
            float shotDamageMultiplier = relicRuntime != null
                ? relicRuntime.EvaluateShotDamageMultiplier(isFirstShot, isLastShot)
                : 1f;
            bool shotGuaranteedCrit = relicRuntime != null && relicRuntime.ShouldGuaranteeCrit(isLastShot);

            int bulletIndex = currentAmmo - 1;
            currentShotElement = GetChamberElement(bulletIndex);

            int spentSlotIndex = Mathf.Clamp(magazineSize - currentAmmo, 0, magazineSize - 1);
            currentAmmo = Mathf.Max(0, currentAmmo - 1);
            hasFiredSinceInitialize = true;
            needsInitialElementRefresh = false;
            idleTimer = 0f;

            currentShotGuaranteedCrit = shotGuaranteedCrit;
            try
            {
                FireProjectiles(direction, 1, projectileDamageMultiplier: shotDamageMultiplier, aimPoint: targetPosition);
            }
            finally
            {
                currentShotGuaranteedCrit = false;
            }
            lastAttackTime = Time.time;

            ammoHudInstance?.OnAmmoSpent(spentSlotIndex, currentAmmo, magazineSize);

            if (currentAmmo <= 0)
            {
                if (EmptyReloadDelay <= 0f)
                {
                    StartReload(true);
                }
                else
                {
                    SetReloadState(OutlawReloadState.PendingEmpty);
                    stateTimer = 0f;
                }
            }
        }

        public override void AttackEnd()
        {
        }

        private void Update()
        {
            if (IsCloneWeapon || !initialized) return;

            int magazineSize = MagazineSize;
            EnsureChamberCapacity(magazineSize);
            if (currentAmmo > magazineSize)
            {
                currentAmmo = magazineSize;
            }

            if (needsInitialElementRefresh)
            {
                needsInitialElementRefresh = false;
                if (!hasFiredSinceInitialize && reloadState == OutlawReloadState.Ready && currentAmmo > 0)
                {
                    lastAssignedElement = EquipmentTrait.None;
                    AssignChamberElements(0, currentAmmo);
                    if (ammoHudInstance != null)
                    {
                        if (ammoHudInstance.SlotCount != magazineSize)
                        {
                            ammoHudInstance.SyncAmmo(currentAmmo, magazineSize, false);
                        }
                        ApplyAmmoHudSlotSprites(magazineSize);
                    }
                }
            }

            if (outlawData != null && ammoHudInstance != null &&
                (!hasAppliedHudTier || appliedHudRarity != outlawData.rarity))
            {
                ApplyAmmoHudTierSprites();
                ApplyAmmoHudSlotSprites(magazineSize);
            }

            if (ammoHudInstance != null && ammoHudInstance.SlotCount != magazineSize)
            {
                ammoHudInstance.SyncAmmo(currentAmmo, magazineSize, false);
                ApplyAmmoHudSlotSprites(magazineSize);
            }

            TickReload(Time.deltaTime);
        }

        public void TickReload(float deltaTime)
        {
            if (IsCloneWeapon || deltaTime <= 0f) return;

            int magazineSize = MagazineSize;
            switch (reloadState)
            {
                case OutlawReloadState.Ready:
                    if (currentAmmo > 0 && currentAmmo < magazineSize)
                    {
                        if (IsAttackInputBusy())
                        {
                            idleTimer = 0f;
                        }
                        else
                        {
                            idleTimer += deltaTime;
                            if (idleTimer >= IdleReloadDelay)
                            {
                                StartReload(false);
                            }
                        }
                    }
                    else
                    {
                        idleTimer = 0f;
                    }
                    break;

                case OutlawReloadState.PendingEmpty:
                    stateTimer += deltaTime;
                    if (stateTimer >= EmptyReloadDelay)
                    {
                        StartReload(true);
                    }
                    break;

                case OutlawReloadState.ReloadingEmpty:
                case OutlawReloadState.ReloadingIdle:
                    stateTimer += deltaTime;
                    float duration = ReloadDuration;
                    if (stateTimer >= duration)
                    {
                        CompleteReload();
                    }
                    else
                    {
                        ApplyReloadVisuals(Mathf.Clamp01(stateTimer / duration));
                    }
                    break;
            }
        }

        private bool IsAttackInputBusy()
        {
            return IsAttackHeld || (ownerCombat != null && ownerCombat.IsAttackActive);
        }

        private void StartReload(bool isEmptyReload)
        {
            SetReloadState(isEmptyReload ? OutlawReloadState.ReloadingEmpty : OutlawReloadState.ReloadingIdle);
            stateTimer = 0f;
            idleTimer = 0f;
            ApplyReloadVisuals(0f);
        }

        private void ApplyReloadVisuals(float normalizedProgress)
        {
            if (weaponRenderer != null && currentReloadFrames != null && currentReloadFrames.Length > 0 && outlawData != null)
            {
                int frameIndex = outlawData.EvaluateReloadFrameIndex(normalizedProgress, currentReloadFrames.Length);
                Sprite frame = currentReloadFrames[frameIndex];
                if (frame != null)
                {
                    weaponRenderer.sprite = frame;
                }
            }

            reloadBarInstance?.ShowProgress(normalizedProgress);
        }

        private void CancelIdleReload()
        {
            SetReloadState(OutlawReloadState.Ready);
            stateTimer = 0f;
            idleTimer = 0f;
            RestoreBaseWeaponSprite();
            reloadBarInstance?.HideImmediate();
            ammoHudInstance?.SyncAmmo(currentAmmo, MagazineSize, true);
        }

        private void CompleteReload()
        {
            int previousAmmo = currentAmmo;
            int magazineSize = MagazineSize;
            int loadedCount = Mathf.Max(0, magazineSize - previousAmmo);
            AssignChamberElements(previousAmmo, magazineSize);
            currentAmmo = magazineSize;
            SetReloadState(OutlawReloadState.Ready);
            stateTimer = 0f;
            idleTimer = 0f;

            RestoreBaseWeaponSprite();
            reloadBarInstance?.PlayCompleteFlash();
            if (ammoHudInstance != null)
            {
                if (ammoHudInstance.SlotCount != magazineSize)
                {
                    ammoHudInstance.SyncAmmo(previousAmmo, magazineSize, false);
                }
                ApplyAmmoHudSlotSprites(magazineSize);
                ammoHudInstance.OnReloadCompleted(previousAmmo, currentAmmo, magazineSize);
            }

            if (!IsCloneWeapon && loadedCount > 0)
            {
                ResolveRelicRuntime()?.NotifyReloadCompleted(this, loadedCount, magazineSize);
            }
        }

        public void BindRelicRuntime(OutlawRelicRuntime runtime)
        {
            if (IsCloneWeapon) return;
            cachedRelicRuntime = runtime;
        }

        /// <summary>
        /// 총집(Holster) 등 대시 장전 효과로 탄창 크기까지만 탄약을 즉시 채웁니다.
        /// 재장전 완료 이벤트는 발생시키지 않습니다.
        /// </summary>
        public int TryLoadAmmoFromDash(int amount)
        {
            if (IsCloneWeapon || !initialized || amount <= 0) return 0;

            int magazineSize = MagazineSize;
            EnsureChamberCapacity(magazineSize);
            if (currentAmmo >= magazineSize) return 0;

            int previousAmmo = currentAmmo;
            int nextAmmo = Mathf.Min(magazineSize, previousAmmo + amount);
            int loadedCount = nextAmmo - previousAmmo;
            if (loadedCount <= 0) return 0;

            AssignChamberElements(previousAmmo, nextAmmo);
            currentAmmo = nextAmmo;
            idleTimer = 0f;

            if (ammoHudInstance != null)
            {
                if (ammoHudInstance.SlotCount != magazineSize)
                {
                    ammoHudInstance.SyncAmmo(previousAmmo, magazineSize, false);
                }
                ApplyAmmoHudSlotSprites(magazineSize);
                ammoHudInstance.OnReloadCompleted(previousAmmo, currentAmmo, magazineSize);
            }

            if (currentAmmo >= magazineSize)
            {
                SetReloadState(OutlawReloadState.Ready);
                stateTimer = 0f;
                idleTimer = 0f;
                RestoreBaseWeaponSprite();
                reloadBarInstance?.HideImmediate();
            }
            else if (reloadState == OutlawReloadState.PendingEmpty)
            {
                SetReloadState(OutlawReloadState.ReloadingIdle);
                stateTimer = 0f;
                ApplyReloadVisuals(0f);
            }
            else if (reloadState == OutlawReloadState.ReloadingEmpty)
            {
                SetReloadState(OutlawReloadState.ReloadingIdle);
                ApplyReloadVisuals(Mathf.Clamp01(stateTimer / ReloadDuration));
            }

            return loadedCount;
        }

        /// <summary>
        /// 탄띠·세트 효과 변동 시 탄창 크기와 HUD를 즉시 동기화합니다.
        /// 늘어날 때는 빈 칸만 추가하고, 줄어들 때는 초과 탄만 잘라냅니다.
        /// </summary>
        public void OnRelicRuntimeChanged()
        {
            if (IsCloneWeapon || !initialized) return;

            int magazineSize = MagazineSize;
            EnsureChamberCapacity(magazineSize);
            if (currentAmmo > magazineSize)
            {
                currentAmmo = magazineSize;
            }

            if (ammoHudInstance != null)
            {
                ammoHudInstance.SyncAmmo(currentAmmo, magazineSize, false);
                ApplyAmmoHudSlotSprites(magazineSize);
            }

            if (reloadState == OutlawReloadState.ReloadingEmpty || reloadState == OutlawReloadState.ReloadingIdle)
            {
                if (currentAmmo >= magazineSize)
                {
                    SetReloadState(OutlawReloadState.Ready);
                    stateTimer = 0f;
                    idleTimer = 0f;
                    RestoreBaseWeaponSprite();
                    reloadBarInstance?.HideImmediate();
                }
                else
                {
                    ApplyReloadVisuals(Mathf.Clamp01(stateTimer / ReloadDuration));
                }
            }

            ResolveRelicRuntime()?.NotifyReloadStateChanged(this, reloadState);
        }

        private void SetReloadState(OutlawReloadState nextState)
        {
            if (reloadState == nextState) return;
            reloadState = nextState;
            if (!IsCloneWeapon)
            {
                ResolveRelicRuntime()?.NotifyReloadStateChanged(this, reloadState);
            }
        }

        private OutlawRelicRuntime ResolveRelicRuntime()
        {
            if (IsCloneWeapon) return null;
            if (cachedRelicRuntime != null &&
                (playerManager == null || cachedRelicRuntime.gameObject == playerManager.gameObject))
            {
                return cachedRelicRuntime;
            }

            cachedRelicRuntime = playerManager != null ? playerManager.GetComponent<OutlawRelicRuntime>() : null;
            return cachedRelicRuntime;
        }

        protected override void ConfigureSpawnedProjectile(GameObject projectile, Vector2 direction, float chargePercent)
        {
            if (!IsCloneWeapon && currentShotGuaranteedCrit && projectile != null &&
                projectile.TryGetComponent(out CollisionObject collisionObj))
            {
                collisionObj.guaranteedCritical = true;
            }
        }

        protected override GameObject GetFireEffectPrefab()
        {
            if (TryGetCurrentShotElementVisual(out OutlawElementTierVisual elementVisual) &&
                elementVisual.fireEffectPrefab != null)
            {
                return elementVisual.fireEffectPrefab;
            }

            return base.GetFireEffectPrefab();
        }

        public override void ApplyProjectileVisual(GameObject projectile, bool useChargedProjectile = false)
        {
            if (projectile == null || weaponData == null) return;

            if (TryGetCurrentShotElementVisual(out OutlawElementTierVisual elementVisual))
            {
                RuntimeAnimatorController controller = elementVisual.projectileAnimator != null
                    ? elementVisual.projectileAnimator
                    : weaponData.GetRarityProjectileAnimator(useChargedProjectile);
                GameObject hitEffect = elementVisual.hitEffectPrefab != null
                    ? elementVisual.hitEffectPrefab
                    : weaponData.GetRarityProjectileHitEffect();

                if (projectile.TryGetComponent(out ProjectileRarityVisual visual))
                {
                    if (controller != null) visual.SetOverride(controller);
                    if (hitEffect != null) visual.SetHitEffectOverride(hitEffect);
                }
                return;
            }

            base.ApplyProjectileVisual(projectile, useChargedProjectile);
        }

        private bool TryGetCurrentShotElementVisual(out OutlawElementTierVisual visual)
        {
            if (outlawData != null &&
                currentShotElement != EquipmentTrait.None &&
                outlawData.elementVisuals != null &&
                outlawData.elementVisuals.TryGet(currentShotElement, outlawData.rarity, out visual))
            {
                return true;
            }

            visual = default;
            return false;
        }

        private void EnsureChamberCapacity(int magazineSize)
        {
            int required = Mathf.Max(1, magazineSize);
            if (chamberElements.Length >= required) return;

            int oldLength = chamberElements.Length;
            Array.Resize(ref chamberElements, required);
            for (int i = oldLength; i < required; i++)
            {
                chamberElements[i] = EquipmentTrait.None;
            }
        }

        private void AssignChamberElements(int previousAmmo, int targetAmmo)
        {
            int clampedTarget = Mathf.Max(0, targetAmmo);
            int clampedPrevious = Mathf.Clamp(previousAmmo, 0, clampedTarget);
            if (clampedTarget <= clampedPrevious) return;

            EnsureChamberCapacity(clampedTarget);
            CollectElementCandidates();

            for (int bulletIndex = clampedTarget - 1; bulletIndex >= clampedPrevious; bulletIndex--)
            {
                chamberElements[bulletIndex] = NextCycledElement();
            }
        }

        private void CollectElementCandidates()
        {
            elementCandidates.Clear();
            if (outlawData == null || outlawData.elementVisuals == null) return;

            List<EquipmentTrait> traits = GetTraits();
            if (traits != null)
            {
                for (int i = 0; i < traits.Count; i++)
                {
                    AddElementCandidate(traits[i]);
                }
            }

            if (playerManager != null &&
                playerManager.TryGetComponent(out FrostSetBonusRuntime frostSet) &&
                frostSet.AppliesChill)
            {
                AddElementCandidate(EquipmentTrait.Ice);
            }
        }

        private void AddElementCandidate(EquipmentTrait trait)
        {
            if (outlawData.elementVisuals.HasElement(trait) && !elementCandidates.Contains(trait))
            {
                elementCandidates.Add(trait);
            }
        }

        private EquipmentTrait NextCycledElement()
        {
            if (elementCandidates.Count == 0)
            {
                lastAssignedElement = EquipmentTrait.None;
                return EquipmentTrait.None;
            }

            int lastIndex = elementCandidates.IndexOf(lastAssignedElement);
            int nextIndex = lastIndex >= 0 ? (lastIndex + 1) % elementCandidates.Count : 0;
            EquipmentTrait chosen = elementCandidates[nextIndex];
            lastAssignedElement = chosen;
            return chosen;
        }

        private void ApplyAmmoHudSlotSprites(int magazineSize)
        {
            if (ammoHudInstance == null) return;

            int slotCount = Mathf.Min(magazineSize, ammoHudInstance.SlotCount);
            OutlawElementVisualData visuals = outlawData != null ? outlawData.elementVisuals : null;
            Rarity rarity = outlawData != null ? outlawData.rarity : Rarity.Common;

            for (int slotIndex = 0; slotIndex < slotCount; slotIndex++)
            {
                int bulletIndex = magazineSize - 1 - slotIndex;
                EquipmentTrait element = GetChamberElement(bulletIndex);
                if (visuals != null &&
                    element != EquipmentTrait.None &&
                    visuals.TryGet(element, rarity, out OutlawElementTierVisual tierVisual))
                {
                    ammoHudInstance.SetSlotSprites(
                        slotIndex,
                        tierVisual.ammoFullSprite,
                        tierVisual.ammoSpendFrames,
                        tierVisual.ammoLoadFrames,
                        tierVisual.ammoShineFrames);
                }
                else
                {
                    ammoHudInstance.SetSlotSprites(slotIndex, null, null, null, null);
                }
            }
        }

        private void RestoreBaseWeaponSprite()
        {
            if (weaponRenderer != null && baseTierSprite != null)
            {
                weaponRenderer.sprite = baseTierSprite;
            }
        }

        private Transform ResolveOwnerTransform()
        {
            if (ownerCombat != null) return ownerCombat.transform;
            if (playerManager != null) return playerManager.transform;
            return transform.root;
        }

        private void EnsureUIInstances()
        {
            if (outlawData == null) return;

            if (reloadBarInstance == null && outlawData.reloadBarPrefab != null)
            {
                GameObject barObj = Instantiate(outlawData.reloadBarPrefab);
                barObj.name = outlawData.reloadBarPrefab.name;
                if (barObj.scene != gameObject.scene)
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(barObj, gameObject.scene);
                }
                reloadBarInstance = barObj.GetComponent<OutlawReloadBar>();
            }

            if (ammoHudInstance == null && outlawData.ammoHudPrefab != null)
            {
                GameObject hudObj = Instantiate(outlawData.ammoHudPrefab);
                hudObj.name = outlawData.ammoHudPrefab.name;
                if (hudObj.scene != gameObject.scene)
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hudObj, gameObject.scene);
                }
                ammoHudInstance = hudObj.GetComponent<OutlawAmmoHUD>();
                ApplyAmmoHudTierSprites();
            }
        }

        private void ApplyAmmoHudTierSprites()
        {
            if (ammoHudInstance == null || outlawData == null) return;

            if (outlawData.TryGetTierConfig(outlawData.rarity, out OutlawTierConfig tierConfig))
            {
                ammoHudInstance.SetTierSprites(
                    tierConfig.ammoFullSprite,
                    tierConfig.ammoEmptySprite,
                    tierConfig.ammoSpendFrames,
                    tierConfig.ammoLoadFrames,
                    tierConfig.ammoShineFrames);
            }
            else
            {
                ammoHudInstance.SetTierSprites(null, null, null, null, null);
            }

            appliedHudRarity = outlawData.rarity;
            hasAppliedHudTier = true;
        }

        private void CleanupUIInstances()
        {
            if (reloadBarInstance != null)
            {
                DestroyObjectSafe(reloadBarInstance.gameObject);
                reloadBarInstance = null;
            }

            if (ammoHudInstance != null)
            {
                DestroyObjectSafe(ammoHudInstance.gameObject);
                ammoHudInstance = null;
            }
        }

        private static void DestroyObjectSafe(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void OnEnable()
        {
            if (IsCloneWeapon || !initialized) return;

            if (currentAmmo <= 0)
            {
                SetReloadState(OutlawReloadState.PendingEmpty);
                stateTimer = 0f;
            }
            else
            {
                ResolveRelicRuntime()?.NotifyReloadStateChanged(this, reloadState);
            }

            if (ammoHudInstance != null)
            {
                int magazineSize = MagazineSize;
                ApplyAmmoHudTierSprites();
                ammoHudInstance.SetVisible(true);
                ammoHudInstance.SyncAmmo(currentAmmo, magazineSize, true);
                ApplyAmmoHudSlotSprites(magazineSize);
            }
        }

        private void OnDisable()
        {
            CancelPendingProjectileSpawns();
            currentShotGuaranteedCrit = false;
            SetReloadState(OutlawReloadState.Ready);
            stateTimer = 0f;
            idleTimer = 0f;
            RestoreBaseWeaponSprite();
            reloadBarInstance?.HideImmediate();
            ammoHudInstance?.SetVisible(false);
            if (!IsCloneWeapon)
            {
                ResolveRelicRuntime()?.NotifyOutlawWeaponDisabled(this);
            }
        }

        private void OnDestroy()
        {
            CleanupUIInstances();
        }
    }
}
