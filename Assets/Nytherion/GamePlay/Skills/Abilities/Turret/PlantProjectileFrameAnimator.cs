using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 투사체 스프라이트 프레임을 할당 없이 반복 재생합니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PlantProjectileFrameAnimator : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Animator suppressedAnimator;
        private Sprite[] frames;
        private float fps;
        private float elapsed;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void Begin(Sprite[] sequenceFrames, float sequenceFps, Animator animatorToSuppress = null)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (animatorToSuppress != null && animatorToSuppress.enabled)
            {
                animatorToSuppress.enabled = false;
                suppressedAnimator = animatorToSuppress;
            }
            frames = sequenceFrames;
            fps = Mathf.Max(1f, sequenceFps);
            elapsed = 0f;
            if (frames != null && frames.Length > 0)
            {
                spriteRenderer.sprite = frames[0];
            }
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0 || spriteRenderer == null) return;
            elapsed += Time.deltaTime;
            int index = Mathf.FloorToInt(elapsed * fps) % frames.Length;
            spriteRenderer.sprite = frames[index];
        }

        private void OnDisable()
        {
            if (suppressedAnimator != null)
            {
                suppressedAnimator.enabled = true;
                suppressedAnimator = null;
            }
            frames = null;
            elapsed = 0f;
        }
    }
}
