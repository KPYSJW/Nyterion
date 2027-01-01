using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>유물창 버튼·탭·드롭다운의 도트 스프라이트(기본/호버/비활성/열림)와 글자색을 관리한다.</summary>
    [DisallowMultipleComponent]
    public sealed class RelicWindowButtonVisual : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Image targetImage;
        [SerializeField] private Selectable selectable;
        [SerializeField] private TMP_Text labelText;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite hoverSprite;
        [SerializeField] private Sprite disabledSprite;
        [SerializeField] private Sprite openSprite;
        [SerializeField] private Color normalTextColor = new Color32(0xE6, 0xF4, 0xF8, 0xFF);
        [SerializeField] private Color disabledTextColor = new Color32(0x66, 0x70, 0x7F, 0xFF);
        [SerializeField] private bool overrideTextColor;

        private bool hovered;
        private bool forceHover;
        private bool isOpen;

        private void Awake()
        {
            if (targetImage == null) targetImage = GetComponent<Image>();
            if (selectable == null) selectable = GetComponent<Selectable>();
        }

        private void OnEnable()
        {
            hovered = false;
            Refresh();
        }

        private void OnDisable()
        {
            hovered = false;
        }

        public void SetForceHover(bool value)
        {
            if (forceHover == value) return;
            forceHover = value;
            Refresh();
        }

        public void SetOpen(bool value)
        {
            if (isOpen == value) return;
            isOpen = value;
            Refresh();
        }

        public void Refresh()
        {
            if (targetImage == null) targetImage = GetComponent<Image>();
            if (selectable == null) selectable = GetComponent<Selectable>();
            bool interactable = selectable == null || selectable.interactable;

            if (targetImage != null)
            {
                Sprite sprite;
                if (!interactable && disabledSprite != null)
                {
                    sprite = disabledSprite;
                }
                else if (isOpen && openSprite != null)
                {
                    sprite = openSprite;
                }
                else if ((hovered || forceHover) && hoverSprite != null)
                {
                    sprite = hoverSprite;
                }
                else
                {
                    sprite = normalSprite;
                }

                if (sprite != null)
                {
                    targetImage.sprite = sprite;
                    targetImage.type = Image.Type.Simple;
                    targetImage.preserveAspect = true;
                    targetImage.color = Color.white;
                }
            }

            if (overrideTextColor && labelText != null)
            {
                labelText.color = interactable ? normalTextColor : disabledTextColor;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            Refresh();
        }
    }
}
