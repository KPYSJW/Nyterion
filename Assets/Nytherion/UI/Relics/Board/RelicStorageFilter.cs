using System;
using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Nytherion.UI.RelicBoard
{
    public enum RelicFilterTab
    {
        Set = 0,
        Effect = 1,
    }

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

    [Serializable]
    internal sealed class RelicWindowFilterArt
    {
        public Sprite filterBaseAll;
        public Sprite filterRowOn;
        public Sprite filterRowHover;
        public Sprite filterTabOn;
        public Sprite filterTabOff;
        public Sprite filterTabHover;
        public Sprite[] keywordIcons;
    }

    internal sealed class RelicStorageFilter
    {
        private readonly RelicManager manager;
        private readonly TMP_FontAsset font;
        private readonly Action changed;
        private readonly bool windowMode;

        // 레거시 모드 필드
        private readonly RectTransform overlay;
        private readonly RectTransform menu;
        private readonly TextMeshProUGUI caption;
        private readonly RelicStorageFilterArt art;
        private readonly RectTransform arrow;

        // 확정 유물창 모드 필드
        private readonly Button windowTriggerButton;
        private readonly TextMeshProUGUI windowCaption;
        private readonly RelicWindowButtonVisual windowTriggerVisual;
        private readonly RectTransform windowBackdrop;
        private readonly RectTransform windowPanel;
        private readonly RelicWindowFilterArt windowArt;
        private readonly RectTransform windowViewport;
        private readonly RectTransform windowContent;
        private readonly GameObject windowScrollHint;
        private readonly WindowFilterTab setTab;
        private readonly WindowFilterTab effectTab;
        private readonly List<WindowOptionRow> windowRows = new List<WindowOptionRow>();
        private int windowScrollRow;
        private int windowTotalRows;

        private RelicSetBonusData selectedSet;
        private RelicKeyword selectedKeyword = RelicKeyword.None;
        private RelicTranscendenceData selectedEffect;
        private RelicFilterTab activeTab = RelicFilterTab.Set;
        private RelicFilterTab lastTab = RelicFilterTab.Set;

        private static readonly Color Gold = new Color32(255, 220, 148, 255);
        private static readonly Color32 WindowNormalTextColor = new Color32(0xCF, 0xDB, 0xE2, 0xFF);   // #CFDBE2
        private static readonly Color32 WindowCaptionTextColor = new Color32(0xE6, 0xF4, 0xF8, 0xFF);  // #E6F4F8
        private static readonly Color32 WindowSelectedTextColor = new Color32(0xB6, 0xFB, 0xFF, 0xFF); // #B6FBFF
        private static readonly Color32 WindowHoverTextColor = new Color32(0xFF, 0xFF, 0xFF, 0xFF);    // #FFFFFF

        private const int WindowColumns = RelicWindowLayout.FilterColumns;
        private const int WindowVisibleRows = RelicWindowLayout.FilterVisibleRows;
        private const float WindowCellWidthDots = RelicWindowLayout.FilterCellWidthDots;
        private const float WindowCellHeightDots = RelicWindowLayout.FilterCellHeightDots;
        private const float WindowColStepDots = RelicWindowLayout.FilterColStepDots;
        private const float WindowRowStepDots = RelicWindowLayout.FilterRowStepDots;
        private const float WindowButtonLabelMaxWidth = RelicWindowLayout.FilterButtonLabelMaxWidthPx;
        private const float WindowOptionLabelMaxWidth = RelicWindowLayout.FilterOptionLabelMaxWidthPx;

        private static string All => LocalizationText.IsEnglishSelected ? "All" : "전체";

        public bool IsOpen => windowMode
            ? (windowPanel != null && windowPanel.gameObject.activeSelf)
            : (overlay != null && overlay.gameObject.activeSelf);

        public RelicSetBonusData SelectedSet => selectedSet;
        public RelicKeyword SelectedKeyword => selectedKeyword;
        public RelicFilterTab ActiveTab => activeTab;
        public int ScrollRow => windowScrollRow;
        public int MaxScrollRow => Mathf.Max(0, windowTotalRows - WindowVisibleRows);

        /// <summary>레거시 씬(test2) 호환 생성자.</summary>
        public RelicStorageFilter(RectTransform pages, TMP_FontAsset font, RelicStorageFilterArt art,
            RelicManager manager, Action changed)
        {
            windowMode = false;
            this.manager = manager;
            this.font = font;
            this.art = art;
            this.changed = changed;
            var trigger = CreateRect(pages, "EffectFilter", -150, 0, 200, 58);
            BindButton(trigger, art.button, Toggle, false);
            caption = CreateLabel(CreateRect(trigger, "Label", 6, 1, 86, 32), "");
            arrow = CreateRect(trigger, "Arrow", 76, 1, 24, 16);
            AddIcon(arrow, art.arrow);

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

        /// <summary>확정 유물창 디자인용 필터 생성자.</summary>
        public RelicStorageFilter(
            Button triggerButton,
            TextMeshProUGUI triggerLabel,
            RelicWindowButtonVisual triggerVisual,
            RectTransform backdrop,
            RectTransform panel,
            RelicWindowFilterArt filterArt,
            TMP_FontAsset boldFont,
            RelicManager manager,
            Action changed)
        {
            windowMode = true;
            this.manager = manager;
            this.font = boldFont != null ? boldFont : TMP_Settings.defaultFontAsset;
            this.changed = changed;
            windowTriggerButton = triggerButton;
            windowCaption = triggerLabel;
            windowTriggerVisual = triggerVisual;
            windowBackdrop = backdrop;
            windowPanel = panel;
            windowArt = filterArt;

            windowTriggerButton.onClick.RemoveListener(Toggle);
            windowTriggerButton.onClick.AddListener(Toggle);

            Button dismissButton = windowBackdrop.GetComponent<Button>();
            if (dismissButton != null)
            {
                dismissButton.onClick.RemoveListener(Close);
                dismissButton.onClick.AddListener(Close);
            }

            windowViewport = windowPanel.Find("Viewport") as RectTransform;
            windowContent = windowViewport != null ? windowViewport.Find("Content") as RectTransform : null;
            windowScrollHint = windowPanel.Find("ScrollHint")?.gameObject;
            setTab = BindWindowTab(windowPanel.Find("SetTab"), () => SwitchTab(RelicFilterTab.Set));
            effectTab = BindWindowTab(windowPanel.Find("EffectTab"), () => SwitchTab(RelicFilterTab.Effect));

            RelicWindowScrollRelay scrollRelay = windowPanel.GetComponent<RelicWindowScrollRelay>();
            if (scrollRelay == null) scrollRelay = windowPanel.gameObject.AddComponent<RelicWindowScrollRelay>();
            scrollRelay.Bind(ScrollWindowRows);

            Close();
        }

        private static WindowFilterTab BindWindowTab(Transform tabTransform, Action onClick)
        {
            if (tabTransform == null) return null;
            WindowFilterTab tab = tabTransform.GetComponent<WindowFilterTab>();
            if (tab == null) tab = tabTransform.gameObject.AddComponent<WindowFilterTab>();
            Button btn = tabTransform.GetComponent<Button>();
            Image bg = tabTransform.GetComponent<Image>();
            TextMeshProUGUI label = tabTransform.Find("Label")?.GetComponent<TextMeshProUGUI>();
            tab.Initialize(btn, bg, label, onClick);
            return tab;
        }

        public bool Matches(RelicData relic)
        {
            if (relic == null) return false;
            if (selectedKeyword != RelicKeyword.None) return (relic.keywords & selectedKeyword) != 0;
            if (selectedSet != null) return relic.synergySetBonusData == selectedSet;
            if (selectedEffect == null) return true;
            return Contributes(relic.synergySetBonusData, selectedEffect);
        }

        public void SelectSetForTest(RelicSetBonusData set)
        {
            selectedSet = set;
            selectedKeyword = RelicKeyword.None;
            selectedEffect = null;
            if (set != null)
            {
                activeTab = RelicFilterTab.Set;
                lastTab = RelicFilterTab.Set;
            }
            Close();
            changed?.Invoke();
        }

        public void SelectKeywordForTest(RelicKeyword keyword)
        {
            selectedKeyword = keyword;
            selectedSet = null;
            selectedEffect = null;
            if (keyword != RelicKeyword.None)
            {
                activeTab = RelicFilterTab.Effect;
                lastTab = RelicFilterTab.Effect;
            }
            Close();
            changed?.Invoke();
        }

        public void SwitchTab(RelicFilterTab tab)
        {
            if (!windowMode) return;
            activeTab = tab;
            lastTab = tab;
            windowScrollRow = 0;
            if (IsOpen)
            {
                RefreshWindowTabContents(preserveScroll: false);
            }
        }

        private static bool Contributes(RelicSetBonusData set, RelicTranscendenceData effect)
        {
            return set != null && effect.requirements != null &&
                   effect.requirements.Any(item => item?.setBonusData == set);
        }

        public void UpdateCaption()
        {
            if (windowMode)
            {
                string name = selectedKeyword != RelicKeyword.None
                    ? RelicWindowTextUtility.GetKeywordButtonDisplayName(selectedKeyword)
                    : (selectedSet != null ? selectedSet.DisplayName : All);
                bool hasFilter = selectedSet != null || selectedKeyword != RelicKeyword.None;
                if (windowCaption != null)
                {
                    windowCaption.enableAutoSizing = false;
                    windowCaption.enableWordWrapping = false;
                    windowCaption.overflowMode = TextOverflowModes.Ellipsis;
                    windowCaption.fontSize = RelicWindowTextUtility.SmallFontSize;
                    windowCaption.fontStyle = FontStyles.Normal;
                    windowCaption.text = name;
                    windowCaption.color = (hasFilter || IsOpen) ? WindowSelectedTextColor : WindowCaptionTextColor;
                }
                windowTriggerVisual?.SetOpen(IsOpen);
                return;
            }

            string legacyName = selectedSet != null ? selectedSet.DisplayName :
                selectedEffect != null ? selectedEffect.DisplayName : All;
            caption.text = legacyName;
            arrow.localScale = new Vector3(1, overlay.gameObject.activeSelf ? -1 : 1, 1);
            caption.color = selectedSet == null && selectedEffect == null ? Color.white : Gold;
        }

        public void OnLanguageChanged()
        {
            UpdateCaption();
            if (windowMode && IsOpen)
            {
                RefreshWindowTabContents(preserveScroll: true);
            }
        }

        public void Close()
        {
            if (windowMode)
            {
                if (windowBackdrop != null) windowBackdrop.gameObject.SetActive(false);
                if (windowPanel != null) windowPanel.gameObject.SetActive(false);
                UpdateCaption();
                return;
            }

            overlay.gameObject.SetActive(false);
            UpdateCaption();
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            if (windowMode)
            {
                OpenWindowFilter();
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

        private void OpenWindowFilter()
        {
            if (windowBackdrop != null) windowBackdrop.gameObject.SetActive(true);
            if (windowPanel != null) windowPanel.gameObject.SetActive(true);

            // 현재 선택이 속한 탭을 연다. 전체이면 마지막에 본 탭(초기값: 세트)을 연다.
            if (selectedKeyword != RelicKeyword.None)
            {
                activeTab = RelicFilterTab.Effect;
                lastTab = RelicFilterTab.Effect;
            }
            else if (selectedSet != null)
            {
                activeTab = RelicFilterTab.Set;
                lastTab = RelicFilterTab.Set;
            }
            else
            {
                activeTab = lastTab;
            }

            RefreshWindowTabContents(preserveScroll: false);
            UpdateCaption();
        }

        private void RefreshWindowTabContents(bool preserveScroll)
        {
            setTab?.Bind(
                RelicWindowTextUtility.GetFilterTabDisplayName(false),
                windowArt?.filterTabOn,
                windowArt?.filterTabOff,
                windowArt?.filterTabHover,
                activeTab == RelicFilterTab.Set);
            effectTab?.Bind(
                RelicWindowTextUtility.GetFilterTabDisplayName(true),
                windowArt?.filterTabOn,
                windowArt?.filterTabOff,
                windowArt?.filterTabHover,
                activeTab == RelicFilterTab.Effect);

            bool isAllSelected = selectedSet == null && selectedKeyword == RelicKeyword.None;

            if (activeTab == RelicFilterTab.Effect)
            {
                RelicKeyword[] keywords = RelicWindowTextUtility.OrderedFilterKeywords;
                int totalItems = 1 + keywords.Length;
                windowTotalRows = Mathf.CeilToInt(totalItems / (float)WindowColumns);
                windowScrollRow = preserveScroll ? Mathf.Clamp(windowScrollRow, 0, MaxScrollRow) : 0;

                EnsureWindowRowCount(totalItems);
                for (int i = 0; i < windowRows.Count; i++)
                {
                    bool active = i < totalItems;
                    windowRows[i].gameObject.SetActive(active);
                    if (!active) continue;

                    RelicKeyword keyword = i == 0 ? RelicKeyword.None : keywords[i - 1];
                    string title = keyword == RelicKeyword.None
                        ? All
                        : RelicWindowTextUtility.GetKeywordDisplayName(keyword);
                    Sprite baseSprite = keyword == RelicKeyword.None
                        ? windowArt?.filterBaseAll
                        : GetKeywordIconSprite(i - 1);
                    bool selected = keyword == RelicKeyword.None ? isAllSelected : selectedKeyword == keyword;

                    PositionWindowRow(i);
                    windowRows[i].Bind(
                        title,
                        baseSprite,
                        null,
                        windowArt?.filterRowOn,
                        windowArt?.filterRowHover,
                        selected,
                        () =>
                        {
                            selectedKeyword = keyword;
                            selectedSet = null;
                            selectedEffect = null;
                            Close();
                            changed?.Invoke();
                        });
                }
            }
            else
            {
                List<RelicSetBonusData> sets = manager != null
                    ? manager.GetAvailableSetBonuses()
                        .OrderBy(set => set.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                        .ToList()
                    : new List<RelicSetBonusData>();

                int totalItems = 1 + sets.Count;
                windowTotalRows = Mathf.CeilToInt(totalItems / (float)WindowColumns);
                windowScrollRow = preserveScroll ? Mathf.Clamp(windowScrollRow, 0, MaxScrollRow) : 0;

                EnsureWindowRowCount(totalItems);
                for (int i = 0; i < windowRows.Count; i++)
                {
                    bool active = i < totalItems;
                    windowRows[i].gameObject.SetActive(active);
                    if (!active) continue;

                    RelicSetBonusData set = i == 0 ? null : sets[i - 1];
                    string title = set == null ? All : set.DisplayName;
                    Sprite baseSprite = set == null
                        ? windowArt?.filterBaseAll
                        : (set.filterBase != null ? set.filterBase : windowArt?.filterBaseAll);
                    Sprite emblem = set != null ? set.WindowEmblem : null;
                    bool selected = set == null ? isAllSelected : (selectedSet == set && selectedKeyword == RelicKeyword.None);

                    PositionWindowRow(i);
                    windowRows[i].Bind(
                        title,
                        baseSprite,
                        emblem,
                        windowArt?.filterRowOn,
                        windowArt?.filterRowHover,
                        selected,
                        () =>
                        {
                            selectedSet = set;
                            selectedKeyword = RelicKeyword.None;
                            selectedEffect = null;
                            Close();
                            changed?.Invoke();
                        });
                }
            }

            ApplyWindowScrollPosition();
        }

        private Sprite GetKeywordIconSprite(int index)
        {
            if (windowArt?.keywordIcons != null && index >= 0 && index < windowArt.keywordIcons.Length && windowArt.keywordIcons[index] != null)
            {
                return windowArt.keywordIcons[index];
            }
            return windowArt?.filterBaseAll;
        }

        private void PositionWindowRow(int index)
        {
            int col = index % WindowColumns;
            int row = index / WindowColumns;
            RectTransform rowRect = (RectTransform)windowRows[index].transform;
            rowRect.anchoredPosition = new Vector2(
                RelicWindowLayout.Dots(col * WindowColStepDots),
                -RelicWindowLayout.Dots(row * WindowRowStepDots));
        }

        private void EnsureWindowRowCount(int required)
        {
            if (windowContent == null) return;
            while (windowRows.Count < required)
            {
                windowRows.Add(CreateWindowOptionRow(windowContent, windowRows.Count));
            }
        }

        private WindowOptionRow CreateWindowOptionRow(RectTransform parent, int index)
        {
            GameObject go = new GameObject($"FilterOption_{index}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(WindowOptionRow));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(
                RelicWindowLayout.Dots(WindowCellWidthDots),
                RelicWindowLayout.Dots(WindowCellHeightDots));

            Image hit = go.GetComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            Button btn = go.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            // 줄 강조(53x16) -> 받침(14x14) -> 문양(50px) 순서로 겹친다.
            Image rowBg = CreateWindowChildImage(rt, "RowBg", 0f, 0f, WindowCellWidthDots, WindowCellHeightDots);
            Image baseImg = CreateWindowChildImage(rt, "Base",
                RelicWindowLayout.FilterBaseOffsetDots, RelicWindowLayout.FilterBaseOffsetDots,
                RelicWindowLayout.FilterBaseDots, RelicWindowLayout.FilterBaseDots);
            float emblemOffset = RelicWindowLayout.Dots(RelicWindowLayout.FilterBaseOffsetDots) + RelicWindowLayout.EmblemOffsetPx;
            Image emblemImg = CreateWindowChildImagePx(rt, "Emblem", emblemOffset, emblemOffset,
                RelicWindowLayout.EmblemSizePx, RelicWindowLayout.EmblemSizePx);

            GameObject textGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textGo.layer = go.layer;
            RectTransform textRt = textGo.GetComponent<RectTransform>();
            textRt.SetParent(rt, false);
            textRt.anchorMin = textRt.anchorMax = new Vector2(0f, 1f);
            textRt.pivot = new Vector2(0f, 0.5f);
            textRt.anchoredPosition = new Vector2(
                RelicWindowLayout.Dots(RelicWindowLayout.FilterNameXDots),
                -RelicWindowLayout.Dots(RelicWindowLayout.FilterNameCenterYDots));
            textRt.sizeDelta = new Vector2(WindowOptionLabelMaxWidth, 44f);

            TextMeshProUGUI label = textGo.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = RelicWindowTextUtility.SmallFontSize;
            label.fontStyle = FontStyles.Normal;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;

            WindowOptionRow row = go.GetComponent<WindowOptionRow>();
            row.Initialize(btn, rowBg, baseImg, emblemImg, label);
            return row;
        }

        private static Image CreateWindowChildImage(RectTransform parent, string name, float xDots, float yDots, float wDots, float hDots)
        {
            return CreateWindowChildImagePx(parent, name,
                RelicWindowLayout.Dots(xDots), RelicWindowLayout.Dots(yDots),
                RelicWindowLayout.Dots(wDots), RelicWindowLayout.Dots(hDots));
        }

        private static Image CreateWindowChildImagePx(RectTransform parent, string name, float xPx, float yPx, float wPx, float hPx)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(xPx, -yPx);
            rt.sizeDelta = new Vector2(wPx, hPx);
            Image img = go.GetComponent<Image>();
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        public void ScrollWindowRows(int delta)
        {
            int maxScroll = MaxScrollRow;
            if (maxScroll == 0) return;
            int next = Mathf.Clamp(windowScrollRow + delta, 0, maxScroll);
            if (next == windowScrollRow) return;
            windowScrollRow = next;
            ApplyWindowScrollPosition();
        }

        private void ApplyWindowScrollPosition()
        {
            if (windowContent != null)
            {
                windowContent.anchoredPosition = new Vector2(0f, RelicWindowLayout.Dots(windowScrollRow * WindowRowStepDots));
            }
            if (windowScrollHint != null)
            {
                windowScrollHint.SetActive(windowScrollRow < MaxScrollRow);
            }
        }

        private sealed class WindowFilterTab : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private Button button;
            private Image background;
            private TextMeshProUGUI label;
            private Sprite onSprite;
            private Sprite offSprite;
            private Sprite hoverSprite;
            private bool isSelected;
            private bool isHovered;
            private Action onClick;

            public void Initialize(Button btn, Image bg, TextMeshProUGUI lbl, Action click)
            {
                button = btn;
                background = bg;
                label = lbl;
                onClick = click;
                if (button != null)
                {
                    button.onClick.RemoveListener(HandleClick);
                    button.onClick.AddListener(HandleClick);
                }
            }

            private void OnDisable()
            {
                isHovered = false;
            }

            public void Bind(string title, Sprite on, Sprite off, Sprite hover, bool selected)
            {
                onSprite = on;
                offSprite = off;
                hoverSprite = hover;
                isSelected = selected;
                if (label != null)
                {
                    label.text = title;
                }
                ApplyState();
            }

            private void HandleClick() => onClick?.Invoke();

            public void OnPointerEnter(PointerEventData eventData)
            {
                isHovered = true;
                ApplyState();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                isHovered = false;
                ApplyState();
            }

            private void ApplyState()
            {
                if (background != null)
                {
                    Sprite sprite = isSelected
                        ? onSprite
                        : (isHovered && hoverSprite != null ? hoverSprite : offSprite);
                    if (sprite != null)
                    {
                        background.sprite = sprite;
                        background.type = Image.Type.Simple;
                        background.preserveAspect = true;
                        background.color = Color.white;
                    }
                }
                if (label != null)
                {
                    label.color = isSelected ? WindowSelectedTextColor : WindowCaptionTextColor;
                }
            }
        }

        private sealed class WindowOptionRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private Button button;
            private Image rowBg;
            private Image baseImg;
            private Image emblemImg;
            private TextMeshProUGUI label;
            private Sprite rowOnSprite;
            private Sprite rowHoverSprite;
            private bool isSelected;
            private bool isHovered;
            private Action onClick;

            public void Initialize(Button btn, Image rowBg, Image baseImg, Image emblemImg, TextMeshProUGUI label)
            {
                button = btn;
                this.rowBg = rowBg;
                this.baseImg = baseImg;
                this.emblemImg = emblemImg;
                this.label = label;
                button.onClick.RemoveListener(HandleClick);
                button.onClick.AddListener(HandleClick);
            }

            public void Bind(string title, Sprite baseSprite, Sprite emblem, Sprite rowOn, Sprite rowHover, bool selected, Action click)
            {
                rowOnSprite = rowOn;
                rowHoverSprite = rowHover;
                isSelected = selected;
                isHovered = false;
                onClick = click;

                baseImg.sprite = baseSprite;
                baseImg.color = Color.white;
                baseImg.enabled = baseSprite != null;

                emblemImg.sprite = emblem;
                emblemImg.color = Color.white;
                emblemImg.enabled = emblem != null;

                RelicWindowTextUtility.FitStepText(label, title, WindowOptionLabelMaxWidth, false);
                ApplyState();
            }

            private void HandleClick() => onClick?.Invoke();

            public void OnPointerEnter(PointerEventData eventData)
            {
                isHovered = true;
                ApplyState();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                isHovered = false;
                ApplyState();
            }

            private void ApplyState()
            {
                if (isSelected)
                {
                    rowBg.sprite = rowOnSprite;
                    rowBg.enabled = rowOnSprite != null;
                    label.color = WindowSelectedTextColor;
                }
                else if (isHovered)
                {
                    rowBg.sprite = rowHoverSprite;
                    rowBg.enabled = rowHoverSprite != null;
                    label.color = WindowHoverTextColor;
                }
                else
                {
                    rowBg.enabled = false;
                    label.color = WindowNormalTextColor;
                }
            }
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
