using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 6번 분해창(B안) + 가죽 툴팁 확정 디자인의 스프라이트 임포트, 번역 키 등록,
    /// GameScene 적용, 자동 검증 및 1920x1080 미리보기 렌더를 수행한다.
    /// </summary>
    public static class DismantleV2TooltipSetup
    {

        private const string WindowArtRoot = "Assets/Nytherion/Art/UI/Inventory/Window/";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RegularFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string WeaponsRoot = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const string ItemsRoot = "Assets/Nytherion/Data/ScriptableObjects/Items";
        private const string SkillsRoot = "Assets/Nytherion/Data/ScriptableObjects/Skill";

        private static readonly string[] RequiredSprites =
        {
            "Inven_Panel_Dismantle.png",
            "Inven_Slot_Empty.png",
            "Inven_Slot_Common.png",
            "Inven_Slot_Uncommon.png",
            "Inven_Slot_Rare.png",
            "Inven_Slot_Epic.png",
            "Inven_Slot_Legendary.png",
            "Inven_Slot_Hover.png",
            "Inven_Button_Prev.png",
            "Inven_Button_Prev_Hover.png",
            "Inven_Button_Prev_Off.png",
            "Inven_Button_Next.png",
            "Inven_Button_Next_Hover.png",
            "Inven_Button_Next_Off.png",
            "Inven_Dropdown.png",
            "Inven_Dropdown_Hover.png",
            "Inven_Dropdown_On.png",
            "Inven_Dropdown_List.png",
            "Inven_Dropdown_Row.png",
            "Inven_Button_Bulk.png",
            "Inven_Button_Bulk_Hover.png",
            "Inven_Button_Bulk_Off.png",
            "Inven_Button_ResetIcon.png",
            "Inven_Button_ResetIcon_Hover.png",
            "Inven_Button_ResetIcon_Off.png",
            "Inven_Button_SalvageWide.png",
            "Inven_Button_SalvageWide_Hover.png",
            "Inven_Button_SalvageWide_Off.png",
            "Inven_Tooltip.png",
        };

        [MenuItem("Tools/Nytherion/Inventory/분해창(B안) + 가죽 툴팁 적용 및 검증")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            if (openScene.IsValid() && openScene.isLoaded && openScene.isDirty)
            {
                Debug.LogError("[DismantleV2TooltipSetup] GameScene에 저장되지 않은 변경이 있어 중단했습니다.");
                return;
            }

            Dictionary<string, Sprite> sprites = ConfigureAndLoadSprites();
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            if (boldFont == null || regularFont == null)
                throw new InvalidOperationException("Galmuri11 폰트 에셋을 찾을 수 없습니다.");

            UpdateLocalizationTables();

            // GameScene에 분해창(B안), 가죽 툴팁, 키 안내 간격 갱신을 함께 적용하고 저장한다.
            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                TooltipPanel tooltip = FindTooltipPanel(scene);
                if (refs == null || refs.DismantlePanel == null || tooltip == null)
                    throw new InvalidOperationException("GameSceneUIRefs, DismantlePanel 또는 TooltipPanel을 찾을 수 없습니다.");

                ConfigureDismantlePanel(refs, sprites, boldFont, regularFont);
                ConfigureLeatherTooltip(tooltip, sprites, boldFont, regularFont);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장 실패");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            // 키 안내 HUD(-135/-45/45/135, 342x81)도 프리팹과 GameScene에 반영한다.
            KeyGuideHUDSetup.Apply();
        }

        private static Dictionary<string, Sprite> ConfigureAndLoadSprites()
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            var toReimport = new List<string>();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string fileName in RequiredSprites)
                {
                    string assetPath = WindowArtRoot + fileName;
                    if (!File.Exists(assetPath))
                        throw new FileNotFoundException("필수 스프라이트 누락", assetPath);

                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (importer == null) continue;

                    bool isTooltip = string.Equals(fileName, "Inven_Tooltip.png", StringComparison.OrdinalIgnoreCase);
                    Vector4 targetBorder = isTooltip ? Vector4.one * InventoryWindowLayout.TooltipBorderDots : Vector4.zero;

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);

                    bool dirty = importer.textureType != TextureImporterType.Sprite ||
                                 importer.spriteImportMode != SpriteImportMode.Single ||
                                 !Mathf.Approximately(importer.spritePixelsPerUnit, 100f) ||
                                 importer.filterMode != FilterMode.Point ||
                                 importer.textureCompression != TextureImporterCompression.Uncompressed ||
                                 importer.mipmapEnabled ||
                                 !importer.alphaIsTransparency ||
                                 importer.wrapMode != TextureWrapMode.Clamp ||
                                 settings.spriteMeshType != SpriteMeshType.FullRect ||
                                 importer.spriteBorder != targetBorder;

                    if (dirty)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.spritePixelsPerUnit = 100f;
                        importer.filterMode = FilterMode.Point;
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        importer.mipmapEnabled = false;
                        importer.alphaIsTransparency = true;
                        importer.wrapMode = TextureWrapMode.Clamp;
                        importer.spriteBorder = targetBorder;
                        importer.ReadTextureSettings(settings);
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        settings.spriteBorder = targetBorder;
                        importer.SetTextureSettings(settings);
                        toReimport.Add(assetPath);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            foreach (string path in toReimport)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            foreach (string fileName in RequiredSprites)
            {
                string assetPath = WindowArtRoot + fileName;
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp == null) throw new InvalidOperationException("스프라이트 로드 실패: " + assetPath);
                dict[Path.GetFileNameWithoutExtension(fileName)] = sp;
            }

            return dict;
        }

        private static void UpdateLocalizationTables()
        {
            SetLoc("ui.dismantle.empty_hint", "분해할 장비를 끌어다 놓거나\n오른쪽 클릭하세요", "Drag or right-click\nequipment to dismantle.");
            SetLoc("ui.dismantle.action", "분해", "Dismantle");
            SetLoc("ui.dismantle.bulk_stage", "일괄 등록", "Bulk Add");
            SetLoc("ui.dismantle.rarity.common", "일반 이하", "Up to Common");
            SetLoc("ui.dismantle.rarity.uncommon", "고급 이하", "Up to Uncommon");
            SetLoc("ui.dismantle.rarity.rare", "희귀 이하", "Up to Rare");
            SetLoc("ui.dismantle.rarity.epic", "영웅 이하", "Up to Epic");
            SetLoc("ui.dismantle.rarity.legendary", "전설 이하", "Up to Legendary");

            // StatType 번역 키 (한국어/영어)
            SetLoc("ui.stat.maxHealth", "최대 체력", "Max Health");
            SetLoc("ui.stat.defense", "방어력", "Defense");
            SetLoc("ui.stat.moveSpeed", "이동 속도", "Move Speed");
            SetLoc("ui.stat.rangedDamage", "공격력", "Attack");
            SetLoc("ui.stat.rangedSpeed", "공격 속도", "Attack Speed");
            SetLoc("ui.stat.dashSpeed", "대시 속도", "Dash Speed");
            SetLoc("ui.stat.dashDuration", "대시 지속시간", "Dash Duration");
            SetLoc("ui.stat.dashCooldown", "대시 쿨타임", "Dash Cooldown");
            SetLoc("ui.stat.extraProjectiles", "추가 투사체 수", "Extra Projectiles");
            SetLoc("ui.stat.lifesteal", "생명력 흡수", "Lifesteal");
            SetLoc("ui.stat.chargeTimeReduction", "충전 시간 감소", "Charge Reduction");
            SetLoc("ui.stat.critChance", "치명타 확률", "Critical Chance");
            SetLoc("ui.stat.critDamageMultiplier", "치명타 피해량", "Critical Damage");
            SetLoc("ui.stat.all", "모든 능력치", "All Stats");
            SetLoc("ui.stat.projectileSizeMultiplier", "효과 범위 증가", "Area of Effect");
            SetLoc("ui.stat.maxMana", "최대 마나", "Max Mana");
            SetLoc("ui.stat.manaRegenPerSecond", "초당 마나 회복", "Mana Regen / sec");
            SetLoc("ui.stat.skillDamageMultiplier", "스킬 피해", "Skill Damage");
            SetLoc("ui.stat.skillCooldownMultiplier", "스킬 쿨타임", "Skill Cooldown");

            SetLoc("ui.tooltip.damage", "피해", "Damage");
            SetLoc("ui.tooltip.cooldown", "쿨타임", "Cooldown");
            SetLoc("ui.tooltip.range", "사거리", "Range");
            SetLoc("ui.tooltip.seconds", "{0:0.##}초", "{0:0.##}s");
            SetLoc("ui.tooltip.skill_level", "Lv.{0} ({1}/{2})", "Lv.{0} ({1}/{2})");
            SetLoc("ui.tooltip.inverted", "반전됨!", "Inverted!");
        }

        private static void SetLoc(string key, string korean, string english)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.UI);
            if (collection == null) return;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                bool isEnglish = table.LocaleIdentifier.Code != null &&
                                 table.LocaleIdentifier.Code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                string value = isEnglish ? english : korean;
                StringTableEntry entry = table.GetEntry(key);
                if (entry == null)
                {
                    table.AddEntry(key, value);
                    EditorUtility.SetDirty(table);
                    AssetDatabase.SaveAssetIfDirty(table);
                }
                else if (entry.Value != value)
                {
                    entry.Value = value;
                    EditorUtility.SetDirty(table);
                    AssetDatabase.SaveAssetIfDirty(table);
                }
            }

            if (collection.SharedData != null && EditorUtility.IsDirty(collection.SharedData))
                AssetDatabase.SaveAssetIfDirty(collection.SharedData);
        }

        private static void ConfigureDismantlePanel(
            GameSceneUIRefs refs,
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            InventoryDismantlePanel panel = refs.DismantlePanel;
            RectTransform panelRt = (RectTransform)panel.transform;
            int uiLayer = panel.gameObject.layer;

            // 기존 자식 전부 정리 (옛 Header, 붉은 배경, Scroll, ExpectedGold, DismantlePages 등 제거)
            for (int i = panelRt.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(panelRt.GetChild(i).gameObject);
            }

            // 패널 자체를 왼쪽 절반(0..192 도트 = 960x1080)에 배율 1로 배치해
            // 자식 좌표를 화면 왼쪽 위 도트 그대로 쓰면서 오른쪽 보관함 입력을 가리지 않게 한다.
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(InventoryWindowLayout.Dots(192f), InventoryWindowLayout.ReferenceHeightPx);
            panelRt.localScale = Vector3.one;
            panelRt.localRotation = Quaternion.identity;

            // 옛 붉은 판 제거 -> 투명 드롭/휠 영역으로 유지
            Image panelImg = panel.GetComponent<Image>();
            if (panelImg == null) panelImg = panel.gameObject.AddComponent<Image>();
            panelImg.sprite = null;
            panelImg.color = new Color(1f, 1f, 1f, 0f);
            panelImg.raycastTarget = true;

            // 1) 분해 칸 5x3 그리드 (51, 69 도트, 24x24, 간격 3도트)
            float cellPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StorageSlotSizeDots); // 120
            float gapPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StorageSlotStepDots - InventoryWindowLayout.StorageSlotSizeDots); // 15
            float hoverPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StorageSlotHoverSizeDots); // 130
            float gridW = InventoryWindowLayout.DismantleColumns * InventoryWindowLayout.StorageSlotSizeDots +
                          (InventoryWindowLayout.DismantleColumns - 1) * (InventoryWindowLayout.StorageSlotStepDots - InventoryWindowLayout.StorageSlotSizeDots);
            float gridH = InventoryWindowLayout.DismantleRows * InventoryWindowLayout.StorageSlotSizeDots +
                          (InventoryWindowLayout.DismantleRows - 1) * (InventoryWindowLayout.StorageSlotStepDots - InventoryWindowLayout.StorageSlotSizeDots);

            RectTransform slotGrid = CreateTopLeftRectDots(panelRt, "DismantleSlotGrid", uiLayer,
                InventoryWindowLayout.DismantleGridOriginDots.x, InventoryWindowLayout.DismantleGridOriginDots.y,
                gridW, gridH);
            GridLayoutGroup grid = slotGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cellPx, cellPx);
            grid.spacing = new Vector2(gapPx, gapPx);
            grid.padding = new RectOffset(0, 0, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = InventoryWindowLayout.DismantleColumns;

            // 분해 슬롯 템플릿 (보관함 새 칸과 동일한 구조·스프라이트·배율 규칙)
            DismantleSlotUI slotTemplate = CreateDismantleSlotTemplate(panelRt, sprites, boldFont, cellPx, hoverPx, uiLayer);

            // 2) 빈 안내 문구 (중심 117, 104 / 113 -> 중앙 117, 108.5 도트, Galmuri11 SDF 24px #b0977f)
            RectTransform emptyHintRt = CreateTopLeftRectDots(panelRt, "EmptyHint", uiLayer, 51f, 96f, 132f, 25f);
            TextMeshProUGUI emptyHintTmp = emptyHintRt.gameObject.AddComponent<TextMeshProUGUI>();
            emptyHintTmp.font = regularFont;
            emptyHintTmp.fontSize = InventoryWindowLayout.SmallFontSize;
            emptyHintTmp.fontStyle = FontStyles.Normal;
            emptyHintTmp.color = InventoryWindowLayout.SecondaryTextColor;
            emptyHintTmp.alignment = TextAlignmentOptions.Center;
            emptyHintTmp.enableAutoSizing = false;
            emptyHintTmp.enableWordWrapping = false;
            emptyHintTmp.overflowMode = TextOverflowModes.Overflow;
            emptyHintTmp.lineSpacing = 21f; // 두 줄 중심 간격 약 9도트(45px)
            emptyHintTmp.raycastTarget = false;
            emptyHintTmp.text = "분해할 장비를 끌어다 놓거나\n오른쪽 클릭하세요";

            // 3) 일괄 등록 버튼 (125, 46 도트, 59x15)
            Button bulkBtn = CreateSpriteSwapButton(
                panelRt, "BulkStageButton",
                InventoryWindowLayout.DismantleBulkPosDots, InventoryWindowLayout.DismantleBulkSizeDots,
                sprites["Inven_Button_Bulk"], sprites["Inven_Button_Bulk_Hover"], sprites["Inven_Button_Bulk_Off"]);
            TextMeshProUGUI bulkLabel = CreateLabel(
                (RectTransform)bulkBtn.transform, "Label", boldFont, InventoryWindowLayout.SmallFontSize,
                InventoryWindowLayout.PrimaryTextColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleBulkLabelCenterDots.x - InventoryWindowLayout.DismantleBulkPosDots.x),
                    -InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleBulkLabelCenterDots.y - InventoryWindowLayout.DismantleBulkPosDots.y)),
                new Vector2(InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleBulkSizeDots.x - 4f), 36f),
                new Vector2(0.5f, 0.5f),
                "일괄 등록");

            // 4) 하단 줄: 이전 / 쪽 / 다음 / 초기화 / 분해
            Button prevBtn = CreateSpriteSwapButton(
                panelRt, "PreviousPageButton",
                InventoryWindowLayout.DismantlePrevPosDots, InventoryWindowLayout.ActionButtonSizeDots,
                sprites["Inven_Button_Prev"], sprites["Inven_Button_Prev_Hover"], sprites["Inven_Button_Prev_Off"]);

            TextMeshProUGUI pageTmp = CreateLabel(
                panelRt, "PageText", boldFont, InventoryWindowLayout.LargeFontSize,
                InventoryWindowLayout.PrimaryTextColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.DismantlePageCenterDots.x),
                    -InventoryWindowLayout.Dots(InventoryWindowLayout.DismantlePageCenterDots.y)),
                new Vector2(140f, 44f),
                new Vector2(0.5f, 0.5f),
                "1 / 1");

            Button nextBtn = CreateSpriteSwapButton(
                panelRt, "NextPageButton",
                InventoryWindowLayout.DismantleNextPosDots, InventoryWindowLayout.ActionButtonSizeDots,
                sprites["Inven_Button_Next"], sprites["Inven_Button_Next_Hover"], sprites["Inven_Button_Next_Off"]);

            Button resetBtn = CreateSpriteSwapButton(
                panelRt, "ResetButton",
                InventoryWindowLayout.DismantleResetPosDots, InventoryWindowLayout.ActionButtonSizeDots,
                sprites["Inven_Button_ResetIcon"], sprites["Inven_Button_ResetIcon_Hover"], sprites["Inven_Button_ResetIcon_Off"]);

            Button salvageBtn = CreateSpriteSwapButton(
                panelRt, "DismantleButton",
                InventoryWindowLayout.DismantleSalvagePosDots, InventoryWindowLayout.DismantleSalvageSizeDots,
                sprites["Inven_Button_SalvageWide"], sprites["Inven_Button_SalvageWide_Hover"], sprites["Inven_Button_SalvageWide_Off"]);

            float salvageInnerW = InventoryWindowLayout.Dots(43f); // 179 - 136 = 43도트 = 215px
            float salvageCenterY = -InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleBottomCenterYDots - InventoryWindowLayout.DismantleSalvagePosDots.y);
            TextMeshProUGUI salvageLabel = CreateLabel(
                (RectTransform)salvageBtn.transform, "Label", boldFont, InventoryWindowLayout.SmallFontSize,
                InventoryWindowLayout.DisabledButtonTextColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleSalvageCenterXDots - InventoryWindowLayout.DismantleSalvagePosDots.x),
                    salvageCenterY),
                new Vector2(salvageInnerW, 36f),
                new Vector2(0.5f, 0.5f),
                "분해");

            TextMeshProUGUI expectedGoldTmp = CreateLabel(
                (RectTransform)salvageBtn.transform, "ExpectedGold", boldFont, InventoryWindowLayout.SmallFontSize,
                InventoryWindowLayout.GoldTextColor, TextAlignmentOptions.Right,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleSalvageGoldRightDots - InventoryWindowLayout.DismantleSalvagePosDots.x),
                    salvageCenterY),
                new Vector2(salvageInnerW, 36f),
                new Vector2(1f, 0.5f),
                "0 G");
            expectedGoldTmp.gameObject.SetActive(false);

            // 5) 등급 선택 드롭다운 (50, 46 도트, 72x15) - 마지막 자식으로 두어 펼친 목록이 슬롯 위로 렌더링되게 한다.
            TMP_Dropdown dropdown = CreateRarityDropdown(panelRt, sprites, boldFont, uiLayer);

            // 6) InventoryDismantlePanel 직렬화 필드 연결
            var so = new SerializedObject(panel);
            so.FindProperty("slotParent").objectReferenceValue = slotGrid;
            so.FindProperty("slotTemplate").objectReferenceValue = slotTemplate;
            so.FindProperty("dismantleButton").objectReferenceValue = salvageBtn;
            so.FindProperty("resetButton").objectReferenceValue = resetBtn;
            so.FindProperty("maxRarityDropdown").objectReferenceValue = dropdown;
            so.FindProperty("bulkStageButton").objectReferenceValue = bulkBtn;
            so.FindProperty("expectedGoldText").objectReferenceValue = expectedGoldTmp;
            so.FindProperty("emptyHint").objectReferenceValue = emptyHintRt.gameObject;
            so.FindProperty("previousPageButton").objectReferenceValue = prevBtn;
            so.FindProperty("nextPageButton").objectReferenceValue = nextBtn;
            so.FindProperty("pageText").objectReferenceValue = pageTmp;
            so.FindProperty("slotsPerPage").intValue = InventoryWindowLayout.DismantleSlotsPerPage;
            so.FindProperty("useWindowDismantleLayout").boolValue = true;
            so.FindProperty("dismantleActionLabel").objectReferenceValue = salvageLabel;
            so.ApplyModifiedPropertiesWithoutUndo();

            panel.gameObject.SetActive(false);
        }

        private static DismantleSlotUI CreateDismantleSlotTemplate(
            Transform parent,
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            float cellPx,
            float hoverPx,
            int uiLayer)
        {
            GameObject root = new GameObject("DismantleSlotTemplate",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(DismantleSlotUI));
            root.layer = uiLayer;
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.SetParent(parent, false);
            rootRt.anchorMin = rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.sizeDelta = new Vector2(cellPx, cellPx);
            rootRt.localScale = Vector3.one;

            Image bg = root.GetComponent<Image>();
            bg.sprite = sprites["Inven_Slot_Empty"];
            bg.type = Image.Type.Simple;
            bg.preserveAspect = true;
            bg.color = Color.white;
            bg.raycastTarget = true;

            GameObject hoverGo = new GameObject("SlotHover", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            hoverGo.layer = uiLayer;
            RectTransform hoverRt = hoverGo.GetComponent<RectTransform>();
            hoverRt.SetParent(rootRt, false);
            hoverRt.anchorMin = hoverRt.anchorMax = new Vector2(0.5f, 0.5f);
            hoverRt.pivot = new Vector2(0.5f, 0.5f);
            hoverRt.anchoredPosition = Vector2.zero;
            hoverRt.sizeDelta = new Vector2(hoverPx, hoverPx);
            hoverRt.localScale = Vector3.one;
            Image hoverImg = hoverGo.GetComponent<Image>();
            hoverImg.sprite = sprites["Inven_Slot_Hover"];
            hoverImg.type = Image.Type.Simple;
            hoverImg.preserveAspect = true;
            hoverImg.color = Color.white;
            hoverImg.raycastTarget = false;
            hoverImg.enabled = false;

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.layer = uiLayer;
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.SetParent(rootRt, false);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = Vector2.zero;
            iconRt.sizeDelta = new Vector2(cellPx, cellPx);
            iconRt.localScale = Vector3.one;
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.type = Image.Type.Simple;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
            iconImg.raycastTarget = false;
            iconImg.enabled = false;

            DismantleSlotUI slotUI = root.GetComponent<DismantleSlotUI>();
            var so = new SerializedObject(slotUI);
            so.FindProperty("iconImage").objectReferenceValue = iconImg;
            so.FindProperty("countText").objectReferenceValue = null;
            so.FindProperty("slotBackgroundImage").objectReferenceValue = bg;
            so.FindProperty("defaultSlotSprite").objectReferenceValue = sprites["Inven_Slot_Empty"];
            so.FindProperty("commonSlotSprite").objectReferenceValue = sprites["Inven_Slot_Common"];
            so.FindProperty("uncommonSlotSprite").objectReferenceValue = sprites["Inven_Slot_Uncommon"];
            so.FindProperty("rareSlotSprite").objectReferenceValue = sprites["Inven_Slot_Rare"];
            so.FindProperty("epicSlotSprite").objectReferenceValue = sprites["Inven_Slot_Epic"];
            so.FindProperty("legendarySlotSprite").objectReferenceValue = sprites["Inven_Slot_Legendary"];
            so.FindProperty("useFixedWindowLayout").boolValue = true;
            so.FindProperty("hoverHighlightImage").objectReferenceValue = hoverImg;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            return slotUI;
        }

        private static TMP_Dropdown CreateRarityDropdown(
            RectTransform parent,
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            int uiLayer)
        {
            GameObject go = new GameObject("MaxRarityDropdown",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(TMP_Dropdown), typeof(DismantleRarityDropdownVisual));
            go.layer = uiLayer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetTopLeftDots(rt,
                InventoryWindowLayout.DismantleDropdownPosDots.x, InventoryWindowLayout.DismantleDropdownPosDots.y,
                InventoryWindowLayout.DismantleDropdownSizeDots.x, InventoryWindowLayout.DismantleDropdownSizeDots.y);

            Image bg = go.GetComponent<Image>();
            bg.sprite = sprites["Inven_Dropdown"];
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.color = Color.white;
            bg.raycastTarget = true;

            // 캡션 글자: 중심 (80, 53.5) 도트 -> 상대 (30, 7.5) 도트 = (150, -37.5) px
            TextMeshProUGUI captionTmp = CreateLabel(
                rt, "Label", boldFont, InventoryWindowLayout.SmallFontSize,
                InventoryWindowLayout.PrimaryTextColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownLabelCenterDots.x - InventoryWindowLayout.DismantleDropdownPosDots.x),
                    -InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownLabelCenterDots.y - InventoryWindowLayout.DismantleDropdownPosDots.y)),
                new Vector2(InventoryWindowLayout.Dots(56f), 36f),
                new Vector2(0.5f, 0.5f),
                "희귀 이하");

            // 펼친 목록 Template: (50, 61) 도트, 72x69 도트 -> 드롭다운 기준 (0, -75) px, (360, 345) px
            GameObject templateGo = new GameObject("Template",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ScrollRect));
            templateGo.layer = uiLayer;
            RectTransform templateRt = templateGo.GetComponent<RectTransform>();
            templateRt.SetParent(rt, false);
            templateRt.anchorMin = templateRt.anchorMax = new Vector2(0f, 1f);
            templateRt.pivot = new Vector2(0f, 1f);
            templateRt.anchoredPosition = new Vector2(0f, -InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownSizeDots.y));
            templateRt.sizeDelta = new Vector2(
                InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownListSizeDots.x),
                InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownListSizeDots.y));
            templateRt.localScale = Vector3.one;

            Image listBg = templateGo.GetComponent<Image>();
            listBg.sprite = sprites["Inven_Dropdown_List"];
            listBg.type = Image.Type.Simple;
            listBg.color = Color.white;
            listBg.raycastTarget = true;

            // Viewport: 안쪽 3도트 x, 위 2도트 y, 폭 66도트, 높이 65도트 (5줄 * 13도트)
            GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.layer = uiLayer;
            RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.SetParent(templateRt, false);
            viewportRt.anchorMin = viewportRt.anchorMax = new Vector2(0f, 1f);
            viewportRt.pivot = new Vector2(0f, 1f);
            viewportRt.anchoredPosition = new Vector2(
                InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownRowXOffsetDots),
                -InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownRowStartYOffsetDots));
            viewportRt.sizeDelta = new Vector2(
                InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownRowWidthDots),
                InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownRowHeightDots * 5f));
            viewportRt.localScale = Vector3.one;

            // Content
            GameObject contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.layer = uiLayer;
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.SetParent(viewportRt, false);
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownRowHeightDots));
            contentRt.localScale = Vector3.one;

            // Item (66x13 도트 = 330x65 px)
            GameObject itemGo = new GameObject("Item", typeof(RectTransform), typeof(Toggle));
            itemGo.layer = uiLayer;
            RectTransform itemRt = itemGo.GetComponent<RectTransform>();
            itemRt.SetParent(contentRt, false);
            itemRt.anchorMin = new Vector2(0f, 0.5f);
            itemRt.anchorMax = new Vector2(1f, 0.5f);
            itemRt.pivot = new Vector2(0.5f, 0.5f);
            itemRt.anchoredPosition = Vector2.zero;
            itemRt.sizeDelta = new Vector2(0f, InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownRowHeightDots));
            itemRt.localScale = Vector3.one;

            // Item Hitbox (투명 레이캐스트)
            GameObject itemHitGo = new GameObject("Item Hitbox", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            itemHitGo.layer = uiLayer;
            RectTransform itemHitRt = itemHitGo.GetComponent<RectTransform>();
            itemHitRt.SetParent(itemRt, false);
            SetStretch(itemHitRt);
            Image itemHitImg = itemHitGo.GetComponent<Image>();
            itemHitImg.color = new Color(1f, 1f, 1f, 0f);
            itemHitImg.raycastTarget = true;

            // Item Background (Inven_Dropdown_Row, 66x13 도트)
            GameObject itemBgGo = new GameObject("Item Background", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            itemBgGo.layer = uiLayer;
            RectTransform itemBgRt = itemBgGo.GetComponent<RectTransform>();
            itemBgRt.SetParent(itemRt, false);
            SetStretch(itemBgRt);
            Image itemBgImg = itemBgGo.GetComponent<Image>();
            itemBgImg.sprite = sprites["Inven_Dropdown_Row"];
            itemBgImg.type = Image.Type.Simple;
            itemBgImg.color = Color.white;
            itemBgImg.raycastTarget = false;
            itemBgImg.enabled = false;

            // Item Label (줄 중심 86, 69.5 + 13i = Item 중앙)
            GameObject itemLabelGo = new GameObject("Item Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            itemLabelGo.layer = uiLayer;
            RectTransform itemLabelRt = itemLabelGo.GetComponent<RectTransform>();
            itemLabelRt.SetParent(itemRt, false);
            SetStretch(itemLabelRt);
            TextMeshProUGUI itemLabelTmp = itemLabelGo.GetComponent<TextMeshProUGUI>();
            itemLabelTmp.font = boldFont;
            itemLabelTmp.fontSize = InventoryWindowLayout.SmallFontSize;
            itemLabelTmp.fontStyle = FontStyles.Normal;
            itemLabelTmp.color = InventoryWindowLayout.PrimaryTextColor;
            itemLabelTmp.alignment = TextAlignmentOptions.Center;
            itemLabelTmp.enableAutoSizing = false;
            itemLabelTmp.enableWordWrapping = false;
            itemLabelTmp.overflowMode = TextOverflowModes.Overflow;
            itemLabelTmp.raycastTarget = false;

            Toggle toggle = itemGo.GetComponent<Toggle>();
            toggle.targetGraphic = itemHitImg;
            toggle.graphic = itemBgImg;
            toggle.transition = Selectable.Transition.None;
            toggle.isOn = false;

            ScrollRect scrollRect = templateGo.GetComponent<ScrollRect>();
            scrollRect.content = contentRt;
            scrollRect.viewport = viewportRt;
            scrollRect.horizontal = false;
            scrollRect.vertical = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            templateGo.SetActive(false);

            TMP_Dropdown dropdown = go.GetComponent<TMP_Dropdown>();
            dropdown.targetGraphic = bg;
            dropdown.transition = Selectable.Transition.SpriteSwap;
            dropdown.spriteState = new SpriteState
            {
                highlightedSprite = sprites["Inven_Dropdown_Hover"],
                pressedSprite = sprites["Inven_Dropdown_On"],
                selectedSprite = sprites["Inven_Dropdown"],
                disabledSprite = sprites["Inven_Dropdown"]
            };
            dropdown.template = templateRt;
            dropdown.captionText = captionTmp;
            dropdown.itemText = itemLabelTmp;
            dropdown.ClearOptions();
            dropdown.AddOptions(new List<string> { "일반 이하", "고급 이하", "희귀 이하", "영웅 이하", "전설 이하" });
            dropdown.SetValueWithoutNotify(2); // 기본값: 희귀 이하
            dropdown.RefreshShownValue();

            DismantleRarityDropdownVisual visual = go.GetComponent<DismantleRarityDropdownVisual>();
            visual.Configure(dropdown, bg, sprites["Inven_Dropdown"], sprites["Inven_Dropdown_Hover"],
                sprites["Inven_Dropdown_On"], sprites["Inven_Dropdown_Row"]);

            return dropdown;
        }

        private static void ConfigureLeatherTooltip(
            TooltipPanel tooltip,
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            GameObject panelGo = tooltip.PanelObject;
            if (panelGo == null)
            {
                Transform found = tooltip.transform.Find("Panel");
                if (found != null) panelGo = found.gameObject;
            }
            if (panelGo == null) throw new InvalidOperationException("TooltipPanel의 Panel 오브젝트를 찾을 수 없습니다.");

            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            int uiLayer = panelGo.layer;

            // 기존 레이아웃 컴포넌트(VerticalLayoutGroup, ContentSizeFitter 등)가 있으면 제거해 정확한 도트 좌표 유지
            foreach (var vlg in panelGo.GetComponents<LayoutGroup>()) Object.DestroyImmediate(vlg);
            foreach (var csf in panelGo.GetComponents<ContentSizeFitter>()) Object.DestroyImmediate(csf);

            // 기존 자식 정리
            for (int i = panelRt.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(panelRt.GetChild(i).gameObject);
            }

            // 9조각 가죽 배경 (60x60, 테두리 24도트씩, 5배 표시 -> pixelsPerUnitMultiplier = 0.2f)
            Image panelBg = panelGo.GetComponent<Image>();
            if (panelBg == null) panelBg = panelGo.AddComponent<Image>();
            panelBg.sprite = sprites["Inven_Tooltip"];
            panelBg.type = Image.Type.Sliced;
            panelBg.fillCenter = true;
            panelBg.pixelsPerUnitMultiplier = 1f / InventoryWindowLayout.DotToPx; // 0.2f -> 24도트 * 5 = 120px 테두리
            panelBg.color = Color.white;
            panelBg.raycastTarget = false;

            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 1f);
            panelRt.sizeDelta = new Vector2(InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipWidthDots), InventoryWindowLayout.Dots(60f));
            panelRt.localScale = Vector3.one;

            // 1) 등급 칸 (14, 14 도트, 24x24 도트 = 120x120px)
            RectTransform slotBgRt = CreateTopLeftRectDots(panelRt, "ItemImageBackground", uiLayer,
                InventoryWindowLayout.TooltipSlotPosDots, InventoryWindowLayout.TooltipSlotPosDots,
                InventoryWindowLayout.TooltipSlotSizeDots, InventoryWindowLayout.TooltipSlotSizeDots);
            Image slotBgImg = slotBgRt.gameObject.AddComponent<Image>();
            slotBgImg.sprite = sprites["Inven_Slot_Common"];
            slotBgImg.type = Image.Type.Simple;
            slotBgImg.preserveAspect = true;
            slotBgImg.color = Color.white;
            slotBgImg.raycastTarget = false;

            // 아이콘 (등급 칸 중앙 = 26, 26 도트)
            GameObject iconGo = new GameObject("ItemImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.layer = uiLayer;
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.SetParent(slotBgRt, false);
            iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = Vector2.zero;
            iconRt.sizeDelta = new Vector2(InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipSlotSizeDots), InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipSlotSizeDots));
            iconRt.localScale = Vector3.one;
            Image iconImg = iconGo.GetComponent<Image>();
            iconImg.type = Image.Type.Simple;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
            iconImg.raycastTarget = false;

            float textLeftPx = InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipTextLeftDots); // 215
            float textWidthPx = InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipWidthDots - InventoryWindowLayout.TooltipTextLeftDots - InventoryWindowLayout.TooltipPaddingXDots); // 275

            // 2) 이름 (왼쪽 43, 중심 21 도트, 36px Bold #fff1da)
            TextMeshProUGUI nameTmp = CreateLabel(
                panelRt, "NameText", boldFont, InventoryWindowLayout.LargeFontSize,
                InventoryWindowLayout.PrimaryTextColor, TextAlignmentOptions.Left,
                new Vector2(textLeftPx, -InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipNameCenterYDots)),
                new Vector2(textWidthPx, 44f),
                new Vector2(0f, 0.5f),
                string.Empty);

            // 3) 등급 (왼쪽 43, 중심 32 도트, 24px Bold 등급 색)
            TextMeshProUGUI rarityTmp = CreateLabel(
                panelRt, "RarityText", boldFont, InventoryWindowLayout.SmallFontSize,
                InventoryWindowLayout.RarityCommonColor, TextAlignmentOptions.Left,
                new Vector2(textLeftPx, -InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipRarityCenterYDots)),
                new Vector2(textWidthPx, 34f),
                new Vector2(0f, 0.5f),
                string.Empty);

            // 4) 동적 본문 루트 (구분선, 능력치 줄)
            RectTransform bodyRoot = CreateStretchRect(panelRt, "LeatherBodyRoot", uiLayer);

            // 5) 설명 텍스트 (24px Regular #e2cdb2)
            GameObject descGo = new GameObject("DescriptionText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            descGo.layer = uiLayer;
            RectTransform descRt = descGo.GetComponent<RectTransform>();
            descRt.SetParent(panelRt, false);
            descRt.anchorMin = descRt.anchorMax = new Vector2(0f, 1f);
            descRt.pivot = new Vector2(0f, 1f);
            descRt.anchoredPosition = new Vector2(InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipPaddingXDots), -InventoryWindowLayout.Dots(46f));
            descRt.sizeDelta = new Vector2(InventoryWindowLayout.Dots(InventoryWindowLayout.TooltipWidthDots - InventoryWindowLayout.TooltipPaddingXDots * 2f), 100f);
            descRt.localScale = Vector3.one;
            TextMeshProUGUI descTmp = descGo.GetComponent<TextMeshProUGUI>();
            descTmp.font = regularFont;
            descTmp.fontSize = InventoryWindowLayout.SmallFontSize;
            descTmp.fontStyle = FontStyles.Normal;
            descTmp.color = InventoryWindowLayout.TooltipDescriptionColor;
            descTmp.alignment = TextAlignmentOptions.TopLeft;
            descTmp.enableAutoSizing = false;
            descTmp.enableWordWrapping = true;
            descTmp.overflowMode = TextOverflowModes.Overflow;
            descTmp.raycastTarget = false;
            descTmp.text = string.Empty;

            // TooltipPanel 직렬화 필드 연결
            var so = new SerializedObject(tooltip);
            so.FindProperty("panel").objectReferenceValue = panelGo;
            so.FindProperty("nameText").objectReferenceValue = nameTmp;
            so.FindProperty("descriptionText").objectReferenceValue = descTmp;
            so.FindProperty("itemImage").objectReferenceValue = iconImg;
            so.FindProperty("itemImageBackground").objectReferenceValue = slotBgImg;
            so.FindProperty("useLeatherLayout").boolValue = true;
            so.FindProperty("panelBackgroundImage").objectReferenceValue = panelBg;
            so.FindProperty("rarityText").objectReferenceValue = rarityTmp;
            so.FindProperty("leatherBoldFont").objectReferenceValue = boldFont;
            so.FindProperty("leatherRegularFont").objectReferenceValue = regularFont;
            so.FindProperty("leatherEmptySlotSprite").objectReferenceValue = sprites["Inven_Slot_Empty"];
            so.FindProperty("leatherCommonSlotSprite").objectReferenceValue = sprites["Inven_Slot_Common"];
            so.FindProperty("leatherUncommonSlotSprite").objectReferenceValue = sprites["Inven_Slot_Uncommon"];
            so.FindProperty("leatherRareSlotSprite").objectReferenceValue = sprites["Inven_Slot_Rare"];
            so.FindProperty("leatherEpicSlotSprite").objectReferenceValue = sprites["Inven_Slot_Epic"];
            so.FindProperty("leatherLegendarySlotSprite").objectReferenceValue = sprites["Inven_Slot_Legendary"];
            so.FindProperty("leatherBodyRoot").objectReferenceValue = bodyRoot;
            so.ApplyModifiedPropertiesWithoutUndo();

            panelGo.SetActive(false);
        }

        private static GameSceneUIRefs FindUIRefs(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true)).FirstOrDefault();

        private static TooltipPanel FindTooltipPanel(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TooltipPanel>(true)).FirstOrDefault();

        private static RectTransform CreateStretchRect(Transform parent, string name, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetStretch(rt);
            return rt;
        }

        private static void SetStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
        }

        private static RectTransform CreateTopLeftRectDots(Transform parent, string name, int layer, float xDots, float yDots, float wDots, float hDots)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetTopLeftDots(rt, xDots, yDots, wDots, hDots);
            return rt;
        }

        private static void SetTopLeftDots(RectTransform rt, float xDots, float yDots, float wDots, float hDots)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(InventoryWindowLayout.Dots(xDots), -InventoryWindowLayout.Dots(yDots));
            rt.sizeDelta = new Vector2(InventoryWindowLayout.Dots(wDots), InventoryWindowLayout.Dots(hDots));
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
        }

        private static Button CreateSpriteSwapButton(
            Transform parent, string name, Vector2 posDots, Vector2 sizeDots,
            Sprite normal, Sprite hover, Sprite disabled)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetTopLeftDots(rt, posDots.x, posDots.y, sizeDots.x, sizeDots.y);

            var img = go.GetComponent<Image>();
            img.sprite = normal;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.color = Color.white;
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState
            {
                highlightedSprite = hover != null ? hover : normal,
                pressedSprite = hover != null ? hover : normal,
                selectedSprite = normal,
                disabledSprite = disabled != null ? disabled : normal
            };
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
            return btn;
        }

        private static TextMeshProUGUI CreateLabel(
            RectTransform parent, string name, TMP_FontAsset font, float fontSize, Color color,
            TextAlignmentOptions alignment, Vector2 anchoredPosPx, Vector2 sizePx, Vector2 pivot, string initialText)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = parent.gameObject.layer;
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosPx;
            rt.sizeDelta = sizePx;
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Normal;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.enableAutoSizing = false;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.raycastTarget = false;
            tmp.text = initialText;
            return tmp;
        }
    }
}
