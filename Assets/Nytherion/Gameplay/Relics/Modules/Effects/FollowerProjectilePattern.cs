using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    internal enum FollowerAttackPattern
    {
        Straight, Chain, Pierce, Explosion, Homing, Fan, Boomerang, Ricochet
    }

    internal sealed class FollowerProjectilePattern : MonoBehaviour
    {
        internal const float ReturnDistance = 5f;
        private const float JumpRadius = 4f;
        private const float ExplosionRadius = 1.8f;
        private readonly HashSet<IDamageable> hits = new HashSet<IDamageable>();
        private readonly List<Collider2D> candidates = new List<Collider2D>(32);
        private CollisionObject shot;
        private FollowerAttackPattern pattern;
        private Rigidbody2D body;
        private Vector2 start;
        private float speed;
        private bool returning;
        private int jumps;
        private ChainLightningVFX lightningPrefab;
        private List<Vector3> chainPoints;

        internal bool IsExplosion => pattern == FollowerAttackPattern.Explosion;

        internal bool ControlsFlight => pattern == FollowerAttackPattern.Boomerang ||
            pattern == FollowerAttackPattern.Ricochet;

        internal void Begin(CollisionObject source, FollowerAttackPattern type, float launchSpeed, ChainLightningVFX lightning)
        {
            lightningPrefab = lightning;
            shot = source;
            shot.FollowerPattern = this;
            pattern = type;
            body = GetComponent<Rigidbody2D>();
            start = transform.position;
            speed = launchSpeed;
            jumps = 0;
            returning = false;
            hits.Clear();
            enabled = type == FollowerAttackPattern.Boomerang;
        }

        private void OnDisable()
        {
            hits.Clear();
            candidates.Clear();
        }

        internal bool RegisterHit(IDamageable target) => target == null || hits.Add(target);

        private static void Collect(List<Collider2D> buffer, Vector2 origin, float radius)
        {
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(LayerMask.GetMask("Enemy"));
            Physics2D.OverlapCircle(origin, radius, filter, buffer);
        }

        private static IDamageable GetTarget(Collider2D hit)
        {
            if (hit == null || !hit.isActiveAndEnabled || !CollisionObject.IsEnemyCollider(hit)) return null;
            IDamageable target = hit.GetComponentInParent<IDamageable>();
            if (!(target is MonoBehaviour actor) || !actor.isActiveAndEnabled ||
                (actor is EnemyBase enemy && enemy.isDead)) return null;
            return target;
        }

        internal static Collider2D FindTarget(List<Collider2D> buffer, Vector2 origin, float radius,
            EnemyBase preferred, HashSet<IDamageable> excluded = null)
        {
            Collect(buffer, origin, radius);
            Collider2D closest = null;
            float best = radius * radius;
            foreach (Collider2D hit in buffer)
            {
                IDamageable target = GetTarget(hit);
                if (target == null || (excluded != null && excluded.Contains(target))) continue;
                Vector2 center = hit.bounds.center;
                float distance = (center - origin).sqrMagnitude;
                bool priority = ReferenceEquals(target, preferred);
                if (distance > radius * radius || (!priority && distance >= best)) continue;
                if (Physics2D.Linecast(origin, center, CollisionObject.ObstacleMask)) continue;
                closest = hit;
                if (priority) break;
                best = distance;
            }
            buffer.Clear();
            return closest;
        }

        internal bool OnImpact(bool enemy, Vector2 center)
        {
            switch (pattern)
            {
                case FollowerAttackPattern.Pierce:
                    return enemy;
                case FollowerAttackPattern.Boomerang:
                    if (!enemy && !returning) BeginReturn();
                    return true;
                case FollowerAttackPattern.Ricochet:
                    if (!enemy || jumps >= 3) return false;
                    Collider2D next = FindTarget(candidates, body.position, JumpRadius, null, hits);
                    if (next == null) return false;
                    jumps++;
                    AimAt(next.bounds.center, speed);
                    return true;
                case FollowerAttackPattern.Chain:
                    if (enemy) Chain(center);
                    break;
                case FollowerAttackPattern.Explosion:
                    if (enemy) Explode(center);
                    break;
            }
            return false;
        }

        private void Chain(Vector2 origin)
        {
            Vector2 startPoint = origin;
            chainPoints ??= new List<Vector3>(2);
            chainPoints.Clear();
            for (int i = 0; i < 2; i++)
            {
                Collider2D next = FindTarget(candidates, origin, JumpRadius, null, hits);
                if (next == null) break;
                origin = next.bounds.center;
                // 넉백이나 처치 후에도 실제 전이 지점이 남도록 좌표를 먼저 저장합니다.
                chainPoints.Add(origin);
                Strike(next, GetTarget(next));
            }

            if (chainPoints.Count == 0 || lightningPrefab == null || ObjectPoolManager.Instance == null) return;
            GameObject bolt = ObjectPoolManager.Instance.SpawnFromPool(
                lightningPrefab.gameObject, startPoint, Quaternion.identity, 2);
            if (bolt == null) return;
            ChainLightningVFX effect = bolt.GetComponent<ChainLightningVFX>();
            effect.Setup(bolt.transform, null, chainPoints);
            if (!bolt.TryGetComponent(out TimedCompanionProjectileReturn timer))
                timer = bolt.AddComponent<TimedCompanionProjectileReturn>();
            timer.Begin(lightningPrefab.name, effect.duration + 0.05f);
        }

        private void Explode(Vector2 center)
        {
            float radius = ExplosionRadius * shot.effectSizeMultiplier;
            // 48px 프레임(32 PPU)의 지름을 실제 폭발 판정에 맞춥니다.
            WeaponVFXHelper.PlayHitEffect(shot.hitEffectPrefab, center, fixedScale: radius * 2f / 1.5f);
            Collect(candidates, center, radius);
            foreach (Collider2D hit in candidates)
            {
                IDamageable target = GetTarget(hit);
                if (target == null || hits.Contains(target) ||
                    Physics2D.Linecast(center, hit.bounds.center, CollisionObject.ObstacleMask)) continue;
                Strike(hit, target);
            }
            candidates.Clear();
        }

        private void Strike(Collider2D hit, IDamageable target)
        {
            if (target == null || !hits.Add(target)) return;
            Vector2 point = hit.bounds.center;
            // 전이와 폭발은 추가 적중 효과를 재귀적으로 발동하지 않습니다.
            if (target is EnemyBase enemy) enemy.TakeDamage(shot.damage, true, shot.traits, point);
            else target.TakeDamage(shot.damage, true);
            shot.ApplyHitEffects(hit, target, shot.damage);
            if (IsExplosion) return;
            WeaponVFXHelper.PlayHitEffect(shot.hitEffectPrefab, point, 0f, -transform.right,
                shot.alignHitEffectToIncomingDirection, hit.transform);
        }

        private void FixedUpdate()
        {
            // 같은 풀에서 생성한 추가 탄에는 이전 왕복 동작을 적용하지 않습니다.
            if (shot == null || shot.FollowerPattern != this)
            {
                enabled = false;
                return;
            }
            if (!returning && (body.position - start).sqrMagnitude >= ReturnDistance * ReturnDistance)
                BeginReturn();
            if (!returning) return;

            Transform owner = shot.ProjectileOwner;
            float returnSpeed = speed * 1.5f;
            if (owner == null || Vector2.Distance(body.position, owner.position) <= returnSpeed * Time.fixedDeltaTime + 0.1f)
            {
                shot.ReturnToPool();
                return;
            }
            AimAt(owner.position, returnSpeed);
        }

        private void BeginReturn()
        {
            returning = true;
            hits.Clear();
            if (shot.ProjectileOwner != null) AimAt(shot.ProjectileOwner.position, speed * 1.5f);
        }

        private void AimAt(Vector2 point, float velocity)
        {
            Vector2 direction = (point - body.position).normalized;
            body.velocity = direction * velocity;
            body.rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }
    }
}
