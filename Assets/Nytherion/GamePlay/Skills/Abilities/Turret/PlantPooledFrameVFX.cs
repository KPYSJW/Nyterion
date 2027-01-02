using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 지연 재생을 지원하는 프레임 시퀀스 풀 VFX입니다(네펜데스 물기 타격, 해바라기 빛 타격 공용).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlantPooledFrameVFX : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Sprite[] frames;
        private float fps;
        private float delayRemaining;
        private float elapsed;
        private float totalDuration;
        private ObjectPoolManager pool;
        private string poolTag;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Begin(
            Sprite[] sequenceFrames,
            float sequenceFps,
            float delaySeconds,
            int sortingLayerId,
            int sortingOrder,
            Vector3 scale,
            Quaternion rotation,
            ObjectPoolManager effectPool,
            string effectPoolTag)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            frames = sequenceFrames;
            fps = Mathf.Max(1f, sequenceFps);
            delayRemaining = Mathf.Max(0f, delaySeconds);
            elapsed = 0f;
            totalDuration = frames != null ? frames.Length / fps : 0f;
            pool = effectPool;
            poolTag = effectPoolTag;

            transform.rotation = rotation;
            transform.localScale = scale;
            spriteRenderer.flipX = false;
            spriteRenderer.flipY = false;
            spriteRenderer.color = Color.white;
            spriteRenderer.sortingLayerID = sortingLayerId;
            spriteRenderer.sortingOrder = sortingOrder;

            if (delayRemaining > 0f)
            {
                spriteRenderer.enabled = false;
            }
            else if (frames != null && frames.Length > 0)
            {
                spriteRenderer.sprite = frames[0];
                spriteRenderer.enabled = true;
            }

            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0)
            {
                ReturnToPool();
                return;
            }

            if (delayRemaining > 0f)
            {
                delayRemaining -= Time.deltaTime;
                if (delayRemaining > 0f) return;
                elapsed = -delayRemaining;
                delayRemaining = 0f;
                spriteRenderer.enabled = true;
            }
            else
            {
                elapsed += Time.deltaTime;
            }

            if (elapsed >= totalDuration)
            {
                ReturnToPool();
                return;
            }

            int index = Mathf.Min(frames.Length - 1, Mathf.FloorToInt(elapsed * fps));
            spriteRenderer.sprite = frames[index];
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
            frames = null;
            pool = null;
            delayRemaining = 0f;
            elapsed = 0f;
            transform.localScale = Vector3.one;
            transform.rotation = Quaternion.identity;
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = false;
                spriteRenderer.flipY = false;
                spriteRenderer.sprite = null;
                spriteRenderer.enabled = false;
            }
        }
    }
}
