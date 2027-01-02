using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.HUD
{
    /// <summary>
    /// 발키리 회전 총열의 과열 게이지를 화면 오른쪽 아래에 표시하는 전용 HUD입니다.
    /// 무법자 탄창 HUD(OutlawAmmoHUD)와 동일한 캔버스·배율·정렬 규칙을 따릅니다.
    /// </summary>
    public class ValkyrieHeatGaugeHUD : MonoBehaviour
    {
        private const float CellWidthPixels = 32f;
        private const float CellHeightPixels = 64f;
        private const float HighHeatShakeThreshold = 0.8f;

        [Header("레이아웃 참조")]
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private Image gaugeImage;
        [SerializeField] private Image flashImage;
        [SerializeField] private Image smokeImage;

        [Header("스프라이트 프레임")]
        [SerializeField] private Sprite[] levelFrames;
        [SerializeField] private Sprite[] coolFrames;
        [SerializeField] private Sprite[] flashFrames;
        [SerializeField] private Sprite[] smokeFrames;

        [Header("연출 및 배치 설정")]
        [SerializeField, Min(1f)] private float pixelScale = 4f;
        [SerializeField] private Vector2 baseAnchoredPosition = new Vector2(-16f, 176f);
        [SerializeField, Min(0.01f)] private float flashFrameDuration = 0.05f;
        [SerializeField, Min(0.05f)] private float flashTotalDuration = 0.25f;
        [SerializeField, Min(0.01f)] private float smokeFrameDuration = 0.07f;
        [SerializeField, Min(0.01f)] private float shakeToggleInterval = 0.045f;

        private float currentHeat;
        private bool isOverheated;
        private bool isFlashing;
        private float flashElapsed;
        private float smokeElapsed;
        private float shakeElapsed;
        private int shakeSign = 1;
        private int displayedStep = -1;

        public bool IsVisible => gameObject.activeSelf;
        public bool IsOverheated => isOverheated;
        public bool IsFlashing => isFlashing;
        public int DisplayedStep => displayedStep;
        public Image GaugeImage => gaugeImage;
        public Image FlashImage => flashImage;
        public Image SmokeImage => smokeImage;
        public RectTransform PanelRoot => panelRoot;
        public Vector2 BaseAnchoredPosition => baseAnchoredPosition;

        public void SetVisible(bool visible)
        {
            // 플레이 종료 등으로 이미 파괴된 오브젝트에 대한 호출을 안전하게 무시한다.
            if (this == null) return;

            if (!visible)
            {
                isFlashing = false;
                flashElapsed = 0f;
                smokeElapsed = 0f;
                shakeElapsed = 0f;
                if (flashImage != null) flashImage.enabled = false;
                if (smokeImage != null) smokeImage.enabled = false;
                ResetPanelPosition();
            }

            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }

            if (visible)
            {
                ApplyLayoutSize();
                RefreshSprites();
            }
        }

        public void SyncState(float normalizedHeat, bool overheated)
        {
            currentHeat = Mathf.Clamp01(normalizedHeat);
            bool wasOverheated = isOverheated;
            isOverheated = overheated;

            if (!overheated && wasOverheated)
            {
                smokeElapsed = 0f;
                if (smokeImage != null) smokeImage.enabled = false;
            }

            RefreshSprites();
            if (currentHeat < HighHeatShakeThreshold)
            {
                shakeElapsed = 0f;
                ResetPanelPosition();
            }
        }

        public void TriggerOverheatFlash()
        {
            if (flashFrames == null || flashFrames.Length == 0 || flashImage == null) return;
            isFlashing = true;
            flashElapsed = 0f;
            flashImage.sprite = flashFrames[0];
            flashImage.enabled = true;
        }

        public void TickVisuals(float deltaTime)
        {
            if (!gameObject.activeSelf || deltaTime <= 0f) return;

            if (isFlashing)
            {
                flashElapsed += deltaTime;
                if (flashElapsed >= flashTotalDuration || flashFrames == null || flashFrames.Length == 0)
                {
                    isFlashing = false;
                    flashElapsed = 0f;
                    if (flashImage != null) flashImage.enabled = false;
                }
                else if (flashImage != null)
                {
                    int idx = Mathf.FloorToInt(flashElapsed / Mathf.Max(0.01f, flashFrameDuration)) % flashFrames.Length;
                    flashImage.sprite = flashFrames[idx];
                    flashImage.enabled = true;
                }
            }

            if (isOverheated && smokeFrames != null && smokeFrames.Length > 0 && smokeImage != null)
            {
                smokeElapsed += deltaTime;
                int idx = Mathf.FloorToInt(smokeElapsed / Mathf.Max(0.01f, smokeFrameDuration)) % smokeFrames.Length;
                smokeImage.sprite = smokeFrames[idx];
                smokeImage.enabled = true;
            }
            else if (smokeImage != null && smokeImage.enabled)
            {
                smokeImage.enabled = false;
            }

            if (currentHeat >= HighHeatShakeThreshold && panelRoot != null)
            {
                shakeElapsed += deltaTime;
                float interval = Mathf.Max(0.01f, shakeToggleInterval);
                while (shakeElapsed >= interval)
                {
                    shakeElapsed -= interval;
                    shakeSign = -shakeSign;
                }
                float offsetX = shakeSign * Mathf.Max(1f, pixelScale);
                panelRoot.anchoredPosition = new Vector2(baseAnchoredPosition.x + offsetX, baseAnchoredPosition.y);
            }
            else
            {
                ResetPanelPosition();
            }
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            TickVisuals(Time.deltaTime);
        }

        private void ApplyLayoutSize()
        {
            if (panelRoot == null) return;
            float scale = Mathf.Max(1f, pixelScale);
            panelRoot.sizeDelta = new Vector2(CellWidthPixels * scale, CellHeightPixels * scale);
        }

        private void RefreshSprites()
        {
            Sprite[] source = isOverheated && coolFrames != null && coolFrames.Length > 0
                ? coolFrames
                : levelFrames;

            if (gaugeImage != null && source != null && source.Length > 0)
            {
                int maxStep = source.Length - 1;
                int step = Mathf.Clamp(Mathf.RoundToInt(currentHeat * maxStep), 0, maxStep);
                displayedStep = step;
                Sprite sp = source[step];
                if (sp != null && gaugeImage.sprite != sp)
                {
                    gaugeImage.sprite = sp;
                }
                gaugeImage.enabled = true;
            }

            if (smokeImage != null)
            {
                if (isOverheated && smokeFrames != null && smokeFrames.Length > 0)
                {
                    int idx = Mathf.FloorToInt(smokeElapsed / Mathf.Max(0.01f, smokeFrameDuration)) % smokeFrames.Length;
                    smokeImage.sprite = smokeFrames[idx];
                    smokeImage.enabled = true;
                }
                else
                {
                    smokeImage.enabled = false;
                }
            }
        }

        private void ResetPanelPosition()
        {
            if (panelRoot != null)
            {
                panelRoot.anchoredPosition = baseAnchoredPosition;
            }
        }
    }
}
