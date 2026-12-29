using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 탑승 드론 플라즈마탄 적중 시 주변 적에게 연쇄 폭발 피해를 입히는 투사체 모디파이어입니다.
    /// 관통/도탄 생존 판정에 영향을 주지 않도록 OnHit은 항상 false를 반환합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlasmaExplosionModifier : MonoBehaviour, IProjModifier
    {
        public const float DefaultExplosionRadius = 0.8f;

        private readonly List<Collider2D> overlapResults = new List<Collider2D>(24);
        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        private CollisionObject collisionObject;
        private float explosionDamageRatio;
        private float explosionRadius = DefaultExplosionRadius;
        private bool isConfigured;

        public float ExplosionDamageRatio => explosionDamageRatio;
        public float ExplosionRadius => explosionRadius;
        public bool IsConfigured => isConfigured;

        private void Awake()
        {
            collisionObject = GetComponent<CollisionObject>();
        }

        private void OnEnable()
        {
            ResetState();
        }

        private void OnDisable()
        {
            ResetState();
        }

        public void Configure(float damageRatio, float radius)
        {
            explosionDamageRatio = Mathf.Max(0f, damageRatio);
            explosionRadius = Mathf.Max(0f, radius);
            isConfigured = explosionDamageRatio > 0f && explosionRadius > 0f;
        }

        public void ResetState()
        {
            explosionDamageRatio = 0f;
            explosionRadius = DefaultExplosionRadius;
            isConfigured = false;
            overlapResults.Clear();
            damagedTargets.Clear();
        }

        public bool OnHit(Collider2D collision)
        {
            if (!isConfigured || explosionDamageRatio <= 0f || explosionRadius <= 0f || collision == null)
            {
                return false;
            }

            // 벽·장애물 적중은 타격 이펙트만 재생하고 폭발 피해를 주지 않습니다.
            if (!CollisionObject.IsEnemyCollider(collision))
            {
                return false;
            }

            if (collisionObject == null)
            {
                collisionObject = GetComponent<CollisionObject>();
            }

            if (collisionObject == null || collisionObject.damage <= 0f)
            {
                return false;
            }

            IDamageable directTarget = collision.GetComponentInParent<IDamageable>();
            Vector2 hitPoint = collision.ClosestPoint(transform.position);
            float explosionDamage = collisionObject.damage * explosionDamageRatio;
            if (explosionDamage <= 0f)
            {
                return false;
            }

            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            overlapResults.Clear();
            damagedTargets.Clear();

            int hitCount = Physics2D.OverlapCircle(hitPoint, explosionRadius, filter, overlapResults);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = overlapResults[i];
                if (col == null || !CollisionObject.IsEnemyCollider(col)) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || ReferenceEquals(target, directTarget)) continue;
                if (!damagedTargets.Add(target)) continue;

                if (target is EnemyBase enemy)
                {
                    if (!enemy.isActiveAndEnabled || enemy.isDead) continue;
                    enemy.TakeDamage(explosionDamage, true, collisionObject.traits, hitPoint);
                }
                else
                {
                    target.TakeDamage(explosionDamage, true);
                }
            }

            overlapResults.Clear();
            damagedTargets.Clear();
            return false;
        }
    }
}
