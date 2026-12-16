using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.Components
{
    /// <summary>Loading-scene UI retained until target-scene preparation finishes.</summary>
    public sealed class LoadingScreenView : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset font;
        public static LoadingScreenView Current { get; private set; }
        private TextMeshProUGUI status;
        private Image[] dots;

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
            background.color = Color.black;
            RectTransform full = background.rectTransform;
            full.anchorMin = Vector2.zero;
            full.anchorMax = Vector2.one;
            full.offsetMin = full.offsetMax = Vector2.zero;
            background.raycastTarget = true;
            CreateLabel("로딩 중…", new Vector2(0f, -75f), 30f);
            status = CreateLabel("던전 준비 중", new Vector2(0f, -125f), 20f);
            status.color = new Color(0.65f, 0.65f, 0.65f, 1f);
            dots = new Image[8];
            for (int i = 0; i < dots.Length; i++)
            {
                Image dot = CreateImage("Loading dot " + i);
                float angle = i * Mathf.PI * 2f / dots.Length;
                dot.rectTransform.sizeDelta = Vector2.one * 9f;
                dot.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 30f;
                dots[i] = dot;
            }
        }

        private Image CreateImage(string objectName)
        {
            var child = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.transform.SetParent(transform, false);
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
            if (dots == null) return;
            int head = Mathf.FloorToInt(Time.unscaledTime * 10f) % dots.Length;
            for (int i = 0; i < dots.Length; i++)
            {
                int age = (head - i + dots.Length) % dots.Length;
                dots[i].color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.15f, age / 7f));
            }
        }

        public void SetStatus(string text)
        {
            if (status != null) status.text = text;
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
