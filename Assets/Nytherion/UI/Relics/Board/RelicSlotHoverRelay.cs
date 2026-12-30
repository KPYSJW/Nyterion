using UnityEngine;
using UnityEngine.EventSystems;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>보관함/분해 재사용 슬롯 위 포인터 체류 여부를 추적해 내용 교체 시 툴팁을 즉시 갱신한다.</summary>
    [DisallowMultipleComponent]
    public sealed class RelicSlotHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsHovered { get; private set; }

        public void OnPointerEnter(PointerEventData eventData) => IsHovered = true;
        public void OnPointerExit(PointerEventData eventData) => IsHovered = false;
        private void OnDisable() => IsHovered = false;
        public void SetHoveredForTest(bool hovered) => IsHovered = hovered;
    }
}
