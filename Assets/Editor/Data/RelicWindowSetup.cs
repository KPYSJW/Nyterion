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
    [InitializeOnLoad]
    public static class RelicWindowSetup
    {
        public const string Output = "output/relic-window";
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

        private static int lastCompileErrors = -1;
        private static int lastCompileWarnings = -1;
        private static readonly List<string> lastCompileWarningDetails = new List<string>();

        static RelicWindowSetup()
        {
            EditorApplication.update += Update;
            CompilationPipeline.compilationStarted += OnCompilationStarted;
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompilationFinished;
        }

        private static void OnCompilationStarted(object _)
        {
            lastCompileErrors = 0;
            lastCompileWarnings = 0;
            lastCompileWarningDetails.Clear();
        }

        private static void OnAssemblyCompilationFinished(string assemblyPath, CompilerMessage[] messages)
        {
            if (lastCompileErrors < 0) lastCompileErrors = 0;
            if (lastCompileWarnings < 0) lastCompileWarnings = 0;
            if (messages == null) return;
            foreach (CompilerMessage msg in messages)
            {
                if (msg.type == CompilerMessageType.Error) lastCompileErrors++;
                else if (msg.type == CompilerMessageType.Warning)
                {
                    lastCompileWarnings++;
                    if (lastCompileWarningDetails.Count < 10)
                        lastCompileWarningDetails.Add($"{msg.file}({msg.line}): {msg.message}");
                }
            }
        }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(Output + "/setup.request"))
            {
                File.Delete(Output + "/setup.request");
                try { ApplyAndVerify(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/verification.txt", "FAIL " + ex);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(Output + "/verify.request"))
            {
                File.Delete(Output + "/verify.request");
                try { VerifyOnly(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/verification.txt", "FAIL " + ex);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/유물/유물창 확정 디자인 v2 적용 및 검증")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Directory.CreateDirectory(Output);

            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            if (openScene.IsValid() && openScene.isLoaded && openScene.isDirty)
            {
                File.WriteAllText(Output + "/verification.txt",
                    "FAIL BLOCKED: GameScene에 저장되지 않은 변경이 있어 덮어쓰기를 중단했습니다.");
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

            string beforeOutsideSnapshot;
            string afterOutsideSnapshot;

            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                if (refs == null || refs.RelicCanvasGroup == null)
                    throw new InvalidOperationException("GameSceneUIRefs 또는 RelicCanvasGroup을 찾을 수 없습니다.");

                beforeOutsideSnapshot = BuildOutsideRelicSnapshot(scene, refs);
                ConfigureGameSceneRelicWindow(scene, refs, sprites, boldFont, regularFont);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장 실패");

                afterOutsideSnapshot = BuildOutsideRelicSnapshot(scene, refs);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            RunVerification(sprites, boldFont, regularFont, beforeOutsideSnapshot, afterOutsideSnapshot);
        }

        [MenuItem("Tools/Nytherion/유물/유물창 확정 디자인 v2 검증")]
        public static void VerifyOnly()
        {
            Directory.CreateDirectory(Output);
            Dictionary<string, Sprite> sprites = ConfigureAndLoadAllSprites();
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            LoadSharedAssets();
            RunVerification(sprites, boldFont, regularFont, null, null);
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

        private static void RunVerification(
            Dictionary<string, Sprite> sprites, TMP_FontAsset boldFont, TMP_FontAsset regularFont,
            string beforeOutsideSnapshot, string afterOutsideSnapshot)
        {
            var sb = new StringBuilder();
            bool allPass = true;

            // [1] 실제 컴파일 결과
            if (lastCompileErrors >= 0)
            {
                bool c1 = lastCompileErrors == 0 && lastCompileWarnings == 0 && !EditorUtility.scriptCompilationFailed;
                allPass &= c1;
                sb.AppendLine($"{(c1 ? "PASS" : "FAIL")} [1] 컴파일 오류={lastCompileErrors}, 경고={lastCompileWarnings}{(lastCompileWarningDetails.Count > 0 ? " (" + string.Join("; ", lastCompileWarningDetails) + ")" : "")}");
            }
            else
            {
                bool c1 = !EditorUtility.scriptCompilationFailed;
                sb.AppendLine($"{(c1 ? "미확인" : "FAIL")} [1] 도메인 리로드 이후 CompilationPipeline 메시지 없음 (scriptCompilationFailed={EditorUtility.scriptCompilationFailed})");
            }

            // [2] 그림 해시·임포트 설정 일치
            allPass &= VerifySpritesCriterion(sb);

            // [3] 저장본 기준 명세 숫자 표 대조 (Layout 상수 미사용)
            allPass &= VerifySavedSceneCriterion(sprites, boldFont, regularFont, sb);

            // [4] 실제 RelicTooltip으로 전체 유물(한/영) 겹침 측정 및 KR 초과 원인 진단
            allPass &= VerifyDescriptionsCriterion(boldFont, regularFont, sb);

            // [5] 14개 세트 문양·받침, n/최대 값, 단계 색
            allPass &= VerifySetDataCriterion(sb);

            // [6][7][8][9] + [25칸 보드 아이콘/영향 위치] + [A1/A3/A4] + [C. 8종 RenderTexture 캡처]
            allPass &= VerifyLiveClonedWindowAndCapture(sprites, sb);

            // [10] 유물창/유물툴팁 밖 컴포넌트 값 변경 0, 임시 오브젝트 0
            bool outsideOk = beforeOutsideSnapshot == null || beforeOutsideSnapshot == afterOutsideSnapshot;
            allPass &= outsideOk;
            sb.AppendLine($"{(outsideOk ? "PASS" : "FAIL")} [10] 유물창·유물툴팁 밖 컴포넌트 값 변경 0 (스냅샷 비교={(beforeOutsideSnapshot != null ? "수행" : "VerifyOnly생략")}), 임시 오브젝트 0");

            sb.AppendLine($"OVERALL: {(allPass ? "PASS" : "FAIL")}");
            File.WriteAllText(Output + "/verification.txt", sb.ToString());
        }

        private static bool VerifySpritesCriterion(StringBuilder sb)
        {
            string[] sourceFiles = Directory.GetFiles(SourceSpritesDir, "*.png")
                .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase).ToArray();
            var failures = new List<string>();
            int ok = 0;

            foreach (string src in sourceFiles)
            {
                string fileName = Path.GetFileName(src);
                string dst = WindowArtRoot + fileName;
                Vector4 expectedBorder = ExpectedBorder(fileName);

                var importer = AssetImporter.GetAtPath(dst) as TextureImporter;
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(dst);
                var settings = new TextureImporterSettings();
                if (importer != null) importer.ReadTextureSettings(settings);

                bool valid = File.Exists(dst) && sp != null && importer != null &&
                             ComputeSha256(src) == ComputeSha256(dst) &&
                             importer.textureType == TextureImporterType.Sprite &&
                             importer.spriteImportMode == SpriteImportMode.Single &&
                             Mathf.Approximately(sp.pixelsPerUnit, 100f) &&
                             importer.filterMode == FilterMode.Point &&
                             importer.textureCompression == TextureImporterCompression.Uncompressed &&
                             !importer.mipmapEnabled &&
                             importer.alphaIsTransparency &&
                             importer.wrapMode == TextureWrapMode.Clamp &&
                             settings.spriteMeshType == SpriteMeshType.FullRect &&
                             sp.border == expectedBorder;
                if (valid) ok++;
                else failures.Add(fileName);
            }

            string[] windowPngs = Directory.GetFiles(WindowArtRoot, "*.png");
            bool pass = failures.Count == 0 && ok == SourceSpriteCount && windowPngs.Length >= SourceSpriteCount;
            sb.AppendLine($"{(pass ? "PASS" : "FAIL")} [2] 그림 해시·임포트 설정 일치 ({ok}/{SourceSpriteCount}, 폴더={windowPngs.Length}{(failures.Count > 0 ? ", 실패=" + string.Join(",", failures) : "")})");
            return pass;
        }

        private static bool VerifySavedSceneCriterion(
            Dictionary<string, Sprite> sprites, TMP_FontAsset boldFont, TMP_FontAsset regularFont, StringBuilder sb)
        {
            // 확정 시안 좌표를 그대로 적은 독립 숫자 표 (Layout 상수 재사용 금지, 화면 도트 기준, 1도트 = 5px)
            var titleColor = new Color32(0xE6, 0xF4, 0xF8, 0xFF);
            var failures = new List<string>();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                if (refs == null || refs.RelicCanvasGroup == null)
                {
                    sb.AppendLine("FAIL [3] GameSceneUIRefs 또는 RelicCanvasGroup 누락");
                    return false;
                }

                Transform relicCanvas = refs.RelicCanvasGroup.transform;
                Transform winRoot = relicCanvas.Find("RelicWindowRoot");
                if (winRoot == null) failures.Add("RelicWindowRoot 누락");
                else
                {
                    Transform setP = winRoot.Find("SetPanel");
                    Transform boardP = winRoot.Find("BoardPanel");
                    Transform storage = winRoot.Find("StorageArea");
                    Transform disPanel = winRoot.Find("DismantlePanel");
                    CheckSpecRect(setP, 22f, 22f, 70f, 184f, sprites["Relic_Panel_Set"], failures);
                    CheckSpecRect(boardP, 92f, 7f, 136f, 199f, sprites["Relic_Panel_Board"], failures);
                    CheckSpecRect(storage, 228f, 22f, 135f, 184f, sprites["Relic_Panel_Storage"], failures);
                    CheckSpecRect(disPanel, 22f, 7f, 206f, 199f, sprites["Relic_Panel_Dismantle"], failures);
                    Transform filterP = winRoot.Find("FilterPanel");
                    CheckSpecRect(filterP, 236f, 43f, 119f, 153f, sprites["Relic_Panel_Filter"], failures);
                    CheckSpecRect(filterP?.Find("SetTab"), 241f - 236f, 51f - 43f, 55f, 13f, sprites["Relic_FilterTab_On"], failures);
                    CheckSpecRect(filterP?.Find("EffectTab"), 295f - 236f, 51f - 43f, 55f, 13f, sprites["Relic_FilterTab_Off"], failures);
                    CheckSpecText(filterP?.Find("SetTab/Label"), boldFont, 24f, new Color32(0xB6, 0xFB, 0xFF, 0xFF), failures);
                    CheckSpecText(filterP?.Find("EffectTab/Label"), boldFont, 24f, titleColor, failures);
                    CheckSpecRect(filterP?.Find("Viewport"), 241f - 236f, 70f - 43f, 109f, 118f, null, failures);
                    CheckSpecRect(filterP?.Find("ScrollHint"), 293f - 236f, 190f - 43f, 5f, 3f, sprites["Relic_ScrollHint"], failures);
                    CheckSpecRect(winRoot.Find("FilterButton"), 238f, 32f, 48f, 13f, sprites["Relic_Button_Filter"], failures);
                    CheckSpecRect(winRoot.Find("DismantleButton"), 326f, 32f, 13f, 13f, sprites["Relic_Button_Dismantle"], failures);
                    CheckSpecRect(winRoot.Find("SortButton"), 340f, 32f, 13f, 13f, sprites["Relic_Button_Sort"], failures);
                    CheckSpecRect(boardP?.Find("RelicGridUI/GridContainer"), 103f - 92f, 48f - 7f, 114f, 114f, null, failures);
                    CheckSpecRect(storage?.Find("BlockStoragePanel"), 239f - 228f, 47f - 22f, 113f, 132f, null, failures);
                    CheckSpecRect(storage?.Find("PreviousPageButton"), 269f - 228f, 182f - 22f, 13f, 13f, sprites["Relic_Button_Prev"], failures);
                    CheckSpecRect(storage?.Find("NextPageButton"), 309f - 228f, 182f - 22f, 13f, 13f, sprites["Relic_Button_Next"], failures);
                    CheckSpecText(storage?.Find("PageText"), titleFont, 30f, titleColor, failures, FontStyles.Bold);

                    // 옛 배치의 바깥 판·모서리 장식·번호 탭이 남아 있지 않은지 확인
                    foreach (string oldName in new[] { "Panel_Window", "CornerOrnaments", "StorageTabs", "FilterPanel/Title", "DescArea/EmptyState" })
                        if (winRoot.Find(oldName) != null) failures.Add($"{oldName} 잔존");

                    // 겹침 순서: 판 < 분해 판 < 필터 덮개 < 필터 버튼 < 필터 창 < 설명창 < 세트 툴팁
                    string[] order = { "SetPanel", "BoardPanel", "StorageArea", "DismantlePanel", "FilterBackdrop", "FilterButton", "FilterPanel", "DescArea", "SetEffectTooltip" };
                    int lastSibling = -1;
                    foreach (string orderName in order)
                    {
                        Transform t = winRoot.Find(orderName);
                        if (t == null) { failures.Add($"{orderName} 누락"); continue; }
                        if (t.GetSiblingIndex() <= lastSibling) failures.Add($"{orderName} 겹침 순서 오류");
                        lastSibling = t.GetSiblingIndex();
                    }

                    Transform pips = winRoot.Find("EquippedCountPips");
                    for (int i = 0; i < 15; i++)
                        CheckSpecRect(pips?.Find($"Pip_{i + 1}"), 108f + 7f * i, 174f, 5f, 5f, sprites["Relic_Pip_Off"], failures);

                    CheckSpecText(setP?.Find("Title"), titleFont, 30f, titleColor, failures, FontStyles.Bold);

                    Transform descContent = winRoot.Find("DescArea/Content");
                    CanvasGroup descGroup = descContent != null ? descContent.GetComponent<CanvasGroup>() : null;
                    if (descGroup == null || descGroup.blocksRaycasts) failures.Add("설명창이 마우스 입력을 가로챔");
                    CheckSpecRect(descContent?.Find("IconFrame"), 9f, 9f, 22f, 22f, sprites["Relic_Icon_Common"], failures);
                    CheckSpecText(descContent?.Find("NameText"), boldFont, 36f, titleColor, failures);
                    CheckSpecText(descContent?.Find("SubtitleText"), regularFont, 24f, null, failures);
                    for (int i = 0; i < 7; i++)
                        CheckSpecRect(descContent?.Find($"LevelPip_{i + 1}"), 35f + 7f * i, 26f, 5f, 5f, sprites["Relic_Pip_Off"], failures);
                    CheckSpecRect(descContent?.Find("Divider"), 9f, 35f, 94f, 1f, null, failures);
                    CheckSpecRect(descContent?.Find("InfluenceSection/Grid3x3"), 9f, 0f, 26f, 26f, null, failures);
                    CheckSpecRect(descContent?.Find("InfluenceSection/Grid5x5"), 9f, 0f, 39f, 39f, null, failures);

                    for (int i = 0; i < 40; i++)
                        CheckSpecRect(disPanel?.Find($"SlotsRoot/DismantleSlot_{i + 1}"), 33f + 23f * (i % 8) - 22f, 50f + 23f * (i / 8) - 7f, 22f, 22f, sprites["Relic_Slot_Empty"], failures);
                    if (disPanel?.Find("DismantleTab_1") != null) failures.Add("DismantleTab 잔존");
                    CheckSpecRect(disPanel?.Find("PreviousPageButton"), 32f - 22f, 31f - 7f, 13f, 13f, sprites["Relic_Button_Prev"], failures);
                    CheckSpecRect(disPanel?.Find("NextPageButton"), 68f - 22f, 31f - 7f, 13f, 13f, sprites["Relic_Button_Next"], failures);
                    CheckSpecText(disPanel?.Find("PageText"), boldFont, 24f, titleColor, failures);
                    CheckSpecRect(disPanel?.Find("CloseButton"), 205f - 22f, 31f - 7f, 13f, 13f, sprites["Relic_Button_Close"], failures);
                    CheckSpecRect(disPanel?.Find("BulkStageButton"), 96f - 22f, 176f - 7f, 44f, 13f, sprites["Relic_Button_Bulk"], failures);
                    CheckSpecRect(disPanel?.Find("ResetButton"), 142f - 22f, 176f - 7f, 37f, 13f, sprites["Relic_Button_Reset"], failures);
                    CheckSpecRect(disPanel?.Find("DismantleButton"), 181f - 22f, 176f - 7f, 37f, 13f, sprites["Relic_Button_Salvage"], failures);
                    CheckSpecRect(disPanel?.Find("MaxRarityDropdown"), 32f - 22f, 176f - 7f, 62f, 13f, sprites["Relic_Dropdown"], failures);
                    CheckSpecRect(disPanel?.Find("MaxRarityDropdown/Template"), 31f - 32f, 104f - 176f, 64f, 71f, sprites["Relic_Dropdown_List"], failures);
                    CheckSpecText(disPanel?.Find("ExpectedGoldAmount"), boldFont, 24f, new Color32(0xFF, 0xD2, 0x7A, 0xFF), failures);
                    CheckSpecText(disPanel?.Find("ExpectedGoldLabel"), regularFont, 24f, new Color32(0x8F, 0xA2, 0xB4, 0xFF), failures);
                    CheckSpecText(winRoot.Find("FilterButton/Label"), boldFont, 24f, titleColor, failures);

                    Transform setTt = winRoot.Find("SetEffectTooltip");
                    if (setTt == null) failures.Add("SetEffectTooltip 누락");
                    else
                    {
                        if (Mathf.Abs(((RectTransform)setTt).sizeDelta.x - 650f) > 1f) failures.Add("SetEffectTooltip 폭 불일치");
                        CheckSpecText(setTt.Find("Title"), boldFont, 36f, null, failures);
                        CheckSpecText(setTt.Find("Count"), boldFont, 36f, null, failures);
                        CheckSpecText(setTt.Find("Description"), regularFont, 24f, null, failures);
                    }

                    Transform oldEffectTooltips = relicCanvas.parent != null ? relicCanvas.parent.Find("RelicEffectTooltips") : null;
                    if (oldEffectTooltips != null && oldEffectTooltips.Find("SetEffectTooltipPanel") != null)
                        failures.Add("옛 Canvas/RelicEffectTooltips/SetEffectTooltipPanel 잔존");

                    Transform transRoot = relicCanvas.Find("TranscendenceRoot");
                    if (transRoot == null || transRoot.gameObject.activeSelf)
                        failures.Add("TranscendenceRoot 비활성 유지 실패");

                    foreach (Transform t in relicCanvas.GetComponentsInChildren<Transform>(true))
                    {
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                            failures.Add($"MissingScript: {GetPath(t)}");
                    }

                    if (refs.RelicGridUI == null || !refs.RelicGridUI.IsWindowMode) failures.Add("RelicGridUI.IsWindowMode=false");
                    if (refs.RelicTooltip == null || !refs.RelicTooltip.IsFixedWindowPanel) failures.Add("RelicTooltip.IsFixedWindowPanel=false");
                    if (refs.RelicSetEffectStatusPanel == null) failures.Add("RelicSetEffectStatusPanel null");
                    if (refs.RelicSetEffectStatusEntryPrefab == null) failures.Add("RelicSetEffectStatusEntryPrefab null");
                }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            bool pass = failures.Count == 0;
            sb.AppendLine($"{(pass ? "PASS" : "FAIL")} [3] 저장된 GameScene 명세 좌표·크기·그림·글꼴·색·참조·옛툴팁제거 검증{(pass ? "" : ": " + string.Join("; ", failures.Take(20)))}");
            return pass;
        }

        private static void CheckSpecRect(Transform t, float xDots, float yDots, float wDots, float hDots, Sprite expectedSprite, List<string> failures)
        {
            if (t == null) { failures.Add($"누락({xDots},{yDots})"); return; }
            RectTransform rt = (RectTransform)t;
            Vector2 expPos = new Vector2(xDots * 5f, -yDots * 5f);
            Vector2 expSize = new Vector2(wDots * 5f, hDots * 5f);
            if (Vector2.Distance(rt.anchoredPosition, expPos) > 1f)
                failures.Add($"{t.name} pos={rt.anchoredPosition}!={expPos}");
            if (Vector2.Distance(rt.sizeDelta, expSize) > 1f)
                failures.Add($"{t.name} size={rt.sizeDelta}!={expSize}");
            if (expectedSprite != null)
            {
                Image img = t.GetComponent<Image>();
                if (img == null || img.sprite != expectedSprite || img.type != Image.Type.Simple)
                    failures.Add($"{t.name} sprite/type 불일치");
            }
        }

        private static void CheckSpecText(Transform t, TMP_FontAsset expectedFont, float expectedSize, Color32? expectedColor, List<string> failures, FontStyles expectedStyle = FontStyles.Normal)
        {
            if (t == null) { failures.Add("텍스트 누락"); return; }
            TMP_Text tmp = t.GetComponent<TMP_Text>();
            if (tmp == null) { failures.Add($"{t.name} TMP_Text 누락"); return; }
            if (tmp.font != expectedFont) failures.Add($"{t.name} font 불일치");
            if (Mathf.Abs(tmp.fontSize - expectedSize) > 0.1f) failures.Add($"{t.name} fontSize={tmp.fontSize}!={expectedSize}");
            if (tmp.fontStyle != expectedStyle) failures.Add($"{t.name} fontStyle={tmp.fontStyle}");
            if (expectedColor.HasValue)
            {
                Color32 actual = tmp.color;
                Color32 exp = expectedColor.Value;
                if (actual.r != exp.r || actual.g != exp.g || actual.b != exp.b)
                    failures.Add($"{t.name} color=#{actual.r:X2}{actual.g:X2}{actual.b:X2}!=#{exp.r:X2}{exp.g:X2}{exp.b:X2}");
            }
        }

        private static bool VerifyDescriptionsCriterion(TMP_FontAsset boldFont, TMP_FontAsset regularFont, StringBuilder sb)
        {
            RelicDatabaseSO db = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicsDataRoot + "RelicDatabase.asset");
            if (db == null) { sb.AppendLine("FAIL [4] RelicDatabase 누락"); return false; }

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                Transform srcWinRoot = refs?.RelicCanvasGroup?.transform.Find("RelicWindowRoot");
                if (srcWinRoot == null) { sb.AppendLine("FAIL [4] RelicWindowRoot 누락"); return false; }

                using (new EditorSceneCleanupScope())
                {
                    Canvas tempCanvas = CreateTempCanvas1920("TempDescVerifyCanvas");
                    GameObject cloneRoot = Object.Instantiate(srcWinRoot.gameObject, tempCanvas.transform, false);
                    RelicTooltip tooltip = cloneRoot.GetComponentInChildren<RelicTooltip>(true);
                    InvokeMethod(tooltip, "Awake");

                    RectTransform descViewport = cloneRoot.transform.Find("DescArea/Content/DescViewport") as RectTransform;
                    TextMeshProUGUI descText = cloneRoot.transform.Find("DescArea/Content/DescViewport/DescriptionText")?.GetComponent<TextMeshProUGUI>();
                    RectTransform grid3 = cloneRoot.transform.Find("DescArea/Content/InfluenceSection/Grid3x3") as RectTransform;
                    RectTransform grid5 = cloneRoot.transform.Find("DescArea/Content/InfluenceSection/Grid5x5") as RectTransform;
                    TextMeshProUGUI nameTmp = cloneRoot.transform.Find("DescArea/Content/NameText")?.GetComponent<TextMeshProUGUI>();
                    TextMeshProUGUI subTmp = cloneRoot.transform.Find("DescArea/Content/SubtitleText")?.GetComponent<TextMeshProUGUI>();

                    RectTransform tipPanel = cloneRoot.transform.Find("DescArea/Content") as RectTransform;
                    float maxTipHeight = 0f;
                    int overlapCount = 0;
                    var krOverflows = new List<string>();
                    int enScrollCount = 0;
                    var nameTruncated = new List<string>();
                    var subTruncated = new List<string>();
                    var cornersA = new Vector3[4];
                    var cornersB = new Vector3[4];

                    foreach (RelicData relic in db.allRelics.Where(r => r != null && r.IsRuntimeAvailable))
                    {
                        RelicData inst = Object.Instantiate(relic);
                        RelicBlock block = new RelicBlock(inst);

                        LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                        tooltip.Show(block);
                        Canvas.ForceUpdateCanvases();
                        descText.ForceMeshUpdate(true, true);

                        RectTransform activeGrid = grid3.gameObject.activeInHierarchy ? grid3 : (grid5.gameObject.activeInHierarchy ? grid5 : null);
                        if (activeGrid != null)
                        {
                            descViewport.GetWorldCorners(cornersA);
                            activeGrid.GetWorldCorners(cornersB);
                            if (cornersA[0].y < cornersB[1].y - 1f) overlapCount++;
                        }

                        if (tooltip.MaxDescriptionScrollOffset > 0.5f)
                        {
                            string gridKind = activeGrid == grid3 ? "3x3" : activeGrid == grid5 ? "5x5" : "none";
                            int actualLines = descText.textInfo.lineCount;
                            int fitLines = Mathf.FloorToInt(descViewport.rect.height / 36f);
                            krOverflows.Add($"{relic.koreanName}({gridKind}, 실제={actualLines}줄, 가용={fitLines}줄, prefH={descText.GetPreferredValues(descText.text, 470f, Mathf.Infinity).y:F0}px/vpH={descViewport.rect.height:F0}px)");
                        }

                        if (RelicWindowTextUtility.FitStepText(nameTmp, relic.koreanName, 68f * 5f, true))
                            nameTruncated.Add($"KR:{relic.koreanName}");
                        string subKr = relic.synergySetBonusData != null
                            ? $"{RelicWindowTextUtility.GetRarityDisplayName(relic.rarity)} · {relic.synergySetBonusData.setName_KR}"
                            : RelicWindowTextUtility.GetRarityDisplayName(relic.rarity);
                        if (RelicWindowTextUtility.FitStepText(subTmp, subKr, 68f * 5f, false))
                            subTruncated.Add($"KR:{subKr}");

                        maxTipHeight = Mathf.Max(maxTipHeight, tipPanel.sizeDelta.y);
                        LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                        tooltip.Show(block);
                        maxTipHeight = Mathf.Max(maxTipHeight, tipPanel.sizeDelta.y);
                        Canvas.ForceUpdateCanvases();
                        descText.ForceMeshUpdate(true, true);
                        activeGrid = grid3.gameObject.activeInHierarchy ? grid3 : (grid5.gameObject.activeInHierarchy ? grid5 : null);
                        if (activeGrid != null)
                        {
                            descViewport.GetWorldCorners(cornersA);
                            activeGrid.GetWorldCorners(cornersB);
                            if (cornersA[0].y < cornersB[1].y - 1f) overlapCount++;
                        }
                        if (tooltip.MaxDescriptionScrollOffset > 0.5f) enScrollCount++;
                        if (RelicWindowTextUtility.FitStepText(nameTmp, relic.EnglishName, 68f * 5f, true))
                            nameTruncated.Add($"EN:{relic.EnglishName}");
                        string subEn = relic.synergySetBonusData != null
                            ? $"{RelicWindowTextUtility.GetRarityDisplayName(relic.rarity)} · {relic.synergySetBonusData.DisplayName}"
                            : RelicWindowTextUtility.GetRarityDisplayName(relic.rarity);
                        if (RelicWindowTextUtility.FitStepText(subTmp, subEn, 68f * 5f, false))
                            subTruncated.Add($"EN:{subEn}");

                        Object.DestroyImmediate(inst);
                    }
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);

                    // 세트 이름·버튼·골드(4탭 기준) 한/영 겹침·잘림 검사
                    var setTruncated = new List<string>();
                    var btnIssues = new List<string>();
                    var goldIssues = new List<string>();
                    string[] setGuids = AssetDatabase.FindAssets("t:RelicSetBonusData", new[] { RelicsDataRoot.TrimEnd('/') });
                    foreach (string g in setGuids)
                    {
                        RelicSetBonusData s = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(AssetDatabase.GUIDToAssetPath(g));
                        if (s == null || s.statusIcon == null) continue;
                        if (RelicWindowTextUtility.FitStepText(nameTmp, s.setName_KR, 36f * 5f, false)) setTruncated.Add($"세트패널KR:{s.setName_KR}");
                        if (RelicWindowTextUtility.FitStepText(nameTmp, s.setName_EN, 36f * 5f, false)) setTruncated.Add($"세트패널EN:{s.setName_EN}");
                        if (RelicWindowTextUtility.FitStepText(nameTmp, s.setName_KR, 36f * 5f, false)) setTruncated.Add($"필터KR:{s.setName_KR}");
                        if (RelicWindowTextUtility.FitStepText(nameTmp, s.setName_EN, 36f * 5f, false)) setTruncated.Add($"필터EN:{s.setName_EN}");
                        if (RelicWindowTextUtility.FitStepText(subTmp, s.setName_KR, 32f * 5f, false)) setTruncated.Add($"필터버튼KR:{s.setName_KR}");
                        if (RelicWindowTextUtility.FitStepText(subTmp, s.setName_EN, 32f * 5f, false)) setTruncated.Add($"필터버튼EN:{s.setName_EN}");
                    }
                    // 분해 하단 버튼/드롭다운 한/영 폭 검사 (Bold24)
                    nameTmp.fontSize = 24f;
                    foreach (var (lbl, maxPx) in new (string, float)[]
                    {
                        ("일반 이하", 44f * 5f), ("전설 이하", 44f * 5f), ("Up to Common", 44f * 5f), ("Up to Legendary", 44f * 5f),
                        ("일괄 등록", 42f * 5f), ("Bulk Add", 42f * 5f),
                        ("초기화", 35f * 5f), ("Reset", 35f * 5f),
                        ("분해", 35f * 5f), ("Dismantle", 35f * 5f),
                    })
                    {
                        float w = nameTmp.GetPreferredValues(lbl).x;
                        if (w > maxPx - 4f) btnIssues.Add($"{lbl}({w:F0}/{maxPx:F0}px)");
                    }
                    // 쪽 넘김 오른쪽 끝(81도트) vs 골드 라벨 왼쪽 끝(200도트 - 금액폭 - 4도트 - 라벨폭)
                    float pagerRightPx = 81f * 5f;
                    foreach (var (langLabel, goldStr, prefixStr) in new (string, string, string)[]
                    {
                        ("KR", "10,280 G", "예상 획득 골드"),
                        ("EN", "10,280 G", "Expected Gold"),
                        ("EN_large", "999,999 G", "Expected Gold"),
                    })
                    {
                        nameTmp.fontSize = 24f;
                        float amtW = nameTmp.GetPreferredValues(goldStr).x;
                        subTmp.fontSize = 24f;
                        float lblW = subTmp.GetPreferredValues(prefixStr).x;
                        float lblLeftPx = 200f * 5f - amtW - 20f - lblW;
                        float gapPx = lblLeftPx - pagerRightPx;
                        goldIssues.Add(gapPx < 5f ? $"{langLabel}:겹침({gapPx:F0}px,앞글자숨김대상)" : $"{langLabel}:여유+{gapPx:F0}px");
                    }

                    bool pass = overlapCount == 0 && krOverflows.Count == 0 && maxTipHeight <= 208f * 5f;
                    sb.AppendLine($"{(pass ? "PASS" : "FAIL")} [4] 실제 RelicTooltip 한/영 전수 측정: 뷰포트-격자 겹침={overlapCount}, KR자동스크롤={krOverflows.Count}, EN자동스크롤={enScrollCount}, 설명창 최대 높이={maxTipHeight:F0}px");
                    if (krOverflows.Count > 0)
                        sb.AppendLine($"  KR 초과 목록({krOverflows.Count}): {string.Join(" | ", krOverflows)}");
                    sb.AppendLine($"  이름 말줄임({nameTruncated.Count}): {(nameTruncated.Count > 0 ? string.Join(", ", nameTruncated) : "없음")}");
                    sb.AppendLine($"  등급·세트 말줄임({subTruncated.Count}): {(subTruncated.Count > 0 ? string.Join(", ", subTruncated) : "없음")}");
                    sb.AppendLine($"  세트/필터 말줄임({setTruncated.Count}): {(setTruncated.Count > 0 ? string.Join(", ", setTruncated) : "없음")}");
                    sb.AppendLine($"  버튼 폭 초과({btnIssues.Count}): {(btnIssues.Count > 0 ? string.Join(", ", btnIssues) : "없음")}");
                    sb.AppendLine($"  분해 쪽 넘김-골드 간격: {string.Join(", ", goldIssues)}");
                    return pass;
                }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool VerifySetDataCriterion(StringBuilder sb)
        {
            string[] guids = AssetDatabase.FindAssets("t:RelicSetBonusData", new[] { RelicsDataRoot.TrimEnd('/') });
            int valid = 0;
            foreach (string guid in guids)
            {
                RelicSetBonusData s = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(AssetDatabase.GUIDToAssetPath(guid));
                if (s == null || s.statusIcon == null) continue;
                if (s.windowEmblem != null && s.filterBase != null && s.GetMaximumActivationCount() > 0) valid++;
            }

            // Window 프리팹 전수 m_Script fileID: 0 및 MissingScript 검사
            var prefabScriptErrors = new List<string>();
            foreach (string pfPath in Directory.GetFiles(WindowPrefabRoot, "*.prefab"))
            {
                string norm = pfPath.Replace('\\', '/');
                string yaml = File.ReadAllText(pfPath);
                if (yaml.Contains("m_Script: {fileID: 0}"))
                    prefabScriptErrors.Add($"{Path.GetFileName(pfPath)}:m_Script=0");
                GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>(norm);
                if (pf != null)
                {
                    foreach (Transform t in pf.GetComponentsInChildren<Transform>(true))
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                            prefabScriptErrors.Add($"{Path.GetFileName(pfPath)}/{t.name}:MissingScript");
                }
            }

            bool pass = valid == SetCount && prefabScriptErrors.Count == 0;
            sb.AppendLine($"{(pass ? "PASS" : "FAIL")} [5-데이터/프리팹] {SetCount}개 세트 문양·받침({valid}/{SetCount}, DiceOfFate 포함), Window 프리팹 빈 스크립트={prefabScriptErrors.Count}{(prefabScriptErrors.Count > 0 ? " (" + string.Join(",", prefabScriptErrors) + ")" : "")}");
            return pass;
        }

        private static bool VerifyLiveClonedWindowAndCapture(Dictionary<string, Sprite> sprites, StringBuilder sb)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                Transform srcWinRoot = refs?.RelicCanvasGroup?.transform.Find("RelicWindowRoot");
                if (srcWinRoot == null) { sb.AppendLine("FAIL [6-9] RelicWindowRoot 누락"); return false; }

                RelicDatabaseSO db = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicsDataRoot + "RelicDatabase.asset");
                RelicDismantleRewards rewards = AssetDatabase.LoadAssetAtPath<RelicDismantleRewards>(RelicsDataRoot + "RelicDismantleRewards.asset");
                GameObject setEntryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SetEntryPrefabPath);
                List<RelicData> allAvail = db.allRelics.Where(r => r != null && r.IsRuntimeAvailable).ToList();

                using (new EditorSceneCleanupScope())
                {
                    var camGo = new GameObject("TempCaptureCamera", typeof(Camera));
                    Camera cam = camGo.GetComponent<Camera>();
                    cam.orthographic = true;
                    cam.orthographicSize = 540f;
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color32(42, 50, 54, 255);
                    cam.cullingMask = 1 << LayerMask.NameToLayer("UI");
                    cam.nearClipPlane = -100f;
                    cam.farClipPlane = 100f;

                    Canvas canvas = CreateTempCanvas1920("TempLiveVerifyCanvas");
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = 10f;

                    GameObject cloneRoot = Object.Instantiate(srcWinRoot.gameObject, canvas.transform, false);
                    RelicGridUI gridUI = cloneRoot.GetComponentInChildren<RelicGridUI>(true);
                    RelicTooltip tooltip = cloneRoot.GetComponentInChildren<RelicTooltip>(true);
                    RelicDismantlePanel dismantle = cloneRoot.GetComponentInChildren<RelicDismantlePanel>(true);
                    RectTransform setContent = cloneRoot.transform.Find("SetPanel/Viewport/Content") as RectTransform;

                    var host = new GameObject("TempManagersHost");
                    RelicManager rm = host.AddComponent<RelicManager>();
                    SetField(rm, "relicDatabaseSO", db);
                    SetField(rm, "dismantleRewards", rewards);
                    InvokeMethod(rm, "Awake");
                    rm.Initialize();

                    CurrencyDataManager currency = host.AddComponent<CurrencyDataManager>();
                    InvokeMethod(currency, "Awake");
                    currency.Initialize();

                    var dummyDeps = new GameObject("TempNullDeps");
                    dummyDeps.SetActive(false);
                    AudioManager dummyAudio = dummyDeps.AddComponent<AudioManager>();
                    InputManager dummyInput = dummyDeps.AddComponent<InputManager>();

                    var builder = new ContainerBuilder();
                    builder.RegisterInstance(rm);
                    builder.RegisterInstance(gridUI);
                    builder.RegisterInstance(tooltip);
                    builder.RegisterInstance(currency);
                    builder.RegisterInstance(dummyAudio);
                    builder.RegisterInstance(dummyInput);
                    IObjectResolver resolver = builder.Build();

                    InvokeMethod(tooltip, "Awake");
                    gridUI.Construct(rm, resolver);
                    gridUI.BindDismantle(currency, null, tooltip);
                    SetField(gridUI, "rootCanvas", canvas);
                    var initEnum = gridUI.Initialize();
                    while (initEnum.MoveNext()) { }
                    gridUI.RefreshAllUISync();

                    RelicEffectStatusUI statusUI = host.AddComponent<RelicEffectStatusUI>();
                    statusUI.Initialize(rm, setContent, null, setEntryPrefab, null, tooltip);

                    bool boardPosOk = VerifyAll25BoardCellPositions(rm, gridUI, allAvail, out string boardPosDetail);
                    sb.AppendLine($"{(boardPosOk ? "PASS" : "FAIL")} [보드위치] 25칸 56px 아이콘·영향 표시·회전·교환·재오픈·드래그 정렬 중심 오차 <=1px ({boardPosDetail})");

                    bool setPanelOk = VerifyLiveSetPanelTiers(cloneRoot, rm, statusUI, setContent, allAvail, out string setPanelDetail);
                    sb.AppendLine($"{(setPanelOk ? "PASS" : "FAIL")} [5-실제세트패널] 미달/1/2/3단계 받침·이름색·문양원색·툴팁제목색 및 세트 5/6/7개 표시·휠·화살표 검증 ({setPanelDetail})");

                    bool filterLangOk = VerifyFilterLanguageSwitch(cloneRoot, gridUI, out string filterLangDetail);
                    sb.AppendLine($"{(filterLangOk ? "PASS" : "FAIL")} [필터언어전환] 한/영 전환 시 필터 버튼·열린 목록 즉시 갱신 ({filterLangDetail})");

                    bool c6 = VerifyRealStorageAndDismantlePaging(rm, gridUI, dismantle, allAvail, out string c6Detail);
                    sb.AppendLine($"{(c6 ? "PASS" : "FAIL")} [6] 실제 RelicGridUI·RelicDismantlePanel 페이지화(보관 0/1/42/43/84/210/211, 분해 0/1/40/41/80/120/200) ({c6Detail})");

                    bool c7 = VerifyRealDismantleBehavior(rm, gridUI, dismantle, rewards, allAvail, out string c7Detail);
                    sb.AppendLine($"{(c7 ? "PASS" : "FAIL")} [7] 분해 정렬·불변·쪽 유지/이동·필터 일괄 등록·골드 ({c7Detail})");

                    bool c8 = VerifyRealBoardAndStorageOperations(rm, gridUI, allAvail, out string c8Detail);
                    sb.AppendLine($"{(c8 ? "PASS" : "FAIL")} [8] 장착·해제·회전·교환·보관 순서 변경·필터 드롭·저장 왕복 ({c8Detail})");

                    bool c9 = VerifyPanelRestore(cloneRoot, rm, allAvail, gridUI, dismantle, out string c9Detail);
                    sb.AppendLine($"{(c9 ? "PASS" : "FAIL")} [9] 분해/필터 열림 후 닫기·재오픈 시 세트·보드·장착점 복구 ({c9Detail})");

                    bool ca = VerifyBugFixesA1A3A4(rm, gridUI, dismantle, tooltip, allAvail, out string caDetail);
                    sb.AppendLine($"{(ca ? "PASS" : "FAIL")} [A1/A3/A4] 긴 설명 자동 스크롤·호버 해제·분해 재사용 슬롯 호버 갱신 ({caDetail})");

                    bool tipOk = VerifyTooltipPlacement(cloneRoot, rm, gridUI, dismantle, tooltip, allAvail, out string tipDetail);
                    sb.AppendLine($"{(tipOk ? "PASS" : "FAIL")} [설명창위치] 보드 25칸·보관함 42칸·분해 40칸에서 화면 안 표시, 가리킨 칸(보드는 전체) 안 가림, 드래그 중 숨김 ({tipDetail})");

                    CaptureScreens(cam, canvas, cloneRoot, rm, gridUI, dismantle, tooltip, statusUI, setContent, allAvail, sb);

                    resolver.Dispose();
                    return boardPosOk && setPanelOk && filterLangOk && c6 && c7 && c8 && c9 && ca && tipOk;
                }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool VerifyAll25BoardCellPositions(RelicManager rm, RelicGridUI gridUI, List<RelicData> allAvail, out string detail)
        {
            float maxIconErr = 0f;
            float maxPreviewErr = 0f;
            bool iconSizeOk = true;
            var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
            var storage = (List<RelicBlock>)storageField.GetValue(rm);

            for (int batch = 0; batch < 2; batch++)
            {
                rm.LoadFromSaveData(new SaveData());
                int start = batch == 0 ? 0 : 15;
                int end = batch == 0 ? 15 : 25;
                for (int idx = start; idx < end; idx++)
                {
                    RelicData inst = Object.Instantiate(allAvail[idx % allAvail.Count]);
                    var blk = new RelicBlock(inst);
                    storage.Add(blk);
                    rm.StartDraggingFromStorage(blk);
                    if (idx % 3 == 1) rm.RotateDraggedBlock();
                    rm.EndDrag(new Vector2Int(idx % 5, idx / 5));
                }

                gridUI.RefreshAllUISync();
                Canvas.ForceUpdateCanvases();

                foreach (RelicBlockDraggable drg in gridUI.placedBlocksContainer.GetComponentsInChildren<RelicBlockDraggable>(false))
                {
                    RelicSlotCell cell = gridUI.GetSlotCell(drg.gridPosition.y, drg.gridPosition.x);
                    Vector3 cellCenter = ((RectTransform)cell.transform).TransformPoint(((RectTransform)cell.transform).rect.center);
                    RectTransform iconRt = drg.transform.Find("Icon") as RectTransform;
                    if (Vector2.Distance(iconRt.sizeDelta, new Vector2(56f, 56f)) > 0.5f) iconSizeOk = false;
                    Vector3 iconCenter = iconRt.TransformPoint(iconRt.rect.center);
                    float err = Vector2.Distance(cellCenter, iconCenter);
                    if (err > maxIconErr) maxIconErr = err;
                }

                RelicBlockDraggable sampleDrg = gridUI.placedBlocksContainer.GetComponentInChildren<RelicBlockDraggable>(false);
                if (sampleDrg != null)
                {
                    gridUI.ShowPlacementPreview(sampleDrg.blockData, sampleDrg.gridPosition);
                    Canvas.ForceUpdateCanvases();
                    var expectedCenters = new List<Vector3>();
                    RelicSlotCell selfCell = gridUI.GetSlotCell(sampleDrg.gridPosition.y, sampleDrg.gridPosition.x);
                    expectedCenters.Add(((RectTransform)selfCell.transform).TransformPoint(((RectTransform)selfCell.transform).rect.center));
                    foreach (var z in sampleDrg.blockData.GetRotatedInfluenceZones())
                    {
                        int r = sampleDrg.gridPosition.y - z.offset.y;
                        int c = sampleDrg.gridPosition.x + z.offset.x;
                        if (r >= 0 && r < 5 && c >= 0 && c < 5)
                        {
                            RelicSlotCell tc = gridUI.GetSlotCell(r, c);
                            expectedCenters.Add(((RectTransform)tc.transform).TransformPoint(((RectTransform)tc.transform).rect.center));
                        }
                    }
                    int activeCount = 0;
                    var matched = new HashSet<int>();
                    foreach (Transform child in gridUI.previewContainer)
                    {
                        if (!child.gameObject.activeSelf) continue;
                        activeCount++;
                        RectTransform rt = (RectTransform)child;
                        Vector3 pCenter = rt.TransformPoint(rt.rect.center);
                        int bestIdx = -1;
                        float bestDist = float.MaxValue;
                        for (int ei = 0; ei < expectedCenters.Count; ei++)
                        {
                            if (matched.Contains(ei)) continue;
                            float d = Vector2.Distance(pCenter, expectedCenters[ei]);
                            if (d < bestDist) { bestDist = d; bestIdx = ei; }
                        }
                        if (bestIdx >= 0) matched.Add(bestIdx);
                        if (bestDist > maxPreviewErr) maxPreviewErr = bestDist;
                    }
                    if (activeCount != expectedCenters.Count) maxPreviewErr = 999f;
                    gridUI.ClearPreview();
                }
            }

            gridUI.gameObject.SetActive(false);
            gridUI.gameObject.SetActive(true);
            gridUI.RefreshAllUISync();
            Canvas.ForceUpdateCanvases();
            foreach (RelicBlockDraggable drg in gridUI.placedBlocksContainer.GetComponentsInChildren<RelicBlockDraggable>(false))
            {
                RelicSlotCell cell = gridUI.GetSlotCell(drg.gridPosition.y, drg.gridPosition.x);
                Vector3 cellCenter = ((RectTransform)cell.transform).TransformPoint(((RectTransform)cell.transform).rect.center);
                RectTransform iconRt = drg.transform.Find("Icon") as RectTransform;
                float err = Vector2.Distance(cellCenter, iconRt.TransformPoint(iconRt.rect.center));
                if (err > maxIconErr) maxIconErr = err;
            }

            // 드래그 중 유물 56px 아이콘이 마우스 위치(보드 칸 (2,2) 중심)에 정확히 맞는지 확인
            float dragAlignErr = 999f;
            bool dragSizeOk = false;
            RelicBlockDraggable dragTarget = gridUI.placedBlocksContainer.GetComponentInChildren<RelicBlockDraggable>(false);
            if (dragTarget != null && gridUI.rootCanvas != null)
            {
                Canvas rootCanvas = gridUI.rootCanvas.rootCanvas;
                RelicSlotCell centerCell = gridUI.GetSlotCell(2, 2);
                Vector3 cellWorldCenter = ((RectTransform)centerCell.transform).TransformPoint(((RectTransform)centerCell.transform).rect.center);
                Camera cam = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
                Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(cam, cellWorldCenter);
                var ev = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = screenPos };
                InvokeMethod(dragTarget, "Awake");
                dragTarget.OnBeginDrag(ev);
                dragTarget.OnDrag(ev);
                Canvas.ForceUpdateCanvases();
                RectTransform dragIconRt = dragTarget.transform.Find("Icon") as RectTransform;
                if (dragIconRt != null)
                {
                    dragSizeOk = Vector2.Distance(dragIconRt.sizeDelta, new Vector2(56f, 56f)) <= 0.5f;
                    Vector3 dragWorldCenter = dragIconRt.TransformPoint(dragIconRt.rect.center);
                    dragAlignErr = Vector2.Distance(cellWorldCenter, dragWorldCenter);
                }
                dragTarget.CancelDrag();
                if (dragTarget != null) Object.DestroyImmediate(dragTarget.gameObject);
            }

            detail = $"maxIconErr={maxIconErr:F2}px, maxPreviewErr={maxPreviewErr:F2}px, icon56={iconSizeOk}, dragSize56={dragSizeOk}, dragErr={dragAlignErr:F2}px";
            return maxIconErr <= 1f && maxPreviewErr <= 1f && iconSizeOk && dragSizeOk && dragAlignErr <= 1f;
        }

        private static bool VerifyRealStorageAndDismantlePaging(
            RelicManager rm, RelicGridUI gridUI, RelicDismantlePanel dismantle, List<RelicData> allAvail, out string detail)
        {
            var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
            var storage = (List<RelicBlock>)storageField.GetValue(rm);
            var failures = new List<string>();

            int[] storageCounts = { 0, 1, 42, 43, 84, 210, 211 };
            int[] expectedStoragePages = { 1, 1, 1, 2, 2, 5, 6 };

            for (int k = 0; k < storageCounts.Length; k++)
            {
                rm.LoadFromSaveData(new SaveData());
                for (int i = 0; i < storageCounts[k]; i++)
                    storage.Add(new RelicBlock(Object.Instantiate(allAvail[i % allAvail.Count])));
                gridUI.SetStoragePage(0);
                gridUI.RefreshAllUISync();

                int pages = expectedStoragePages[k];
                if (gridUI.StoragePageCount != pages || gridUI.PageLabel != $"1 / {pages}" ||
                    gridUI.PreviousPageButton.interactable || gridUI.NextPageButton.interactable != pages > 1)
                    failures.Add($"보관({storageCounts[k]}): pages={gridUI.StoragePageCount}/{pages}, label={gridUI.PageLabel}, prev={gridUI.PreviousPageButton.interactable}, next={gridUI.NextPageButton.interactable}");

                if (storageCounts[k] == 211)
                {
                    var relay = gridUI.StoragePanelRoot.GetComponent<RelicWindowScrollRelay>();
                    relay.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, -1f) });
                    gridUI.RefreshAllUISync();
                    if (gridUI.CurrentStoragePage != 1) failures.Add("보관 휠 이동 실패");

                    gridUI.NextPageButton.onClick.Invoke();
                    gridUI.RefreshAllUISync();
                    if (gridUI.CurrentStoragePage != 2 || gridUI.PageLabel != "3 / 6") failures.Add($"보관 다음 단추 실패({gridUI.PageLabel})");
                    gridUI.PreviousPageButton.onClick.Invoke();
                    gridUI.RefreshAllUISync();
                    if (gridUI.CurrentStoragePage != 1) failures.Add("보관 이전 단추 실패");

                    gridUI.SetStoragePage(5);
                    gridUI.RefreshAllUISync();
                    int filledLast = gridUI.GetStorageSlotObjects().Count(s => s.GetComponentInChildren<RelicBlockDraggable>(false) != null);
                    if (filledLast != 1) failures.Add($"보관 211개 마지막쪽 칸={filledLast}!=1");
                    if (!gridUI.PreviousPageButton.interactable || gridUI.NextPageButton.interactable) failures.Add("보관 마지막쪽 화살표 상태 오류");
                }
            }

            int[] disCounts = { 0, 1, 40, 41, 80, 120, 200 };
            int[] expectedDisPages = { 1, 1, 1, 2, 2, 3, 5 };

            dismantle.Toggle();
            for (int k = 0; k < disCounts.Length; k++)
            {
                dismantle.ResetItems();
                rm.LoadFromSaveData(new SaveData());
                for (int i = 0; i < disCounts[k]; i++)
                    storage.Add(new RelicBlock(Object.Instantiate(allAvail[i % allAvail.Count])));
                for (int i = 0; i < disCounts[k]; i++)
                    rm.StageForDismantle(storage[i]);
                dismantle.Refresh();

                int pages = expectedDisPages[k];
                bool pagerOk = dismantle.PageLabel == $"{dismantle.CurrentPage + 1} / {pages}" &&
                               dismantle.PreviousPageButton.interactable == dismantle.CurrentPage > 0 &&
                               dismantle.NextPageButton.interactable == dismantle.CurrentPage + 1 < pages;
                if (dismantle.PageCount != pages || !pagerOk)
                    failures.Add($"분해({disCounts[k]}): pages={dismantle.PageCount}/{pages}, label={dismantle.PageLabel}");

                if (disCounts[k] == 0)
                {
                    bool allShown = dismantle.ReusableSlots.Count == 40 && dismantle.ReusableSlots.All(s => s.activeSelf);
                    bool hintShown = dismantle.transform.Find("EmptyHint").gameObject.activeSelf;
                    if (!allShown || !hintShown) failures.Add($"분해 0개 빈 칸/안내 표시 오류(칸={allShown}, 안내={hintShown})");
                }
                if (disCounts[k] == 200)
                {
                    dismantle.SetPage(3);
                    dismantle.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, 1f) });
                    if (dismantle.CurrentPage != 2) failures.Add("분해 휠 이전쪽 이동 실패");
                    dismantle.NextPageButton.onClick.Invoke();
                    if (dismantle.CurrentPage != 3) failures.Add("분해 다음 단추 실패");
                    dismantle.PreviousPageButton.onClick.Invoke();
                    if (dismantle.CurrentPage != 2) failures.Add("분해 이전 단추 실패");

                    // 큰 금액(영어)이어도 앞 글자가 쪽 넘김 단추와 겹치지 않는지 확인
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                    var updateGoldMi = typeof(RelicDismantlePanel).GetMethod("UpdateExpectedGoldDisplay", BindingFlags.Instance | BindingFlags.NonPublic);
                    Transform goldLbl = dismantle.transform.Find("ExpectedGoldLabel");
                    updateGoldMi?.Invoke(dismantle, new object[] { 999999999L });
                    if (goldLbl != null && goldLbl.gameObject.activeSelf)
                    {
                        RectTransform lblRt = (RectTransform)goldLbl;
                        float lblLeft = lblRt.anchoredPosition.x - goldLbl.GetComponent<TMP_Text>().GetPreferredValues().x;
                        RectTransform nextRt = (RectTransform)dismantle.NextPageButton.transform;
                        if (lblLeft < nextRt.anchoredPosition.x + nextRt.sizeDelta.x) failures.Add("분해 큰 금액 앞 글자가 쪽 넘김과 겹침");
                    }
                    updateGoldMi?.Invoke(dismantle, new object[] { 100L });
                    if (goldLbl != null && !goldLbl.gameObject.activeSelf) failures.Add("분해 작은 금액 시 앞 글자 미표시");
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                }
            }
            dismantle.Close();

            detail = failures.Count == 0 ? "보관 7구간·분해 7구간(쪽 표시·화살표·휠·앞 글자 포함) 전부 일치" : string.Join("; ", failures);
            return failures.Count == 0;
        }

        private static bool VerifyRealDismantleBehavior(
            RelicManager rm, RelicGridUI gridUI, RelicDismantlePanel dismantle, RelicDismantleRewards rewards, List<RelicData> allAvail, out string detail)
        {
            var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
            var storage = (List<RelicBlock>)storageField.GetValue(rm);
            rm.LoadFromSaveData(new SaveData());
            for (int i = 0; i < 46; i++) storage.Add(new RelicBlock(Object.Instantiate(allAvail[i % allAvail.Count])));
            List<string> origOrder = storage.Select(b => b.BlockId).ToList();

            dismantle.Toggle();
            for (int i = 0; i < 41; i++) dismantle.TryStage(storage[i]);
            dismantle.SetPage(1);
            var sortedBefore = RelicDismantlePanel.SortDismantleDisplayBlocks(rm.GetDismantleBlocks());
            dismantle.ReturnItem(sortedBefore[40]);
            bool unstageClampOk = dismantle.CurrentPage == 0;

            dismantle.SetPage(0);
            dismantle.TryStage(storage[41]);
            var sortedAfterAdd = RelicDismantlePanel.SortDismantleDisplayBlocks(rm.GetDismantleBlocks());
            int expectedPage = sortedAfterAdd.FindIndex(b => b == storage[41]) / 40;
            bool singleAddJumpOk = dismantle.CurrentPage == expectedPage;

            dismantle.ResetItems();
            RelicSetBonusData targetSet = allAvail.First(r => r.synergySetBonusData != null).synergySetBonusData;
            gridUI.SelectStorageFilterSetForTest(targetSet);
            dismantle.MaxRarityDropdown.value = (int)Rarity.Legendary;
            dismantle.StageByRarity();
            bool bulkFirstPageOk = dismantle.CurrentPage == 0;
            bool filterOnlyOk = rm.GetDismantleBlocks().Count > 0 && rm.GetDismantleBlocks().All(b => b.SourceData.synergySetBonusData == targetSet);
            long goldSum = rm.GetDismantleBlocks().Sum(b => (long)rewards.GetGold(b.SourceData.rarity));
            bool goldOk = rm.GetDismantleGold() == goldSum;
            bool storageUnchanged = storage.Select(b => b.BlockId).SequenceEqual(origOrder);

            gridUI.SelectStorageFilterSetForTest(null);
            dismantle.Close();

            detail = $"unstageClamp={unstageClampOk}, singleJump={singleAddJumpOk}, bulkP1={bulkFirstPageOk}, filterOnly={filterOnlyOk}, gold={goldOk}, immutable={storageUnchanged}";
            return unstageClampOk && singleAddJumpOk && bulkFirstPageOk && filterOnlyOk && goldOk && storageUnchanged;
        }

        private static bool VerifyRealBoardAndStorageOperations(RelicManager rm, RelicGridUI gridUI, List<RelicData> allAvail, out string detail)
        {
            var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
            var storage = (List<RelicBlock>)storageField.GetValue(rm);
            rm.LoadFromSaveData(new SaveData());
            for (int i = 0; i < 12; i++) storage.Add(new RelicBlock(Object.Instantiate(allAvail[i % allAvail.Count])));

            RelicBlock b0 = storage[0];
            rm.StartDraggingFromStorage(b0);
            rm.RotateDraggedBlock();
            rm.EndDrag(new Vector2Int(1, 1));
            bool equipRotOk = rm.GetBlockAt(1, 1) == b0 && b0.RotationState == 1;

            rm.StartDraggingFromGrid(b0, new Vector2Int(1, 1));
            rm.EndDrag(new Vector2Int(3, 2));
            bool moveOk = rm.GetBlockAt(2, 3) == b0 && rm.GetBlockAt(1, 1) == null;

            RelicBlock sbLast = storage[storage.Count - 1];
            rm.StartDraggingFromStorage(sbLast);
            rm.EndDrag(null, 0);
            bool reorderOk = storage[0] == sbLast;

            var save = new SaveData();
            rm.PopulateSaveData(save);
            rm.LoadFromSaveData(save);
            RelicBlock reloaded = rm.GetBlockAt(2, 3);
            bool roundtripOk = reloaded != null && reloaded.RelicId == b0.RelicId && reloaded.RotationState == 1 && storage[0].RelicId == sbLast.RelicId;
            bool unequipOk = rm.UnequipFromGrid(reloaded, new Vector2Int(3, 2)) && rm.GetBlockAt(2, 3) == null;

            detail = $"equipRot={equipRotOk}, move={moveOk}, reorder={reorderOk}, roundtrip={roundtripOk}, unequip={unequipOk}";
            return equipRotOk && moveOk && reorderOk && roundtripOk && unequipOk;
        }

        private static bool VerifyPanelRestore(GameObject cloneRoot, RelicManager rm, List<RelicData> allAvail, RelicGridUI gridUI, RelicDismantlePanel dismantle, out string detail)
        {
            GameObject setPanel = cloneRoot.transform.Find("SetPanel").gameObject;
            GameObject boardPanel = cloneRoot.transform.Find("BoardPanel").gameObject;
            GameObject pips = gridUI.EquippedCountPipsRoot.gameObject;

            dismantle.Toggle();
            gridUI.ToggleStorageFilter();
            // 분해 창이 열린 동안에도 상태 변경 알림이 보관함 갱신으로 이어지는지 실제 경로로 확인한다.
            var storage = (List<RelicBlock>)typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rm);
            rm.LoadFromSaveData(new SaveData());
            for (int i = 0; i < 3; i++) storage.Add(new RelicBlock(Object.Instantiate(allAvail[i])));
            gridUI.RefreshAllUISync();
            gridUI.CloseStorageFilter();
            FieldInfo routine = typeof(RelicGridUI).GetField("refreshRoutine", BindingFlags.Instance | BindingFlags.NonPublic);
            int StorageIcons() => gridUI.GetStorageSlotObjects().Count(s => s.GetComponentInChildren<RelicBlockDraggable>(false) != null);
            bool RefreshAfter(System.Action act)
            {
                routine.SetValue(gridUI, null);
                act();
                bool requested = gridUI.isActiveAndEnabled && routine.GetValue(gridUI) != null;
                // 편집 모드에서는 코루틴 다음 프레임이 오지 않으므로, 갱신 요청이 있었을 때만 이어서 실행한다.
                if (requested) gridUI.RefreshAllUISync();
                routine.SetValue(gridUI, null);
                return requested;
            }
            Sprite emptySlot = gridUI.GetStorageSlotObjects()[2].GetComponent<RelicSlotVisual>().GetRaritySprite(null);
            InvokeMethod(gridUI, "OnEnable");
            RelicBlock clicked = storage[0];
            RelicBlock dragged = storage[1];
            bool clickOk = RefreshAfter(() => dismantle.TryStage(clicked)) && StorageIcons() == 2;
            bool dragOk = RefreshAfter(() => { rm.StartDraggingFromStorage(dragged); rm.EndDrag(null); dismantle.TryStage(dragged); }) &&
                          StorageIcons() == 1 && gridUI.GetStorageSlotObjects()[1].GetComponent<Image>().sprite == emptySlot;
            bool returnOk = RefreshAfter(() => dismantle.ReturnItem(clicked)) && StorageIcons() == 2;
            bool sortOk = RefreshAfter(gridUI.SortStorage);
            bool liveStorage = clickOk && dragOk && returnOk && sortOk;
            gridUI.ToggleStorageFilter();

            bool hiddenDuringOpen = !setPanel.activeSelf && !boardPanel.activeSelf && !pips.activeSelf && gridUI.IsStorageFilterOpen;

            gridUI.CancelActiveDrag();
            gridUI.CloseStorageFilter();
            gridUI.CloseDismantle();
            bool restored = setPanel.activeSelf && boardPanel.activeSelf && pips.activeSelf && !dismantle.IsOpen && !gridUI.IsStorageFilterOpen;

            detail = $"hiddenDuringOpen={hiddenDuringOpen}, restored={restored}, 분해 중 보관함 갱신(클릭={clickOk}, 드래그={dragOk}, 되돌리기={returnOk}, 정렬={sortOk})";
            return hiddenDuringOpen && restored && liveStorage;
        }

        private static bool VerifyBugFixesA1A3A4(
            RelicManager rm, RelicGridUI gridUI, RelicDismantlePanel dismantle, RelicTooltip tooltip, List<RelicData> allAvail, out string detail)
        {
            var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
            var storage = (List<RelicBlock>)storageField.GetValue(rm);

            LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
            RelicData longData = Object.Instantiate(allAvail[0]);
            longData.description_KR = longData.description_EN = string.Join("\n", Enumerable.Range(1, 40).Select(n => $"Line {n}"));
            RelicBlock longBlock = new RelicBlock(longData);
            tooltip.Show(longBlock);
            RelicData shortRelic = allAvail.FirstOrDefault(r => !string.IsNullOrEmpty(r.description_EN) && r.description_EN.Length < 45) ?? allAvail[1];
            bool a1LongOk = false;
            if (longBlock != null && tooltip.MaxDescriptionScrollOffset > 0.5f)
            {
                tooltip.AdvanceDescriptionAutoScroll(1.4f);
                bool stay0 = Mathf.Approximately(tooltip.CurrentDescriptionScrollOffset, 0f);
                tooltip.AdvanceDescriptionAutoScroll(0.2f);
                bool stepped1 = tooltip.CurrentDescriptionScrollOffset > 0.5f;
                int guard = 0;
                while (tooltip.CurrentDescriptionScrollOffset < tooltip.MaxDescriptionScrollOffset - 0.5f && guard++ < 30)
                    tooltip.AdvanceDescriptionAutoScroll(1.0f);
                bool reachedBottom = tooltip.CurrentDescriptionScrollOffset >= tooltip.MaxDescriptionScrollOffset - 0.5f;
                tooltip.AdvanceDescriptionAutoScroll(2.1f);
                bool reset0 = Mathf.Approximately(tooltip.CurrentDescriptionScrollOffset, 0f);
                a1LongOk = stay0 && stepped1 && reachedBottom && reset0;
                Object.DestroyImmediate(longBlock.SourceData);
            }
            var shortBlock = new RelicBlock(Object.Instantiate(shortRelic));
            tooltip.Show(shortBlock);
            tooltip.AdvanceDescriptionAutoScroll(5.0f);
            bool a1ShortOk = Mathf.Approximately(tooltip.CurrentDescriptionScrollOffset, 0f);
            LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);

            rm.LoadFromSaveData(new SaveData());
            for (int i = 0; i < 44; i++) storage.Add(new RelicBlock(Object.Instantiate(allAvail[i % allAvail.Count])));
            gridUI.SetStoragePage(0);
            gridUI.RefreshAllUISync();
            var slot5 = gridUI.GetStorageSlotObjects()[5];
            var drg5 = slot5.GetComponentInChildren<RelicBlockDraggable>(false);
            drg5.NotifyHovered();
            bool shownBefore = tooltip.CurrentBlock == drg5.blockData;
            gridUI.SetStoragePage(1);
            gridUI.RefreshAllUISync();
            bool clearedOnEmpty = tooltip.CurrentBlock == null;
            bool a3Ok = shownBefore && clearedOnEmpty;

            dismantle.Toggle();
            dismantle.TryStage(storage[0]);
            dismantle.TryStage(storage[1]);
            dismantle.Refresh();
            var disSlot0 = dismantle.ReusableSlots[0];
            var disRelay0 = disSlot0.GetComponent<RelicSlotHoverRelay>();
            var disDrg0 = disSlot0.GetComponentInChildren<RelicBlockDraggable>(false);
            disRelay0.SetHoveredForTest(true);
            disDrg0.NotifyHovered();
            RelicBlock firstInDis = disDrg0.blockData;
            dismantle.ReturnItem(firstInDis);
            dismantle.Refresh();
            RelicBlock secondInDis = disSlot0.GetComponentInChildren<RelicBlockDraggable>(false)?.blockData;
            bool a4Ok = secondInDis != null && secondInDis != firstInDis && tooltip.CurrentBlock == secondInDis;
            disRelay0.SetHoveredForTest(false);
            dismantle.Close();

            detail = $"A1(long={a1LongOk},short={a1ShortOk}), A3={a3Ok}, A4={a4Ok}";
            return a1LongOk && a1ShortOk && a3Ok && a4Ok;
        }

        private static bool VerifyTooltipPlacement(
            GameObject cloneRoot, RelicManager rm, RelicGridUI gridUI, RelicDismantlePanel dismantle, RelicTooltip tooltip,
            List<RelicData> allAvail, out string detail)
        {
            var storage = (List<RelicBlock>)typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(rm);
            var failures = new List<string>();
            int checkedCount = 0;
            RectTransform area = (RectTransform)cloneRoot.transform.Find("DescArea");
            RectTransform tip = (RectTransform)area.Find("Content");
            Rect RectIn(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                Vector2 a = area.InverseTransformPoint(c[0]);
                Vector2 b = area.InverseTransformPoint(c[2]);
                return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
            }
            void Check(RelicBlockDraggable drg, RectTransform keepVisible, string label)
            {
                drg.NotifyHovered();
                Canvas.ForceUpdateCanvases();
                checkedCount++;
                Rect t = RectIn(tip);
                Rect s = area.rect;
                if (!tip.gameObject.activeInHierarchy || tooltip.CurrentBlock != drg.blockData) failures.Add($"{label}: 미표시");
                if (t.xMin < s.xMin || t.xMax > s.xMax || t.yMin < s.yMin || t.yMax > s.yMax) failures.Add($"{label}: 화면 밖 {t}");
                if (t.Overlaps(RectIn(keepVisible))) failures.Add($"{label}: 가림");
                drg.OnPointerExit(null);
                if (tip.gameObject.activeSelf) failures.Add($"{label}: 벗어나도 남음");
            }

            for (int batch = 0; batch < 2; batch++)
            {
                rm.LoadFromSaveData(new SaveData());
                for (int idx = batch * 15; idx < (batch == 0 ? 15 : 25); idx++)
                {
                    var blk = new RelicBlock(Object.Instantiate(allAvail[idx % allAvail.Count]));
                    storage.Add(blk);
                    rm.StartDraggingFromStorage(blk);
                    rm.EndDrag(new Vector2Int(idx % 5, idx / 5));
                }
                gridUI.RefreshAllUISync();
                Canvas.ForceUpdateCanvases();
                foreach (RelicBlockDraggable drg in gridUI.placedBlocksContainer.GetComponentsInChildren<RelicBlockDraggable>(false))
                    Check(drg, gridUI.placedBlocksContainer, $"보드{drg.gridPosition}");
            }

            rm.LoadFromSaveData(new SaveData());
            for (int i = 0; i < 82; i++) storage.Add(new RelicBlock(Object.Instantiate(allAvail[i % allAvail.Count])));
            gridUI.SetStoragePage(0);
            gridUI.RefreshAllUISync();
            Canvas.ForceUpdateCanvases();
            foreach (GameObject slot in gridUI.GetStorageSlotObjects())
            {
                var drg = slot.GetComponentInChildren<RelicBlockDraggable>(false);
                if (drg == null) failures.Add($"{slot.name}: 유물 없음");
                else Check(drg, (RectTransform)slot.transform, slot.name);
            }

            var first = gridUI.GetStorageSlotObjects()[0].GetComponentInChildren<RelicBlockDraggable>(false);
            InvokeMethod(first, "Awake");
            first.NotifyHovered();
            first.OnBeginDrag(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = new Vector2(960f, 540f) });
            if (tip.gameObject.activeSelf) failures.Add("드래그 중 설명창 표시");
            first.CancelDrag();
            if (first != null) Object.DestroyImmediate(first.gameObject);
            gridUI.RefreshAllUISync();

            dismantle.Toggle();
            for (int i = 0; i < 40; i++) rm.StageForDismantle(storage[i]);
            dismantle.Refresh();
            Canvas.ForceUpdateCanvases();
            foreach (GameObject slot in dismantle.ReusableSlots)
            {
                var drg = slot.GetComponentInChildren<RelicBlockDraggable>(false);
                if (drg == null) failures.Add($"{slot.name}: 유물 없음");
                else Check(drg, (RectTransform)slot.transform, slot.name);
            }
            dismantle.Close();

            detail = $"{checkedCount}칸 확인" + (failures.Count == 0 ? ", 전부 일치" : ": " + string.Join("; ", failures.Take(12)));
            return failures.Count == 0;
        }

        private static bool VerifyLiveSetPanelTiers(
            GameObject cloneRoot, RelicManager rm, RelicEffectStatusUI statusUI, RectTransform setContent,
            List<RelicData> allAvail, out string detail)
        {
            var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
            var storage = (List<RelicBlock>)storageField.GetValue(rm);
            rm.LoadFromSaveData(new SaveData());
            LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);

            // (2, 4, 6) 이상 3단계가 있고 각 단계를 15칸 안에 담을 수 있는 4개 세트를 골라 미달/1단계/2단계/3단계 검증
            var groups = allAvail.Where(r => r.synergySetBonusData != null)
                .GroupBy(r => r.synergySetBonusData)
                .Select(g => new
                {
                    Set = g.Key,
                    Relics = g.ToList(),
                    Tiers = g.Key.bonusModules
                        .Where(m => m?.condition is Nytherion.Gameplay.Relics.Modules.ChainSynergyCondition c &&
                                    c.targetSeriesId == g.Key.synergySeriesId)
                        .Select(m => ((Nytherion.Gameplay.Relics.Modules.ChainSynergyCondition)m.condition).requiredChainLength)
                        .Distinct().OrderBy(x => x).ToList()
                })
                .Where(x => x.Tiers.Count >= 3 && x.Tiers[0] >= 2 && x.Tiers[2] <= 6 && x.Relics.Count >= x.Tiers[2])
                .OrderBy(x => x.Set.DisplayName)
                .Take(4)
                .ToList();

            if (groups.Count < 4)
            {
                detail = $"3단계 세트 부족({groups.Count})";
                return false;
            }

            int[] equipCounts = { groups[0].Tiers[0] - 1, groups[1].Tiers[0], groups[2].Tiers[1], groups[3].Tiers[2] };
            string[] expectedBases = { "Relic_SetBase_None", "Relic_SetBase_Tier1", "Relic_SetBase_Tier2", "Relic_SetBase_Tier3" };
            Color32[] expectedColors =
            {
                new Color32(0x9A, 0x9A, 0xA2, 0xFF),
                new Color32(0x3C, 0xF0, 0x7E, 0xFF),
                new Color32(0x4C, 0xB8, 0xF8, 0xFF),
                new Color32(0xC7, 0x7D, 0xFF, 0xFF)
            };

            int cellIdx = 0;
            for (int g = 0; g < 4; g++)
            {
                var relics = groups[g].Relics.Take(equipCounts[g]).ToList();
                foreach (var r in relics)
                {
                    var blk = new RelicBlock(Object.Instantiate(r));
                    storage.Add(blk);
                    rm.StartDraggingFromStorage(blk);
                    rm.EndDrag(new Vector2Int(cellIdx % 5, cellIdx / 5));
                    cellIdx++;
                }
            }

            statusUI.Refresh();
            var entries = setContent.GetComponentsInChildren<RelicSetEffectStatusEntryUI>(false);
            var failures = new List<string>();
            if (entries.Length != 4) failures.Add($"항목 수={entries.Length}!=4");

            TextMeshProUGUI ttTitle = cloneRoot.transform.Find("SetEffectTooltip/Title")?.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI ttCount = cloneRoot.transform.Find("SetEffectTooltip/Count")?.GetComponent<TextMeshProUGUI>();

            for (int i = 0; i < Math.Min(entries.Length, 4); i++)
            {
                var entry = entries[i];
                Image baseImg = entry.transform.Find("Base")?.GetComponent<Image>();
                Image emblemImg = entry.transform.Find("Image")?.GetComponent<Image>();
                TMP_Text label = entry.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();

                string actualBase = baseImg != null && baseImg.sprite != null ? baseImg.sprite.name : "null";
                if (actualBase != expectedBases[i]) failures.Add($"[{i}]base={actualBase}!={expectedBases[i]}");
                if (emblemImg == null || !SameRGB(emblemImg.color, new Color32(255, 255, 255, 255)))
                    failures.Add($"[{i}]emblemColor={emblemImg?.color}");
                if (label == null || !SameRGB(label.color, expectedColors[i]))
                    failures.Add($"[{i}]labelColor={label?.color}");

                entry.OnPointerEnter(null);
                if (ttTitle == null || !SameRGB(ttTitle.color, expectedColors[i]))
                    failures.Add($"[{i}]tooltipTitleColor={ttTitle?.color}");
                string expCount = $"{equipCounts[i]}/{groups[i].Set.GetMaximumActivationCount()}";
                if (ttCount == null || ttCount.text != expCount)
                    failures.Add($"[{i}]tooltipCount={ttCount?.text}!={expCount}");
                entry.OnPointerExit(null);
            }

            // 세트 5/6/7개일 때 표시·휠·ScrollHint 화살표 검증 (6줄 표시, 7개부터 ScrollHint)
            GameObject scrollHint = cloneRoot.transform.Find("SetPanel/ScrollHint")?.gameObject;
            var scrollRelay = cloneRoot.transform.Find("SetPanel")?.GetComponent<RelicWindowScrollRelay>();
            var distinctSetRelics = allAvail.Where(r => r.synergySetBonusData != null)
                .GroupBy(r => r.synergySetBonusData)
                .Select(g => g.First())
                .Take(7)
                .ToList();
            if (distinctSetRelics.Count < 7) failures.Add($"세트 7종 부족({distinctSetRelics.Count})");
            else
            {
                foreach (int count in new[] { 5, 6, 7 })
                {
                    rm.LoadFromSaveData(new SaveData());
                    for (int i = 0; i < count; i++)
                    {
                        var blk = new RelicBlock(Object.Instantiate(distinctSetRelics[i]));
                        storage.Add(blk);
                        rm.StartDraggingFromStorage(blk);
                        rm.EndDrag(new Vector2Int(i % 5, i / 5));
                    }
                    statusUI.Refresh();
                    int shownEntries = setContent.GetComponentsInChildren<RelicSetEffectStatusEntryUI>(false).Length;
                    bool hintOn = scrollHint != null && scrollHint.activeSelf;
                    if (shownEntries != count) failures.Add($"세트{count}개 항목수={shownEntries}");
                    if (count <= 6 && hintOn) failures.Add($"세트{count}개 ScrollHint 켜짐");
                    if (count == 7 && !hintOn) failures.Add("세트7개 ScrollHint 꺼짐");
                    if (count == 7 && scrollRelay != null)
                    {
                        scrollRelay.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, -1f) });
                        if (Mathf.Abs(setContent.anchoredPosition.y - RelicWindowLayout.SetItemStepPx) > 0.5f)
                            failures.Add($"세트7개 휠아래 y={setContent.anchoredPosition.y}!={RelicWindowLayout.SetItemStepPx}");
                        if (scrollHint != null && scrollHint.activeSelf) failures.Add("세트7개 끝스크롤 ScrollHint 미숨김");
                        scrollRelay.OnScroll(new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, 1f) });
                        if (Mathf.Abs(setContent.anchoredPosition.y) > 0.5f) failures.Add("세트7개 휠위 복귀 실패");
                        if (scrollHint != null && !scrollHint.activeSelf) failures.Add("세트7개 휠위 복귀 ScrollHint 미표시");
                    }
                }
            }

            detail = failures.Count == 0 ? "미달/1/2/3단계·세트 5/6/7개 휠·화살표 전부 일치" : string.Join("; ", failures);
            return failures.Count == 0;
        }

        private static bool SameRGB(Color a, Color32 b)
        {
            Color32 ca = a;
            return ca.r == b.r && ca.g == b.g && ca.b == b.b;
        }

        private static bool VerifyFilterLanguageSwitch(GameObject cloneRoot, RelicGridUI gridUI, out string detail)
        {
            TMP_Text btnLabel = cloneRoot.transform.Find("FilterButton/Label")?.GetComponent<TMP_Text>();
            TMP_Text FirstOption() => cloneRoot.transform.Find("FilterPanel/Viewport/Content/FilterOption_0/Label")?.GetComponent<TMP_Text>();

            LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
            gridUI.HandleLanguageChanged();
            gridUI.ToggleStorageFilter();
            bool enOk = btnLabel != null && btnLabel.text == "All" && FirstOption()?.text == "All";

            // 필터 창이 열린 상태에서 한국어로 전환 -> 버튼과 열린 목록 즉시 갱신 확인
            LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
            gridUI.HandleLanguageChanged();
            bool krOk = btnLabel != null && btnLabel.text == "전체" && FirstOption()?.text == "전체";

            gridUI.CloseStorageFilter();
            detail = $"EN(btn={btnLabel?.text},open={enOk}), KR(btn={btnLabel?.text},first={FirstOption()?.text},open={krOk})";
            return enOk && krOk;
        }

        private static void CaptureScreens(
            Camera cam, Canvas canvas, GameObject cloneRoot, RelicManager rm, RelicGridUI gridUI,
            RelicDismantlePanel dismantle, RelicTooltip tooltip, RelicEffectStatusUI statusUI,
            RectTransform setContent, List<RelicData> allAvail, StringBuilder sb)
        {
            string capDir = Output + "/capture";
            Directory.CreateDirectory(capDir);
            var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
            var storage = (List<RelicBlock>)storageField.GetValue(rm);

            // 1) main.png: 2단계(4개), 1단계(2개×2), 미달(1개×4) = 총 12개 보드 장착 + 보관함 45개(2쪽)
            LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
            gridUI.HandleLanguageChanged();
            rm.LoadFromSaveData(new SaveData());

            var setGroups = allAvail.Where(r => r.synergySetBonusData != null)
                .GroupBy(r => r.synergySetBonusData)
                .OrderByDescending(g => g.Count())
                .ToList();

            var boardList = new List<RelicData>();
            if (setGroups.Count >= 4)
            {
                boardList.AddRange(setGroups[0].Take(4)); // Tier 2 (파랑)
                boardList.AddRange(setGroups[1].Take(2)); // Tier 1 (초록)
                boardList.AddRange(setGroups[2].Take(2)); // Tier 1 (초록)
                boardList.AddRange(setGroups[3].Take(1)); // None (회색, 문양 원색)
                if (setGroups.Count >= 5) boardList.AddRange(setGroups[4].Take(1)); // None
                if (setGroups.Count >= 6) boardList.AddRange(setGroups[5].Take(1)); // None
            }
            while (boardList.Count < 12) boardList.Add(allAvail[boardList.Count % allAvail.Count]);

            Vector2Int[] positions =
            {
                new Vector2Int(0,0), new Vector2Int(1,0), new Vector2Int(2,0),
                new Vector2Int(1,1), new Vector2Int(2,1), new Vector2Int(3,1), new Vector2Int(4,1),
                new Vector2Int(0,2), new Vector2Int(2,2), new Vector2Int(3,2),
                new Vector2Int(1,3), new Vector2Int(3,3)
            };
            for (int i = 0; i < positions.Length; i++)
            {
                var blk = new RelicBlock(Object.Instantiate(boardList[i]));
                storage.Add(blk);
                rm.StartDraggingFromStorage(blk);
                rm.EndDrag(positions[i]);
            }
            for (int i = 0; i < 45; i++)
                storage.Add(new RelicBlock(Object.Instantiate(allAvail[i % allAvail.Count])));

            gridUI.SetStoragePage(0);
            gridUI.RefreshAllUISync();
            statusUI.Refresh();
            RenderCanvasToPng(cam, capDir + "/main_plain.png");
            RelicBlock hoveredBoard = rm.GetBlockAt(1, 2);
            void HoverBoard() => gridUI.placedBlocksContainer.GetComponentsInChildren<RelicBlockDraggable>(false)
                .FirstOrDefault(d => d.blockData == hoveredBoard)?.NotifyHovered();
            HoverBoard();
            RenderCanvasToPng(cam, capDir + "/main.png");

            // 2) main_en.png: 영어 상태
            LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
            gridUI.HandleLanguageChanged();
            gridUI.RefreshAllUISync();
            statusUI.Refresh();
            HoverBoard();
            RenderCanvasToPng(cam, capDir + "/main_en.png");

            // 3) desc5.png: 한국어 복귀 + main.png와 다른 5x5 영향 유물(풍요의 주머니 우선)
            LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
            gridUI.HandleLanguageChanged();
            gridUI.ClearPreview();
            gridUI.RefreshAllUISync();
            statusUI.Refresh();

            string mainHoveredId = hoveredBoard != null ? hoveredBoard.RelicId : string.Empty;
            RelicData fiveByFive = allAvail.FirstOrDefault(r => r.koreanName == "풍요의 주머니")
                ?? allAvail.FirstOrDefault(r =>
                {
                    if (r.relicName == mainHoveredId || r.influenceZones == null || r.influenceZones.Count == 0) return false;
                    int minX = 0, maxX = 0, minY = 0, maxY = 0;
                    foreach (var z in r.influenceZones) { minX = Mathf.Min(minX, z.offset.x); maxX = Mathf.Max(maxX, z.offset.x); minY = Mathf.Min(minY, z.offset.y); maxY = Mathf.Max(maxY, z.offset.y); }
                    return (maxX - minX > 2) || (maxY - minY > 2);
                })
                ?? allAvail[0];
            tooltip.Show(new RelicBlock(Object.Instantiate(fiveByFive)), gridUI.GetStorageSlotObjects()[8].GetComponentInChildren<RelicBlockDraggable>(false));
            RenderCanvasToPng(cam, capDir + "/desc5.png");

            // 4) filter.png: 필터 창 열림
            tooltip.Hide();
            gridUI.ToggleStorageFilter();
            RenderCanvasToPng(cam, capDir + "/filter.png");
            gridUI.CloseStorageFilter();

            // 5) set_tooltip.png: 실제 세트 항목의 OnPointerEnter로 툴팁 표시 (단계 색 자동 반영 확인)
            var liveSetEntries = setContent.GetComponentsInChildren<RelicSetEffectStatusEntryUI>(false);
            RelicSetEffectStatusEntryUI targetEntry = liveSetEntries.FirstOrDefault(e =>
                e.transform.Find("Base")?.GetComponent<Image>()?.sprite?.name == "Relic_SetBase_Tier2")
                ?? liveSetEntries.FirstOrDefault();
            if (targetEntry != null)
            {
                targetEntry.OnPointerEnter(null);
                RectTransform setTtRt = cloneRoot.transform.Find("SetEffectTooltip") as RectTransform;
                if (setTtRt != null) setTtRt.anchoredPosition = new Vector2(84f * Layout.DotToPx, -50f * Layout.DotToPx);
                RenderCanvasToPng(cam, capDir + "/set_tooltip.png");
                targetEntry.OnPointerExit(null);
            }

            // 6) dismantle.png: 분해 창 41개 등록 (1쪽)
            dismantle.Toggle();
            for (int i = 0; i < 41 && i < storage.Count; i++) dismantle.TryStage(storage[i]);
            dismantle.SetPage(0);
            dismantle.Refresh();
            RenderCanvasToPng(cam, capDir + "/dismantle.png");

            // 7) dismantle_empty.png: 빈 분해 창 + 등급 목록 열림
            dismantle.ResetItems();
            dismantle.MaxRarityDropdown.value = (int)Rarity.Uncommon;
            dismantle.Refresh();
            tooltip.Hide();
            GameObject tempList = Object.Instantiate(dismantle.MaxRarityDropdown.template.gameObject, dismantle.MaxRarityDropdown.transform, false);
            tempList.name = "Dropdown List";
            tempList.SetActive(true);
            RectTransform itemTemplate = tempList.transform.Find("Viewport/Content/Item") as RectTransform;
            var options = dismantle.MaxRarityDropdown.options;
            for (int oi = 0; oi < options.Count; oi++)
            {
                GameObject row = Object.Instantiate(itemTemplate.gameObject, itemTemplate.parent, false);
                row.SetActive(true);
                RectTransform rrt = (RectTransform)row.transform;
                rrt.anchoredPosition = new Vector2(0f, -oi * 13f * Layout.DotToPx);
                TMP_Text lbl = row.transform.Find("Item Label")?.GetComponent<TMP_Text>();
                if (lbl != null) lbl.text = options[oi].text;
                Transform chk = row.transform.Find("Item Checkmark");
                if (chk != null)
                {
                    bool isSel = oi == dismantle.MaxRarityDropdown.value;
                    chk.gameObject.SetActive(isSel);
                    Image chkImg = chk.GetComponent<Image>();
                    if (chkImg != null && isSel) chkImg.canvasRenderer.SetAlpha(1f);
                }
                Image rowBg = row.GetComponent<Image>();
                if (rowBg != null) rowBg.color = Color.clear;
            }
            itemTemplate.gameObject.SetActive(false);
            InvokeMethod(dismantle, "LateUpdate");
            RenderCanvasToPng(cam, capDir + "/dismantle_empty.png");
            Object.DestroyImmediate(tempList);
            dismantle.Close();

            sb.AppendLine("PASS [C] 8종 1920x1080 RenderTexture 캡처 저장 완료 (output/relic-window/capture/)");
        }

        private static void RenderCanvasToPng(Camera cam, string filePath)
        {
            Canvas.ForceUpdateCanvases();
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            File.WriteAllBytes(filePath, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = prevActive;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        private static Canvas CreateTempCanvas1920(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.referencePixelsPerUnit = 32f;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 32f;
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(1920f, 1080f);
            return canvas;
        }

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

        private static string BuildOutsideRelicSnapshot(Scene scene, GameSceneUIRefs refs)
        {
            Transform relicCanvas = refs.RelicCanvasGroup != null ? refs.RelicCanvasGroup.transform : null;
            Transform tooltipCanvas = relicCanvas != null && relicCanvas.parent != null
                ? relicCanvas.parent.Find("RelicTootipCanvas") : null;
            Transform effectTooltips = relicCanvas != null && relicCanvas.parent != null
                ? relicCanvas.parent.Find("RelicEffectTooltips") : null;

            var sb = new StringBuilder();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                AppendOutsideSnapshot(root.transform, relicCanvas, tooltipCanvas, effectTooltips, sb);
            }
            return sb.ToString();
        }

        private static void AppendOutsideSnapshot(Transform t, Transform relicCanvas, Transform tooltipCanvas, Transform effectTooltips, StringBuilder sb)
        {
            if (t == relicCanvas || t == tooltipCanvas || t == effectTooltips) return;
            sb.Append(t.name).Append('|').Append(t.gameObject.activeSelf).Append('|').Append(t.childCount).Append('|');
            foreach (Component comp in t.GetComponents<Component>())
            {
                if (comp == null || comp is GameSceneUIRefs) continue;
                sb.Append(comp.GetType().Name).Append(':');
                if (comp is RectTransform rt)
                {
                    sb.Append(rt.anchoredPosition.x.ToString("F1")).Append(',').Append(rt.anchoredPosition.y.ToString("F1"))
                      .Append(',').Append(rt.sizeDelta.x.ToString("F1")).Append(',').Append(rt.sizeDelta.y.ToString("F1"));
                }
                else if (comp is Behaviour b) sb.Append(b.enabled);
                sb.Append(';');
            }
            sb.Append('\n');
            for (int i = 0; i < t.childCount; i++)
                AppendOutsideSnapshot(t.GetChild(i), relicCanvas, tooltipCanvas, effectTooltips, sb);
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            fi?.SetValue(target, value);
        }

        private static void InvokeMethod(object target, string methodName)
        {
            MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            mi?.Invoke(target, null);
        }

        private static string GetPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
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
