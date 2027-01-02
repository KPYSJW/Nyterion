using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Components;

namespace Nytherion.UI.Inventory
{
    // 분해 대기 슬롯은 표시와 툴팁만 담당한다. 장비 이동은 분해 패널이 처리한다.
    public class DismantleSlotUI : BaseSlotUI
    {
        [Header("Window Layout")]
        [SerializeField] private bool useFixedWindowLayout;
        [SerializeField] private Image hoverHighlightImage;

        private bool isVisualVisible = true;

        public bool UseFixedWindowLayout => useFixedWindowLayout;
        public bool IsVisualVisible => isVisualVisible;

        public override bool CanReceiveItem(ItemData item) => false;
        public override void OnBeginDrag(PointerEventData eventData) { }
        public override void OnDrag(PointerEventData eventData) { }
        public override void OnEndDrag(PointerEventData eventData) { }

        protected override void Awake()
        {
            base.Awake();
            if (useFixedWindowLayout && hoverHighlightImage != null)
            {
                hoverHighlightImage.enabled = false;
                hoverHighlightImage.raycastTarget = false;
            }
        }

        private void OnDisable()
        {
            if (hoverHighlightImage != null)
            {
                hoverHighlightImage.enabled = false;
            }
        }

        /// <summary>빈 안내 문구가 가운데 줄에 표시될 때 해당 칸의 그림만 숨기고 격자 자리는 유지한다.</summary>
        public void SetSlotVisible(bool visible)
        {
            isVisualVisible = visible;
            Image target = slotBackgroundImage != null ? slotBackgroundImage : GetComponent<Image>();
            if (target != null)
            {
                target.enabled = visible;
                target.raycastTarget = visible;
            }

            if (iconImage != null)
            {
                iconImage.enabled = visible && !IsEmpty;
            }

            if (countText != null)
            {
                countText.enabled = visible;
            }

            if (!visible && hoverHighlightImage != null)
            {
                hoverHighlightImage.enabled = false;
            }
        }

        protected override Sprite ResolveSlotIconSprite(ItemData item) =>
            item is WeaponData weapon ? weapon.StorageIcon : base.ResolveSlotIconSprite(item);

        protected override void UpdateVisuals(ItemData item, int count)
        {
            if (!useFixedWindowLayout && iconImage != null && item != null)
            {
                PixelPerfectItemIcon.Apply(iconImage, transform as RectTransform,
                    item is WeaponData weapon ? weapon.inventoryIconScale : 1f, item is WeaponData,
                    item is WeaponData weaponData ? weaponData.inventoryIconSizeMultiplier : 1f);
            }

            base.UpdateVisuals(item, count);

            if (!isVisualVisible)
            {
                SetSlotVisible(false);
            }
        }

        protected override void UpdateSlotBackground(ItemData item, bool hasItem)
        {
            base.UpdateSlotBackground(item, hasItem);
            Image target = slotBackgroundImage != null ? slotBackgroundImage : GetComponent<Image>();
            if (useFixedWindowLayout)
            {
                if (target != null)
                {
                    target.type = Image.Type.Simple;
                    target.color = Color.white;
                    target.enabled = isVisualVisible;
                }
                return;
            }

            PixelPerfectSlotFrame.Apply(target);
        }

        protected override void ApplyIconLayout()
        {
            if (useFixedWindowLayout)
            {
                if (iconImage != null && iconImage.enabled && iconImage.sprite != null && iconImage.transform != transform)
                {
                    WeaponData weapon = currentItem as WeaponData;
                    // 배율은 원래 아이콘의 보이는 긴 쪽으로 계산한 뒤 보관함 전용 그림에 적용해 무기 몸통 크기를 유지한다.
                    Sprite scaleSource = weapon != null && weapon.icon != null ? weapon.icon : iconImage.sprite;
                    Vector2 artSize = FixedScaleItemIcon.GetVisibleRect(scaleSource).size;
                    float scale = InventoryWindowLayout.GetStorageIconScale(weapon, Mathf.Max(artSize.x, artSize.y));
                    float maxVisiblePx = weapon != null ? 0f : InventoryWindowLayout.StorageInnerBoxPx;
                    FixedScaleItemIcon.Apply(iconImage, transform as RectTransform, scale, maxVisiblePx);
                }
                return;
            }

            if (iconImage != null) iconImage.GetComponent<PixelPerfectItemIcon>()?.Refresh();
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            if (useFixedWindowLayout && isVisualVisible && hoverHighlightImage != null)
            {
                hoverHighlightImage.enabled = true;
            }
            if (isVisualVisible)
            {
                base.OnPointerEnter(eventData);
            }
        }

        public override void OnPointerExit(PointerEventData eventData)
        {
            if (useFixedWindowLayout && hoverHighlightImage != null)
            {
                hoverHighlightImage.enabled = false;
            }
            base.OnPointerExit(eventData);
        }
    }
}
