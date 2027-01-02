using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Dungeon;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nytherion.UI.Controllers
{
    public sealed class StatueTrialChoiceView : UIPanelBase
    {
        private const float PixelScale = 5f;
        private const float ShadowOffsetY = -3f;
        private static readonly Color ShadeColor = new Color32(5, 8, 14, 171);
        private static readonly Color ShadowColor = new Color32(11, 11, 18, 255);
        private static readonly Color DefaultTextColor = new Color32(255, 243, 216, 255);
        private static readonly Color CurrentSeatColor = new Color32(255, 233, 160, 255);
        private static readonly Color DoneSeatColor = Color.white;
        private static readonly Color WarningTextColor = new Color32(255, 138, 122, 255);
        private static readonly Color ButtonSelectedTextColor = Color.white;
        private static readonly Color ButtonNormalTextColor = new Color32(216, 212, 204, 255);

        public struct ChoicePresentation
        {
            public string statueTitle;
            public string statDisplayName;
            public IReadOnlyList<float> bonuses;
            public int completedStages;
            public int nextEnemyCount;
            public float nextTimeLimit;
            public string error;
            public StatueTrialUiTheme theme;
            public StatueTrialReward reward;
        }

        internal sealed class ShadowedLabel
        {
            public readonly TextMeshProUGUI shadow;
            public readonly TextMeshProUGUI main;
            public readonly RectTransform root;

            public ShadowedLabel(RectTransform parent, string name, Vector2 anchoredPosition, Vector2 size,
                Vector2 pivot, TextAlignmentOptions alignment, TMP_FontAsset font, float fontSize)
            {
                var holder = new GameObject(name, typeof(RectTransform));
                holder.transform.SetParent(parent, false);
                root = holder.GetComponent<RectTransform>();
                root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
                root.pivot = pivot;
                root.anchoredPosition = anchoredPosition;
                root.sizeDelta = size;

                shadow = CreateChild(root, "Shadow", new Vector2(0f, ShadowOffsetY), alignment, font, fontSize, ShadowColor);
                main = CreateChild(root, "Text", Vector2.zero, alignment, font, fontSize, DefaultTextColor);
            }

            public void SetText(string text)
            {
                shadow.text = text;
                main.text = text;
            }

            public void SetStyle(TMP_FontAsset font, Color color)
            {
                if (font != null)
                {
                    shadow.font = font;
                    main.font = font;
                }
                main.color = color;
            }

            public void SetPosition(Vector2 anchoredPosition)
            {
                root.anchoredPosition = anchoredPosition;
            }

            public void SetActive(bool active)
            {
                root.gameObject.SetActive(active);
            }

            public void ForceMeshUpdate()
            {
                shadow.ForceMeshUpdate(true, true);
                main.ForceMeshUpdate(true, true);
            }

            private static TextMeshProUGUI CreateChild(RectTransform parent, string name, Vector2 offset,
                TextAlignmentOptions alignment, TMP_FontAsset font, float fontSize, Color color)
            {
                var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                obj.transform.SetParent(parent, false);
                var rect = obj.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = offset;
                rect.offsetMax = offset;
                var label = obj.GetComponent<TextMeshProUGUI>();
                if (font != null) label.font = font;
                label.fontSize = fontSize;
                label.alignment = alignment;
                label.color = color;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Overflow;
                label.raycastTarget = false;
                return label;
            }
        }

        public sealed class ChoiceButtonVisual : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
        {
            private Image targetImage;
            private ShadowedLabel label;
            private Sprite normalSprite;
            private Sprite selectedSprite;
            private Action onHovered;
            private Action onSelected;
            private bool isSelected;

            public bool IsHighlighted => isSelected;
            public Sprite CurrentSprite => targetImage != null ? targetImage.sprite : null;
            public Color CurrentTextColor => label != null ? label.main.color : Color.clear;

            internal void Bind(Image image, ShadowedLabel textLabel, Action hoveredCallback, Action selectedCallback)
            {
                targetImage = image;
                label = textLabel;
                onHovered = hoveredCallback;
                onSelected = selectedCallback;
            }

            internal void ConfigureSprites(Sprite normal, Sprite selected)
            {
                normalSprite = normal;
                selectedSprite = selected;
                Refresh();
            }

            internal void SetSelectedState(bool selected)
            {
                isSelected = selected;
                Refresh();
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                onHovered?.Invoke();
            }

            public void OnSelect(BaseEventData eventData)
            {
                onSelected?.Invoke();
            }

            public void OnDeselect(BaseEventData eventData)
            {
                // Selection transfer and empty-click recovery are handled by StatueTrialChoiceView.
            }

            private void Refresh()
            {
                if (targetImage != null)
                {
                    targetImage.sprite = isSelected && selectedSprite != null ? selectedSprite : normalSprite;
                }
                if (label != null)
                {
                    label.main.color = isSelected ? ButtonSelectedTextColor : ButtonNormalTextColor;
                }
            }
        }

        private InputManager input;
        private TMP_FontAsset fallbackFont;
        private Image panelImage;
        private ShadowedLabel titleLabel;
        private readonly Image[] seatImages = new Image[3];
        private readonly ShadowedLabel[] seatLabels = new ShadowedLabel[3];
        private readonly Image[] linkImages = new Image[2];
        private Image enemyIconImage;
        private ShadowedLabel enemyCountLabel;
        private Image timeIconImage;
        private ShadowedLabel timeLimitLabel;
        private ShadowedLabel warningLabel;
        private Button acceptButton;
        private Button leaveButton;
        private Button lastSelectedButton;
        private ChoiceButtonVisual acceptVisual;
        private ChoiceButtonVisual leaveVisual;
        private ShadowedLabel acceptLabel;
        private ShadowedLabel leaveLabel;
        private Action acceptAction;
        private Action leaveAction;
        private float previousTimeScale;
        private bool previousCursorVisible;
        private bool previousControlsEnabled;
        private CursorLockMode previousCursorLock;

        public Button AcceptButton => acceptButton;
        public Button LeaveButton => leaveButton;
        public ChoiceButtonVisual AcceptVisual => acceptVisual;
        public ChoiceButtonVisual LeaveVisual => leaveVisual;
        public Image PanelImage => panelImage;
        public IReadOnlyList<Image> SeatImages => seatImages;
        public IReadOnlyList<Image> LinkImages => linkImages;

        public static StatueTrialChoiceView Create(Transform owner, TMP_FontAsset fallbackFont)
        {
            var root = new GameObject("StatueTrialChoice", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            root.transform.SetParent(owner, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var view = root.AddComponent<StatueTrialChoiceView>();
            view.input = FindObjectOfType<InputManager>();
            view.fallbackFont = fallbackFont != null ? fallbackFont : TMP_Settings.defaultFontAsset;
            view.ConstructParent(FindObjectOfType<GlobalUIManager>(), FindObjectOfType<AudioManager>());
            view.BuildLayout(root.transform);
            return view;
        }

        public void Show(in ChoicePresentation data, Action onAccept, Action onLeave)
        {
            if (IsOpen) return;
            ApplyPresentation(data);
            acceptAction = onAccept;
            leaveAction = onLeave;
            previousTimeScale = Time.timeScale;
            previousCursorVisible = Cursor.visible;
            previousCursorLock = Cursor.lockState;
            previousControlsEnabled = input != null && input.PlayerControlsEnabled;
            Open();
            Time.timeScale = 0f;
            input?.DisablePlayerControls();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SelectChoiceButton(acceptButton, updateEventSystem: true);
        }

        private void Update()
        {
            RestoreSelectionIfCleared();
        }

        public void RestoreSelectionIfCleared()
        {
            if (!IsOpen) return;
            var eventSystem = EventSystem.current;
            if (eventSystem == null) return;
            var current = eventSystem.currentSelectedGameObject;
            if (current != acceptButton.gameObject && current != leaveButton.gameObject)
            {
                SelectChoiceButton(lastSelectedButton != null ? lastSelectedButton : acceptButton, updateEventSystem: true);
            }
        }

        private void SelectChoiceButton(Button target, bool updateEventSystem)
        {
            if (updateEventSystem && !IsOpen) return;
            lastSelectedButton = target == leaveButton ? leaveButton : acceptButton;
            bool acceptActive = lastSelectedButton == acceptButton;
            acceptVisual.SetSelectedState(acceptActive);
            leaveVisual.SetSelectedState(!acceptActive);
            if (updateEventSystem && IsOpen && EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject != lastSelectedButton.gameObject)
            {
                EventSystem.current.SetSelectedGameObject(lastSelectedButton.gameObject);
            }
        }

        public void ApplyPresentation(in ChoicePresentation data)
        {
            var theme = data.theme;
            var reward = data.reward;
            TMP_FontAsset boldFont = theme?.boldFont != null ? theme.boldFont : fallbackFont;
            TMP_FontAsset regularFont = theme?.regularFont != null ? theme.regularFont : boldFont;
            Color offSeatColor = theme != null ? theme.offSeatTextColor : new Color32(119, 128, 154, 255);

            if (reward != null && reward.panelSprite != null)
            {
                panelImage.sprite = reward.panelSprite;
                panelImage.color = Color.white;
            }
            else
            {
                panelImage.sprite = null;
                panelImage.color = new Color(0.08f, 0.09f, 0.13f, 1f);
            }

            titleLabel.SetStyle(boldFont, DefaultTextColor);
            titleLabel.SetText($"{data.statueTitle} · {data.statDisplayName}");

            int done = Mathf.Clamp(data.completedStages, 0, 3);
            for (int i = 0; i < 3; i++)
            {
                bool isDone = i < done;
                bool isNow = i == done;
                Sprite seatSprite = isDone ? reward?.seatDoneSprite
                    : isNow ? reward?.seatNowSprite
                    : theme?.seatOffSprite;
                seatImages[i].sprite = seatSprite;
                seatImages[i].color = seatSprite != null ? Color.white : new Color(0.18f, 0.2f, 0.26f, 1f);

                float bonus = data.bonuses != null && i < data.bonuses.Count ? data.bonuses[i] : 0f;
                seatLabels[i].SetText($"+{bonus * 100f:0.#}%");
                seatLabels[i].SetStyle(
                    isDone || isNow ? boldFont : regularFont,
                    isDone ? DoneSeatColor : isNow ? CurrentSeatColor : offSeatColor);
            }

            for (int i = 0; i < 2; i++)
            {
                bool activeLink = i < done;
                Sprite linkSprite = activeLink ? reward?.linkActiveSprite : theme?.linkOffSprite;
                linkImages[i].sprite = linkSprite;
                linkImages[i].color = linkSprite != null ? Color.white : new Color(0.25f, 0.28f, 0.35f, 1f);
            }

            bool hasError = !string.IsNullOrEmpty(data.error);
            bool hasRightNotice = done > 0 || hasError;
            float infoStartX = hasRightNotice ? 20f : 49f;
            float infoY = 72f;

            enemyIconImage.sprite = theme?.enemyIcon;
            enemyIconImage.enabled = enemyIconImage.sprite != null;
            enemyIconImage.rectTransform.anchoredPosition = DotPos(infoStartX, infoY);

            enemyCountLabel.SetStyle(boldFont, DefaultTextColor);
            enemyCountLabel.SetPosition(DotPos(infoStartX + 16f, infoY + 6f));
            enemyCountLabel.SetText(data.nextEnemyCount.ToString());

            timeIconImage.sprite = theme?.timeIcon;
            timeIconImage.enabled = timeIconImage.sprite != null;
            timeIconImage.rectTransform.anchoredPosition = DotPos(infoStartX + 31f, infoY);

            timeLimitLabel.SetStyle(boldFont, DefaultTextColor);
            timeLimitLabel.SetPosition(DotPos(infoStartX + 45f, infoY + 6f));
            timeLimitLabel.SetText($"{data.nextTimeLimit:0.#}초");

            warningLabel.SetActive(hasRightNotice);
            if (hasRightNotice)
            {
                warningLabel.SetStyle(regularFont, WarningTextColor);
                if (hasError)
                {
                    warningLabel.SetText("생성 실패 · 다시 도전");
                }
                else
                {
                    float riskBonus = data.bonuses != null && done - 1 < data.bonuses.Count ? data.bonuses[done - 1] : 0f;
                    warningLabel.SetText($"실패하면 +{riskBonus * 100f:0.#}% 잃음");
                }
            }

            acceptVisual.ConfigureSprites(theme?.buttonGoNormal, theme?.buttonGoSelected);
            leaveVisual.ConfigureSprites(theme?.buttonTakeNormal, theme?.buttonTakeSelected);

            acceptLabel.SetStyle(boldFont, ButtonSelectedTextColor);
            acceptLabel.SetText(done == 0 ? "도전" : "계속 도전");

            leaveLabel.SetStyle(boldFont, ButtonNormalTextColor);
            if (done == 0)
            {
                leaveLabel.SetText("떠나기");
            }
            else
            {
                float claimBonus = data.bonuses != null && done - 1 < data.bonuses.Count ? data.bonuses[done - 1] : 0f;
                leaveLabel.SetText($"+{claimBonus * 100f:0.#}% 받기");
            }

            lastSelectedButton = acceptButton;
            acceptVisual.SetSelectedState(true);
            leaveVisual.SetSelectedState(false);
        }

        public void ForceRefreshTextMeshes()
        {
            titleLabel.ForceMeshUpdate();
            for (int i = 0; i < 3; i++) seatLabels[i].ForceMeshUpdate();
            enemyCountLabel.ForceMeshUpdate();
            timeLimitLabel.ForceMeshUpdate();
            warningLabel.ForceMeshUpdate();
            acceptLabel.ForceMeshUpdate();
            leaveLabel.ForceMeshUpdate();
        }

        private void BuildLayout(Transform root)
        {
            var shadeObj = new GameObject("Shade", typeof(RectTransform), typeof(Image));
            shadeObj.transform.SetParent(root, false);
            var shade = shadeObj.GetComponent<Image>();
            shade.color = ShadeColor;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.offsetMin = Vector2.zero;
            shade.rectTransform.offsetMax = Vector2.zero;

            var panelObj = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panelObj.transform.SetParent(root, false);
            panelImage = panelObj.GetComponent<Image>();
            panelImage.raycastTarget = false;
            var panelRect = panelImage.rectTransform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = DotSize(160f, 121f);

            titleLabel = new ShadowedLabel(panelRect, "Title", DotPos(80f, 27f), new Vector2(720f, 52f),
                new Vector2(0.5f, 0.5f), TextAlignmentOptions.Center, fallbackFont, 36f);

            for (int i = 0; i < 3; i++)
            {
                float seatX = 17f + 46f * i;
                seatImages[i] = CreateTopLeftImage(panelRect, $"Seat_{i}", DotPos(seatX, 43f), DotSize(34f, 24f));
                seatLabels[i] = new ShadowedLabel(panelRect, $"SeatLabel_{i}", DotPos(seatX + 17f, 55f),
                    DotSize(34f, 24f), new Vector2(0.5f, 0.5f), TextAlignmentOptions.Center, fallbackFont, 36f);

                if (i < 2)
                {
                    linkImages[i] = CreateTopLeftImage(panelRect, $"Link_{i}", DotPos(seatX + 34f, 52f), DotSize(12f, 6f));
                }
            }

            enemyIconImage = CreateTopLeftImage(panelRect, "IconEnemy", DotPos(49f, 72f), DotSize(13f, 13f));
            enemyCountLabel = new ShadowedLabel(panelRect, "EnemyCount", DotPos(65f, 78f), new Vector2(100f, 48f),
                new Vector2(0f, 0.5f), TextAlignmentOptions.MidlineLeft, fallbackFont, 36f);

            timeIconImage = CreateTopLeftImage(panelRect, "IconTime", DotPos(80f, 72f), DotSize(11f, 13f));
            timeLimitLabel = new ShadowedLabel(panelRect, "TimeLimit", DotPos(94f, 78f), new Vector2(140f, 48f),
                new Vector2(0f, 0.5f), TextAlignmentOptions.MidlineLeft, fallbackFont, 36f);

            warningLabel = new ShadowedLabel(panelRect, "Warning", DotPos(141f, 78f), new Vector2(360f, 40f),
                new Vector2(1f, 0.5f), TextAlignmentOptions.MidlineRight, fallbackFont, 24f);

            acceptButton = CreateChoiceButton(panelRect, "ButtonGo", 15f, 91f,
                out acceptVisual, out acceptLabel, () => Choose(true));
            leaveButton = CreateChoiceButton(panelRect, "ButtonTake", 83f, 91f,
                out leaveVisual, out leaveLabel, () => Choose(false));

            var goNav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnRight = leaveButton,
                selectOnLeft = leaveButton
            };
            acceptButton.navigation = goNav;

            var takeNav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = acceptButton,
                selectOnRight = acceptButton
            };
            leaveButton.navigation = takeNav;
        }

        private Button CreateChoiceButton(RectTransform parent, string name, float dotX, float dotY,
            out ChoiceButtonVisual visual, out ShadowedLabel label, Action onClick)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(ChoiceButtonVisual));
            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = DotPos(dotX, dotY);
            rect.sizeDelta = DotSize(62f, 17f);

            var image = obj.GetComponent<Image>();
            image.color = Color.white;

            var button = obj.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => onClick());

            // preview.py: X + 31*S, Y + 8*S + 2 (relative to button top-left)
            label = new ShadowedLabel(rect, "Label", new Vector2(31f * PixelScale, -(8f * PixelScale + 2f)),
                DotSize(62f, 17f), new Vector2(0.5f, 0.5f), TextAlignmentOptions.Center, fallbackFont, 36f);

            visual = obj.GetComponent<ChoiceButtonVisual>();
            visual.Bind(
                image,
                label,
                hoveredCallback: () => { if (IsOpen) SelectChoiceButton(button, updateEventSystem: true); },
                selectedCallback: () => { if (IsOpen) SelectChoiceButton(button, updateEventSystem: false); });
            return button;
        }

        private static Image CreateTopLeftImage(RectTransform parent, string name, Vector2 anchoredPosition, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            var image = obj.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static Vector2 DotPos(float x, float y) => new Vector2(x * PixelScale, -y * PixelScale);
        private static Vector2 DotSize(float w, float h) => new Vector2(w * PixelScale, h * PixelScale);

        private void Choose(bool proceed)
        {
            if (!IsOpen) return;
            Action action = proceed ? acceptAction : leaveAction;
            Close();
            action?.Invoke();
        }

        public override void Close()
        {
            if (!IsOpen) return;
            base.Close();
            Time.timeScale = previousTimeScale;
            if (previousControlsEnabled) input?.EnablePlayerControls();
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
            acceptAction = leaveAction = null;
        }

        private void OnDisable() => Close();
        private void OnDestroy() => Close();
    }
}
