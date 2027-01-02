using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    [DisallowMultipleComponent]
    public class PooledVFXAnimationEvent : MonoBehaviour
    {
        [SerializeField] private string poolTag;
        [SerializeField] private string[] animationStates;
        [Tooltip("이미지 오른쪽이 탄환의 진행 방향을 향하고, 왼쪽 공격에서도 위아래를 유지합니다.")]
        [SerializeField] private bool useUprightTravelDirection;
        [Tooltip("윤곽 접촉점을 대상 안쪽으로 더 이동할 픽셀 수입니다. 대상 스프라이트의 픽셀 크기를 기준으로 합니다.")]
        [SerializeField, Min(0f)] private float additionalContactInsetPixels;
        [Tooltip("타격 이펙트의 무작위 회전과 크기 변화를 끕니다. 방향 정렬을 쓰지 않으면 항상 똑바로 섭니다.")]
        [SerializeField] private bool disableRandomTransform;
        private Animator effectAnimator;
        private Transform contactTarget;
        private Vector3 localContactPoint;
        private static readonly List<Vector2> ContactOutline = new List<Vector2>();

        public bool UseUprightTravelDirection => useUprightTravelDirection;
        public bool DisableRandomTransform => disableRandomTransform;

        public Vector2 GetVisibleContactPoint(Collider2D target, Vector2 fallback, Vector2 direction, out Transform anchor)
        {
            anchor = null;
            EnemyBase enemy = target.GetComponentInParent<EnemyBase>();
            SpriteRenderer renderer = enemy != null ? enemy.BodyRenderer : null;
            if (renderer == null) renderer = target.GetComponentInParent<SpriteRenderer>();
            if (renderer == null) renderer = target.GetComponentInChildren<SpriteRenderer>();
            if (renderer == null || renderer.sprite == null || !renderer.enabled) return fallback;
            anchor = renderer.transform;
            Sprite sprite = renderer.sprite;
            direction = direction.normalized;
            if (direction.sqrMagnitude < 0.000001f) return fallback;

            float span = renderer.bounds.size.magnitude + Vector2.Distance(fallback, renderer.bounds.center) + 1f;
            Vector2 origin = fallback - direction * span;
            float firstIntersection = float.PositiveInfinity;
            float nearestDistance = float.PositiveInfinity;
            Vector2 nearest = fallback;
            int shapeCount = sprite.GetPhysicsShapeCount();
            for (int shape = 0; shape < Mathf.Max(1, shapeCount); shape++)
            {
                ContactOutline.Clear();
                if (shapeCount > 0) sprite.GetPhysicsShape(shape, ContactOutline);
                else
                {
                    Bounds bounds = HolyVisibleSpriteBounds.GetLocalBounds(sprite);
                    ContactOutline.Add(new Vector2(bounds.min.x, bounds.min.y));
                    ContactOutline.Add(new Vector2(bounds.max.x, bounds.min.y));
                    ContactOutline.Add(new Vector2(bounds.max.x, bounds.max.y));
                    ContactOutline.Add(new Vector2(bounds.min.x, bounds.max.y));
                }
                for (int i = 0; i < ContactOutline.Count; i++)
                {
                    Vector2 a = ToWorld(renderer, ContactOutline[i]);
                    Vector2 b = ToWorld(renderer, ContactOutline[(i + 1) % ContactOutline.Count]);
                    Vector2 edge = b - a;
                    Vector2 closest = a + edge * Mathf.Clamp01(Vector2.Dot(fallback - a, edge) / Mathf.Max(edge.sqrMagnitude, 0.000001f));
                    float distance = (fallback - closest).sqrMagnitude;
                    if (distance < nearestDistance) { nearestDistance = distance; nearest = closest; }
                    float denominator = Cross(direction, edge);
                    if (Mathf.Abs(denominator) < 0.000001f) continue;
                    float alongRay = Cross(a - origin, edge) / denominator;
                    float alongEdge = Cross(a - origin, direction) / denominator;
                    if (alongRay >= 0f && alongRay < firstIntersection && alongEdge >= 0f && alongEdge <= 1f)
                        firstIntersection = alongRay;
                }
            }
            bool intersects = !float.IsPositiveInfinity(firstIntersection);
            Vector2 contact = intersects ? origin + direction * firstIntersection : nearest;
            Vector2 inward = intersects ? direction : ((Vector2)renderer.bounds.center - contact).normalized;
            // 물리 윤곽은 한 픽셀 겹칩니다. 윤곽이 없는 스프라이트는 메시 외곽의
            // 여유 픽셀까지 포함될 수 있으므로 세 픽셀 안쪽에 접촉면을 둡니다.
            float pixel = Mathf.Min(Mathf.Abs(renderer.transform.lossyScale.x), Mathf.Abs(renderer.transform.lossyScale.y)) / sprite.pixelsPerUnit;
            return contact + inward * pixel * ((shapeCount > 0 ? 1f : 3f) + Mathf.Max(0f, additionalContactInsetPixels));
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static Vector2 ToWorld(SpriteRenderer renderer, Vector2 point)
        {
            if (renderer.flipX) point.x = -point.x;
            if (renderer.flipY) point.y = -point.y;
            return renderer.transform.TransformPoint(point);
        }

        public void FollowContact(Transform target, Vector3 position)
        {
            contactTarget = target;
            if (target != null) localContactPoint = target.InverseTransformPoint(position);
        }

        private void LateUpdate()
        {
            if (contactTarget == null) return;
            if (!contactTarget.gameObject.activeInHierarchy) { contactTarget = null; return; }
            transform.position = contactTarget.TransformPoint(localContactPoint);
        }

        private void OnDisable() => contactTarget = null;

        public void AlignToTravelDirection(Vector2 direction, bool mirrored = false)
        {
            if (!useUprightTravelDirection || direction.sqrMagnitude < 0.000001f) return;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            if (TryGetComponent<SpriteRenderer>(out var renderer)) renderer.flipY = (direction.x < 0f) != mirrored;
        }

        private void Awake()
        {
            effectAnimator = GetComponent<Animator>();
            if (string.IsNullOrEmpty(poolTag))
            {
                poolTag = gameObject.name.Replace("(Clone)", "").Trim();
            }
        }

        private void OnEnable()
        {
            contactTarget = null;
            if (effectAnimator == null || effectAnimator.runtimeAnimatorController == null) return;
            // 풀에서 재사용할 때도 마지막 상태가 남지 않도록 처음부터 재생합니다.
            effectAnimator.Rebind();
            if (animationStates != null && animationStates.Length > 0)
            {
                // 풀에서 꺼낼 때마다 타격 애니메이션을 같은 확률로 선택합니다.
                string state = animationStates[Random.Range(0, animationStates.Length)];
                effectAnimator.Play(state, 0, 0f);
            }
            else effectAnimator.Play(0, 0, 0f);
            effectAnimator.Update(0f);
        }

        public void AnimationFinished()
        {
            if (ObjectPoolManager.Instance != null && !string.IsNullOrEmpty(poolTag))
            {
                ObjectPoolManager.Instance.ReturnToPool(poolTag, gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
