using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 포탑과 식물 유물이 공통으로 사용하는 NavMesh 바닥 탐색, 적 탐색, 정렬 기준 헬퍼입니다.
    /// </summary>
    public static class PlantPlacementUtility
    {
        public static Vector3 FindAimedLandingPosition(
            Vector3 originPosition,
            Vector3 aimPosition,
            float minimumDeploymentDistance,
            float maximumDeploymentDistance,
            string floorAreaName)
        {
            int areaIndex = string.IsNullOrEmpty(floorAreaName) ? -1 : NavMesh.GetAreaFromName(floorAreaName);
            int floorMask = areaIndex != -1 ? 1 << areaIndex : NavMesh.AllAreas;
            return FindAimedLandingPosition(originPosition, aimPosition, minimumDeploymentDistance, maximumDeploymentDistance, floorMask);
        }

        public static Vector3 FindAimedLandingPosition(
            Vector3 originPosition,
            Vector3 aimPosition,
            float minimumDeploymentDistance,
            float maximumDeploymentDistance,
            int floorMask)
        {
            float maximumDistance = Mathf.Max(0.1f, maximumDeploymentDistance);
            float minimumDistance = Mathf.Clamp(minimumDeploymentDistance, 0f, maximumDistance);
            Vector3 aimOffset = aimPosition - originPosition;
            aimOffset.z = 0f;
            if (aimOffset.sqrMagnitude < 0.0001f) return originPosition;

            Vector3 aimDirection = aimOffset.normalized;
            float targetDistance = Mathf.Clamp(aimOffset.magnitude, minimumDistance, maximumDistance);

            // NavMeshPlus가 굽는 바닥은 캐릭터의 Z와 다를 수 있으므로 먼저 실제 NavMesh 깊이를 구한다.
            if (!NavMesh.SamplePosition(originPosition, out NavMeshHit casterFloorHit,
                Mathf.Max(1f, maximumDistance), floorMask))
            {
                return originPosition;
            }

            for (int i = 0; i < 12; i++)
            {
                float distance = Mathf.Lerp(targetDistance, minimumDistance, i / 11f);
                Vector3 candidate = originPosition + aimDirection * distance;
                Vector3 floorCandidate = candidate;
                floorCandidate.z = casterFloorHit.position.z;
                if (!NavMesh.SamplePosition(floorCandidate, out NavMeshHit hit, 0.2f, floorMask)) continue;

                Vector3 landingPosition = hit.position;
                landingPosition.z = originPosition.z;
                // 벽 가장자리에서 조준선 옆이나 뒤의 바닥으로 위치가 보정되는 것을 막는다.
                if (Vector2.Distance(candidate, landingPosition) > 0.01f) continue;
                float landingDistance = Vector2.Distance(originPosition, landingPosition);
                if (Vector3.Dot(landingPosition - originPosition, aimDirection) > 0f &&
                    landingDistance >= minimumDistance - 0.001f && landingDistance <= maximumDistance + 0.001f)
                {
                    return landingPosition;
                }
            }

            return originPosition;
        }

        public static Transform FindClosestEnemy(Vector3 origin, float radius, Collider2D[] buffer)
        {
            if (buffer == null || buffer.Length == 0 || radius <= 0f) return null;
            int hitCount = Physics2D.OverlapCircleNonAlloc(origin, radius, buffer);
            Transform closestTarget = null;
            float closestDistanceSqr = Mathf.Infinity;
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = buffer[i];
                if (hit == null || !hit.CompareTag("Enemy")) continue;
                IDamageable damageable = hit.GetComponent<IDamageable>();
                if (damageable == null) continue;
                EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy != null && (enemy.isDead || !enemy.gameObject.activeInHierarchy)) continue;

                float distanceSqr = (hit.transform.position - origin).sqrMagnitude;
                if (distanceSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distanceSqr;
                    closestTarget = hit.transform;
                }
            }
            return closestTarget;
        }

        public static Vector3 GetTargetAimCenter(Transform target)
        {
            if (target == null) return Vector3.zero;
            EnemyBase enemy = target.GetComponentInParent<EnemyBase>();
            if (enemy != null && enemy.BodyRenderer != null && enemy.BodyRenderer.sprite != null)
                return enemy.BodyRenderer.bounds.center;
            if (target.TryGetComponent(out Collider2D col))
                return col.bounds.center;
            return target.position;
        }

        public static Vector3 GetTargetFootPosition(Transform target)
        {
            if (target == null) return Vector3.zero;
            EnemyBase enemy = target.GetComponentInParent<EnemyBase>();
            if (enemy != null && enemy.BodyRenderer != null && enemy.BodyRenderer.sprite != null)
            {
                Bounds bounds = enemy.BodyRenderer.bounds;
                return new Vector3(bounds.center.x, bounds.min.y, target.position.z);
            }
            if (target.TryGetComponent(out Collider2D col))
            {
                Bounds bounds = col.bounds;
                return new Vector3(bounds.center.x, bounds.min.y, target.position.z);
            }
            return target.position;
        }

        /// <summary>
        /// 대상이 GroundDepthSorting 등의 외부 SortingGroup 안에 있으면 가장 바깥 SortingGroup의 레이어·순서를 반환합니다.
        /// </summary>
        public static void ResolveVisualSorting(Transform target, out int sortingLayerId, out int sortingOrder)
        {
            sortingLayerId = 0;
            sortingOrder = 5;
            if (target == null) return;

            EnemyBase enemy = target.GetComponentInParent<EnemyBase>();
            SpriteRenderer body = enemy != null ? enemy.BodyRenderer : target.GetComponentInChildren<SpriteRenderer>();
            Transform start = body != null ? body.transform : target;

            SortingGroup outerGroup = FindOutermostSortingGroup(start);
            if (outerGroup != null)
            {
                sortingLayerId = outerGroup.sortingLayerID;
                sortingOrder = outerGroup.sortingOrder;
                return;
            }

            if (body != null)
            {
                sortingLayerId = body.sortingLayerID;
                sortingOrder = body.sortingOrder;
            }
        }

        public static SortingGroup FindOutermostSortingGroup(Transform start)
        {
            SortingGroup outermost = null;
            for (Transform current = start; current != null; current = current.parent)
            {
                if (current.TryGetComponent(out SortingGroup group) && group.enabled)
                {
                    outermost = group;
                }
            }
            return outermost;
        }
    }
}
