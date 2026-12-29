using System.Collections.Generic;
using System.Linq;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Combat.Behaviors;
using Nytherion.Data.ScriptableObjects.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    public sealed class SingleAttackCombatBehavior : IEnemyCombatBehavior
    {
        private readonly IReadOnlyList<IAttackBehavior> attackBehaviors;
        private readonly IAttackSelector attackSelector;

        private enum AttackPhase { Ready, Playing, BetweenAttacks, Recovering }
        private AttackPhase phase;
        private IAttackBehavior activeAttack;
        private SharkThrustMovement thrust;
        private int attacksRemaining;
        private float nextActionAt;

        public SingleAttackCombatBehavior(
            IReadOnlyList<IAttackBehavior> attackBehaviors,
            IAttackSelector attackSelector)
        {
            this.attackBehaviors = attackBehaviors;
            this.attackSelector = attackSelector;
        }

        public bool ShouldEnterAttackState(EnemyAIController enemy)
        {
            IAttackBehavior attack = SelectAttack(enemy);
            return attack != null &&
                   attack.AttackCoolDown >= 1f &&
                   attack.IsInAttackRange(enemy.CurrentTarget);
        }

        public void EnterAttackState(EnemyAIController enemy)
        {
            phase = AttackPhase.Ready;
            attacksRemaining = enemy.Owner.HasElitePattern(EliteAttackPattern.MeleeBat) ||
                enemy.Owner.HasElitePattern(EliteAttackPattern.Swordsman) ? enemy.Owner.EliteAttackCount : 1;
            if (enemy.CurrentTarget != null)
            {
                float horizontalDirection = enemy.CurrentTarget.position.x - enemy.transform.position.x;
                if (Mathf.Abs(horizontalDirection) > 0.01f)
                {
                    enemy.SetForcedFacingDirection(new Vector2(horizontalDirection, 0f));
                }
            }

            enemy.StopMovement();
        }

        public void UpdateAttackState(EnemyAIController enemy)
        {
            enemy.StopMovement();
            if (phase == AttackPhase.Recovering)
            {
                if (Time.time >= nextActionAt) enemy.TransitionToState(enemy.chaseState);
                return;
            }
            if (phase == AttackPhase.Playing)
            {
                if (!enemy.IsAnimationFinished("Attack") ||
                    (activeAttack is RangedAttackBehavior ranged && ranged.IsBurstActive)) return;
                (activeAttack as MeleeAttackBehavior)?.DeactivateCollider();
                thrust?.Cancel();
                attacksRemaining--;
                if (attacksRemaining > 0)
                {
                    phase = AttackPhase.BetweenAttacks;
                    nextActionAt = Time.time + Mathf.Max(0.05f, enemy.Owner.EliteSettings.attackInterval);
                    enemy.PlayAnimation("Idle");
                }
                else BeginRecovery(enemy);
                return;
            }
            IAttackBehavior attack = SelectAttack(enemy);
            if (phase == AttackPhase.BetweenAttacks)
            {
                if (Time.time < nextActionAt) return;
                if (attack is MeleeAttackBehavior melee && melee.TryFollowUp(enemy.CurrentTarget))
                {
                    activeAttack = attack;
                    PlayAttack(enemy);
                }
                else BeginRecovery(enemy);
                return;
            }
            if (attack == null || !attack.IsInAttackRange(enemy.CurrentTarget))
            {
                enemy.TransitionToState(enemy.chaseState);
                return;
            }
            if (!attack.TryAttack(enemy.CurrentTarget))
            {
                enemy.TransitionToState(enemy.chaseState);
                return;
            }

            activeAttack = attack;
            PlayAttack(enemy);
        }

        private void PlayAttack(EnemyAIController enemy)
        {
            phase = AttackPhase.Playing;
            if (enemy.Owner.IsElite && enemy.CurrentTarget != null)
                enemy.SetForcedFacingDirection(enemy.CurrentTarget.position - enemy.transform.position);
            enemy.PlayAnimation("Attack", enemy.Owner.IsElite);
            if (enemy.Owner.HasElitePattern(EliteAttackPattern.SwordFish) && enemy.CurrentTarget != null)
            {
                thrust = enemy.GetComponent<SharkThrustMovement>();
                thrust?.Begin(enemy, enemy.CurrentTarget.position, "Attack", enemy.Owner.EliteSettings.rangeMultiplier);
            }
        }

        private void BeginRecovery(EnemyAIController enemy)
        {
            if (!enemy.Owner.IsElite)
            {
                enemy.TransitionToState(enemy.chaseState);
                return;
            }
            phase = AttackPhase.Recovering;
            nextActionAt = Time.time + Mathf.Max(0f, enemy.Owner.EliteSettings.recoveryDuration);
            enemy.PlayAnimation("Idle");
        }

        public void ExitAttackState(EnemyAIController enemy)
        {
            ResetForReuse();
            enemy.ClearForcedFacingDirection();
        }

        public void ResetForReuse()
        {
            (activeAttack as MeleeAttackBehavior)?.DeactivateCollider();
            thrust?.Cancel();
            thrust = null;
            activeAttack = null;
            phase = AttackPhase.Ready;
            attacksRemaining = 0;
            nextActionAt = 0f;
        }

        private IAttackBehavior SelectAttack(EnemyAIController enemy)
        {
            if (enemy == null || enemy.CurrentTarget == null || attackBehaviors == null)
                return null;

            if (attackSelector != null)
            {
                return attackSelector.SelectAttackBehavior(
                    enemy.transform,
                    enemy.CurrentTarget,
                    attackBehaviors);
            }

            return attackBehaviors.FirstOrDefault();
        }
    }
}
