using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>총구 전방 부채꼴 범위의 모든 적을 즉시 타격하는 샷건 무기입니다.</summary>
    public class ShotgunWeapon : WeaponBase
    {
        [Header("샷건 설정")]
        public Transform firePoint;

        [SerializeField] private LayerMask enemyLayers;
        [SerializeField, Min(8)] private int overlapBufferSize = 64;

        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
        private Collider2D[] overlapBuffer;
        private WeaponCrossbowRecoil recoil;
        private float chargeRangeMultiplier = 1f;
        private bool isFullChargeShot;

        protected override void Awake()
        {
            base.Awake();
            overlapBuffer = new Collider2D[Mathf.Max(8, overlapBufferSize)];
            recoil = GetComponent<WeaponCrossbowRecoil>();
        }

        public override void Initialize(WeaponData data)
        {
            base.Initialize(data);

            if (recoil == null)
            {
                recoil = GetComponent<WeaponCrossbowRecoil>();
            }
            recoil?.CacheRestPose();

            if (data != null && firePoint != null)
            {
                firePoint.localPosition = data.firePointOffset;
            }
        }

        public override void AttackWithGenericCharge(Vector2 direction, Vector3 targetPosition, float chargePercent)
        {
            float previousMultiplier = chargeRangeMultiplier;
            bool previousFullCharge = isFullChargeShot;
            float clampedCharge = Mathf.Clamp01(chargePercent);
            float fullChargeMultiplier = weaponData != null ? Mathf.Max(1f, weaponData.fullChargeRangeMultiplier) : 1f;
            chargeRangeMultiplier = Mathf.Lerp(1f, fullChargeMultiplier, clampedCharge);
            isFullChargeShot = clampedCharge >= 0.99f;
            try
            {
                base.AttackWithGenericCharge(direction, targetPosition, chargePercent);
            }
            finally
            {
                chargeRangeMultiplier = previousMultiplier;
                isFullChargeShot = previousFullCharge;
            }
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!CanAttack() || weaponData == null) return;

            Vector2 aimDirection = direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : (firePoint != null ? (Vector2)firePoint.right : Vector2.right);

            Vector3 origin = firePoint != null ? firePoint.position : transform.position;
            origin.z = 0f;

            lastAttackTime = Time.time;
            PlayFireAnimation();
            PlayFireSound();

            ShotgunWeaponData shotgunData = weaponData as ShotgunWeaponData;
            float effectiveRange = Mathf.Max(0.1f, weaponData.range) * EffectSizeMultiplier * chargeRangeMultiplier;
            float halfAngle = shotgunData != null ? shotgunData.coneHalfAngle : 28f;
            float closeRangeRadius = (shotgunData != null ? shotgunData.closeRangeRadius : 0.6f) * EffectSizeMultiplier;
            float baseVisualLength = shotgunData != null ? shotgunData.blastVisualLength : 2.78f;
            float blastPullback = shotgunData != null ? Mathf.Max(0f, shotgunData.blastPullback) : 0f;

            SpawnBlastEffect(origin, aimDirection, effectiveRange, baseVisualLength, blastPullback);
            DealConeDamage(origin, aimDirection, effectiveRange, halfAngle, closeRangeRadius, shotgunData);
            PlayShotgunRecoil(aimDirection);
        }

        public override void AttackEnd()
        {
        }

        private void SpawnBlastEffect(Vector3 origin, Vector2 aimDirection, float effectiveRange, float baseVisualLength, float blastPullback)
        {
            GameObject fireEffectPrefab = GetFireEffectPrefab();
            if (fireEffectPrefab == null) return;

            float angle = Mathf.Atan2(aimDirection.y, aimDirection.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.forward);

            ObjectPoolManager pool = ObjectPoolManager.Instance;
            GameObject effectObj = pool != null
                ? pool.SpawnFromPool(fireEffectPrefab, origin, rotation)
                : Instantiate(fireEffectPrefab, origin, rotation);

            if (effectObj == null) return;

            if (effectObj.TryGetComponent(out ShotgunBlastEffect blastEffect))
            {
                SpriteRenderer weaponRenderer = GetComponent<SpriteRenderer>();
                if (weaponRenderer == null) weaponRenderer = GetComponentInChildren<SpriteRenderer>();
                blastEffect.Play(pool, firePoint, aimDirection, effectiveRange, baseVisualLength, weaponRenderer, blastPullback);
                return;
            }

            if (pool != null)
            {
                pool.ReturnToPool(fireEffectPrefab.name, effectObj);
            }
            else
            {
                Destroy(effectObj);
            }

            WeaponVFXHelper.PlayFireEffect(fireEffectPrefab, origin, rotation, firePoint);
        }

        private void DealConeDamage(
            Vector2 origin,
            Vector2 aimDirection,
            float effectiveRange,
            float halfAngleDegrees,
            float closeRangeRadius,
            ShotgunWeaponData shotgunData)
        {
            if (overlapBuffer == null || overlapBuffer.Length < 8)
            {
                overlapBuffer = new Collider2D[Mathf.Max(8, overlapBufferSize)];
            }

            int hitCount;
            do
            {
                hitCount = Physics2D.OverlapCircleNonAlloc(origin, effectiveRange, overlapBuffer, enemyLayers);
                if (hitCount < overlapBuffer.Length) break;
                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
            } while (true);

            damagedTargets.Clear();
            float damage = Mathf.Max(0f, weaponData.damage * EffectiveDamageMultiplier);
            float cosHalfAngle = Mathf.Cos(halfAngleDegrees * Mathf.Deg2Rad);
            float hitOffsetRadius = shotgunData != null ? shotgunData.hitEffectOffsetRadius : 0.15f;
            int obstructionMask = shotgunData != null ? shotgunData.obstructionLayers.value : 0;
            float hitChargePercent = IsFiringGenericChargedAttack ? 1f : 0f;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = overlapBuffer[i];
                if (hit == null) continue;

                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target == null) continue;
                if (target is MonoBehaviour behaviour && !behaviour.gameObject.activeInHierarchy) continue;

                Vector2 closestPoint = hit.ClosestPoint(origin);
                Vector2 boundsCenter = hit.bounds.center;

                bool inCone = IsInsideCone(origin, aimDirection, effectiveRange, cosHalfAngle, closeRangeRadius, closestPoint) ||
                              IsInsideCone(origin, aimDirection, effectiveRange, cosHalfAngle, closeRangeRadius, boundsCenter);
                if (!inCone) continue;

                if (obstructionMask != 0 && Physics2D.Linecast(origin, closestPoint, obstructionMask).collider != null)
                {
                    continue;
                }

                if (!damagedTargets.Add(target)) continue;

                Vector2 hitDirection = boundsCenter - origin;
                if (hitDirection.sqrMagnitude <= 0.0001f)
                {
                    hitDirection = aimDirection;
                }
                else
                {
                    hitDirection.Normalize();
                }

                Vector3 hitPosition = boundsCenter;
                if (hitOffsetRadius > 0f)
                {
                    hitPosition += (Vector3)(UnityEngine.Random.insideUnitCircle * hitOffsetRadius);
                }

                float hitFixedScale = isFullChargeShot ? 1.35f : 1f;

                DealAttackDamage(target, damage, hitPosition);
                ApplyStatusEffects(target);
                WeaponVFXHelper.PlayHitEffect(
                    weaponData.hitEffectPrefab,
                    hitPosition,
                    hitChargePercent,
                    direction: hitDirection,
                    alignToDirection: true,
                    fixedScale: hitFixedScale);
            }

            Array.Clear(overlapBuffer, 0, hitCount);
        }

        private static bool IsInsideCone(
            Vector2 origin,
            Vector2 aimDirection,
            float maxRange,
            float cosHalfAngle,
            float closeRangeRadius,
            Vector2 samplePoint)
        {
            Vector2 toTarget = samplePoint - origin;
            float sqrDistance = toTarget.sqrMagnitude;
            if (sqrDistance > maxRange * maxRange) return false;
            if (sqrDistance <= closeRangeRadius * closeRangeRadius || sqrDistance <= 0.000001f) return true;

            float dot = Vector2.Dot(toTarget / Mathf.Sqrt(sqrDistance), aimDirection);
            return dot >= cosHalfAngle;
        }

        private void PlayShotgunRecoil(Vector2 direction)
        {
            if (PlayStaffRecoil(1f)) return;

            if (recoil == null)
            {
                recoil = GetComponent<WeaponCrossbowRecoil>();
            }
            recoil?.Play(direction, 1f);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (weaponData == null) return;

            Vector3 origin = firePoint != null ? firePoint.position : transform.position;
            Vector2 forward = firePoint != null ? (Vector2)firePoint.right : (Vector2)transform.right;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector2.right;
            forward.Normalize();

            ShotgunWeaponData shotgunData = weaponData as ShotgunWeaponData;
            float effectiveRange = Mathf.Max(0.1f, weaponData.range);
            float halfAngle = shotgunData != null ? shotgunData.coneHalfAngle : 28f;

            Gizmos.color = new Color(1f, 0.72f, 0.25f, 0.8f);
            Vector3 leftEdge = Quaternion.Euler(0f, 0f, halfAngle) * (Vector3)(forward * effectiveRange);
            Vector3 rightEdge = Quaternion.Euler(0f, 0f, -halfAngle) * (Vector3)(forward * effectiveRange);
            Gizmos.DrawLine(origin, origin + leftEdge);
            Gizmos.DrawLine(origin, origin + rightEdge);

            int segments = 16;
            Vector3 prev = origin + rightEdge;
            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                float angle = Mathf.Lerp(-halfAngle, halfAngle, t);
                Vector3 next = origin + (Quaternion.Euler(0f, 0f, angle) * (Vector3)(forward * effectiveRange));
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
#endif
    }
}
