using System;
using System.Linq;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    [Serializable]
    internal sealed class RelicStorageFilterArt
    {
        public Sprite panel;
        public Sprite button;
        public Sprite row;
        public Sprite selected;
        public Sprite arrow;
        public Sprite check;
    }

    internal sealed class RelicStorageFilter
    {
        private readonly RelicManager manager;
        private readonly TMP_FontAsset font;
        private readonly Action changed;
        private readonly RectTransform overlay;
        private readonly RectTransform menu;
        private readonly TextMeshProUGUI caption;
        private readonly RelicStorageFilterArt art;
        private readonly RectTransform arrow;
        private RelicSetBonusData selectedSet;
        private RelicTranscendenceData selectedEffect;

        private static readonly Color Gold = new Color32(255, 220, 148, 255);
        private static string All => LocalizationText.IsEnglishSelected ? "All" : "전체";

        public RelicStorageFilter(RectTransform pages, TMP_FontAsset font, RelicStorageFilterArt art,
            RelicManager manager, Action changed)
        {
            this.manager = manager;
            this.font = font;
            this.art = art;
            this.changed = changed;
            // 보관함 상단의 첫 번째 슬롯 왼쪽에 맞춘다.
            var trigger = CreateRect(pages, "EffectFilter", -150, 0, 200, 58);
            BindButton(trigger, art.button, Toggle, false);
            caption = CreateLabel(CreateRect(trigger, "Label", 6, 1, 86, 32), "");
            arrow = CreateRect(trigger, "Arrow", 76, 1, 24, 16);
            AddIcon(arrow, art.arrow);

            // 보관함 마스크 밖에 별도 레이어를 두어 글자 배율은 유지한다.
            var canvas = pages.GetComponentInParent<Canvas>(true);
            overlay = CreateRect(canvas.transform, "EffectFilterOverlay", 0, 0, 0, 0);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            var backdrop = CreateRect(overlay, "Backdrop", 0, 0, 0, 0);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            var shade = backdrop.gameObject.AddComponent<Image>();
            shade.color = new Color32(5, 7, 15, 155);
            var dismiss = backdrop.gameObject.AddComponent<Button>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            dismiss.onClick.AddListener(Close);
            menu = CreateRect(overlay, "EffectMenu", 0, 0, 1164, 792);
            menu.gameObject.AddComponent<Image>().sprite = art.panel;
            Close();
        }

        public bool Matches(RelicSetBonusData set)
        {
            if (selectedSet != null) return set == selectedSet;
            if (selectedEffect == null) return true;
            return Contributes(set, selectedEffect);
        }

        private static bool Contributes(RelicSetBonusData set, RelicTranscendenceData effect)
        {
            return set != null && effect.requirements != null &&
                   effect.requirements.Any(item => item?.setBonusData == set);
        }

        public void UpdateCaption()
        {
            string name = selectedSet != null ? selectedSet.DisplayName :
                selectedEffect != null ? selectedEffect.DisplayName : All;
            caption.text = name;
            arrow.localScale = new Vector3(1, overlay.gameObject.activeSelf ? -1 : 1, 1);
            caption.color = selectedSet == null && selectedEffect == null ? Color.white : Gold;
        }

        public void Close()
        {
            overlay.gameObject.SetActive(false);
            UpdateCaption();
        }

        private void Toggle()
        {
            if (overlay.gameObject.activeSelf)
            {
                Close();
                return;
            }

            foreach (Transform child in menu)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }

            var sets = manager.GetAvailableSetBonuses().OrderBy(set => set.DisplayName).ToList();
            var effects = sets.Where(set => set.linkedTranscendenceEffects != null)
                .SelectMany(set => set.linkedTranscendenceEffects)
                .Where(effect => effect != null).Distinct().OrderBy(effect => effect.DisplayName).ToList();

            // 행의 테두리를 계산할 때 현재 캔버스의 픽셀 설정을 사용할 수 있게 한다.
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            bool english = LocalizationText.IsEnglishSelected;
            AddOption(0, 339, 1104, 60, All, null, null);
            CreateLabel(CreateRect(menu, "Sets", -186, 274, 160, 32), english ? "Set" : "세트").color =
                new Color32(179, 255, 230, 255);
            CreateLabel(CreateRect(menu, "Effects", 372, 274, 160, 32), english ? "Transcendence" : "초월 효과").color =
                new Color32(236, 208, 255, 255);

            float setStep = RowStep((sets.Count + 1) / 2, 98);
            float effectStep = RowStep(effects.Count, 84);
            for (int i = 0; i < sets.Count; i++)
            {
                var set = sets[i];
                float x = i % 2 == 0 ? -372 : 0;
                AddOption(x, 243 - (i / 2 + 0.5f) * setStep, 360, setStep - 6, set.DisplayName, set, null);
            }
            for (int i = 0; i < effects.Count; i++)
            {
                var effect = effects[i];
                AddOption(372, 243 - (i + 0.5f) * effectStep, 360, effectStep - 4, effect.DisplayName, null, effect);
            }

            UpdateCaption();
        }

        // 두 영역의 행 수가 달라도 같은 높이 안에 짝수 픽셀 간격으로 배치한다.
        private static float RowStep(int rows, int maxStep) => Mathf.Min(maxStep, 2 * (300 / Mathf.Max(1, rows)));

        private void AddOption(float x, float y, float width, float height, string title,
            RelicSetBonusData set, RelicTranscendenceData effect)
        {
            bool selected = set == selectedSet && effect == selectedEffect;
            var rect = CreateRect(menu, title, x, y, width, height);
            BindButton(rect, selected ? art.selected : art.row, () =>
            {
                selectedSet = set;
                selectedEffect = effect;
                Close();
                changed();
            }, true);
            var icon = set != null ? set.statusIcon : effect != null ? effect.statusIcon : null;
            if (icon != null)
            {
                float size = Mathf.Min(64, height - 6);
                AddIcon(CreateRect(rect, "Icon", 44 - width / 2, 0, size, size), icon);
            }
            var label = CreateLabel(CreateRect(rect, "Label", icon != null ? 12 : 0, 0, 152, 30), title);
            if (selected)
            {
                AddIcon(CreateRect(rect, "Check", width / 2 - 30, 0, 33, 33), art.check);
                label.color = Gold;
            }
        }

        private static void AddIcon(RectTransform rect, Sprite sprite)
        {
            var icon = rect.gameObject.AddComponent<Image>();
            icon.sprite = sprite;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        private static void BindButton(RectTransform rect, Sprite sprite, UnityEngine.Events.UnityAction click, bool sliced)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            if (sliced)
            {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f / (3f * image.pixelsPerUnit);
            }
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.colorMultiplier = 1.35f;
            colors.normalColor = colors.selectedColor = Color.white / 1.35f;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.53f, 0.53f, 0.53f, 1);
            colors.fadeDuration = 0.07f;
            button.colors = colors;
            button.onClick.AddListener(click);
        }

        private TextMeshProUGUI CreateLabel(RectTransform rect, string text)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.raycastTarget = false;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.enableAutoSizing = true;
            label.fontSizeMin = 12;
            label.fontSizeMax = 22;
            return label;
        }

        private static RectTransform CreateRect(Transform parent, string name, float x, float y,
            float width, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
        }
    }
}
