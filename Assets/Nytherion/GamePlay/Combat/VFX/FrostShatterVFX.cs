using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>냉기 소모 이펙트의 불투명 하단을 대상 이미지 하단에 맞추고 한 번 재생합니다.</summary>
    [DefaultExecutionOrder(1100)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class FrostShatterVFX : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField, Min(1f)] private float framesPerSecond = 12f;
        [SerializeField, Min(0.01f)] private float nativeVisibleHeight = 1f;
        [SerializeField, Min(0.01f)] private float bodyHeightRatio = 1f;

        private SpriteRenderer effectRenderer;
        private EnemyBase target;
        private SpriteRenderer body;
        private Sprite bodySprite;
        private Matrix4x4 bodyMatrix;
        private bool flipX;
        private bool flipY;
        private ObjectPoolManager pool;
        private float elapsed;
        private int spawnFrame;
        private bool playing;
        private bool started;

        public void Play(ObjectPoolManager effectPool, EnemyBase source)
        {
            effectRenderer = GetComponent<SpriteRenderer>();
            pool = effectPool;
            target = source;
            body = source != null ? source.BodyRenderer : null;
            if (body == null || body.sprite == null || frames == null || frames.Length == 0)
            {
                ReturnEffect();
                return;
            }

            elapsed = 0f;
            spawnFrame = Time.frameCount;
            playing = true;
            started = false;
            effectRenderer.color = Color.white;
            effectRenderer.sortingLayerID = body.sortingLayerID;
            effectRenderer.sortingOrder = body.sortingOrder + 1;
            CaptureBody();
            UpdateVisual();
        }

        private void CaptureBody()
        {
            bodySprite = body.sprite;
            bodyMatrix = body.transform.localToWorldMatrix;
            flipX = body.flipX;
            flipY = body.flipY;
        }

        private void LateUpdate()
        {
            if (!playing) return;
            if (started && Time.frameCount != spawnFrame) elapsed += Time.deltaTime;
            if (elapsed * Mathf.Max(1f, framesPerSecond) >= frames.Length)
            {
                ReturnEffect();
                return;
            }
            // 사망·풀 반환 이후에는 마지막 몸체 위치를 유지합니다.
            if (target != null && !target.isDead && body != null && body.enabled &&
                body.gameObject.activeInHierarchy && body.sprite != null) CaptureBody();
            else
            {
                target = null;
                body = null;
            }
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            Bounds local = HolyVisibleSpriteBounds.GetLocalBounds(bodySprite, out bool pending);
            // 첫 픽셀 경계를 기다리는 동안 투명 여백 기준 위치가 잠깐 보이지 않게 합니다.
            if (!started && pending)
            {
                effectRenderer.enabled = false;
                return;
            }
            started = true;
            Vector3 center = local.center;
            if (flipX) center.x = -center.x;
            if (flipY) center.y = -center.y;
            Bounds world = new Bounds(bodyMatrix.MultiplyPoint3x4(center), Vector3.zero);
            for (int i = 0; i < 4; i++)
                world.Encapsulate(bodyMatrix.MultiplyPoint3x4(center + new Vector3(
                    (i % 2 == 0 ? -1f : 1f) * local.extents.x,
                    (i < 2 ? -1f : 1f) * local.extents.y, 0f)));

            float scale = Mathf.Max(0.01f, world.size.y * bodyHeightRatio) / Mathf.Max(0.01f, nativeVisibleHeight);
            transform.SetPositionAndRotation(new Vector3(world.center.x, world.min.y - 0.1f, world.center.z), Quaternion.identity);
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(scale / SafeScale(parentScale.x), scale / SafeScale(parentScale.y), 1f);
            int index = Mathf.Min(frames.Length - 1, Mathf.FloorToInt(elapsed * Mathf.Max(1f, framesPerSecond)));
            effectRenderer.sprite = frames[index];
            effectRenderer.enabled = frames[index] != null;
        }

        private static float SafeScale(float value) => Mathf.Abs(value) < 0.001f ? 0.001f : value;

        private void ReturnEffect()
        {
            ObjectPoolManager effectPool = pool;
            playing = false;
            started = false;
            pool = null;
            if (effectPool != null && effectPool.TryGetPoolTag(gameObject, out string tag))
                effectPool.ReturnToPool(tag, gameObject);
            else Destroy(gameObject);
        }

        private void OnDisable()
        {
            playing = false;
            pool = null;
            target = null;
            body = null;
            bodySprite = null;
        }
    }
}
