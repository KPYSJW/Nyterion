using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.HUD
{
    /// <summary>
    /// 무법자 리볼버의 플레이어 머리 위 월드 장전 바를 표시합니다.
    /// 플레이어의 회전이나 좌우 반전을 물려받지 않으며, 차징 바와 겹치면 위로 피합니다.
    /// </summary>
    [DefaultExecutionOrder(1050)]
    public class OutlawReloadBar : MonoBehaviour
    {
        private const float PixelsPerUnit = 32f;
        private const float TrackHeightPixels = 9f;
        private const float MarkerStartCenterOffsetPixels = -15.5f;
        private const int MarkerTravelPixels = 31;

        [Header("스프라이트 렌더러")]
        [SerializeField] private SpriteRenderer trackRenderer;
        [SerializeField] private SpriteRenderer markerRenderer;
        [SerializeField] private SpriteRenderer completeRenderer;

        [Header("완료 연출 프레임")]
        [SerializeField] private Sprite[] completeFrames;
        [SerializeField] private float[] completeFrameDurations = { 0.04f, 0.05f, 0.05f, 0.06f };

        [Header("배치 및 크기")]
        [SerializeField, Min(0.05f)] private float barScale = 0.6f;
        [SerializeField] private float baseHeightOffset = 0.5f;
        [SerializeField, Min(0f)] private float chargeBarClearance = 0.08f;
        [SerializeField] private int sortingOrderOffset = 20;
        [SerializeField] private int fallbackSortingOrder = 50;

        private Transform ownerTransform;
        private SpriteRenderer ownerSpriteRenderer;
        private Slider ownerChargeSlider;
        private readonly Vector3[] sliderCorners = new Vector3[4];

        private bool isShowingProgress;
        private bool isPlayingComplete;
        private float completeElapsed;
        private int lastMarkerPixelStep;

        public bool IsVisible => gameObject.activeSelf && (isShowingProgress || isPlayingComplete);
        public bool IsShowingProgress => isShowingProgress;
        public bool IsPlayingComplete => isPlayingComplete;
        public int MarkerPixelX => 2 + lastMarkerPixelStep;

        public void Bind(Transform owner)
        {
            ownerTransform = owner;
            ownerSpriteRenderer = owner != null ? owner.GetComponent<SpriteRenderer>() : null;
            if (ownerSpriteRenderer == null && owner != null)
            {
                ownerSpriteRenderer = owner.GetComponentInChildren<SpriteRenderer>();
            }

            ownerChargeSlider = owner != null ? owner.GetComponentInChildren<Slider>(true) : null;
            HideImmediate();
        }

        public void ShowProgress(float normalizedProgress)
        {
            isShowingProgress = true;
            isPlayingComplete = false;
            completeElapsed = 0f;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (trackRenderer != null) trackRenderer.enabled = true;
            if (markerRenderer != null)
            {
                markerRenderer.enabled = true;
                lastMarkerPixelStep = Mathf.RoundToInt(Mathf.Clamp01(normalizedProgress) * MarkerTravelPixels);
                markerRenderer.transform.localPosition = new Vector3(
                    (MarkerStartCenterOffsetPixels + lastMarkerPixelStep) / PixelsPerUnit,
                    0f,
                    0f);
            }

            if (completeRenderer != null) completeRenderer.enabled = false;

            UpdateTransformAndSorting();
        }

        public void PlayCompleteFlash()
        {
            if (completeFrames == null || completeFrames.Length == 0 || completeRenderer == null)
            {
                HideImmediate();
                return;
            }

            isShowingProgress = false;
            isPlayingComplete = true;
            completeElapsed = 0f;

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (trackRenderer != null) trackRenderer.enabled = false;
            if (markerRenderer != null) markerRenderer.enabled = false;

            completeRenderer.transform.localPosition = Vector3.zero;
            completeRenderer.sprite = completeFrames[0];
            completeRenderer.enabled = true;

            UpdateTransformAndSorting();
        }

        public void HideImmediate()
        {
            isShowingProgress = false;
            isPlayingComplete = false;
            completeElapsed = 0f;

            if (trackRenderer != null) trackRenderer.enabled = false;
            if (markerRenderer != null) markerRenderer.enabled = false;
            if (completeRenderer != null) completeRenderer.enabled = false;

            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            if (!isPlayingComplete) return;
            TickCompleteFlash(Time.deltaTime);
        }

        public void TickCompleteFlash(float deltaTime)
        {
            if (!isPlayingComplete || deltaTime <= 0f) return;

            completeElapsed += deltaTime;
            int frameCount = completeFrames != null ? completeFrames.Length : 0;
            if (frameCount == 0)
            {
                HideImmediate();
                return;
            }

            float accumulated = 0f;
            for (int i = 0; i < frameCount; i++)
            {
                float duration = completeFrameDurations != null && i < completeFrameDurations.Length
                    ? Mathf.Max(0.005f, completeFrameDurations[i])
                    : 0.05f;
                accumulated += duration;
                if (completeElapsed < accumulated)
                {
                    if (completeRenderer != null)
                    {
                        completeRenderer.sprite = completeFrames[i];
                    }
                    return;
                }
            }

            HideImmediate();
        }

        private void LateUpdate()
        {
            if (!isShowingProgress && !isPlayingComplete) return;
            UpdateTransformAndSorting();
        }

        public void UpdateTransformAndSorting()
        {
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one * barScale;

            if (ownerTransform != null)
            {
                Vector3 targetPosition = ownerTransform.position;
                float worldY = targetPosition.y + baseHeightOffset;

                if (ownerChargeSlider != null && ownerChargeSlider.gameObject.activeInHierarchy)
                {
                    RectTransform sliderRect = ownerChargeSlider.transform as RectTransform;
                    if (sliderRect != null)
                    {
                        sliderRect.GetWorldCorners(sliderCorners);
                        float sliderMinY = Mathf.Min(sliderCorners[0].y, sliderCorners[2].y);
                        float sliderMaxY = Mathf.Max(sliderCorners[0].y, sliderCorners[2].y);
                        float barHalfHeight = (TrackHeightPixels / PixelsPerUnit) * barScale * 0.5f;

                        if (worldY + barHalfHeight + chargeBarClearance > sliderMinY &&
                            worldY - barHalfHeight - chargeBarClearance < sliderMaxY)
                        {
                            worldY = sliderMaxY + barHalfHeight + chargeBarClearance;
                        }
                    }
                }

                transform.position = new Vector3(targetPosition.x, worldY, targetPosition.z);
            }

            int sortingLayerId = ownerSpriteRenderer != null ? ownerSpriteRenderer.sortingLayerID : 0;
            int baseOrder = ownerSpriteRenderer != null
                ? ownerSpriteRenderer.sortingOrder + sortingOrderOffset
                : fallbackSortingOrder;

            if (trackRenderer != null)
            {
                trackRenderer.sortingLayerID = sortingLayerId;
                trackRenderer.sortingOrder = baseOrder;
            }
            if (markerRenderer != null)
            {
                markerRenderer.sortingLayerID = sortingLayerId;
                markerRenderer.sortingOrder = baseOrder + 1;
            }
            if (completeRenderer != null)
            {
                completeRenderer.sortingLayerID = sortingLayerId;
                completeRenderer.sortingOrder = baseOrder + 2;
            }
        }
    }
}
