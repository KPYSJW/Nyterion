using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>위습 공격 시트를 한 번 재생한 뒤 풀로 반환합니다.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class WispPulseVisual : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField, Min(1f)] private float frameRate = 10f;
        private SpriteRenderer visual;
        private float elapsed;
        private bool playing;
        private Object owner;

        public bool IsOwnedBy(Object candidate) => playing && owner == candidate;

        public void Begin(SpriteRenderer source, Object sourceOwner, float effectScale)
        {
            owner = sourceOwner;
            visual = GetComponent<SpriteRenderer>();
            elapsed = 0f;
            playing = frames != null && frames.Length > 0;
            if (!playing) { ReturnToPool(); return; }
            // 탐색 범위와 무관한 타격 이펙트 배율을 매번 설정합니다.
            transform.localScale = Vector3.one * Mathf.Max(0.01f, effectScale);
            if (source != null)
            {
                visual.sortingLayerID = source.sortingLayerID;
                visual.sortingOrder = source.sortingOrder + 1;
            }
            visual.sprite = frames[0];
        }

        private void Update()
        {
            if (!playing) return;
            elapsed += Time.deltaTime;
            int index = Mathf.FloorToInt(elapsed * frameRate);
            if (index >= frames.Length) ReturnToPool();
            else visual.sprite = frames[index];
        }

        private void OnDisable() { playing = false; owner = null; }

        public void ReturnToPool()
        {
            playing = false;
            owner = null;
            if (ObjectPoolManager.Instance != null &&
                ObjectPoolManager.Instance.TryGetPoolTag(gameObject, out string tag))
                ObjectPoolManager.Instance.ReturnToPool(tag, gameObject);
            else Destroy(gameObject);
        }
    }
}
