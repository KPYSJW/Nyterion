using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Companions
{
    /// <summary>주변 적의 발밑에 가시를 솟게 하는 공중 소환수입니다.</summary>
    [DisallowMultipleComponent]
    public sealed class ThornSpiritCompanion : SummonedCompanion
    {
        [Header("가시 공격")]
        [SerializeField, Min(0.1f)] private float searchRange = 6f;
        [SerializeField] private int[] additionalTargetLevels = { 3, 5, 7 };
        [SerializeField] private GameObject spikeEffectPrefab;
        [Header("부유")]
        [SerializeField] private Vector2 hoverOffset = new Vector2(-0.8f, 0.9f);
        [SerializeField, Min(0f)] private float bobHeight = 0.08f;
        private Collider2D[] hits = new Collider2D[64];
        private readonly List<EnemyBase> targets = new List<EnemyBase>();
        private readonly List<EnemyBase> pendingTargets = new List<EnemyBase>();
        private readonly List<ThornSpiritSpikeVisual> activeEffects = new List<ThornSpiritSpikeVisual>();
        private readonly HashSet<EnemyBase> affectedEnemies = new HashSet<EnemyBase>();
        private Vector2 velocity;
        private bool attackPending;

        protected override bool IsUsingCustomMovement => true;
        protected override bool CanAutoAttack => attackFreezeTimer <= 0f;

        public int GetTargetCount(int relicLevel)
        {
            int count = 1;
            if (additionalTargetLevels == null) return count;
            // 중복 임계값은 한 번만 계산합니다.
            for (int i = 0; i < additionalTargetLevels.Length; i++)
            {
                if (additionalTargetLevels[i] <= 1 || relicLevel < additionalTargetLevels[i]) continue;
                bool duplicate = false;
                for (int j = 0; j < i; j++)
                    duplicate |= additionalTargetLevels[j] == additionalTargetLevels[i];
                if (!duplicate) count++;
            }
            return count;
        }

        protected override void OnInitialized()
        {
            CompanionRigidbody.bodyType = RigidbodyType2D.Kinematic;
            nextAttackTime = Time.time + GetAttackInterval();
        }

        protected override Transform FindPriorityTarget()
        {
            if (!CanAutoAttack || Time.time < nextAttackTime || owner == null) return null;
            targets.Clear();
            int count;
            do
            {
                count = Physics2D.OverlapCircleNonAlloc(owner.position, searchRange, hits);
                if (count < hits.Length) break;
                System.Array.Resize(ref hits, hits.Length * 2);
            } while (true);
            for (int i = 0; i < count; i++)
            {
                EnemyBase enemy = hits[i].GetComponentInParent<EnemyBase>();
                if (!IsValidTarget(enemy) || targets.Contains(enemy)) continue;
                targets.Add(enemy);
                SpriteRenderer body = GetBodyRenderer(enemy);
                if (body != null) HolyVisibleSpriteBounds.GetLocalBounds(body.sprite);
            }
            targets.Sort((a, b) => (a.transform.position - owner.position).sqrMagnitude.CompareTo(
                (b.transform.position - owner.position).sqrMagnitude));
            return targets.Count > 0 ? targets[0].transform : null;
        }

        private bool IsValidTarget(EnemyBase enemy)
        {
            return enemy != null && enemy.isActiveAndEnabled && !enemy.isDead && owner != null &&
                ((Vector2)(enemy.transform.position - owner.position)).sqrMagnitude <= searchRange * searchRange;
        }

        protected override bool TryAttack(Transform target)
        {
            if (spikeEffectPrefab == null || targets.Count == 0) return false;
            pendingTargets.Clear();
            for (int i = 0; i < Mathf.Min(GetTargetCount(level), targets.Count); i++)
                pendingTargets.Add(targets[i]);
            attackPending = true;
            attackFreezeTimer = attackFreezeDuration;
            TriggerAttackAnimation();
            return true;
        }

        /// <summary>공격 모션의 두 번째 프레임에서 가시 범위 안의 적에게 한 번씩 피해를 줍니다.</summary>
        public void ReleaseSpikes()
        {
            if (!attackPending) return;
            attackPending = false;
            activeEffects.RemoveAll(effect => effect == null || !effect.IsOwnedBy(this));
            float damage = GetProjectileDamage(ownerCombat != null ? ownerCombat.currentWeapon : null);
            affectedEnemies.Clear();
            foreach (EnemyBase enemy in pendingTargets)
            {
                if (!IsValidTarget(enemy)) continue;
                SpriteRenderer body = GetBodyRenderer(enemy);
                Vector3 position = GetVisibleFootPosition(body, enemy.GetFootPosition());
                GameObject effect = ObjectPoolManager.Instance != null
                    ? ObjectPoolManager.Instance.SpawnFromPool(spikeEffectPrefab, position, Quaternion.identity)
                    : Instantiate(spikeEffectPrefab, position, Quaternion.identity);
                if (effect == null) continue;
                ThornSpiritSpikeVisual visual = effect.GetComponent<ThornSpiritSpikeVisual>();
                if (visual != null)
                {
                    visual.Begin(body, this);
                    activeEffects.Add(visual);
                    CollectAreaTargets(visual.GetDamageBounds());
                }
            }
            // 여러 가시의 범위가 겹치거나 콜라이더가 여러 개여도 한 공격에 한 번만 적용합니다.
            ApplyAreaDamage(damage);
            pendingTargets.Clear();
        }

        private void CollectAreaTargets(Bounds area)
        {
            int count;
            do
            {
                count = Physics2D.OverlapBoxNonAlloc(area.center, area.size, 0f, hits);
                if (count < hits.Length) break;
                System.Array.Resize(ref hits, hits.Length * 2);
            } while (true);
            for (int i = 0; i < count; i++)
            {
                EnemyBase enemy = hits[i].GetComponentInParent<EnemyBase>();
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.isDead) continue;
                SpriteRenderer renderer = GetBodyRenderer(enemy);
                Bounds body;
                if (renderer != null && renderer.sprite != null) body = GetVisibleBodyBounds(renderer);
                else if (!enemy.TryGetGroundHitBounds(out body)) continue;
                // 콜라이더가 이미지보다 커도 실제 그려진 몸체가 가시 높이에 닿아야 합니다.
                if (body.min.x <= area.max.x && body.max.x >= area.min.x &&
                    body.min.y <= area.max.y && body.max.y >= area.min.y)
                    affectedEnemies.Add(enemy);
            }
        }

        private void ApplyAreaDamage(float damage)
        {
            foreach (EnemyBase enemy in affectedEnemies)
                if (enemy != null && enemy.isActiveAndEnabled && !enemy.isDead) enemy.TakeDamage(damage);
            affectedEnemies.Clear();
        }

        private static SpriteRenderer GetBodyRenderer(EnemyBase enemy)
        {
            return enemy.BodyRenderer != null ? enemy.BodyRenderer : enemy.GetComponentInChildren<SpriteRenderer>();
        }

        public static Vector3 GetVisibleFootPosition(SpriteRenderer body, Vector3 fallback)
        {
            if (body == null || body.sprite == null) return fallback;
            Bounds bounds = GetVisibleBodyBounds(body);
            return new Vector3(bounds.center.x, bounds.min.y, body.transform.position.z);
        }

        private static Bounds GetVisibleBodyBounds(SpriteRenderer body)
        {
            Bounds bounds = HolyVisibleSpriteBounds.GetLocalBounds(body.sprite);
            Vector3 min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, 0f);
            Vector3 max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, 0f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 point = new Vector3(i % 2 == 0 ? bounds.min.x : bounds.max.x,
                    i / 2 == 0 ? bounds.min.y : bounds.max.y, 0f);
                if (body.flipX) point.x = -point.x;
                if (body.flipY) point.y = -point.y;
                point = body.transform.TransformPoint(point);
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            return new Bounds((min + max) * 0.5f, max - min);
        }

        protected override bool TryHandleCustomFixedUpdate()
        {
            if (attackFreezeTimer > 0f) { velocity = Vector2.zero; return true; }
            Vector2 destination = (Vector2)owner.position + hoverOffset +
                Vector2.up * (Mathf.Sin(Time.time * 2f) * bobHeight);
            CompanionRigidbody.MovePosition(Vector2.SmoothDamp(CompanionRigidbody.position,
                destination, ref velocity, 0.3f, Mathf.Infinity, Time.fixedDeltaTime));
            return true;
        }

        private void OnDisable()
        {
            attackPending = false;
            pendingTargets.Clear();
            affectedEnemies.Clear();
            foreach (ThornSpiritSpikeVisual effect in activeEffects)
                if (effect != null && effect.IsOwnedBy(this)) effect.ReturnToPool();
            activeEffects.Clear();
        }
    }
}
