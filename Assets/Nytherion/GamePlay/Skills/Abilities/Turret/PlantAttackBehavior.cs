using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Rendering;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 공격 부품 실행 시 전달되는 컨텍스트입니다.
    /// 다른 식물(예: 거울 난초)이 위치·피해 배율·이펙트 그림을 바꿔 같은 공격 부품을 실행할 수 있습니다.
    /// </summary>
    public struct PlantAttackContext
    {
        public Transform Owner;
        public Transform SourceTransform;
        public SpriteRenderer SourceRenderer;
        public Vector3 FireWorldPosition;
        public Transform Target;
        public Vector3 TargetAimPosition;
        public Vector3 TargetFootPosition;
        public int FallbackSortingLayerId;
        public int FallbackSortingOrder;
        public float Damage;
        public float Range;
        public float EffectSizeMultiplier;
        public LayerMask ObstacleLayers;
        public bool RenderBehindSource;
        public Sprite[] EffectSpriteOverride;
        public GameObject EffectPrefabOverride;
        public ObjectPoolManager Pool;
    }

    /// <summary>
    /// 식물이 공격을 실행했을 때 발행하는 이벤트 정보입니다.
    /// </summary>
    public readonly struct PlantAttackEventArgs
    {
        public readonly PlantTurretController SourcePlant;
        public readonly PlantTurretData PlantData;
        public readonly PlantAttackBehavior Behavior;
        public readonly PlantAttackContext Context;

        public PlantAttackEventArgs(
            PlantTurretController sourcePlant,
            PlantTurretData plantData,
            PlantAttackBehavior behavior,
            PlantAttackContext context)
        {
            SourcePlant = sourcePlant;
            PlantData = plantData;
            Behavior = behavior;
            Context = context;
        }
    }

    /// <summary>
    /// 식물의 공격 방식(투사체, 적 발밑 소환, 빛줄기 등)을 교체 가능한 부품으로 분리한 기반 클래스입니다.
    /// </summary>
    [Serializable]
    public abstract class PlantAttackBehavior
    {
        public abstract void Execute(in PlantAttackContext context);
    }

    /// <summary>
    /// 새싹 등 투사체를 발사하는 공격 부품입니다.
    /// </summary>
    [Serializable]
    public sealed class PlantProjectileAttackBehavior : PlantAttackBehavior
    {
        public GameObject projectilePrefab;
        public string projectilePoolTag = "RootiSeedProjectile";
        public Sprite[] projectileFrames;
        [Min(1f)] public float projectileFps = 16f;
        [Min(0.1f)] public float projectileSpeed = 5f;
        [Min(0.05f)] public float projectileScale = 1f;
        public bool applyEffectSizeMultiplier = true;
        public bool alignHitEffectToTravelDirection = true;

        public override void Execute(in PlantAttackContext context)
        {
            ObjectPoolManager pool = context.Pool != null ? context.Pool : ObjectPoolManager.Instance;
            GameObject prefab = context.EffectPrefabOverride != null ? context.EffectPrefabOverride : projectilePrefab;
            if (pool == null || (prefab == null && string.IsNullOrEmpty(projectilePoolTag))) return;

            Vector2 offset = context.TargetAimPosition - context.FireWorldPosition;
            Vector2 direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.right;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle);

            GameObject projectile = prefab != null
                ? pool.SpawnFromPool(prefab, context.FireWorldPosition, rotation)
                : pool.SpawnFromPool(projectilePoolTag, context.FireWorldPosition, rotation);
            if (projectile == null) return;

            float sizeMultiplier = applyEffectSizeMultiplier ? Mathf.Max(0.01f, context.EffectSizeMultiplier) : 1f;
            float finalScale = Mathf.Max(0.01f, projectileScale) * sizeMultiplier;
            projectile.transform.localScale = new Vector3(finalScale, finalScale, 1f);

            Sprite[] animFrames = context.EffectSpriteOverride != null && context.EffectSpriteOverride.Length > 0
                ? context.EffectSpriteOverride
                : projectileFrames;
            if (animFrames != null && animFrames.Length > 0)
            {
                projectile.TryGetComponent(out Animator anim);
                if (!projectile.TryGetComponent(out PlantProjectileFrameAnimator frameAnim))
                    frameAnim = projectile.AddComponent<PlantProjectileFrameAnimator>();
                frameAnim.Begin(animFrames, projectileFps, anim);
            }

            if (projectile.TryGetComponent(out Rigidbody2D rb))
                rb.velocity = direction * projectileSpeed;
            if (projectile.TryGetComponent(out IProj projController))
                projController.SetSpeed(projectileSpeed);

            if (projectile.TryGetComponent(out CollisionObject collision))
            {
                if (string.IsNullOrEmpty(collision.poolTag))
                    collision.poolTag = prefab != null ? prefab.name : projectilePoolTag;
                collision.Configure(context.Damage, null, 0f, null, CombatModifierSnapshot.Empty, true);
                collision.DisableAllProjModifiers();
                collision.ConfigureObstacleCollision(context.ObstacleLayers);
                collision.effectSizeMultiplier = sizeMultiplier;
                collision.alignHitEffectToIncomingDirection = alignHitEffectToTravelDirection;
                if (context.Owner != null) collision.SetProjectileOwner(context.Owner);
            }

            if (projectile.TryGetComponent(out ProjDistanceLimit distanceLimit)) distanceLimit.enabled = false;
            if (projectile.TryGetComponent(out ProjCameraBoundsLimit cameraLimit)) cameraLimit.enabled = false;
            if (projectile.TryGetComponent(out BounceModifier bounce)) bounce.enabled = false;

            if (projectile.TryGetComponent(out SpriteRenderer projectileRenderer))
            {
                PlantPlacementUtility.ResolveVisualSorting(context.SourceTransform, out int layerId, out int order);
                projectileRenderer.sortingLayerID = layerId;
                projectileRenderer.sortingOrder = order + 1;
                // 180도 회전한 투사체 그림의 위아래를 바로 세웁니다.
                projectileRenderer.flipY = direction.x < 0f;
            }
        }
    }

    /// <summary>
    /// 네펜데스처럼 대상 발밑에 소환체를 띄워 아래에서 무는 공격 부품입니다.
    /// </summary>
    [Serializable]
    public sealed class PlantGroundSummonAttackBehavior : PlantAttackBehavior
    {
        public GameObject summonPrefab;
        public string summonPoolTag = "NepenthesSummonVFX";
        public Sprite[] summonFrames;
        [Min(1f)] public float summonFps = 1000f / 60f;
        [Min(0)] public int damageFrameIndex = 6;

        public GameObject biteHitPrefab;
        public string biteHitPoolTag = "NepenthesBiteHitVFX";
        public Sprite[] biteHitFrames;
        [Min(1f)] public float biteHitFps = 16f;
        public float biteHitYOffset = 0.41f;

        public override void Execute(in PlantAttackContext context)
        {
            ObjectPoolManager pool = context.Pool != null ? context.Pool : ObjectPoolManager.Instance;
            GameObject prefab = context.EffectPrefabOverride != null ? context.EffectPrefabOverride : summonPrefab;
            Sprite[] frames = context.EffectSpriteOverride != null && context.EffectSpriteOverride.Length > 0
                ? context.EffectSpriteOverride
                : summonFrames;
            if (pool == null || prefab == null || frames == null || frames.Length == 0) return;

            Vector3 footPosition;
            int sortingLayerId;
            int targetSortingOrder;
            if (context.Target != null)
            {
                footPosition = PlantPlacementUtility.GetTargetFootPosition(context.Target);
                PlantPlacementUtility.ResolveVisualSorting(context.Target, out sortingLayerId, out targetSortingOrder);
            }
            else
            {
                footPosition = context.TargetFootPosition;
                sortingLayerId = context.FallbackSortingLayerId;
                targetSortingOrder = context.FallbackSortingOrder > 0
                    ? context.FallbackSortingOrder
                    : GroundDepthSorting.WorldOrder;
            }

            GameObject instance = pool.SpawnFromPool(prefab, footPosition, Quaternion.identity, 4);
            if (instance == null) return;

            if (!instance.TryGetComponent(out PlantGroundSummonVFX vfx))
                vfx = instance.AddComponent<PlantGroundSummonVFX>();

            string resolvedSummonTag = string.IsNullOrEmpty(summonPoolTag) ? prefab.name : summonPoolTag;
            string resolvedBiteTag = string.IsNullOrEmpty(biteHitPoolTag) && biteHitPrefab != null
                ? biteHitPrefab.name
                : biteHitPoolTag;

            vfx.Begin(
                context.Target,
                footPosition,
                sortingLayerId,
                targetSortingOrder,
                context.Damage,
                frames,
                summonFps,
                damageFrameIndex,
                biteHitPrefab,
                resolvedBiteTag,
                biteHitFrames,
                biteHitFps,
                biteHitYOffset,
                pool,
                resolvedSummonTag);
        }
    }

    /// <summary>
    /// 해바라기처럼 발사 순간 경로의 모든 적을 관통하고 벽에서 그림과 판정을 같은 길이로 자르는 빛줄기 공격 부품입니다.
    /// </summary>
    [Serializable]
    public sealed class PlantBeamAttackBehavior : PlantAttackBehavior
    {
        private static readonly RaycastHit2D[] BeamHitBuffer = new RaycastHit2D[32];
        private static readonly HashSet<IDamageable> DamagedTargets = new HashSet<IDamageable>();

        public GameObject beamPrefab;
        public string beamPoolTag = "SunflowerBeamVFX";
        public Sprite[] beamFrames;
        [Min(1f)] public float beamFps = 1000f / 60f;
        [Min(0.05f)] public float beamBaseWidth = 0.5f;
        public bool applyWidthSizeMultiplier = true;

        public GameObject hitPrefab;
        public string hitPoolTag = "SunflowerHitVFX";
        public Sprite[] hitFrames;
        [Min(1f)] public float hitFps = 1000f / 60f;
        [Min(0f)] public float maxHitDelay = 0.13f;

        public override void Execute(in PlantAttackContext context)
        {
            ObjectPoolManager pool = context.Pool != null ? context.Pool : ObjectPoolManager.Instance;
            Vector3 origin = context.FireWorldPosition;
            Vector2 offset = context.TargetAimPosition - origin;
            Vector2 direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.right;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

            // 빛의 길이와 사거리는 공격 크기 배율의 영향을 받지 않으며 벽에서 정확히 자릅니다.
            float maxLength = Mathf.Max(0.1f, context.Range);
            RaycastHit2D wallHit = Physics2D.Raycast(origin, direction, maxLength, context.ObstacleLayers);
            float beamLength = wallHit.collider != null ? Mathf.Max(0.05f, wallHit.distance) : maxLength;

            float widthMultiplier = applyWidthSizeMultiplier ? Mathf.Max(0.01f, context.EffectSizeMultiplier) : 1f;
            float hitWidth = Mathf.Max(0.05f, beamBaseWidth) * widthMultiplier;

            PlantPlacementUtility.ResolveVisualSorting(context.SourceTransform, out int sortingLayerId, out int baseOrder);
            int maxEnemyOrder = baseOrder;

            // 발사 순간 경로의 모든 적에게 한 번 피해를 줍니다.
            DamagedTargets.Clear();
            int hitCount = Physics2D.BoxCastNonAlloc(
                origin,
                new Vector2(0.05f, hitWidth),
                angle,
                direction,
                BeamHitBuffer,
                beamLength);

            int beamOrder = Mathf.Max(GroundDepthSorting.WorldOrder, maxEnemyOrder) + 1;
            int hitOrder = context.RenderBehindSource ? beamOrder + 2 : beamOrder + 1;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = BeamHitBuffer[i].collider;
                if (col == null || !col.CompareTag("Enemy")) continue;
                IDamageable damageable = col.GetComponent<IDamageable>();
                if (damageable == null || !DamagedTargets.Add(damageable)) continue;

                EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy != null && (enemy.isDead || !enemy.gameObject.activeInHierarchy)) continue;

                // 처치로 그림이 꺼지기 전에 빛이 들어간 쪽 윤곽의 접촉점을 먼저 구합니다.
                Vector2 hitPoint = ResolveHitPoint(col, origin, direction, beamLength, out Transform hitAnchor);
                PlantPlacementUtility.ResolveVisualSorting(col.transform, out int enemyLayerId, out int enemyOrder);
                if (enemyOrder > maxEnemyOrder) maxEnemyOrder = enemyOrder;

                damageable.TakeDamage(context.Damage);

                if (pool != null && hitPrefab != null && hitFrames != null && hitFrames.Length > 0)
                {
                    float dist = Vector2.Distance(origin, hitPoint);
                    float delay = Mathf.Clamp01(dist / maxLength) * maxHitDelay;
                    GameObject hitObj = pool.SpawnFromPool(hitPrefab, hitPoint, Quaternion.identity, 6);
                    if (hitObj != null)
                    {
                        if (!hitObj.TryGetComponent(out PlantPooledFrameVFX hitVfx))
                            hitVfx = hitObj.AddComponent<PlantPooledFrameVFX>();
                        string resolvedHitTag = string.IsNullOrEmpty(hitPoolTag) ? hitPrefab.name : hitPoolTag;
                        hitVfx.Begin(
                            hitFrames,
                            hitFps,
                            delay,
                            enemyLayerId,
                            Mathf.Max(hitOrder, enemyOrder + 2),
                            Vector3.one,
                            Quaternion.identity,
                            pool,
                            resolvedHitTag);
                        if (hitObj.TryGetComponent(out PooledVFXAnimationEvent contactEffect))
                        {
                            contactEffect.AlignToTravelDirection(direction);
                            contactEffect.FollowContact(hitAnchor, hitPoint);
                        }
                    }
                }
            }
            DamagedTargets.Clear();

            beamOrder = Mathf.Max(GroundDepthSorting.WorldOrder, maxEnemyOrder) + 1;

            GameObject resolvedBeamPrefab = context.EffectPrefabOverride != null ? context.EffectPrefabOverride : beamPrefab;
            Sprite[] frames = context.EffectSpriteOverride != null && context.EffectSpriteOverride.Length > 0
                ? context.EffectSpriteOverride
                : beamFrames;
            if (pool == null || resolvedBeamPrefab == null || frames == null || frames.Length == 0) return;

            GameObject beamObj = pool.SpawnFromPool(resolvedBeamPrefab, origin, Quaternion.Euler(0f, 0f, angle), 4);
            if (beamObj == null) return;

            if (!beamObj.TryGetComponent(out PlantBeamVFX beamVfx))
                beamVfx = beamObj.AddComponent<PlantBeamVFX>();

            string resolvedBeamTag = string.IsNullOrEmpty(beamPoolTag) ? resolvedBeamPrefab.name : beamPoolTag;
            beamVfx.Begin(
                frames,
                beamFps,
                beamLength,
                widthMultiplier,
                sortingLayerId,
                beamOrder,
                pool,
                resolvedBeamTag);

            if (context.RenderBehindSource && context.SourceTransform != null &&
                context.SourceTransform.TryGetComponent(out PlantTurretController sourceController))
            {
                float beamDuration = frames.Length / Mathf.Max(1f, beamFps);
                sourceController.BoostSortingAboveBeam(beamOrder + 1, beamDuration);
            }
        }

        private Vector2 ResolveHitPoint(Collider2D target, Vector2 origin, Vector2 direction, float beamLength, out Transform anchor)
        {
            anchor = null;
            Vector2 center = PlantPlacementUtility.GetTargetAimCenter(target.transform);
            if (hitPrefab == null || !hitPrefab.TryGetComponent(out PooledVFXAnimationEvent contactSettings)) return center;

            // 빛줄기 중심선에서 대상과 가장 가까운 점을 기준으로 보이는 윤곽의 맞은 면을 찾습니다.
            float along = Mathf.Clamp(Vector2.Dot(center - origin, direction), 0f, beamLength);
            Vector2 contact = contactSettings.GetVisibleContactPoint(target, origin + direction * along, direction, out anchor);
            // 식물과 겹친 적은 윤곽이 발사 위치 뒤에 있을 수 있으므로 빛줄기 안쪽으로 되돌립니다.
            float contactAlong = Vector2.Dot(contact - origin, direction);
            return contact + direction * (Mathf.Clamp(contactAlong, 0f, beamLength) - contactAlong);
        }
    }
}
