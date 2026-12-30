using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Dungeon;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>근접 공격과 검기가 함께 쓰는 대상 판별과 벽 가림 검사입니다.</summary>
    internal static class MeleeHitFilter
    {
        private static int wallMask = -1;

        internal static bool TryGetTarget(Collider2D collision, out IDamageable target, out DestructibleObstacle obstacle)
        {
            target = null;
            obstacle = null;
            if (collision == null) return false;

            IDamageable candidate = collision.GetComponentInParent<IDamageable>();
            if (candidate == null) return false;

            if (candidate is DestructibleObstacle destructible)
            {
                if (destructible.IsBroken) return false;
                target = candidate;
                obstacle = destructible;
                return true;
            }

            if (candidate is BossWitchIcePillarHazard pillar)
            {
                if (!pillar.CanTakeHit || !pillar.IsAttackHitbox(collision)) return false;
                target = candidate;
                return true;
            }

            if (!CollisionObject.IsEnemyCollider(collision)) return false;
            if (candidate is EnemyBase enemy && enemy.isDead) return false;

            target = candidate;
            return true;
        }

        internal static bool IsBehindWall(Vector2 origin, Vector2 point, Collider2D target)
        {
            if (wallMask < 0) wallMask = LayerMask.GetMask("Wall");
            if (wallMask == 0) return false;

            RaycastHit2D wall = Physics2D.Linecast(origin, point, wallMask);
            // 벽에 붙어 선 상태에서 시작점이 벽과 겹친 경우는 막힌 것으로 보지 않습니다.
            return wall.collider != null && wall.collider != target && !wall.collider.isTrigger && wall.fraction > 0f;
        }

        /// <summary>쏘는 방향으로 처음 막히는 벽까지의 거리를 구합니다. IsBehindWall과 같은 기준을 씁니다.</summary>
        internal static bool TryGetWallDistance(Vector2 origin, Vector2 direction, float maxDistance, out float distance)
        {
            distance = maxDistance;
            if (wallMask < 0) wallMask = LayerMask.GetMask("Wall");
            if (wallMask == 0) return false;

            RaycastHit2D wall = Physics2D.Raycast(origin, direction, maxDistance, wallMask);
            if (wall.collider == null || wall.collider.isTrigger || wall.fraction <= 0f) return false;
            distance = wall.distance;
            return true;
        }
    }
}
