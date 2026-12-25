using System.Collections.Generic;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;
using UnityEngine.AI;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>다른 이동 금지 상태를 덮어쓰지 않고 속박 동안 위치만 고정합니다.</summary>
    [DefaultExecutionOrder(1000)]
    public sealed class EnemyMovementLock : MonoBehaviour
    {
        private readonly HashSet<object> sources = new HashSet<object>();
        public bool IsLocked => sources.Count > 0;
        private EnemyAIController ai;
        private NavMeshAgent agent;
        private Rigidbody2D body;
        private RigidbodyConstraints2D previousConstraints;
        private bool previousUpdatePosition;
        private Vector3 anchor;
        private object liftSource;
        private float liftHeight;
        public bool IsSuspended => liftSource != null;

        public void SetLift(object source, float height)
        {
            if (!sources.Contains(source)) return;
            liftSource = source;
            liftHeight = height;
        }

        public void Acquire(object source)
        {
            if (source == null || !sources.Add(source) || sources.Count != 1) return;
            anchor = transform.position;
            ai = GetComponent<EnemyAIController>();
            if (ai != null) ai.MovementLock = this;
            agent = GetComponent<NavMeshAgent>();
            body = GetComponent<Rigidbody2D>();
            ai?.StopMovement();
            if (body != null)
            {
                previousConstraints = body.constraints;
                body.constraints |= RigidbodyConstraints2D.FreezePosition;
                body.velocity = Vector2.zero;
            }
            if (agent != null)
            {
                previousUpdatePosition = agent.updatePosition;
                agent.updatePosition = false;
            }
        }

        public void Release(object source)
        {
            if (!sources.Remove(source)) return;
            if (source == liftSource) ResetLift();
            if (!IsLocked) RestoreMovement();
        }

        // 다른 속박이 함께 걸려 있으면 강제 이동으로 위치 고정을 풀지 않습니다.
        public bool TryDisplace(object source, Vector2 displacement)
        {
            if (sources.Count != 1 || !sources.Contains(source)) return false;
            anchor += (Vector3)displacement;
            PinPosition();
            return true;
        }

        private void LateUpdate()
        {
            if (!IsLocked) return;
            ai?.StopMovement();
            PinPosition();
        }

        private void ResetLift()
        {
            liftSource = null;
            liftHeight = 0f;
            PinPosition();
        }

        private void PinPosition()
        {
            // 점프·비행 등 자체 이동과 물리 밀림도 렌더링 전에 같은 위치에 고정합니다.
            Vector3 position = anchor + Vector3.up * liftHeight;
            transform.position = position;
            if (body != null) { body.position = position; body.velocity = Vector2.zero; }
            // 경로 탐색은 공중 위치가 아닌 착지 지점을 기준으로 유지합니다.
            if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.nextPosition = anchor;
        }

        private void RestoreMovement()
        {
            if (body != null) body.constraints = previousConstraints;
            if (agent != null) agent.updatePosition = previousUpdatePosition;
        }

        private void OnDisable()
        {
            if (IsSuspended) ResetLift();
            if (IsLocked) RestoreMovement();
            sources.Clear();
        }
    }
}
