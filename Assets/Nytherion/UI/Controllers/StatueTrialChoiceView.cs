using System;
using Nytherion.Core.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.Controllers
{
    public sealed class StatueTrialChoiceView : UIPanelBase
    {
        private InputManager input;
        private TMP_Text description;
        private TMP_Text acceptLabel;
        private TMP_Text leaveLabel;
        private Button accept;
        private Action acceptAction;
        private Action leaveAction;
        private float previousTimeScale;
        private bool previousCursorVisible;
        private bool previousControlsEnabled;
        private CursorLockMode previousCursorLock;
        private TMP_FontAsset font;

        public static StatueTrialChoiceView Create(Transform owner, TMP_FontAsset font)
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
            view.font = font != null ? font : TMP_Settings.defaultFontAsset;
            view.ConstructParent(FindObjectOfType<GlobalUIManager>(), FindObjectOfType<AudioManager>());
            var shade = Box(root.transform, "Shade", new Color(0.01f, 0.02f, 0.04f, 0.8f), Vector2.zero, Vector2.zero);
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            var card = Box(root.transform, "Card", new Color(0.08f, 0.09f, 0.13f, 1f), Vector2.zero, new Vector2(780, 450));
            view.description = view.Label(card.transform, "", new Vector2(0, 65), new Vector2(710, 280), 29);
            view.accept = view.Choice(card.transform, new Vector2(-175, -150), out view.acceptLabel, () => view.Choose(true));
            view.Choice(card.transform, new Vector2(175, -150), out view.leaveLabel, () => view.Choose(false));
            return view;
        }

        public void Show(string text, string acceptText, string leaveText, Action onAccept, Action onLeave)
        {
            if (IsOpen) return;
            description.text = text;
            acceptLabel.text = acceptText;
            leaveLabel.text = leaveText;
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
            accept.Select();
        }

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

        private Button Choice(Transform parent, Vector2 position, out TMP_Text label, Action action)
        {
            var box = Box(parent, "Choice", new Color(0.22f, 0.27f, 0.35f), position, new Vector2(320, 76));
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box;
            label = Label(box.transform, "", Vector2.zero, new Vector2(300, 65), 27);
            button.onClick.AddListener(() => action());
            return button;
        }

        private TMP_Text Label(Transform parent, string text, Vector2 position, Vector2 size, float fontSize)
        {
            var obj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            var label = obj.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            label.rectTransform.sizeDelta = size;
            label.rectTransform.anchoredPosition = position;
            return label;
        }

        private static Image Box(Transform parent, string name, Color color, Vector2 position, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            image.color = color;
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = position;
            return image;
        }
    }
}
