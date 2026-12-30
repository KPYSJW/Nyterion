using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>패널 위 마우스 휠 입력을 콜백으로 전달한다(위=-1, 아래=+1).</summary>
    [DisallowMultipleComponent]
    public sealed class RelicWindowScrollRelay : MonoBehaviour, IScrollHandler
    {
        private Action<int> onScrollStep;

        public void Bind(Action<int> callback)
        {
            onScrollStep = callback;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (onScrollStep == null || eventData == null || Mathf.Approximately(eventData.scrollDelta.y, 0f))
                return;

            onScrollStep(eventData.scrollDelta.y > 0f ? -1 : 1);
        }
    }
}
