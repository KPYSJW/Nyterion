using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 발키리 유물 "비상 버튼" 발동 시 맨몸 전투에서 임시로 사용하는 비상 권총입니다.
    /// 무법자와 동일한 손 중심 조준(UseHandPivotAim)을 쓰며, 초당 피해가 현재 발키리 기본 공격의 50%가 되도록 계산합니다.
    /// </summary>
    public sealed class ValkyrieEmergencyPistolWeapon : RangedWeapon
    {
        private static readonly Vector2 DefaultHandPivotOffset = new Vector2(0.26f, -0.10f);

        private WeaponData referenceValkyrieData;
        private readonly List<EquipmentTrait> cachedTraits = new List<EquipmentTrait>(4);

        public override bool UseHandPivotAim => true;
        public override Vector2 HandPivotOffset => DefaultHandPivotOffset;
        public override float HandPivotFacingHysteresis => 0.08f;
        public override float HandPivotDeadZoneRadius => 0.15f;
        public override bool AllowAutoFire => true;
        public override bool SupportsGenericCharging => false;
        protected override bool ShouldPlayFireAnimation() => false;

        public WeaponData ReferenceValkyrieData => referenceValkyrieData;

        /// <summary>현재 발키리 기본 공격(같은 등급·레벨·스탯, 드론 유물 배율 제외) 기준 비상 권총 한 발 피해입니다.</summary>
        public float CurrentPistolShotDamage => ComputeTargetShotDamage();

        /// <summary>현재 비상 권총의 초당 기대 피해(DPS)입니다. 게이지 충전 비례 기준에 사용합니다.</summary>
        public float CurrentPistolDps
        {
            get
            {
                float cd = EffectiveCooldown;
                return cd > 0.0001f ? ComputeTargetShotDamage() / cd : 0f;
            }
        }

        public void BindValkyrieReference(WeaponData valkyrieData)
        {
            referenceValkyrieData = valkyrieData;
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition)
        {
            if (!CanAttack()) return;
            lastAttackTime = Time.time;

            float damageScale = ComputeProjectileDamageScale();
            FireProjectiles(
                direction,
                1,
                15f,
                0f,
                damageScale,
                targetPosition,
                includeExtraProjectiles: true,
                triggerRangedAttackEvent: true);
        }

        public override void AttackEnd()
        {
        }

        public override List<EquipmentTrait> GetTraits()
        {
            cachedTraits.Clear();
            if (referenceValkyrieData != null && referenceValkyrieData.traits != null)
            {
                for (int i = 0; i < referenceValkyrieData.traits.Count; i++)
                {
                    EquipmentTrait trait = referenceValkyrieData.traits[i];
                    if (trait != EquipmentTrait.None && !cachedTraits.Contains(trait))
                    {
                        cachedTraits.Add(trait);
                    }
                }
            }
            else if (weaponData != null && weaponData.traits != null)
            {
                for (int i = 0; i < weaponData.traits.Count; i++)
                {
                    EquipmentTrait trait = weaponData.traits[i];
                    if (trait != EquipmentTrait.None && !cachedTraits.Contains(trait))
                    {
                        cachedTraits.Add(trait);
                    }
                }
            }

            PlayerCombat combat = playerManager != null ? playerManager.PlayerCombat : GetComponentInParent<PlayerCombat>();
            return combat != null ? combat.MergeDebugAttackTraits(cachedTraits) : cachedTraits;
        }

        protected override void ConfigureSpawnedProjectile(GameObject projectile, Vector2 normalizedDirection, float chargePercent)
        {
            base.ConfigureSpawnedProjectile(projectile, normalizedDirection, chargePercent);
            if (projectile == null) return;

            // 호위 드론 투사체 프리팹을 재사용하므로 비상 권총 탄은 일반 주 공격(비연쇄)으로 초기화합니다.
            if (projectile.TryGetComponent(out CollisionObject collision))
            {
                collision.isChainDamage = false;
            }
        }

        /// <summary>
        /// 현재 발키리 기본 공격 초당 피해의 50%에 해당하는 권총 1발 피해를 계산합니다.
        /// 드론 전용 유물 배율은 포함하지 않고 발키리 기본 데이터와 플레이어 스탯만 반영합니다.
        /// </summary>
        private float ComputeTargetShotDamage()
        {
            float pistolCooldown = EffectiveCooldown;
            if (pistolCooldown <= 0.0001f) pistolCooldown = 0.3f;

            WeaponData valkyrie = referenceValkyrieData;
            if (valkyrie == null || valkyrie.damage <= 0f || valkyrie.cooldown <= 0f)
            {
                float fallbackBase = weaponData != null ? weaponData.damage : 3.75f;
                return Mathf.Max(0.1f, fallbackBase * EffectiveDamageMultiplier);
            }

            float valkyrieMult = playerManager != null
                ? playerManager.GetWeaponDamageMultiplier(valkyrie)
                : 1f;
            float valkyrieBaseShotDamage = Mathf.Max(0f, valkyrie.damage * valkyrieMult * damageMultiplier);
            float valkyrieCooldown = Mathf.Max(0.02f, valkyrie.cooldown / PlayerAttackSpeedMultiplier);
            float valkyrieBaseDps = valkyrieBaseShotDamage / valkyrieCooldown;
            return Mathf.Max(0.1f, valkyrieBaseDps * 0.5f * pistolCooldown);
        }

        private float ComputeProjectileDamageScale()
        {
            float baseConfigured = weaponData != null && weaponData.damage > 0f
                ? weaponData.damage * EffectiveDamageMultiplier
                : 0f;
            if (baseConfigured <= 0.0001f) return 1f;
            return ComputeTargetShotDamage() / baseConfigured;
        }
    }
}
