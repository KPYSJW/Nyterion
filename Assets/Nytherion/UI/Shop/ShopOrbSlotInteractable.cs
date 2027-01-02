using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Nytherion.UI.Shop
{
    public class ShopOrbSlotInteractable : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private int slotIndex;
        private IGachaSlotInteractionHandler owner;

        public int SlotIndex => slotIndex;

        public void Bind(IGachaSlotInteractionHandler view, int index)
        {
            owner = view;
            slotIndex = index;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            owner?.HandleSlotPointerEnter(slotIndex);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            owner?.HandleSlotPointerExit(slotIndex);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }
            owner?.HandleSlotPointerClick(slotIndex);
        }
    }
}
