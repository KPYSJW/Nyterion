using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.HUD
{
    /// <summary>
    /// 발키리 회전 총열 과열 시 플레이어 머리 위에 표시되는 월드 냉각 막대입니다.
    /// OutlawReloadBar와 동일한 위치·크기·정렬·차징 바 겹침 회피 규칙을 따릅니다.
    /// </summary>
    [DefaultExecutionOrder(1050)]
    public class ValkyrieHeatBar : MonoBehaviour
    {
        private const float PixelsPerUnit = 32f;
        private const float BarHeightPixels = 9f;

        [Header("스프라이트 렌더러")]
        [SerializeField] private SpriteRenderer barRenderer;
        [SerializeField] private SpriteRenderer flashRenderer;

        [Header("스프라이트 프레임")]
        [SerializeField] private Sprite[] barFrames;
        [SerializeField] private Sprite[] flashFrames;
        [SerializeField, Min(0.01f)] private float flashFrameDuration = 0.05f;
        [SerializeField, Min(0.05f)] private float flashTotalDuration = 0.25f;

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

        private bool isShowing;
        private bool isFlashing;
        private float flashElapsed;
        private int displayedStep = -1;

        public bool IsVisible => gameObject.activeSelf && isShowing;
        public bool IsFlashing => isFlashing;
        public int DisplayedStep => displayedStep;
        public SpriteRenderer BarRenderer => barRenderer;
        public SpriteRenderer FlashRenderer => flashRenderer;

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

        public void ShowOverheatProgress(float normalizedHeat)
        {
            isShowing = true;
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (barRenderer != null && barFrames != null && barFrames.Length > 0)
            {
                int maxStep = barFrames.Length - 1;
                int step = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(normalizedHeat) * maxStep), 0, maxStep);
                displayedStep = step;
                Sprite sp = barFrames[step];
                if (sp != null && barRenderer.sprite != sp)
                {
                    barRenderer.sprite = sp;
                }
                barRenderer.enabled = true;
            }

            UpdateTransformAndSorting();
        }

        public void TriggerOverheatFlash()
        {
            if (flashFrames == null || flashFrames.Length == 0 || flashRenderer == null) return;
            isFlashing = true;
            flashElapsed = 0f;
            flashRenderer.sprite = flashFrames[0];
            flashRenderer.enabled = true;
        }

        public void HideImmediate()
        {
            isShowing = false;
            isFlashing = false;
            flashElapsed = 0f;
            displayedStep = -1;

            if (barRenderer != null) barRenderer.enabled = false;
            if (flashRenderer != null) flashRenderer.enabled = false;

            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        public void TickVisuals(float deltaTime)
        {
            if (!isShowing || deltaTime <= 0f) return;

            if (isFlashing)
            {
                flashElapsed += deltaTime;
                if (flashElapsed >= flashTotalDuration || flashFrames == null || flashFrames.Length == 0)
                {
                    isFlashing = false;
                    flashElapsed = 0f;
                    if (flashRenderer != null) flashRenderer.enabled = false;
                }
                else if (flashRenderer != null)
                {
                    int idx = Mathf.FloorToInt(flashElapsed / Mathf.Max(0.01f, flashFrameDuration)) % flashFrames.Length;
                    flashRenderer.sprite = flashFrames[idx];
                    flashRenderer.enabled = true;
                }
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            TickVisuals(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!isShowing) return;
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
                        float barHalfHeight = (BarHeightPixels / PixelsPerUnit) * barScale * 0.5f;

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

            if (barRenderer != null)
            {
                barRenderer.sortingLayerID = sortingLayerId;
                barRenderer.sortingOrder = baseOrder;
            }
            if (flashRenderer != null)
            {
                flashRenderer.sortingLayerID = sortingLayerId;
                flashRenderer.sortingOrder = baseOrder + 1;
            }
        }
    }
}
