using Nytherion.Core.Managers;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 해바라기 빛줄기 풀 VFX입니다. SortingGroup 내부 SpriteMask로 벽 거리만큼 자르고 세로 굵기만 배율 적용합니다.
    /// </summary>
    [RequireComponent(typeof(SortingGroup))]
    public sealed class PlantBeamVFX : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer beamRenderer;
        [SerializeField] private SpriteMask beamMask;

        private SortingGroup sortingGroup;
        private Sprite[] frames;
        private float fps;
        private float elapsed;
        private float totalDuration;
        private ObjectPoolManager pool;
        private string poolTag;

        private void Awake()
        {
            sortingGroup = GetComponent<SortingGroup>();
            if (beamRenderer == null) beamRenderer = GetComponentInChildren<SpriteRenderer>(true);
            if (beamMask == null) beamMask = GetComponentInChildren<SpriteMask>(true);
        }

        public void Begin(
            Sprite[] beamFrames,
            float beamFps,
            float beamLength,
            float widthMultiplier,
            int sortingLayerId,
            int sortingOrder,
            ObjectPoolManager effectPool,
            string effectPoolTag)
        {
            if (sortingGroup == null) sortingGroup = GetComponent<SortingGroup>();
            if (beamRenderer == null) beamRenderer = GetComponentInChildren<SpriteRenderer>(true);
            if (beamMask == null) beamMask = GetComponentInChildren<SpriteMask>(true);

            frames = beamFrames;
            fps = Mathf.Max(1f, beamFps);
            elapsed = 0f;
            totalDuration = frames != null ? frames.Length / fps : 0f;
            pool = effectPool;
            poolTag = effectPoolTag;

            sortingGroup.sortingLayerID = sortingLayerId;
            sortingGroup.sortingOrder = sortingOrder;

            float safeWidth = Mathf.Max(0.01f, widthMultiplier);
            float safeLength = Mathf.Max(0.05f, beamLength);

            transform.localScale = Vector3.one;

            if (beamRenderer != null)
            {
                beamRenderer.flipX = false;
                beamRenderer.flipY = false;
                beamRenderer.color = Color.white;
                beamRenderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                // 가로 도트 비율은 그대로 두고 세로(굵기)만 배율 적용합니다.
                beamRenderer.transform.localPosition = Vector3.zero;
                beamRenderer.transform.localRotation = Quaternion.identity;
                beamRenderer.transform.localScale = new Vector3(1f, safeWidth, 1f);
                if (frames != null && frames.Length > 0)
                {
                    beamRenderer.sprite = frames[0];
                    beamRenderer.enabled = true;
                }
            }

            if (beamMask != null)
            {
                // 1x1 유닛 화이트 마스크 스프라이트(피벗 0, 0.5)로 정확히 beamLength만큼 자릅니다.
                beamMask.transform.localPosition = Vector3.zero;
                beamMask.transform.localRotation = Quaternion.identity;
                beamMask.transform.localScale = new Vector3(safeLength, 4f * safeWidth, 1f);
                beamMask.enabled = true;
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

            elapsed += Time.deltaTime;
            if (elapsed >= totalDuration)
            {
                ReturnToPool();
                return;
            }

            int index = Mathf.Min(frames.Length - 1, Mathf.FloorToInt(elapsed * fps));
            if (beamRenderer != null) beamRenderer.sprite = frames[index];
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
            elapsed = 0f;
            transform.localScale = Vector3.one;
            if (beamRenderer != null)
            {
                beamRenderer.transform.localScale = Vector3.one;
                beamRenderer.flipX = false;
                beamRenderer.flipY = false;
                beamRenderer.sprite = null;
                beamRenderer.enabled = false;
            }
            if (beamMask != null)
            {
                beamMask.transform.localScale = Vector3.one;
                beamMask.enabled = false;
            }
        }
    }
}
