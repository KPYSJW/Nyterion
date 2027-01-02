using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>바닥 철문으로 등장해 표적을 유지하며 돌진하고, 적·벽 접촉 또는 수명 만료 시 한 번 폭발합니다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class PyroTankController : MonoBehaviour
    {
        public const int HatchSortingOrder = -2;

        [SerializeField] private SpriteRenderer tankRenderer;
        [SerializeField] private Animator tankAnimator;
        [SerializeField] private GameObject explosionVisual;
        [SerializeField] private Animator explosionAnimator;
        [SerializeField] private Transform jumpVisual;
        [SerializeField] private SpriteRenderer jumpRenderer;
        [SerializeField] private Animator jumpAnimator;

        private static readonly int IsMoving = Animator.StringToHash("IsMoving");
        private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
        private readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>(16);
        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
        private readonly List<IDamageable> damageTargets = new List<IDamageable>();
        private readonly List<PyroTankDetachedEffect> localDetachedEffects = new List<PyroTankDetachedEffect>();

        private Rigidbody2D body;
        private CircleCollider2D bodyCollider;
        internal SkillAudio Sounds { private get; set; }
        internal Func<string, PyroTankDetachedEffect> RentDetachedEffect { private get; set; }

        private PyroTankSkillData data;
        private Collider2D targetCollider;
        private Transform target;
        private Transform owner;
        private ContactFilter2D enemyFilter;
        private float expiresAt;
        private bool hasExploded;
        private bool isEmerging;
        private bool emergeEnteredIdle;
        private bool isCharging;
        private bool isFollowing;
        private float emergeStartedAt;
        private float effectSizeMultiplier = 1f;
        private float skillDamageMultiplier = 1f;
        private Vector3 baseScale;
        private bool hasBaseScale;
        private PyroTankDetachedEffect activeHatchEffect;
        private PyroTankDetachedEffect activeBurnoutEffect;

        public bool IsEmerging => isEmerging;
        public bool HasExploded => hasExploded;
        public PyroTankDetachedEffect ActiveHatchEffect => activeHatchEffect;
        public PyroTankDetachedEffect ActiveBurnoutEffect => activeBurnoutEffect;
        public SpriteRenderer TankRenderer => tankRenderer;
        public GameObject ExplosionVisual => explosionVisual;
        public Animator ExplosionAnimator => explosionAnimator;

        private float FloorOffset => data != null && data.floorLineOffset > 0f ? data.floorLineOffset : 0.21f;

        private void Awake()
        {
            CacheComponents();
        }

        private void CacheComponents()
        {
            // 비활성 프리팹은 Begin이 Awake보다 먼저 호출될 수 있습니다.
            if (!hasBaseScale)
            {
                baseScale = transform.localScale;
                hasBaseScale = true;
            }
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (bodyCollider == null) bodyCollider = GetComponent<CircleCollider2D>();
        }

        public void Begin(PyroTankSkillData skill, Vector3 position)
        {
            Begin(skill, position, Vector2.zero);
        }

        public void Begin(PyroTankSkillData skill, Vector3 position, Vector2 launchDirection,
            float sizeMultiplier = 1f, float damageMultiplier = 1f, Transform caster = null)
        {
            CacheComponents();
            effectSizeMultiplier = Mathf.Max(0.01f, sizeMultiplier);
            skillDamageMultiplier = Mathf.Max(0f, damageMultiplier);
            transform.localScale = baseScale * effectSizeMultiplier;
            data = skill;
            owner = caster;
            hasExploded = false;
            isEmerging = false;
            emergeEnteredIdle = false;
            isCharging = false;
            isFollowing = false;
            activeHatchEffect = null;
            activeBurnoutEffect = null;
            target = null;
            targetCollider = null;
            expiresAt = Time.time + Mathf.Max(0.01f, data.lifetime);
            body.simulated = false;
            body.velocity = Vector2.zero;
            transform.SetPositionAndRotation(position, Quaternion.identity);
            body.position = position;
            bodyCollider.radius = Mathf.Max(0.01f, data.collisionRadius);
            bodyCollider.offset = Vector2.zero;
            bodyCollider.enabled = true;
            tankRenderer.flipX = data.invertFacing;
            if (launchDirection.sqrMagnitude > 0.0001f)
            {
                SetFacing(launchDirection.x);
            }
            explosionVisual.SetActive(false);
            ResetJumpVisual();
            enemyFilter = new ContactFilter2D { useTriggers = true };
            enemyFilter.SetLayerMask(data.enemyLayers);
            gameObject.SetActive(true);
            body.simulated = true;

            bool hasEmergeAssets = (data.hatchFrames != null && data.hatchFrames.Length > 0) ||
                                   (data.riseFrames != null && data.riseFrames.Length > 0);
            if (data.emergeDuration > 0f && hasEmergeAssets)
            {
                isEmerging = true;
                emergeStartedAt = Time.time;
                tankAnimator.enabled = false;
                tankRenderer.enabled = false;
                SpawnHatchEffect(position);
            }
            else
            {
                tankRenderer.enabled = true;
                tankAnimator.enabled = true;
                tankAnimator.Rebind();
                tankAnimator.SetBool(IsMoving, false);
                tankAnimator.Play("Idle", 0, 0f);
            }
        }

        private void SpawnHatchEffect(Vector3 tankPosition)
        {
            if (data == null || data.hatchFrames == null || data.hatchFrames.Length == 0) return;
            PyroTankDetachedEffect fx = AcquireDetachedEffect("PyroTank_Hatch");
            if (fx == null) return;
            Vector3 floorPos = new Vector3(
                tankPosition.x,
                tankPosition.y - FloorOffset * effectSizeMultiplier,
                tankPosition.z);
            fx.Play(
                data.hatchFrames,
                data.hatchFramesPerSecond,
                floorPos,
                baseScale * effectSizeMultiplier,
                flipX: false,
                tankRenderer.sortingLayerID,
                HatchSortingOrder,
                tankRenderer.sharedMaterial);
            activeHatchEffect = fx;
        }

        private void SpawnBurnoutEffect()
        {
            if (data == null || data.burnoutFrames == null || data.burnoutFrames.Length == 0) return;
            PyroTankDetachedEffect fx = AcquireDetachedEffect("PyroTank_Burnout");
            if (fx == null) return;
            bool facingRight = data.invertFacing ? tankRenderer.flipX : !tankRenderer.flipX;
            float facingSign = facingRight ? 1f : -1f;
            Vector3 burnoutPos = new Vector3(
                body.position.x - facingSign * Mathf.Max(0f, data.burnoutBackOffset) * effectSizeMultiplier,
                body.position.y - FloorOffset * effectSizeMultiplier,
                transform.position.z);
            fx.Play(
                data.burnoutFrames,
                data.burnoutFramesPerSecond,
                burnoutPos,
                baseScale * effectSizeMultiplier,
                tankRenderer.flipX,
                tankRenderer.sortingLayerID,
                tankRenderer.sortingOrder - 1,
                tankRenderer.sharedMaterial);
            activeBurnoutEffect = fx;
        }

        private PyroTankDetachedEffect AcquireDetachedEffect(string effectName)
        {
            if (RentDetachedEffect != null)
            {
                return RentDetachedEffect(effectName);
            }

            PyroTankDetachedEffect reused = localDetachedEffects.Find(e => e != null && !e.gameObject.activeSelf);
            if (reused == null)
            {
                GameObject go = new GameObject(effectName);
                if (gameObject.scene.IsValid())
                {
                    SceneManager.MoveGameObjectToScene(go, gameObject.scene);
                }
                reused = go.AddComponent<PyroTankDetachedEffect>();
                localDetachedEffects.Add(reused);
            }
            return reused;
        }

        internal void CleanupLocalDetachedEffects(bool destroy)
        {
            for (int i = 0; i < localDetachedEffects.Count; i++)
            {
                PyroTankDetachedEffect fx = localDetachedEffects[i];
                if (fx == null) continue;
                if (destroy)
                {
                    Destroy(fx.gameObject);
                }
                else
                {
                    fx.StopAndDeactivate();
                }
            }
            if (destroy) localDetachedEffects.Clear();
        }

        public void AdvanceEmerge(float elapsed)
        {
            if (!isEmerging || data == null || hasExploded) return;

            float riseStart = Mathf.Max(0f, data.riseStartTime);
            float riseFps = Mathf.Max(1f, data.riseFramesPerSecond);
            int riseCount = data.riseFrames != null ? data.riseFrames.Length : 0;
            float riseEnd = riseStart + (riseCount > 0 ? riseCount / riseFps : 0f);
            float emergeEnd = Mathf.Max(riseEnd, data.emergeDuration);

            if (elapsed < riseStart)
            {
                tankRenderer.enabled = false;
                tankAnimator.enabled = false;
                return;
            }

            if (riseCount > 0 && elapsed < riseEnd)
            {
                tankAnimator.enabled = false;
                tankRenderer.enabled = true;
                int index = Mathf.Clamp(Mathf.FloorToInt((elapsed - riseStart) * riseFps + 0.0001f), 0, riseCount - 1);
                tankRenderer.sprite = data.riseFrames[index];
                return;
            }

            if (!emergeEnteredIdle)
            {
                emergeEnteredIdle = true;
                tankRenderer.enabled = true;
                tankAnimator.enabled = true;
                tankAnimator.Rebind();
                tankAnimator.SetBool(IsMoving, false);
                tankAnimator.Play("Idle", 0, 0f);
            }

            if (elapsed < emergeEnd)
            {
                return;
            }

            isEmerging = false;
            if (CheckDetonationOverlap())
            {
                Explode();
            }
        }

        private void Update()
        {
            if (data == null || hasExploded) return;
            if (Time.time >= expiresAt) { Explode(); return; }
            if (isEmerging)
            {
                AdvanceEmerge(Time.time - emergeStartedAt);
            }
        }

        private void FixedUpdate()
        {
            if (data == null || hasExploded) return;
            if (Time.time >= expiresAt)
            {
                Explode();
                return;
            }

            if (isEmerging)
            {
                body.velocity = Vector2.zero;
                AdvanceEmerge(Time.time - emergeStartedAt);
                return;
            }

            if (CheckDetonationOverlap())
            {
                Explode();
                return;
            }

            if (!IsValidTarget()) FindClosestEnemy();
            // 적이 없으면 일정 거리 이상 벌어졌을 때만 플레이어를 따라가고, 멈춤 거리 이내에서 정지합니다.
            if (target == null)
            {
                isCharging = false;
                if (owner != null && owner.gameObject.activeInHierarchy)
                {
                    float stopDistance = Mathf.Max(0f, data.followDistance);
                    float minStartDistance = Mathf.Max(stopDistance, Mathf.Max(0f, data.spawnForwardOffset) + 0.05f);
                    float startDistance = Mathf.Max(data.followStartDistance, minStartDistance);
                    float sqrDistanceToOwner = ((Vector2)owner.position - body.position).sqrMagnitude;

                    if (!isFollowing && sqrDistanceToOwner > startDistance * startDistance)
                    {
                        isFollowing = true;
                    }

                    if (isFollowing)
                    {
                        if (sqrDistanceToOwner <= stopDistance * stopDistance)
                        {
                            isFollowing = false;
                            StopMoving();
                        }
                        else
                        {
                            MoveTowards(owner.position, stopDistance);
                        }
                        return;
                    }
                }
                else
                {
                    isFollowing = false;
                }

                StopMoving();
                return;
            }

            isFollowing = false;
            // 정지 또는 추종 상태에서 돌진을 시작할 때만 표적 방향으로 회전한 뒤 연기를 한 번 냅니다.
            if (!isCharging)
            {
                SetFacing(target.position.x - body.position.x);
                SpawnBurnoutEffect();
                isCharging = true;
            }

            MoveTowards(target.position, 0f);
        }

        private bool CheckDetonationOverlap()
        {
            ContactFilter2D contactFilter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            bodyCollider.OverlapCollider(contactFilter, overlaps);
            foreach (Collider2D hit in overlaps)
            {
                if (IsDetonationContact(hit)) return true;
            }
            return false;
        }

        private void StopMoving()
        {
            body.velocity = Vector2.zero;
            tankAnimator.SetBool(IsMoving, false);
        }

        private void MoveTowards(Vector2 destination, float stoppingDistance)
        {
            Vector2 offset = destination - body.position;
            float remainingDistance = Mathf.Max(0f, offset.magnitude - stoppingDistance);
            if (remainingDistance <= 0f)
            {
                StopMoving();
                return;
            }
            Vector2 direction = offset.normalized;
            float distance = Mathf.Min(remainingDistance, Mathf.Max(0.01f, data.moveSpeed) * Time.fixedDeltaTime);
            if (TryExplodeAlongPath(direction, distance)) return;

            body.velocity = direction * (distance / Time.fixedDeltaTime);
            tankAnimator.SetBool(IsMoving, distance > 0f);
            SetFacing(direction.x);
        }

        private bool TryExplodeAlongPath(Vector2 direction, float distance)
        {
            ContactFilter2D contactFilter = new ContactFilter2D { useTriggers = true };
            castHits.Clear();
            body.Cast(direction, contactFilter, castHits, distance);
            RaycastHit2D nearestHit = default;
            float nearestDistance = Mathf.Infinity;
            foreach (RaycastHit2D hit in castHits)
            {
                if (hit.distance >= nearestDistance || !IsDetonationContact(hit.collider)) continue;
                nearestHit = hit;
                nearestDistance = hit.distance;
            }
            if (nearestHit.collider != null)
            {
                body.position += direction * Mathf.Max(0f, nearestDistance - 0.001f);
                Explode();
                return true;
            }
            return false;
        }

        private void SetFacing(float horizontalDirection)
        {
            if (Mathf.Abs(horizontalDirection) > 0.01f)
                tankRenderer.flipX = data.invertFacing ? horizontalDirection > 0f : horizontalDirection < 0f;
        }

        private void ResetJumpVisual()
        {
            if (jumpVisual == null) return;
            jumpVisual.localPosition = Vector3.zero;
            jumpVisual.gameObject.SetActive(false);
        }

        private bool IsValidTarget()
        {
            return target != null && TryResolveEnemy(targetCollider, out _, out Transform currentTarget) &&
                   currentTarget == target &&
                   ((Vector2)target.position - body.position).sqrMagnitude <= data.range * data.range;
        }

        private void FindClosestEnemy()
        {
            target = null;
            targetCollider = null;
            overlaps.Clear();
            Physics2D.OverlapCircle(body.position, Mathf.Max(0f, data.range), enemyFilter, overlaps);
            float closestDistance = Mathf.Max(0f, data.range) * Mathf.Max(0f, data.range);
            foreach (Collider2D hit in overlaps)
            {
                if (!TryResolveEnemy(hit, out _, out Transform candidate)) continue;
                float distance = ((Vector2)candidate.position - body.position).sqrMagnitude;
                if (distance > closestDistance) continue;
                closestDistance = distance;
                target = candidate;
                targetCollider = hit;
            }
        }

        private bool TryResolveEnemy(Collider2D hit, out IDamageable damageable, out Transform enemyTransform)
        {
            damageable = hit != null ? hit.GetComponentInParent<IDamageable>() : null;
            enemyTransform = null;
            if (!(damageable is MonoBehaviour behaviour) || !behaviour.isActiveAndEnabled ||
                !hit.enabled || (hit.isTrigger && hit.transform != behaviour.transform) ||
                (behaviour is EnemyBase enemy && enemy.isDead) ||
                ((data.enemyLayers.value & (1 << hit.gameObject.layer)) == 0) ||
                (!hit.CompareTag("Enemy") && !behaviour.CompareTag("Enemy"))) return false;
            enemyTransform = behaviour.transform;
            return true;
        }

        private bool IsDetonationContact(Collider2D other)
        {
            if (other == null || !other.enabled || other.transform.IsChildOf(transform)) return false;
            if (TryResolveEnemy(other, out _, out _)) return true;
            // 감지용 트리거, 바닥, 플레이어는 벽으로 취급하지 않습니다.
            if (other.isTrigger) return false;
            if ((data.obstacleLayers.value & (1 << other.gameObject.layer)) != 0) return true;
            for (Transform parent = other.transform; parent != null; parent = parent.parent)
                if (parent.CompareTag("Wall")) return true;
            return false;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (data != null && !hasExploded && !isEmerging && IsDetonationContact(other)) Explode();
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (data != null && !hasExploded && !isEmerging && IsDetonationContact(other)) Explode();
        }

        public void Explode()
        {
            if (hasExploded || data == null) return;
            hasExploded = true;
            isEmerging = false;
            if (Sounds != null) Sounds.PlayImpact();
            ResetJumpVisual();
            body.velocity = Vector2.zero;
            // 폭발 피벗이 바닥선에 있으므로 전차 기준점에서 바닥선 오프셋(배율 반영)만큼 내려 맞춥니다.
            transform.position = new Vector3(body.position.x, body.position.y - FloorOffset * effectSizeMultiplier, transform.position.z);
            bodyCollider.enabled = false;
            body.simulated = false;
            tankAnimator.enabled = false;
            tankRenderer.enabled = false;
            target = null;
            targetCollider = null;
            explosionVisual.SetActive(true);
            explosionAnimator.Rebind();
            explosionAnimator.Play("Explosion", 0, 0f);

            overlaps.Clear();
            damagedTargets.Clear();
            damageTargets.Clear();
            Physics2D.OverlapCircle(body.position, Mathf.Max(0.01f, data.explosionRadius) * effectSizeMultiplier, enemyFilter, overlaps);
            foreach (Collider2D hit in overlaps)
                if (TryResolveEnemy(hit, out IDamageable damageable, out _) && damagedTargets.Add(damageable))
                    damageTargets.Add(damageable);
            foreach (IDamageable damageable in damageTargets)
                if (damageable is MonoBehaviour behaviour && behaviour.isActiveAndEnabled)
                    damageable.TakeDamage(Mathf.Max(0f, data.damage) * skillDamageMultiplier);
        }

        public void OnExplosionEnd()
        {
            if (explosionVisual != null) explosionVisual.SetActive(false);
            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            isEmerging = false;
            emergeEnteredIdle = false;
            isCharging = false;
            isFollowing = false;
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.simulated = false;
            }
            if (explosionVisual != null) explosionVisual.SetActive(false);
            ResetJumpVisual();
            data = null;
            owner = null;
            target = null;
            targetCollider = null;
            overlaps.Clear();
            castHits.Clear();
            damagedTargets.Clear();
            damageTargets.Clear();
        }

        private void OnDestroy()
        {
            CleanupLocalDetachedEffects(destroy: true);
        }
    }
}
