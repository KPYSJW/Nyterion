using Nytherion.Core.Enums;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nytherion.UI.Inventory
{
    /// <summary>
    /// 분해창 등급 선택 드롭다운의 펼침 상태 스프라이트 전환(_On)과
    /// 펼친 목록의 등급별 글자색 및 선택·마우스 올림 줄 강조(Inven_Dropdown_Row)를 관리한다.
    /// </summary>
    public sealed class DismantleRarityDropdownVisual : MonoBehaviour
    {
        [SerializeField] private TMP_Dropdown dropdown;
        [SerializeField] private Image dropdownImage;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite hoverSprite;
        [SerializeField] private Sprite openSprite;
        [SerializeField] private Sprite rowHighlightSprite;

        private bool isListOpen;

        public void Configure(
            TMP_Dropdown targetDropdown,
            Image targetImage,
            Sprite normal,
            Sprite hover,
            Sprite open,
            Sprite rowHighlight)
        {
            dropdown = targetDropdown;
            dropdownImage = targetImage;
            normalSprite = normal;
            hoverSprite = hover;
            openSprite = open;
            rowHighlightSprite = rowHighlight;
            ApplyClosedVisual();
        }

        private void OnEnable()
        {
            ApplyClosedVisual();
        }

        private void OnDisable()
        {
            isListOpen = false;
            ApplyClosedVisual();
        }

        private void LateUpdate()
        {
            if (dropdown == null) return;
            Transform list = dropdown.transform.Find("Dropdown List");
            bool nowOpen = list != null && list.gameObject.activeInHierarchy;
            if (nowOpen == isListOpen) return;

            isListOpen = nowOpen;
            if (nowOpen)
            {
                ApplyOpenVisual(list);
            }
            else
            {
                ApplyClosedVisual();
            }
        }

        public void ApplyOpenVisual(Transform listRoot)
        {
            if (dropdownImage != null && openSprite != null)
            {
                dropdownImage.sprite = openSprite;
                dropdownImage.color = Color.white;
            }

            if (dropdown != null)
            {
                SpriteState st = dropdown.spriteState;
                st.highlightedSprite = openSprite != null ? openSprite : hoverSprite;
                st.pressedSprite = openSprite != null ? openSprite : hoverSprite;
                st.selectedSprite = openSprite != null ? openSprite : normalSprite;
                dropdown.spriteState = st;
            }

            if (listRoot == null) return;

            Toggle[] toggles = listRoot.GetComponentsInChildren<Toggle>(true);
            int optionIndex = 0;
            for (int i = 0; i < toggles.Length; i++)
            {
                Toggle toggle = toggles[i];
                if (toggle == null || !toggle.gameObject.activeSelf) continue;

                Rarity rarity = (Rarity)Mathf.Clamp(optionIndex, 0, 4);
                TMP_Text label = toggle.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.color = InventoryWindowLayout.GetRarityColor(rarity);
                }

                Transform bgTransform = toggle.transform.Find("Item Background");
                Image rowBg = bgTransform != null ? bgTransform.GetComponent<Image>() : null;
                if (rowBg != null && rowHighlightSprite != null)
                {
                    rowBg.sprite = rowHighlightSprite;
                    rowBg.type = Image.Type.Simple;
                    rowBg.color = Color.white;
                }

                if (!toggle.TryGetComponent(out DropdownRowHoverHighlight hoverHelper))
                {
                    hoverHelper = toggle.gameObject.AddComponent<DropdownRowHoverHighlight>();
                }
                hoverHelper.Bind(toggle, rowBg);

                optionIndex++;
            }
        }

        public void ApplyClosedVisual()
        {
            if (dropdownImage != null && normalSprite != null)
            {
                dropdownImage.sprite = normalSprite;
                dropdownImage.color = Color.white;
            }

            if (dropdown != null)
            {
                SpriteState st = dropdown.spriteState;
                st.highlightedSprite = hoverSprite != null ? hoverSprite : normalSprite;
                st.pressedSprite = openSprite != null ? openSprite : normalSprite;
                st.selectedSprite = normalSprite;
                dropdown.spriteState = st;
            }
        }

        /// <summary>펼친 목록의 각 줄에서 현재 선택 또는 마우스 올림 시에만 Inven_Dropdown_Row를 표시한다.</summary>
        private sealed class DropdownRowHoverHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private Toggle toggle;
            private Image rowBackground;
            private bool isHovered;

            public void Bind(Toggle targetToggle, Image targetBg)
            {
                toggle = targetToggle;
                rowBackground = targetBg;
                isHovered = false;
                if (toggle != null)
                {
                    toggle.onValueChanged.RemoveListener(OnToggleChanged);
                    toggle.onValueChanged.AddListener(OnToggleChanged);
                }
                Refresh();
            }

            private void OnDestroy()
            {
                if (toggle != null)
                {
                    toggle.onValueChanged.RemoveListener(OnToggleChanged);
                }
            }

            private void OnToggleChanged(bool _) => Refresh();

            public void OnPointerEnter(PointerEventData eventData)
            {
                isHovered = true;
                Refresh();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                isHovered = false;
                Refresh();
            }

            private void Refresh()
            {
                if (rowBackground == null) return;
                bool show = isHovered || (toggle != null && toggle.isOn);
                rowBackground.enabled = show;
            }
        }
    }
}
