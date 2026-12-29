using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;
using System.Collections;
using Nytherion.Data.ScriptableObjects.Enemy;

namespace Nytherion.GamePlay.Combat.Behaviors
{
    public class RangedAttackBehavior : MonoBehaviour, IAttackBehavior
    {
        [Header("Attack Settings")]
        [SerializeField] private float attackRange = 5f;
        [SerializeField] private float attackCoolDown = 2f;
        [SerializeField] private float fallbackDamage = 8f;

        [Header("Projectile Visual")]
        [SerializeField] private bool useProjectileVisual = true;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField, Min(0f)] private float projectileSpeed = 8f;
        [SerializeField] private float projectileRotationOffsetDegrees;
        [SerializeField] public Transform firePoint;
        [SerializeField] public Transform player=null;

        private float lastAttackTime = -999f;
        private EnemyBase enemyBase;
        private Coroutine burstRoutine;
        private Vector3 lockedTargetPosition;
        private bool burstEventConsumed;
        public bool IsBurstActive => burstRoutine != null;

        public float AttackCoolDown => Mathf.Clamp01((Time.time - lastAttackTime) / attackCoolDown);

        private void Awake()
        {
            enemyBase = GetComponent<EnemyBase>();
        }

        public bool IsInAttackRange(Transform target)
        {
            if (target == null) return false;
            return (transform.position - target.position).sqrMagnitude <= attackRange * attackRange;
        }

        public bool TryAttack(Transform target)
        {
            if (target == null) return false;
            player=target;

            bool canAttack = Time.time - lastAttackTime >= attackCoolDown && IsInAttackRange(target);
            if (!canAttack) return false;

            lastAttackTime = Time.time;
            lockedTargetPosition = target.position;
            burstEventConsumed = false;
            //ApplyDamage(target);
            //SpawnProjectileVisual(target);

            return true;
        }

        private void ApplyDamage(Transform target)
        {
            float damage = GetDamageValue();

            if (target.TryGetComponent<IDamageable>(out var damageable))
            {
                damageable.TakeDamage(damage);
                return;
            }

            if (target.TryGetComponent<PlayerHealth>(out var playerHealth))
            {
                Collider2D targetCollider = target.GetComponent<Collider2D>();
                Vector2 hitPoint = targetCollider != null
                    ? targetCollider.ClosestPoint(transform.position)
                    : (Vector2)target.position;
                playerHealth.TakeDamage(damage, hitPoint);
            }
        }

        public void SpawnProjectileVisual()
        {
            if (!useProjectileVisual) return;
            if (projectilePrefab == null || firePoint == null) return;
            EnemyAIController controller = GetComponent<EnemyAIController>();
            if (controller != null) player = controller.CurrentTarget;
            if (player == null) return;
            bool burst = enemyBase != null && (enemyBase.HasElitePattern(EliteAttackPattern.Police) ||
                enemyBase.HasElitePattern(EliteAttackPattern.Shooter));
            if (burst)
            {
                if (burstEventConsumed) return;
                burstEventConsumed = true;
                Vector2 aim = (lockedTargetPosition - firePoint.position).normalized;
                if (enemyBase.EliteAttackCount <= 1) FireVolley(aim, lockedTargetPosition);
                else burstRoutine = StartCoroutine(FireBurst(aim));
                return;
            }
            FireVolley((player.position - firePoint.position).normalized, player.position);
        }

        private IEnumerator FireBurst(Vector2 direction)
        {
            int count = Mathf.Max(1, enemyBase.EliteAttackCount);
            for (int i = 0; i < count; i++)
            {
                if (i > 0) yield return new WaitForSeconds(Mathf.Max(0.05f, enemyBase.EliteSettings.attackInterval));
                if (enemyBase.isDead || !isActiveAndEnabled) break;
                FireVolley(direction, lockedTargetPosition);
            }
            burstRoutine = null;
        }

        private void FireVolley(Vector2 direction, Vector3 target)
        {
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;
            bool fan = enemyBase != null && (enemyBase.HasElitePattern(EliteAttackPattern.Police) ||
                enemyBase.HasElitePattern(EliteAttackPattern.Shooter) || enemyBase.HasElitePattern(EliteAttackPattern.RangedBat));
            bool mushroom = enemyBase != null && enemyBase.HasElitePattern(EliteAttackPattern.Mushroom);
            int count = fan || mushroom ? Mathf.Max(1, enemyBase.EliteProjectileCount) : 1;
            for (int i = 0; i < count; i++)
            {
                float fraction = count > 1 ? (float)i / (count - 1) - 0.5f : 0f;
                Vector2 shotDirection = direction;
                Vector3 shotTarget = target;
                if (fan)
                    shotDirection = Quaternion.Euler(0, 0, fraction * enemyBase.EliteSettings.spreadAngle) * direction;
                if (mushroom)
                {
                    Vector3 side = new Vector3(-direction.y, direction.x);
                    shotTarget += side * (fraction * 2f * enemyBase.EliteSettings.rangeMultiplier);
                    shotDirection = (shotTarget - firePoint.position).normalized;
                }
                SpawnProjectile(shotDirection, shotTarget);
            }
        }

        private void SpawnProjectile(Vector2 direction, Vector3 target)
        {
            GameObject projectile = Instantiate(projectilePrefab, firePoint.position, Quaternion.identity);
            float damage = GetDamageValue();
            if (projectile.TryGetComponent<MushroomEnemyProjectile>(out var mushroomProjectile))
            {
                mushroomProjectile.Initialize(damage, target);
            }
            else if (projectile.TryGetComponent<EnemyProjectiles>(out var enemyProjectile))
            {
                enemyProjectile.Initialize(damage);
            }
            if (projectile.TryGetComponent<Rigidbody2D>(out var rb))
            {
                rb.velocity = direction * projectileSpeed;
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                projectile.transform.rotation = Quaternion.AngleAxis(
                    angle + projectileRotationOffsetDegrees,
                    Vector3.forward);
            }
        }

        private float GetDamageValue()
        {
            float dmg = fallbackDamage;
            if (enemyBase != null && enemyBase.enemyData != null)
            {
                dmg = enemyBase.AttackDamage;
            }

            StatusEffectManager effectManager = GetComponent<StatusEffectManager>();
            if (effectManager != null)
            {
                dmg *= effectManager.GetOutgoingDamageMultiplier();
            }

            return dmg;
        }

        public void ResetForReuse()
        {
            StopAllCoroutines();
            burstRoutine = null;
            burstEventConsumed = false;
            lastAttackTime = -999f;
            player = null;
        }

        private void OnDisable() => ResetForReuse();
    }
}
