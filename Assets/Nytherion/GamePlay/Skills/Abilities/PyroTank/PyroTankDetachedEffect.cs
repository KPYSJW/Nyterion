using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>전차와 분리되어 제자리에서 한 번 재생되고 풀로 반환되는 스프라이트 이펙트입니다.</summary>
    [DisallowMultipleComponent]
    public sealed class PyroTankDetachedEffect : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Sprite[] frames;
        private float framesPerSecond = 20f;
        private float elapsed;
        private bool isPlaying;

        public bool IsPlaying => isPlaying && gameObject.activeSelf;
        public SpriteRenderer Renderer => spriteRenderer;
        public float Duration => frames != null && frames.Length > 0 ? frames.Length / Mathf.Max(1f, framesPerSecond) : 0f;

        private void EnsureRenderer()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
                if (spriteRenderer == null) spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            }
        }

        public void Play(
            Sprite[] animFrames,
            float fps,
            Vector3 position,
            Vector3 scale,
            bool flipX,
            int sortingLayerID,
            int sortingOrder,
            Material sharedMaterial)
        {
            EnsureRenderer();
            if (animFrames == null || animFrames.Length == 0)
            {
                StopAndDeactivate();
                return;
            }

            frames = animFrames;
            framesPerSecond = Mathf.Max(1f, fps);
            elapsed = 0f;
            isPlaying = true;

            transform.SetPositionAndRotation(position, Quaternion.identity);
            transform.localScale = scale;
            spriteRenderer.sharedMaterial = sharedMaterial;
            spriteRenderer.sortingLayerID = sortingLayerID;
            spriteRenderer.sortingOrder = sortingOrder;
            spriteRenderer.flipX = flipX;
            spriteRenderer.sprite = frames[0];
            spriteRenderer.enabled = true;
            gameObject.SetActive(true);
        }

        public void SampleAt(float timeSeconds)
        {
            if (!isPlaying || frames == null || frames.Length == 0) return;
            EnsureRenderer();
            elapsed = Mathf.Max(0f, timeSeconds);
            float duration = Duration;
            if (elapsed >= duration)
            {
                StopAndDeactivate();
                return;
            }

            int index = Mathf.Clamp(Mathf.FloorToInt(elapsed * framesPerSecond + 0.0001f), 0, frames.Length - 1);
            spriteRenderer.sprite = frames[index];
        }

        public void StopAndDeactivate()
        {
            isPlaying = false;
            elapsed = 0f;
            frames = null;
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            if (gameObject != null && gameObject.activeSelf) gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!isPlaying || frames == null || frames.Length == 0) return;
            SampleAt(elapsed + Time.deltaTime);
        }
    }
}
