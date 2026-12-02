using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>발밑에서 솟는 가시 시트를 재생하고 풀로 반환합니다.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ThornSpiritSpikeVisual : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField, Min(1f)] private float frameRate = 10f;
        [Tooltip("전체 프레임에서 실제로 그려진 영역을 기준으로 한 광역 피해 범위입니다.")]
        [SerializeField] private Rect damageArea;
        private SpriteRenderer visual;
        private float elapsed;
        private bool playing;
        private Object owner;

        public bool IsOwnedBy(Object candidate) => playing && owner == candidate;

        public Bounds GetDamageBounds()
        {
            Vector3 first = transform.TransformPoint(damageArea.min);
            Bounds bounds = new Bounds(first, Vector3.zero);
            bounds.Encapsulate(transform.TransformPoint(new Vector2(damageArea.xMax, damageArea.yMin)));
            bounds.Encapsulate(transform.TransformPoint(new Vector2(damageArea.xMin, damageArea.yMax)));
            bounds.Encapsulate(transform.TransformPoint(damageArea.max));
            return bounds;
        }

        public void Begin(SpriteRenderer target, Object source)
        {
            owner = source;
            visual = GetComponent<SpriteRenderer>();
            elapsed = 0f;
            playing = frames != null && frames.Length > 0;
            if (target != null)
            {
                visual.sortingLayerID = target.sortingLayerID;
                visual.sortingOrder = target.sortingOrder + 1;
            }
            if (playing) ShowFrame(0);
            else ReturnToPool();
        }

        private void Update()
        {
            if (!playing) return;
            elapsed += Time.deltaTime;
            int index = Mathf.FloorToInt(elapsed * frameRate);
            if (index >= frames.Length) ReturnToPool();
            else ShowFrame(index);
        }

        private void ShowFrame(int index)
        {
            // 모든 프레임의 아래쪽 7.5px 피벗을 사용하므로 재생 중 위치를 보정하지 않습니다.
            visual.sprite = frames[index];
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
