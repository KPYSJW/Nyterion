using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.Components
{
    /// <summary>Loading-scene UI retained until target-scene preparation finishes.</summary>
    public sealed class LoadingScreenView : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset font;
        [SerializeField] private Sprite emblemSprite;
        [SerializeField] private Sprite moonSprite;
        [SerializeField] private Sprite progressBarFrameSprite;
        [SerializeField] private Sprite progressBarFillSprite;

        public static LoadingScreenView Current { get; private set; }

        private TextMeshProUGUI status;
        private Image progressFillImage;
        private float displayedProgress;
        private float targetProgress;

        private void Awake()
        {
            if (Current != null && Current != this)
            {
                Destroy(gameObject);
                return;
            }
            Current = this;
            DontDestroyOnLoad(gameObject);

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32750;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();

            Image background = CreateImage("Black background");
            background.color = new Color(0.02f, 0.031f, 0.051f, 1f);
            RectTransform full = background.rectTransform;
            full.anchorMin = Vector2.zero;
            full.anchorMax = Vector2.one;
            full.offsetMin = full.offsetMax = Vector2.zero;
            background.raycastTarget = true;

            if (emblemSprite != null)
            {
                Image emblem = CreateImage("Loading emblem");
                emblem.sprite = emblemSprite;
                emblem.preserveAspect = true;
                emblem.rectTransform.sizeDelta = new Vector2(384f, 384f);
                emblem.rectTransform.anchoredPosition = new Vector2(0f, 70f);

                if (moonSprite != null)
                {
                    Image moon = CreateImage("Loading moon", emblem.transform);
                    moon.sprite = moonSprite;
                    moon.preserveAspect = true;
                    moon.rectTransform.sizeDelta = new Vector2(384f, 384f);
                    moon.rectTransform.anchoredPosition = Vector2.zero;
                }
            }
            else if (moonSprite != null)
            {
                Image moon = CreateImage("Loading moon");
                moon.sprite = moonSprite;
                moon.preserveAspect = true;
                moon.rectTransform.sizeDelta = new Vector2(384f, 384f);
                moon.rectTransform.anchoredPosition = new Vector2(0f, 70f);
            }

            CreateProgressBar(new Vector2(0f, -175f));

            status = CreateLabel("불러오는 중", new Vector2(0f, -238f), 22f);
            status.color = new Color(0.75f, 0.86f, 0.90f, 1f);
        }

        private void CreateProgressBar(Vector2 position)
        {
            Image frame = CreateImage("Progress bar frame");
            frame.rectTransform.anchoredPosition = position;
            frame.rectTransform.sizeDelta = new Vector2(480f, 54f);
            if (progressBarFrameSprite != null)
            {
                frame.sprite = progressBarFrameSprite;
                frame.color = Color.white;
            }
            else
            {
                frame.color = new Color(0.08f, 0.14f, 0.21f, 1f);
            }

            progressFillImage = CreateImage("Progress bar fill", frame.transform);
            progressFillImage.rectTransform.sizeDelta = new Vector2(432f, 30f);
            progressFillImage.rectTransform.anchoredPosition = Vector2.zero;
            if (progressBarFillSprite != null)
            {
                progressFillImage.sprite = progressBarFillSprite;
                progressFillImage.color = Color.white;
            }
            else
            {
                progressFillImage.color = new Color(0.23f, 0.85f, 0.82f, 1f);
            }
            progressFillImage.type = Image.Type.Filled;
            progressFillImage.fillMethod = Image.FillMethod.Horizontal;
            progressFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFillImage.fillAmount = 0f;
        }

        private Image CreateImage(string objectName, Transform parent = null)
        {
            var child = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.transform.SetParent(parent != null ? parent : transform, false);
            Image image = child.GetComponent<Image>();
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.raycastTarget = false;
            return image;
        }

        private TextMeshProUGUI CreateLabel(string text, Vector2 position, float size)
        {
            var child = new GameObject("Loading label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            child.transform.SetParent(transform, false);
            TextMeshProUGUI label = child.GetComponent<TextMeshProUGUI>();
            label.font = font != null ? font : TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = new Vector2(900f, 60f);
            label.rectTransform.anchoredPosition = position;
            return label;
        }

        private void Update()
        {
            if (progressFillImage != null && displayedProgress < targetProgress)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, dt * 2.5f);
                progressFillImage.fillAmount = displayedProgress;
            }
        }

        public void SetStatus(string text)
        {
            if (status != null) status.text = text;
        }

        public void SetStatus(string text, float progress)
        {
            SetStatus(text);
            SetProgress(progress);
        }

        public void SetProgress(float progress)
        {
            float clamped = Mathf.Clamp01(progress);
            if (clamped > targetProgress)
            {
                targetProgress = clamped;
            }
            if (progressFillImage != null && targetProgress >= 0.999f)
            {
                displayedProgress = 1f;
                progressFillImage.fillAmount = 1f;
            }
        }

        public void Close()
        {
            if (Current == this) Current = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        public static void CreateFallback()
        {
            if (Current == null)
                new GameObject("Loading screen", typeof(RectTransform)).AddComponent<LoadingScreenView>();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
