using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>보관함/분해창 공통 페이지 탭. 활성/비활성/호버 스프라이트·위치·크기·글자색을 전환한다.</summary>
    [DisallowMultipleComponent]
    public sealed class RelicWindowPageTab : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static readonly Color32 ActiveTextColor = new Color32(0xFF, 0xE2, 0xA0, 0xFF);   // #FFE2A0
        private static readonly Color32 InactiveTextColor = new Color32(0xA0, 0x8C, 0x6C, 0xFF); // #A08C6C

        [SerializeField] private Button button;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private TMP_Text pageNumberText;
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite hoverSprite;
        [SerializeField] private Vector2 onPosition;
        [SerializeField] private Vector2 onSize;
        [SerializeField] private Vector2 offPosition;
        [SerializeField] private Vector2 offSize;
        [SerializeField] private float onTextOffsetY;
        [SerializeField] private float offTextOffsetY;

        private RectTransform rectTransform;
        private int boundPageIndex;
        private bool isActiveTab;
        private bool isHovered;
        private Action<int> onSelected;

        private void Awake()
        {
            rectTransform = (RectTransform)transform;
            if (button == null) button = GetComponent<Button>();
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
                button.onClick.AddListener(HandleClick);
            }
        }

        private void OnDisable()
        {
            isHovered = false;
        }

        public void SetClickHandler(Action<int> handler)
        {
            onSelected = handler;
            if (button == null) button = GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClick);
                button.onClick.AddListener(HandleClick);
            }
        }

        public void Bind(int pageIndex, bool active)
        {
            boundPageIndex = pageIndex;
            isActiveTab = active;
            if (pageNumberText != null)
            {
                pageNumberText.text = (pageIndex + 1).ToString();
            }
            ApplyVisual();
        }

        private void HandleClick()
        {
            onSelected?.Invoke(boundPageIndex);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            ApplyVisual();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (rectTransform == null) rectTransform = (RectTransform)transform;
            if (backgroundImage == null) backgroundImage = GetComponent<Image>();

            rectTransform.anchoredPosition = isActiveTab ? onPosition : offPosition;
            rectTransform.sizeDelta = isActiveTab ? onSize : offSize;

            if (backgroundImage != null)
            {
                Sprite sprite = isActiveTab
                    ? onSprite
                    : (isHovered && hoverSprite != null ? hoverSprite : offSprite);
                if (sprite != null)
                {
                    backgroundImage.sprite = sprite;
                    backgroundImage.type = Image.Type.Simple;
                    backgroundImage.preserveAspect = true;
                    backgroundImage.color = Color.white;
                }
            }

            if (pageNumberText != null)
            {
                pageNumberText.color = isActiveTab ? ActiveTextColor : InactiveTextColor;
                RectTransform textRect = pageNumberText.rectTransform;
                textRect.anchoredPosition = new Vector2(0f, isActiveTab ? onTextOffsetY : offTextOffsetY);
            }
        }

        /// <summary>총 페이지 수와 최대 탭 수로 표시 시작 페이지(0-based)를 계산한다.</summary>
        public static int ComputeWindowStart(int currentPage, int totalPages, int maxTabs)
        {
            if (totalPages <= maxTabs) return 0;
            int half = maxTabs / 2;
            return Mathf.Clamp(currentPage - half, 0, totalPages - maxTabs);
        }
    }
}
