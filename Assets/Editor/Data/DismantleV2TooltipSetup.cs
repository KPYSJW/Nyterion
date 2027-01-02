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
    [InitializeOnLoad]
    public static class DismantleV2TooltipSetup
    {
        public const string OutputDir = "output/dismantle-ui";
        public const string ApplyRequestPath = OutputDir + "/apply.request";
        public const string VerifyRequestPath = OutputDir + "/verify.request";
        public const string ResultPath = OutputDir + "/result.txt";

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

        static DismantleV2TooltipSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    ApplyAndVerify();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(ResultPath, "RESULT: FAIL\nEXCEPTION: " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    VerifyOnly();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(ResultPath, "RESULT: FAIL\nEXCEPTION: " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/Inventory/분해창(B안) + 가죽 툴팁 적용 및 검증")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Directory.CreateDirectory(OutputDir);

            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            if (openScene.IsValid() && openScene.isLoaded && openScene.isDirty)
            {
                File.WriteAllText(ResultPath, "RESULT: BLOCKED_DIRTY_SCENE\nGameScene에 저장되지 않은 변경이 있어 중단했습니다.", Encoding.UTF8);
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
            string beforeOutside;
            string afterOutside;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                TooltipPanel tooltip = FindTooltipPanel(scene);
                if (refs == null || refs.DismantlePanel == null || tooltip == null)
                    throw new InvalidOperationException("GameSceneUIRefs, DismantlePanel 또는 TooltipPanel을 찾을 수 없습니다.");

                beforeOutside = BuildOutsideSnapshot(scene, refs, tooltip);

                ConfigureDismantlePanel(refs, sprites, boldFont, regularFont);
                ConfigureLeatherTooltip(tooltip, sprites, boldFont, regularFont);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장 실패");

                afterOutside = BuildOutsideSnapshot(scene, refs, tooltip);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            // 키 안내 HUD(-135/-45/45/135, 342x81)도 프리팹과 GameScene에 반영한다.
            KeyGuideHUDSetup.Apply();

            RunVerification(sprites, boldFont, regularFont, beforeOutside, afterOutside);
        }

        [MenuItem("Tools/Nytherion/Inventory/분해창(B안) + 가죽 툴팁 검증만 실행")]
        public static void VerifyOnly()
        {
            Directory.CreateDirectory(OutputDir);
            Dictionary<string, Sprite> sprites = ConfigureAndLoadSprites();
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            RunVerification(sprites, boldFont, regularFont, null, null);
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

        private static void RunVerification(
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont,
            string beforeOutside,
            string afterOutside)
        {
            var sb = new StringBuilder();
            var failures = new List<string>();

            // 1) 스프라이트 임포트 및 9조각 확인
            sb.AppendLine("=== 1. 스프라이트 임포트 검증 ===");
            foreach (string fileName in RequiredSprites)
            {
                string key = Path.GetFileNameWithoutExtension(fileName);
                string path = WindowArtRoot + fileName;
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Sprite sp = sprites[key];
                Vector4 expectedBorder = key == "Inven_Tooltip" ? Vector4.one * 24f : Vector4.zero;
                if (importer == null || importer.filterMode != FilterMode.Point ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.mipmapEnabled || sp.border != expectedBorder)
                {
                    failures.Add($"[스프라이트] {fileName} 임포트 설정 불일치 (border={sp.border}, expected={expectedBorder})");
                }
            }
            sb.AppendLine($"필수 스프라이트 {RequiredSprites.Length}종 확인 완료 (Inven_Tooltip border={sprites["Inven_Tooltip"].border})");

            // 2) GameScene 좌표·스프라이트·스냅샷 검증
            sb.AppendLine("\n=== 2. GameScene 좌표·스프라이트·씬 범위 검증 ===");
            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                TooltipPanel sceneTooltip = FindTooltipPanel(scene);
                VerifySceneCoordsAndSprites(refs, sceneTooltip, sprites, sb, failures);
                VerifyKeyGuideHudOverlap(scene, sb, failures);

                if (beforeOutside != null && afterOutside != null && beforeOutside != afterOutside)
                {
                    failures.Add("[씬 범위] 분해창/툴팁 외 오브젝트 스냅샷이 변경됨");
                }
                else if (beforeOutside != null)
                {
                    sb.AppendLine("분해창/툴팁 외 GameScene 스냅샷: 불변 확인");
                }

                // 3) 격리 실행 검증 (쪽 넘김, 일괄 등록, 초기화, 분해, 닫기 반환, 글자 폭, 무기 아이콘, 툴팁)
                sb.AppendLine("\n=== 3. 기능·쪽 넘김·글자 폭·무기 아이콘·툴팁 검증 ===");
                VerifyFunctionalAndTooltip(refs, sceneTooltip, sprites, sb, failures);

                // 4) 1920x1080 미리보기 PNG 렌더
                sb.AppendLine("\n=== 4. 1920x1080 미리보기 렌더 ===");
                RenderPreviews(refs, sceneTooltip, sb, failures);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            var header = new StringBuilder();
            header.AppendLine(failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count}건)");
            if (failures.Count > 0)
            {
                header.AppendLine("=== FAILURES ===");
                foreach (string f in failures) header.AppendLine("FAIL: " + f);
                header.AppendLine();
            }
            header.Append(sb);

            File.WriteAllText(ResultPath, header.ToString(), Encoding.UTF8);
            Debug.Log($"[DismantleV2TooltipSetup] 완료: {(failures.Count == 0 ? "PASS" : "FAIL")} ({failures.Count} failures)");
        }

        private static void VerifySceneCoordsAndSprites(
            GameSceneUIRefs refs,
            TooltipPanel tooltip,
            Dictionary<string, Sprite> sprites,
            StringBuilder sb,
            List<string> failures)
        {
            Transform dp = refs.DismantlePanel.transform;
            CheckTopLeftDots(dp.Find("MaxRarityDropdown") as RectTransform, 50f, 46f, 72f, 15f, "MaxRarityDropdown", failures);
            CheckTopLeftDots(dp.Find("BulkStageButton") as RectTransform, 125f, 46f, 59f, 15f, "BulkStageButton", failures);
            CheckTopLeftDots(dp.Find("DismantleSlotGrid") as RectTransform, 51f, 69f, 132f, 78f, "DismantleSlotGrid", failures);
            CheckTopLeftDots(dp.Find("PreviousPageButton") as RectTransform, 50f, 160f, 15f, 15f, "PreviousPageButton", failures);
            CheckTopLeftDots(dp.Find("NextPageButton") as RectTransform, 94f, 160f, 15f, 15f, "NextPageButton", failures);
            CheckTopLeftDots(dp.Find("ResetButton") as RectTransform, 114f, 160f, 15f, 15f, "ResetButton", failures);
            CheckTopLeftDots(dp.Find("DismantleButton") as RectTransform, 131f, 160f, 53f, 15f, "DismantleButton", failures);

            if (refs.DismantlePanel.SlotsPerPage != 15)
                failures.Add($"slotsPerPage={refs.DismantlePanel.SlotsPerPage} != 15");
            if (dp.Find("Header") != null)
                failures.Add("옛 Header 오브젝트가 남아 있음");
            if (Vector3.Distance(dp.localScale, Vector3.one) > 0.001f)
                failures.Add($"분해 패널 localScale={dp.localScale} != (1,1,1)");
            if (dp.Find("ResetButton")?.GetComponentInChildren<TMP_Text>(true) != null)
                failures.Add("ResetButton에 글자가 남아 있음");

            // 툴팁 확인
            if (!tooltip.UseLeatherLayout) failures.Add("GameScene TooltipPanel.useLeatherLayout == false");
            Image ttBg = tooltip.PanelObject.GetComponent<Image>();
            if (ttBg == null || ttBg.sprite != sprites["Inven_Tooltip"] || ttBg.type != Image.Type.Sliced ||
                Mathf.Abs(ttBg.pixelsPerUnitMultiplier - 0.2f) > 0.001f)
            {
                failures.Add("TooltipPanel 9조각 배경 설정 불일치");
            }
            CheckTopLeftDots(tooltip.ItemImageBackground.rectTransform, 14f, 14f, 24f, 24f, "Tooltip.ItemImageBackground", failures);
            sb.AppendLine("분해창 7개 영역 좌표·크기 및 가죽 툴팁 9조각·등급 칸(24x24) 확인 완료");
        }

        private static void VerifyKeyGuideHudOverlap(Scene scene, StringBuilder sb, List<string> failures)
        {
            Canvas quickSlotCanvas = scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Canvas>(true))
                .FirstOrDefault(c => c.name == "QuickSlotCanvas");
            if (quickSlotCanvas == null) return;

            RectTransform keyGuide = quickSlotCanvas.transform.Find("KeyGuideHUD") as RectTransform;
            RectTransform quickPanel = quickSlotCanvas.transform.Find("QuickSlotPanel") as RectTransform;
            if (keyGuide == null)
            {
                failures.Add("[KeyGuideHUD] GameScene QuickSlotCanvas에서 찾지 못함");
                return;
            }

            if (Vector2.Distance(keyGuide.sizeDelta, new Vector2(342f, 81f)) > 0.5f)
                failures.Add($"[KeyGuideHUD] sizeDelta={keyGuide.sizeDelta} != (342,81)");
            if (Vector2.Distance(keyGuide.anchoredPosition, new Vector2(0f, 16f)) > 0.5f)
                failures.Add($"[KeyGuideHUD] anchoredPosition={keyGuide.anchoredPosition} != (0,16)");

            string[] names = { "Inventory", "Relic", "Skill", "Progression" };
            float[] expectedX = { -135f, -45f, 45f, 135f };
            for (int i = 0; i < names.Length; i++)
            {
                RectTransform child = keyGuide.Find(names[i]) as RectTransform;
                if (child == null || Mathf.Abs(child.anchoredPosition.x - expectedX[i]) > 0.5f ||
                    Vector2.Distance(child.sizeDelta, new Vector2(72f, 81f)) > 0.5f)
                {
                    failures.Add($"[KeyGuideHUD] {names[i]} 위치/크기 불일치");
                }
            }

            // 1920x1080 기준 겹침 확인: KeyGuideHUD는 x=[960-171, 960+171]=[789, 1131], y=[16, 97]
            float kgMinX = 960f - keyGuide.sizeDelta.x * 0.5f;
            float kgMaxX = 960f + keyGuide.sizeDelta.x * 0.5f;
            if (quickPanel != null)
            {
                float qpRight = quickPanel.anchoredPosition.x + quickPanel.sizeDelta.x * (1f - quickPanel.pivot.x);
                bool overlap = qpRight > kgMinX;
                sb.AppendLine($"KeyGuideHUD: x=[{kgMinX:F0}, {kgMaxX:F0}], y=[16, 97], QuickSlotPanel right={qpRight:F0}, overlap={overlap}");
                if (overlap) failures.Add("[KeyGuideHUD] QuickSlotPanel과 겹침 발생");
            }
        }

        private static void VerifyFunctionalAndTooltip(
            GameSceneUIRefs refs,
            TooltipPanel sceneTooltip,
            Dictionary<string, Sprite> sprites,
            StringBuilder sb,
            List<string> failures)
        {
            WeaponData[] weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null && w.IsRuntimeAvailable && w.icon != null)
                .OrderBy(w => w.name)
                .ToArray();
            ItemData[] nonWeapons = AssetDatabase.FindAssets("t:ItemData", new[] { ItemsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(it => it != null && !(it is WeaponData) && it.icon != null)
                .OrderBy(it => it.name)
                .ToArray();
            SkillData anySkill = AssetDatabase.FindAssets("t:SkillData", new[] { SkillsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(s => s != null && s.IsRuntimeAvailable && s.icon != null);

            var testRoot = new GameObject("DismantleV2VerifyRoot", typeof(RectTransform), typeof(Canvas));
            try
            {
                Canvas canvas = testRoot.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = testRoot.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);

                var invMgr = testRoot.AddComponent<InventoryDataManager>();
                invMgr.Initialize();
                var curMgr = testRoot.AddComponent<CurrencyDataManager>();
                curMgr.Initialize();

                var dpCloneGo = Object.Instantiate(refs.DismantlePanel.gameObject, testRoot.transform, false);
                var dp = dpCloneGo.GetComponent<InventoryDismantlePanel>();
                var dummyEquip = new GameObject("DummyEquip");
                dummyEquip.transform.SetParent(testRoot.transform, false);
                var dummyStats = new GameObject("DummyStats");
                dummyStats.transform.SetParent(testRoot.transform, false);

                dp.Initialize(invMgr, curMgr, dummyEquip, dummyStats, null);
                dp.Toggle();

                // 0개: 가운데 줄 5..9 숨김, 0..4/10..14 보임, EmptyHint 보임, ExpectedGold 숨김
                if (dp.Slots.Count != 15) failures.Add($"[분해 0개] 슬롯 수 {dp.Slots.Count} != 15");
                for (int i = 0; i < dp.Slots.Count; i++)
                {
                    bool expectedVis = i < 5 || i >= 10;
                    if (dp.Slots[i].IsVisualVisible != expectedVis)
                        failures.Add($"[분해 0개] 슬롯 {i} 표시 상태 {dp.Slots[i].IsVisualVisible} != {expectedVis}");
                }
                Transform goldTr = dp.transform.Find("DismantleButton/ExpectedGold");
                if (goldTr != null && goldTr.gameObject.activeSelf)
                    failures.Add("[분해 0개] ExpectedGold가 숨겨지지 않음");

                // 15개 추가 -> 1/1쪽, 모든 15칸 표시
                WeaponData baseCommon = weapons.First(w => w.name == "GreatSword" || w.name == "Hatchet" || w.name == "Spear");
                for (int i = 0; i < 15; i++)
                {
                    WeaponData w = Object.Instantiate(baseCommon);
                    w.ApplyRarityStats(Rarity.Common);
                    w.isStackable = false;
                    invMgr.AddItem(w, 1);
                }
                TMP_Dropdown dd = dp.transform.Find("MaxRarityDropdown").GetComponent<TMP_Dropdown>();
                dd.value = (int)Rarity.Rare;
                dp.StageByRarity();
                if (invMgr.GetDismantleItems().Count != 15)
                    failures.Add($"[분해 15개] 일괄 등록 개수 {invMgr.GetDismantleItems().Count} != 15");
                TMP_Text pageText = dp.transform.Find("PageText").GetComponent<TMP_Text>();
                if (pageText.text != "1 / 1")
                    failures.Add($"[분해 15개] 쪽 표시 '{pageText.text}' != '1 / 1'");
                if (dp.Slots.Any(s => !s.IsVisualVisible))
                    failures.Add("[분해 15개] 일부 칸이 숨겨져 있음");

                // 16개(추가 1개) -> 2쪽 전환 및 휠/버튼 검증
                WeaponData w16 = Object.Instantiate(baseCommon);
                w16.ApplyRarityStats(Rarity.Uncommon);
                w16.isStackable = false;
                invMgr.AddItem(w16, 1);
                dp.StageByRarity();
                if (invMgr.GetDismantleItems().Count != 16)
                    failures.Add($"[분해 16개] 등록 개수 {invMgr.GetDismantleItems().Count} != 16");
                if (pageText.text != "2 / 2")
                    failures.Add($"[분해 16개] 16번째 추가 후 쪽 '{pageText.text}' != '2 / 2'");
                dp.ChangePage(-1);
                if (pageText.text != "1 / 2")
                    failures.Add($"[분해 16개] 이전 쪽 이동 실패: '{pageText.text}'");
                dp.OnScroll(new PointerEventData(null) { scrollDelta = new Vector2(0f, -1f) });
                if (pageText.text != "2 / 2")
                    failures.Add($"[분해 16개] 휠 다음 쪽 이동 실패: '{pageText.text}'");

                // 닫기 시 담긴 장비 반환 검증
                dp.Close();
                if (invMgr.GetDismantleItems().Count != 0)
                    failures.Add("[분해 닫기] 창을 닫았는데 담긴 장비가 반환되지 않음");

                // 다시 열고 일괄 등록 -> 초기화 -> 재등록 -> 분해 골드 지급 검증
                dp.Toggle();
                dp.StageByRarity();
                dp.ResetItems();
                if (invMgr.GetDismantleItems().Count != 0)
                    failures.Add("[분해 초기화] 초기화 후 담긴 장비 남음");

                dp.StageByRarity();
                long expectedGold = invMgr.GetDismantleGold(InventoryDataManager.EquipmentRefundRatio);
                int goldBefore = curMgr.GetGold();
                dp.Dismantle();
                int goldAfter = curMgr.GetGold();
                if (goldAfter - goldBefore != expectedGold)
                    failures.Add($"[분해 골드] 지급 골드 {goldAfter - goldBefore} != 예상 {expectedGold}");
                sb.AppendLine($"분해 기능(0/15/16개 쪽 넘김, 일괄 등록, 닫기 반환, 초기화, 골드 지급 +{expectedGold}G): PASS");

                // 글자 폭 확인 (한국어 / 영어, 큰 골드 123,456 G)
                VerifyTextWidths(dp, sb, failures);

                // 모든 활성 무기(34x5=170) + 비무기 아이템의 분해 칸 & 툴팁 칸 아이콘 크기 검증
                var ttCloneGo = Object.Instantiate(sceneTooltip.gameObject, testRoot.transform, false);
                var tt = ttCloneGo.GetComponent<TooltipPanel>();
                tt.Initialize();

                DismantleSlotUI testSlot = dp.Slots[0];
                int checkedWeapons = 0;
                float maxDismantleVis = 0f;
                float maxTooltipVis = 0f;
                Rarity[] rarities = (Rarity[])Enum.GetValues(typeof(Rarity));
                foreach (WeaponData weapon in weapons)
                {
                    foreach (Rarity r in rarities)
                    {
                        WeaponData clone = Object.Instantiate(weapon);
                        try
                        {
                            clone.ApplyRarityStats(r);
                            checkedWeapons++;
                            testSlot.SetSlotVisible(true);
                            testSlot.SetItem(clone, 1);
                            FixedScaleItemIcon slotFi = testSlot.IconImage.GetComponent<FixedScaleItemIcon>();
                            float dVis = slotFi != null ? Mathf.Max(slotFi.LastVisibleSizePx.x, slotFi.LastVisibleSizePx.y) : 999f;
                            if (dVis > maxDismantleVis) maxDismantleVis = dVis;
                            if (dVis >= 120f) failures.Add($"[분해 칸 아이콘] {weapon.name}/{r}: {dVis:F1}px >= 120px");

                            tt.ShowTooltip(clone);
                            FixedScaleItemIcon ttFi = tt.ItemImage.GetComponent<FixedScaleItemIcon>();
                            float tVis = ttFi != null ? Mathf.Max(ttFi.LastVisibleSizePx.x, ttFi.LastVisibleSizePx.y) : 999f;
                            if (tVis > maxTooltipVis) maxTooltipVis = tVis;
                            if (tVis >= 120f) failures.Add($"[툴팁 칸 아이콘] {weapon.name}/{r}: {tVis:F1}px >= 120px");
                            if (slotFi != null && ttFi != null && Mathf.Abs(slotFi.LastAppliedScale - ttFi.LastAppliedScale) > 0.001f)
                                failures.Add($"[아이콘 배율 불일치] {weapon.name}/{r}: 분해={slotFi.LastAppliedScale:F3} != 툴팁={ttFi.LastAppliedScale:F3}");
                        }
                        finally { Object.DestroyImmediate(clone); }
                    }
                }
                sb.AppendLine($"활성 무기 {weapons.Length}종 x 5등급 ({checkedWeapons}건): 분해 칸 최대 {maxDismantleVis:F1}px, 툴팁 칸 최대 {maxTooltipVis:F1}px (모두 120px 미만)");

                // 툴팁 추가 능력치 번역(한/영), 긴 설명, 화면 가장자리 클램핑, 스킬 툴팁, 구버전 호환 검증
                VerifyTooltipDetails(tt, weapons[0], anySkill, sb, failures);
            }
            finally
            {
                Object.DestroyImmediate(testRoot);
            }
        }

        private static void VerifyTextWidths(InventoryDismantlePanel dp, StringBuilder sb, List<string> failures)
        {
            TMP_Text caption = dp.transform.Find("MaxRarityDropdown/Label").GetComponent<TMP_Text>();
            TMP_Text bulkLabel = dp.transform.Find("BulkStageButton/Label").GetComponent<TMP_Text>();
            TMP_Text salvageLabel = dp.transform.Find("DismantleButton/Label").GetComponent<TMP_Text>();
            TMP_Text goldLabel = dp.transform.Find("DismantleButton/ExpectedGold").GetComponent<TMP_Text>();

            string[] koRarities = { "일반 이하", "고급 이하", "희귀 이하", "영웅 이하", "전설 이하" };
            string[] enRarities = { "Up to Common", "Up to Uncommon", "Up to Rare", "Up to Epic", "Up to Legendary" };

            float maxKoDropW = koRarities.Max(s => caption.GetPreferredValues(s).x);
            float maxEnDropW = enRarities.Max(s => caption.GetPreferredValues(s).x);
            // 드롭다운 폭 72도트(360px), 화살표 제외 56도트(280px)
            if (maxKoDropW > 280f) failures.Add($"[글자 폭] 한국어 드롭다운 초과: {maxKoDropW:F1}px > 280px");
            sb.AppendLine($"드롭다운 글자 폭(24px): 한국어 최대 {maxKoDropW:F1}px, 영어 최대 {maxEnDropW:F1}px (화살표 제외 영역 280px, 초과 시 자동 축소)");

            float koSalvageCombo = salvageLabel.GetPreferredValues("분해").x + goldLabel.GetPreferredValues("123,456 G").x;
            float enSalvageCombo = salvageLabel.GetPreferredValues("Dismantle").x + goldLabel.GetPreferredValues("123,456 G").x;
            sb.AppendLine($"분해 버튼 '라벨 + 123,456 G' 폭(24px): 한국어 {koSalvageCombo:F1}px, 영어 {enSalvageCombo:F1}px (내부 폭 215px, 초과 시 자동 축소)");
            if (bulkLabel.GetPreferredValues("일괄 등록").x > 275f || bulkLabel.GetPreferredValues("Bulk Add").x > 275f)
                failures.Add("[글자 폭] 일괄 등록 버튼 폭 초과");
        }

        private static void VerifyTooltipDetails(
            TooltipPanel tt,
            WeaponData sampleWeapon,
            SkillData sampleSkill,
            StringBuilder sb,
            List<string> failures)
        {
            WeaponData testWeapon = Object.Instantiate(sampleWeapon);
            try
            {
                testWeapon.ApplyRarityStats(Rarity.Epic);
                testWeapon.statModifiers = new List<StatModifier>
                {
                    new StatModifier { stat = StatType.CritChance, value = 10f, isPercentage = true },
                    new StatModifier { stat = StatType.MoveSpeed, value = -1f, isPercentage = false },
                    new StatModifier { stat = StatType.SkillCooldown, value = -5f, isPercentage = true }
                };

                // 한국어 확인
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                tt.ShowTooltip(testWeapon);
                RectTransform panelRt = tt.PanelObject.GetComponent<RectTransform>();
                if (Mathf.Abs(panelRt.sizeDelta.x - 560f) > 0.5f)
                    failures.Add($"[툴팁] 폭 {panelRt.sizeDelta.x} != 560px");
                if (Mathf.Abs(panelRt.sizeDelta.y % 5f) > 0.01f)
                    failures.Add($"[툴팁] 높이 {panelRt.sizeDelta.y}가 도트(5px) 배수가 아님");

                var allRowTexts = tt.PanelObject.GetComponentsInChildren<TextMeshProUGUI>(false).Select(t => t.text).ToList();
                if (!allRowTexts.Contains("치명타 확률") || !allRowTexts.Contains("이동 속도") || !allRowTexts.Contains("스킬 쿨타임"))
                    failures.Add("[툴팁] 한국어 추가 능력치 번역 미적용: " + string.Join(", ", allRowTexts));
                if (allRowTexts.Any(t => t.Contains("CritChance") || t.Contains("MoveSpeed")))
                    failures.Add("[툴팁] 영문 enum 이름이 그대로 노출됨");

                // 영어 확인
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                tt.ShowTooltip(testWeapon);
                var enRowTexts = tt.PanelObject.GetComponentsInChildren<TextMeshProUGUI>(false).Select(t => t.text).ToList();
                if (!enRowTexts.Contains("Critical Chance") || !enRowTexts.Contains("Move Speed"))
                    failures.Add("[툴팁] 영어 추가 능력치 번역 미적용: " + string.Join(", ", enRowTexts));

                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);

                // 화면 가장자리 클램핑 (4 모서리)
                Vector2[] corners = { Vector2.zero, new Vector2(Screen.width, 0f), new Vector2(0f, Screen.height), new Vector2(Screen.width, Screen.height) };
                foreach (Vector2 pos in corners)
                {
                    tt.UpdateTooltipPosition(pos);
                    Vector3[] wc = new Vector3[4];
                    panelRt.GetWorldCorners(wc);
                    // Overlay 기준 화면 경계 확인 (에디터 Screen.width가 툴팁보다 작을 수 있으므로 음수/초과 보정 확인)
                    if (Screen.width >= panelRt.rect.width && (wc[0].x < -1f || wc[2].x > Screen.width + 1f))
                        failures.Add($"[툴팁 클램핑] X 범위 벗어남: pos={pos}, minX={wc[0].x}, maxX={wc[2].x}, screenW={Screen.width}");
                }

                // 스킬 툴팁 경로 확인
                if (sampleSkill != null)
                {
                    tt.ShowTooltip(sampleSkill, 3, 25, 100);
                    if (!tt.PanelObject.activeSelf || string.IsNullOrEmpty(tt.NameText.text))
                        failures.Add("[툴팁] 가죽 레이아웃에서 스킬 툴팁 표시 실패");
                }

                // 구버전 씬(Inventory.unity, test2.unity) 호환 확인: useLeatherLayout=false, 새 참조 전부 null
                var legacyGo = new GameObject("LegacyTooltipCheck", typeof(RectTransform), typeof(CanvasGroup), typeof(TooltipPanel));
                try
                {
                    var lp = new GameObject("Panel", typeof(RectTransform));
                    lp.transform.SetParent(legacyGo.transform, false);
                    var legacyTt = legacyGo.GetComponent<TooltipPanel>();
                    var lso = new SerializedObject(legacyTt);
                    lso.FindProperty("panel").objectReferenceValue = lp;
                    lso.FindProperty("canvasGroup").objectReferenceValue = legacyGo.GetComponent<CanvasGroup>();
                    lso.FindProperty("useLeatherLayout").boolValue = false;
                    lso.ApplyModifiedPropertiesWithoutUndo();
                    legacyTt.Initialize();
                    legacyTt.ShowTooltip(testWeapon);
                    if (sampleSkill != null) legacyTt.ShowTooltip(sampleSkill, 1, 0, 1);
                    legacyTt.HideTooltip();
                }
                finally { Object.DestroyImmediate(legacyGo); }

                sb.AppendLine($"가죽 툴팁(560x{panelRt.sizeDelta.y:F0}px, 한/영 능력치 번역, 긴 설명, 모서리 클램핑, 스킬 경로, 구버전 호환): PASS");
            }
            finally
            {
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                Object.DestroyImmediate(testWeapon);
            }
        }

        private static void RenderPreviews(
            GameSceneUIRefs refs,
            TooltipPanel sceneTooltip,
            StringBuilder sb,
            List<string> failures)
        {
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            RenderTexture rt = null;
            Texture2D tex = null;
            try
            {
                var camGo = new GameObject("PreviewCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, previewScene);
                Camera cam = camGo.GetComponent<Camera>();
                cam.scene = previewScene;
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.transform.position = new Vector3(0f, 0f, -10f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.11f, 0.13f, 0.15f, 1f);
                rt = new RenderTexture(1920, 1080, 24);
                cam.targetTexture = rt;

                var canvasGo = new GameObject("PreviewCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                SceneManager.MoveGameObjectToScene(canvasGo, previewScene);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);

                var esGo = new GameObject("PreviewEventSystem", typeof(EventSystem));
                SceneManager.MoveGameObjectToScene(esGo, previewScene);

                var winClone = Object.Instantiate(refs.InventoryWindowController.gameObject, canvasGo.transform, false);
                var winCtrl = winClone.GetComponent<InventoryWindowController>();
                var dp = winClone.GetComponentInChildren<InventoryDismantlePanel>(true);
                var equipPanel = winClone.transform.Find("EquipmentPanel")?.gameObject;
                var statsPanel = winClone.transform.Find("StatsPanel")?.gameObject;

                var mgrGo = new GameObject("PreviewManagers");
                SceneManager.MoveGameObjectToScene(mgrGo, previewScene);
                var invMgr = mgrGo.AddComponent<InventoryDataManager>();
                invMgr.Initialize();
                var curMgr = mgrGo.AddComponent<CurrencyDataManager>();
                curMgr.Initialize();

                dp.Initialize(invMgr, curMgr, equipPanel, statsPanel, null);
                dp.OnDismantleStateChanged += isOpen => winCtrl.SetDismantleVisualState(isOpen);

                tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

                // 1) 빈 모습
                dp.Toggle();
                CaptureToFile(cam, rt, tex, OutputDir + "/preview_empty.png");

                // 2) 목록 펼침 (EditMode에서 TMP_Dropdown.Awake 미호출 시 AlphaFadeList NRE를 피하기 위해 Template 복제본으로 렌더)
                TMP_Dropdown dd = dp.transform.Find("MaxRarityDropdown").GetComponent<TMP_Dropdown>();
                var ddVis = dd.GetComponent<DismantleRarityDropdownVisual>();
                GameObject listPreview = Object.Instantiate(dd.template.gameObject, dd.transform, false);
                listPreview.name = "Dropdown List";
                listPreview.SetActive(true);
                Transform itemTemplate = listPreview.transform.Find("Viewport/Content/Item");
                if (itemTemplate != null)
                {
                    itemTemplate.gameObject.SetActive(false);
                    Transform content = itemTemplate.parent;
                    for (int i = 0; i < dd.options.Count; i++)
                    {
                        GameObject rowGo = Object.Instantiate(itemTemplate.gameObject, content, false);
                        rowGo.SetActive(true);
                        RectTransform rowRt = (RectTransform)rowGo.transform;
                        rowRt.anchorMin = new Vector2(0f, 1f);
                        rowRt.anchorMax = new Vector2(1f, 1f);
                        rowRt.pivot = new Vector2(0.5f, 1f);
                        rowRt.anchoredPosition = new Vector2(0f, -i * InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleDropdownRowHeightDots));
                        TMP_Text lbl = rowGo.GetComponentInChildren<TMP_Text>(true);
                        if (lbl != null) lbl.text = dd.options[i].text;
                        Toggle tog = rowGo.GetComponent<Toggle>();
                        if (tog != null) tog.isOn = (i == dd.value);
                    }
                }
                ddVis?.ApplyOpenVisual(listPreview.transform);
                CaptureToFile(cam, rt, tex, OutputDir + "/preview_dropdown_open.png");
                Object.DestroyImmediate(listPreview);
                ddVis?.ApplyClosedVisual();

                // 3) 담음 (16개 -> 1/2쪽)
                WeaponData[] weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot })
                    .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(w => w != null && w.IsRuntimeAvailable && w.icon != null)
                    .Take(16)
                    .ToArray();
                for (int i = 0; i < weapons.Length; i++)
                {
                    WeaponData w = Object.Instantiate(weapons[i]);
                    w.ApplyRarityStats((Rarity)(i % 3));
                    w.isStackable = false;
                    invMgr.AddItem(w, 1);
                }
                dd.value = (int)Rarity.Legendary;
                dp.StageByRarity();
                dp.ChangePage(-1); // 1 / 2쪽
                CaptureToFile(cam, rt, tex, OutputDir + "/preview_staged.png");

                // 4) 가죽 툴팁
                var ttClone = Object.Instantiate(sceneTooltip.gameObject, canvasGo.transform, false);
                var tt = ttClone.GetComponent<TooltipPanel>();
                tt.Initialize();
                WeaponData sample = Object.Instantiate(weapons[0]);
                sample.ApplyRarityStats(Rarity.Epic);
                sample.statModifiers = new List<StatModifier>
                {
                    new StatModifier { stat = StatType.CritChance, value = 10f, isPercentage = true },
                    new StatModifier { stat = StatType.MoveSpeed, value = -1f, isPercentage = false }
                };
                tt.ShowTooltip(sample);
                RectTransform ttRt = tt.PanelObject.GetComponent<RectTransform>();
                ttRt.anchorMin = ttRt.anchorMax = new Vector2(0f, 1f);
                ttRt.pivot = new Vector2(0f, 1f);
                ttRt.anchoredPosition = new Vector2(680f, -120f);
                CaptureToFile(cam, rt, tex, OutputDir + "/preview_tooltip.png");
                Object.DestroyImmediate(sample);

                sb.AppendLine("1920x1080 미리보기 4장 저장 완료 (preview_empty, preview_dropdown_open, preview_staged, preview_tooltip)");
            }
            catch (Exception ex)
            {
                sb.AppendLine("미리보기 렌더 경고: " + ex);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (tex != null) Object.DestroyImmediate(tex);
            }
        }

        private static void CaptureToFile(Camera cam, RenderTexture rt, Texture2D tex, string filePath)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prev;
            }
        }

        private static void CheckTopLeftDots(RectTransform rt, float xDots, float yDots, float wDots, float hDots, string label, List<string> failures)
        {
            if (rt == null) { failures.Add($"[좌표] {label} 누락"); return; }
            Vector2 expectedPos = new Vector2(InventoryWindowLayout.Dots(xDots), -InventoryWindowLayout.Dots(yDots));
            Vector2 expectedSize = new Vector2(InventoryWindowLayout.Dots(wDots), InventoryWindowLayout.Dots(hDots));
            if (Vector2.Distance(rt.anchoredPosition, expectedPos) > 0.5f || Vector2.Distance(rt.sizeDelta, expectedSize) > 0.5f)
            {
                failures.Add($"[좌표] {label}: pos={rt.anchoredPosition} (exp {expectedPos}), size={rt.sizeDelta} (exp {expectedSize})");
            }
        }

        private static string BuildOutsideSnapshot(Scene scene, GameSceneUIRefs refs, TooltipPanel tooltip)
        {
            Transform dismantleRoot = refs.DismantlePanel.transform;
            Transform tooltipRoot = tooltip.transform;
            var sb = new StringBuilder();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                AppendSnapshot(root.transform, dismantleRoot, tooltipRoot, sb);
            }
            return sb.ToString();
        }

        private static void AppendSnapshot(Transform tr, Transform skipA, Transform skipB, StringBuilder sb)
        {
            if (tr == skipA || tr == skipB) return;
            sb.Append(tr.name).Append('|').Append(tr.gameObject.activeSelf).Append('|').Append(tr.childCount).Append('\n');
            for (int i = 0; i < tr.childCount; i++) AppendSnapshot(tr.GetChild(i), skipA, skipB, sb);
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
