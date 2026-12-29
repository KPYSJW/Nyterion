using System;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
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

        public override bool UseHandPivotAim => true;
        public override Vector2 HandPivotOffset => outlawData != null ? outlawData.handPivotOffset : DefaultHandPivotOffset;
        public override float HandPivotFacingHysteresis => outlawData != null ? outlawData.handPivotFacingHysteresis : 0.08f;
        public override float HandPivotDeadZoneRadius => outlawData != null ? outlawData.handPivotDeadZoneRadius : 0.15f;

        public int MagazineSize => outlawData != null ? Mathf.Max(1, outlawData.magazineSize) : 6;
        public float ReloadDuration => outlawData != null ? Mathf.Max(0.05f, outlawData.reloadDuration) : 1.1f;
        public float IdleReloadDelay => outlawData != null ? Mathf.Max(0f, outlawData.idleReloadDelay) : 1.5f;
        public float EmptyReloadDelay => outlawData != null ? Mathf.Max(0f, outlawData.emptyReloadDelay) : 0.2f;

        public int CurrentAmmo => currentAmmo;
        public OutlawReloadState CurrentReloadState => reloadState;
        public bool IsReloading => reloadState == OutlawReloadState.ReloadingEmpty || reloadState == OutlawReloadState.ReloadingIdle;
        public bool HasReloadBarInstance => reloadBarInstance != null;
        public bool HasAmmoHudInstance => ammoHudInstance != null;
        public OutlawReloadBar ReloadBarInstance => reloadBarInstance;
        public OutlawAmmoHUD AmmoHudInstance => ammoHudInstance;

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
            currentAmmo = MagazineSize;
            initialized = true;

            RestoreBaseWeaponSprite();

            if (IsCloneWeapon)
            {
                CleanupUIInstances();
                return;
            }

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
                ammoHudInstance.SyncAmmo(currentAmmo, MagazineSize, true);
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
            int spentSlotIndex = Mathf.Clamp(magazineSize - currentAmmo, 0, magazineSize - 1);
            currentAmmo = Mathf.Max(0, currentAmmo - 1);
            idleTimer = 0f;

            FireProjectiles(direction, 1, aimPoint: targetPosition);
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
                    reloadState = OutlawReloadState.PendingEmpty;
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
            if (currentAmmo > magazineSize)
            {
                currentAmmo = magazineSize;
            }

            if (outlawData != null && ammoHudInstance != null &&
                (!hasAppliedHudTier || appliedHudRarity != outlawData.rarity))
            {
                ApplyAmmoHudTierSprites();
            }

            if (ammoHudInstance != null && ammoHudInstance.SlotCount != magazineSize)
            {
                ammoHudInstance.SyncAmmo(currentAmmo, magazineSize, false);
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
            reloadState = isEmptyReload ? OutlawReloadState.ReloadingEmpty : OutlawReloadState.ReloadingIdle;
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
            reloadState = OutlawReloadState.Ready;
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
            currentAmmo = magazineSize;
            reloadState = OutlawReloadState.Ready;
            stateTimer = 0f;
            idleTimer = 0f;

            RestoreBaseWeaponSprite();
            reloadBarInstance?.PlayCompleteFlash();
            ammoHudInstance?.OnReloadCompleted(previousAmmo, currentAmmo, magazineSize);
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
                reloadState = OutlawReloadState.PendingEmpty;
                stateTimer = 0f;
            }

            if (ammoHudInstance != null)
            {
                ApplyAmmoHudTierSprites();
                ammoHudInstance.SetVisible(true);
                ammoHudInstance.SyncAmmo(currentAmmo, MagazineSize, true);
            }
        }

        private void OnDisable()
        {
            CancelPendingProjectileSpawns();
            reloadState = OutlawReloadState.Ready;
            stateTimer = 0f;
            idleTimer = 0f;
            RestoreBaseWeaponSprite();
            reloadBarInstance?.HideImmediate();
            ammoHudInstance?.SetVisible(false);
        }

        private void OnDestroy()
        {
            CleanupUIInstances();
        }
    }
}
