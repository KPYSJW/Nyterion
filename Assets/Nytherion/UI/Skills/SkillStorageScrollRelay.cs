using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Nytherion.UI.Skill
{
    /// <summary>스킬 보관함 영역 위 마우스 휠 입력을 누적 처리 콜백으로 전달한다.</summary>
    public sealed class SkillStorageScrollRelay : MonoBehaviour, IScrollHandler
    {
        private Action<float> onScrollDelta;

        public void Bind(Action<float> callback)
        {
            onScrollDelta = callback;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (onScrollDelta == null || eventData == null || Mathf.Approximately(eventData.scrollDelta.y, 0f))
            {
                return;
            }

            onScrollDelta(eventData.scrollDelta.y);
        }
    }
}
