using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 적을 관통하며 감속해 날아간 뒤 발사자의 현재 위치로 되돌아오는 투사체입니다.
    /// 갈 때와 올 때 각각 같은 적을 한 번씩만 타격합니다.
    /// </summary>
    [DefaultExecutionOrder(100)] // 유도 이동이 정한 방향을 받은 뒤 속력을 적용합니다.
    [RequireComponent(typeof(CollisionObject))]
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(Collider2D))]
    public sealed class ReturningProj : MonoBehaviour, IProjModifier
    {
        [Tooltip("발사 후 멈출 때까지 걸리는 시간(초). 최대 거리는 발사 속도 x 시간 / 2입니다.")]
        [SerializeField, Min(0.05f)] private float outboundTime = 0.75f;
        [Tooltip("되돌아올 때의 초당 가속도")]
        [SerializeField, Min(1f)] private float returnAcceleration = 45f;
        [Tooltip("되돌아올 때의 최고 속도. 플레이어 이동 속도보다 충분히 빨라야 합니다.")]
        [SerializeField, Min(1f)] private float maxReturnSpeed = 24f;
        [Tooltip("발사자와 이 거리 안에 들어오면 회수합니다.")]
        [SerializeField, Min(0.05f)] private float catchRadius = 0.4f;
        [Tooltip("회수하지 못한 투사체를 정리할 최대 시간(초)")]
        [SerializeField, Min(0.1f)] private float maxLifetime = 5f;

        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private Rigidbody2D rb;
        private Collider2D hitCollider;
        private CollisionObject collisionObject;
        private Vector2 direction;
        private float launchSpeed;
        private float returnSpeed;
        private float elapsed;
        private bool returnRequested;
        private float pace = 1f;
        private Transform returnTarget;

        public bool IsReturning { get; private set; }
        /// <summary>회수되거나 사라져 비행이 끝나면 한 번 알립니다.</summary>
        public event Action<ReturningProj> Finished;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            hitCollider = GetComponent<Collider2D>();
            collisionObject = GetComponent<CollisionObject>();
        }

        private void OnEnable()
        {
            hitTargets.Clear();
            direction = Vector2.zero;
            launchSpeed = returnSpeed = elapsed = 0f;
            returnRequested = IsReturning = false;
            pace = 1f;
            returnTarget = null;
        }

        private void OnDisable() => Finished?.Invoke(this);

        /// <summary>발사 속도를 준 직후 호출합니다. 이동 거리는 유지하고 왕복 속도만 바꿉니다.</summary>
        public void Launch(float speedPace, Transform target)
        {
            pace = Mathf.Max(0.1f, speedPace);
            returnTarget = target;
            launchSpeed = rb.velocity.magnitude * pace;
        }

        /// <summary>벽이나 구조물에 막히면 다음 물리 틱부터 되돌아옵니다.</summary>
        public void RequestReturn() => returnRequested = true;

        /// <summary>돌아오는 동안의 벽과, 같은 구간에서 이미 맞힌 적은 무시합니다.</summary>
        public bool ShouldIgnoreHit(IDamageable enemy)
        {
            if (enemy == null) return IsReturning;
            return !hitTargets.Add(enemy);
        }

        public bool OnHit(Collider2D target)
        {
            if (!CollisionObject.IsEnemyCollider(target)) RequestReturn();
            return true;
        }

        private void FixedUpdate()
        {
            elapsed += Time.fixedDeltaTime;
            if (elapsed >= maxLifetime)
            {
                collisionObject.ReturnToPool();
                return;
            }

            if (IsReturning) FlyBack();
            else FlyOut();
        }

        private void FlyOut()
        {
            // 튕김·유도가 바꾼 방향은 유지하고 속력만 줄입니다.
            if (rb.velocity.sqrMagnitude > 0.0001f)
            {
                direction = rb.velocity.normalized;
                if (launchSpeed <= 0f) launchSpeed = rb.velocity.magnitude;
            }

            float progress = elapsed * pace / outboundTime;
            if (returnRequested || progress >= 1f)
            {
                BeginReturn();
                return;
            }
            rb.velocity = direction * (launchSpeed * (1f - progress));
        }

        private void BeginReturn()
        {
            IsReturning = true;
            hitTargets.Clear();
            // 두 컴포넌트는 다음 발사 때 다시 설정되므로 돌아오는 동안만 꺼 둡니다.
            if (TryGetComponent(out HomingProj homing)) homing.enabled = false;
            if (TryGetComponent(out BounceModifier bounce)) bounce.enabled = false;
            // 방향을 바꾸는 순간 겹쳐 있는 적도 다시 맞도록 접촉을 새로 시작합니다.
            hitCollider.enabled = false;
            hitCollider.enabled = true;
            FlyBack();
        }

        private void FlyBack()
        {
            Transform owner = collisionObject.ProjectileOwner;
            if (owner == null || !owner.gameObject.activeInHierarchy)
            {
                collisionObject.ReturnToPool();
                return;
            }

            Vector3 destination = returnTarget != null ? returnTarget.position : owner.position;
            Vector2 toOwner = (Vector2)destination - rb.position;
            float distance = toOwner.magnitude;
            returnSpeed = Mathf.Min(maxReturnSpeed * pace, returnSpeed + returnAcceleration * pace * pace * Time.fixedDeltaTime);
            if (distance <= catchRadius)
            {
                collisionObject.ReturnToPool();
                return;
            }
            // 한 물리 틱에 발사자를 지나쳐 맴돌지 않도록 이동량을 남은 거리로 제한합니다.
            rb.velocity = toOwner / distance * Mathf.Min(returnSpeed, distance / Time.fixedDeltaTime);
        }
    }
}
