using Nytherion.GamePlay.Combat;
using UnityEngine;
using Nytherion.Data.ScriptableObjects.Enemy;

namespace Nytherion.GamePlay.Characters.Enemy
{
    [DisallowMultipleComponent]
    public sealed class EelLightningAttackBehavior : MonoBehaviour, IAttackBehavior
    {
        [SerializeField, Min(0.1f)] private float attackRange = 3f;
        [SerializeField, Min(0.01f)] private float attackCoolDown = 1.8f;
        [SerializeField, Min(1)] private int strikeCount = 3;
        [SerializeField, Min(0.01f)] private float strikeSpacing = 1f;
        [SerializeField, Min(0f)] private float strikeInterval = 0.12f;
        [SerializeField, Min(0f)] private float fallbackDamage = 1f;
        [SerializeField] private EelLightningStrike strikePrefab;
        private EnemyBase owner;
        private StatusEffectManager statusEffects;
        private float lastAttackTime = float.NegativeInfinity;

        public float AttackCoolDown => Mathf.Clamp01((Time.time - lastAttackTime) / Mathf.Max(0.01f, attackCoolDown));

        private void Awake()
        {
            owner = GetComponent<EnemyBase>();
            statusEffects = GetComponent<StatusEffectManager>();
        }

        public bool IsInAttackRange(Transform target) => target != null &&
            ((Vector2)(target.position - transform.position)).sqrMagnitude <= attackRange * attackRange;

        public bool TryAttack(Transform target)
        {
            if (!isActiveAndEnabled || owner == null || owner.isDead || strikePrefab == null ||
                AttackCoolDown < 1f || !IsInAttackRange(target)) return false;

            // Capture the target now; the strike neither follows nor predicts later movement.
            Vector2 direction = (Vector2)(target.position - transform.position);
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Vector3 position = target.position;
            Collider2D body = target.GetComponent<Collider2D>();
            if (body == null) body = target.GetComponentInChildren<Collider2D>();
            if (body != null)
            {
                position.x = body.bounds.center.x;
                position.y = body.bounds.min.y;
            }
            float damage = owner.enemyData != null ? owner.AttackDamage : fallbackDamage;
            if (statusEffects != null) damage *= statusEffects.GetOutgoingDamageMultiplier();
            lastAttackTime = Time.time;
            int count = owner.HasElitePattern(EliteAttackPattern.Eel) ? owner.EliteProjectileCount : strikeCount;
            for (int i = 0; i < Mathf.Max(1, count); i++)
            {
                Vector3 strikePosition = position + (Vector3)(direction * (i * Mathf.Max(0.01f, strikeSpacing)));
                EelLightningStrike strike = Instantiate(strikePrefab, strikePosition, Quaternion.identity);
                strike.Initialize(owner, strikePosition, damage, i * Mathf.Max(0f, strikeInterval));
            }
            return true;
        }

        public void ResetForReuse() => lastAttackTime = float.NegativeInfinity;
    }
}
