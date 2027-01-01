using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>유물창 세트 효과 현황 목록의 단일 항목 UI. 프리팹 직렬화를 위해 단독 파일로 분리한다.</summary>
    public sealed class RelicSetEffectStatusEntryUI : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        [SerializeField] private bool useWindowStyle;
        [SerializeField] private Image baseImage;
        [SerializeField] private Sprite baseNoneSprite;
        [SerializeField] private Sprite[] baseTierSprites;
        [SerializeField] private float maxNameWidth = RelicWindowLayout.SetNameMaxWidthPx;

        private Image iconImage;
        private Image highlightIcon;
        private Image decreaseIcon;
        private TextMeshProUGUI labelText;
        private RelicTooltip tooltip;
        private string tooltipTitle;
        private string tooltipBody;
        private string tooltipCount;
        private Color defaultLabelColor;
        private Color tooltipTitleColor;
        private Sprite tooltipIcon;
        private Sprite TooltipBase => useWindowStyle && baseImage != null ? baseImage.sprite : null;
        private bool hovering;
        private bool initialized;

        public bool Initialize(RelicTooltip assignedTooltip)
        {
            if (initialized) return iconImage != null && labelText != null;

            Transform iconTransform = transform.Find("Image");
            if (baseImage == null) baseImage = transform.Find("Base")?.GetComponent<Image>();
            highlightIcon = transform.Find("HighlightIcon")?.GetComponent<Image>();
            decreaseIcon = transform.Find("HighlightIcon/DecreaseIcon")?.GetComponent<Image>();
            Transform textTransform = transform.Find("Text (TMP)");
            iconImage = iconTransform != null ? iconTransform.GetComponent<Image>() : null;
            labelText = textTransform != null
                ? textTransform.GetComponent<TextMeshProUGUI>()
                : null;
            tooltip = assignedTooltip;
            initialized = iconImage != null && labelText != null && tooltip != null;
            if (initialized) defaultLabelColor = labelText.color;
            return initialized;
        }

        public void SetHighlighted(bool highlighted, bool decrease)
        {
            if (highlightIcon != null) highlightIcon.enabled = highlighted && !decrease;
            if (decreaseIcon != null) decreaseIcon.enabled = highlighted && decrease;
        }

        public void Bind(Sprite icon, string label, string title, string body,
            Color? nameColor = null, bool isActive = true, int tierIndex = -1, string countText = null)
        {
            if (!initialized) return;

            RelicStatusIconUtility.Apply(iconImage, icon);
            if (useWindowStyle)
            {
                // 미달이어도 문양은 원래 색을 유지한다.
                iconImage.color = Color.white;
                if (baseImage != null)
                {
                    Sprite baseSprite = tierIndex < 0
                        ? baseNoneSprite
                        : (baseTierSprites != null && baseTierSprites.Length > 0
                            ? baseTierSprites[Mathf.Min(tierIndex, baseTierSprites.Length - 1)]
                            : baseNoneSprite);
                    baseImage.sprite = baseSprite;
                    baseImage.type = Image.Type.Simple;
                    baseImage.preserveAspect = true;
                    baseImage.color = Color.white;
                }
                RelicWindowTextUtility.FitStepText(labelText, label, maxNameWidth, false);
            }
            else
            {
                iconImage.color = isActive ? Color.white : new Color32(128, 128, 128, 255);
                labelText.text = label;
            }
            labelText.color = nameColor ?? defaultLabelColor;
            tooltipTitleColor = labelText.color;
            tooltipIcon = icon;
            tooltipTitle = title;
            tooltipBody = body;
            tooltipCount = countText;
            if (hovering) tooltip.ShowStatus(tooltipTitle, tooltipBody, false, tooltipTitleColor, tooltipIcon, null, tooltipCount, TooltipBase);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!initialized) return;
            hovering = true;
            tooltip.ShowStatus(tooltipTitle, tooltipBody, false, tooltipTitleColor, tooltipIcon, null, tooltipCount, TooltipBase);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovering = false;
            if (useWindowStyle) tooltip?.HideStatus();
            else tooltip?.Hide();
        }

        private void OnDisable()
        {
            hovering = false;
            if (useWindowStyle) tooltip?.HideStatus();
            else tooltip?.Hide();
        }
    }
}
