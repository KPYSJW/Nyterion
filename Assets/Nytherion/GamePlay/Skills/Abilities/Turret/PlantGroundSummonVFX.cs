using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Rendering;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 네펜데스 적 발밑 소환 이펙트입니다. 7번째 장 시작(0.36초)에 피해를 주고 풀로 반환합니다.
    /// </summary>
    [DefaultExecutionOrder(1100)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlantGroundSummonVFX : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Transform target;
        private EnemyBase targetEnemy;
        private IDamageable targetDamageable;
        private float damage;
        private Sprite[] frames;
        private float fps;
        private int damageFrameIndex;
        private float damageTime;
        private float totalDuration;
        private float elapsed;
        private bool biteTriggered;
        private Vector3 lastFootPosition;
        private int sortingLayerId;
        private int sortingOrder;

        private GameObject biteHitPrefab;
        private string biteHitPoolTag;
        private Sprite[] biteHitFrames;
        private float biteHitFps;
        private float biteHitYOffset;
        private ObjectPoolManager pool;
        private string poolTag;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Begin(
            Transform targetTransform,
            Vector3 initialFootPosition,
            int initialSortingLayerId,
            int initialTargetOrder,
            float hitDamage,
            Sprite[] summonFrames,
            float summonFps,
            int hitFrameIndex,
            GameObject bitePrefab,
            string biteTag,
            Sprite[] biteFrames,
            float biteFps,
            float biteYOffset,
            ObjectPoolManager effectPool,
            string effectPoolTag)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            target = targetTransform;
            targetEnemy = targetTransform != null ? targetTransform.GetComponentInParent<EnemyBase>() : null;
            targetDamageable = targetTransform != null ? targetTransform.GetComponent<IDamageable>() : null;
            damage = Mathf.Max(0f, hitDamage);
            frames = summonFrames;
            fps = Mathf.Max(1f, summonFps);
            damageFrameIndex = Mathf.Max(0, hitFrameIndex);
            damageTime = damageFrameIndex / fps;
            totalDuration = frames != null ? frames.Length / fps : 0f;
            elapsed = 0f;
            biteTriggered = false;

            // 대상이 준비 중 죽었거나 비활성화돼도 이전 풀 위치나 (0,0)이 나오지 않게 먼저 초기화합니다.
            lastFootPosition = initialFootPosition;
            sortingLayerId = initialSortingLayerId;
            sortingOrder = initialTargetOrder + 1;

            biteHitPrefab = bitePrefab;
            biteHitPoolTag = biteTag;
            biteHitFrames = biteFrames;
            biteHitFps = Mathf.Max(1f, biteFps);
            biteHitYOffset = biteYOffset;
            pool = effectPool;
            poolTag = effectPoolTag;

            transform.localScale = Vector3.one;
            transform.rotation = Quaternion.identity;
            spriteRenderer.flipX = false;
            spriteRenderer.flipY = false;
            spriteRenderer.color = Color.white;

            UpdateTrackingAndSorting();
            ApplyFrame(0);
            gameObject.SetActive(true);
        }

        private void LateUpdate()
        {
            if (frames == null || frames.Length == 0)
            {
                ReturnToPool();
                return;
            }

            elapsed += Time.deltaTime;
            if (!biteTriggered)
            {
                UpdateTrackingAndSorting();
                if (elapsed >= damageTime)
                {
                    biteTriggered = true;
                    TryApplyBiteDamage();
                }
            }

            if (elapsed >= totalDuration)
            {
                ReturnToPool();
                return;
            }

            int frameIndex = Mathf.Min(frames.Length - 1, Mathf.FloorToInt(elapsed * fps));
            ApplyFrame(frameIndex);
        }

        private void UpdateTrackingAndSorting()
        {
            if (IsTargetAlive())
            {
                lastFootPosition = PlantPlacementUtility.GetTargetFootPosition(target);
                PlantPlacementUtility.ResolveVisualSorting(target, out sortingLayerId, out int targetOrder);
                sortingOrder = targetOrder + 1;
            }
            else
            {
                target = null;
                targetEnemy = null;
                targetDamageable = null;
            }

            transform.position = lastFootPosition;
            spriteRenderer.sortingLayerID = sortingLayerId;
            spriteRenderer.sortingOrder = sortingOrder;
        }

        private void TryApplyBiteDamage()
        {
            if (!IsTargetAlive() || targetDamageable == null) return;

            targetDamageable.TakeDamage(damage);

            if (pool != null && biteHitPrefab != null && biteHitFrames != null && biteHitFrames.Length > 0)
            {
                Vector3 hitPos = lastFootPosition + Vector3.up * biteHitYOffset;
                GameObject hitObj = pool.SpawnFromPool(biteHitPrefab, hitPos, Quaternion.identity, 4);
                if (hitObj != null)
                {
                    if (!hitObj.TryGetComponent(out PlantPooledFrameVFX hitVfx))
                        hitVfx = hitObj.AddComponent<PlantPooledFrameVFX>();
                    hitVfx.Begin(
                        biteHitFrames,
                        biteHitFps,
                        0f,
                        sortingLayerId,
                        sortingOrder + 1,
                        Vector3.one,
                        Quaternion.identity,
                        pool,
                        biteHitPoolTag);
                }
            }
        }

        private bool IsTargetAlive()
        {
            if (target == null || !target.gameObject.activeInHierarchy) return false;
            if (targetEnemy != null && targetEnemy.isDead) return false;
            return true;
        }

        private void ApplyFrame(int index)
        {
            spriteRenderer.sprite = frames[index];
            spriteRenderer.enabled = true;
        }

        private void ReturnToPool()
        {
            ObjectPoolManager targetPool = pool;
            string tag = poolTag;
            pool = null;
            if (targetPool != null && !string.IsNullOrEmpty(tag))
                targetPool.ReturnToPool(tag, gameObject);
            else
                gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            target = null;
            targetEnemy = null;
            targetDamageable = null;
            frames = null;
            biteHitPrefab = null;
            biteHitFrames = null;
            pool = null;
            elapsed = 0f;
            biteTriggered = false;
            lastFootPosition = Vector3.zero;
            sortingLayerId = 0;
            sortingOrder = GroundDepthSorting.WorldOrder + 1;
            transform.localScale = Vector3.one;
            transform.rotation = Quaternion.identity;
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = false;
                spriteRenderer.flipY = false;
                spriteRenderer.sprite = null;
            }
        }
    }
}
