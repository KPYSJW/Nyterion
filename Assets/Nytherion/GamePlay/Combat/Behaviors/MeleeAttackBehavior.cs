using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Data.ScriptableObjects.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Combat.Behaviors
{
    public class MeleeAttackBehavior : MonoBehaviour, IAttackBehavior
    {
        [Header("Attack Settings")]
        [Tooltip("근접 공격의 최대 사거리")]
        [SerializeField] private float attackRange = 1.5f;

        [Tooltip("공격 쿨다운 시간(초)")]
        [SerializeField] private float attackCoolDown = 1f;
        [SerializeField] private float fallbackDamage = 10;
        [SerializeField] private MeleeAttackCollider meleeAttackCollider;
        [Tooltip("지정하면 숫자 거리 대신 이 원형 콜라이더와 대상 콜라이더의 실제 범위로 공격 시작을 판정합니다.")]
        [SerializeField] private CircleCollider2D attackRangeCollider;
        [Tooltip("공격을 선택할 때 원형 공격 범위를 몸체 중심에서 대상 방향으로 돌립니다.")]
        [SerializeField] private bool aimRangeAtTarget;
        [Tooltip("공격 원의 중심에서 공격을 시작할 반경 비율입니다. 1이면 기존처럼 대상 콜라이더의 가장자리로 판정합니다.")]
        [Range(0f, 1f)]
        [SerializeField] private float attackStartRadiusRatio = 1f;
        private float lastAttackTime = -999f;
        private EnemyBase enemyBase;
        private Vector2 originalRangeOffset;
        private bool rangeOffsetCached;
        private Vector3 originalColliderScale;
        private Animator slowedAnimator;
        private float originalAnimatorSpeed;

        public float AttackCoolDown => Mathf.Clamp01((Time.time - lastAttackTime) / attackCoolDown);

        private void Awake()
        {
            enemyBase = GetComponent<EnemyBase>();
            if (meleeAttackCollider != null) originalColliderScale = meleeAttackCollider.transform.localScale;
        }

        public bool IsInAttackRange(Transform target)
        {
            if (target == null) return false;

            if (attackRangeCollider != null)
            {
                if (aimRangeAtTarget) AimRangeAtTarget(target);
                Vector2 rangeCenter = attackRangeCollider.transform.TransformPoint(
                    attackRangeCollider.offset);
                Vector3 lossyScale = attackRangeCollider.transform.lossyScale;
                float rangeScale = Mathf.Max(
                    Mathf.Abs(lossyScale.x),
                    Mathf.Abs(lossyScale.y));
                float rangeRadius = attackRangeCollider.radius * rangeScale;

                Collider2D targetCollider = target.GetComponent<Collider2D>();
                if (targetCollider == null)
                {
                    targetCollider = target.GetComponentInChildren<Collider2D>();
                }

                if (attackStartRadiusRatio < 1f)
                {
                    Vector2 targetCenter = targetCollider != null
                        ? targetCollider.bounds.center
                        : (Vector2)target.position;
                    float startRadius = rangeRadius * attackStartRadiusRatio;
                    return (targetCenter - rangeCenter).sqrMagnitude <=
                           startRadius * startRadius;
                }

                Vector2 targetPoint = targetCollider != null
                    ? targetCollider.ClosestPoint(rangeCenter)
                    : (Vector2)target.position;

                return (targetPoint - rangeCenter).sqrMagnitude <=
                       rangeRadius * rangeRadius;
            }

            return (transform.position - target.position).sqrMagnitude <= attackRange * attackRange;
        }

        private void AimRangeAtTarget(Transform target)
        {
            if (!rangeOffsetCached)
            {
                originalRangeOffset = attackRangeCollider.offset;
                rangeOffsetCached = true;
            }
            if (enemyBase == null) enemyBase = GetComponent<EnemyBase>();
            Vector2 bodyCenter = enemyBase != null && enemyBase.TryGetGroundHitBounds(out Bounds bounds)
                ? (Vector2)bounds.center : (Vector2)transform.position;
            Collider2D targetCollider = target.GetComponent<Collider2D>();
            if (targetCollider == null) targetCollider = target.GetComponentInChildren<Collider2D>();
            Vector2 targetCenter = targetCollider != null ? (Vector2)targetCollider.bounds.center : (Vector2)target.position;
            Vector2 direction = targetCenter - bodyCenter;
            if (direction.sqrMagnitude <= 0.0001f) direction = Vector2.right;
            Vector2 authoredCenter = attackRangeCollider.transform.TransformPoint(originalRangeOffset);
            float forwardOffset = Vector2.Distance(authoredCenter, bodyCenter);
            Vector2 aimedCenter = bodyCenter + direction.normalized * forwardOffset;
            attackRangeCollider.offset = attackRangeCollider.transform.InverseTransformPoint(aimedCenter);
        }


        public bool TryAttack(Transform target)
        {
            if (target == null) return false;

            bool canAttack = Time.time - lastAttackTime >= attackCoolDown && IsInAttackRange(target);

            if (!canAttack) return false;

            lastAttackTime = Time.time;
            if (enemyBase != null && enemyBase.HasElitePattern(EliteAttackPattern.MeleeTree))
            {
                slowedAnimator = GetComponent<EnemyAIController>()?.animator;
                if (slowedAnimator != null)
                {
                    originalAnimatorSpeed = slowedAnimator.speed;
                    slowedAnimator.speed *= 0.8f;
                }
            }
            //ApplyDamage(target);


            return canAttack;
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
                return;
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

        public void ActivateCollider()
        {
            RestoreAttackSpeed();
            if(meleeAttackCollider==null) return;
            bool wideAttack = enemyBase != null && enemyBase.HasElitePattern(EliteAttackPattern.MeleeTree);
            meleeAttackCollider.transform.localScale = originalColliderScale *
                (wideAttack ? Mathf.Max(1f, enemyBase.EliteSettings.rangeMultiplier) : 1f);
            float knockback = enemyBase != null && enemyBase.HasElitePattern(EliteAttackPattern.Police)
                ? Mathf.Max(1f, enemyBase.EliteSettings.knockbackMultiplier) : 1f;
            meleeAttackCollider.Initialize(GetDamageValue(), knockback);
            meleeAttackCollider.gameObject.SetActive(true);
        }

        public void DeactivateCollider()
        {
            RestoreAttackSpeed();
            if(meleeAttackCollider==null) return;
            meleeAttackCollider.gameObject.SetActive(false);
            meleeAttackCollider.transform.localScale = originalColliderScale;
        }

        public bool TryFollowUp(Transform target)
        {
            if (!IsInAttackRange(target)) return false;
            DeactivateCollider();
            lastAttackTime = Time.time;
            return true;
        }

        private void RestoreAttackSpeed()
        {
            if (slowedAnimator == null) return;
            slowedAnimator.speed = originalAnimatorSpeed;
            slowedAnimator = null;
        }

        public void ResetForReuse()
        {
            lastAttackTime = -999f;
            DeactivateCollider();
            if (rangeOffsetCached && attackRangeCollider != null)
                attackRangeCollider.offset = originalRangeOffset;
        }
    }
}
