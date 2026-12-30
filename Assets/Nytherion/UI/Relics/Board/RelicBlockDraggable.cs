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
        public const float StorageIconSize = RelicWindowLayout.StorageIconSizePx;
        public const float EquippedIconSize = RelicWindowLayout.EquippedIconSizePx;
        public const float LegacyEquippedIconSize = 64f;
        public const float DragIconSize = RelicWindowLayout.DragIconSizePx;
        public const float DismantleIconSize = RelicWindowLayout.DismantleIconSizePx;

        private static readonly Color32 LevelDefaultColor = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
        private static readonly Color32 LevelUpColor = new Color32(0x74, 0xFF, 0x9A, 0xFF);
        private static readonly Color32 LevelDownColor = new Color32(0xFF, 0x7A, 0x70, 0xFF);
        private static readonly Color32 LevelSealedColor = new Color32(0xD9, 0xA6, 0xFF, 0xFF);
        private static readonly Color32 LevelOutlineColor = new Color32(0x0C, 0x0A, 0x0A, 0xFF);
        private static readonly Vector2[] OutlineOffsets =
        {
            new Vector2(-4f, 0f), new Vector2(4f, 0f),
            new Vector2(0f, -4f), new Vector2(0f, 4f),
            new Vector2(-3f, -3f), new Vector2(-3f, 3f),
            new Vector2(3f, -3f), new Vector2(3f, 3f)
        };

        public RelicBlock blockData;

        public bool isPlaced = false;
        public bool isDismantleStaged;
        public Vector2Int gridPosition;

        [SerializeField] private Image iconImage;
        [SerializeField] private bool useWindowStyle;
        [SerializeField] private TMP_FontAsset windowBoldFont;
        private Image storageIcon;
        private TextMeshProUGUI missingIconLabel;

        private CanvasGroup canvasGroup;
        private RectTransform rectTransform;
        [SerializeField] private TextMeshProUGUI levelText;
        private RectTransform levelBadge;
        private RectTransform windowLevelRoot;
        private TextMeshProUGUI windowLevelMain;
        private TextMeshProUGUI[] windowLevelOutlines;
        private bool isDragging = false;
        private bool isPointerOver = false;
        public bool IsPointerOver => isPointerOver;
        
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
            NotifyRetired();
            if (inputManager != null)
            {
                inputManager.onRelicRotate -= HandleRotation;
            }
        }

        /// <summary>쪽 넘김·정렬 등으로 오브젝트가 비활성화/제거될 때 호버 중이던 설명과 영향 표시를 정리한다.</summary>
        public void NotifyRetired()
        {
            bool wasHovered = isPointerOver;
            isPointerOver = false;
            CancelDrag();
            if (wasHovered)
            {
                if (isPlaced && relicGridUI != null && relicGridUI.IsWindowMode)
                {
                    relicGridUI.ClearPreview();
                }
                relicTooltip?.HideForOwner(this);
            }
            relicTooltip?.ClearEffectPreview(this);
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
                if (relicTooltip != null && relicTooltip.IsFixedWindowPanel)
                {
                    relicTooltip.Show(blockData);
                }
            }
        }
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (isDismantleStaged) return;
            if (eventData.button != PointerEventData.InputButton.Left) return;

            if (blockData == null || relicManager == null || relicGridUI == null || relicGridUI.rootCanvas == null) return;

            isDragging = true;
            if (levelBadge != null) levelBadge.gameObject.SetActive(false);
            if (windowLevelRoot != null) windowLevelRoot.gameObject.SetActive(false);
            if (relicTooltip != null && relicTooltip.IsFixedWindowPanel)
            {
                relicTooltip.SetDragLock(blockData, this);
            }
            else
            {
                relicTooltip?.Hide();
            }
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
            rectTransform.pivot = new Vector2(0.5f, 0.5f);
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
            relicTooltip?.ClearDragLock(this);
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
            relicTooltip?.ClearDragLock(this);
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
            float equippedSize = useWindowStyle ? EquippedIconSize : LegacyEquippedIconSize;
            float iconSize = isPlaced ? equippedSize : isDismantleStaged ? DismantleIconSize : StorageIconSize;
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
                if (windowLevelRoot != null) windowLevelRoot.gameObject.SetActive(false);
                return;
            }

            if (useWindowStyle)
            {
                UpdateWindowLevelLabel();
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

        private void UpdateWindowLevelLabel()
        {
            if (levelText != null) levelText.gameObject.SetActive(false);
            if (windowLevelRoot == null)
            {
                GameObject rootObj = new GameObject("WindowLevelLabel", typeof(RectTransform));
                rootObj.layer = gameObject.layer;
                windowLevelRoot = rootObj.GetComponent<RectTransform>();
                windowLevelRoot.SetParent(transform, false);

                TMP_FontAsset font = windowBoldFont != null ? windowBoldFont : TMP_Settings.defaultFontAsset;
                windowLevelOutlines = new TextMeshProUGUI[OutlineOffsets.Length];
                for (int i = 0; i < OutlineOffsets.Length; i++)
                {
                    windowLevelOutlines[i] = CreateWindowLevelText(windowLevelRoot, $"Outline_{i}", font, OutlineOffsets[i], LevelOutlineColor);
                }
                windowLevelMain = CreateWindowLevelText(windowLevelRoot, "Value", font, Vector2.zero, LevelDefaultColor);
            }

            bool disabled = blockData.SourceData.isDisabled;
            string label = disabled
                ? Nytherion.Core.Utils.LocalizationText.Get(Nytherion.Core.Utils.LocalizationTables.UI, "ui.relic.sealed", "봉인", "Sealed")
                : blockData.Level.ToString();
            Color32 color = disabled ? LevelSealedColor :
                blockData.Level > blockData.BaseLevel ? LevelUpColor :
                blockData.Level < blockData.BaseLevel ? LevelDownColor : LevelDefaultColor;

            if (disabled)
            {
                windowLevelRoot.anchorMin = windowLevelRoot.anchorMax = new Vector2(1f, 0f);
                windowLevelRoot.pivot = new Vector2(1f, 0f);
                windowLevelRoot.anchoredPosition = new Vector2(-4f, 4f);
                windowLevelRoot.sizeDelta = new Vector2(96f, 32f);
            }
            else
            {
                // 칸 기준 중심 (19, 18.4) 도트 = (95, -92) px from top-left
                windowLevelRoot.anchorMin = windowLevelRoot.anchorMax = new Vector2(0f, 1f);
                windowLevelRoot.pivot = new Vector2(0.5f, 0.5f);
                windowLevelRoot.anchoredPosition = new Vector2(
                    RelicWindowLayout.Dots(RelicWindowLayout.BoardLevelCenterXDots),
                    -RelicWindowLayout.Dots(RelicWindowLayout.BoardLevelCenterYDots));
                windowLevelRoot.sizeDelta = new Vector2(48f, 32f);
            }

            TextAlignmentOptions alignment = disabled ? TextAlignmentOptions.BottomRight : TextAlignmentOptions.Center;
            for (int i = 0; i < windowLevelOutlines.Length; i++)
            {
                windowLevelOutlines[i].alignment = alignment;
                windowLevelOutlines[i].text = label;
            }
            windowLevelMain.alignment = alignment;
            windowLevelMain.color = color;
            windowLevelMain.text = label;

            windowLevelRoot.SetAsLastSibling();
            windowLevelRoot.gameObject.SetActive(true);
        }

        private static TextMeshProUGUI CreateWindowLevelText(RectTransform parent, string name, TMP_FontAsset font, Vector2 offset, Color32 color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offset;
            rt.offsetMax = offset;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = RelicWindowTextUtility.SmallFontSize;
            tmp.fontStyle = FontStyles.Normal;
            tmp.enableAutoSizing = false;
            tmp.enableWordWrapping = false;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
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
            isPointerOver = true;
            NotifyHovered();
        }

        /// <summary>포인터가 슬롯 위에 머문 상태에서 새 유물이 바인딩됐을 때 설명·미리보기를 즉시 갱신한다.</summary>
        public void NotifyHovered()
        {
            isPointerOver = true;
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
                relicTooltip.Show(liveBlockData, this);
                if (isPlaced && relicGridUI != null && relicGridUI.IsWindowMode)
                {
                    relicGridUI.ShowPlacementPreview(liveBlockData, gridPosition);
                }
                if (!isPlaced && !isDismantleStaged)
                    relicTooltip.SetEffectPreview(liveBlockData, this, false);
            }
        }
        public void OnPointerExit(PointerEventData eventData)
        {
            isPointerOver = false;
            if (isDragging) return;
            if (isPlaced && relicGridUI != null && relicGridUI.IsWindowMode)
            {
                relicGridUI.ClearPreview();
            }
            relicTooltip?.ClearEffectPreview(this);
            if (relicTooltip != null)
            {
                relicTooltip.HideForOwner(this);
            }
        }
    }
}
