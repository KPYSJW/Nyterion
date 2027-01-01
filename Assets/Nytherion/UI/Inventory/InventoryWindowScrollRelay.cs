using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Nytherion.UI.Inventory
{
    /// <summary>보관함 영역 위 마우스 휠 입력을 페이지 전환 콜백으로 전달한다.</summary>
    public sealed class InventoryWindowScrollRelay : MonoBehaviour, IScrollHandler
    {
        private Action<int> onScrollStep;

        public void Bind(Action<int> callback)
        {
            onScrollStep = callback;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (onScrollStep == null || eventData == null || Mathf.Approximately(eventData.scrollDelta.y, 0f))
            {
                return;
            }

            // 휠 위 = 이전 페이지(-1), 휠 아래 = 다음 페이지(+1)
            onScrollStep(eventData.scrollDelta.y > 0f ? -1 : 1);
        }
    }
}
