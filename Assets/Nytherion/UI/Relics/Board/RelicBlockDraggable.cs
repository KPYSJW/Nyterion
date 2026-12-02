using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Nytherion.GamePlay.Relics;
using Nytherion.Core.Managers;
using TMPro;
using VContainer;
using Nytherion.Core.Enums;

namespace Nytherion.UI.RelicBoard
{
    public class RelicBlockDraggable : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public const float StorageIconSize = 64f;
        public const float EquippedIconSize = 64f;
        public const float DragIconSize = 96f;
        public const float DismantleIconSize = 96f;

        public RelicBlock blockData;

        public bool isPlaced = false;
        public bool isDismantleStaged;
        public Vector2Int gridPosition;

        [SerializeField] private Image iconImage;
        private Image storageIcon;
        private TextMeshProUGUI missingIconLabel;

        private CanvasGroup canvasGroup;
        private RectTransform rectTransform;
        [SerializeField] private TextMeshProUGUI levelText;
        private RectTransform levelBadge;
        private bool isDragging = false;
        
        private InputManager inputManager;
        private RelicManager relicManager;
        private RelicGridUI relicGridUI;
        private RelicTooltip relicTooltip;
        private AudioManager uiAudioManager;

        [Inject]
        public void BindUIAudio(AudioManager audioManager) => uiAudioManager = audioManager;
        
        [Inject]
        public void Construct(
            InputManager inputManager,
            RelicManager relicManager,
            RelicGridUI relicGridUI,
            RelicTooltip relicTooltip)
        {
            this.inputManager = inputManager;
            this.relicManager = relicManager;
            this.relicGridUI = relicGridUI;
            this.relicTooltip = relicTooltip;
        }
        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            rectTransform = GetComponent<RectTransform>();
            Image dragTarget = GetComponent<Image>();
            if (dragTarget == null) dragTarget = gameObject.AddComponent<Image>();
            dragTarget.color = Color.clear;
            dragTarget.raycastTarget = true;
            if (levelText == null)
            {
                levelText = GetComponentInChildren<TextMeshProUGUI>();
            }

            if (levelText != null)
            {
                levelText.gameObject.SetActive(false);
            }
        }
        private void OnEnable()
        {
            if (inputManager != null)
            {
                inputManager.onRelicRotate += HandleRotation;
            }
        }

        private void OnDisable()
        {
            CancelDrag();
            relicTooltip?.ClearEffectPreview(this);
            if (inputManager != null)
            {
                inputManager.onRelicRotate -= HandleRotation;
            }
        }
        private void Update()
        {
            if (isDragging)
            {
                if (relicGridUI != null)
                {
                    relicGridUI.ShowPlacementPreview(blockData, relicGridUI.CurrentGridPos);
                }

                if (iconImage != null)
                {
                    iconImage.transform.rotation = Quaternion.identity;
                }
            }
        }
        private void HandleRotation()
        {
            if (isDragging)
            {
                if (relicManager != null)
                {
                    relicManager.RotateDraggedBlock();
                    uiAudioManager?.RequestUISound(UISoundType.Adjust);
                    rectTransform.Rotate(0, 0, 90);
                }
                if (relicGridUI != null)
                {
                    relicGridUI.ShowPlacementPreview(blockData, relicGridUI.CurrentGridPos);
                }
            }
        }
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (isDismantleStaged) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;

            relicTooltip?.Hide();
            if (blockData == null || relicManager == null || relicGridUI == null || relicGridUI.rootCanvas == null) return;

            isDragging = true;
            if (levelBadge != null) levelBadge.gameObject.SetActive(false);
            relicTooltip?.SetEffectPreview(blockData, this, true, isPlaced);
            uiAudioManager?.RequestUISound(UISoundType.Pickup);

            if (isPlaced)
            {
                relicManager.StartDraggingFromGrid(blockData, gridPosition);
            }
            else
            {
                relicManager.StartDraggingFromStorage(blockData);
            }

            if (storageIcon != null) storageIcon.enabled = false;
            // 유물 캔버스의 표시 순서를 유지해 드래그 아이콘이 패널 뒤로 가려지지 않게 한다.
            transform.SetParent(relicGridUI.rootCanvas.transform, false);
            transform.SetAsLastSibling();
            rectTransform.anchorMin = rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            rectTransform.localScale = Vector3.one;
            rectTransform.sizeDelta = Vector2.one * DragIconSize;
            iconImage.sprite = blockData.SourceData.Image;
            iconImage.enabled = iconImage.sprite != null;
            ApplyIconSize(iconImage, DragIconSize);
            UpdateMissingIcon(DragIconSize);
            canvasGroup.blocksRaycasts = false;
            rectTransform.rotation = Quaternion.Euler(0, 0, blockData.RotationState * 90);
            UpdateDragPosition(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !isDragging) return;

            UpdateDragPosition(eventData);
        }

        private void UpdateDragPosition(PointerEventData eventData)
        {
            Canvas canvas = relicGridUI.rootCanvas.rootCanvas;
            Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null : canvas.worldCamera != null ? canvas.worldCamera : eventData.pressEventCamera;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                canvas.transform as RectTransform, eventData.position, eventCamera, out Vector3 position))
            {
                rectTransform.position = position;
            }
        }

        public void CancelDrag()
        {
            if (!isDragging) return;
            isDragging = false;
            relicTooltip?.ClearEffectPreview(this);
            canvasGroup.blocksRaycasts = true;
            relicGridUI?.ClearPreview();
            relicManager?.EndDrag(null);
            Destroy(gameObject);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !isDragging) return;

            isDragging = false;
            relicTooltip?.ClearEffectPreview(this);
            canvasGroup.blocksRaycasts = true;

            if (relicGridUI != null)
            {
                relicGridUI.ShowPlacementPreview(null, null);
            }

            if (relicManager == null)
            {
                Destroy(gameObject);
                return;
            }

            // 마지막 호버 셀 대신 실제 드롭 대상만 인정해 패널 밖 드롭을 취소한다.
            RelicDismantlePanel targetPanel = eventData.pointerCurrentRaycast.gameObject != null
                ? eventData.pointerCurrentRaycast.gameObject.GetComponentInParent<RelicDismantlePanel>() : null;
            if (targetPanel != null && targetPanel == relicGridUI.DismantlePanel && targetPanel.IsOpen)
            {
                relicManager.EndDrag(null);
                if (!isPlaced) targetPanel.TryStage(blockData);
                else uiAudioManager?.RequestUISound(UISoundType.Error);
                Destroy(gameObject);
                return;
            }
            relicGridUI.GetDropTarget(eventData, out Vector2Int? dropGridPosition, out int? dropStorageIndex);
            relicManager.EndDrag(dropGridPosition, dropStorageIndex);
            if (dropGridPosition.HasValue)
            {
                Vector2Int position = dropGridPosition.Value;
                bool placed = relicManager.GetBlockAt(position.y, position.x) == blockData;
                uiAudioManager?.RequestUISound(placed ? UISoundType.Place : UISoundType.Error);
            }
            else if (dropStorageIndex.HasValue)
            {
                uiAudioManager?.RequestUISound(UISoundType.Place);
            }

            Destroy(gameObject);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right && !isPlaced && !isDragging &&
                relicGridUI?.DismantlePanel != null && relicGridUI.DismantlePanel.IsOpen)
            {
                if (isDismantleStaged) relicGridUI.DismantlePanel.ReturnItem(blockData);
                else relicGridUI.DismantlePanel.TryStage(blockData);
                return;
            }
            if (eventData.button != PointerEventData.InputButton.Right ||
                !isPlaced ||
                isDragging ||
                blockData == null ||
                relicManager == null)
            {
                return;
            }

            relicTooltip?.Hide();
            bool removed = relicManager.UnequipFromGrid(blockData, gridPosition);
            uiAudioManager?.RequestUISound(removed ? UISoundType.Place : UISoundType.Error);
        }

        public void BuildVisualFromShape()
        {
            float iconSize = isPlaced ? EquippedIconSize : isDismantleStaged ? DismantleIconSize : StorageIconSize;
            Image displayIcon = storageIcon != null && !isPlaced ? storageIcon : iconImage;
            if (displayIcon != null)
            {
                if (blockData != null && blockData.SourceData != null)
                {
                    displayIcon.sprite = blockData.SourceData.Image;
                    displayIcon.enabled = (displayIcon.sprite != null);

                    if (displayIcon.sprite != null)
                    {
                        ApplyIconSize(displayIcon, iconSize);
                    }
                }
                else
                {
                    displayIcon.enabled = false;
                }
            }

            UpdateMissingIcon(iconSize);
            UpdateLevelBadge();
        }

        private void UpdateLevelBadge()
        {
            bool visible = isPlaced && !isDragging && blockData != null && blockData.SourceData != null;
            if (!visible)
            {
                if (levelBadge != null) levelBadge.gameObject.SetActive(false);
                if (levelText != null) levelText.gameObject.SetActive(false);
                return;
            }

            if (levelBadge == null)
            {
                // 기존 프리팹의 폰트를 유지하고 장착 슬롯 안에만 배지를 표시한다.
                GameObject badgeObject = new GameObject("LevelBadge", typeof(RectTransform), typeof(Image));
                badgeObject.layer = gameObject.layer;
                levelBadge = badgeObject.GetComponent<RectTransform>();
                levelBadge.SetParent(transform, false);
                levelBadge.anchorMin = levelBadge.anchorMax = new Vector2(1f, 0f);
                levelBadge.pivot = new Vector2(1f, 0f);
                levelBadge.anchoredPosition = new Vector2(-4f, 4f);
                levelBadge.sizeDelta = new Vector2(58f, 24f);
                Image background = badgeObject.GetComponent<Image>();
                background.color = new Color(0.06f, 0.07f, 0.1f, 0.92f);
                background.raycastTarget = false;

                if (levelText == null)
                {
                    GameObject textObject = new GameObject("LevelText", typeof(RectTransform), typeof(TextMeshProUGUI));
                    textObject.layer = gameObject.layer;
                    levelText = textObject.GetComponent<TextMeshProUGUI>();
                    levelText.font = TMP_Settings.defaultFontAsset;
                }
                RectTransform textRect = levelText.rectTransform;
                textRect.SetParent(levelBadge, false);
                textRect.anchorMin = Vector2.zero;
                textRect.anchorMax = Vector2.one;
                textRect.offsetMin = textRect.offsetMax = Vector2.zero;
                levelText.fontSize = 18f;
                levelText.enableAutoSizing = false;
                levelText.enableWordWrapping = false;
                levelText.alignment = TextAlignmentOptions.Center;
                levelText.raycastTarget = false;
            }

            bool disabled = blockData.SourceData.isDisabled;
            levelText.text = disabled ? "봉인" : $"Lv.{blockData.Level}";
            levelText.color = disabled ? new Color(0.85f, 0.65f, 1f) :
                blockData.Level > blockData.BaseLevel ? new Color(0.45f, 1f, 0.6f) :
                blockData.Level < blockData.BaseLevel ? new Color(1f, 0.45f, 0.4f) : Color.white;
            levelText.gameObject.SetActive(true);
            levelBadge.SetAsLastSibling();
            levelBadge.gameObject.SetActive(true);
        }

        private void UpdateMissingIcon(float size)
        {
            bool missing = blockData != null && blockData.SourceData != null && blockData.SourceData.Image == null;
            if (missing && missingIconLabel == null)
            {
                // 원본 아이콘 참조가 빠진 유물을 빈 슬롯과 구분하고 드래그·툴팁을 유지한다.
                GameObject label = new GameObject("MissingIcon", typeof(RectTransform), typeof(TextMeshProUGUI));
                label.transform.SetParent(transform, false);
                missingIconLabel = label.GetComponent<TextMeshProUGUI>();
                missingIconLabel.font = TMP_Settings.defaultFontAsset;
                missingIconLabel.text = "?";
                missingIconLabel.color = Color.white;
                missingIconLabel.alignment = TextAlignmentOptions.Center;
                missingIconLabel.raycastTarget = false;
            }
            if (missingIconLabel == null) return;
            missingIconLabel.gameObject.SetActive(missing);
            missingIconLabel.rectTransform.sizeDelta = Vector2.one * size;
            missingIconLabel.fontSize = size * 0.75f;
        }

        public void BindStorageIcon(Image image)
        {
            storageIcon = image;
            if (storageIcon != null && iconImage != null) iconImage.enabled = false;
        }

        private static void ApplyIconSize(Image image, float size)
        {
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            image.rectTransform.sizeDelta = Vector2.one * size;
            image.rectTransform.anchoredPosition = Vector2.zero;
            image.rectTransform.localScale = Vector3.one;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (isDragging || relicTooltip == null || relicTooltip.IsDraggingEffectPreview ||
                blockData == null || relicManager == null) return;

            RelicBlock liveBlockData = null;

            if (isPlaced)
            {
                liveBlockData = relicManager.GetBlockAt(gridPosition.y, gridPosition.x);
            }
            else
            {
                liveBlockData = relicManager.GetBlockByID(blockData.BlockId);
            }

            if (liveBlockData != null)
            {
                relicTooltip.Show(liveBlockData);
                if (!isPlaced && !isDismantleStaged)
                    relicTooltip.SetEffectPreview(liveBlockData, this, false);
            }
        }
        public void OnPointerExit(PointerEventData eventData)
        {
            if (isDragging) return;
            relicTooltip?.ClearEffectPreview(this);
            if (relicTooltip != null)
            {
                relicTooltip.Hide();
            }
        }
    }
}
