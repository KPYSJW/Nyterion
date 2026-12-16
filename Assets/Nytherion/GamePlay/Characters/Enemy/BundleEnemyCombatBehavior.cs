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
        [SerializeField] private SharkThrustMovement secondAttackThrust;
        [SerializeField, Min(0f)] private float firstAttackFollowUpTime;
        [SerializeField, Min(0f)] private float recoveryDuration = 1.2f;
        private float readyAt;
        private string activeState;
        private bool secondAttack;
        private Vector3 comboAimPosition;
        private bool hasComboAim;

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
            hasComboAim = useCombo && enemy.CurrentTarget != null;
            if (hasComboAim) comboAimPosition = enemy.CurrentTarget.position;
            FaceTarget(enemy, !useCombo);
            IAttackBehavior attack = Select(enemy);
            if (attack == null || !attack.TryAttack(enemy.CurrentTarget))
            {
                activeState = null;
                hasComboAim = false;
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
            if (!enemy.IsAnimationFinished(activeState) && !IsFirstAttackFollowUpReady(enemy)) return;
            melee?.DeactivateCollider();
            if (useCombo && !secondAttack)
            {
                // The second swing belongs to the same attack and bypasses its opening cooldown.
                secondAttack = true;
                if (hasComboAim) FacePosition(enemy, comboAimPosition, secondAttackThrust != null);
                else FaceTarget(enemy, secondAttackThrust != null);
                activeState = "Attack2";
                enemy.PlayAnimation(activeState);
                if (hasComboAim) secondAttackThrust?.Begin(enemy, comboAimPosition);
                else secondAttackThrust?.Begin(enemy);
                return;
            }
            secondAttackThrust?.Cancel();
            readyAt = Time.time + recoveryDuration;
            // Both the combo and Police attacks chase while their cooldown runs.
            enemy.TransitionToState(enemy.chaseState);
        }

        private bool IsFirstAttackFollowUpReady(EnemyAIController enemy)
        {
            if (!useCombo || secondAttack || activeState != "Attack" || firstAttackFollowUpTime <= 0f ||
                enemy.animator == null || !enemy.animator.isActiveAndEnabled || enemy.animator.layerCount == 0 ||
                enemy.animator.IsInTransition(0)) return false;
            AnimatorStateInfo state = enemy.animator.GetCurrentAnimatorStateInfo(0);
            return state.IsName("Attack") && state.normalizedTime * state.length >= firstAttackFollowUpTime;
        }

        private static void FaceTarget(EnemyAIController enemy, bool applyImmediately = false)
        {
            if (enemy.CurrentTarget == null) return;
            FacePosition(enemy, enemy.CurrentTarget.position, applyImmediately);
        }

        private static void FacePosition(EnemyAIController enemy, Vector3 position, bool applyImmediately = false)
        {
            float horizontal = position.x - enemy.transform.position.x;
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
            secondAttackThrust?.Cancel();
            melee?.DeactivateCollider();
            enemy.ClearForcedFacingDirection();
            activeState = null;
            hasComboAim = false;
        }

        public void ResetForReuse()
        {
            secondAttackThrust?.Cancel();
            readyAt = 0f;
            activeState = null;
            secondAttack = false;
            hasComboAim = false;
            melee?.DeactivateCollider();
        }

        private void OnDisable() => ResetForReuse();
    }
}
