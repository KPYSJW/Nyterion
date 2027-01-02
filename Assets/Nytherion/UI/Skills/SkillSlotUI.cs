using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory;
using Nytherion.Core.Managers;
using Nytherion.Core.Enums;

namespace Nytherion.UI.Skill
{
    /// <summary>
    /// 인벤토리나 스킬창에서 개별 스킬 슬롯의 UI와 사용자 상호작용을 처리하는 클래스
    /// </summary>
    public class SkillSlotUI : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public const float StorageIconMaxVisiblePx = 78f;
        public const float StorageIconMaxScale = 3f;
        public const float EquipIconSizePx = 96f;
        public const float FullStorageIconSizePx = 96f;
        public const float FullEquipIconSizePx = 126f;

        [Tooltip("슬롯이 장착 슬롯인지, 보관함 슬롯인지 구분")]
        public SkillSlotType slotType;
        [Tooltip("슬롯의 고유 인덱스 번호")]
        public int slotIndex;

        [SerializeField] private Image skillIcon;
        [SerializeField] private Sprite filledSprite;
        [SerializeField] private Sprite emptySprite;

        private SkillTooltip skillTooltip;
        private SkillData currentSkill;
        private SkillDataManager skillDataManager;
        private AudioManager uiAudioManager;

        public void BindUIAudio(AudioManager audioManager) => uiAudioManager = audioManager;

        // 슬롯 상호작용 이벤트
        public event Action<SkillSlotUI> OnDoubleClick;
        public event Action<SkillSlotUI> OnRightClick;
        public event Action<SkillSlotUI, SkillSlotUI> OnDropSkill;

        // 드래그 시 아이콘의 원래 부모를 기억하기 위한 변수
        private Transform iconOriginalParent;
        private Canvas dragCanvas;
        private bool isDragging;
        public bool IsDragging => isDragging;
        private int iconOriginalSiblingIndex;
        private Vector2 iconOriginalAnchorMin;
        private Vector2 iconOriginalAnchorMax;
        private Vector2 iconOriginalPivot;
        private Vector2 iconOriginalSizeDelta;
        private Vector3 iconOriginalAnchoredPosition;
        private Vector3 iconOriginalScale;
        private Quaternion iconOriginalRotation;
        private bool iconOriginalRaycastTarget;

        private void OnDisable()
        {
            CancelDrag();
            skillTooltip?.Hide(this);
        }

        /// <summary>
        /// 슬롯에 표시될 스킬 데이터와 매니저를 초기화
        /// </summary>
        public void Setup(SkillData skill, SkillDataManager manager = null, SkillTooltip tooltip = null)
        {
            skillTooltip?.Hide(this);
            skillTooltip = tooltip;
            currentSkill = skill;
            skillDataManager = manager;
            ApplySlotBackground(skill != null);

            if (skillIcon == null) return;

            skillIcon.type = Image.Type.Simple;
            skillIcon.preserveAspect = true;
            skillIcon.raycastTarget = false;

            // 스킬 데이터가 있으면 칸 종류(장착칸/보관칸)에 맞는 아이콘 표시
            if (skill != null)
            {
                skillIcon.sprite = slotType == SkillSlotType.Equipped ? skill.EquipIcon : skill.icon;
                skillIcon.enabled = skillIcon.sprite != null;
            }
            else
            {
                skillIcon.sprite = null;
                skillIcon.enabled = false;
            }

            if (!isDragging)
            {
                ApplyIconLayout();
            }
        }

        private void ApplyIconLayout()
        {
            if (skillIcon == null) return;

            bool useFullIcon = currentSkill != null && currentSkill.HasEquipIcon;
            if (!useFullIcon && slotType == SkillSlotType.Storage && skillIcon.enabled && skillIcon.sprite != null)
            {
                // 장착칸 전용 아이콘이 없는 기존 스킬은 보관함 최대 78px, 배율 최대 3배 규칙을 유지한다.
                FixedScaleItemIcon.Apply(skillIcon, transform as RectTransform, StorageIconMaxScale, StorageIconMaxVisiblePx);
                return;
            }

            FixedScaleItemIcon fixedLayout = skillIcon.GetComponent<FixedScaleItemIcon>();
            if (fixedLayout != null) fixedLayout.enabled = false;
            if (skillIcon.material != null && skillIcon.material.shader != null &&
                skillIcon.material.shader.name == "Nytherion/UI/PixelArtSharpBilinear")
            {
                skillIcon.material = null;
            }

            float targetSize = useFullIcon
                ? (slotType == SkillSlotType.Equipped ? FullEquipIconSizePx : FullStorageIconSizePx)
                : EquipIconSizePx;

            RectTransform iconRect = skillIcon.rectTransform;
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = Vector2.one * targetSize;
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.localScale = Vector3.one;
            iconRect.localRotation = Quaternion.identity;
        }

        // --- 마우스 호버 이벤트 (툴팁 표시/숨김) ---
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (currentSkill != null && skillTooltip != null && !isDragging)
            {
                int level = 1;

                if (skillDataManager != null && skillDataManager.skillStates.TryGetValue(currentSkill.skillID, out var state))
                {
                    level = state.level;
                }

                skillTooltip.Show(this, currentSkill, level);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            skillTooltip?.Hide(this);
        }

        // --- 클릭 이벤트 ---
        public void OnPointerClick(PointerEventData eventData)
        {
            if (currentSkill == null || isDragging || eventData.dragging) return;
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                OnRightClick?.Invoke(this);
                return;
            }
            if (eventData.button != PointerEventData.InputButton.Left) return;

            uiAudioManager?.RequestUISound(UISoundType.Click);
            // 더블 클릭 감지
            if (eventData.clickCount == 2)
            {
                OnDoubleClick?.Invoke(this);
            }
        }

        // --- 드래그 앤 드롭 이벤트 ---

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (currentSkill == null || skillIcon == null || isDragging) return;

            // 스킬 캔버스의 표시 순서를 유지해 드래그 아이콘이 패널 뒤로 가려지지 않게 한다.
            dragCanvas = GetComponentInParent<Canvas>();
            if (dragCanvas == null) return;

            // 드래그 시작 시 방해되지 않도록 툴팁을 숨긴다
            skillTooltip?.Hide(this);

            // 아이콘이 다른 UI에 가려지지 않도록 최상단으로 이동
            RectTransform iconRect = skillIcon.rectTransform;
            iconOriginalParent = iconRect.parent;
            iconOriginalSiblingIndex = iconRect.GetSiblingIndex();
            iconOriginalAnchorMin = iconRect.anchorMin;
            iconOriginalAnchorMax = iconRect.anchorMax;
            iconOriginalPivot = iconRect.pivot;
            iconOriginalSizeDelta = iconRect.sizeDelta;
            iconOriginalAnchoredPosition = iconRect.anchoredPosition3D;
            iconOriginalScale = iconRect.localScale;
            iconOriginalRotation = iconRect.localRotation;
            iconOriginalRaycastTarget = skillIcon.raycastTarget;
            isDragging = true;
            uiAudioManager?.RequestUISound(UISoundType.Pickup);

            // 슬롯에 맞춰 늘어나는 앵커를 고정해 Canvas 크기로 아이콘이 확대되지 않도록 한다.
            // 보관함은 96px(기존 78px), 장착칸은 126px(기존 96px)의 현재 표시 크기를 그대로 유지한다.
            float fallbackDragSize = currentSkill != null && currentSkill.HasEquipIcon
                ? (slotType == SkillSlotType.Equipped ? FullEquipIconSizePx : FullStorageIconSizePx)
                : EquipIconSizePx;
            Vector2 dragSize = iconOriginalSizeDelta.x > 0f && iconOriginalSizeDelta.y > 0f
                ? iconOriginalSizeDelta
                : Vector2.one * fallbackDragSize;
            iconRect.SetParent(dragCanvas.transform, false);
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = dragSize;
            iconRect.localScale = Vector3.one;
            iconRect.localRotation = Quaternion.identity;
            iconRect.SetAsLastSibling();

            // 드래그 중인 아이콘이 마우스 포인터의 Raycast를 막지 않도록 설정 (드롭 판정이 원활하게 이루어지도록)
            skillIcon.raycastTarget = false;
            UpdateDragIconPosition(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (!isDragging) return;
            UpdateDragIconPosition(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            CancelDrag();
            skillTooltip?.Hide(this);
        }

        private void UpdateDragIconPosition(PointerEventData eventData)
        {
            Canvas rootCanvas = dragCanvas.rootCanvas;
            Camera eventCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : rootCanvas.worldCamera != null ? rootCanvas.worldCamera : eventData.pressEventCamera;

            // 화면 좌표를 Canvas 평면의 월드 좌표로 변환해 카메라 모드와 UI 배율을 반영한다.
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                dragCanvas.transform as RectTransform, eventData.position, eventCamera, out Vector3 worldPosition))
            {
                skillIcon.rectTransform.position = worldPosition;
            }
        }

        internal void CancelDrag()
        {
            if (!isDragging) return;
            isDragging = false;

            if (skillIcon != null)
            {
                RectTransform iconRect = skillIcon.rectTransform;
                iconRect.SetParent(iconOriginalParent, false);
                iconRect.SetSiblingIndex(iconOriginalSiblingIndex);
                iconRect.anchorMin = iconOriginalAnchorMin;
                iconRect.anchorMax = iconOriginalAnchorMax;
                iconRect.pivot = iconOriginalPivot;
                iconRect.sizeDelta = iconOriginalSizeDelta;
                iconRect.anchoredPosition3D = iconOriginalAnchoredPosition;
                iconRect.localScale = iconOriginalScale;
                iconRect.localRotation = iconOriginalRotation;
                skillIcon.raycastTarget = iconOriginalRaycastTarget;
                if (currentSkill != null)
                {
                    skillIcon.sprite = slotType == SkillSlotType.Equipped ? currentSkill.EquipIcon : currentSkill.icon;
                    skillIcon.enabled = skillIcon.sprite != null;
                }
                else
                {
                    skillIcon.sprite = null;
                    skillIcon.enabled = false;
                }
                ApplyIconLayout();
            }

            iconOriginalParent = null;
            dragCanvas = null;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            // 드롭된 객체가 SkillSlotUI 컴포넌트를 가지고 있는지 확인
            SkillSlotUI draggedSlot = eventData.pointerDrag != null ? eventData.pointerDrag.GetComponent<SkillSlotUI>() : null;

            // 자기 자신에게 드롭한 것이 아닌 경우 스왑 이벤트 발생
            if (draggedSlot != null && draggedSlot.isDragging && draggedSlot.currentSkill != null && draggedSlot != this)
            {
                OnDropSkill?.Invoke(draggedSlot, this);
            }
        }

        private void ApplySlotBackground(bool hasSkill)
        {
            Image background = GetComponent<Image>();
            if (background == null) return;

            if (filledSprite != null || emptySprite != null)
            {
                Sprite targetSprite = hasSkill
                    ? (filledSprite != null ? filledSprite : emptySprite)
                    : (emptySprite != null ? emptySprite : filledSprite);
                if (targetSprite != null) background.sprite = targetSprite;
                background.color = Color.white;

                if (background.sprite != null && background.sprite.border == Vector4.zero)
                {
                    PixelPerfectSlotFrame frame = GetComponent<PixelPerfectSlotFrame>();
                    if (frame != null) frame.enabled = false;
                    background.type = Image.Type.Simple;
                    background.preserveAspect = true;
                    return;
                }
            }

            PixelPerfectSlotFrame.Apply(background);
        }

        public SkillData GetSkill() => currentSkill;
    }
}
