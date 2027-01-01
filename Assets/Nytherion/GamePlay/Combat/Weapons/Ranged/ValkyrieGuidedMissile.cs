using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 유도 미사일(DroneGuidedMissile) 유물이 발사하는 추적 미사일입니다.
    /// Transform을 회전시키지 않고 16방향 × 2불꽃 프레임(총 32칸) 스프라이트를 선택해 표시합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieGuidedMissile : MonoBehaviour
    {
        private const float LaunchDuration = 0.35f;
        private const float InitialSpeed = 3f;
        private const float MaxSpeed = 8f;
        private const float AccelerationDuration = 0.65f;
        private const float BaseTurnRateDegrees = 380f;
        private const float TurnRateGainPerSecond = 380f;
        private const float FlameFrameDuration = 0.05f;
        private const float SmokeTailOffset = 0.34f;
        private const float SmokeSpawnSpacing = 0.07f;
        private const float TargetHitDistance = 0.35f;
        private const float LastPosHitDistance = 0.25f;
        private const float NoTargetDetonateDelay = 0.4f;

        private static readonly Collider2D[] OverlapBuffer = new Collider2D[48];

        [Header("스프라이트 (16방향 × 2불꽃 프레임 = 32칸)")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] frames;

        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        private ObjectPoolManager returnPool;
        private string poolTag;
        private GameObject explosionVfxPrefab;
        private ValkyrieMissileSmokeHost smokeHost;
        private Sprite[] smokeFrames;
        private Func<Vector2, Transform> retargetProvider;
        private Action<ValkyrieGuidedMissile> onClosed;

        private float damage;
        private float explosionRadius = 0.6f;
        private float maxLifetime = 4f;

        private Transform currentTarget;
        private Vector2 lastKnownTargetPos;
        private bool hasLastKnownTargetPos;
        private Vector2 velocityDirection = Vector2.up;
        private float currentSpeed = InitialSpeed;
        private float age;
        private float noTargetElapsed;
        private float smokeDistanceAccum;
        private bool isActive;
        private bool isReturning;
        private bool hasExploded;

        public Transform CurrentTarget => currentTarget;
        public Vector2 VelocityDirection => velocityDirection;
        public float CurrentSpeed => currentSpeed;
        public float Age => age;
        public bool HasExploded => hasExploded;
        public int CurrentDirectionIndex { get; private set; }
        public int CurrentSpriteIndex { get; private set; }

        /// <summary>
        /// 진행 방향 벡터를 16방향 시트 인덱스(0=오른쪽, 시계 방향 22.5도씩, 4=아래, 8=왼쪽, 12=위)로 변환합니다.
        /// </summary>
        public static int ComputeDirectionIndex(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0.000001f) return 0;
            float angleDeg = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            return ComputeDirectionIndexFromAngle(angleDeg);
        }

        /// <summary>
        /// 유니티 각도(도, +X=0, 반시계 양수)를 16방향 시트 인덱스로 변환합니다: Round(-a / 22.5) mod 16.
        /// </summary>
        public static int ComputeDirectionIndexFromAngle(float angleDegrees)
        {
            int raw = Mathf.RoundToInt(-angleDegrees / 22.5f);
            int mod = raw % 16;
            return mod < 0 ? mod + 16 : mod;
        }

        public void ConfigureAndLaunch(
            ObjectPoolManager pool,
            string missilePoolTag,
            GameObject explosionPrefab,
            ValkyrieMissileSmokeHost sharedSmokeHost,
            Sprite[] sharedSmokeFrames,
            Vector3 launchPosition,
            float launchAngleDegrees,
            Transform initialTarget,
            float explosionDamage,
            float explodeRadius,
            float lifetime,
            int sortingLayerId,
            int sortingOrder,
            Func<Vector2, Transform> retargetCallback,
            Action<ValkyrieGuidedMissile> closedCallback)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

            returnPool = pool;
            poolTag = string.IsNullOrEmpty(missilePoolTag) ? gameObject.name.Replace("(Clone)", "").Trim() : missilePoolTag;
            explosionVfxPrefab = explosionPrefab;
            smokeHost = sharedSmokeHost;
            smokeFrames = sharedSmokeFrames;
            retargetProvider = retargetCallback;
            onClosed = closedCallback;

            damage = Mathf.Max(0f, explosionDamage);
            explosionRadius = Mathf.Max(0.1f, explodeRadius);
            maxLifetime = Mathf.Max(0.5f, lifetime);

            currentTarget = initialTarget;
            if (IsTargetValid(currentTarget))
            {
                lastKnownTargetPos = ResolveTargetPoint(currentTarget);
                hasLastKnownTargetPos = true;
            }
            else
            {
                currentTarget = null;
                lastKnownTargetPos = new Vector2(launchPosition.x, launchPosition.y + 3f);
                hasLastKnownTargetPos = false;
            }

            float rad = launchAngleDegrees * Mathf.Deg2Rad;
            velocityDirection = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
            currentSpeed = InitialSpeed;
            age = 0f;
            noTargetElapsed = 0f;
            smokeDistanceAccum = 0f;
            isActive = true;
            isReturning = false;
            hasExploded = false;
            damagedTargets.Clear();

            transform.position = new Vector3(launchPosition.x, launchPosition.y, 0f);
            // 미사일 Transform은 회전시키지 않습니다.
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                spriteRenderer.flipX = false;
                spriteRenderer.flipY = false;
                spriteRenderer.sortingLayerID = sortingLayerId;
                spriteRenderer.sortingOrder = sortingOrder;
            }

            ApplyDirectionSprite();
        }

        public void DespawnWithoutExplosion()
        {
            if (isReturning) return;
            CloseAndReturn();
        }

        public void Step(float deltaTime)
        {
            if (!isActive || isReturning || deltaTime <= 0f) return;

            age += deltaTime;
            float speedT = Mathf.Clamp01(age / AccelerationDuration);
            currentSpeed = Mathf.Lerp(InitialSpeed, MaxSpeed, speedT);

            // 상승 단계(0.35초) 이후부터 회전 한도 안에서 대상을 추적합니다.
            if (age >= LaunchDuration)
            {
                UpdateTargetAndSteer(deltaTime);
            }

            Vector2 pos = transform.position;
            float stepDist = currentSpeed * deltaTime;
            Vector2 nextPos = pos + velocityDirection * stepDist;
            transform.position = new Vector3(nextPos.x, nextPos.y, 0f);
            transform.rotation = Quaternion.identity;

            EmitSmokeTrail(pos, nextPos, stepDist);
            ApplyDirectionSprite();

            if (ShouldDetonate(nextPos))
            {
                Explode();
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            Step(Time.deltaTime);
        }

        private void UpdateTargetAndSteer(float deltaTime)
        {
            if (IsTargetValid(currentTarget))
            {
                lastKnownTargetPos = ResolveTargetPoint(currentTarget);
                hasLastKnownTargetPos = true;
                noTargetElapsed = 0f;
            }
            else
            {
                currentTarget = retargetProvider != null ? retargetProvider(transform.position) : null;
                if (IsTargetValid(currentTarget))
                {
                    lastKnownTargetPos = ResolveTargetPoint(currentTarget);
                    hasLastKnownTargetPos = true;
                    noTargetElapsed = 0f;
                }
                else
                {
                    currentTarget = null;
                    if (!hasLastKnownTargetPos)
                    {
                        noTargetElapsed += deltaTime;
                    }
                }
            }

            if (!hasLastKnownTargetPos) return;

            Vector2 toTarget = lastKnownTargetPos - (Vector2)transform.position;
            if (toTarget.sqrMagnitude <= 0.00001f) return;

            float homingElapsed = Mathf.Max(0f, age - LaunchDuration);
            float maxTurn = (BaseTurnRateDegrees + homingElapsed * TurnRateGainPerSecond) * deltaTime;

            float currentAngle = Mathf.Atan2(velocityDirection.y, velocityDirection.x) * Mathf.Rad2Deg;
            float desiredAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            float deltaAngle = Mathf.DeltaAngle(currentAngle, desiredAngle);
            float clampedDelta = Mathf.Clamp(deltaAngle, -maxTurn, maxTurn);
            float newAngleRad = (currentAngle + clampedDelta) * Mathf.Deg2Rad;
            velocityDirection = new Vector2(Mathf.Cos(newAngleRad), Mathf.Sin(newAngleRad)).normalized;
        }

        private bool ShouldDetonate(Vector2 currentPos)
        {
            if (age >= maxLifetime) return true;
            if (age < LaunchDuration) return false;

            if (currentTarget != null && IsTargetValid(currentTarget))
            {
                Vector2 targetPoint = ResolveTargetPoint(currentTarget);
                if (Vector2.Distance(currentPos, targetPoint) <= TargetHitDistance)
                {
                    return true;
                }

                // 대형 적의 콜라이더 표면에 닿아도 즉시 폭발합니다.
                EnemyBase enemy = currentTarget.GetComponentInParent<EnemyBase>();
                if (enemy != null && enemy.TryGetGroundHitBounds(out Bounds bounds))
                {
                    Vector2 closest = bounds.ClosestPoint(currentPos);
                    if (Vector2.Distance(currentPos, closest) <= TargetHitDistance * 0.7f)
                    {
                        return true;
                    }
                }
            }
            else if (hasLastKnownTargetPos && Vector2.Distance(currentPos, lastKnownTargetPos) <= LastPosHitDistance)
            {
                return true;
            }
            else if (!hasLastKnownTargetPos && noTargetElapsed + 0.0001f >= NoTargetDetonateDelay)
            {
                return true;
            }

            return false;
        }

        private void EmitSmokeTrail(Vector2 prevPos, Vector2 nextPos, float stepDist)
        {
            if (smokeHost == null || smokeFrames == null || smokeFrames.Length == 0 || stepDist <= 0.0001f) return;

            smokeDistanceAccum += stepDist;
            int layerId = spriteRenderer != null ? spriteRenderer.sortingLayerID : 0;
            int smokeOrder = spriteRenderer != null ? spriteRenderer.sortingOrder - 1 : 9;

            int safety = 0;
            while (smokeDistanceAccum >= SmokeSpawnSpacing && safety < 8)
            {
                smokeDistanceAccum -= SmokeSpawnSpacing;
                safety++;
                float backAlongStep = Mathf.Clamp01(smokeDistanceAccum / stepDist);
                Vector2 samplePos = Vector2.Lerp(nextPos, prevPos, backAlongStep);
                Vector2 tailPos = samplePos - velocityDirection * SmokeTailOffset;
                smokeHost.SpawnSmoke(new Vector3(tailPos.x, tailPos.y, 0f), smokeFrames, layerId, smokeOrder);
            }
        }

        private void ApplyDirectionSprite()
        {
            int dirIndex = ComputeDirectionIndex(velocityDirection);
            int flameFrame = Mathf.FloorToInt(age / FlameFrameDuration) & 1;
            int spriteIndex = dirIndex * 2 + flameFrame;

            CurrentDirectionIndex = dirIndex;
            CurrentSpriteIndex = spriteIndex;

            if (spriteRenderer == null || frames == null || frames.Length == 0) return;
            int safe = Mathf.Clamp(spriteIndex, 0, frames.Length - 1);
            if (frames[safe] != null) spriteRenderer.sprite = frames[safe];
        }

        private void Explode()
        {
            if (isReturning || hasExploded) return;
            hasExploded = true;

            damagedTargets.Clear();
            int hitCount = Physics2D.OverlapCircleNonAlloc(transform.position, explosionRadius, OverlapBuffer);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = OverlapBuffer[i];
                if (!TryResolveEnemy(hit, out IDamageable damageable, out EnemyBase enemy)) continue;
                if (!damagedTargets.Add(damageable)) continue;

                Vector2 hitPoint = hit.ClosestPoint(transform.position);
                if (enemy != null)
                {
                    // isChain=true로 전달해 폭발 피해가 연쇄 유물을 재발동하지 않게 합니다.
                    enemy.TakeDamage(damage, true, null, hitPoint);
                }
                else
                {
                    damageable.TakeDamage(damage);
                }
            }

            SpawnExplosionVfx();
            CloseAndReturn();
        }

        private void SpawnExplosionVfx()
        {
            if (explosionVfxPrefab == null) return;

            GameObject effectObj;
            if (returnPool != null)
            {
                effectObj = returnPool.SpawnFromPool(explosionVfxPrefab, transform.position, Quaternion.identity, 8);
            }
            else if (ObjectPoolManager.Instance != null)
            {
                effectObj = ObjectPoolManager.Instance.SpawnFromPool(explosionVfxPrefab, transform.position, Quaternion.identity, 8);
            }
            else
            {
                effectObj = Instantiate(explosionVfxPrefab, transform.position, Quaternion.identity);
            }

            if (effectObj != null)
            {
                effectObj.transform.localScale = Vector3.one;
                WeaponVFXHelper.ApplyHitEffectSorting(effectObj);
            }
        }

        private static bool IsTargetValid(Transform candidate)
        {
            if (candidate == null || !candidate.gameObject.activeInHierarchy) return false;
            EnemyBase enemy = candidate.GetComponentInParent<EnemyBase>();
            if (enemy != null && (enemy.isDead || !enemy.isActiveAndEnabled)) return false;
            return true;
        }

        private static Vector2 ResolveTargetPoint(Transform target)
        {
            if (target == null) return Vector2.zero;
            EnemyBase enemy = target.GetComponentInParent<EnemyBase>();
            if (enemy != null && enemy.TryGetGroundHitBounds(out Bounds bounds))
            {
                return bounds.center;
            }
            return target.position;
        }

        private static bool TryResolveEnemy(
            Collider2D hit,
            out IDamageable damageable,
            out EnemyBase enemyBase)
        {
            damageable = null;
            enemyBase = null;
            if (hit == null) return false;
            if (hit.CompareTag("Player") || hit.GetComponentInParent<Nytherion.GamePlay.Characters.Player.PlayerHealth>() != null)
            {
                return false;
            }

            if (!CollisionObject.IsEnemyCollider(hit)) return false;

            enemyBase = hit.GetComponentInParent<EnemyBase>();
            if (enemyBase != null)
            {
                if (enemyBase.isDead || !enemyBase.isActiveAndEnabled) return false;
                damageable = enemyBase;
                return true;
            }

            damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable is MonoBehaviour behaviour && behaviour.isActiveAndEnabled)
            {
                return true;
            }

            damageable = null;
            return false;
        }

        private void CloseAndReturn()
        {
            if (isReturning) return;
            isReturning = true;
            isActive = false;

            Action<ValkyrieGuidedMissile> callback = onClosed;
            onClosed = null;
            retargetProvider = null;
            currentTarget = null;
            callback?.Invoke(this);

            if (returnPool != null && !string.IsNullOrEmpty(poolTag))
            {
                returnPool.ReturnToPool(poolTag, gameObject);
            }
            else if (ObjectPoolManager.Instance != null && !string.IsNullOrEmpty(poolTag))
            {
                ObjectPoolManager.Instance.ReturnToPool(poolTag, gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            isActive = false;
            currentTarget = null;
        }
    }
}
