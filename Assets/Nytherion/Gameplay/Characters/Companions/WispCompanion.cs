using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Companions
{
    /// <summary>플레이어 곁을 떠다니며 일정 주기로 가까운 적 한 명을 타격합니다.</summary>
    public sealed class WispCompanion : SummonedCompanion
    {
        [Header("위습 단일 타격")]
        [Tooltip("공격할 적을 찾는 범위입니다.")]
        [SerializeField, Min(0.1f)] private float pulseRadius = 3f;
        [SerializeField] private GameObject pulseEffectPrefab;
        [SerializeField, Min(0.01f)] private float hitEffectScale = 0.5f;
        [SerializeField] private Vector2 hoverOffset = new Vector2(-1.1f, 0.8f);
        [SerializeField, Min(0f)] private float bobHeight = 0.12f;

        private Collider2D[] hits = new Collider2D[32];
        private readonly List<WispPulseVisual> activeEffects = new List<WispPulseVisual>();
        private Vector2 followVelocity;

        protected override bool IsUsingCustomMovement => true;
        protected override bool CanAutoAttack => false;

        protected override void OnInitialized()
        {
            nextAttackTime = Time.time + GetAttackInterval();
            followVelocity = Vector2.zero;
        }

        // 공격 시점에만 범위 내 가장 가까운 적을 조회합니다.
        protected override Transform FindPriorityTarget() => null;

        protected override void OnCompanionUpdate(Transform combatTarget)
        {
            if (Time.time < nextAttackTime) return;
            nextAttackTime = Time.time + GetAttackInterval();
            EnemyBase target = FindAttackTarget();
            if (target == null) return;

            ShowPulse(target);
            float damage = GetProjectileDamage(ownerCombat != null ? ownerCombat.currentWeapon : null);
            target.TakeDamage(damage);
        }

        private EnemyBase FindAttackTarget()
        {
            EnemyBase closest = null;
            float closestDistance = pulseRadius * pulseRadius;
            int count;
            do
            {
                count = Physics2D.OverlapCircleNonAlloc(transform.position, pulseRadius, hits);
                if (count < hits.Length) break;
                System.Array.Resize(ref hits, hits.Length * 2);
            } while (true);
            for (int i = 0; i < count; i++)
            {
                EnemyBase enemy = hits[i].GetComponentInParent<EnemyBase>();
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.isDead) continue;
                // 커다란 감지 콜라이더만 닿은 범위 밖 적은 제외합니다.
                float distance = ((Vector2)(enemy.transform.position - transform.position)).sqrMagnitude;
                if (distance <= closestDistance)
                {
                    closestDistance = distance;
                    closest = enemy;
                }
            }
            return closest;
        }

        private void ShowPulse(EnemyBase target)
        {
            activeEffects.RemoveAll(effect => effect == null || !effect.IsOwnedBy(this));
            if (pulseEffectPrefab == null) return;
            SpriteRenderer body = target.BodyRenderer != null
                ? target.BodyRenderer : target.GetComponentInChildren<SpriteRenderer>();
            Vector3 position = body != null && body.sprite != null ? body.bounds.center : target.transform.position;
            GameObject effect = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance.SpawnFromPool(pulseEffectPrefab, position, Quaternion.identity)
                : Instantiate(pulseEffectPrefab, position, Quaternion.identity);
            if (effect == null) return;
            WispPulseVisual visual = effect.GetComponent<WispPulseVisual>();
            if (visual != null)
            {
                visual.Begin(body != null ? body : spriteRenderer, this, hitEffectScale);
                activeEffects.Add(visual);
            }
        }

        protected override bool TryHandleCustomFixedUpdate()
        {
            Vector2 destination = (Vector2)owner.position + hoverOffset +
                Vector2.up * (Mathf.Sin(Time.time * 2f) * bobHeight);
            CompanionRigidbody.MovePosition(Vector2.SmoothDamp(CompanionRigidbody.position,
                destination, ref followVelocity, 0.25f, MaxMoveSpeed, Time.fixedDeltaTime));
            return true;
        }

        private void OnDisable()
        {
            foreach (WispPulseVisual effect in activeEffects)
                if (effect != null && effect.IsOwnedBy(this)) effect.ReturnToPool();
            activeEffects.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, pulseRadius);
        }
    }
}
