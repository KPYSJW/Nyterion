using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 전달받은 스프라이트 배열을 30fps로 한 번 재생한 뒤 풀로 반환하는 근접 타격 이펙트입니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(PooledVFXAnimationEvent))]
    public sealed class MeleeHitFrameEffect : MonoBehaviour
    {
        private const float FrameRate = 30f;

        [SerializeField] private Sprite[] defaultFrames;

        private SpriteRenderer spriteRenderer;
        private PooledVFXAnimationEvent pooledEvent;
        private Sprite[] activeFrames;
        private float elapsed;
        private int lastFrameIndex = -1;
        private bool finished;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            pooledEvent = GetComponent<PooledVFXAnimationEvent>();
        }

        private void OnEnable()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (pooledEvent == null) pooledEvent = GetComponent<PooledVFXAnimationEvent>();
            BeginPlayback(defaultFrames, finishImmediatelyIfEmpty: false);
        }

        public void Play(Sprite[] frames)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (pooledEvent == null) pooledEvent = GetComponent<PooledVFXAnimationEvent>();
            BeginPlayback(frames, finishImmediatelyIfEmpty: true);
        }

        private void BeginPlayback(Sprite[] frames, bool finishImmediatelyIfEmpty)
        {
            activeFrames = frames;
            elapsed = 0f;
            lastFrameIndex = -1;
            finished = false;

            if (activeFrames == null || activeFrames.Length == 0)
            {
                if (spriteRenderer != null)
                {
                    spriteRenderer.sprite = null;
                    spriteRenderer.enabled = false;
                }

                if (finishImmediatelyIfEmpty) Finish();
                return;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
                spriteRenderer.sprite = activeFrames[0];
            }

            lastFrameIndex = 0;
        }

        private void Update()
        {
            if (finished) return;
            if (activeFrames == null || activeFrames.Length == 0)
            {
                Finish();
                return;
            }

            elapsed += Time.deltaTime;
            int frameIndex = Mathf.FloorToInt(elapsed * FrameRate);
            if (frameIndex >= activeFrames.Length)
            {
                Finish();
                return;
            }

            if (frameIndex != lastFrameIndex)
            {
                lastFrameIndex = frameIndex;
                if (spriteRenderer != null) spriteRenderer.sprite = activeFrames[frameIndex];
            }
        }

        private void OnDisable()
        {
            activeFrames = null;
            elapsed = 0f;
            lastFrameIndex = -1;
            finished = false;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            if (pooledEvent != null) pooledEvent.AnimationFinished();
            else gameObject.SetActive(false);
        }
    }
}
