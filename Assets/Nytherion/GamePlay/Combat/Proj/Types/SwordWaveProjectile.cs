using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Dungeon;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 직선으로 날아가며 적을 관통하고, 벽이나 최대 거리에 닿으면 소멸 프레임을 재생한 뒤 풀로 돌아가는 검기입니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SwordWaveProjectile : MonoBehaviour
    {
        private const float PixelsPerUnit = 32f;

        private enum Phase
        {
            Inactive,
            Flying,
            Vanishing
        }

        [Serializable]
        public sealed class TierFrames
        {
            [Tooltip("비행 중 반복 재생할 프레임")]
            public Sprite[] fly;
            [Tooltip("멈춘 뒤 한 번 재생할 소멸 프레임")]
            public Sprite[] vanish;
        }

        [Header("프레임")]
        [SerializeField] private TierFrames commonFrames;
        [SerializeField] private TierFrames epicFrames;
        [SerializeField] private TierFrames legendaryFrames;
        [Tooltip("비행 프레임 한 장당 표시 시간(초)")]
        [SerializeField, Min(0.005f)] private float flyFrameTime = 0.05f;
        [Tooltip("소멸 프레임 한 장당 표시 시간(초)")]
        [SerializeField, Min(0.005f)] private float vanishFrameTime = 0.04f;

        [Header("이동")]
        [Tooltip("초당 이동 거리(월드 단위)")]
        [SerializeField, Min(0.1f)] private float speed = 14f;
        [Tooltip("최대 비행 거리(월드 단위)")]
        [SerializeField, Min(0.1f)] private float maxDistance = 10f;

        [Header("판정")]
        [Tooltip("피해 판정 박스의 길이(x)와 폭(y)(픽셀)")]
        [SerializeField] private Vector2 hitSize = new Vector2(26f, 88f);
        [Tooltip("검기 중심에서 피해 판정 중심까지의 앞쪽 오프셋(픽셀)")]
        [SerializeField] private float hitOffset = 12f;
        [Tooltip("검기 중심에서 벽 검사 지점까지의 앞쪽 오프셋(픽셀)")]
        [SerializeField] private float wallCheckOffset = 18f;
        [Tooltip("벽 검사에 쓸 원 반지름(픽셀)")]
        [SerializeField, Min(0f)] private float wallCheckRadius = 8f;
        [Tooltip("적중 시 피격 이펙트 크기 배율")]
        [SerializeField, Min(0.1f)] private float hitEffectScale = 0.8f;

        [Header("크기")]
        [Tooltip("등급과 범위 증가로 커진 만큼 중 검기에 적용할 비율입니다. 0.5면 무기 범위가 40% 커질 때 검기는 20% 커집니다.")]
        [SerializeField, Range(0f, 1f)] private float sizeGrowthRatio = 0.5f;
        [Tooltip("검기의 최대 크기 배율입니다.")]
        [SerializeField, Min(0.1f)] private float maxWaveSize = 1.5f;

        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private Collider2D[] overlapBuffer = new Collider2D[32];
        private RaycastHit2D[] castBuffer = new RaycastHit2D[16];
        private RaycastHit2D[] rayBuffer = new RaycastHit2D[16];

        private SpriteRenderer spriteRenderer;
        private WeaponBase sourceWeapon;
        private GameObject hitEffectPrefab;
        private Sprite[] flyFrames;
        private Sprite[] vanishFrames;

        private Phase phase;
        private Vector2 travelDirection;
        private float travelAngle;
        private float waveDamage;
        private float waveSize = 1f;
        private float traveledDistance;
        private float frameTimer;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Launch(WeaponBase weapon, Vector2 origin, Vector2 direction, float damage, float size, SpriteRenderer sortingSource,
            MeleeElementEffectData elementEffects = null, EquipmentTrait element = EquipmentTrait.None)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

            travelDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            travelAngle = Mathf.Atan2(travelDirection.y, travelDirection.x) * Mathf.Rad2Deg;
            float resolvedSize = size > 1f ? Mathf.Min(1f + (size - 1f) * sizeGrowthRatio, maxWaveSize) : size;
            waveSize = Mathf.Max(0.01f, resolvedSize);
            waveDamage = damage;

            transform.rotation = Quaternion.Euler(0f, 0f, travelAngle);
            transform.localScale = Vector3.one * waveSize;

            sourceWeapon = weapon;
            WeaponData data = weapon != null ? weapon.weaponData : null;
            Rarity rarity = data != null ? data.rarity : Rarity.Common;
            hitEffectPrefab = data != null ? data.hitEffectPrefab : null;

            flyFrames = SelectFlyFrames(rarity);
            vanishFrames = SelectVanishFrames(rarity);
            if (elementEffects != null)
            {
                flyFrames = elementEffects.GetFrames(element, flyFrames);
                vanishFrames = elementEffects.GetFrames(element, vanishFrames);
            }

            if (sortingSource != null && spriteRenderer != null)
            {
                spriteRenderer.sortingLayerID = sortingSource.sortingLayerID;
                spriteRenderer.sortingOrder = sortingSource.sortingOrder + 3;
            }

            hitTargets.Clear();
            traveledDistance = 0f;
            frameTimer = 0f;
            phase = Phase.Flying;

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                if (HasSprites(flyFrames)) spriteRenderer.sprite = flyFrames[0];
            }

            float frontOffset = wallCheckOffset / PixelsPerUnit * waveSize;
            float checkRadius = Mathf.Max(0.001f, wallCheckRadius / PixelsPerUnit * waveSize);
            Vector2 spawnPosition = transform.position;
            Vector2 spawnFront = spawnPosition + travelDirection * frontOffset;
            Vector2 toFront = spawnFront - origin;
            float span = toFront.magnitude;
            Vector2 castDirection = span > 0.0001f ? toFront / span : travelDirection;

            // 손과 검기 앞쪽 사이에 벽이 있으면 벽 앞까지만 두고 바로 소멸합니다.
            if (TryFindBlockingWall(origin, castDirection, checkRadius, span, out float blockedDistance))
            {
                Vector2 clampedPosition = origin + castDirection * blockedDistance - travelDirection * frontOffset;
                transform.position = new Vector3(clampedPosition.x, clampedPosition.y, transform.position.z);
                DealHit(clampedPosition, clampedPosition, 0f);
                if (phase == Phase.Flying) BeginVanish();
            }
        }

        private void Update()
        {
            if (phase == Phase.Flying) UpdateFlying(Time.deltaTime);
            else if (phase == Phase.Vanishing) UpdateVanishing(Time.deltaTime);
        }

        private void UpdateFlying(float deltaTime)
        {
            float remaining = Mathf.Max(0f, maxDistance - traveledDistance);
            float step = Mathf.Min(speed * deltaTime, remaining);
            Vector2 startPosition = transform.position;

            float frontOffset = wallCheckOffset / PixelsPerUnit * waveSize;
            float checkRadius = Mathf.Max(0.001f, wallCheckRadius / PixelsPerUnit * waveSize);
            Vector2 front = startPosition + travelDirection * frontOffset;
            bool hitWall = TryFindBlockingWall(front, travelDirection, checkRadius, step, out float allowedDistance);
            if (hitWall) step = Mathf.Clamp(allowedDistance, 0f, step);

            Vector2 endPosition = startPosition + travelDirection * step;
            transform.position = new Vector3(endPosition.x, endPosition.y, transform.position.z);
            traveledDistance += step;

            DealHit(startPosition, endPosition, step);
            if (phase != Phase.Flying) return;

            if (hitWall || traveledDistance >= maxDistance)
            {
                BeginVanish();
                return;
            }

            if (HasSprites(flyFrames) && spriteRenderer != null)
            {
                frameTimer += deltaTime;
                float interval = Mathf.Max(0.005f, flyFrameTime);
                int index = Mathf.FloorToInt(frameTimer / interval) % flyFrames.Length;
                spriteRenderer.sprite = flyFrames[index];
            }
        }

        private void UpdateVanishing(float deltaTime)
        {
            if (!HasSprites(vanishFrames))
            {
                ReturnToPool();
                return;
            }

            frameTimer += deltaTime;
            float interval = Mathf.Max(0.005f, vanishFrameTime);
            int index = Mathf.FloorToInt(frameTimer / interval);
            if (index >= vanishFrames.Length)
            {
                ReturnToPool();
                return;
            }

            if (spriteRenderer != null) spriteRenderer.sprite = vanishFrames[index];
        }

        private void BeginVanish()
        {
            if (!HasSprites(vanishFrames))
            {
                ReturnToPool();
                return;
            }

            phase = Phase.Vanishing;
            frameTimer = 0f;
            if (spriteRenderer != null) spriteRenderer.sprite = vanishFrames[0];
        }

        private void DealHit(Vector2 startPosition, Vector2 waveCenter, float moveDistance)
        {
            float scaledOffset = hitOffset / PixelsPerUnit * waveSize;
            float scaledLength = Mathf.Max(0.01f, hitSize.x / PixelsPerUnit * waveSize + moveDistance);
            float scaledWidth = Mathf.Max(0.01f, hitSize.y / PixelsPerUnit * waveSize);
            Vector2 boxCenter = startPosition + travelDirection * (scaledOffset + moveDistance * 0.5f);
            Vector2 boxSize = new Vector2(scaledLength, scaledWidth);

            int count;
            do
            {
                count = Physics2D.OverlapBoxNonAlloc(boxCenter, boxSize, travelAngle, overlapBuffer);
                if (count < overlapBuffer.Length) break;
                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
            } while (true);

            try
            {
                for (int i = 0; i < count; i++)
                {
                    Collider2D collision = overlapBuffer[i];
                    // 앞선 타격으로 꺼지거나 파괴된 콜라이더는 건너뜁니다.
                    if (collision == null || !collision.enabled || !collision.gameObject.activeInHierarchy) continue;
                    if (!MeleeHitFilter.TryGetTarget(collision, out IDamageable target, out DestructibleObstacle obstacle)) continue;
                    if (hitTargets.Contains(target)) continue;

                    // 타격으로 콜라이더가 꺼지기 전에 맞은 지점을 구합니다.
                    Vector2 hitPoint = collision.ClosestPoint(waveCenter);
                    if (MeleeHitFilter.IsBehindWall(waveCenter, hitPoint, collision)) continue;

                    hitTargets.Add(target);
                    Vector2 effectPoint = Vector2.Lerp(hitPoint, collision.bounds.center, 0.5f);
                    GameObject effectPrefab = hitEffectPrefab;

                    if (obstacle != null)
                    {
                        obstacle.RegisterHit();
                    }
                    else if (sourceWeapon != null)
                    {
                        sourceWeapon.DealAttackDamage(target, waveDamage, hitPoint);
                        if (sourceWeapon != null) sourceWeapon.ApplyStatusEffects(target);
                    }
                    else
                    {
                        target.TakeDamage(waveDamage);
                    }

                    WeaponVFXHelper.PlayHitEffect(effectPrefab, effectPoint,
                        direction: hitPoint - waveCenter,
                        fixedScale: hitEffectScale);

                    // 피해 이벤트로 검기가 꺼지거나 풀로 돌아간 경우 즉시 중단합니다.
                    if (phase != Phase.Flying) return;
                }
            }
            finally
            {
                Array.Clear(overlapBuffer, 0, count);
            }
        }

        private bool TryFindBlockingWall(Vector2 start, Vector2 direction, float radius, float distance, out float closestDistance)
        {
            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            int count;
            do
            {
                count = Physics2D.CircleCast(start, radius, direction, filter, castBuffer, distance);
                if (count < castBuffer.Length) break;
                Array.Resize(ref castBuffer, castBuffer.Length * 2);
            } while (true);

            bool found = false;
            closestDistance = distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = castBuffer[i];
                if (!IsBlockingWall(hit.collider)) continue;

                float blockedDistance = hit.distance;
                if (hit.distance <= 0f)
                {
                    if (!TryFindCenterlineHit(start, direction, distance + radius, filter, hit.collider, out float rayDistance))
                        continue;
                    blockedDistance = Mathf.Max(0f, rayDistance - radius);
                }

                if (!found || blockedDistance < closestDistance)
                {
                    closestDistance = blockedDistance;
                    found = true;
                }
            }

            Array.Clear(castBuffer, 0, count);
            return found;
        }

        private bool TryFindCenterlineHit(Vector2 start, Vector2 direction, float length,
            ContactFilter2D filter, Collider2D wallCollider, out float closestRayDistance)
        {
            if (wallCollider.OverlapPoint(start))
            {
                closestRayDistance = 0f;
                return true;
            }

            int count;
            do
            {
                count = Physics2D.Raycast(start, direction, filter, rayBuffer, length);
                if (count < rayBuffer.Length) break;
                Array.Resize(ref rayBuffer, rayBuffer.Length * 2);
            } while (true);

            bool found = false;
            closestRayDistance = length;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D rayHit = rayBuffer[i];
                if (rayHit.collider != wallCollider) continue;
                if (!found || rayHit.distance < closestRayDistance)
                {
                    closestRayDistance = rayHit.distance;
                    found = true;
                }
            }

            Array.Clear(rayBuffer, 0, count);
            return found;
        }

        private static bool IsBlockingWall(Collider2D collider)
        {
            if (collider == null || collider.isTrigger) return false;
            if (TilemapVisualizer.IsProjectilePassThroughWall(collider)) return false;
            if (collider.GetComponentInParent<DestructibleObstacle>() != null) return false;
            if ((CollisionObject.ObstacleMask & (1 << collider.gameObject.layer)) != 0) return true;

            for (Transform current = collider.transform; current != null; current = current.parent)
            {
                if (current.CompareTag("Wall")) return true;
            }
            return false;
        }

        private Sprite[] SelectFlyFrames(Rarity rarity)
        {
            if (rarity >= Rarity.Legendary && legendaryFrames != null && HasSprites(legendaryFrames.fly)) return legendaryFrames.fly;
            if (rarity >= Rarity.Epic && epicFrames != null && HasSprites(epicFrames.fly)) return epicFrames.fly;
            return commonFrames != null ? commonFrames.fly : null;
        }

        private Sprite[] SelectVanishFrames(Rarity rarity)
        {
            if (rarity >= Rarity.Legendary && legendaryFrames != null && HasSprites(legendaryFrames.vanish)) return legendaryFrames.vanish;
            if (rarity >= Rarity.Epic && epicFrames != null && HasSprites(epicFrames.vanish)) return epicFrames.vanish;
            return commonFrames != null ? commonFrames.vanish : null;
        }

        private static bool HasSprites(Sprite[] sprites) => sprites != null && sprites.Length > 0;

        private void ReturnToPool()
        {
            if (phase == Phase.Inactive) return;
            phase = Phase.Inactive;
            ObjectPoolManager pool = ObjectPoolManager.Instance;
            if (pool != null && pool.TryGetPoolTag(gameObject, out string poolTag)) pool.ReturnToPool(poolTag, gameObject);
            else Destroy(gameObject);
        }

        private void OnDisable()
        {
            phase = Phase.Inactive;
            sourceWeapon = null;
            hitEffectPrefab = null;
            flyFrames = null;
            vanishFrames = null;
            hitTargets.Clear();
            Array.Clear(overlapBuffer, 0, overlapBuffer.Length);
            Array.Clear(castBuffer, 0, castBuffer.Length);
            Array.Clear(rayBuffer, 0, rayBuffer.Length);
            traveledDistance = 0f;
            frameTimer = 0f;
            waveDamage = 0f;
            waveSize = 1f;
        }
    }
}
