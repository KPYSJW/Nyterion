using System.Collections.Generic;
using Nytherion.Core.Systems;
using Nytherion.GamePlay.Combat;
using UnityEngine;
using Nytherion.Data.ScriptableObjects.Enemy;
using UnityEngine.AI;

namespace Nytherion.GamePlay.Characters.Enemy
{
    [DisallowMultipleComponent]
    public sealed class SharkThrustMovement : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float startDelay = 2f / 12f;
        [SerializeField, Min(0f)] private float distance = 1.2f;
        [SerializeField, Min(0.01f)] private float duration = 0.2f;
        [SerializeField, Min(0f)] private float wallPadding = 0.03f;
        [SerializeField] private LayerMask blockingLayers = (1 << 9) | (1 << 11) | (1 << 13);
        private readonly List<RaycastHit2D> wallHits = new List<RaycastHit2D>(16);
        private EnemyAIController enemy;
        private EnemyBase owner;
        private EnemyMovementLock movementLock;
        private Collider2D bodyCollider;
        private NavMeshAgent controlledAgent;
        private Rigidbody2D controlledBody;
        private Vector3 bodyToAgentOffset;
        private Vector2 direction, start;
        private float remainingTime;
        private float travelDistance;
        private float travelDuration;
        private string attackState = "Attack2";
        private bool pending, moving, finishNextFixedUpdate, originalUpdatePosition;

        public void Begin(EnemyAIController controller)
        {
            if (controller == null || controller.CurrentTarget == null) { Cancel(); return; }
            Begin(controller, controller.CurrentTarget.position);
        }

        public void Begin(EnemyAIController controller, Vector3 targetPosition)
        {
            Begin(controller, targetPosition, "Attack2", 1f);
        }

        public void Begin(EnemyAIController controller, Vector3 targetPosition,
            string animationState, float distanceMultiplier)
        {
            Cancel();
            if (controller == null || distance <= 0f) return;
            enemy = controller;
            owner = GetComponent<EnemyBase>();
            attackState = animationState;
            travelDuration = Mathf.Max(0.01f, duration);
            if (owner != null && owner.HasElitePattern(EliteAttackPattern.Shark))
            {
                float eliteMultiplier = Mathf.Max(1f, owner.EliteSettings.rangeMultiplier);
                distanceMultiplier *= eliteMultiplier;
                travelDuration *= eliteMultiplier;
            }
            travelDistance = distance * Mathf.Max(0f, distanceMultiplier);
            movementLock = GetComponent<EnemyMovementLock>();
            bodyCollider = GetComponent<Collider2D>();
            if (bodyCollider == null) bodyCollider = GetComponentInChildren<Collider2D>();
            Vector2 aim = (Vector2)(targetPosition - transform.position);
            if (aim.sqrMagnitude <= 0.0001f) { enemy = null; return; }
            direction = aim.normalized;
            // Keep this direction for the whole thrust; the target may dodge sideways.
            controller.SetForcedFacingDirection(direction);
            pending = true;
        }

        private void FixedUpdate()
        {
            if (!pending && !moving) return;
            if (enemy == null || !enemy.isActiveAndEnabled || owner == null || owner.isDead ||
                !owner.isActiveAndEnabled || (movementLock != null && movementLock.IsLocked))
            { Cancel(); return; }
            if (enemy.animator == null || !enemy.animator.isActiveAndEnabled || enemy.animator.layerCount == 0)
            { Cancel(); return; }
            AnimatorStateInfo state = enemy.animator.GetCurrentAnimatorStateInfo(0);
            if (!state.IsName(attackState))
            {
                if (moving) Cancel();
                return;
            }
            if (state.normalizedTime >= 1f) { Cancel(); return; }
            if (pending)
            {
                // Use animation time so slowed windups still line up with the stab frame.
                if (state.normalizedTime * state.length < Mathf.Max(0f, startDelay)) return;
                if (enemy.rb == null || !enemy.rb.simulated || enemy.agent == null ||
                    !enemy.agent.isActiveAndEnabled || !enemy.agent.isOnNavMesh)
                { Cancel(); return; }
                controlledAgent = enemy.agent;
                controlledBody = enemy.rb;
                bodyToAgentOffset = enemy.transform.position - controlledAgent.nextPosition;
                originalUpdatePosition = controlledAgent.updatePosition;
                controlledAgent.updatePosition = false;
                controlledAgent.isStopped = true;
                start = controlledBody.position;
                remainingTime = travelDuration;
                pending = false;
                moving = true;
            }
            if (controlledBody == null || !controlledBody.simulated || controlledAgent == null ||
                !controlledAgent.isActiveAndEnabled || !controlledAgent.isOnNavMesh)
            { Cancel(); return; }

            // A MovePosition request completes in physics; read its result on the next fixed step.
            SyncNavigation();
            float traveled = Mathf.Max(0f, Vector2.Dot(controlledBody.position - start, direction));
            float remaining = Mathf.Max(0f, travelDistance - traveled);
            if (finishNextFixedUpdate || remainingTime <= 0f || remaining <= 0.001f)
            { Cancel(); return; }
            float stepTime = Mathf.Min(Time.fixedDeltaTime, remainingTime);
            float requested = Mathf.Min(travelDistance / travelDuration * stepTime, remaining);
            float safe = SafeMoveDistance(requested);
            if (safe <= 0.001f) { Cancel(); return; }
            controlledBody.MovePosition(controlledBody.position + direction * safe);
            remainingTime = Mathf.Max(0f, remainingTime - stepTime);
            finishNextFixedUpdate = safe < requested - 0.001f || requested >= remaining - 0.001f;
        }

        private float SafeMoveDistance(float requested)
        {
            Vector3 destination = WorldPoint(controlledBody.position + direction * requested) - bodyToAgentOffset;
            if (controlledAgent.Raycast(destination, out NavMeshHit edge))
            {
                float available = Vector2.Dot((Vector2)(edge.position - controlledAgent.nextPosition), direction);
                requested = Mathf.Min(requested, Mathf.Max(0f, available - wallPadding));
            }
            if (requested <= 0f || bodyCollider == null || !bodyCollider.enabled) return requested;
            var filter = new ContactFilter2D();
            filter.SetLayerMask(Physics2D.AllLayers);
            filter.useTriggers = false;
            bodyCollider.Cast(direction, filter, wallHits, requested + wallPadding);
            foreach (RaycastHit2D hit in wallHits)
            {
                Collider2D obstacle = hit.collider;
                if (obstacle == null || obstacle.transform.IsChildOf(transform)) continue;
                if (!obstacle.CompareTag(Tags.Wall) &&
                    (blockingLayers.value & (1 << obstacle.gameObject.layer)) == 0) continue;
                requested = Mathf.Min(requested, Mathf.Max(0f, hit.distance - wallPadding));
            }
            return requested;
        }

        private Vector3 WorldPoint(Vector2 point) => new Vector3(point.x, point.y, transform.position.z);

        private void SyncNavigation()
        {
            if (!moving || controlledBody == null || enemy == null) return;
            Vector3 world = WorldPoint(controlledBody.position);
            enemy.transform.position = world;
            if (controlledAgent != null && controlledAgent.isActiveAndEnabled && controlledAgent.isOnNavMesh)
                controlledAgent.nextPosition = world - bodyToAgentOffset;
        }

        public void Cancel()
        {
            if (moving)
            {
                SyncNavigation();
                if (controlledAgent != null) controlledAgent.updatePosition = originalUpdatePosition;
                if (controlledBody != null) controlledBody.velocity = Vector2.zero;
            }
            pending = moving = finishNextFixedUpdate = false;
            controlledAgent = null;
            controlledBody = null;
            enemy = null;
        }

        private void OnDisable() => Cancel();
    }
}
