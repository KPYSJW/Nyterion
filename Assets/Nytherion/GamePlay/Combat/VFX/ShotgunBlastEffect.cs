using Nytherion.Core.Managers;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>샷건 발사 시 부채꼴 화염 스프라이트 시퀀스를 범위 배율에 맞춰 재생하고 풀에 반환합니다.</summary>
    [DefaultExecutionOrder(1100)]
    [RequireComponent(typeof(SpriteRenderer))]
    public class ShotgunBlastEffect : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float[] frameDurations = { 0.02f, 0.03f, 0.025f, 0.035f, 0.04f, 0.055f, 0.065f, 0.075f };
        [SerializeField] private bool followMuzzle;
        [SerializeField] private int sortingOrderOffset = 2;

        private SpriteRenderer spriteRenderer;
        private ObjectPoolManager pool;
        private Transform muzzle;
        private string poolTag;
        private int currentFrameIndex;
        private float frameTimer;
        private bool isPlaying;
        private Vector2 activeDirection = Vector2.right;
        private float activePullback;

        // 이펙트가 적 위(SortingGroup 밖)에 그려지는 동안 무기(order+1)와 위쪽 조준 시 플레이어 몸(order+2)을 복사 렌더러로 유지합니다.
        private SpriteRenderer weaponOverlayRenderer;
        private SpriteRenderer playerOverlayRenderer;
        private SpriteRenderer trackedWeaponRenderer;
        private SpriteRenderer trackedPlayerRenderer;
        private WeaponBase trackedWeapon;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            poolTag = gameObject.name.Replace("(Clone)", "").Trim();
        }

        public void Play(
            ObjectPoolManager effectPool,
            Transform muzzleTransform,
            Vector2 direction,
            float worldRange,
            float baseVisualLength,
            SpriteRenderer weaponRenderer,
            float blastPullback = 0f)
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (string.IsNullOrEmpty(poolTag))
            {
                poolTag = gameObject.name.Replace("(Clone)", "").Trim();
            }

            pool = effectPool;
            muzzle = followMuzzle ? muzzleTransform : null;

            if (frames == null || frames.Length == 0)
            {
                ReturnToPool();
                return;
            }

            Vector2 normalizedDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            activeDirection = normalizedDir;
            activePullback = Mathf.Max(0f, blastPullback);

            float angle = Mathf.Atan2(normalizedDir.y, normalizedDir.x) * Mathf.Rad2Deg;

            Vector3 spawnPos = muzzleTransform != null ? muzzleTransform.position : transform.position;
            spawnPos.z = 0f;
            spawnPos -= (Vector3)(normalizedDir * activePullback);
            transform.position = spawnPos;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            float scale = Mathf.Max(0.1f, worldRange + activePullback) / Mathf.Max(0.1f, baseVisualLength);
            transform.localScale = new Vector3(scale, scale, 1f);

            spriteRenderer.enabled = true;
            spriteRenderer.color = Color.white;
            spriteRenderer.flipY = normalizedDir.x < 0f;

            trackedWeaponRenderer = weaponRenderer;
            trackedWeapon = weaponRenderer != null ? weaponRenderer.GetComponentInParent<WeaponBase>() : null;
            trackedPlayerRenderer = ResolvePlayerRenderer(weaponRenderer);

            if (weaponRenderer != null)
            {
                SortingGroup outerGroup = FindOutermostSortingGroup(weaponRenderer.transform);
                int baseOrder = outerGroup != null ? outerGroup.sortingOrder : weaponRenderer.sortingOrder;
                int minAboveWorld = Nytherion.GamePlay.Rendering.GroundDepthSorting.WorldOrder;
                spriteRenderer.sortingLayerID = outerGroup != null ? outerGroup.sortingLayerID : weaponRenderer.sortingLayerID;
                spriteRenderer.sortingOrder = Mathf.Max(baseOrder, minAboveWorld) + Mathf.Max(1, sortingOrderOffset);
            }

            currentFrameIndex = 0;
            frameTimer = GetFrameDuration(0);
            spriteRenderer.sprite = frames[0];
            isPlaying = true;
            SyncWeaponOverlay();
        }

        private void LateUpdate()
        {
            if (!isPlaying) return;

            if (muzzle != null)
            {
                Vector3 pos = muzzle.position;
                pos.z = 0f;
                pos -= (Vector3)(activeDirection * activePullback);
                transform.position = pos;
            }

            frameTimer -= Time.deltaTime;
            while (frameTimer <= 0f)
            {
                currentFrameIndex++;
                if (currentFrameIndex >= frames.Length)
                {
                    ReturnToPool();
                    return;
                }

                spriteRenderer.sprite = frames[currentFrameIndex];
                frameTimer += GetFrameDuration(currentFrameIndex);
            }

            SyncWeaponOverlay();
        }

        private void SyncWeaponOverlay()
        {
            if (trackedWeaponRenderer == null ||
                !trackedWeaponRenderer.enabled ||
                !trackedWeaponRenderer.gameObject.activeInHierarchy ||
                trackedWeaponRenderer.sprite == null ||
                (trackedWeapon != null && !trackedWeapon.isActiveAndEnabled))
            {
                HideWeaponOverlay();
                return;
            }

            // 플레이어가 SortingGroup(order=2, sortAtRoot=1)을 사용하므로 적(WorldOrder=5) < 이펙트(7) < 무기(8)를 유지하고,
            // 위쪽 조준으로 무기가 몸 뒤에 있을 때는 플레이어 몸 복사(9)를 함께 올려 적(5) < 이펙트(7) < 무기(8) < 플레이어 몸(9) 순서를 보장합니다.
            weaponOverlayRenderer = EnsureOverlayRenderer(weaponOverlayRenderer, "WeaponOverlay");
            CopyRenderer(trackedWeaponRenderer, weaponOverlayRenderer, spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder + 1);

            bool weaponBehindPlayer = trackedPlayerRenderer != null &&
                trackedPlayerRenderer.enabled &&
                trackedPlayerRenderer.gameObject.activeInHierarchy &&
                trackedPlayerRenderer.sprite != null &&
                trackedWeaponRenderer.sortingOrder < trackedPlayerRenderer.sortingOrder;

            if (weaponBehindPlayer)
            {
                playerOverlayRenderer = EnsureOverlayRenderer(playerOverlayRenderer, "PlayerOverlay");
                CopyRenderer(trackedPlayerRenderer, playerOverlayRenderer, spriteRenderer.sortingLayerID, spriteRenderer.sortingOrder + 2);
            }
            else if (playerOverlayRenderer != null)
            {
                playerOverlayRenderer.enabled = false;
                playerOverlayRenderer.sprite = null;
            }
        }

        private SpriteRenderer EnsureOverlayRenderer(SpriteRenderer current, string childName)
        {
            if (current != null) return current;
            Transform existing = transform.Find(childName);
            GameObject overlayObj = existing != null ? existing.gameObject : new GameObject(childName);
            overlayObj.transform.SetParent(transform, false);
            SpriteRenderer sr = overlayObj.GetComponent<SpriteRenderer>();
            if (sr == null) sr = overlayObj.AddComponent<SpriteRenderer>();
            return sr;
        }

        private void CopyRenderer(SpriteRenderer source, SpriteRenderer target, int sortingLayerID, int sortingOrder)
        {
            Transform src = source.transform;
            Transform dst = target.transform;
            dst.SetPositionAndRotation(src.position, src.rotation);

            Vector3 parentScale = transform.lossyScale;
            Vector3 srcScale = src.lossyScale;
            dst.localScale = new Vector3(
                srcScale.x / SafeScale(parentScale.x),
                srcScale.y / SafeScale(parentScale.y),
                1f);

            target.sprite = source.sprite;
            target.sharedMaterial = source.sharedMaterial;
            target.color = source.color;
            target.flipX = source.flipX;
            target.flipY = source.flipY;
            target.sortingLayerID = sortingLayerID;
            target.sortingOrder = sortingOrder;
            target.enabled = target.sprite != null;
        }

        private void HideWeaponOverlay()
        {
            if (weaponOverlayRenderer != null)
            {
                weaponOverlayRenderer.enabled = false;
                weaponOverlayRenderer.sprite = null;
            }
            if (playerOverlayRenderer != null)
            {
                playerOverlayRenderer.enabled = false;
                playerOverlayRenderer.sprite = null;
            }
        }

        private static SpriteRenderer ResolvePlayerRenderer(SpriteRenderer weaponRenderer)
        {
            if (weaponRenderer == null) return null;
            Transform parent = weaponRenderer.transform.parent;
            return parent != null ? parent.GetComponentInParent<SpriteRenderer>() : null;
        }

        private static SortingGroup FindOutermostSortingGroup(Transform start)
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

        private static float SafeScale(float value) => Mathf.Abs(value) < 0.0001f ? 0.0001f : value;

        private float GetFrameDuration(int index)
        {
            if (frameDurations != null && index >= 0 && index < frameDurations.Length && frameDurations[index] > 0f)
            {
                return frameDurations[index];
            }

            return 0.04f;
        }

        private void ReturnToPool()
        {
            ObjectPoolManager effectPool = pool;
            ClearState();

            if (effectPool != null)
            {
                effectPool.ReturnToPool(poolTag, gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void ClearState()
        {
            isPlaying = false;
            pool = null;
            muzzle = null;
            activePullback = 0f;
            trackedWeaponRenderer = null;
            trackedPlayerRenderer = null;
            trackedWeapon = null;
            HideWeaponOverlay();
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = false;
                spriteRenderer.sprite = null;
            }
        }

        private void OnDisable()
        {
            ClearState();
        }
    }
}
