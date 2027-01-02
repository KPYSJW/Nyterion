using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Relics;
using Nytherion.UI.RelicBoard;
using TMPro;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>유물창 확정 디자인 v2의 스프라이트 임포트·세트 데이터 연결·프리팹·GameScene 구성 및 자동 검증을 수행한다.</summary>
    public static class RelicWindowSetup
    {
        /// <summary>문양·받침이 있어야 하는 유물 세트 수(공군 포함).</summary>
        private const int SetCount = 16;
        private const string SourceSpritesDir = "C:/Users/kyung/Desktop/ArtDrafts/RelicUI/FinalStone/Relic";
        private const string WindowArtRoot = "Assets/Nytherion/Art/UI/Relics/Window/";
        private const string WindowPrefabRoot = "Assets/Prefabs/UI/Relic/Window/";
        private const string LegacyRelicArtRoot = "Assets/Nytherion/Art/UI/Relics/";
        private const string RelicsDataRoot = "Assets/Nytherion/Data/ScriptableObjects/Relics/";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RegularFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string TitleFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri9 SDF.asset";
        private const string IconShaderPath = "Assets/Nytherion/Art/Common/Shaders/PixelArtUISharpBilinear.shader";
        private const string IconMaterialPath = WindowArtRoot + "RelicIconSharp.mat";
        private const int SourceSpriteCount = 123;
        private const string ScenePath = "Assets/Scenes/GameScene.unity";

        private const string SlotCellPrefabPath = WindowPrefabRoot + "RelicSlotCell_Window.prefab";
        private const string StorageSlotPrefabPath = WindowPrefabRoot + "StorageSlot_Window.prefab";
        private const string DismantleSlotPrefabPath = WindowPrefabRoot + "DismantleSlot_Window.prefab";
        private const string DraggablePrefabPath = WindowPrefabRoot + "RelicBlockDraggable_Window.prefab";
        private const string SetEntryPrefabPath = WindowPrefabRoot + "SetStatusEntry_Window.prefab";

        /// <summary>유물창(달빛 룬 석판) 배치 좌표 표. 모두 화면 도트(384x216, 1도트 = 5px) 기준이다.</summary>
        public static class Layout
        {
            public const float DotToPx = RelicWindowLayout.DotToPx;
            private static Vector2 V(float x, float y) => new Vector2(x, y);

            public static readonly Vector2 PanelSetPos = V(22f, 22f);
            public static readonly Vector2 PanelSetSize = V(70f, 184f);
            public static readonly Vector2 SetTitleCenter = V(57f, 38.5f);
            public static readonly Vector2 SetViewportPos = V(29f, 47f);
            public static readonly Vector2 SetViewportSize = V(57f, 132f);
            public static readonly Vector2 SetScrollHintPos = V(55f, 183f);
            public static readonly Vector2 SetScrollHintSize = V(5f, 3f);

            // 판 그림에 머리돌(위 15도트)이 함께 들어 있다.
            public static readonly Vector2 PanelBoardPos = V(92f, 7f);
            public static readonly Vector2 PanelBoardSize = V(136f, 199f);
            public static readonly Vector2 BoardGridOrigin = V(103f, 48f);
            public const float BoardCellSize = 22f;
            public const float BoardCellStep = 23f;
            public static readonly Vector2 BoardGridSize = V(114f, 114f);
            public static readonly Vector2 EquippedPipsOrigin = V(108f, 174f);
            public const float EquippedPipStepX = 7f;
            public static readonly Vector2 PipSize = V(5f, 5f);

            public static readonly Vector2 PanelStoragePos = V(228f, 22f);
            public static readonly Vector2 PanelStorageSize = V(135f, 184f);
            public static readonly Vector2 StorageGridOrigin = V(239f, 47f);
            public const float StorageSlotSize = 18f;
            public const float StorageSlotStep = 19f;
            public static readonly Vector2 StorageGridSize = V(113f, 132f);

            // 단추 그림은 검은 외곽선 1도트를 포함한다.
            public static readonly Vector2 SquareButtonSize = V(13f, 13f);
            public static readonly Vector2 FilterButtonPos = V(238f, 32f);
            public static readonly Vector2 FilterButtonSize = V(48f, 13f);
            public static readonly Vector2 FilterButtonLabelCenter = V(257f, 38.6f);
            public static readonly Vector2 DismantleButtonPos = V(326f, 32f);
            public static readonly Vector2 SortButtonPos = V(340f, 32f);
            public static readonly Vector2 StoragePrevPos = V(269f, 182f);
            public static readonly Vector2 StorageNextPos = V(309f, 182f);
            public static readonly Vector2 StoragePageCenter = V(295.5f, 188.6f);

            public static readonly Vector2 PanelFilterPos = V(236f, 43f);
            public static readonly Vector2 PanelFilterSize = V(119f, 153f);
            public static readonly Vector2 FilterSetTabPos = V(RelicWindowLayout.FilterSetTabXDots, RelicWindowLayout.FilterTabYDots);
            public static readonly Vector2 FilterEffectTabPos = V(RelicWindowLayout.FilterEffectTabXDots, RelicWindowLayout.FilterTabYDots);
            public static readonly Vector2 FilterTabSize = V(RelicWindowLayout.FilterTabWidthDots, RelicWindowLayout.FilterTabHeightDots);
            public static readonly Vector2 FilterSetTabLabelCenter = V(RelicWindowLayout.FilterSetTabLabelCenterXDots, RelicWindowLayout.FilterTabLabelCenterYDots);
            public static readonly Vector2 FilterEffectTabLabelCenter = V(RelicWindowLayout.FilterEffectTabLabelCenterXDots, RelicWindowLayout.FilterTabLabelCenterYDots);
            public static readonly Vector2 FilterViewportPos = V(RelicWindowLayout.FilterViewportXDots, RelicWindowLayout.FilterViewportYDots);
            public static readonly Vector2 FilterViewportSize = V(RelicWindowLayout.FilterViewportWidthDots, RelicWindowLayout.FilterViewportHeightDots);
            public static readonly Vector2 FilterScrollHintPos = V(RelicWindowLayout.FilterScrollHintXDots, RelicWindowLayout.FilterScrollHintYDots);
            public static readonly Vector2 FilterScrollHintSize = V(RelicWindowLayout.FilterScrollHintWidthDots, RelicWindowLayout.FilterScrollHintHeightDots);

            public static readonly Vector2 PanelDismantlePos = V(22f, 7f);
            public static readonly Vector2 PanelDismantleSize = V(206f, 199f);
            public static readonly Vector2 DismantleSlotOrigin = V(33f, 50f);
            public const float DismantleSlotStep = 23f;
            public static readonly Vector2 DismantlePrevPos = V(32f, 31f);
            public static readonly Vector2 DismantleNextPos = V(68f, 31f);
            public static readonly Vector2 DismantlePageCenter = V(56.5f, 37.6f);
            public static readonly Vector2 DismantleGoldRightCenter = V(200f, 37.6f);
            public static readonly Vector2 CloseButtonPos = V(205f, 31f);
            public static readonly Vector2 DismantleEmptyLine1Center = V(125f, 80f);
            public static readonly Vector2 DismantleEmptyLine2Center = V(125f, 88f);
            public static readonly Vector2 DropdownPos = V(32f, 176f);
            public static readonly Vector2 DropdownSize = V(62f, 13f);
            public const float DropdownLabelCenterX = 57f;
            public static readonly Vector2 DropdownListPos = V(31f, 104f);
            public static readonly Vector2 DropdownListSize = V(64f, 71f);
            public static readonly Vector2 BulkButtonPos = V(96f, 176f);
            public static readonly Vector2 BulkButtonSize = V(44f, 13f);
            public static readonly Vector2 ResetButtonPos = V(142f, 176f);
            public static readonly Vector2 ResetButtonSize = V(37f, 13f);
            public static readonly Vector2 SalvageButtonPos = V(181f, 176f);
            public static readonly Vector2 SalvageButtonSize = V(37f, 13f);
            public const float DismantleBottomLabelCenterY = 182.6f;
        }

        private static readonly Color32 MainTextColor = new Color32(0xE6, 0xF4, 0xF8, 0xFF);
        private static readonly Color32 DisabledTextColor = new Color32(0x66, 0x70, 0x7F, 0xFF);
        private static readonly Color32 SalvageTextColor = new Color32(0xFF, 0xE4, 0xD4, 0xFF);
        private static readonly Color32 GoldLabelColor = new Color32(0x8F, 0xA2, 0xB4, 0xFF);
        private static readonly Color32 GoldActiveColor = new Color32(0xFF, 0xD2, 0x7A, 0xFF);
        private static readonly Color32 EmptyDismantleColor = new Color32(0xC4, 0xD2, 0xDC, 0xFF);
        private static readonly Color32 DividerColor = new Color32(0x3B, 0x47, 0x57, 0xFF);
        private static readonly Color32 DropdownHighlightColor = new Color32(0x1F, 0x4A, 0x56, 0xFF);

        private static Material iconMaterial;
        private static TMP_FontAsset titleFont;


        [MenuItem("Tools/Nytherion/유물/유물창 확정 디자인 v2 적용 및 검증")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            if (openScene.IsValid() && openScene.isLoaded && openScene.isDirty)
            {
                Debug.LogError("[RelicWindowSetup] GameScene에 저장되지 않은 변경이 있어 덮어쓰기를 중단했습니다.");
                return;
            }

            CopySourceSprites();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Dictionary<string, Sprite> sprites = ConfigureAndLoadAllSprites();
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            if (boldFont == null || regularFont == null)
                throw new InvalidOperationException("Galmuri11 폰트 에셋이 없습니다.");

            LoadSharedAssets();
            LinkSetBonusSprites(sprites);
            UpdateLocalizationTables();
            BuildWindowPrefabs(sprites, boldFont);

            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                if (refs == null || refs.RelicCanvasGroup == null)
                    throw new InvalidOperationException("GameSceneUIRefs 또는 RelicCanvasGroup을 찾을 수 없습니다.");

                ConfigureGameSceneRelicWindow(scene, refs, sprites, boldFont, regularFont);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장 실패");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        #region 1. Sprites, Set Data, Localization

        /// <summary>확정 그림 폴더에서 내용이 달라졌거나 새로 생긴 PNG만 가져온다(.meta/GUID는 그대로 둔다).</summary>
        private static void CopySourceSprites()
        {
            foreach (string src in Directory.GetFiles(SourceSpritesDir, "*.png"))
            {
                string dst = WindowArtRoot + Path.GetFileName(src);
                if (!File.Exists(dst) || ComputeSha256(src) != ComputeSha256(dst)) File.Copy(src, dst, true);
            }
        }

        /// <summary>56px 아이콘용 재질과 판 제목 폰트를 준비한다.</summary>
        private static void LoadSharedAssets()
        {
            iconMaterial = AssetDatabase.LoadAssetAtPath<Material>(IconMaterialPath);
            if (iconMaterial == null)
            {
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(IconShaderPath);
                if (shader == null) throw new FileNotFoundException("아이콘 셰이더 누락", IconShaderPath);
                iconMaterial = new Material(shader) { name = "RelicIconSharp" };
                AssetDatabase.CreateAsset(iconMaterial, IconMaterialPath);
            }

            titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TitleFontPath);
            if (titleFont == null) throw new FileNotFoundException("Galmuri9 폰트 에셋 누락", TitleFontPath);
            const string titleCharacters = "세트 효과Set Effects0123456789/";
            if (!titleFont.HasCharacters(titleCharacters))
            {
                titleFont.TryAddCharacters(titleCharacters);
                EditorUtility.SetDirty(titleFont);
                AssetDatabase.SaveAssetIfDirty(titleFont);
            }
        }

        private static Vector4 ExpectedBorder(string fileName)
        {
            return string.Equals(fileName, "Relic_Tooltip_Set.png", StringComparison.OrdinalIgnoreCase)
                ? new Vector4(8f, 8f, 8f, 8f) : Vector4.zero;
        }

        private static Dictionary<string, Sprite> ConfigureAndLoadAllSprites()
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            string[] sourceFiles = Directory.GetFiles(SourceSpritesDir, "*.png")
                .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .ToArray();

            AssetDatabase.StartAssetEditing();
            var toReimport = new List<string>();
            try
            {
                foreach (string sourcePath in sourceFiles)
                {
                    string fileName = Path.GetFileName(sourcePath);
                    string destPath = WindowArtRoot + fileName;
                    if (!File.Exists(destPath))
                        throw new FileNotFoundException("Window 스프라이트 누락", destPath);

                    Vector4 expectedBorder = ExpectedBorder(fileName);

                    var importer = AssetImporter.GetAtPath(destPath) as TextureImporter;
                    if (importer == null) continue;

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
                                 importer.spriteBorder != expectedBorder;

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
                        importer.spriteBorder = expectedBorder;
                        importer.ReadTextureSettings(settings);
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        settings.spriteBorder = expectedBorder;
                        importer.SetTextureSettings(settings);
                        AssetDatabase.WriteImportSettingsIfDirty(destPath);
                        toReimport.Add(destPath);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            foreach (string path in toReimport)
            {
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp != null)
                {
                    imp.spritePixelsPerUnit = 100f;
                    imp.SaveAndReimport();
                }
                else
                {
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                }
            }

            foreach (string sourcePath in sourceFiles)
            {
                string fileName = Path.GetFileName(sourcePath);
                string destPath = WindowArtRoot + fileName;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(destPath);
                if (sprite != null) dict[Path.GetFileNameWithoutExtension(fileName)] = sprite;
            }
            return dict;
        }

        private static void LinkSetBonusSprites(Dictionary<string, Sprite> sprites)
        {
            string[] guids = AssetDatabase.FindAssets("t:RelicSetBonusData", new[] { RelicsDataRoot.TrimEnd('/') });
            int linkedCount = 0;
            foreach (string guid in guids)
            {
                RelicSetBonusData setData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(AssetDatabase.GUIDToAssetPath(guid));
                if (setData == null || setData.statusIcon == null) continue;
                string iconName = setData.statusIcon.name;
                string suffix = iconName.EndsWith("Icon", StringComparison.Ordinal)
                    ? iconName.Substring(0, iconName.Length - 4)
                    : iconName;

                sprites.TryGetValue("Relic_Emblem_" + suffix, out Sprite emblem);
                sprites.TryGetValue("Relic_FilterBase_" + suffix, out Sprite filterBase);
                if (emblem == null || filterBase == null)
                    throw new InvalidOperationException($"세트 스프라이트 매칭 실패: {setData.name} ({iconName} -> {suffix})");

                if (setData.windowEmblem != emblem || setData.filterBase != filterBase)
                {
                    setData.windowEmblem = emblem;
                    setData.filterBase = filterBase;
                    EditorUtility.SetDirty(setData);
                    AssetDatabase.SaveAssetIfDirty(setData);
                }
                linkedCount++;
            }
            if (linkedCount != SetCount)
                throw new InvalidOperationException($"{SetCount}개 세트 스프라이트 매칭 실패: linked={linkedCount}");
        }

        private static void UpdateLocalizationTables()
        {
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.common", "일반", "Common");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.uncommon", "고급", "Uncommon");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.rare", "희귀", "Rare");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.epic", "영웅", "Epic");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.legendary", "전설", "Legendary");
            SetLocalizationEntry(LocalizationTables.UI, "ui.relic.set_effects_title", "세트 효과", "Set Effects");
            SetLocalizationEntry(LocalizationTables.UI, "ui.relic.legend_up", "레벨 상승", "Level Up");
            SetLocalizationEntry(LocalizationTables.UI, "ui.relic.legend_down", "레벨 하락", "Level Down");
            SetLocalizationEntry(LocalizationTables.UI, "ui.relic.sealed", "봉인", "Sealed");
            SetLocalizationEntry(LocalizationTables.UI, "ui.dismantle.expected_gold_label", "예상 획득 골드", "Expected Gold");
            SetLocalizationEntry(LocalizationTables.UI, "ui.dismantle.relic_empty_line1", "보관함의 유물을 끌어다 놓거나", "Drag relics from storage or");
            SetLocalizationEntry(LocalizationTables.UI, "ui.dismantle.relic_empty_line2", "오른쪽 클릭하면 여기에 담깁니다", "right-click them to add here");
            SetLocalizationEntry(LocalizationTables.UI, "ui.relic.filter_tab_set", "세트", "Set");
            SetLocalizationEntry(LocalizationTables.UI, "ui.relic.filter_tab_effect", "효과", "Effect");
            SetLocalizationEntry(LocalizationTables.UI, "ui.relic.keyword_button.attack_speed", "공격 속도", "Atk Speed");
            foreach (RelicKeyword keyword in RelicWindowTextUtility.OrderedFilterKeywords)
            {
                string key = RelicWindowTextUtility.GetKeywordLocalizationKey(keyword);
                var (kr, en) = RelicWindowTextUtility.GetKeywordFallbackNames(keyword);
                SetLocalizationEntry(LocalizationTables.UI, key, kr, en);
            }
        }

        private static void SetLocalizationEntry(string tableName, string key, string korean, string english)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(tableName);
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

        #endregion

        #region 2. Window Prefabs (Assets/Prefabs/UI/Relic/Window/)

        private static void BuildWindowPrefabs(Dictionary<string, Sprite> sprites, TMP_FontAsset boldFont)
        {
            Directory.CreateDirectory(WindowPrefabRoot);

            // 1) RelicSlotCell_Window (22x22 도트 = 110x110)
            SavePrefab(SlotCellPrefabPath, () =>
            {
                GameObject root = new GameObject("RelicSlotCell_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RelicSlotCell), typeof(RelicSlotVisual));
                root.layer = LayerMask.NameToLayer("UI");
                RectTransform rt = root.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(Layout.BoardCellSize * Layout.DotToPx, Layout.BoardCellSize * Layout.DotToPx);

                Image bg = root.GetComponent<Image>();
                bg.color = Color.clear;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.raycastTarget = true;

                Image icon = CreateCenteredIcon(rt, "Icon", RelicWindowLayout.EquippedIconSizePx);
                icon.enabled = false;

                var soCell = new SerializedObject(root.GetComponent<RelicSlotCell>());
                soCell.FindProperty("backgroundImage").objectReferenceValue = bg;
                soCell.FindProperty("relicIcon").objectReferenceValue = icon;
                soCell.ApplyModifiedPropertiesWithoutUndo();

                ConfigureSlotVisual(root.GetComponent<RelicSlotVisual>(), sprites, "Relic_Slot_", null, true);
                return root;
            });

            // 2) StorageSlot_Window (18x18 도트 = 90x90)
            SavePrefab(StorageSlotPrefabPath, () =>
            {
                GameObject root = new GameObject("StorageSlot_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RelicSlotVisual), typeof(RelicSlotHoverRelay));
                root.layer = LayerMask.NameToLayer("UI");
                RectTransform rt = root.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(Layout.StorageSlotSize * Layout.DotToPx, Layout.StorageSlotSize * Layout.DotToPx);

                Image bg = root.GetComponent<Image>();
                bg.color = Color.clear;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.raycastTarget = true;

                Image icon = CreateCenteredIcon(rt, "Icon", RelicWindowLayout.StorageIconSizePx);
                icon.enabled = false;

                ConfigureSlotVisual(root.GetComponent<RelicSlotVisual>(), sprites, "Relic_StorageSlot_", null, true);
                return root;
            });

            // 3) DismantleSlot_Window (22x22 도트 = 110x110, 빈칸 Slot_Empty)
            SavePrefab(DismantleSlotPrefabPath, () =>
            {
                GameObject root = new GameObject("DismantleSlot_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RelicSlotVisual), typeof(RelicSlotHoverRelay));
                root.layer = LayerMask.NameToLayer("UI");
                RectTransform rt = root.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(Layout.BoardCellSize * Layout.DotToPx, Layout.BoardCellSize * Layout.DotToPx);

                Image bg = root.GetComponent<Image>();
                bg.sprite = sprites["Relic_Slot_Empty"];
                bg.color = Color.white;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.raycastTarget = true;

                Image icon = CreateCenteredIcon(rt, "Icon", RelicWindowLayout.DismantleIconSizePx);
                icon.enabled = false;

                ConfigureSlotVisual(root.GetComponent<RelicSlotVisual>(), sprites, "Relic_Slot_", sprites["Relic_Slot_Empty"], false);
                return root;
            });

            // 4) RelicBlockDraggable_Window
            SavePrefab(DraggablePrefabPath, () =>
            {
                GameObject root = new GameObject("RelicBlockDraggable_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup), typeof(RelicBlockDraggable));
                root.layer = LayerMask.NameToLayer("UI");
                RectTransform rt = root.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(Layout.BoardCellSize * Layout.DotToPx, Layout.BoardCellSize * Layout.DotToPx);

                Image hit = root.GetComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;

                Image icon = CreateCenteredIcon(rt, "Icon", RelicWindowLayout.DragIconSizePx);
                icon.enabled = false;

                var so = new SerializedObject(root.GetComponent<RelicBlockDraggable>());
                so.FindProperty("iconImage").objectReferenceValue = icon;
                so.FindProperty("useWindowStyle").boolValue = true;
                so.FindProperty("windowBoldFont").objectReferenceValue = boldFont;
                so.ApplyModifiedPropertiesWithoutUndo();
                return root;
            });

            // 5) SetStatusEntry_Window (57x22 도트 = 285x110)
            SavePrefab(SetEntryPrefabPath, () =>
            {
                GameObject root = new GameObject("SetStatusEntry_Window", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RelicSetEffectStatusEntryUI));
                root.layer = LayerMask.NameToLayer("UI");
                RectTransform rt = root.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(Layout.SetViewportSize.x * Layout.DotToPx, RelicWindowLayout.SetItemStepPx);

                Image hit = root.GetComponent<Image>();
                hit.color = Color.clear;
                hit.raycastTarget = true;

                // 줄 왼쪽 위 (29, 47) 기준: 받침 (33, 51) -> (4, 4), 문양은 받침 안쪽 10px, 이름 (49.5, 58) -> (20.5, 11)
                Image baseImg = CreateSimpleImage(rt, "Base", sprites["Relic_SetBase_None"], 4f, 4f, RelicWindowLayout.SetBaseDots, RelicWindowLayout.SetBaseDots, false);
                float emblemPx = 4f * Layout.DotToPx + RelicWindowLayout.EmblemOffsetPx;
                Image emblemImg = CreateTopLeftImagePx(rt, "Image", null, emblemPx, emblemPx,
                    RelicWindowLayout.EmblemSizePx, RelicWindowLayout.EmblemSizePx, false);
                emblemImg.enabled = false;

                // 증가/감소 화살표 (문양 오른쪽 아래 겹침)
                Sprite upArrow = AssetDatabase.LoadAssetAtPath<Sprite>(LegacyRelicArtRoot + "EffectHighlightArrow.png");
                Sprite downArrow = AssetDatabase.LoadAssetAtPath<Sprite>(LegacyRelicArtRoot + "EffectDecreaseArrow.png");
                Image hlImg = CreateSimpleImage(rt, "HighlightIcon", upArrow, 14f, 14f, 5f, 5f, false);
                hlImg.enabled = false;
                Image decImg = CreateSimpleImage(hlImg.rectTransform, "DecreaseIcon", downArrow, 0f, 0f, 5f, 5f, false);
                decImg.enabled = false;

                TextMeshProUGUI label = CreateLabel(rt, "Text (TMP)", boldFont, 24f, MainTextColor, TextAlignmentOptions.MidlineLeft,
                    new Vector2(20.5f * Layout.DotToPx, -11f * Layout.DotToPx), new Vector2(RelicWindowLayout.SetNameMaxWidthPx, 36f), new Vector2(0f, 0.5f));

                var so = new SerializedObject(root.GetComponent<RelicSetEffectStatusEntryUI>());
                so.FindProperty("useWindowStyle").boolValue = true;
                so.FindProperty("baseImage").objectReferenceValue = baseImg;
                so.FindProperty("baseNoneSprite").objectReferenceValue = sprites["Relic_SetBase_None"];
                SerializedProperty tiersProp = so.FindProperty("baseTierSprites");
                tiersProp.arraySize = 4;
                tiersProp.GetArrayElementAtIndex(0).objectReferenceValue = sprites["Relic_SetBase_Tier1"];
                tiersProp.GetArrayElementAtIndex(1).objectReferenceValue = sprites["Relic_SetBase_Tier2"];
                tiersProp.GetArrayElementAtIndex(2).objectReferenceValue = sprites["Relic_SetBase_Tier3"];
                tiersProp.GetArrayElementAtIndex(3).objectReferenceValue = sprites["Relic_SetBase_Tier4"];
                so.FindProperty("maxNameWidth").floatValue = RelicWindowLayout.SetNameMaxWidthPx;
                so.ApplyModifiedPropertiesWithoutUndo();
                return root;
            });
        }

        private static void ConfigureSlotVisual(RelicSlotVisual visual, Dictionary<string, Sprite> sprites, string prefix, Sprite defaultSprite, bool transparentEmpty)
        {
            var so = new SerializedObject(visual);
            so.FindProperty("defaultSlotSprite").objectReferenceValue = defaultSprite;
            so.FindProperty("commonSlotSprite").objectReferenceValue = sprites[prefix + "Common"];
            so.FindProperty("uncommonSlotSprite").objectReferenceValue = sprites[prefix + "Uncommon"];
            so.FindProperty("rareSlotSprite").objectReferenceValue = sprites[prefix + "Rare"];
            so.FindProperty("epicSlotSprite").objectReferenceValue = sprites[prefix + "Epic"];
            so.FindProperty("legendarySlotSprite").objectReferenceValue = sprites[prefix + "Legendary"];
            so.FindProperty("useSimpleFrame").boolValue = true;
            so.FindProperty("transparentWhenEmpty").boolValue = transparentEmpty;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SavePrefab(string path, Func<GameObject> builder)
        {
            GameObject temp = builder();
            try
            {
                PrefabUtility.SaveAsPrefabAsset(temp, path);
            }
            finally
            {
                Object.DestroyImmediate(temp);
            }
        }

        #endregion

        #region 3. GameScene RelicWindow Hierarchy

        private static void ConfigureGameSceneRelicWindow(
            Scene scene, GameSceneUIRefs refs, Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont, TMP_FontAsset regularFont)
        {
            Transform relicCanvas = refs.RelicCanvasGroup.transform;
            int uiLayer = relicCanvas.gameObject.layer;

            // 기존 초월 툴팁 참조 보존 (비활성 유지)
            RelicEffectTooltip existingTranscendenceTooltip = null;
            if (refs.RelicTooltip != null)
            {
                var oldTooltipSo = new SerializedObject(refs.RelicTooltip);
                existingTranscendenceTooltip = oldTooltipSo.FindProperty("transcendenceEffectTooltip")?.objectReferenceValue as RelicEffectTooltip;
            }
            if (existingTranscendenceTooltip != null)
            {
                existingTranscendenceTooltip.gameObject.SetActive(false);
            }

            // 기존 RelicTooltipPanel(RelicTootipCanvas 하위)은 새 고정 패널로 대체하므로 제거(초월 툴팁은 유지)
            if (refs.RelicTooltip != null && !refs.RelicTooltip.transform.IsChildOf(relicCanvas))
            {
                GameObject oldTooltipObj = refs.RelicTooltip.gameObject;
                // 기존 SetEffectTooltip(별도 오브젝트)도 정리
                Transform tooltipCanvas = oldTooltipObj.transform.parent;
                if (tooltipCanvas != null)
                {
                    Transform oldSetTooltip = tooltipCanvas.Find("SetEffectTooltip");
                    if (oldSetTooltip != null && oldSetTooltip != existingTranscendenceTooltip?.transform)
                    {
                        Object.DestroyImmediate(oldSetTooltip.gameObject);
                    }
                }
                Object.DestroyImmediate(oldTooltipObj);
            }

            // Canvas/RelicEffectTooltips/SetEffectTooltipPanel(옛 세트 툴팁) 외부 참조 확인 후 제거 (초월 툴팁은 비활성 유지)
            Transform effectTooltipsRoot = relicCanvas.parent != null ? relicCanvas.parent.Find("RelicEffectTooltips") : null;
            if (effectTooltipsRoot != null)
            {
                Transform oldSetPanel = effectTooltipsRoot.Find("SetEffectTooltipPanel");
                if (oldSetPanel != null && !HasExternalSceneReference(scene, oldSetPanel.gameObject, relicCanvas))
                {
                    Object.DestroyImmediate(oldSetPanel.gameObject);
                }
                Transform oldTransPanel = effectTooltipsRoot.Find("TranscendenceEffectTooltipPanel");
                if (oldTransPanel != null) oldTransPanel.gameObject.SetActive(false);
            }

            // 기존 RelicCanvas 하위에서 TranscendenceRoot는 비활성 상태로 보존, 나머지 옛 패널/기존 RelicWindowRoot 제거
            var toDestroy = new List<GameObject>();
            for (int i = 0; i < relicCanvas.childCount; i++)
            {
                Transform child = relicCanvas.GetChild(i);
                if (child.name == "TranscendenceRoot")
                {
                    child.gameObject.SetActive(false);
                    continue;
                }
                toDestroy.Add(child.gameObject);
            }
            foreach (GameObject old in toDestroy) Object.DestroyImmediate(old);

            // 새 루트 RelicWindowRoot (화면 전체 stretch)
            RectTransform root = CreateStretchRect(relicCanvas, "RelicWindowRoot", uiLayer);

            // 1) 뒤쪽 입력 막기 (투명, raycast)
            RectTransform blocker = CreateStretchRect(root, "InputBlocker", uiLayer);
            Image blockerImg = blocker.gameObject.AddComponent<Image>();
            blockerImg.color = Color.clear;
            blockerImg.raycastTarget = true;

            // 2) 세트 판
            Image setPanelImg = CreateSimpleImage(root, "SetPanel", sprites["Relic_Panel_Set"],
                Layout.PanelSetPos.x, Layout.PanelSetPos.y, Layout.PanelSetSize.x, Layout.PanelSetSize.y, true);
            RectTransform setPanelRt = setPanelImg.rectTransform;
            CreateTitleLabel(setPanelRt, "Title", Layout.SetTitleCenter - Layout.PanelSetPos, 56f, "세트 효과");

            RectTransform setViewport = CreateTopLeftRect(setPanelRt, "Viewport", uiLayer,
                Layout.SetViewportPos.x - Layout.PanelSetPos.x, Layout.SetViewportPos.y - Layout.PanelSetPos.y,
                Layout.SetViewportSize.x, Layout.SetViewportSize.y);
            setViewport.gameObject.AddComponent<RectMask2D>();
            RectTransform setContent = CreateTopLeftRect(setViewport, "Content", uiLayer, 0f, 0f, Layout.SetViewportSize.x, Layout.SetViewportSize.y);

            Image scrollHint = CreateSimpleImage(setPanelRt, "ScrollHint", sprites["Relic_ScrollHint"],
                Layout.SetScrollHintPos.x - Layout.PanelSetPos.x, Layout.SetScrollHintPos.y - Layout.PanelSetPos.y,
                Layout.SetScrollHintSize.x, Layout.SetScrollHintSize.y, false);
            scrollHint.gameObject.SetActive(false);

            // 3) 장착 판(머리돌 포함)
            Image boardPanelImg = CreateSimpleImage(root, "BoardPanel", sprites["Relic_Panel_Board"],
                Layout.PanelBoardPos.x, Layout.PanelBoardPos.y, Layout.PanelBoardSize.x, Layout.PanelBoardSize.y, false);
            RectTransform boardPanelRt = boardPanelImg.rectTransform;

            RectTransform gridUiRt = CreateStretchRect(boardPanelRt, "RelicGridUI", uiLayer);
            // 분해 창이 장착 판을 꺼도 보관함은 계속 갱신돼야 하므로 항상 켜져 있는 창 루트에 붙인다.
            RelicGridUI gridUI = root.gameObject.AddComponent<RelicGridUI>();

            float boardLocalX = Layout.BoardGridOrigin.x - Layout.PanelBoardPos.x;
            float boardLocalY = Layout.BoardGridOrigin.y - Layout.PanelBoardPos.y;
            RectTransform gridContainer = CreateTopLeftRect(gridUiRt, "GridContainer", uiLayer,
                boardLocalX, boardLocalY, Layout.BoardGridSize.x, Layout.BoardGridSize.y);
            GridLayoutGroup boardLayout = gridContainer.gameObject.AddComponent<GridLayoutGroup>();
            boardLayout.cellSize = new Vector2(Layout.BoardCellSize * Layout.DotToPx, Layout.BoardCellSize * Layout.DotToPx);
            boardLayout.spacing = new Vector2((Layout.BoardCellStep - Layout.BoardCellSize) * Layout.DotToPx,
                (Layout.BoardCellStep - Layout.BoardCellSize) * Layout.DotToPx);
            boardLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            boardLayout.constraintCount = 5;
            boardLayout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            boardLayout.startAxis = GridLayoutGroup.Axis.Horizontal;
            boardLayout.childAlignment = TextAnchor.UpperLeft;

            RectTransform placedContainer = CreateTopLeftRect(gridUiRt, "PlacedBlocksContainer", uiLayer,
                boardLocalX, boardLocalY, Layout.BoardGridSize.x, Layout.BoardGridSize.y);
            RectTransform previewContainer = CreateTopLeftRect(gridUiRt, "PreviewContainer", uiLayer,
                boardLocalX, boardLocalY, Layout.BoardGridSize.x, Layout.BoardGridSize.y);

            // 4) 보관함 판 (휠 스크롤 수신 + 6x7 칸 + 쪽 넘김)
            Image storageAreaImg = CreateSimpleImage(root, "StorageArea", sprites["Relic_Panel_Storage"],
                Layout.PanelStoragePos.x, Layout.PanelStoragePos.y, Layout.PanelStorageSize.x, Layout.PanelStorageSize.y, true);
            RectTransform storageArea = storageAreaImg.rectTransform;

            RectTransform blockStorageParent = CreateTopLeftRect(storageArea, "BlockStoragePanel", uiLayer,
                Layout.StorageGridOrigin.x - Layout.PanelStoragePos.x, Layout.StorageGridOrigin.y - Layout.PanelStoragePos.y,
                Layout.StorageGridSize.x, Layout.StorageGridSize.y);
            GridLayoutGroup storageLayout = blockStorageParent.gameObject.AddComponent<GridLayoutGroup>();
            storageLayout.cellSize = new Vector2(Layout.StorageSlotSize * Layout.DotToPx, Layout.StorageSlotSize * Layout.DotToPx);
            storageLayout.spacing = new Vector2((Layout.StorageSlotStep - Layout.StorageSlotSize) * Layout.DotToPx,
                (Layout.StorageSlotStep - Layout.StorageSlotSize) * Layout.DotToPx);
            storageLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            storageLayout.constraintCount = RelicGridUI.StorageColumns;
            storageLayout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            storageLayout.startAxis = GridLayoutGroup.Axis.Horizontal;
            storageLayout.childAlignment = TextAnchor.UpperLeft;

            Button storagePrev = CreatePagerButton(storageArea, "PreviousPageButton", uiLayer, Layout.StoragePrevPos - Layout.PanelStoragePos, sprites, "Prev");
            Button storageNext = CreatePagerButton(storageArea, "NextPageButton", uiLayer, Layout.StorageNextPos - Layout.PanelStoragePos, sprites, "Next");
            TextMeshProUGUI storagePageText = CreateTitleLabel(storageArea, "PageText", Layout.StoragePageCenter - Layout.PanelStoragePos, 27f, "1 / 1");

            // 5) 장착 수 점 15개
            RectTransform pipsRoot = CreateStretchRect(root, "EquippedCountPips", uiLayer);
            var equippedPips = new Image[15];
            for (int i = 0; i < 15; i++)
            {
                equippedPips[i] = CreateSimpleImage(pipsRoot, $"Pip_{i + 1}", sprites["Relic_Pip_Off"],
                    Layout.EquippedPipsOrigin.x + Layout.EquippedPipStepX * i, Layout.EquippedPipsOrigin.y,
                    Layout.PipSize.x, Layout.PipSize.y, false);
            }

            // 6) 분해 버튼 & 정렬 버튼
            Button dismantleBtn = CreateSpriteButton(root, "DismantleButton", uiLayer,
                Layout.DismantleButtonPos, Layout.SquareButtonSize,
                sprites["Relic_Button_Dismantle"], sprites["Relic_Button_Dismantle_Hover"], null, sprites["Relic_Button_Dismantle_On"],
                out RelicWindowButtonVisual dismantleBtnVis);
            Button sortBtn = CreateSpriteButton(root, "SortButton", uiLayer,
                Layout.SortButtonPos, Layout.SquareButtonSize,
                sprites["Relic_Button_Sort"], sprites["Relic_Button_Sort_Hover"], null, null,
                out RelicWindowButtonVisual sortBtnVis);

            // 7) 분해 판(세트·장착 판 자리를 함께 쓴다)
            RelicDismantlePanel dismantlePanel = BuildDismantlePanel(
                root, uiLayer, sprites, boldFont, regularFont,
                new[] { setPanelImg.gameObject, boardPanelImg.gameObject });

            // 8) 투명 덮개(바깥을 누르면 닫힘) -> 필터 버튼 -> 필터 창. 화면은 어둡게 하지 않는다.
            RectTransform filterBackdrop = CreateStretchRect(root, "FilterBackdrop", uiLayer);
            Image filterDim = filterBackdrop.gameObject.AddComponent<Image>();
            filterDim.color = Color.clear;
            filterDim.raycastTarget = true;
            Button filterDismiss = filterBackdrop.gameObject.AddComponent<Button>();
            filterDismiss.transition = Selectable.Transition.None;
            filterDismiss.navigation = new Navigation { mode = Navigation.Mode.None };
            filterBackdrop.gameObject.SetActive(false);

            Button filterBtn = CreateSpriteButton(root, "FilterButton", uiLayer,
                Layout.FilterButtonPos, Layout.FilterButtonSize,
                sprites["Relic_Button_Filter"], sprites["Relic_Button_Filter_Hover"], null, sprites["Relic_Button_Filter_Open"],
                out RelicWindowButtonVisual filterBtnVis);
            TextMeshProUGUI filterBtnLabel = CreateLabel((RectTransform)filterBtn.transform, "Label", boldFont, 24f, MainTextColor,
                TextAlignmentOptions.Center,
                new Vector2((Layout.FilterButtonLabelCenter.x - Layout.FilterButtonPos.x) * Layout.DotToPx,
                    -(Layout.FilterButtonLabelCenter.y - Layout.FilterButtonPos.y) * Layout.DotToPx),
                new Vector2(RelicWindowLayout.FilterButtonLabelMaxWidthPx, 36f), new Vector2(0.5f, 0.5f), "전체");

            RectTransform filterPanel = BuildFilterPanel(root, uiLayer, sprites, boldFont);

            // 9) 유물 설명창 -> 세트 툴팁 (가장 위)
            RelicTooltip relicTooltip = BuildDescriptionArea(root, uiLayer, sprites, boldFont, regularFont);
            RelicEffectTooltip setEffectTooltip = BuildSetEffectTooltip(root, uiLayer, sprites, boldFont, regularFont);

            // RelicTooltip에 세트/초월 툴팁 연결
            var tooltipSo = new SerializedObject(relicTooltip);
            tooltipSo.FindProperty("setEffectTooltip").objectReferenceValue = setEffectTooltip;
            tooltipSo.FindProperty("transcendenceEffectTooltip").objectReferenceValue = existingTranscendenceTooltip;
            tooltipSo.ApplyModifiedPropertiesWithoutUndo();

            // RelicGridUI 참조 연결
            GameObject slotCellPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotCellPrefabPath);
            GameObject storageSlotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StorageSlotPrefabPath);
            GameObject draggablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DraggablePrefabPath);
            GameObject setEntryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SetEntryPrefabPath);

            var gridSo = new SerializedObject(gridUI);
            gridSo.FindProperty("slotCellPrefab").objectReferenceValue = slotCellPrefab;
            gridSo.FindProperty("gridRoot").objectReferenceValue = gridContainer;
            gridSo.FindProperty("placedBlocksContainer").objectReferenceValue = placedContainer;
            gridSo.FindProperty("previewContainer").objectReferenceValue = previewContainer;
            gridSo.FindProperty("draggableBlockPrefab").objectReferenceValue = draggablePrefab;
            gridSo.FindProperty("rootCanvas").objectReferenceValue = relicCanvas.GetComponentInParent<Canvas>(true);
            gridSo.FindProperty("blockStorageParent").objectReferenceValue = blockStorageParent;
            gridSo.FindProperty("storageSlotPrefab").objectReferenceValue = storageSlotPrefab;
            gridSo.FindProperty("storageDismantleButton").objectReferenceValue = dismantleBtn;
            gridSo.FindProperty("dismantlePanel").objectReferenceValue = dismantlePanel;
            gridSo.FindProperty("storageSortButton").objectReferenceValue = sortBtn;
            gridSo.FindProperty("useWindowLayout").boolValue = true;
            gridSo.FindProperty("storagePanelRoot").objectReferenceValue = storageArea;
            gridSo.FindProperty("previousPageButton").objectReferenceValue = storagePrev;
            gridSo.FindProperty("nextPageButton").objectReferenceValue = storageNext;
            gridSo.FindProperty("pageText").objectReferenceValue = storagePageText;
            gridSo.FindProperty("equippedCountPipsRoot").objectReferenceValue = pipsRoot;
            SerializedProperty pipsProp = gridSo.FindProperty("equippedCountPips");
            pipsProp.arraySize = equippedPips.Length;
            for (int i = 0; i < equippedPips.Length; i++)
                pipsProp.GetArrayElementAtIndex(i).objectReferenceValue = equippedPips[i];
            gridSo.FindProperty("pipOnSprite").objectReferenceValue = sprites["Relic_Pip_On"];
            gridSo.FindProperty("pipOffSprite").objectReferenceValue = sprites["Relic_Pip_Off"];
            gridSo.FindProperty("windowFilterButton").objectReferenceValue = filterBtn;
            gridSo.FindProperty("windowFilterButtonLabel").objectReferenceValue = filterBtnLabel;
            gridSo.FindProperty("windowFilterButtonVisual").objectReferenceValue = filterBtnVis;
            gridSo.FindProperty("windowFilterBackdrop").objectReferenceValue = filterBackdrop;
            gridSo.FindProperty("windowFilterPanel").objectReferenceValue = filterPanel;
            SerializedProperty filterArtProp = gridSo.FindProperty("windowFilterArt");
            filterArtProp.FindPropertyRelative("filterBaseAll").objectReferenceValue = sprites["Relic_FilterBase_All"];
            filterArtProp.FindPropertyRelative("filterRowOn").objectReferenceValue = sprites["Relic_FilterRow_On"];
            filterArtProp.FindPropertyRelative("filterRowHover").objectReferenceValue = sprites["Relic_FilterRow_Hover"];
            filterArtProp.FindPropertyRelative("filterTabOn").objectReferenceValue = sprites["Relic_FilterTab_On"];
            filterArtProp.FindPropertyRelative("filterTabOff").objectReferenceValue = sprites["Relic_FilterTab_Off"];
            filterArtProp.FindPropertyRelative("filterTabHover").objectReferenceValue = sprites["Relic_FilterTab_Hover"];
            SerializedProperty kwIconsProp = filterArtProp.FindPropertyRelative("keywordIcons");
            RelicKeyword[] orderedKeywords = RelicWindowTextUtility.OrderedFilterKeywords;
            kwIconsProp.arraySize = orderedKeywords.Length;
            for (int i = 0; i < orderedKeywords.Length; i++)
            {
                string spriteName = "Relic_FilterKeyword_" + orderedKeywords[i];
                if (!sprites.TryGetValue(spriteName, out Sprite kwSprite) || kwSprite == null)
                    throw new InvalidOperationException($"효과 필터 아이콘 누락: {spriteName}");
                kwIconsProp.GetArrayElementAtIndex(i).objectReferenceValue = kwSprite;
            }
            gridSo.FindProperty("dismantleButtonVisual").objectReferenceValue = dismantleBtnVis;
            gridSo.FindProperty("sortButtonVisual").objectReferenceValue = sortBtnVis;
            gridSo.FindProperty("influenceUpSprite").objectReferenceValue = sprites["Relic_Influence_Up"];
            gridSo.FindProperty("influenceDownSprite").objectReferenceValue = sprites["Relic_Influence_Down"];
            gridSo.FindProperty("influenceSilenceSprite").objectReferenceValue = sprites["Relic_Influence_Silence"];
            gridSo.FindProperty("influenceCenterSprite").objectReferenceValue = sprites["Relic_Influence_Center"];
            gridSo.FindProperty("windowBoldFont").objectReferenceValue = boldFont;
            gridSo.ApplyModifiedPropertiesWithoutUndo();

            // GameSceneUIRefs 참조 갱신
            var refsSo = new SerializedObject(refs);
            refsSo.FindProperty("relicGridUI").objectReferenceValue = gridUI;
            refsSo.FindProperty("relicTooltip").objectReferenceValue = relicTooltip;
            refsSo.FindProperty("relicSetEffectStatusPanel").objectReferenceValue = setContent;
            refsSo.FindProperty("relicEffectStatusEntryPrefab").objectReferenceValue = setEntryPrefab;
            refsSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(refs);
        }

        private static RelicTooltip BuildDescriptionArea(
            RectTransform root, int uiLayer, Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont, TMP_FontAsset regularFont)
        {
            RectTransform descArea = CreateStretchRect(root, "DescArea", uiLayer);
            RelicTooltip tooltip = descArea.gameObject.AddComponent<RelicTooltip>();

            // 창 하나로 떠 있는 설명창. 마우스 입력을 가로채지 않는다.
            RectTransform contentRoot = CreateTopLeftRect(descArea, "Content", uiLayer, 230f, 60f,
                RelicWindowLayout.TipWidthDots, RelicWindowLayout.TipMinHeightDots);
            CanvasGroup contentGroup = contentRoot.gameObject.AddComponent<CanvasGroup>();
            contentGroup.interactable = false;
            contentGroup.blocksRaycasts = false;
            Image background = CreateStretchRect(contentRoot, "Background", uiLayer).gameObject.AddComponent<Image>();
            background.sprite = sprites["Relic_Tooltip_Set"];
            background.type = Image.Type.Sliced;
            background.raycastTarget = false;

            Image iconFrame = CreateSimpleImage(contentRoot, "IconFrame", sprites["Relic_Icon_Common"], 9f, 9f, 22f, 22f, false);
            Image itemIcon = CreateCenteredIcon(iconFrame.rectTransform, "ItemIcon", RelicWindowLayout.DescIconSizePx);

            TextMeshProUGUI nameText = CreateLabel(contentRoot, "NameText", boldFont, 36f, MainTextColor, TextAlignmentOptions.MidlineLeft,
                new Vector2(35f * Layout.DotToPx, -14f * Layout.DotToPx),
                new Vector2(RelicWindowLayout.DescNameMaxWidthPx, 48f), new Vector2(0f, 0.5f));
            TextMeshProUGUI subtitleText = CreateLabel(contentRoot, "SubtitleText", regularFont, 24f, RelicWindowTextUtility.RarityCommonColor, TextAlignmentOptions.MidlineLeft,
                new Vector2(35f * Layout.DotToPx, -21.5f * Layout.DotToPx),
                new Vector2(RelicWindowLayout.DescNameMaxWidthPx, 36f), new Vector2(0f, 0.5f));

            var levelPips = new Image[7];
            for (int i = 0; i < 7; i++)
                levelPips[i] = CreateSimpleImage(contentRoot, $"LevelPip_{i + 1}", sprites["Relic_Pip_Off"], 35f + 7f * i, 26f, 5f, 5f, false);

            CreateSolidRect(contentRoot, "Divider", DividerColor, 9f, 35f, 94f, 1f);

            float defaultDescHeightPx = 4f * RelicWindowLayout.DescLineStepPx;
            RectTransform descViewport = CreateTopLeftRect(contentRoot, "DescViewport", uiLayer,
                9f, RelicWindowLayout.TipDescTopDots, 94f, defaultDescHeightPx / Layout.DotToPx);
            descViewport.gameObject.AddComponent<RectMask2D>();

            TextMeshProUGUI descText = CreateLabel(descViewport, "DescriptionText", regularFont, 24f, new Color32(0xE6, 0xDC, 0xCB, 0xFF),
                TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(RelicWindowLayout.DescWidthPx, defaultDescHeightPx), new Vector2(0f, 1f));
            descText.enableWordWrapping = true;
            descText.lineSpacing = RelicWindowTextUtility.LineSpacing24To36;

            // 영향 격자 섹션
            RectTransform influenceSection = CreateTopLeftRect(contentRoot, "InfluenceSection", uiLayer, 0f, RelicWindowLayout.TipGridMinTopDots, RelicWindowLayout.TipWidthDots, RelicWindowLayout.TipGrid5Dots);
            RectTransform grid3 = BuildInfluenceGrid(influenceSection, "Grid3x3", uiLayer, boldFont, new Vector2(9f, 0f), 3, 8f, 1f);
            RectTransform grid5 = BuildInfluenceGrid(influenceSection, "Grid5x5", uiLayer, boldFont, new Vector2(9f, 0f), 5, 7f, 1f);
            grid5.gameObject.SetActive(false);

            RectTransform legend = CreateTopLeftRect(influenceSection, "Legend", uiLayer,
                RelicWindowLayout.TipLegend3XDots, RelicWindowLayout.TipLegendYDots, 48f, 18f);
            CreateSolidRect(legend, "UpSwatch", new Color32(0x1F, 0x5A, 0x38, 0xFF), 0f, 0f, 5f, 5f);
            TextMeshProUGUI upLabel = CreateLabel(legend, "UpLabel", regularFont, 24f, new Color32(0x9F, 0xF0, 0xB8, 0xFF), TextAlignmentOptions.MidlineLeft,
                new Vector2(8f * Layout.DotToPx, -2.5f * Layout.DotToPx), new Vector2(40f * Layout.DotToPx, 32f), new Vector2(0f, 0.5f), "레벨 상승");
            CreateSolidRect(legend, "DownSwatch", new Color32(0x6A, 0x24, 0x28, 0xFF), 0f, 11f, 5f, 5f);
            TextMeshProUGUI downLabel = CreateLabel(legend, "DownLabel", regularFont, 24f, new Color32(0xFF, 0xA8, 0xA0, 0xFF), TextAlignmentOptions.MidlineLeft,
                new Vector2(8f * Layout.DotToPx, -13.5f * Layout.DotToPx), new Vector2(40f * Layout.DotToPx, 32f), new Vector2(0f, 0.5f), "레벨 하락");

            contentRoot.gameObject.SetActive(false);

            var so = new SerializedObject(tooltip);
            so.FindProperty("tooltipPanel").objectReferenceValue = descArea.gameObject;
            so.FindProperty("useFixedWindowPanel").boolValue = true;
            so.FindProperty("windowContentRoot").objectReferenceValue = contentRoot.gameObject;
            so.FindProperty("windowBackground").objectReferenceValue = background;
            so.FindProperty("windowIconFrame").objectReferenceValue = iconFrame;
            SerializedProperty framesProp = so.FindProperty("windowIconFrames");
            framesProp.arraySize = 5;
            framesProp.GetArrayElementAtIndex(0).objectReferenceValue = sprites["Relic_Icon_Common"];
            framesProp.GetArrayElementAtIndex(1).objectReferenceValue = sprites["Relic_Icon_Uncommon"];
            framesProp.GetArrayElementAtIndex(2).objectReferenceValue = sprites["Relic_Icon_Rare"];
            framesProp.GetArrayElementAtIndex(3).objectReferenceValue = sprites["Relic_Icon_Epic"];
            framesProp.GetArrayElementAtIndex(4).objectReferenceValue = sprites["Relic_Icon_Legendary"];
            so.FindProperty("windowItemImage").objectReferenceValue = itemIcon;
            so.FindProperty("windowNameText").objectReferenceValue = nameText;
            so.FindProperty("windowSubtitleText").objectReferenceValue = subtitleText;
            SerializedProperty pipsProp = so.FindProperty("windowLevelPips");
            pipsProp.arraySize = 7;
            for (int i = 0; i < 7; i++) pipsProp.GetArrayElementAtIndex(i).objectReferenceValue = levelPips[i];
            so.FindProperty("windowPipOnSprite").objectReferenceValue = sprites["Relic_Pip_On"];
            so.FindProperty("windowPipOffSprite").objectReferenceValue = sprites["Relic_Pip_Off"];
            so.FindProperty("windowDescriptionViewport").objectReferenceValue = descViewport;
            so.FindProperty("windowDescriptionText").objectReferenceValue = descText;
            so.FindProperty("windowInfluenceSectionRoot").objectReferenceValue = influenceSection.gameObject;
            so.FindProperty("windowInfluenceGrid3Root").objectReferenceValue = grid3;
            so.FindProperty("windowInfluenceGrid5Root").objectReferenceValue = grid5;
            so.FindProperty("windowInfluenceCenter3Sprite").objectReferenceValue = sprites["Relic_InfluenceCell_Center3"];
            so.FindProperty("windowInfluenceCenter5Sprite").objectReferenceValue = sprites["Relic_InfluenceCell_Center5"];
            so.FindProperty("windowInfluenceEmpty3Sprite").objectReferenceValue = sprites["Relic_InfluenceCell_Empty3"];
            so.FindProperty("windowInfluenceEmpty5Sprite").objectReferenceValue = sprites["Relic_InfluenceCell_Empty5"];
            so.FindProperty("windowLegendRoot").objectReferenceValue = legend;
            so.FindProperty("windowLegendUpText").objectReferenceValue = upLabel;
            so.FindProperty("windowLegendDownText").objectReferenceValue = downLabel;
            so.FindProperty("windowBoldFont").objectReferenceValue = boldFont;
            so.ApplyModifiedPropertiesWithoutUndo();

            return tooltip;
        }

        private static RectTransform BuildInfluenceGrid(
            RectTransform parent, string name, int uiLayer, TMP_FontAsset boldFont,
            Vector2 posDots, int count, float cellDots, float gapDots)
        {
            float totalDots = count * cellDots + (count - 1) * gapDots;
            RectTransform grid = CreateTopLeftRect(parent, name, uiLayer, posDots.x, posDots.y, totalDots, totalDots);
            float stepDots = cellDots + gapDots;
            for (int i = 0; i < count * count; i++)
            {
                int col = i % count;
                int row = i / count;
                Image cell = CreateSolidRect(grid, $"Cell_{i}", Color.white,
                    col * stepDots, row * stepDots, cellDots, cellDots);
                TextMeshProUGUI lbl = CreateLabel(cell.rectTransform, "Label", boldFont, 24f, Color.white, TextAlignmentOptions.Center,
                    new Vector2(cellDots * 0.5f * Layout.DotToPx, -(cellDots * 0.5f) * Layout.DotToPx),
                    new Vector2(cellDots * Layout.DotToPx, cellDots * Layout.DotToPx), new Vector2(0.5f, 0.5f));
                lbl.gameObject.SetActive(false);
                // 아이콘은 정수 px에 놓는다(칸 안 여백이 홀수면 왼쪽·위를 1px 작게)
                float padPx = Mathf.Floor((cellDots * Layout.DotToPx - 32f) * 0.5f);
                Image centerIcon = CreateTopLeftImagePx(cell.rectTransform, "CenterIcon", null, padPx, padPx, 32f, 32f, false);
                centerIcon.material = iconMaterial;
                centerIcon.enabled = false;
            }
            return grid;
        }

        private static RelicDismantlePanel BuildDismantlePanel(
            RectTransform root, int uiLayer, Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont, TMP_FontAsset regularFont, GameObject[] replacedPanels)
        {
            Image panelImg = CreateSimpleImage(root, "DismantlePanel", sprites["Relic_Panel_Dismantle"],
                Layout.PanelDismantlePos.x, Layout.PanelDismantlePos.y, Layout.PanelDismantleSize.x, Layout.PanelDismantleSize.y, true);
            RectTransform panelRt = panelImg.rectTransform;
            RelicDismantlePanel panel = panelRt.gameObject.AddComponent<RelicDismantlePanel>();

            // 쪽 넘김
            Button prevBtn = CreatePagerButton(panelRt, "PreviousPageButton", uiLayer, Layout.DismantlePrevPos - Layout.PanelDismantlePos, sprites, "Prev");
            Button nextBtn = CreatePagerButton(panelRt, "NextPageButton", uiLayer, Layout.DismantleNextPos - Layout.PanelDismantlePos, sprites, "Next");
            Vector2 pageCenter = Layout.DismantlePageCenter - Layout.PanelDismantlePos;
            TextMeshProUGUI pageText = CreateLabel(panelRt, "PageText", boldFont, 24f, MainTextColor, TextAlignmentOptions.Center,
                new Vector2(pageCenter.x * Layout.DotToPx, -pageCenter.y * Layout.DotToPx), new Vector2(23f * Layout.DotToPx, 36f), new Vector2(0.5f, 0.5f), "1 / 1");

            // 예상 획득 골드 (오른쪽 끝 기준)
            float goldRightX = (Layout.DismantleGoldRightCenter.x - Layout.PanelDismantlePos.x) * Layout.DotToPx;
            float goldCenterY = -(Layout.DismantleGoldRightCenter.y - Layout.PanelDismantlePos.y) * Layout.DotToPx;
            TextMeshProUGUI goldAmount = CreateLabel(panelRt, "ExpectedGoldAmount", boldFont, 24f, GoldActiveColor,
                TextAlignmentOptions.MidlineRight, new Vector2(goldRightX, goldCenterY), new Vector2(400f, 48f), new Vector2(1f, 0.5f), "0 G");
            TextMeshProUGUI goldLabel = CreateLabel(panelRt, "ExpectedGoldLabel", regularFont, 24f, GoldLabelColor,
                TextAlignmentOptions.MidlineRight, new Vector2(goldRightX - 100f, goldCenterY), new Vector2(360f, 36f), new Vector2(1f, 0.5f), "예상 획득 골드");

            // 닫기 버튼
            Button closeBtn = CreateSpriteButton(panelRt, "CloseButton", uiLayer,
                Layout.CloseButtonPos - Layout.PanelDismantlePos, Layout.SquareButtonSize,
                sprites["Relic_Button_Close"], sprites["Relic_Button_Close_Hover"], null, null, out _);

            // 40개 재사용 슬롯 (8x5)
            RectTransform slotsRoot = CreateStretchRect(panelRt, "SlotsRoot", uiLayer);
            GameObject slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DismantleSlotPrefabPath);
            var reusableSlots = new GameObject[RelicWindowLayout.DismantleSlotsPerPage];
            for (int i = 0; i < reusableSlots.Length; i++)
            {
                GameObject slot = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab, slotsRoot);
                slot.name = $"DismantleSlot_{i + 1}";
                RectTransform slotRt = (RectTransform)slot.transform;
                float sx = Layout.DismantleSlotOrigin.x + (i % RelicWindowLayout.DismantleColumns) * Layout.DismantleSlotStep - Layout.PanelDismantlePos.x;
                float sy = Layout.DismantleSlotOrigin.y + (i / RelicWindowLayout.DismantleColumns) * Layout.DismantleSlotStep - Layout.PanelDismantlePos.y;
                slotRt.anchorMin = slotRt.anchorMax = new Vector2(0f, 1f);
                slotRt.pivot = new Vector2(0f, 1f);
                slotRt.anchoredPosition = new Vector2(sx * Layout.DotToPx, -sy * Layout.DotToPx);
                slotRt.sizeDelta = new Vector2(Layout.BoardCellSize * Layout.DotToPx, Layout.BoardCellSize * Layout.DotToPx);
                PrefabUtility.RecordPrefabInstancePropertyModifications(slotRt);
                reusableSlots[i] = slot;
            }

            // 빈 상태 안내
            RectTransform emptyHint = CreateStretchRect(panelRt, "EmptyHint", uiLayer);
            TextMeshProUGUI eh1 = CreateLabel(emptyHint, "Line1", boldFont, 24f, EmptyDismantleColor, TextAlignmentOptions.Center,
                new Vector2((Layout.DismantleEmptyLine1Center.x - Layout.PanelDismantlePos.x) * Layout.DotToPx,
                    -(Layout.DismantleEmptyLine1Center.y - Layout.PanelDismantlePos.y) * Layout.DotToPx),
                new Vector2(180f * Layout.DotToPx, 36f), new Vector2(0.5f, 0.5f), "보관함의 유물을 끌어다 놓거나");
            TextMeshProUGUI eh2 = CreateLabel(emptyHint, "Line2", boldFont, 24f, EmptyDismantleColor, TextAlignmentOptions.Center,
                new Vector2((Layout.DismantleEmptyLine2Center.x - Layout.PanelDismantlePos.x) * Layout.DotToPx,
                    -(Layout.DismantleEmptyLine2Center.y - Layout.PanelDismantlePos.y) * Layout.DotToPx),
                new Vector2(180f * Layout.DotToPx, 36f), new Vector2(0.5f, 0.5f), "오른쪽 클릭하면 여기에 담깁니다");

            // 하단 버튼 3개 + 드롭다운
            Button bulkBtn = CreateLabeledSpriteButton(panelRt, "BulkStageButton", uiLayer, boldFont, "일괄 등록",
                Layout.BulkButtonPos - Layout.PanelDismantlePos, Layout.BulkButtonSize,
                sprites["Relic_Button_Bulk"], sprites["Relic_Button_Bulk_Hover"], sprites["Relic_Button_Bulk_Off"],
                MainTextColor, DisabledTextColor, out RelicWindowButtonVisual bulkVis);
            Button resetBtn = CreateLabeledSpriteButton(panelRt, "ResetButton", uiLayer, boldFont, "초기화",
                Layout.ResetButtonPos - Layout.PanelDismantlePos, Layout.ResetButtonSize,
                sprites["Relic_Button_Reset"], sprites["Relic_Button_Reset_Hover"], sprites["Relic_Button_Reset_Off"],
                MainTextColor, DisabledTextColor, out RelicWindowButtonVisual resetVis);
            Button salvageBtn = CreateLabeledSpriteButton(panelRt, "DismantleButton", uiLayer, boldFont, "분해",
                Layout.SalvageButtonPos - Layout.PanelDismantlePos, Layout.SalvageButtonSize,
                sprites["Relic_Button_Salvage"], sprites["Relic_Button_Salvage_Hover"], sprites["Relic_Button_Salvage_Off"],
                SalvageTextColor, DisabledTextColor, out RelicWindowButtonVisual salvageVis);

            TMP_Dropdown dropdown = CreateDismantleDropdown(panelRt, uiLayer, sprites, boldFont, out RelicWindowButtonVisual ddVis);

            panelRt.gameObject.SetActive(false);

            var so = new SerializedObject(panel);
            so.FindProperty("slotParent").objectReferenceValue = slotsRoot;
            so.FindProperty("dismantleButton").objectReferenceValue = salvageBtn;
            so.FindProperty("resetButton").objectReferenceValue = resetBtn;
            so.FindProperty("maxRarityDropdown").objectReferenceValue = dropdown;
            so.FindProperty("bulkStageButton").objectReferenceValue = bulkBtn;
            so.FindProperty("expectedGoldText").objectReferenceValue = goldAmount;
            so.FindProperty("emptyHint").objectReferenceValue = emptyHint.gameObject;
            SerializedProperty repProp = so.FindProperty("replacedPanels");
            repProp.arraySize = replacedPanels.Length;
            for (int i = 0; i < replacedPanels.Length; i++) repProp.GetArrayElementAtIndex(i).objectReferenceValue = replacedPanels[i];
            so.FindProperty("slotsPerPage").intValue = RelicWindowLayout.DismantleSlotsPerPage;
            so.FindProperty("useWindowStyle").boolValue = true;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("previousPageButton").objectReferenceValue = prevBtn;
            so.FindProperty("nextPageButton").objectReferenceValue = nextBtn;
            so.FindProperty("pageText").objectReferenceValue = pageText;
            SerializedProperty slotsProp = so.FindProperty("reusableSlots");
            slotsProp.arraySize = reusableSlots.Length;
            for (int i = 0; i < reusableSlots.Length; i++) slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = reusableSlots[i];
            so.FindProperty("expectedGoldLabelText").objectReferenceValue = goldLabel;
            so.FindProperty("expectedGoldAmountText").objectReferenceValue = goldAmount;
            so.FindProperty("emptyHintLine1").objectReferenceValue = eh1;
            so.FindProperty("emptyHintLine2").objectReferenceValue = eh2;
            so.FindProperty("dismantleButtonVisual").objectReferenceValue = salvageVis;
            so.FindProperty("resetButtonVisual").objectReferenceValue = resetVis;
            so.FindProperty("bulkStageButtonVisual").objectReferenceValue = bulkVis;
            so.FindProperty("dropdownButtonVisual").objectReferenceValue = ddVis;
            so.ApplyModifiedPropertiesWithoutUndo();

            return panel;
        }

        private static TMP_Dropdown CreateDismantleDropdown(
            RectTransform panelRt, int uiLayer, Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont, out RelicWindowButtonVisual visual)
        {
            Vector2 localPos = Layout.DropdownPos - Layout.PanelDismantlePos;
            RectTransform ddRt = CreateTopLeftRect(panelRt, "MaxRarityDropdown", uiLayer,
                localPos.x, localPos.y, Layout.DropdownSize.x, Layout.DropdownSize.y);
            Image bg = ddRt.gameObject.AddComponent<Image>();
            bg.sprite = sprites["Relic_Dropdown"];
            bg.type = Image.Type.Simple;
            bg.preserveAspect = true;
            bg.color = Color.white;

            TMP_Dropdown dd = ddRt.gameObject.AddComponent<TMP_Dropdown>();
            dd.targetGraphic = bg;
            dd.transition = Selectable.Transition.None;
            dd.navigation = new Navigation { mode = Navigation.Mode.None };
            dd.alphaFadeSpeed = 0f;

            TextMeshProUGUI caption = CreateLabel(ddRt, "Label", boldFont, 24f, MainTextColor, TextAlignmentOptions.Center,
                new Vector2((Layout.DropdownLabelCenterX - Layout.DropdownPos.x) * Layout.DotToPx, -(Layout.DismantleBottomLabelCenterY - Layout.DropdownPos.y) * Layout.DotToPx),
                new Vector2(44f * Layout.DotToPx, 36f), new Vector2(0.5f, 0.5f), "일반 이하");
            dd.captionText = caption;

            // 목록은 단추 위쪽으로 펼친다.
            RectTransform template = CreateTopLeftRect(ddRt, "Template", uiLayer,
                Layout.DropdownListPos.x - Layout.DropdownPos.x,
                Layout.DropdownListPos.y - Layout.DropdownPos.y,
                Layout.DropdownListSize.x, Layout.DropdownListSize.y);
            Image listBg = template.gameObject.AddComponent<Image>();
            listBg.sprite = sprites["Relic_Dropdown_List"];
            listBg.type = Image.Type.Simple;
            listBg.preserveAspect = true;
            listBg.color = Color.white;

            ScrollRect sr = template.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Clamped;

            // 5줄: 목록 그림(외곽선 포함) 기준 뷰포트 (4,4) 56x65, 항목 56x13
            RectTransform viewport = CreateTopLeftRect(template, "Viewport", uiLayer, 4f, 4f, 56f, 65f);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = CreateTopLeftRect(viewport, "Content", uiLayer, 0f, 0f, 56f, 65f);
            sr.viewport = viewport;
            sr.content = content;

            RectTransform itemRt = CreateTopLeftRect(content, "Item", uiLayer, 0f, 0f, 56f, 13f);
            Toggle itemToggle = itemRt.gameObject.AddComponent<Toggle>();
            itemToggle.transition = Selectable.Transition.ColorTint;
            itemToggle.navigation = new Navigation { mode = Navigation.Mode.None };

            Image itemBg = itemRt.gameObject.AddComponent<Image>();
            itemBg.color = Color.white;
            itemBg.raycastTarget = true;
            var colors = itemToggle.colors;
            colors.normalColor = new Color(DropdownHighlightColor.r / 255f, DropdownHighlightColor.g / 255f, DropdownHighlightColor.b / 255f, 0f);
            colors.highlightedColor = DropdownHighlightColor;
            colors.pressedColor = DropdownHighlightColor;
            colors.selectedColor = DropdownHighlightColor;
            colors.fadeDuration = 0f;
            itemToggle.colors = colors;
            itemToggle.targetGraphic = itemBg;

            Image checkmark = CreateSolidRect(itemRt, "Item Checkmark", DropdownHighlightColor, 0f, 0f, 56f, 13f);
            itemToggle.graphic = checkmark;

            TextMeshProUGUI itemLabel = CreateLabel(itemRt, "Item Label", boldFont, 24f, Color.white, TextAlignmentOptions.Center,
                new Vector2(28f * Layout.DotToPx, -6.5f * Layout.DotToPx), new Vector2(54f * Layout.DotToPx, 36f), new Vector2(0.5f, 0.5f), "일반 이하");
            itemLabel.richText = true;

            dd.template = template;
            dd.itemText = itemLabel;
            template.gameObject.SetActive(false);

            visual = ddRt.gameObject.AddComponent<RelicWindowButtonVisual>();
            var visSo = new SerializedObject(visual);
            visSo.FindProperty("targetImage").objectReferenceValue = bg;
            visSo.FindProperty("selectable").objectReferenceValue = dd;
            visSo.FindProperty("normalSprite").objectReferenceValue = sprites["Relic_Dropdown"];
            visSo.FindProperty("hoverSprite").objectReferenceValue = sprites["Relic_Dropdown_Hover"];
            visSo.FindProperty("openSprite").objectReferenceValue = sprites["Relic_Dropdown_Open"];
            visSo.ApplyModifiedPropertiesWithoutUndo();

            return dd;
        }

        private static RectTransform BuildFilterPanel(
            RectTransform root, int uiLayer, Dictionary<string, Sprite> sprites, TMP_FontAsset boldFont)
        {
            Image panelImg = CreateSimpleImage(root, "FilterPanel", sprites["Relic_Panel_Filter"],
                Layout.PanelFilterPos.x, Layout.PanelFilterPos.y, Layout.PanelFilterSize.x, Layout.PanelFilterSize.y, true);
            RectTransform panelRt = panelImg.rectTransform;

            Color32 tabSelectedColor = new Color32(0xB6, 0xFB, 0xFF, 0xFF);
            BuildFilterTab(panelRt, "SetTab", uiLayer, sprites["Relic_FilterTab_On"], boldFont,
                Layout.FilterSetTabPos - Layout.PanelFilterPos, Layout.FilterTabSize,
                Layout.FilterSetTabLabelCenter - Layout.FilterSetTabPos, tabSelectedColor, "세트");
            BuildFilterTab(panelRt, "EffectTab", uiLayer, sprites["Relic_FilterTab_Off"], boldFont,
                Layout.FilterEffectTabPos - Layout.PanelFilterPos, Layout.FilterTabSize,
                Layout.FilterEffectTabLabelCenter - Layout.FilterEffectTabPos, MainTextColor, "효과");

            RectTransform viewport = CreateTopLeftRect(panelRt, "Viewport", uiLayer,
                Layout.FilterViewportPos.x - Layout.PanelFilterPos.x, Layout.FilterViewportPos.y - Layout.PanelFilterPos.y,
                Layout.FilterViewportSize.x, Layout.FilterViewportSize.y);
            viewport.gameObject.AddComponent<RectMask2D>();
            CreateTopLeftRect(viewport, "Content", uiLayer, 0f, 0f, Layout.FilterViewportSize.x, Layout.FilterViewportSize.y);

            Image scrollHint = CreateSimpleImage(panelRt, "ScrollHint", sprites["Relic_ScrollHint"],
                Layout.FilterScrollHintPos.x - Layout.PanelFilterPos.x, Layout.FilterScrollHintPos.y - Layout.PanelFilterPos.y,
                Layout.FilterScrollHintSize.x, Layout.FilterScrollHintSize.y, false);
            scrollHint.gameObject.SetActive(false);

            panelRt.gameObject.SetActive(false);
            return panelRt;
        }

        private static void BuildFilterTab(
            RectTransform panelRt, string name, int uiLayer, Sprite initialSprite, TMP_FontAsset boldFont,
            Vector2 localPosDots, Vector2 sizeDots, Vector2 labelCenterLocalDots, Color32 textColor, string labelText)
        {
            Image tabImg = CreateSimpleImage(panelRt, name, initialSprite,
                localPosDots.x, localPosDots.y, sizeDots.x, sizeDots.y, true);
            Button tabBtn = tabImg.gameObject.AddComponent<Button>();
            tabBtn.targetGraphic = tabImg;
            tabBtn.transition = Selectable.Transition.None;
            tabBtn.navigation = new Navigation { mode = Navigation.Mode.None };

            CreateLabel(tabImg.rectTransform, "Label", boldFont, 24f, textColor, TextAlignmentOptions.Center,
                new Vector2(labelCenterLocalDots.x * Layout.DotToPx, -labelCenterLocalDots.y * Layout.DotToPx),
                new Vector2((sizeDots.x - 4f) * Layout.DotToPx, 36f), new Vector2(0.5f, 0.5f), labelText);
        }

        private static RelicEffectTooltip BuildSetEffectTooltip(
            RectTransform root, int uiLayer, Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont, TMP_FontAsset regularFont)
        {
            // 바탕 그림은 바깥 외곽선 2도트를 포함한다.
            RectTransform ttRt = CreateTopLeftRect(root, "SetEffectTooltip", uiLayer, 0f, 0f,
                RelicWindowLayout.SetTooltipTotalWidthDots, 64f);
            ttRt.pivot = new Vector2(0f, 1f);
            CanvasGroup cg = ttRt.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            // 배경 Tooltip_Set Sliced(5배, 바깥 외곽선 포함)
            RectTransform bgRt = CreateStretchRect(ttRt, "Background", uiLayer);
            Image bgImg = bgRt.gameObject.AddComponent<Image>();
            bgImg.sprite = sprites["Relic_Tooltip_Set"];
            bgImg.type = Image.Type.Sliced;
            bgImg.color = Color.white;
            bgImg.raycastTarget = false;

            Image emblemBase = CreateSimpleImage(ttRt, "EmblemBase", sprites["Relic_SetBase_None"], 7f, 6f, RelicWindowLayout.SetBaseDots, RelicWindowLayout.SetBaseDots, false);
            Image emblem = CreateTopLeftImagePx(ttRt, "Emblem", null, 45f, 40f, RelicWindowLayout.EmblemSizePx, RelicWindowLayout.EmblemSizePx, false);

            TextMeshProUGUI title = CreateLabel(ttRt, "Title", boldFont, 36f, MainTextColor, TextAlignmentOptions.MidlineLeft,
                new Vector2(24f * Layout.DotToPx, -13f * Layout.DotToPx), new Vector2(RelicWindowLayout.SetTooltipTitleMaxWidthPx, 48f), new Vector2(0f, 0.5f));
            TextMeshProUGUI count = CreateLabel(ttRt, "Count", boldFont, 36f, MainTextColor, TextAlignmentOptions.MidlineRight,
                new Vector2(121f * Layout.DotToPx, -13f * Layout.DotToPx), new Vector2(24f * Layout.DotToPx, 48f), new Vector2(1f, 0.5f));

            CreateSolidRect(ttRt, "Divider", DividerColor, 8f, 24f, RelicWindowLayout.SetTooltipBodyWidthDots, 1f);

            TextMeshProUGUI desc = CreateLabel(ttRt, "Description", regularFont, 24f, new Color32(0xC4, 0xD2, 0xDC, 0xFF),
                TextAlignmentOptions.TopLeft,
                new Vector2(8f * Layout.DotToPx, -RelicWindowLayout.SetTooltipBodyTopDots * Layout.DotToPx),
                new Vector2(RelicWindowLayout.SetTooltipBodyWidthPx, 120f), new Vector2(0f, 1f));
            desc.enableWordWrapping = true;
            desc.lineSpacing = RelicWindowTextUtility.LineSpacing24To36;

            RelicEffectTooltip effectTooltip = ttRt.gameObject.AddComponent<RelicEffectTooltip>();
            var so = new SerializedObject(effectTooltip);
            so.FindProperty("canvasGroup").objectReferenceValue = cg;
            so.FindProperty("titleText").objectReferenceValue = title;
            so.FindProperty("titleIcon").objectReferenceValue = emblem;
            so.FindProperty("descriptionText").objectReferenceValue = desc;
            so.FindProperty("useWindowStyle").boolValue = true;
            so.FindProperty("countText").objectReferenceValue = count;
            so.FindProperty("backgroundImage").objectReferenceValue = bgImg;
            so.FindProperty("titleBaseImage").objectReferenceValue = emblemBase;
            so.ApplyModifiedPropertiesWithoutUndo();

            return effectTooltip;
        }

        #endregion

        #region 4. UI Builder Helpers

        private static RectTransform CreateStretchRect(Transform parent, string name, int layer)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static RectTransform CreateTopLeftRect(Transform parent, string name, int layer, float xDots, float yDots, float wDots, float hDots)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(xDots * Layout.DotToPx, -yDots * Layout.DotToPx);
            rt.sizeDelta = new Vector2(wDots * Layout.DotToPx, hDots * Layout.DotToPx);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Image CreateSimpleImage(Transform parent, string name, Sprite sprite, float xDots, float yDots, float wDots, float hDots, bool raycast)
        {
            return CreateTopLeftImagePx(parent, name, sprite,
                xDots * Layout.DotToPx, yDots * Layout.DotToPx, wDots * Layout.DotToPx, hDots * Layout.DotToPx, raycast);
        }

        private static Image CreateTopLeftImagePx(Transform parent, string name, Sprite sprite, float xPx, float yPx, float wPx, float hPx, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(xPx, -yPx);
            rt.sizeDelta = new Vector2(wPx, hPx);
            rt.localScale = Vector3.one;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = raycast;
            return img;
        }

        private static Image CreateSolidRect(Transform parent, string name, Color32 color, float xDots, float yDots, float wDots, float hDots)
        {
            RectTransform rt = CreateTopLeftRect(parent, name, parent.gameObject.layer, xDots, yDots, wDots, hDots);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Image CreateCenteredIcon(RectTransform parent, string name, float sizePx)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(sizePx, sizePx);
            Image img = go.GetComponent<Image>();
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.material = iconMaterial; // 32px 원본을 56px로 그려도 도트 굵기가 고르게 보이게 한다.
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent, string name, TMP_FontAsset font, float fontSize, Color32 color,
            TextAlignmentOptions alignment, Vector2 anchoredPosPx, Vector2 sizePx, Vector2 pivot, string text = "")
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosPx;
            rt.sizeDelta = sizePx;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Normal;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.enableAutoSizing = false;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            tmp.text = text;
            return tmp;
        }

        /// <summary>Galmuri9 30px 판 제목·쪽 표시 글자(중심 좌표 기준).</summary>
        private static TextMeshProUGUI CreateTitleLabel(Transform parent, string name, Vector2 centerDots, float widthDots, string text)
        {
            TextMeshProUGUI label = CreateLabel(parent, name, titleFont, RelicWindowTextUtility.TitleFontSize, MainTextColor, TextAlignmentOptions.Center,
                new Vector2(centerDots.x * Layout.DotToPx, -centerDots.y * Layout.DotToPx),
                new Vector2(widthDots * Layout.DotToPx, 44f), new Vector2(0.5f, 0.5f), text);
            label.fontStyle = FontStyles.Bold;
            return label;
        }

        private static Button CreatePagerButton(Transform parent, string name, int layer, Vector2 posDots, Dictionary<string, Sprite> sprites, string kind)
        {
            return CreateSpriteButton(parent, name, layer, posDots, Layout.SquareButtonSize,
                sprites["Relic_Button_" + kind], sprites["Relic_Button_" + kind + "_Hover"], sprites["Relic_Button_" + kind + "_Off"], null, out _);
        }

        private static Button CreateSpriteButton(
            Transform parent, string name, int layer, Vector2 posDots, Vector2 sizeDots,
            Sprite normalSprite, Sprite hoverSprite, Sprite disabledSprite, Sprite openSprite,
            out RelicWindowButtonVisual visual)
        {
            RectTransform rt = CreateTopLeftRect(parent, name, layer, posDots.x, posDots.y, sizeDots.x, sizeDots.y);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = normalSprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = true;

            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };

            visual = rt.gameObject.AddComponent<RelicWindowButtonVisual>();
            var so = new SerializedObject(visual);
            so.FindProperty("targetImage").objectReferenceValue = img;
            so.FindProperty("selectable").objectReferenceValue = btn;
            so.FindProperty("normalSprite").objectReferenceValue = normalSprite;
            so.FindProperty("hoverSprite").objectReferenceValue = hoverSprite;
            so.FindProperty("disabledSprite").objectReferenceValue = disabledSprite;
            so.FindProperty("openSprite").objectReferenceValue = openSprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            return btn;
        }

        private static Button CreateLabeledSpriteButton(
            Transform parent, string name, int layer, TMP_FontAsset boldFont, string labelText,
            Vector2 posDots, Vector2 sizeDots, Sprite normalSprite, Sprite hoverSprite, Sprite disabledSprite,
            Color32 normalColor, Color32 disabledColor, out RelicWindowButtonVisual visual)
        {
            Button btn = CreateSpriteButton(parent, name, layer, posDots, sizeDots, normalSprite, hoverSprite, disabledSprite, null, out visual);
            TextMeshProUGUI label = CreateLabel((RectTransform)btn.transform, "Label", boldFont, 24f, normalColor,
                TextAlignmentOptions.Center,
                new Vector2(sizeDots.x * 0.5f * Layout.DotToPx, -(Layout.DismantleBottomLabelCenterY - Layout.BulkButtonPos.y) * Layout.DotToPx),
                new Vector2(sizeDots.x * Layout.DotToPx, 36f), new Vector2(0.5f, 0.5f), labelText);

            var so = new SerializedObject(visual);
            so.FindProperty("labelText").objectReferenceValue = label;
            so.FindProperty("normalTextColor").colorValue = normalColor;
            so.FindProperty("disabledTextColor").colorValue = disabledColor;
            so.FindProperty("overrideTextColor").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return btn;
        }

        #endregion

        #region 5. Verification (All 10 Completion Criteria)

        private static bool HasExternalSceneReference(Scene scene, GameObject target, Transform excludedRoot)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Component comp in root.GetComponentsInChildren<Component>(true))
                {
                    if (comp == null || comp.transform.IsChildOf(excludedRoot) || comp.transform.IsChildOf(target.transform))
                        continue;
                    var so = new SerializedObject(comp);
                    SerializedProperty prop = so.GetIterator();
                    while (prop.NextVisible(true))
                    {
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue != null)
                        {
                            Object val = prop.objectReferenceValue;
                            if (val == target || (val is Component c && c.transform.IsChildOf(target.transform)))
                                return true;
                        }
                    }
                }
            }
            return false;
        }

        private static GameSceneUIRefs FindUIRefs(Scene scene)
        {
            return scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
        }

        private static string ComputeSha256(string filePath)
        {
            using var sha = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
        }

        #endregion
    }
}
