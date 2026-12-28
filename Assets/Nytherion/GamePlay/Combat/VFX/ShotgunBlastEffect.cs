using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>샷건 발사 시 부채꼴 화염 스프라이트 시퀀스를 범위 배율에 맞춰 재생하고 풀에 반환합니다.</summary>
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
            SpriteRenderer weaponRenderer)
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
            float angle = Mathf.Atan2(normalizedDir.y, normalizedDir.x) * Mathf.Rad2Deg;

            if (muzzleTransform != null)
            {
                Vector3 pos = muzzleTransform.position;
                pos.z = 0f;
                transform.position = pos;
            }

            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            float scale = Mathf.Max(0.1f, worldRange) / Mathf.Max(0.1f, baseVisualLength);
            transform.localScale = new Vector3(scale, scale, 1f);

            spriteRenderer.enabled = true;
            spriteRenderer.color = Color.white;
            spriteRenderer.flipY = normalizedDir.x < 0f;
            if (weaponRenderer != null)
            {
                spriteRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
                spriteRenderer.sortingOrder = weaponRenderer.sortingOrder + sortingOrderOffset;
            }

            currentFrameIndex = 0;
            frameTimer = GetFrameDuration(0);
            spriteRenderer.sprite = frames[0];
            isPlaying = true;
        }

        private void LateUpdate()
        {
            if (!isPlaying) return;

            if (muzzle != null)
            {
                Vector3 pos = muzzle.position;
                pos.z = 0f;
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
        }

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
