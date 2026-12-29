using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    public enum RideDroneBombBotState
    {
        Inactive = 0,
        Fall = 1,
        Land = 2,
        Idle = 3,
        FollowPlayer = 4,
        ChaseEnemy = 5,
        Arm = 6,
        Exploded = 7
    }

    /// <summary>
    /// 폭탄 투하기(DroneBombBay) 유물이 투하하는 폭탄 로봇입니다.
    /// SPEC_RideDrone_02_BombBot.md의 상태 전이(투하→착지→[대기/따라가기/적 추적]→점화→폭발)를 따릅니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RideDroneBombBot : MonoBehaviour
    {
        private const int FallStartFrame = 0;
        private const int FallFrameCount = 2;
        private const int LandStartFrame = 2;
        private const int LandFrameCount = 3;
        private const int WalkStartFrame = 5;
        private const int WalkFrameCount = 8;
        private const int ArmStartFrame = 13;
        private const int ArmFrameCount = 8;
        private const int IdleStartFrame = 21;
        private const int IdleFrameCount = 8;

        private static readonly Collider2D[] OverlapBuffer = new Collider2D[48];
        private static readonly List<RideDroneBombBot> ActiveBots = new List<RideDroneBombBot>(8);

        [Header("스프라이트 (29프레임: Fall 0-1, Land 2-4, Walk 5-12, Arm 13-20, Idle 21-28)")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] frames;

        [Header("프레임 시간(초)")]
        [SerializeField, Min(0.01f)] private float fallFrameDuration = 0.07f;
        [SerializeField, Min(0.01f)] private float landFrameDuration = 0.06f;
        [SerializeField, Min(0.01f)] private float walkFrameDuration = 0.07f;
        [SerializeField, Min(0.01f)] private float armFrameDuration = 0.07f;
        [SerializeField, Min(0.01f)] private float idleFrameDuration = 0.13f;

        [Header("이동 및 분리")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.6f;
        [SerializeField, Min(0.05f)] private float detonationTriggerDistance = 0.6f;
        [SerializeField, Min(0.1f)] private float separationRadius = 0.55f;
        [SerializeField, Min(0f)] private float separationWeight = 1.5f;
        [SerializeField, Min(0.1f)] private float obstacleCheckRadius = 0.18f;
        [SerializeField, Min(0.2f)] private float stuckDurationThreshold = 1.4f;
        [SerializeField, Min(0.01f)] private float stuckProgressThreshold = 0.15f;

        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        private Transform ownerTransform;
        private SpriteRenderer ownerRenderer;
        private ObjectPoolManager returnPool;
        private string poolTag;
        private GameObject explosionVfxPrefab;
        private Action<RideDroneBombBot> onClosed;

        private float damage;
        private float lifetime = 12f;
        private float searchRadius = 5f;
        private float leashRadius = 7f;
        private float followStartDistance = 1.6f;
        private float followStopDistance = 0.9f;
        private float explosionRadius = 1.2f;
        private float armDuration = 0.55f;

        private RideDroneBombBotState state = RideDroneBombBotState.Inactive;
        private float stateElapsed;
        private float age;
        private Vector3 fallStartPos;
        private Vector3 fallEndPos;
        private Transform currentTarget;
        private float stuckTimer;
        private Vector3 stuckAnchorPos;
        private bool isReturning;

        public RideDroneBombBotState State => state;
        public Transform CurrentTarget => currentTarget;
        public bool HasExploded => state == RideDroneBombBotState.Exploded;
        public int CurrentFrameIndex { get; private set; }
        public float ExplosionRadius => explosionRadius;

        public void ConfigureAndLaunch(
            Transform owner,
            SpriteRenderer ownerSprite,
            ObjectPoolManager pool,
            string botPoolTag,
            GameObject explosionPrefab,
            Vector3 dropStartPosition,
            Vector3 dropLandingPosition,
            float explosionDamage,
            float botLifetime,
            float enemySearchRadius,
            float chaseLeashRadius,
            float followStartDist,
            float followStopDist,
            float explodeRadius,
            float armSeconds,
            Action<RideDroneBombBot> closedCallback)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

            ownerTransform = owner;
            ownerRenderer = ownerSprite;
            returnPool = pool;
            poolTag = string.IsNullOrEmpty(botPoolTag) ? gameObject.name.Replace("(Clone)", "").Trim() : botPoolTag;
            explosionVfxPrefab = explosionPrefab;
            onClosed = closedCallback;

            damage = Mathf.Max(0f, explosionDamage);
            lifetime = Mathf.Max(0.5f, botLifetime);
            searchRadius = Mathf.Max(0.5f, enemySearchRadius);
            leashRadius = Mathf.Max(searchRadius, chaseLeashRadius);
            followStartDistance = Mathf.Max(0.2f, followStartDist);
            followStopDistance = Mathf.Clamp(followStopDist, 0.1f, followStartDistance);
            explosionRadius = Mathf.Max(0.1f, explodeRadius);
            armDuration = Mathf.Max(0.05f, armSeconds);

            fallStartPos = new Vector3(dropStartPosition.x, dropStartPosition.y, 0f);
            fallEndPos = new Vector3(dropLandingPosition.x, dropLandingPosition.y, 0f);
            transform.position = fallStartPos;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            currentTarget = null;
            age = 0f;
            stateElapsed = 0f;
            stuckTimer = 0f;
            stuckAnchorPos = fallEndPos;
            isReturning = false;
            damagedTargets.Clear();

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                spriteRenderer.flipX = false;
                if (ownerRenderer != null)
                {
                    spriteRenderer.sortingLayerID = ownerRenderer.sortingLayerID;
                    spriteRenderer.sortingOrder = ownerRenderer.sortingOrder;
                }
            }

            if (!ActiveBots.Contains(this)) ActiveBots.Add(this);
            EnterState(RideDroneBombBotState.Fall);
        }

        public void DespawnWithoutExplosion()
        {
            if (isReturning) return;
            CloseAndReturn();
        }

        public void Step(float deltaTime)
        {
            if (isReturning || state == RideDroneBombBotState.Inactive || state == RideDroneBombBotState.Exploded)
            {
                return;
            }

            if (ownerTransform == null || !ownerTransform.gameObject.activeInHierarchy)
            {
                DespawnWithoutExplosion();
                return;
            }

            if (deltaTime <= 0f) return;

            age += deltaTime;
            stateElapsed += deltaTime;

            if (spriteRenderer != null && ownerRenderer != null)
            {
                spriteRenderer.sortingLayerID = ownerRenderer.sortingLayerID;
                spriteRenderer.sortingOrder = ownerRenderer.sortingOrder;
            }

            switch (state)
            {
                case RideDroneBombBotState.Fall:
                    UpdateFall();
                    break;
                case RideDroneBombBotState.Land:
                    UpdateLand();
                    break;
                case RideDroneBombBotState.Idle:
                    UpdateIdle(deltaTime);
                    break;
                case RideDroneBombBotState.FollowPlayer:
                    UpdateFollowPlayer(deltaTime);
                    break;
                case RideDroneBombBotState.ChaseEnemy:
                    UpdateChaseEnemy(deltaTime);
                    break;
                case RideDroneBombBotState.Arm:
                    UpdateArm();
                    break;
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            Step(Time.deltaTime);
        }

        private void UpdateFall()
        {
            float duration = FallFrameCount * fallFrameDuration;
            float t = Mathf.Clamp01(stateElapsed / Mathf.Max(0.01f, duration));
            transform.position = Vector3.Lerp(fallStartPos, fallEndPos, t);

            int frameOffset = Mathf.Min(FallFrameCount - 1, Mathf.FloorToInt(stateElapsed / fallFrameDuration));
            ApplyFrame(FallStartFrame + frameOffset);

            if (stateElapsed >= duration)
            {
                transform.position = fallEndPos;
                EnterState(RideDroneBombBotState.Land);
            }
        }

        private void UpdateLand()
        {
            float duration = LandFrameCount * landFrameDuration;
            int frameOffset = Mathf.Min(LandFrameCount - 1, Mathf.FloorToInt(stateElapsed / landFrameDuration));
            ApplyFrame(LandStartFrame + frameOffset);

            if (stateElapsed >= duration)
            {
                stuckAnchorPos = transform.position;
                stuckTimer = 0f;
                EnterState(RideDroneBombBotState.Idle);
            }
        }

        private void UpdateIdle(float deltaTime)
        {
            if (age >= lifetime)
            {
                EnterState(RideDroneBombBotState.Arm);
                return;
            }

            Transform enemy = FindEnemyAroundPlayer();
            if (enemy != null)
            {
                currentTarget = enemy;
                EnterState(RideDroneBombBotState.ChaseEnemy);
                return;
            }

            float distToPlayer = Vector2.Distance(transform.position, ownerTransform.position);
            if (distToPlayer > followStartDistance)
            {
                EnterState(RideDroneBombBotState.FollowPlayer);
                return;
            }

            ApplySeparationOnly(deltaTime);
            int frameOffset = Mathf.FloorToInt(stateElapsed / idleFrameDuration) % IdleFrameCount;
            ApplyFrame(IdleStartFrame + frameOffset);
        }

        private void UpdateFollowPlayer(float deltaTime)
        {
            if (age >= lifetime)
            {
                EnterState(RideDroneBombBotState.Arm);
                return;
            }

            Transform enemy = FindEnemyAroundPlayer();
            if (enemy != null)
            {
                currentTarget = enemy;
                EnterState(RideDroneBombBotState.ChaseEnemy);
                return;
            }

            float distToPlayer = Vector2.Distance(transform.position, ownerTransform.position);
            if (distToPlayer <= followStopDistance)
            {
                EnterState(RideDroneBombBotState.Idle);
                return;
            }

            MoveToward(ownerTransform.position, deltaTime);
            CheckStuckAndRelocate(deltaTime);

            int frameOffset = Mathf.FloorToInt(stateElapsed / walkFrameDuration) % WalkFrameCount;
            ApplyFrame(WalkStartFrame + frameOffset);
        }

        private void UpdateChaseEnemy(float deltaTime)
        {
            if (age >= lifetime)
            {
                EnterState(RideDroneBombBotState.Arm);
                return;
            }

            if (!IsTargetValidForChase(currentTarget))
            {
                currentTarget = FindEnemyAroundPlayer();
                if (currentTarget == null)
                {
                    float distToPlayer = Vector2.Distance(transform.position, ownerTransform.position);
                    EnterState(distToPlayer > followStartDistance
                        ? RideDroneBombBotState.FollowPlayer
                        : RideDroneBombBotState.Idle);
                    return;
                }
            }

            Vector2 targetPoint = ResolveTargetPoint(currentTarget);
            float distToTarget = Vector2.Distance(transform.position, targetPoint);
            if (distToTarget <= detonationTriggerDistance)
            {
                EnterState(RideDroneBombBotState.Arm);
                return;
            }

            MoveToward(targetPoint, deltaTime);
            CheckStuckAndRelocate(deltaTime);

            int frameOffset = Mathf.FloorToInt(stateElapsed / walkFrameDuration) % WalkFrameCount;
            ApplyFrame(WalkStartFrame + frameOffset);
        }

        private void UpdateArm()
        {
            int frameOffset = Mathf.Min(ArmFrameCount - 1, Mathf.FloorToInt(stateElapsed / armFrameDuration));
            ApplyFrame(ArmStartFrame + frameOffset);

            if (stateElapsed >= armDuration)
            {
                Explode();
            }
        }

        private void Explode()
        {
            if (isReturning || state == RideDroneBombBotState.Exploded) return;
            state = RideDroneBombBotState.Exploded;

            damagedTargets.Clear();
            int hitCount = Physics2D.OverlapCircleNonAlloc(transform.position, explosionRadius, OverlapBuffer);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = OverlapBuffer[i];
                if (!TryResolveEnemy(hit, out IDamageable damageable, out EnemyBase enemy, out _)) continue;
                if (!damagedTargets.Add(damageable)) continue;

                Vector2 hitPoint = hit.ClosestPoint(transform.position);
                if (enemy != null)
                {
                    // isChain=true로 전달해 폭발 피해가 레이저나 연쇄 유물을 재발동하지 않게 합니다.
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
                effectObj = returnPool.SpawnFromPool(explosionVfxPrefab, transform.position, Quaternion.identity, 4);
            }
            else if (ObjectPoolManager.Instance != null)
            {
                effectObj = ObjectPoolManager.Instance.SpawnFromPool(explosionVfxPrefab, transform.position, Quaternion.identity, 4);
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

        private void MoveToward(Vector2 destination, float deltaTime)
        {
            Vector2 currentPos = transform.position;
            Vector2 toDest = destination - currentPos;
            Vector2 desiredDir = toDest.sqrMagnitude > 0.0001f ? toDest.normalized : Vector2.zero;
            Vector2 separation = ComputeSeparationVector();
            Vector2 combined = desiredDir + separation * separationWeight;
            if (combined.sqrMagnitude > 1f) combined.Normalize();

            Vector2 step = combined * (moveSpeed * deltaTime);
            Vector2 nextPos = ResolveObstacleSlide(currentPos, step);
            transform.position = new Vector3(nextPos.x, nextPos.y, 0f);

            if (spriteRenderer != null && Mathf.Abs(combined.x) > 0.05f)
            {
                spriteRenderer.flipX = combined.x < 0f;
            }
        }

        private void ApplySeparationOnly(float deltaTime)
        {
            Vector2 separation = ComputeSeparationVector();
            if (separation.sqrMagnitude <= 0.0001f) return;

            Vector2 currentPos = transform.position;
            Vector2 step = separation * (moveSpeed * 0.5f * deltaTime);
            Vector2 nextPos = ResolveObstacleSlide(currentPos, step);
            transform.position = new Vector3(nextPos.x, nextPos.y, 0f);
        }

        private Vector2 ComputeSeparationVector()
        {
            Vector2 push = Vector2.zero;
            Vector2 myPos = transform.position;
            float radiusSqr = separationRadius * separationRadius;

            for (int i = 0; i < ActiveBots.Count; i++)
            {
                RideDroneBombBot other = ActiveBots[i];
                if (other == null || other == this || !other.isActiveAndEnabled) continue;
                Vector2 delta = myPos - (Vector2)other.transform.position;
                float distSqr = delta.sqrMagnitude;
                if (distSqr >= radiusSqr) continue;

                if (distSqr < 0.0001f)
                {
                    float angle = (GetInstanceID() & 7) * (Mathf.PI * 0.25f);
                    push += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                }
                else
                {
                    float dist = Mathf.Sqrt(distSqr);
                    push += (delta / dist) * (1f - dist / separationRadius);
                }
            }

            return push;
        }

        private Vector2 ResolveObstacleSlide(Vector2 from, Vector2 delta)
        {
            float distance = delta.magnitude;
            if (distance <= 0.0001f) return from;

            int obstacleMask = CollisionObject.ObstacleMask;
            if (obstacleMask == 0) return from + delta;

            RaycastHit2D hit = Physics2D.CircleCast(from, obstacleCheckRadius, delta / distance, distance, obstacleMask);
            if (hit.collider == null || hit.collider.isTrigger)
            {
                return from + delta;
            }

            // 막히면 X/Y 축으로 분리 슬라이드 시도
            Vector2 tryX = new Vector2(delta.x, 0f);
            if (Mathf.Abs(tryX.x) > 0.0001f)
            {
                RaycastHit2D hitX = Physics2D.CircleCast(from, obstacleCheckRadius, tryX.normalized, Mathf.Abs(tryX.x), obstacleMask);
                if (hitX.collider == null || hitX.collider.isTrigger) return from + tryX;
            }

            Vector2 tryY = new Vector2(0f, delta.y);
            if (Mathf.Abs(tryY.y) > 0.0001f)
            {
                RaycastHit2D hitY = Physics2D.CircleCast(from, obstacleCheckRadius, tryY.normalized, Mathf.Abs(tryY.y), obstacleMask);
                if (hitY.collider == null || hitY.collider.isTrigger) return from + tryY;
            }

            return from;
        }

        private void CheckStuckAndRelocate(float deltaTime)
        {
            if (Vector2.Distance(transform.position, stuckAnchorPos) >= stuckProgressThreshold)
            {
                stuckAnchorPos = transform.position;
                stuckTimer = 0f;
                return;
            }

            stuckTimer += deltaTime;
            if (stuckTimer >= stuckDurationThreshold && ownerTransform != null)
            {
                Vector3 relocate = ownerTransform.position + new Vector3(0f, -0.35f, 0f);
                transform.position = new Vector3(relocate.x, relocate.y, 0f);
                stuckAnchorPos = transform.position;
                stuckTimer = 0f;
            }
        }

        private Transform FindEnemyAroundPlayer()
        {
            if (ownerTransform == null) return null;

            int hitCount = Physics2D.OverlapCircleNonAlloc(ownerTransform.position, searchRadius, OverlapBuffer);
            Transform closestToBot = null;
            float closestDistSqr = Mathf.Infinity;
            Vector2 botPos = transform.position;

            for (int i = 0; i < hitCount; i++)
            {
                if (!TryResolveEnemy(OverlapBuffer[i], out _, out _, out Transform enemyTransform)) continue;

                float distSqr = ((Vector2)enemyTransform.position - botPos).sqrMagnitude;
                if (distSqr < closestDistSqr)
                {
                    closestDistSqr = distSqr;
                    closestToBot = enemyTransform;
                }
            }

            return closestToBot;
        }

        private bool IsTargetValidForChase(Transform candidate)
        {
            if (candidate == null || !candidate.gameObject.activeInHierarchy || ownerTransform == null)
            {
                return false;
            }

            EnemyBase enemy = candidate.GetComponentInParent<EnemyBase>();
            if (enemy != null && (enemy.isDead || !enemy.isActiveAndEnabled))
            {
                return false;
            }

            float distFromPlayer = Vector2.Distance(candidate.position, ownerTransform.position);
            return distFromPlayer <= leashRadius;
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
            out EnemyBase enemyBase,
            out Transform enemyTransform)
        {
            damageable = null;
            enemyBase = null;
            enemyTransform = null;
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
                enemyTransform = enemyBase.transform;
                return true;
            }

            damageable = hit.GetComponentInParent<IDamageable>();
            if (damageable is MonoBehaviour behaviour && behaviour.isActiveAndEnabled)
            {
                enemyTransform = behaviour.transform;
                return true;
            }

            damageable = null;
            return false;
        }

        private void EnterState(RideDroneBombBotState nextState)
        {
            state = nextState;
            stateElapsed = 0f;
            switch (nextState)
            {
                case RideDroneBombBotState.Fall:
                    ApplyFrame(FallStartFrame);
                    break;
                case RideDroneBombBotState.Land:
                    ApplyFrame(LandStartFrame);
                    break;
                case RideDroneBombBotState.Idle:
                    ApplyFrame(IdleStartFrame);
                    break;
                case RideDroneBombBotState.FollowPlayer:
                case RideDroneBombBotState.ChaseEnemy:
                    stuckAnchorPos = transform.position;
                    stuckTimer = 0f;
                    ApplyFrame(WalkStartFrame);
                    break;
                case RideDroneBombBotState.Arm:
                    ApplyFrame(ArmStartFrame);
                    break;
            }
        }

        private void ApplyFrame(int index)
        {
            CurrentFrameIndex = index;
            if (spriteRenderer == null || frames == null || frames.Length == 0) return;
            int safe = Mathf.Clamp(index, 0, frames.Length - 1);
            if (frames[safe] != null) spriteRenderer.sprite = frames[safe];
        }

        private void CloseAndReturn()
        {
            if (isReturning) return;
            isReturning = true;
            ActiveBots.Remove(this);

            Action<RideDroneBombBot> callback = onClosed;
            onClosed = null;
            ownerTransform = null;
            ownerRenderer = null;
            currentTarget = null;
            state = RideDroneBombBotState.Inactive;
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
            ActiveBots.Remove(this);
            state = RideDroneBombBotState.Inactive;
            currentTarget = null;
        }
    }
}
