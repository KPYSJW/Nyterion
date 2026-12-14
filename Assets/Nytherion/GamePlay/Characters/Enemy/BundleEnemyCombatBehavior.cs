using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Combat.Behaviors;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    // Only the new Shark and Police prefabs opt into this attack flow.
    [DisallowMultipleComponent]
    public sealed class BundleEnemyCombatBehavior : MonoBehaviour, IEnemyCombatBehavior
    {
        [SerializeField] private MeleeAttackBehavior melee;
        [SerializeField] private RangedAttackBehavior ranged;
        [SerializeField] private bool useCombo;
        [SerializeField, Min(0f)] private float recoveryDuration = 1.2f;
        private float readyAt;
        private string activeState;
        private bool secondAttack;

        private IAttackBehavior Select(EnemyAIController enemy)
        {
            if (enemy.CurrentTarget == null) return null;
            if (melee != null && melee.IsInAttackRange(enemy.CurrentTarget)) return melee;
            if (!useCombo && ranged != null && ranged.IsInAttackRange(enemy.CurrentTarget)) return ranged;
            return null;
        }

        public bool ShouldEnterAttackState(EnemyAIController enemy)
        {
            IAttackBehavior attack = Select(enemy);
            return Time.time >= readyAt && attack != null && attack.AttackCoolDown >= 1f;
        }

        public void EnterAttackState(EnemyAIController enemy)
        {
            enemy.StopMovement();
            secondAttack = false;
            FaceTarget(enemy, !useCombo);
            IAttackBehavior attack = Select(enemy);
            if (attack == null || !attack.TryAttack(enemy.CurrentTarget))
            {
                activeState = null;
                return;
            }
            activeState = useCombo ? "Attack" : attack == (IAttackBehavior)melee ? "ShieldAttack" : "Shoot";
            enemy.PlayAnimation(activeState);
        }

        public void UpdateAttackState(EnemyAIController enemy)
        {
            enemy.StopMovement();
            if (activeState == null)
            {
                enemy.TransitionToState(enemy.chaseState);
                return;
            }
            if (activeState == "Idle")
            {
                if (Time.time >= readyAt) enemy.TransitionToState(enemy.chaseState);
                return;
            }
            if (!enemy.IsAnimationFinished(activeState)) return;
            melee?.DeactivateCollider();
            if (useCombo && !secondAttack)
            {
                // The second swing belongs to the same attack and bypasses its opening cooldown.
                secondAttack = true;
                FaceTarget(enemy);
                activeState = "Attack2";
                enemy.PlayAnimation(activeState);
                return;
            }
            readyAt = Time.time + recoveryDuration;
            activeState = "Idle";
            enemy.PlayAnimation("Idle");
        }

        private static void FaceTarget(EnemyAIController enemy, bool applyImmediately = false)
        {
            if (enemy.CurrentTarget == null) return;
            float horizontal = enemy.CurrentTarget.position.x - enemy.transform.position.x;
            if (Mathf.Abs(horizontal) > 0.01f)
            {
                enemy.SetForcedFacingDirection(new Vector2(horizontal, 0f));
                // Melee range checks run before EnemyAIController's end-of-frame facing update.
                if (applyImmediately && enemy.Root != null)
                {
                    Vector3 scale = enemy.Root.localScale;
                    float direction = horizontal > 0f ? 1f : -1f;
                    scale.x = Mathf.Abs(enemy.RootDefaultScale.x) * direction * (enemy.xflip ? 1f : -1f);
                    enemy.Root.localScale = scale;
                }
            }
        }

        public void ExitAttackState(EnemyAIController enemy)
        {
            melee?.DeactivateCollider();
            enemy.ClearForcedFacingDirection();
            activeState = null;
        }

        public void ResetForReuse()
        {
            readyAt = 0f;
            activeState = null;
            secondAttack = false;
            melee?.DeactivateCollider();
        }

        private void OnDisable() => ResetForReuse();
    }
}
