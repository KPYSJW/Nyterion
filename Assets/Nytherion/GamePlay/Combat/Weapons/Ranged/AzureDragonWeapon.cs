using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>총구에서 청룡이 튀어나와 용의 앞 끝을 따라 전방 적들을 덮쳐 무는 전설 원거리 무기입니다.</summary>
    public class AzureDragonWeapon : WeaponBase
    {
        private const float FullChargeThreshold = 0.99f;
        private const float StepEpsilon = 0.00001f;
        private const float BoundaryEpsilon = 0.001f;
        private const float RangeScale = 0.7f;

        [Header("청룡 설정")]
        public Transform firePoint;

        [SerializeField] private GameObject flippedHitEffectPrefab;
        [SerializeField, Min(0.005f)] private float hitStepDuration = 0.03f;
        [SerializeField] private float[] normalHitFronts =
        {
            1.0f * RangeScale, 2.2f * RangeScale, 3.2f * RangeScale, 4.0f * RangeScale,
            4.5f * RangeScale, 5.0f * RangeScale, 5.5f * RangeScale, 6.3f * RangeScale
        };
        [SerializeField] private float[] chargedHitFronts =
        {
            1.2f * RangeScale, 2.6f * RangeScale, 3.6f * RangeScale, 4.2f * RangeScale,
            4.9f * RangeScale, 5.9f * RangeScale, 6.6f * RangeScale, 7.3f * RangeScale,
            8.0f * RangeScale, 8.6f * RangeScale, 9.1f * RangeScale, 9.4f * RangeScale
        };
        [SerializeField, Min(0.01f)] private float baseHalfWidth = 0.45f * RangeScale;
        [SerializeField, Min(0f)] private float halfWidthSlope = 0.35f;
        [SerializeField, Min(0.01f)] private float maxHalfWidth = 1.4f * RangeScale;
        [SerializeField, Min(8)] private int overlapBufferSize = 64;

        private sealed class ActiveAttack
        {
            public uint generation;
            public bool isPooled;
            public Vector2 origin;
            public Vector2 direction;
            public float sizeMultiplier;
            public float damage;
            public int fullChargeAttackId;
            public bool isCharged;
            public float elapsed;
            public int nextStepIndex;
            public readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
        }

        private readonly List<ActiveAttack> activeAttacks = new List<ActiveAttack>(4);
        private readonly Stack<ActiveAttack> attackPool = new Stack<ActiveAttack>(4);
        private readonly Stack<Collider2D[]> overlapBufferPool = new Stack<Collider2D[]>(2);
        private WeaponCrossbowRecoil recoil;
        private uint nextAttackGeneration;
        private bool isFullChargeShot;
        private int hitEffectSequence;

        public bool HasActiveAttacks => activeAttacks.Count > 0;

        protected override void Awake()
        {
            base.Awake();
            if (overlapBufferPool.Count == 0)
            {
                overlapBufferPool.Push(new Collider2D[Mathf.Max(8, overlapBufferSize)]);
            }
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

        private void OnDisable()
        {
            ClearActiveAttacks();
        }

        private void Update()
        {
            if (activeAttacks.Count > 0)
            {
                AdvanceActiveAttacks(Time.deltaTime);
            }
        }

        public override void AttackWithGenericCharge(Vector2 direction, Vector3 targetPosition, float chargePercent)
        {
            bool previousCharged = isFullChargeShot;
            isFullChargeShot = chargePercent >= FullChargeThreshold;
            try
            {
                base.AttackWithGenericCharge(direction, targetPosition, chargePercent);
            }
            finally
            {
                isFullChargeShot = previousCharged;
            }
        }

        protected override GameObject GetFireEffectPrefab()
        {
            if (weaponData == null) return null;
            return isFullChargeShot && weaponData.chargedFireEffectPrefab != null
                ? weaponData.chargedFireEffectPrefab
                : weaponData.fireEffectPrefab;
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!CanAttack() || weaponData == null) return;

            Vector2 aimDirection = direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : (firePoint != null ? (Vector2)firePoint.right : Vector2.right);

            Vector3 origin = firePoint != null ? firePoint.position : transform.position;
            origin.z = 0f;

            // 차징 배율은 Attack 직후 초기화되므로 발사 순간에 값을 확정해 저장합니다.
            float capturedSizeMultiplier = EffectSizeMultiplier;
            float capturedDamage = Mathf.Max(0f, weaponData.damage * EffectiveDamageMultiplier);
            int capturedFullChargeId = ActiveFullChargeAttackId;
            bool capturedCharged = isFullChargeShot;

            lastAttackTime = Time.time;
            PlayFireAnimation();
            PlayFireSound();

            SpawnDragonEffect(origin, aimDirection, capturedSizeMultiplier);
            StartHitProgression(origin, aimDirection, capturedSizeMultiplier, capturedDamage, capturedFullChargeId, capturedCharged);
            PlayDragonRecoil(aimDirection);
        }

        public override void AttackEnd()
        {
        }

        /// <summary>진행 중인 청룡 공격들의 판정을 경과 시간에 맞춰 단계별로 진행합니다.</summary>
        public void AdvanceActiveAttacks(float deltaTime)
        {
            if (!isActiveAndEnabled)
            {
                if (activeAttacks.Count > 0) ClearActiveAttacks();
                return;
            }
            if (activeAttacks.Count == 0) return;

            float safeDelta = Mathf.Max(0f, deltaTime);
            float stepDuration = Mathf.Max(0.005f, hitStepDuration);

            for (int i = activeAttacks.Count - 1; i >= 0; i--)
            {
                if (!isActiveAndEnabled)
                {
                    ClearActiveAttacks();
                    break;
                }
                if (i >= activeAttacks.Count)
                {
                    i = activeAttacks.Count - 1;
                    if (i < 0) break;
                }

                ActiveAttack attack = activeAttacks[i];
                uint expectedGen = attack.generation;
                float[] fronts = attack.isCharged ? chargedHitFronts : normalHitFronts;
                if (fronts == null || fronts.Length == 0)
                {
                    RemoveAndReturnAttack(attack);
                    continue;
                }

                attack.elapsed += safeDelta;
                while (isActiveAndEnabled && !attack.isPooled && attack.generation == expectedGen &&
                       attack.nextStepIndex < fronts.Length &&
                       attack.elapsed + StepEpsilon >= attack.nextStepIndex * stepDuration)
                {
                    int stepIndex = attack.nextStepIndex;
                    attack.nextStepIndex++;
                    EvaluateAttackStep(attack, fronts[stepIndex], expectedGen);
                }

                if (!isActiveAndEnabled)
                {
                    ClearActiveAttacks();
                    break;
                }
                if (attack.isPooled || attack.generation != expectedGen) continue;

                if (attack.nextStepIndex >= fronts.Length)
                {
                    RemoveAndReturnAttack(attack);
                }
            }
        }

        private void StartHitProgression(
            Vector2 origin,
            Vector2 aimDirection,
            float sizeMultiplier,
            float damage,
            int fullChargeAttackId,
            bool isCharged)
        {
            if (!isActiveAndEnabled)
            {
                if (activeAttacks.Count > 0) ClearActiveAttacks();
                return;
            }

            float[] fronts = isCharged ? chargedHitFronts : normalHitFronts;
            if (fronts == null || fronts.Length == 0) return;

            ActiveAttack attack = attackPool.Count > 0 ? attackPool.Pop() : new ActiveAttack();
            attack.isPooled = false;
            attack.generation = ++nextAttackGeneration;
            attack.origin = origin;
            attack.direction = aimDirection;
            attack.sizeMultiplier = Mathf.Max(0.01f, sizeMultiplier);
            attack.damage = damage;
            attack.fullChargeAttackId = fullChargeAttackId;
            attack.isCharged = isCharged;
            attack.elapsed = 0f;
            attack.nextStepIndex = 1;
            attack.damagedTargets.Clear();

            uint expectedGen = attack.generation;
            activeAttacks.Add(attack);

            EvaluateAttackStep(attack, fronts[0], expectedGen);

            if (!isActiveAndEnabled)
            {
                ClearActiveAttacks();
                return;
            }

            if (attack.isPooled || attack.generation != expectedGen)
            {
                RemoveAndReturnAttack(attack);
                return;
            }

            if (attack.nextStepIndex >= fronts.Length)
            {
                RemoveAndReturnAttack(attack);
            }
        }

        private void EvaluateAttackStep(ActiveAttack attack, float rawFront, uint expectedGen)
        {
            if (!isActiveAndEnabled || attack.isPooled || attack.generation != expectedGen) return;

            float size = attack.sizeMultiplier;
            float scaledFront = rawFront * size;
            float cameraLimit = GetCameraEdgeDistance(attack.origin, attack.direction);
            float clampedFront = Mathf.Min(scaledFront, cameraLimit);
            if (clampedFront <= 0f) return;

            Collider2D[] buffer = RentOverlapBuffer();
            int hitCount = 0;
            try
            {
                float scaledBaseHalfWidth = baseHalfWidth * size;
                float scaledMaxHalfWidth = maxHalfWidth * size;
                Vector2 searchCenter = attack.origin + attack.direction * (clampedFront * 0.5f);
                float searchRadius = clampedFront * 0.5f + scaledMaxHalfWidth + 1.5f;

                do
                {
                    hitCount = Physics2D.OverlapCircleNonAlloc(searchCenter, searchRadius, buffer, Physics2D.AllLayers);
                    if (hitCount < buffer.Length) break;
                    Array.Resize(ref buffer, buffer.Length * 2);
                } while (true);

                Vector2 perp = new Vector2(-attack.direction.y, attack.direction.x);

                for (int i = 0; i < hitCount; i++)
                {
                    if (!isActiveAndEnabled || attack.isPooled || attack.generation != expectedGen) break;

                    Collider2D col = buffer[i];
                    if (col == null) continue;

                    if (!MeleeHitFilter.TryGetTarget(col, out IDamageable target, out _)) continue;
                    if (target is MonoBehaviour behaviour && !behaviour.gameObject.activeInHierarchy) continue;
                    if (attack.damagedTargets.Contains(target)) continue;

                    Vector2 boundsCenter = col.bounds.center;
                    float alongCenter = Vector2.Dot(boundsCenter - attack.origin, attack.direction);
                    Vector2 axisPoint = attack.origin + attack.direction * Mathf.Clamp(alongCenter, 0f, clampedFront);
                    Vector2 closest = col.ClosestPoint(axisPoint);

                    Vector2 delta = closest - attack.origin;
                    float along = Vector2.Dot(delta, attack.direction);
                    if (along < -BoundaryEpsilon || along > clampedFront + BoundaryEpsilon) continue;

                    float lateral = Mathf.Abs(Vector2.Dot(delta, perp));
                    float halfWidth = Mathf.Min(scaledMaxHalfWidth, scaledBaseHalfWidth + halfWidthSlope * Mathf.Clamp(along, 0f, clampedFront));
                    if (lateral > halfWidth + BoundaryEpsilon) continue;

                    if (MeleeHitFilter.IsBehindWall(attack.origin, closest, col)) continue;
                    if (!attack.damagedTargets.Add(target)) continue;

                    DealAttackDamage(target, attack.damage, closest, attack.fullChargeAttackId);
                    if (!isActiveAndEnabled || attack.isPooled || attack.generation != expectedGen) break;

                    ApplyStatusEffects(target);
                    SpawnHitEffect(boundsCenter, attack.direction);
                }
            }
            finally
            {
                if (hitCount > 0)
                {
                    Array.Clear(buffer, 0, hitCount);
                }
                ReturnOverlapBuffer(buffer);
            }
        }

        private Collider2D[] RentOverlapBuffer()
        {
            if (overlapBufferPool.Count > 0)
            {
                return overlapBufferPool.Pop();
            }
            return new Collider2D[Mathf.Max(8, overlapBufferSize)];
        }

        private void ReturnOverlapBuffer(Collider2D[] buffer)
        {
            if (buffer != null)
            {
                overlapBufferPool.Push(buffer);
            }
        }

        private void SpawnDragonEffect(Vector3 origin, Vector2 aimDirection, float sizeMultiplier)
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
                blastEffect.Play(pool, firePoint, aimDirection, sizeMultiplier, 1f, weaponRenderer);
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

        private void SpawnHitEffect(Vector3 hitPosition, Vector2 aimDirection)
        {
            GameObject normalPrefab = weaponData != null ? weaponData.hitEffectPrefab : null;
            if (normalPrefab == null && flippedHitEffectPrefab == null) return;

            bool useFlipped = (hitEffectSequence++ & 1) == 1;
            GameObject prefab = useFlipped && flippedHitEffectPrefab != null
                ? flippedHitEffectPrefab
                : (normalPrefab != null ? normalPrefab : flippedHitEffectPrefab);

            WeaponVFXHelper.PlayHitEffect(
                prefab,
                hitPosition,
                0f,
                aimDirection,
                alignToDirection: true,
                contactTarget: null,
                fixedScale: 1f);
        }

        private void PlayDragonRecoil(Vector2 direction)
        {
            if (PlayStaffRecoil(1f)) return;

            if (recoil == null)
            {
                recoil = GetComponent<WeaponCrossbowRecoil>();
            }
            recoil?.Play(direction, 1f);
        }

        private void RemoveAndReturnAttack(ActiveAttack attack)
        {
            if (attack == null) return;
            int index = activeAttacks.IndexOf(attack);
            if (index >= 0)
            {
                activeAttacks.RemoveAt(index);
            }
            ReturnAttackToPool(attack);
        }

        private void ReturnAttackToPool(ActiveAttack attack)
        {
            if (attack == null || attack.isPooled) return;
            attack.isPooled = true;
            attack.generation = 0;
            attack.damagedTargets.Clear();
            attackPool.Push(attack);
        }

        private void ClearActiveAttacks()
        {
            for (int i = activeAttacks.Count - 1; i >= 0; i--)
            {
                ReturnAttackToPool(activeAttacks[i]);
            }
            activeAttacks.Clear();
        }

        /// <summary>산군 차징·건틀릿 레이저와 같은 기준으로 카메라 경계까지의 거리를 구합니다.</summary>
        private static float GetCameraEdgeDistance(Vector2 origin, Vector2 direction)
        {
            const float fallback = 10f;
            Camera targetCamera = Camera.main;
            if (targetCamera == null || !targetCamera.orthographic) return fallback;

            Vector2 center = targetCamera.transform.position;
            float halfHeight = targetCamera.orthographicSize;
            float halfWidth = halfHeight * targetCamera.aspect;
            float distance = float.PositiveInfinity;
            if (Mathf.Abs(direction.x) > 0.0001f)
                distance = (center.x + Mathf.Sign(direction.x) * halfWidth - origin.x) / direction.x;
            if (Mathf.Abs(direction.y) > 0.0001f)
                distance = Mathf.Min(distance, (center.y + Mathf.Sign(direction.y) * halfHeight - origin.y) / direction.y);
            return distance > 0f && !float.IsInfinity(distance) ? distance : fallback;
        }
    }
}
