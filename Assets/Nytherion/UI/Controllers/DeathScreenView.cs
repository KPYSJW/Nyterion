using System;
using System.Collections;
using Nytherion.Core.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nytherion.UI.Controllers
{
    public sealed class DeathScreenView : UIPanelBase
    {
        public event Action RestartRequested;
        public event Action TitleRequested;
        private InputManager input;
        private Button restart;
        private Button title;
        private TMP_Text status;
        private TMP_FontAsset font;
        private float fadeDuration;
        private bool busy;
        private bool released;
        private float previousTimeScale;
        private bool previousCursorVisible;
        private CursorLockMode previousCursorLock;

        public static DeathScreenView Create(DeathScreenSettings settings, InputManager input, bool isVictory = false)
        {
            var root = new GameObject(isVictory ? "GameClearScreen" : "DeathScreen", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var view = root.AddComponent<DeathScreenView>();
            view.input = input;
            view.font = settings != null && settings.font != null ? settings.font : TMP_Settings.defaultFontAsset;
            view.fadeDuration = settings != null ? Mathf.Max(0f, settings.fadeDuration) : 0.35f;
            view.Build(isVictory);
            return view;
        }

        private void Build(bool isVictory)
        {
            var shade = Image("Shade", transform, new Color(0.015f, 0.02f, 0.035f, 0.82f));
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.sizeDelta = Vector2.zero;

            var border = Image("Border", transform, isVictory ? new Color(0.7f, 0.59f, 0.32f) : new Color(0.48f, 0.36f, 0.38f));
            Place(border.rectTransform, Vector2.zero, new Vector2(764f, 454f));
            var card = Image("Card", border.transform, new Color(0.065f, 0.075f, 0.095f));
            Place(card.rectTransform, Vector2.zero, new Vector2(760f, 450f));
            Label("Title", card.transform, isVictory ? "게임 클리어!" : "사망했습니다", 62f, new Vector2(0f, 125f),
                new Vector2(700f, 90f), isVictory ? new Color(1f, 0.85f, 0.45f) : new Color(0.96f, 0.43f, 0.43f));
            Label("Subtitle", card.transform, isVictory ? "마지막 보스를 쓰러뜨렸습니다." : "다시 도전하시겠습니까?", 28f,
                new Vector2(0f, 48f), new Vector2(700f, 55f), new Color(0.8f, 0.82f, 0.86f));
            restart = Choice(card.transform, isVictory ? "다시 시작" : "재시작", new Vector2(-163f, -45f), () => RestartRequested?.Invoke());
            title = Choice(card.transform, "타이틀로", new Vector2(163f, -45f), () => TitleRequested?.Invoke());
            status = Label("Status", card.transform, "재시작 시 첫 스테이지에서 새 던전을 시작합니다.", 23f,
                new Vector2(0f, -146f), new Vector2(700f, 80f), new Color(0.65f, 0.69f, 0.75f));
            var navigation = restart.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnRight = title;
            restart.navigation = navigation;
            navigation = title.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            navigation.selectOnLeft = restart;
            title.navigation = navigation;
        }

        public override void Open(bool closeOthers = true)
        {
            if (IsOpen) return;
            previousTimeScale = Time.timeScale;
            previousCursorVisible = Cursor.visible;
            previousCursorLock = Cursor.lockState;
            base.Open(closeOthers);
            Freeze();
            controlledCanvasGroup.alpha = 0f;
            SetBusy(true);
            StartCoroutine(FadeIn());
        }

        private IEnumerator FadeIn()
        {
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                controlledCanvasGroup.alpha = Mathf.Clamp01(elapsed / fadeDuration);
                yield return null;
            }
            controlledCanvasGroup.alpha = 1f;
            SetBusy(false);
            restart.Select();
        }

        private void Freeze()
        {
            Time.timeScale = 0f;
            input.DisablePlayerControls();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void LateUpdate()
        {
            if (!IsOpen || released) return;
            // Some legacy panel shortcuts poll the keyboard outside the player action map.
            globalUIManager?.RegisterOpenedPanel(this);
            Freeze();
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (!busy && (selected == null || !selected.transform.IsChildOf(transform))) restart.Select();
        }

        // Escape/pause must not dismiss a death screen.
        public override void Close() { }

        public void SetBusy(bool value)
        {
            busy = value;
            restart.interactable = !value;
            title.interactable = !value;
        }

        public void ShowError(string message)
        {
            status.text = message;
            SetBusy(false);
            restart.Select();
        }

        public void Release()
        {
            if (released) return;
            released = true;
            StopAllCoroutines();
            base.Close();
            // A paused menu may have been open before death; the destination must run normally.
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            input.EnablePlayerControls();
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }

        private void OnDestroy()
        {
            if (IsOpen && !released) Release();
        }

        private static Image Image(string name, Transform parent, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<UnityEngine.UI.Image>();
            image.color = color;
            return image;
        }

        private TMP_Text Label(string name, Transform parent, string text, float size,
            Vector2 position, Vector2 dimensions, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            var label = obj.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            Place(label.rectTransform, position, dimensions);
            return label;
        }

        private Button Choice(Transform parent, string text, Vector2 position, Action action)
        {
            var image = Image(text, parent, new Color(0.17f, 0.2f, 0.25f));
            Place(image.rectTransform, position, new Vector2(290f, 76f));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f);
            colors.selectedColor = new Color(1.45f, 1.45f, 1.45f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.7f);
            button.colors = colors;
            button.onClick.AddListener(() => { if (!busy) action(); });
            Label("Label", image.transform, text, 32f, Vector2.zero, new Vector2(280f, 70f), Color.white);
            return button;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
