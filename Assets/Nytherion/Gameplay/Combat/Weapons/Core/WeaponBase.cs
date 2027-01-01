using UnityEngine;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.Gameplay.Relics.Modules;

namespace Nytherion.GamePlay.Combat
{
    public abstract class WeaponBase : MonoBehaviour
    {
        
        [SerializeField]public WeaponData weaponData;
        
        [Tooltip("무기가 자체적으로 회전 및 스케일 제어를 제어할지 여부")]
        public virtual bool OverrideRotation => false;

        /// <summary>무기 회전 대신 플레이어 위치에서 마우스 위치로의 방향을 조준 방향으로 사용할지 여부입니다.</summary>
        public virtual bool AimsDirectlyAtMouse => false;

        /// <summary>궤도 회전 대신 플레이어 손 위치에 고정해 회전할지 여부입니다.</summary>
        public virtual bool UseHandPivotAim => false;

        /// <summary>오른쪽 조준 기준 플레이어 원점 대비 손 위치 오프셋입니다.</summary>
        public virtual Vector2 HandPivotOffset => Vector2.zero;

        /// <summary>정면 위/아래 조준 시 좌우 반전 떨림을 줄이는 X축 이력 폭입니다.</summary>
        public virtual float HandPivotFacingHysteresis => 0.08f;

        /// <summary>손 위치 조준 시 마우스가 손에 너무 가까울 때 각도를 유지하는 반경입니다.</summary>
        public virtual float HandPivotDeadZoneRadius => 0.15f;

        /// <summary>분신이 복제한 무기인지 여부입니다. 분신 무기는 탄약 소모나 HUD를 생성하지 않습니다.</summary>
        public bool IsCloneWeapon { get; set; }

        /// <summary>공용 차징(마나 차저) 입력이 시작될 때 호출됩니다.</summary>
        public virtual void OnGenericChargePressStarted() { }

        /// <summary>공격 버튼을 누르고 있을 때 쿨다운마다 자동으로 재공격할 수 있는지 여부입니다.</summary>
        public virtual bool AllowAutoFire => true;

        /// <summary>마나 차저의 공용 충전 공격을 사용할 수 있는지 여부입니다.</summary>
        public virtual bool SupportsGenericCharging => true;

        /// <summary>차징 무기가 공격 불가 중 들어온 누름 상태를 유지했다가 가능해지는 순간 다시 시작할지 여부입니다.</summary>
        public virtual bool AllowHeldAttackRetry => false;

        /// <summary>공격 버튼을 연타하는 동안 끊지 않고 지금 이어 갈 공격이 있는지 여부입니다.</summary>
        public virtual bool WantsAutoAttack => false;

        /// <summary>연타하는 동안 클릭과 클릭 사이를 잇는 공격입니다.</summary>
        public virtual void AutoAttack(Vector2 direction, Vector3 targetPosition) => Attack(direction, targetPosition);

        /// <summary>플레이어가 공격 버튼을 누르고 있는지 여부입니다. 분신이 복제한 무기에는 전달되지 않습니다.</summary>
        public bool IsAttackHeld { get; private set; }

        /// <summary>공격 버튼을 마지막으로 누른 시각입니다.</summary>
        protected float LastAttackPressTime { get; private set; } = float.NegativeInfinity;

        public virtual void SetAttackHeld(bool held)
        {
            if (held && !IsAttackHeld) LastAttackPressTime = Time.time;
            IsAttackHeld = held;
        }

        /// <summary>타겟 메이커가 활성화되면 지원 무기의 원형 공격 중심을 지정 위치로 옮깁니다.</summary>
        protected bool HasTargetMaker => playerManager != null && playerManager.playerRelicManager != null &&
            playerManager.playerRelicManager.IsRelicActive("TargetMaker");
        
        [Tooltip("마지막 공격 시간 (Time.time 기준)")]
        protected float lastAttackTime;

        public float damageMultiplier = 1.0f;
        private float genericChargeDamageMultiplier = 1.0f;
        private float activeChargedDamageBonusMultiplier = 1.0f;
        private float activeChargedSizeBonusMultiplier = 1.0f;
        private int activeFullChargeAttackId = 0;
        protected bool IsFiringGenericChargedAttack { get; private set; }
        protected int ActiveFullChargeAttackId => activeFullChargeAttackId;

        // 무기별 충전 배율이 바뀌어도 분신의 피해 비율은 유지합니다.
        internal float CloneDamageRatio { get; set; } = 1f;
        protected float PlayerAttackDamageMultiplier =>
            playerManager != null ? playerManager.GetWeaponDamageMultiplier(weaponData) : 1f;
        protected float PlayerAttackSpeedMultiplier =>
            playerManager != null && playerManager.currentPlayerData != null
                ? Mathf.Max(0.1f, playerManager.currentPlayerData.rangedSpeed) : 1f;
        protected virtual float EffectiveCooldown =>
            weaponData != null ? Mathf.Max(0.02f, weaponData.cooldown / PlayerAttackSpeedMultiplier) : 0f;
        protected float EffectiveDamageMultiplier =>
            damageMultiplier * genericChargeDamageMultiplier * activeChargedDamageBonusMultiplier * CloneDamageRatio * PlayerAttackDamageMultiplier;
        public float CurrentDamageMultiplier => EffectiveDamageMultiplier;

        /// <summary>공격 연출과 실제 피해 판정에 함께 적용할 효과 크기입니다.</summary>
        public float EffectSizeMultiplier =>
            (playerManager != null && playerManager.currentPlayerData != null
                ? Mathf.Max(0.01f, playerManager.currentPlayerData.projectileSizeMultiplier) : 1f) *
            activeChargedSizeBonusMultiplier;

        protected PlayerManager playerManager;
        [SerializeField] protected Animator animator;
        private WeaponCrossbowRecoil staffRecoil;
        private WeaponStaffMotion staffMotion;
        private WeaponFireAudio fireAudio;
        private int lastFireSoundVariantIndex = -1;

        protected virtual void Awake()
        {
            playerManager = GetComponentInParent<PlayerManager>();
            animator = GetComponent<Animator>();
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (GetComponent<WeaponSortingOrderSync>() == null)
            {
                gameObject.AddComponent<WeaponSortingOrderSync>();
            }

            ConfigureStaffRecoil(weaponData);
        }

        protected virtual AudioClip GetFireSound()
        {
            if (weaponData == null) return null;

            AudioClip[] variants = weaponData.fireSoundVariants;
            if (variants != null && variants.Length > 0)
            {
                int validCount = 0;
                int singleValidIndex = -1;
                for (int i = 0; i < variants.Length; i++)
                {
                    if (variants[i] != null)
                    {
                        validCount++;
                        singleValidIndex = i;
                    }
                }

                if (validCount == 1)
                {
                    lastFireSoundVariantIndex = singleValidIndex;
                    return variants[singleValidIndex];
                }

                if (validCount > 1)
                {
                    int pick = Random.Range(0, validCount);
                    if (lastFireSoundVariantIndex >= 0 && lastFireSoundVariantIndex < variants.Length && variants[lastFireSoundVariantIndex] != null)
                    {
                        // 직전 재생 클립을 제외한 후보 중에서 무작위 선택합니다.
                        pick = Random.Range(0, validCount - 1);
                    }

                    int seen = 0;
                    for (int i = 0; i < variants.Length; i++)
                    {
                        if (variants[i] == null) continue;
                        if (validCount > 1 && i == lastFireSoundVariantIndex) continue;
                        if (seen == pick)
                        {
                            lastFireSoundVariantIndex = i;
                            return variants[i];
                        }
                        seen++;
                    }
                }
            }

            return weaponData.fireSound;
        }

        protected void PlayFireSound()
        {
            if (weaponData == null) return;
            PlayWeaponSound(GetFireSound(), weaponData.fireSoundVolume);
        }

        protected void PlayWeaponSound(AudioClip clip, float volume)
        {
            if (clip == null) return;
            if (fireAudio == null)
            {
                fireAudio = GetComponent<WeaponFireAudio>();
                if (fireAudio == null) fireAudio = gameObject.AddComponent<WeaponFireAudio>();
            }
            fireAudio.Play(clip, volume);
        }

        protected void PlayFireAnimation()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetTrigger("Fire");
            }
        }

        public virtual void Initialize(WeaponData data)
        {
            weaponData = data;
            lastFireSoundVariantIndex = -1;
            lastAttackTime = -EffectiveCooldown;
            ResetGenericChargeMultiplier();
            ConfigureStaffRecoil(data);

            if (data.weaponSprite != null)
            {
                SpriteRenderer sr = GetComponent<SpriteRenderer>();
                if (sr == null)
                {
                    sr = GetComponentInChildren<SpriteRenderer>();
                }

                if (sr != null)
                {
                    sr.sprite = data.weaponSprite;
                }
            }

            // 무기 고유 이펙트 프리팹 생성 및 부착
            if (data.weaponEffectPrefab != null)
            {
                GameObject effectObj = Instantiate(data.weaponEffectPrefab, this.transform);
                effectObj.transform.localPosition = data.weaponEffectPrefab.transform.localPosition;
                effectObj.transform.localRotation = data.weaponEffectPrefab.transform.localRotation;
                effectObj.transform.localScale = data.weaponEffectPrefab.transform.localScale;
            }
        }

        public virtual bool CanAttack()
        {
            if (weaponData == null)
            {
                return true;
            }
            return Time.time - lastAttackTime >= EffectiveCooldown;
        }
        public virtual void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
        }
        public abstract void AttackEnd();

        /// <summary>
        /// 진행 중인 지팡이 발사 모션을 취소하지 않고 기본 자세만 되돌립니다.
        /// 입력 콜백 등 Update보다 먼저 실행되는 경로에서 호출합니다.
        /// </summary>
        public void RestoreStaffMotionPose()
        {
            if (staffMotion != null)
            {
                staffMotion.RestoreRestPose();
            }
        }

        protected bool PlayStaffRecoil(float strength = 1f)
        {
            if (staffMotion != null && staffMotion.enabled)
            {
                float maxDuration = EffectiveCooldown > 0f ? EffectiveCooldown * 0.9f : 0f;
                staffMotion.Play(strength, maxDuration);
                return true;
            }

            if (staffRecoil == null || !staffRecoil.enabled)
            {
                return false;
            }

            staffRecoil.PlayLocalBack(strength);
            return true;
        }

        private void ConfigureStaffRecoil(WeaponData data)
        {
            if (data == null || !data.useStaffRecoil)
            {
                DisableStaffMotion();
                staffRecoil = null;
                return;
            }

            if (data.staffMotionType == StaffMotionType.Recoil)
            {
                DisableStaffMotion();

                if (staffRecoil == null)
                {
                    staffRecoil = GetComponent<WeaponCrossbowRecoil>();
                }

                if (staffRecoil == null)
                {
                    staffRecoil = gameObject.AddComponent<WeaponCrossbowRecoil>();
                }

                staffRecoil.enabled = true;
                return;
            }

            if (staffRecoil != null)
            {
                staffRecoil.enabled = false;
                staffRecoil = null;
            }

            if (staffMotion == null)
            {
                staffMotion = GetComponent<WeaponStaffMotion>();
            }

            if (staffMotion == null)
            {
                staffMotion = gameObject.AddComponent<WeaponStaffMotion>();
            }

            staffMotion.Configure(data.staffMotionType, data.staffMotionStrength, data.staffMotionDuration);
            staffMotion.enabled = true;
        }

        private void DisableStaffMotion()
        {
            WeaponStaffMotion existingMotion = staffMotion != null ? staffMotion : GetComponent<WeaponStaffMotion>();
            if (existingMotion != null)
            {
                existingMotion.StopAndRestore();
                existingMotion.enabled = false;
            }

            staffMotion = null;
        }

        protected void ApplyChargedAttackBonus(float chargePercent)
        {
            if (chargePercent <= 0f || IsCloneWeapon || playerManager == null ||
                !playerManager.TryGetComponent(out ChargedAttackBonusRuntime chargedRuntime))
            {
                activeChargedDamageBonusMultiplier = 1f;
                activeChargedSizeBonusMultiplier = 1f;
                activeFullChargeAttackId = 0;
                return;
            }

            ChargedAttackContext context = chargedRuntime.ConsumeChargedAttack(chargePercent);
            activeChargedDamageBonusMultiplier = context.DamageMultiplier;
            activeChargedSizeBonusMultiplier = context.EffectSizeMultiplier;
            activeFullChargeAttackId = context.FullChargeAttackId;
        }

        public virtual void AttackWithGenericCharge(Vector2 direction, Vector3 targetPosition, float chargePercent)
        {
            float clampedCharge = Mathf.Clamp01(chargePercent);
            genericChargeDamageMultiplier = Mathf.Lerp(1f, 2f, clampedCharge);
            if (clampedCharge > 0f) ApplyChargedAttackBonus(clampedCharge);
            else
            {
                activeChargedDamageBonusMultiplier = 1f;
                activeChargedSizeBonusMultiplier = 1f;
                activeFullChargeAttackId = 0;
            }
            // 범위 공격과 지팡이도 충전량이 0인 차징 시작 프레임을 일반 클릭과 구분합니다.
            bool previousState = IsFiringGenericChargedAttack;
            IsFiringGenericChargedAttack = true;
            try
            {
                Attack(direction, targetPosition);
            }
            finally
            {
                IsFiringGenericChargedAttack = previousState;
            }
        }

        protected virtual GameObject GetFireEffectPrefab()
        {
            if (weaponData == null) return null;
            // 공용 차징 공격도 전용 발사 프리팹을 사용하며 일반 공격은 기존 연출을 유지합니다.
            return IsFiringGenericChargedAttack && weaponData.chargedFireEffectPrefab != null
                ? weaponData.chargedFireEffectPrefab : weaponData.fireEffectPrefab;
        }

        public void ResetGenericChargeMultiplier()
        {
            genericChargeDamageMultiplier = 1f;
            activeChargedDamageBonusMultiplier = 1f;
            activeChargedSizeBonusMultiplier = 1f;
            activeFullChargeAttackId = 0;
        }

        public virtual List<EquipmentTrait> GetTraits()
        {
            List<EquipmentTrait> baseTraits = weaponData != null ? weaponData.traits : null;
            if (playerManager != null && playerManager.PlayerCombat != null)
            {
                return playerManager.PlayerCombat.MergeDebugAttackTraits(baseTraits);
            }
            return baseTraits ?? new List<EquipmentTrait>();
        }

        // 상태 효과를 적용하기 전에도 이번 타격의 속성을 적중 이벤트에 전달합니다.
        public void DealAttackDamage(IDamageable target, float damage, Vector2? hitPoint = null, int? fullChargeAttackIdOverride = null)
        {
            int attackId = fullChargeAttackIdOverride ?? activeFullChargeAttackId;
            ChargedAttackBonusRuntime chargedRuntime = attackId > 0 && playerManager != null
                ? playerManager.GetComponent<ChargedAttackBonusRuntime>()
                : null;
            int previousAttackId = chargedRuntime != null ? chargedRuntime.BeginHitScope(attackId) : 0;
            try
            {
                if (target is EnemyBase enemy) enemy.TakeDamage(damage, false, GetTraits(), hitPoint);
                else target?.TakeDamage(damage);
            }
            finally
            {
                if (chargedRuntime != null) chargedRuntime.EndHitScope(previousAttackId);
            }
        }

        public void ApplyStatusEffects(IDamageable target)
        {
            if (target is MonoBehaviour targetMono &&
                targetMono.TryGetComponent<StatusEffectManager>(out StatusEffectManager effectManager))
            {
                List<EquipmentTrait> activeTraits = GetTraits();
                for (int i = 0; i < activeTraits.Count; i++)
                {
                    switch (activeTraits[i])
                    {
                        case EquipmentTrait.Fire:
                            float burnDamage = weaponData != null ? Mathf.Max(1f, weaponData.damage * EffectiveDamageMultiplier * 0.2f) : 2f;
                            effectManager.ApplyEffect(new FireEffect(burnDamage, 5f));
                            break;
                        case EquipmentTrait.Curse:
                            effectManager.ApplyEffect(new CurseEffect(1.1f, 5f));
                            break;
                        case EquipmentTrait.Ice:
                            effectManager.ApplyEffect(new IceEffect(5f));
                            break;
                        case EquipmentTrait.Lightning:
                            effectManager.ApplyEffect(new LightningEffect(5f));
                            break;
                        case EquipmentTrait.Holy:
                            effectManager.ApplyEffect(new HolyEffect(5f));
                            break;
                        case EquipmentTrait.Demonic:
                            effectManager.ApplyEffect(new DemonicEffect(5f));
                            break;
                        case EquipmentTrait.Poison:
                            effectManager.ApplyEffect(new PoisonEffect(3f, 5f));
                            break;
                    }
                }
            }
        }
    }
}
