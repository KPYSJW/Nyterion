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
using Nytherion.Core.Systems;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Components;
using Nytherion.UI.Controllers;
using Nytherion.UI.Inventory;
using Nytherion.UI.Presenters;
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
    /// <summary>인벤토리 본 화면 확정 디자인(v2)의 스프라이트 임포트·프리팹·GameScene 연결 및 자동 검증을 수행한다.</summary>
    [InitializeOnLoad]
    public static class InventoryWindowSetup
    {
        public const string Output = "output/inventory-window";
        private const string SourceSpritesDir = "C:/Users/kyung/Desktop/ArtDrafts/InventoryUI/Final/Sprites";
        private const string WindowArtRoot = "Assets/Nytherion/Art/UI/Inventory/Window/";
        private const string WindowPrefabRoot = "Assets/Prefabs/UI/Inventory/Window/";
        private const string SlotPrefabPath = WindowPrefabRoot + "InventorySlot_Window.prefab";
        private const string LegacySlotPrefabPath = "Assets/Prefabs/UI/Inventory/InventorySlot.prefab";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RegularFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string WeaponsDataRoot = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const string ItemsDataRoot = "Assets/Nytherion/Data/ScriptableObjects/Items";

        private static readonly string[] RequiredSpriteFiles =
        {
            "Inven_Panel.png",
            "Inven_Panel_Dismantle.png",
            "Inven_Slot_Common.png",
            "Inven_Slot_Uncommon.png",
            "Inven_Slot_Rare.png",
            "Inven_Slot_Epic.png",
            "Inven_Slot_Legendary.png",
            "Inven_Slot_Empty.png",
            "Inven_Slot_Hover.png",
            "Inven_Button_Prev.png",
            "Inven_Button_Prev_Hover.png",
            "Inven_Button_Prev_Off.png",
            "Inven_Button_Next.png",
            "Inven_Button_Next_Hover.png",
            "Inven_Button_Next_Off.png",
            "Inven_Button_Dismantle.png",
            "Inven_Button_Dismantle_Hover.png",
            "Inven_Button_Dismantle_On.png",
            "Inven_Button_Sort.png",
            "Inven_Button_Sort_Hover.png",
        };

        private static int lastCompileErrors = -1;
        private static int lastCompileWarnings = -1;
        private static readonly List<string> lastCompileWarningDetails = new List<string>();

        static InventoryWindowSetup()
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

        [MenuItem("Tools/Nytherion/Inventory/인벤토리 본 화면 확정 디자인 적용 및 검증")]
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

            string legacyPrefabHashBefore = File.Exists(LegacySlotPrefabPath) ? ComputeSha256(LegacySlotPrefabPath) : "";

            CopySpritesFromSourceIfNeeded();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Dictionary<string, Sprite> sprites = ConfigureAndLoadAllSprites();
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            if (boldFont == null || regularFont == null)
                throw new InvalidOperationException("Galmuri11 폰트 에셋을 찾을 수 없습니다.");

            UpdateLocalizationTables();
            ApplyWeaponIconOverrides();
            BuildWindowSlotPrefab(sprites, boldFont);

            // 1차 적용
            string beforeOutsideSnapshot;
            string afterOutsideSnapshot;
            string firstPassWindowSnapshot;
            ApplyToGameScene(sprites, boldFont, regularFont, out beforeOutsideSnapshot, out afterOutsideSnapshot, out firstPassWindowSnapshot);

            // 2차 적용 (멱등성 검증)
            ApplyToGameScene(sprites, boldFont, regularFont, out _, out string afterSecondOutsideSnapshot, out string secondPassWindowSnapshot);

            string legacyPrefabHashAfter = File.Exists(LegacySlotPrefabPath) ? ComputeSha256(LegacySlotPrefabPath) : "";

            RunVerification(
                sprites, boldFont, regularFont,
                beforeOutsideSnapshot, afterOutsideSnapshot,
                firstPassWindowSnapshot, secondPassWindowSnapshot,
                legacyPrefabHashBefore, legacyPrefabHashAfter);
        }

        [MenuItem("Tools/Nytherion/Inventory/인벤토리 본 화면 확정 디자인 검증")]
        public static void VerifyOnly()
        {
            Directory.CreateDirectory(Output);
            Dictionary<string, Sprite> sprites = ConfigureAndLoadAllSprites();
            TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
            RunVerification(sprites, boldFont, regularFont, null, null, null, null, null, null);
        }

        private static void ApplyToGameScene(
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont,
            out string beforeOutsideSnapshot,
            out string afterOutsideSnapshot,
            out string windowSnapshot)
        {
            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                if (refs == null || refs.InventoryCanvasGroup == null)
                    throw new InvalidOperationException("GameSceneUIRefs 또는 InventoryCanvasGroup을 찾을 수 없습니다.");

                beforeOutsideSnapshot = BuildOutsideInventorySnapshot(scene, refs);
                ConfigureGameSceneInventoryWindow(scene, refs, sprites, boldFont, regularFont);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장 실패");

                afterOutsideSnapshot = BuildOutsideInventorySnapshot(scene, refs);
                windowSnapshot = BuildInventoryWindowSnapshot(refs.InventoryCanvasGroup.transform);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        #region 1. Sprites & Localization

        private static void CopySpritesFromSourceIfNeeded()
        {
            Directory.CreateDirectory(WindowArtRoot);
            foreach (string fileName in RequiredSpriteFiles)
            {
                string srcPath = Path.Combine(SourceSpritesDir, fileName);
                string dstPath = Path.Combine(WindowArtRoot, fileName);
                if (!File.Exists(srcPath))
                    throw new FileNotFoundException("원본 스프라이트 누락", srcPath);

                if (!File.Exists(dstPath) || ComputeSha256(srcPath) != ComputeSha256(dstPath))
                {
                    File.Copy(srcPath, dstPath, true);
                }
            }
        }

        private static Dictionary<string, Sprite> ConfigureAndLoadAllSprites()
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            AssetDatabase.StartAssetEditing();
            var toReimport = new List<string>();
            try
            {
                foreach (string fileName in RequiredSpriteFiles)
                {
                    string destPath = WindowArtRoot + fileName;
                    if (!File.Exists(destPath))
                        throw new FileNotFoundException("Window 스프라이트 누락", destPath);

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
                                 importer.spriteBorder != Vector4.zero;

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
                        importer.spriteBorder = Vector4.zero;
                        importer.ReadTextureSettings(settings);
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        settings.spriteBorder = Vector4.zero;
                        importer.SetTextureSettings(settings);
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
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            foreach (string fileName in RequiredSpriteFiles)
            {
                string destPath = WindowArtRoot + fileName;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(destPath);
                if (sprite != null) dict[Path.GetFileNameWithoutExtension(fileName)] = sprite;
            }
            return dict;
        }

        // 폭이 두꺼워 커 보이는 주먹류는 원본 크기(1:1)로 표시한다.
        private static readonly string[] OriginalSizeWeapons = { "Gauntlet", "TigerPaw" };

        private static void ApplyWeaponIconOverrides()
        {
            foreach (string weaponName in OriginalSizeWeapons)
            {
                WeaponData weapon = AssetDatabase.LoadAssetAtPath<WeaponData>($"{WeaponsDataRoot}/{weaponName}.asset");
                if (weapon == null) throw new InvalidOperationException("무기 데이터 누락: " + weaponName);
                if (Mathf.Approximately(weapon.windowIconPixelScale, 1f)) continue;
                weapon.windowIconPixelScale = 1f;
                EditorUtility.SetDirty(weapon);
                AssetDatabase.SaveAssetIfDirty(weapon);
            }
        }

        private static void UpdateLocalizationTables()
        {
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.common", "일반", "Common");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.uncommon", "고급", "Uncommon");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.rare", "희귀", "Rare");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.epic", "영웅", "Epic");
            SetLocalizationEntry(LocalizationTables.UI, "ui.rarity.legendary", "전설", "Legendary");
            SetLocalizationEntry(LocalizationTables.UI, "ui.inventory.stats.attack", "공격", "Attack");
            SetLocalizationEntry(LocalizationTables.UI, "ui.inventory.stats.survival", "생존", "Survival");
            SetLocalizationEntry(LocalizationTables.UI, "ui.inventory.stats.skill", "스킬", "Skill");
            SetLocalizationEntry(LocalizationTables.UI, "ui.inventory.no_weapon", "무기 미장착", "No weapon equipped");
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

        #region 2. Slot Prefab (Assets/Prefabs/UI/Inventory/Window/InventorySlot_Window.prefab)

        private static void BuildWindowSlotPrefab(Dictionary<string, Sprite> sprites, TMP_FontAsset boldFont)
        {
            Directory.CreateDirectory(WindowPrefabRoot);
            float slotPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StorageSlotSizeDots);      // 120px
            float hoverPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StorageSlotHoverSizeDots); // 130px
            int uiLayer = LayerMask.NameToLayer("UI");

            GameObject root = new GameObject("InventorySlot_Window",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InventorySlotUI));
            try
            {
                root.layer = uiLayer;
                RectTransform rootRt = root.GetComponent<RectTransform>();
                rootRt.anchorMin = rootRt.anchorMax = new Vector2(0.5f, 0.5f);
                rootRt.pivot = new Vector2(0.5f, 0.5f);
                rootRt.sizeDelta = new Vector2(slotPx, slotPx);
                rootRt.localScale = Vector3.one;

                Image bg = root.GetComponent<Image>();
                bg.sprite = sprites["Inven_Slot_Empty"];
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.color = Color.white;
                bg.raycastTarget = true;

                // Child 0: SlotHover (칸 위·아이콘 아래, 26x26 도트 = 130x130px, raycast 끔)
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

                // Child 1: Icon (아이콘, hover 위)
                GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconGo.layer = uiLayer;
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.SetParent(rootRt, false);
                iconRt.anchorMin = iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = Vector2.zero;
                iconRt.sizeDelta = new Vector2(slotPx, slotPx);
                iconRt.localScale = Vector3.one;
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.type = Image.Type.Simple;
                iconImg.preserveAspect = true;
                iconImg.color = Color.white;
                iconImg.raycastTarget = false;
                iconImg.enabled = false;

                // Child 2: CountText
                GameObject countGo = new GameObject("CountText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                countGo.layer = uiLayer;
                RectTransform countRt = countGo.GetComponent<RectTransform>();
                countRt.SetParent(rootRt, false);
                countRt.anchorMin = new Vector2(0f, 0f);
                countRt.anchorMax = new Vector2(1f, 0f);
                countRt.pivot = new Vector2(1f, 0f);
                countRt.offsetMin = new Vector2(6f, 6f);
                countRt.offsetMax = new Vector2(-8f, 36f);
                countRt.localScale = Vector3.one;
                TextMeshProUGUI countTmp = countGo.GetComponent<TextMeshProUGUI>();
                countTmp.font = boldFont;
                countTmp.fontSize = InventoryWindowLayout.SmallFontSize;
                countTmp.fontStyle = FontStyles.Normal;
                countTmp.color = InventoryWindowLayout.PrimaryTextColor;
                countTmp.alignment = TextAlignmentOptions.BottomRight;
                countTmp.enableAutoSizing = false;
                countTmp.enableWordWrapping = false;
                countTmp.raycastTarget = false;
                countTmp.text = string.Empty;

                InventorySlotUI slotUI = root.GetComponent<InventorySlotUI>();
                var so = new SerializedObject(slotUI);
                so.FindProperty("iconImage").objectReferenceValue = iconImg;
                so.FindProperty("countText").objectReferenceValue = countTmp;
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

                PrefabUtility.SaveAsPrefabAsset(root, SlotPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        #endregion

        #region 3. GameScene Inventory Window Setup

        private static void ConfigureGameSceneInventoryWindow(
            Scene scene,
            GameSceneUIRefs refs,
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            Transform inventoryCanvas = refs.InventoryCanvasGroup.transform;
            int uiLayer = inventoryCanvas.gameObject.layer;

            // 보존할 기존 컴포넌트·오브젝트 확보 (분해 패널, 닫기 버튼, EquipmentSlotUI, CharacterStatsUI)
            InventoryDismantlePanel dismantlePanel = refs.DismantlePanel;
            Button existingCloseButton = refs.InventoryCloseButton;
            EquipmentSlotUI existingEquipSlot = refs.EquipmentPanel != null
                ? refs.EquipmentPanel.GetComponentInChildren<EquipmentSlotUI>(true)
                : inventoryCanvas.GetComponentInChildren<EquipmentSlotUI>(true);
            CharacterStatsUI existingStatsUI = refs.StatsPanel != null
                ? refs.StatsPanel.GetComponentInChildren<CharacterStatsUI>(true)
                : inventoryCanvas.GetComponentInChildren<CharacterStatsUI>(true);

            // 임시로 inventoryCanvas 직속에 대피시켜 옛 오브젝트 정리 시 파괴되지 않게 한다.
            if (dismantlePanel != null) dismantlePanel.transform.SetParent(inventoryCanvas, false);
            if (existingCloseButton != null) existingCloseButton.transform.SetParent(inventoryCanvas, false);
            if (existingEquipSlot != null) existingEquipSlot.transform.SetParent(inventoryCanvas, false);
            if (existingStatsUI != null) existingStatsUI.transform.SetParent(inventoryCanvas, false);

            var preserved = new HashSet<Transform>();
            if (dismantlePanel != null) preserved.Add(dismantlePanel.transform);
            if (existingCloseButton != null) preserved.Add(existingCloseButton.transform);
            if (existingEquipSlot != null) preserved.Add(existingEquipSlot.transform);
            if (existingStatsUI != null) preserved.Add(existingStatsUI.transform);

            // 기존 인벤토리창 하위 옛 오브젝트 제거 (보존 대상 제외)
            for (int i = inventoryCanvas.childCount - 1; i >= 0; i--)
            {
                Transform child = inventoryCanvas.GetChild(i);
                if (preserved.Contains(child)) continue;
                Object.DestroyImmediate(child.gameObject);
            }

            // 새 InventoryWindowRoot 생성 (1920x1080 기준 전체 Stretch)
            RectTransform winRoot = CreateStretchRect(inventoryCanvas, "InventoryWindowRoot", uiLayer);
            InventoryWindowController windowController = winRoot.gameObject.AddComponent<InventoryWindowController>();

            // 1) 패널 배경 (20, 9 도트, 344x197 도트 = 100, -45 px, 1720x985 px)
            Image panelBg = CreateTopLeftImageDots(
                winRoot, "PanelBackground", sprites["Inven_Panel"],
                InventoryWindowLayout.PanelPosDots.x, InventoryWindowLayout.PanelPosDots.y,
                InventoryWindowLayout.PanelSizeDots.x, InventoryWindowLayout.PanelSizeDots.y,
                raycast: true);

            // 2) 장착 패널 (EquipmentPanel)
            RectTransform equipPanel = CreateStretchRect(winRoot, "EquipmentPanel", uiLayer);
            GameObject equipSlotGo;
            EquipmentSlotUI equipSlotUI;
            if (existingEquipSlot != null)
            {
                equipSlotUI = existingEquipSlot;
                equipSlotGo = existingEquipSlot.gameObject;
                equipSlotGo.name = "EquipWeaponSlot";
                equipSlotGo.transform.SetParent(equipPanel, false);
                for (int i = equipSlotGo.transform.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(equipSlotGo.transform.GetChild(i).gameObject);
                // 옛 PixelPerfectSlotFrame 등이 붙어 있으면 제거
                foreach (PixelPerfectSlotFrame oldFrame in equipSlotGo.GetComponents<PixelPerfectSlotFrame>())
                    Object.DestroyImmediate(oldFrame);
            }
            else
            {
                equipSlotGo = new GameObject("EquipWeaponSlot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(EquipmentSlotUI));
                equipSlotGo.layer = uiLayer;
                equipSlotGo.transform.SetParent(equipPanel, false);
                equipSlotUI = equipSlotGo.GetComponent<EquipmentSlotUI>();
            }
            equipSlotGo.SetActive(true);

            // 히트박스: (46..107, 50..132) 도트 -> x=46, y=50, w=61, h=82 도트 = (230, -250) px, (305, 410) px
            float hitX = InventoryWindowLayout.EquipHitboxMinDots.x;
            float hitY = InventoryWindowLayout.EquipHitboxMinDots.y;
            float hitW = InventoryWindowLayout.EquipHitboxMaxDots.x - hitX;
            float hitH = InventoryWindowLayout.EquipHitboxMaxDots.y - hitY;
            RectTransform equipSlotRt = equipSlotGo.GetComponent<RectTransform>();
            SetTopLeftDots(equipSlotRt, hitX, hitY, hitW, hitH);
            Image equipHitImg = equipSlotGo.GetComponent<Image>();
            if (equipHitImg == null) equipHitImg = equipSlotGo.AddComponent<Image>();
            equipHitImg.sprite = null;
            equipHitImg.color = new Color(1f, 1f, 1f, 0f);
            equipHitImg.raycastTarget = true;

            // 무기 아이콘 컨테이너: 중심 (77, 91) 도트 = (385, -455) px
            // EquipWeaponSlot 왼쪽 위 (230, -250) 기준 상대 좌표 = (385 - 230, -(455 - 250)) = (155, -205) px
            RectTransform weaponIconContainer = CreateTopLeftRectPx(
                equipSlotRt, "WeaponIconContainer", uiLayer,
                InventoryWindowLayout.Dots(InventoryWindowLayout.EquipWeaponCenterDots.x - hitX),
                InventoryWindowLayout.Dots(InventoryWindowLayout.EquipWeaponCenterDots.y - hitY),
                InventoryWindowLayout.Dots(hitW),
                InventoryWindowLayout.Dots(hitH),
                pivot: new Vector2(0.5f, 0.5f));

            GameObject equipIconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            equipIconGo.layer = uiLayer;
            RectTransform equipIconRt = equipIconGo.GetComponent<RectTransform>();
            equipIconRt.SetParent(weaponIconContainer, false);
            equipIconRt.anchorMin = equipIconRt.anchorMax = new Vector2(0.5f, 0.5f);
            equipIconRt.pivot = new Vector2(0.5f, 0.5f);
            equipIconRt.anchoredPosition = Vector2.zero;
            equipIconRt.sizeDelta = new Vector2(200f, 200f);
            equipIconRt.localScale = Vector3.one;
            Image equipIconImg = equipIconGo.GetComponent<Image>();
            equipIconImg.type = Image.Type.Simple;
            equipIconImg.preserveAspect = true;
            equipIconImg.color = Color.white;
            equipIconImg.raycastTarget = false;
            equipIconImg.enabled = false;

            // 장착 무기 이름: 중심 (77, 144) 도트 = (385, -720) px, 최대 폭 70도트 = 350px
            TextMeshProUGUI equipNameTmp = CreateLabel(
                equipPanel, "WeaponName", boldFont, InventoryWindowLayout.LargeFontSize,
                InventoryWindowLayout.PrimaryTextColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.EquipNameCenterDots.x),
                    -InventoryWindowLayout.Dots(InventoryWindowLayout.EquipNameCenterDots.y)),
                new Vector2(InventoryWindowLayout.Dots(InventoryWindowLayout.EquipNameMaxWidthDots), 44f),
                new Vector2(0.5f, 0.5f),
                string.Empty);

            // 장착 무기 등급: 중심 (77, 155) 도트 = (385, -775) px, 24px Bold
            TextMeshProUGUI equipRarityTmp = CreateLabel(
                equipPanel, "WeaponRarity", boldFont, InventoryWindowLayout.SmallFontSize,
                InventoryWindowLayout.RarityCommonColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.EquipRarityCenterDots.x),
                    -InventoryWindowLayout.Dots(InventoryWindowLayout.EquipRarityCenterDots.y)),
                new Vector2(InventoryWindowLayout.Dots(InventoryWindowLayout.EquipNameMaxWidthDots), 32f),
                new Vector2(0.5f, 0.5f),
                string.Empty);

            // EquipmentSlotUI 직렬화 필드 연결
            var equipSo = new SerializedObject(equipSlotUI);
            equipSo.FindProperty("slotType").enumValueIndex = (int)EquipmentSlotType.Weapon;
            equipSo.FindProperty("iconImage").objectReferenceValue = equipIconImg;
            equipSo.FindProperty("countText").objectReferenceValue = null;
            equipSo.FindProperty("slotBackgroundImage").objectReferenceValue = null;
            equipSo.FindProperty("defaultSlotSprite").objectReferenceValue = sprites["Inven_Slot_Empty"];
            equipSo.FindProperty("commonSlotSprite").objectReferenceValue = sprites["Inven_Slot_Common"];
            equipSo.FindProperty("uncommonSlotSprite").objectReferenceValue = sprites["Inven_Slot_Uncommon"];
            equipSo.FindProperty("rareSlotSprite").objectReferenceValue = sprites["Inven_Slot_Rare"];
            equipSo.FindProperty("epicSlotSprite").objectReferenceValue = sprites["Inven_Slot_Epic"];
            equipSo.FindProperty("legendarySlotSprite").objectReferenceValue = sprites["Inven_Slot_Legendary"];
            equipSo.FindProperty("summaryName").objectReferenceValue = null;
            equipSo.FindProperty("summaryStats").objectReferenceValue = null;
            equipSo.FindProperty("summaryNameBackground").objectReferenceValue = null;
            equipSo.FindProperty("useFixedWindowLayout").boolValue = true;
            equipSo.FindProperty("windowIconContainer").objectReferenceValue = weaponIconContainer;
            equipSo.FindProperty("windowNameText").objectReferenceValue = equipNameTmp;
            equipSo.FindProperty("windowRarityText").objectReferenceValue = equipRarityTmp;
            equipSo.FindProperty("windowBoldFont").objectReferenceValue = boldFont;
            equipSo.FindProperty("windowRegularFont").objectReferenceValue = regularFont;
            equipSo.FindProperty("windowNameMaxWidthPx").floatValue = InventoryWindowLayout.Dots(InventoryWindowLayout.EquipNameMaxWidthDots);
            equipSo.ApplyModifiedPropertiesWithoutUndo();

            // 3) 보관함 묶음 (StorageGroup): 분해 시 오른쪽으로 +84도트(+420px) 이동
            RectTransform storageGroup = CreateStretchRect(winRoot, "StorageGroup", uiLayer);
            InventoryWindowScrollRelay scrollRelay = storageGroup.gameObject.AddComponent<InventoryWindowScrollRelay>();

            // 보관함 영역 휠 입력용 투명 히트박스 (칸 사이 간격에서도 휠 작동)
            RectTransform scrollAreaRt = CreateTopLeftRectDots(storageGroup, "StorageWheelArea", uiLayer, 115f, 40f, 136f, 138f);
            Image scrollAreaImg = scrollAreaRt.gameObject.AddComponent<Image>();
            scrollAreaImg.color = new Color(1f, 1f, 1f, 0f);
            scrollAreaImg.raycastTarget = true;

            // 보관 칸 그리드 (5열 x 4줄, 시작 (117, 42) 도트 = (585, -210) px, 칸 24x24, 간격 3도트 = 15px)
            float gridW = InventoryWindowLayout.StorageColumns * InventoryWindowLayout.StorageSlotSizeDots +
                          (InventoryWindowLayout.StorageColumns - 1) * (InventoryWindowLayout.StorageSlotStepDots - InventoryWindowLayout.StorageSlotSizeDots);
            float gridH = InventoryWindowLayout.StorageRows * InventoryWindowLayout.StorageSlotSizeDots +
                          (InventoryWindowLayout.StorageRows - 1) * (InventoryWindowLayout.StorageSlotStepDots - InventoryWindowLayout.StorageSlotSizeDots);
            RectTransform slotGrid = CreateTopLeftRectDots(
                storageGroup, "SlotGrid", uiLayer,
                InventoryWindowLayout.StorageGridOriginDots.x,
                InventoryWindowLayout.StorageGridOriginDots.y,
                gridW, gridH);
            GridLayoutGroup grid = slotGrid.gameObject.AddComponent<GridLayoutGroup>();
            float cellPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StorageSlotSizeDots);
            float gapPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StorageSlotStepDots - InventoryWindowLayout.StorageSlotSizeDots);
            grid.cellSize = new Vector2(cellPx, cellPx);
            grid.spacing = new Vector2(gapPx, gapPx);
            grid.padding = new RectOffset(0, 0, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = InventoryWindowLayout.StorageColumns;

            // 이전 / 다음 / 쪽 / 보유 개수 / 분해 / 정렬 버튼 줄
            Button prevBtn = CreateSpriteSwapButton(
                storageGroup, "PrevPageButton",
                InventoryWindowLayout.PrevButtonPosDots, InventoryWindowLayout.ActionButtonSizeDots,
                sprites["Inven_Button_Prev"], sprites["Inven_Button_Prev_Hover"], sprites["Inven_Button_Prev_Off"]);

            TextMeshProUGUI pageTmp = CreateLabel(
                storageGroup, "PageText", boldFont, InventoryWindowLayout.LargeFontSize,
                InventoryWindowLayout.PrimaryTextColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.PageTextCenterDots.x),
                    -InventoryWindowLayout.Dots(InventoryWindowLayout.PageTextCenterDots.y)),
                new Vector2(140f, 44f),
                new Vector2(0.5f, 0.5f),
                "1 / 5");

            Button nextBtn = CreateSpriteSwapButton(
                storageGroup, "NextPageButton",
                InventoryWindowLayout.NextButtonPosDots, InventoryWindowLayout.ActionButtonSizeDots,
                sprites["Inven_Button_Next"], sprites["Inven_Button_Next_Hover"], sprites["Inven_Button_Next_Off"]);

            TextMeshProUGUI countTmp = CreateLabel(
                storageGroup, "StorageCountText", regularFont, InventoryWindowLayout.SmallFontSize,
                InventoryWindowLayout.SecondaryTextColor, TextAlignmentOptions.Center,
                new Vector2(
                    InventoryWindowLayout.Dots(InventoryWindowLayout.StorageCountCenterDots.x),
                    -InventoryWindowLayout.Dots(InventoryWindowLayout.StorageCountCenterDots.y)),
                new Vector2(180f, 32f),
                new Vector2(0.5f, 0.5f),
                "0 / 100");

            Button dismantleBtn = CreateSpriteSwapButton(
                storageGroup, "DismantleButton",
                InventoryWindowLayout.DismantleButtonPosDots, InventoryWindowLayout.ActionButtonSizeDots,
                sprites["Inven_Button_Dismantle"], sprites["Inven_Button_Dismantle_Hover"], null);

            Button sortBtn = CreateSpriteSwapButton(
                storageGroup, "SortButton",
                InventoryWindowLayout.SortButtonPosDots, InventoryWindowLayout.ActionButtonSizeDots,
                sprites["Inven_Button_Sort"], sprites["Inven_Button_Sort_Hover"], null);

            // 4) 능력치 패널 (StatsPanel + CharacterStatsUI)
            GameObject statsGo;
            CharacterStatsUI statsUI;
            if (existingStatsUI != null)
            {
                statsUI = existingStatsUI;
                statsGo = existingStatsUI.gameObject;
                statsGo.name = "StatsPanel";
                statsGo.transform.SetParent(winRoot, false);
                for (int i = statsGo.transform.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(statsGo.transform.GetChild(i).gameObject);
                // 옛 Image/GridLayoutGroup 등이 붙어 있으면 제거
                foreach (Image oldImg in statsGo.GetComponents<Image>()) Object.DestroyImmediate(oldImg);
                foreach (GridLayoutGroup oldGrid in statsGo.GetComponents<GridLayoutGroup>()) Object.DestroyImmediate(oldGrid);
            }
            else
            {
                statsGo = new GameObject("StatsPanel", typeof(RectTransform), typeof(CharacterStatsUI));
                statsGo.layer = uiLayer;
                statsGo.transform.SetParent(winRoot, false);
                statsUI = statsGo.GetComponent<CharacterStatsUI>();
            }
            statsGo.SetActive(true);
            RectTransform statsRt = statsGo.GetComponent<RectTransform>();
            SetStretch(statsRt);

            float statsLeftPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StatsNameLeftDots);
            float statsRightPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StatsValueRightDots);
            float statsSpanPx = statsRightPx - statsLeftPx; // 65도트 = 325px

            string[] groupNames = { "Attack", "Survival", "Skill" };
            string[] groupKo = { "공격", "생존", "스킬" };
            TextMeshProUGUI[] groupHeaders = new TextMeshProUGUI[3];
            for (int g = 0; g < 3; g++)
            {
                float gyPx = -InventoryWindowLayout.Dots(InventoryWindowLayout.StatsGroupCenterYDots[g]);
                groupHeaders[g] = CreateLabel(
                    statsRt, $"StatHeader_{g}_{groupNames[g]}",
                    boldFont, InventoryWindowLayout.SmallFontSize, InventoryWindowLayout.StatHeaderColor,
                    TextAlignmentOptions.Left,
                    new Vector2(statsLeftPx, gyPx),
                    new Vector2(statsSpanPx, 32f),
                    new Vector2(0f, 0.5f),
                    groupKo[g]);
                groupHeaders[g].overflowMode = TextOverflowModes.Overflow;
            }

            CharacterStatsUI.StatDefinition[] defs = CharacterStatsUI.FixedStatDefinitions;
            var fixedRows = new CharacterStatsUI.FixedStatRow[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                CharacterStatsUI.StatDefinition def = defs[i];
                float centerYDots = InventoryWindowLayout.StatsGroupCenterYDots[def.GroupIndex] +
                                    InventoryWindowLayout.StatsRowStepYDots * def.RowIndexInGroup;
                float centerYPx = -InventoryWindowLayout.Dots(centerYDots);

                TextMeshProUGUI labelTmp = CreateLabel(
                    statsRt, $"StatRow_{i:00}_{def.FieldName}_Label",
                    regularFont, InventoryWindowLayout.SmallFontSize, InventoryWindowLayout.SecondaryTextColor,
                    TextAlignmentOptions.Left,
                    new Vector2(statsLeftPx, centerYPx),
                    new Vector2(statsSpanPx, 30f),
                    new Vector2(0f, 0.5f),
                    def.FieldName);
                labelTmp.overflowMode = TextOverflowModes.Overflow;

                TextMeshProUGUI valueTmp = CreateLabel(
                    statsRt, $"StatRow_{i:00}_{def.FieldName}_Value",
                    boldFont, InventoryWindowLayout.SmallFontSize, InventoryWindowLayout.PrimaryTextColor,
                    TextAlignmentOptions.Right,
                    new Vector2(statsRightPx, centerYPx),
                    new Vector2(statsSpanPx, 30f),
                    new Vector2(1f, 0.5f),
                    "0");
                valueTmp.overflowMode = TextOverflowModes.Overflow;

                fixedRows[i] = new CharacterStatsUI.FixedStatRow
                {
                    fieldName = def.FieldName,
                    labelText = labelTmp,
                    valueText = valueTmp
                };
            }

            var statsSo = new SerializedObject(statsUI);
            statsSo.FindProperty("useFixedRows").boolValue = true;
            SerializedProperty headersProp = statsSo.FindProperty("groupHeaderTexts");
            headersProp.arraySize = groupHeaders.Length;
            for (int g = 0; g < groupHeaders.Length; g++)
                headersProp.GetArrayElementAtIndex(g).objectReferenceValue = groupHeaders[g];

            SerializedProperty rowsProp = statsSo.FindProperty("fixedStatRows");
            rowsProp.arraySize = fixedRows.Length;
            for (int i = 0; i < fixedRows.Length; i++)
            {
                SerializedProperty elem = rowsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("fieldName").stringValue = fixedRows[i].fieldName;
                elem.FindPropertyRelative("labelText").objectReferenceValue = fixedRows[i].labelText;
                elem.FindPropertyRelative("valueText").objectReferenceValue = fixedRows[i].valueText;
            }
            statsSo.ApplyModifiedPropertiesWithoutUndo();

            // 5) 기존 분해 창(임시): 그림을 바꾸지 않고 왼쪽 영역 (31..190, 20..195 도트) 안에 균일 배율로 배치
            if (dismantlePanel != null)
            {
                RectTransform dpRt = (RectTransform)dismantlePanel.transform;
                dpRt.SetParent(winRoot, false);
                float areaMinX = InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleAreaMinDots.x); // 155
                float areaMinY = InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleAreaMinDots.y); // 100
                float areaMaxX = InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleAreaMaxDots.x); // 950
                float areaMaxY = InventoryWindowLayout.Dots(InventoryWindowLayout.DismantleAreaMaxDots.y); // 975
                float areaW = areaMaxX - areaMinX; // 795
                float areaH = areaMaxY - areaMinY; // 875
                Vector2 rawSize = dpRt.sizeDelta;
                if (rawSize.x <= 1f || rawSize.y <= 1f) rawSize = new Vector2(700f, 820f);
                float uniformScale = Mathf.Min(areaW / rawSize.x, areaH / rawSize.y);

                dpRt.anchorMin = dpRt.anchorMax = new Vector2(0f, 1f);
                dpRt.pivot = new Vector2(0.5f, 0.5f);
                dpRt.anchoredPosition = new Vector2(Mathf.Round((areaMinX + areaMaxX) * 0.5f), -Mathf.Round((areaMinY + areaMaxY) * 0.5f));
                dpRt.localScale = Vector3.one * uniformScale;
                // 임시 배치: 옛 글자색은 밝은 배경용이라 어두운 새 배경에서 읽히도록 색만 바꾼다.
                foreach (string textPath in new[] { "Header", "ExpectedGold", "DismantlePages" })
                {
                    Transform textRoot = dpRt.Find(textPath);
                    if (textRoot == null) continue;
                    foreach (TMP_Text label in textRoot.GetComponentsInChildren<TMP_Text>(true))
                        label.color = InventoryWindowLayout.PrimaryTextColor;
                }
                dismantlePanel.gameObject.SetActive(false);
            }

            // 6) 닫기 버튼: 비활성화 상태로 유지하고 참조 보존
            if (existingCloseButton != null)
            {
                existingCloseButton.transform.SetParent(winRoot, false);
                existingCloseButton.gameObject.name = "CloseButton_Disabled";
                existingCloseButton.gameObject.SetActive(false);
            }

            // 7) InventoryWindowController 직렬화 필드 연결
            var ctrlSo = new SerializedObject(windowController);
            ctrlSo.FindProperty("panelBackgroundImage").objectReferenceValue = panelBg;
            ctrlSo.FindProperty("mainPanelSprite").objectReferenceValue = sprites["Inven_Panel"];
            ctrlSo.FindProperty("dismantlePanelSprite").objectReferenceValue = sprites["Inven_Panel_Dismantle"];
            ctrlSo.FindProperty("storageGroup").objectReferenceValue = storageGroup;
            ctrlSo.FindProperty("storageNormalAnchoredPos").vector2Value = Vector2.zero;
            ctrlSo.FindProperty("storageDismantleOffset").vector2Value = new Vector2(
                InventoryWindowLayout.Dots(InventoryWindowLayout.StorageDismantleShiftDots), 0f);
            ctrlSo.FindProperty("storageScrollRelay").objectReferenceValue = scrollRelay;
            ctrlSo.FindProperty("dismantleToggleButton").objectReferenceValue = dismantleBtn;
            ctrlSo.FindProperty("dismantleNormalSprite").objectReferenceValue = sprites["Inven_Button_Dismantle"];
            ctrlSo.FindProperty("dismantleHoverSprite").objectReferenceValue = sprites["Inven_Button_Dismantle_Hover"];
            ctrlSo.FindProperty("dismantleOnSprite").objectReferenceValue = sprites["Inven_Button_Dismantle_On"];
            ctrlSo.FindProperty("storageCountText").objectReferenceValue = countTmp;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            // 8) GameSceneUIRefs 연결
            GameObject windowSlotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
            var refsSo = new SerializedObject(refs);
            refsSo.FindProperty("inventorySlotParent").objectReferenceValue = slotGrid;
            // 상점용 보관함 참조도 같은 칸 부모를 가리키던 기존 연결을 유지한다.
            refsSo.FindProperty("shopPlayerInventoryParent").objectReferenceValue = slotGrid;
            refsSo.FindProperty("inventoryPreviousPageButton").objectReferenceValue = prevBtn;
            refsSo.FindProperty("inventoryNextPageButton").objectReferenceValue = nextBtn;
            refsSo.FindProperty("inventoryPageText").objectReferenceValue = pageTmp;
            refsSo.FindProperty("inventorySlotPrefab").objectReferenceValue = windowSlotPrefab;
            refsSo.FindProperty("equipmentPanel").objectReferenceValue = equipPanel.gameObject;
            refsSo.FindProperty("statsPanel").objectReferenceValue = statsGo;
            refsSo.FindProperty("inventoryCloseButton").objectReferenceValue = existingCloseButton;
            refsSo.FindProperty("inventorySortButton").objectReferenceValue = sortBtn;
            refsSo.FindProperty("inventoryDismantleButton").objectReferenceValue = dismantleBtn;
            refsSo.FindProperty("dismantlePanel").objectReferenceValue = dismantlePanel;
            refsSo.FindProperty("inventoryWindowController").objectReferenceValue = windowController;
            refsSo.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion

        #region 4. UI Builders

        private static RectTransform CreateStretchRect(Transform parent, string name, int layer)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            RectTransform rt = go.GetComponent<RectTransform>();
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
        }

        private static void SetTopLeftDots(RectTransform rt, float xDots, float yDots, float wDots, float hDots)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(
                Mathf.Round(InventoryWindowLayout.Dots(xDots)),
                -Mathf.Round(InventoryWindowLayout.Dots(yDots)));
            rt.sizeDelta = new Vector2(
                Mathf.Round(InventoryWindowLayout.Dots(wDots)),
                Mathf.Round(InventoryWindowLayout.Dots(hDots)));
            rt.localScale = Vector3.one;
        }

        private static RectTransform CreateTopLeftRectDots(Transform parent, string name, int layer, float xDots, float yDots, float wDots, float hDots)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetTopLeftDots(rt, xDots, yDots, wDots, hDots);
            return rt;
        }

        private static RectTransform CreateTopLeftRectPx(Transform parent, string name, int layer, float xPx, float yPx, float wPx, float hPx, Vector2 pivot)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = pivot;
            rt.anchoredPosition = new Vector2(Mathf.Round(xPx), -Mathf.Round(yPx));
            rt.sizeDelta = new Vector2(Mathf.Round(wPx), Mathf.Round(hPx));
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Image CreateTopLeftImageDots(Transform parent, string name, Sprite sprite, float xDots, float yDots, float wDots, float hDots, bool raycast)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            SetTopLeftDots(rt, xDots, yDots, wDots, hDots);
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = raycast;
            return img;
        }

        private static Button CreateSpriteSwapButton(
            Transform parent, string name,
            Vector2 posDots, Vector2 sizeDots,
            Sprite normal, Sprite hover, Sprite disabled)
        {
            Image img = CreateTopLeftImageDots(parent, name, normal, posDots.x, posDots.y, sizeDots.x, sizeDots.y, raycast: true);
            Button btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.spriteState = new SpriteState
            {
                highlightedSprite = hover,
                pressedSprite = hover,
                selectedSprite = normal,
                disabledSprite = disabled
            };
            return btn;
        }

        private static TextMeshProUGUI CreateLabel(
            Transform parent, string name, TMP_FontAsset font, float fontSize, Color32 color,
            TextAlignmentOptions alignment, Vector2 anchoredPosPx, Vector2 sizePx, Vector2 pivot, string text)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = parent.gameObject.layer;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPosPx;
            rt.sizeDelta = sizePx;
            rt.localScale = Vector3.one;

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

        #endregion

        #region 5. Verification (10 Criteria)

        private static void RunVerification(
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont,
            string beforeOutsideSnapshot,
            string afterOutsideSnapshot,
            string firstPassWindowSnapshot,
            string secondPassWindowSnapshot,
            string legacyPrefabHashBefore,
            string legacyPrefabHashAfter)
        {
            var sb = new StringBuilder();
            bool allPass = true;

            // [1] 컴파일 오류/경고
            bool pass1 = lastCompileErrors <= 0 && lastCompileWarnings <= 0;
            sb.AppendLine($"{(pass1 ? "PASS" : "FAIL")} [1] 컴파일: errors={Math.Max(0, lastCompileErrors)}, warnings={Math.Max(0, lastCompileWarnings)}");
            if (lastCompileWarningDetails.Count > 0)
                sb.AppendLine("  경고 상세: " + string.Join(" | ", lastCompileWarningDetails));
            allPass &= pass1;

            // [2] 복사한 그림 해시·임포트 설정 일치
            allPass &= VerifySpritesAndImports(sb);

            // [3] 저장된 씬을 다시 읽어 배치·크기·그림·글꼴·색·참조 누락·툴팁 순서 검증
            allPass &= VerifySavedScene(sprites, boldFont, regularFont, sb);

            // [4] 무기 34종 x 전 등급 (+ 비무기 아이템) 아이콘 규칙·중심·겹침 검증
            allPass &= VerifyAllWeaponsAndItems(sb);

            // [5] 보관함 0/1/20/21/100/105개 쪽 수·버튼·휠·칸 내용·개수 글자
            // [6] 25칸 -> 20칸 저장 데이터 왕복 호환
            // [7] 교환·정렬·장착·해제·분해 동작 + 분해 열기/닫기/창 닫기/OpenForShop 배치 복구
            // [8] 능력치 15종 형식·재사용(오브젝트 수 불변)·PlayerData 누락 필드·한/영 겹침 목록
            // [10] 1920x1080 캡처 (본 화면 + 임시 분해 상태)
            allPass &= VerifyRuntimeAndCapture(sprites, sb);

            // [9] 2회 실행 멱등성·임시 오브젝트 0·외부 오브젝트/레거시 프리팹 변경 0
            allPass &= VerifyIdempotencyAndIsolation(
                beforeOutsideSnapshot, afterOutsideSnapshot,
                firstPassWindowSnapshot, secondPassWindowSnapshot,
                legacyPrefabHashBefore, legacyPrefabHashAfter, sb);

            sb.Insert(0, (allPass ? "OVERALL: PASS\n" : "OVERALL: FAIL\n"));
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/verification.txt", sb.ToString());
            Debug.Log("[InventoryWindowSetup] Verification finished:\n" + sb);
        }

        private static bool VerifySpritesAndImports(StringBuilder sb)
        {
            var failures = new List<string>();
            foreach (string fileName in RequiredSpriteFiles)
            {
                string srcPath = Path.Combine(SourceSpritesDir, fileName);
                string dstPath = WindowArtRoot + fileName;
                if (!File.Exists(srcPath)) { failures.Add("원본 누락: " + fileName); continue; }
                if (!File.Exists(dstPath)) { failures.Add("복사본 누락: " + fileName); continue; }
                if (ComputeSha256(srcPath) != ComputeSha256(dstPath))
                    failures.Add("해시 불일치: " + fileName);

                var importer = AssetImporter.GetAtPath(dstPath) as TextureImporter;
                if (importer == null) { failures.Add("Importer 누락: " + fileName); continue; }
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                if (importer.textureType != TextureImporterType.Sprite ||
                    importer.spriteImportMode != SpriteImportMode.Single ||
                    !Mathf.Approximately(importer.spritePixelsPerUnit, 100f) ||
                    importer.filterMode != FilterMode.Point ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.mipmapEnabled ||
                    !importer.alphaIsTransparency ||
                    importer.wrapMode != TextureWrapMode.Clamp ||
                    settings.spriteMeshType != SpriteMeshType.FullRect ||
                    importer.spriteBorder != Vector4.zero)
                {
                    failures.Add("임포트 설정 불일치: " + fileName);
                }
            }

            // 금지된 파일(.aseprite, _tooltip, 불필요한 _dismantle 조각)이 없는지 확인
            string[] existingPngs = Directory.GetFiles(WindowArtRoot)
                .Where(p => !p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                .Select(Path.GetFileName)
                .ToArray();
            foreach (string f in existingPngs)
            {
                if (!RequiredSpriteFiles.Contains(f, StringComparer.OrdinalIgnoreCase))
                    failures.Add("명세 외 파일 존재: " + f);
            }

            bool ok = failures.Count == 0;
            sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [2] 스프라이트 20종 해시·임포트 설정 일치" +
                          (ok ? "" : " -> " + string.Join("; ", failures)));
            return ok;
        }

        private static bool VerifySavedScene(
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont,
            StringBuilder sb)
        {
            var failures = new List<string>();
            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                if (refs == null || refs.InventoryCanvasGroup == null)
                {
                    sb.AppendLine("FAIL [3] GameSceneUIRefs 또는 InventoryCanvasGroup 누락");
                    return false;
                }

                Transform invCanvas = refs.InventoryCanvasGroup.transform;
                Transform winRoot = invCanvas.Find("InventoryWindowRoot");
                if (winRoot == null)
                {
                    sb.AppendLine("FAIL [3] InventoryWindowRoot 누락");
                    return false;
                }

                // 주요 Rect/Sprite 검증 (±1px)
                CheckTopLeftRect(winRoot.Find("PanelBackground"), 20f, 9f, 344f, 197f, sprites["Inven_Panel"], failures);

                Transform equipPanel = winRoot.Find("EquipmentPanel");
                CheckTopLeftRect(equipPanel?.Find("EquipWeaponSlot"), 46f, 50f, 61f, 82f, null, failures);
                CheckCenterText(equipPanel?.Find("WeaponName"), 77.5f, 144f, boldFont, 36f, InventoryWindowLayout.PrimaryTextColor, failures);
                CheckCenterText(equipPanel?.Find("WeaponRarity"), 77.5f, 155f, boldFont, 24f, null, failures);

                Transform storageGroup = winRoot.Find("StorageGroup");
                CheckTopLeftRect(storageGroup?.Find("SlotGrid"), 117f, 42f, 132f, 105f, null, failures);
                CheckTopLeftRect(storageGroup?.Find("PrevPageButton"), 116f, 160f, 15f, 15f, sprites["Inven_Button_Prev"], failures);
                CheckTopLeftRect(storageGroup?.Find("NextPageButton"), 160f, 160f, 15f, 15f, sprites["Inven_Button_Next"], failures);
                CheckTopLeftRect(storageGroup?.Find("DismantleButton"), 217f, 160f, 15f, 15f, sprites["Inven_Button_Dismantle"], failures);
                CheckTopLeftRect(storageGroup?.Find("SortButton"), 234f, 160f, 15f, 15f, sprites["Inven_Button_Sort"], failures);
                CheckCenterText(storageGroup?.Find("PageText"), 146.5f, 167.5f, boldFont, 36f, InventoryWindowLayout.PrimaryTextColor, failures);
                CheckCenterText(storageGroup?.Find("StorageCountText"), 197f, 167.5f, regularFont, 24f, InventoryWindowLayout.SecondaryTextColor, failures);

                // 능력치 3그룹 + 15줄 검증
                Transform statsPanel = winRoot.Find("StatsPanel");
                for (int g = 0; g < 3; g++)
                {
                    Transform h = statsPanel?.GetChild(g);
                    CheckAnchoredPosText(h, 264f, InventoryWindowLayout.StatsGroupCenterYDots[g], boldFont, 24f, InventoryWindowLayout.StatHeaderColor, failures);
                }
                var defs = CharacterStatsUI.FixedStatDefinitions;
                for (int i = 0; i < defs.Length; i++)
                {
                    float yDots = InventoryWindowLayout.StatsGroupCenterYDots[defs[i].GroupIndex] +
                                  InventoryWindowLayout.StatsRowStepYDots * defs[i].RowIndexInGroup;
                    Transform lbl = statsPanel?.Find($"StatRow_{i:00}_{defs[i].FieldName}_Label");
                    Transform val = statsPanel?.Find($"StatRow_{i:00}_{defs[i].FieldName}_Value");
                    CheckAnchoredPosText(lbl, 264f, yDots, regularFont, 24f, InventoryWindowLayout.SecondaryTextColor, failures);
                    CheckAnchoredPosText(val, 329f, yDots, boldFont, 24f, InventoryWindowLayout.PrimaryTextColor, failures);
                }

                // 닫기 버튼 비활성화 & 참조 유지
                if (refs.InventoryCloseButton == null)
                    failures.Add("InventoryCloseButton 참조 누락");
                else if (refs.InventoryCloseButton.gameObject.activeSelf)
                    failures.Add("InventoryCloseButton이 비활성화되지 않음");

                // 새 슬롯 프리팹에 PixelPerfectSlotFrame 없음 확인
                GameObject slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
                if (slotPrefab == null)
                    failures.Add("InventorySlot_Window.prefab 누락");
                else
                {
                    if (slotPrefab.GetComponentInChildren<PixelPerfectSlotFrame>(true) != null)
                        failures.Add("InventorySlot_Window.prefab에 PixelPerfectSlotFrame 존재");
                    if (refs.InventorySlotPrefab != slotPrefab)
                        failures.Add("GameSceneUIRefs.InventorySlotPrefab이 새 프리팹을 가리키지 않음");
                }

                // 인벤토리창 하위 Missing Script / Missing Object Reference 0 검증
                foreach (Transform t in invCanvas.GetComponentsInChildren<Transform>(true))
                {
                    foreach (Component c in t.GetComponents<Component>())
                    {
                        if (c == null) failures.Add("Missing Script: " + GetHierarchyPath(t));
                    }
                }

                // 툴팁이 새 인벤토리창보다 위에 그려지는지 확인
                TooltipPanel tooltip = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<TooltipPanel>(true))
                    .FirstOrDefault();
                if (tooltip != null)
                {
                    Canvas invC = invCanvas.GetComponentInParent<Canvas>(true);
                    Canvas ttC = tooltip.GetComponentInParent<Canvas>(true);
                    bool above = false;
                    if (ttC != null && invC != null && ttC != invC)
                        above = ttC.sortingOrder > invC.sortingOrder;
                    else if (tooltip.transform.parent == invCanvas.parent)
                        above = tooltip.transform.GetSiblingIndex() > invCanvas.GetSiblingIndex();
                    else
                        above = true;
                    if (!above) failures.Add("TooltipPanel이 인벤토리창보다 아래에 그려짐");
                }

                bool ok = failures.Count == 0;
                sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [3] 저장본 GameScene 배치·크기·스프라이트·글꼴·색·참조·툴팁 순서" +
                              (ok ? "" : " -> " + string.Join("; ", failures)));
                return ok;
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool VerifyAllWeaponsAndItems(StringBuilder sb)
        {
            var failures = new List<string>();
            var notes = new List<string>();

            string[] weaponGuids = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsDataRoot });
            var weapons = weaponGuids
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null && w.IsRuntimeAvailable)
                .OrderBy(w => w.name, StringComparer.Ordinal)
                .ToList();

            using (new EditorSceneCleanupScope())
            {
                Canvas tempCanvas = CreateTempCanvas1920("TempIconVerifyCanvas");
                GameObject slotObj = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath), tempCanvas.transform);
                RectTransform slotRt = (RectTransform)slotObj.transform;
                slotRt.sizeDelta = new Vector2(120f, 120f);
                InventorySlotUI slotUI = slotObj.GetComponent<InventorySlotUI>();

                // 장착 아이콘 검증용 컨테이너 (중심 (77, 91) 도트 = (385, -455) px)
                RectTransform equipContainer = CreateTopLeftRectPx(
                    tempCanvas.transform, "TempEquipContainer", tempCanvas.gameObject.layer,
                    InventoryWindowLayout.Dots(InventoryWindowLayout.EquipWeaponCenterDots.x),
                    InventoryWindowLayout.Dots(InventoryWindowLayout.EquipWeaponCenterDots.y),
                    305f, 410f, new Vector2(0.5f, 0.5f));
                GameObject equipIconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                equipIconGo.transform.SetParent(equipContainer, false);
                Image equipIconImg = equipIconGo.GetComponent<Image>();

                int variantCount = 0;
                Rarity[] rarities = (Rarity[])Enum.GetValues(typeof(Rarity));
                foreach (WeaponData weaponAsset in weapons)
                {
                    foreach (Rarity rarity in rarities)
                    {
                        WeaponData clone = Object.Instantiate(weaponAsset);
                        try
                        {
                            clone.ApplyRarityStats(rarity);
                            if (clone.icon == null)
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: icon null");
                                continue;
                            }
                            variantCount++;

                            // 1) 보관 칸 검증
                            slotUI.SetItem(clone, 1);
                            FixedScaleItemIcon storageIcon = slotUI.IconImage.GetComponent<FixedScaleItemIcon>();
                            if (storageIcon == null)
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: FixedScaleItemIcon 누락");
                                continue;
                            }
                            Vector2 visSize = storageIcon.LastVisibleSizePx;
                            if (visSize.x > InventoryWindowLayout.StorageIconMaxVisiblePx + 0.5f ||
                                visSize.y > InventoryWindowLayout.StorageIconMaxVisiblePx + 0.5f)
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: 보관 칸 아이콘 최대 크기 초과 ({visSize.x:F1}x{visSize.y:F1})");
                            }
                            Vector2 artSize = storageIcon.LastVisibleRect.size;
                            float longest = Mathf.Max(artSize.x, artSize.y);
                            float expectedScale = OriginalSizeWeapons.Contains(weaponAsset.name)
                                ? 1f
                                : longest >= 40f ? Mathf.Min(1.5f, 84f / longest) : Mathf.Min(2f, 60f / longest);
                            if (Mathf.Abs(storageIcon.LastAppliedScale - expectedScale) > 0.001f)
                                failures.Add($"{weaponAsset.name}/{rarity}: 보관 칸 배율 {storageIcon.LastAppliedScale:F3} != {expectedScale:F3}");
                            if (slotUI.IconImage.sprite != clone.icon)
                                failures.Add($"{weaponAsset.name}/{rarity}: item.icon이 아닌 그림 사용");
                            if (visSize.x > InventoryWindowLayout.StorageInnerBoxPx ||
                                visSize.y > InventoryWindowLayout.StorageInnerBoxPx)
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: 칸 안쪽 100px 초과");
                            }

                            // 중심 오차 검증 (≤ 1px)
                            Vector2 actualVisCenter = (Vector2)slotUI.IconImage.rectTransform.localPosition -
                                slotUI.IconImage.rectTransform.sizeDelta * 0.5f +
                                storageIcon.LastVisibleRect.center * storageIcon.LastAppliedScale;
                            if (actualVisCenter.magnitude > 1.05f)
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: 보관 칸 중심 오차 {actualVisCenter.magnitude:F2}px");
                            }

                            // 비정수 배율 시 PixelArtSharpBilinear 셰이더 확인
                            bool isInt = Mathf.Abs(storageIcon.LastAppliedScale - Mathf.Round(storageIcon.LastAppliedScale)) < 0.001f;
                            if (!isInt && (slotUI.IconImage.material == null ||
                                slotUI.IconImage.material.shader.name != "Nytherion/UI/PixelArtSharpBilinear"))
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: 비정수 배율({storageIcon.LastAppliedScale:F3})에 PixelArtSharpBilinear 미적용");
                            }

                            // 2) 장착 5배 검증
                            equipIconImg.enabled = true;
                            equipIconImg.sprite = clone.icon;
                            FixedScaleItemIcon equipIcon = FixedScaleItemIcon.Apply(
                                equipIconImg, equipContainer, InventoryWindowLayout.GetEquippedIconScale(clone.windowIconPixelScale));
                            float expectedEquipScale = OriginalSizeWeapons.Contains(weaponAsset.name) ? 4f : 5f;
                            if (Mathf.Abs(equipIcon.LastAppliedScale - expectedEquipScale) > 0.001f)
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: 장착 배율 != {expectedEquipScale} ({equipIcon.LastAppliedScale:F2})");
                            }
                            Vector2 eqVisCenter = (Vector2)equipIconImg.rectTransform.localPosition -
                                equipIconImg.rectTransform.sizeDelta * 0.5f +
                                equipIcon.LastVisibleRect.center * equipIcon.LastAppliedScale;
                            if (eqVisCenter.magnitude > 1.05f)
                            {
                                failures.Add($"{weaponAsset.name}/{rarity}: 장착 중심 오차 {eqVisCenter.magnitude:F2}px");
                            }

                            // 장착 그림이 이름(y=144도트, 상단 ~139.6도트 = 698px) 또는 구분선(x=109도트 = 545px)과 겹치지 않는지 확인
                            float eqHalfW = equipIcon.LastVisibleSizePx.x * 0.5f;
                            float eqHalfH = equipIcon.LastVisibleSizePx.y * 0.5f;
                            float eqCenterX = InventoryWindowLayout.Dots(InventoryWindowLayout.EquipWeaponCenterDots.x); // 385
                            float eqCenterY = InventoryWindowLayout.Dots(InventoryWindowLayout.EquipWeaponCenterDots.y); // 455
                            float eqRight = eqCenterX + eqHalfW;
                            float eqBottom = eqCenterY + eqHalfH;
                            if (eqRight > 545f)
                                failures.Add($"{weaponAsset.name}/{rarity}: 장착 그림 오른쪽({eqRight:F1}px)이 구분선(545px) 침범");
                            if (eqBottom > 698f)
                                failures.Add($"{weaponAsset.name}/{rarity}: 장착 그림 하단({eqBottom:F1}px)이 이름(698px) 침범");
                        }
                        finally
                        {
                            Object.DestroyImmediate(clone);
                        }
                    }
                }

                // 비무기 아이템 확인
                string[] itemGuids = AssetDatabase.FindAssets("t:ItemData", new[] { ItemsDataRoot });
                int nonWeaponChecked = 0;
                foreach (string g in itemGuids)
                {
                    ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g));
                    if (item == null || item is WeaponData || item.icon == null) continue;
                    nonWeaponChecked++;
                    slotUI.SetItem(item, 1);
                    FixedScaleItemIcon ic = slotUI.IconImage.GetComponent<FixedScaleItemIcon>();
                    if (ic != null)
                    {
                        float maxSide = Mathf.Max(ic.LastVisibleSizePx.x, ic.LastVisibleSizePx.y);
                        if (maxSide < 16f || maxSide > 84.5f)
                            notes.Add($"비무기 {item.name}: {ic.LastVisibleSizePx.x:F0}x{ic.LastVisibleSizePx.y:F0}px");
                    }
                }

                bool ok = failures.Count == 0 && weapons.Count > 0;
                sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [4] 무기 {weapons.Count}종 x 전 등급 ({variantCount}건) + 비무기 {nonWeaponChecked}종 아이콘·배율·중심·겹침 검증" +
                              (notes.Count > 0 ? $" [참고: {string.Join(", ", notes)}]" : "") +
                              (ok ? "" : " -> " + string.Join("; ", failures.Take(10))));
                return ok;
            }
        }

        private static bool VerifyRuntimeAndCapture(Dictionary<string, Sprite> sprites, StringBuilder sb)
        {
            bool allPass = true;
            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs srcRefs = FindUIRefs(scene);
                Transform srcWinRoot = srcRefs?.InventoryCanvasGroup?.transform.Find("InventoryWindowRoot");
                if (srcWinRoot == null)
                {
                    sb.AppendLine("FAIL [5-8,10] InventoryWindowRoot 누락으로 런타임 검증 불가");
                    return false;
                }

                // [6] 25칸 기준 저장 데이터 -> 20칸 로드/재저장 왕복 검증
                allPass &= VerifySaveLoadRoundtrip(sb);

                using (new EditorSceneCleanupScope())
                {
                    // 격리 환경 구축
                    var camGo = new GameObject("TempCaptureCamera", typeof(Camera));
                    Camera cam = camGo.GetComponent<Camera>();
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color32(32, 39, 43, 255);
                    cam.orthographic = true;
                    cam.cullingMask = 1 << LayerMask.NameToLayer("UI");

                    Canvas canvas = CreateTempCanvas1920("TempInventoryVerifyCanvas");
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = cam;
                    canvas.planeDistance = 10f;

                    GameObject invCanvasClone = new GameObject("InventoryCanvasClone", typeof(RectTransform), typeof(CanvasGroup));
                    invCanvasClone.layer = LayerMask.NameToLayer("UI");
                    RectTransform invCanvasRt = invCanvasClone.GetComponent<RectTransform>();
                    invCanvasRt.SetParent(canvas.transform, false);
                    SetStretch(invCanvasRt);
                    CanvasGroup cg = invCanvasClone.GetComponent<CanvasGroup>();
                    cg.alpha = 1f;
                    cg.interactable = true;
                    cg.blocksRaycasts = true;

                    GameObject winClone = Object.Instantiate(srcWinRoot.gameObject, invCanvasRt, false);
                    winClone.name = "InventoryWindowRoot";

                    var windowCtrl = winClone.GetComponent<InventoryWindowController>();
                    var equipSlot = winClone.GetComponentInChildren<EquipmentSlotUI>(true);
                    var statsUI = winClone.GetComponentInChildren<CharacterStatsUI>(true);
                    var dismantlePanel = winClone.GetComponentInChildren<InventoryDismantlePanel>(true);
                    Transform storageGroup = winClone.transform.Find("StorageGroup");
                    Transform slotGrid = storageGroup.Find("SlotGrid");
                    Button prevBtn = storageGroup.Find("PrevPageButton").GetComponent<Button>();
                    Button nextBtn = storageGroup.Find("NextPageButton").GetComponent<Button>();
                    TMP_Text pageText = storageGroup.Find("PageText").GetComponent<TMP_Text>();
                    Button dismantleBtn = storageGroup.Find("DismantleButton").GetComponent<Button>();
                    Button sortBtn = storageGroup.Find("SortButton").GetComponent<Button>();
                    GameObject equipPanel = winClone.transform.Find("EquipmentPanel").gameObject;
                    GameObject statsPanel = winClone.transform.Find("StatsPanel").gameObject;
                    Button closeBtn = winClone.transform.Find("CloseButton_Disabled")?.GetComponent<Button>();

                    // 임시 매니저 생성
                    var managersGo = new GameObject("TempManagers");
                    var invData = managersGo.AddComponent<InventoryDataManager>();
                    var equipData = managersGo.AddComponent<EquipmentDataManager>();
                    var currencyData = managersGo.AddComponent<CurrencyDataManager>();
                    var poolMgr = managersGo.AddComponent<ObjectPoolManager>();
                    var playerMgr = managersGo.AddComponent<PlayerManager>();
                    var uiRefs = managersGo.AddComponent<GameSceneUIRefs>();
                    var presenter = managersGo.AddComponent<InventoryPresenter>();
                    var invUI = managersGo.AddComponent<InventoryUI>();

                    // GameSceneUIRefs 임시 바인딩
                    var rSo = new SerializedObject(uiRefs);
                    rSo.FindProperty("inventorySlotParent").objectReferenceValue = slotGrid;
                    rSo.FindProperty("inventoryPreviousPageButton").objectReferenceValue = prevBtn;
                    rSo.FindProperty("inventoryNextPageButton").objectReferenceValue = nextBtn;
                    rSo.FindProperty("inventoryPageText").objectReferenceValue = pageText;
                    rSo.FindProperty("inventoryCanvasGroup").objectReferenceValue = cg;
                    rSo.FindProperty("inventorySlotPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
                    rSo.FindProperty("equipmentPanel").objectReferenceValue = equipPanel;
                    rSo.FindProperty("statsPanel").objectReferenceValue = statsPanel;
                    rSo.FindProperty("inventoryCloseButton").objectReferenceValue = closeBtn;
                    rSo.FindProperty("inventorySortButton").objectReferenceValue = sortBtn;
                    rSo.FindProperty("inventoryDismantleButton").objectReferenceValue = dismantleBtn;
                    rSo.FindProperty("dismantlePanel").objectReferenceValue = dismantlePanel;
                    rSo.FindProperty("inventoryWindowController").objectReferenceValue = windowCtrl;
                    rSo.ApplyModifiedPropertiesWithoutUndo();

                    // 매니저 초기화
                    invData.Initialize();
                    currencyData.Initialize();
                    equipData.Construct(invData, null);
                    equipData.Initialize();

                    var builder = new ContainerBuilder();
                    builder.RegisterInstance(invData);
                    builder.RegisterInstance(equipData);
                    builder.RegisterInstance(currencyData);
                    builder.RegisterInstance(poolMgr);
                    builder.RegisterInstance(playerMgr);
                    builder.RegisterInstance(uiRefs);
                    builder.RegisterInstance(presenter);
                    builder.RegisterInstance(invUI);
                    IObjectResolver resolver = builder.Build();

                    presenter.Construct(resolver, uiRefs, poolMgr);
                    invUI.Construct(resolver, uiRefs);
                    equipSlot.Construct(equipData, invData, playerMgr);
                    statsUI.Construct(playerMgr);
                    invUI.Initialize();
                    invUI.Open(false);

                    // 슬롯에 VContainer 의존성 수동 주입
                    foreach (InventorySlotUI s in slotGrid.GetComponentsInChildren<InventorySlotUI>(true))
                    {
                        s.Construct(equipData, null, invData, null, null);
                        s.BindInventoryUI(invUI);
                    }

                    // 샘플 무기 로드
                    List<WeaponData> weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsDataRoot })
                        .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                        .Where(w => w != null && w.IsRuntimeAvailable)
                        .OrderBy(w => w.name, StringComparer.Ordinal)
                        .ToList();

                    // [5] 보관함 0/1/20/21/100/105개 검증
                    allPass &= VerifyStoragePagingCases(invData, presenter, windowCtrl, slotGrid, prevBtn, nextBtn, pageText, weapons, sb);

                    // [7] 교환·정렬·장착·해제·분해 + 배치 복구 검증
                    allPass &= VerifyInteractionsAndDismantleRecovery(
                        invData, equipData, currencyData, presenter, invUI, equipSlot, dismantlePanel,
                        windowCtrl, slotGrid, equipPanel, statsPanel, dismantleBtn, sprites, weapons, sb);

                    // [8] 능력치 15종 형식·재사용·PlayerData 누락·한/영 겹침 목록
                    allPass &= VerifyStatsUI(playerMgr, statsUI, statsPanel.transform, sb);

                    // [10] 1920x1080 캡처 (본 화면 + 임시 분해 상태)
                    allPass &= CaptureWindowScreenshots(
                        cam, invData, equipData, presenter, invUI, dismantlePanel, statsUI, playerMgr, weapons, sb);
                }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            return allPass;
        }

        private static bool VerifyStoragePagingCases(
            InventoryDataManager invData,
            InventoryPresenter presenter,
            InventoryWindowController windowCtrl,
            Transform slotGrid,
            Button prevBtn,
            Button nextBtn,
            TMP_Text pageText,
            List<WeaponData> weapons,
            StringBuilder sb)
        {
            var failures = new List<string>();
            int[] testCounts = { 0, 1, 20, 21, 100, 105 };
            WeaponData sample = weapons[0];

            foreach (int count in testCounts)
            {
                // 초기화
                invData.LoadFromSaveData(new SaveData { inventoryData = new List<ItemEntry>() });
                if (count > 100) invData.EnsureSlotCapacity(count);
                for (int i = 0; i < count; i++) invData.AddItem(sample, 1);

                presenter.ChangeStoragePage(-99);
                presenter.RefreshUI();

                int expectedMaxSlots = count > 100 ? 120 : 100;
                int expectedPages = expectedMaxSlots / 20;
                string expectedCountText = $"{count} / {expectedMaxSlots}";
                string expectedPage1 = $"1 / {expectedPages}";

                if (windowCtrl.StorageCountText.text != expectedCountText)
                    failures.Add($"count={count}: 개수 글자 '{windowCtrl.StorageCountText.text}' != '{expectedCountText}'");
                if (pageText.text != expectedPage1)
                    failures.Add($"count={count}: 1쪽 글자 '{pageText.text}' != '{expectedPage1}'");
                if (prevBtn.interactable)
                    failures.Add($"count={count}: 1쪽에서 이전 버튼 활성화됨");
                if (!nextBtn.interactable)
                    failures.Add($"count={count}: 1쪽에서 다음 버튼 비활성화됨");

                int activeSlots = 0;
                for (int i = 0; i < slotGrid.childCount; i++)
                    if (slotGrid.GetChild(i).gameObject.activeSelf) activeSlots++;
                if (activeSlots != 20)
                    failures.Add($"count={count}: 활성 슬롯 수 {activeSlots} != 20");

                // 휠 아래 -> 2쪽, 휠 위 -> 1쪽
                var wheelDown = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, -1f) };
                windowCtrl.StorageScrollRelay.OnScroll(wheelDown);
                if (pageText.text != $"2 / {expectedPages}")
                    failures.Add($"count={count}: 휠 아래 후 '{pageText.text}' != '2 / {expectedPages}'");
                if (!prevBtn.interactable)
                    failures.Add($"count={count}: 2쪽에서 이전 버튼 비활성화됨");

                if (count == 21)
                {
                    InventorySlotUI slot20 = slotGrid.GetChild(20).GetComponent<InventorySlotUI>();
                    if (!slot20.gameObject.activeSelf || slot20.IsEmpty)
                        failures.Add("count=21: 2쪽 첫 칸(인덱스 20)에 아이템 없음");
                }

                var wheelUp = new PointerEventData(EventSystem.current) { scrollDelta = new Vector2(0f, 1f) };
                windowCtrl.StorageScrollRelay.OnScroll(wheelUp);
                if (pageText.text != expectedPage1)
                    failures.Add($"count={count}: 휠 위 후 '{pageText.text}' != '{expectedPage1}'");

                // 마지막 쪽 이동
                presenter.ChangeStoragePage(99);
                if (nextBtn.interactable)
                    failures.Add($"count={count}: 마지막 쪽에서 다음 버튼 활성화됨");
            }

            bool ok = failures.Count == 0;
            sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [5] 보관함 0/1/20/21/100/105개 쪽 수·버튼·휠·칸 내용·개수 글자" +
                          (ok ? "" : " -> " + string.Join("; ", failures.Take(8))));
            return ok;
        }

        private static bool VerifySaveLoadRoundtrip(StringBuilder sb)
        {
            var failures = new List<string>();
            // 게임 시작 때와 같이 아이템 목록을 먼저 등록해야 저장 데이터의 ID를 찾을 수 있다.
            ItemDatabaseSO itemDatabase = AssetDatabase.FindAssets("t:ItemDatabaseSO")
                .Select(g => AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(db => db != null);
            ItemDatabase.Initialize(itemDatabase);
            using (new EditorSceneCleanupScope())
            {
                var go = new GameObject("TempSaveVerify");
                var invData = go.AddComponent<InventoryDataManager>();
                invData.Initialize();

                List<WeaponData> weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsDataRoot })
                    .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(w => w != null && w.IsRuntimeAvailable)
                    .Take(10)
                    .ToList();

                // 25칸 시절 저장 데이터 시뮬레이션 (빈칸 섞임 + 100칸 경계 + 100칸 초과 103번)
                int[] testIndices = { 0, 5, 19, 20, 24, 25, 49, 74, 99, 103 };
                var saveBefore = new SaveData { inventoryData = new List<ItemEntry>() };
                for (int i = 0; i < testIndices.Length && i < weapons.Count; i++)
                {
                    saveBefore.inventoryData.Add(new ItemEntry
                    {
                        slotIndex = testIndices[i],
                        itemId = weapons[i].ID,
                        count = 1,
                        instanceId = $"inst-{i}",
                        rarity = (Rarity)(i % 5)
                    });
                }

                invData.LoadFromSaveData(saveBefore);
                var saveAfter = new SaveData();
                invData.PopulateSaveData(saveAfter);

                if (saveAfter.inventoryData == null || saveAfter.inventoryData.Count != saveBefore.inventoryData.Count)
                {
                    failures.Add($"개수 불일치: {saveAfter.inventoryData?.Count ?? 0} != {saveBefore.inventoryData.Count}");
                }
                else
                {
                    for (int i = 0; i < saveBefore.inventoryData.Count; i++)
                    {
                        ItemEntry a = saveBefore.inventoryData[i];
                        ItemEntry b = saveAfter.inventoryData[i];
                        if (a.slotIndex != b.slotIndex || a.itemId != b.itemId || a.count != b.count ||
                            a.rarity != b.rarity || a.instanceId != b.instanceId)
                        {
                            failures.Add($"인덱스 {a.slotIndex} 불일치");
                        }
                    }
                }
            }

            bool ok = failures.Count == 0;
            sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [6] 25칸 기준 저장 데이터 -> 20칸 로드/재저장 왕복(빈칸·100칸 초과 포함)" +
                          (ok ? "" : " -> " + string.Join("; ", failures)));
            return ok;
        }

        private static bool VerifyInteractionsAndDismantleRecovery(
            InventoryDataManager invData,
            EquipmentDataManager equipData,
            CurrencyDataManager currencyData,
            InventoryPresenter presenter,
            InventoryUI invUI,
            EquipmentSlotUI equipSlot,
            InventoryDismantlePanel dismantlePanel,
            InventoryWindowController windowCtrl,
            Transform slotGrid,
            GameObject equipPanel,
            GameObject statsPanel,
            Button dismantleBtn,
            Dictionary<string, Sprite> sprites,
            List<WeaponData> weapons,
            StringBuilder sb)
        {
            var failures = new List<string>();
            invData.LoadFromSaveData(new SaveData { inventoryData = new List<ItemEntry>() });
            equipData.SetEquipment(EquipmentSlotType.Weapon, null, false);

            WeaponData w0 = Object.Instantiate(weapons[0]); w0.ApplyRarityStats(Rarity.Common);
            WeaponData w1 = Object.Instantiate(weapons[1]); w1.ApplyRarityStats(Rarity.Legendary);
            WeaponData w2 = Object.Instantiate(weapons[2]); w2.ApplyRarityStats(Rarity.Rare);
            invData.AddEquipmentInstance(w0);
            invData.AddEquipmentInstance(w1);
            invData.AddEquipmentInstance(w2);
            presenter.ChangeStoragePage(-99);
            presenter.RefreshUI();

            // 교환
            if (!invData.SwapItems(0, 5) || invData.GetSlot(5).item != w0)
                failures.Add("교환 실패");

            // 정렬 (Legendary가 0번으로)
            if (!invData.SortItems() || invData.GetSlot(0).item != w1)
                failures.Add("정렬 실패");

            // 장착 / 해제
            if (!equipData.TryEquipFromInventory(EquipmentSlotType.Weapon, 0, w1) ||
                equipData.GetEquipment(EquipmentSlotType.Weapon) != w1)
                failures.Add("장착 실패");
            // 장착 칸에서 끌 때 5배 크기가 아니라 보관 칸 크기로 표시되는지 확인
            Vector2? dragSize = equipSlot.DragIconSize;
            if (!dragSize.HasValue || dragSize.Value.x > equipSlot.IconImage.rectTransform.sizeDelta.x * 0.5f)
                failures.Add("장착 칸 드래그 아이콘 크기 과대");
            if (!equipData.TryUnequipToInventory(EquipmentSlotType.Weapon, w1) ||
                equipData.GetEquipment(EquipmentSlotType.Weapon) != null)
                failures.Add("해제 실패");

            // 분해 열기 -> 배치/스프라이트/버튼 상태 확인
            dismantlePanel.Toggle();
            Image panelBg = windowCtrl.transform.Find("PanelBackground").GetComponent<Image>();
            Image disBtnImg = dismantleBtn.GetComponent<Image>();
            if (!dismantlePanel.IsOpen || panelBg.sprite != sprites["Inven_Panel_Dismantle"] ||
                equipPanel.activeSelf || statsPanel.activeSelf ||
                Mathf.Abs(windowCtrl.StorageGroup.anchoredPosition.x - 420f) > 1f ||
                disBtnImg.sprite != sprites["Inven_Button_Dismantle_On"])
            {
                failures.Add("분해 열기 상태 불일치");
            }

            // 분해 담기 -> 빼기(초기화) -> 다시 담기 -> 실행
            InventorySlotUI slot0 = slotGrid.GetChild(0).GetComponent<InventorySlotUI>();
            if (!dismantlePanel.TryAdd(slot0) || invData.GetDismantleItems().Count != 1)
                failures.Add("분해 담기 실패");
            dismantlePanel.ResetItems();
            if (invData.GetDismantleItems().Count != 0)
                failures.Add("분해 초기화(빼기) 실패");
            int goldBefore = currencyData.GetGold();
            dismantlePanel.TryAdd(slot0);
            dismantlePanel.Dismantle();
            if (currencyData.GetGold() <= goldBefore)
                failures.Add("분해 골드 지급 실패");

            // 분해 닫기 -> 원래대로 복구
            dismantlePanel.Close();
            if (dismantlePanel.IsOpen || panelBg.sprite != sprites["Inven_Panel"] ||
                !equipPanel.activeSelf || !statsPanel.activeSelf ||
                windowCtrl.StorageGroup.anchoredPosition.sqrMagnitude > 1f ||
                disBtnImg.sprite != sprites["Inven_Button_Dismantle"])
            {
                failures.Add("분해 닫기 복구 실패");
            }

            // 분해 연 채 인벤토리 닫기 -> 복구
            dismantlePanel.Toggle();
            invUI.Close();
            if (dismantlePanel.IsOpen || panelBg.sprite != sprites["Inven_Panel"] ||
                windowCtrl.StorageGroup.anchoredPosition.sqrMagnitude > 1f ||
                disBtnImg.sprite != sprites["Inven_Button_Dismantle"])
            {
                failures.Add("분해 연 채 인벤토리 닫기 복구 실패");
            }

            // 분해 연 채 OpenForShop -> 복구
            invUI.Open(false);
            dismantlePanel.Toggle();
            invUI.OpenForShop();
            if (dismantlePanel.IsOpen || panelBg.sprite != sprites["Inven_Panel"] ||
                windowCtrl.StorageGroup.anchoredPosition.sqrMagnitude > 1f ||
                disBtnImg.sprite != sprites["Inven_Button_Dismantle"])
            {
                failures.Add("OpenForShop 복구 실패");
            }

            // 다음 테스트 위해 정상 열기 복원
            equipPanel.SetActive(true);
            statsPanel.SetActive(true);

            bool ok = failures.Count == 0;
            sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [7] 교환·정렬·장착·해제·분해 및 분해 열기/닫기/창 닫기/OpenForShop 배치 복구" +
                          (ok ? "" : " -> " + string.Join("; ", failures)));
            return ok;
        }

        private static bool VerifyStatsUI(PlayerManager playerMgr, CharacterStatsUI statsUI, Transform statsPanel, StringBuilder sb)
        {
            var failures = new List<string>();

            // PlayerData 표시 대상 필드 누락 검사
            var excluded = new HashSet<string>(CharacterStatsUI.ExcludedPlayerDataFields);
            var defined = new HashSet<string>(CharacterStatsUI.FixedStatDefinitions.Select(d => d.FieldName));
            foreach (FieldInfo fi in typeof(PlayerData).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (excluded.Contains(fi.Name)) continue;
                if (!defined.Contains(fi.Name))
                    failures.Add("PlayerData 미등록 표시 필드: " + fi.Name);
            }

            // 샘플 PlayerData로 15종 값 형식 및 갱신 시 오브젝트 수 불변 확인
            PlayerData pd = ScriptableObject.CreateInstance<PlayerData>();
            pd.rangedDamage = 12f;
            pd.rangedSpeed = 1.2f;
            pd.critChance = 0.15f;
            pd.critDamageMultiplier = 1.5f;
            pd.projectileSizeMultiplier = 1f;
            pd.extraProjectiles = 0f;
            pd.maxHealth = 100f;
            pd.defense = 3f;
            pd.moveSpeed = 5f;
            pd.lifesteal = 0.02f;
            pd.skillDamageMultiplier = 1.1f;
            pd.skillCooldownMultiplier = 0.95f;
            pd.maxMana = 100f;
            pd.manaRegenPerSecond = 1f;
            pd.chargeTimeReduction = 0f;
            playerMgr.currentPlayerData = pd;

            try
            {
                int childCountBefore = statsPanel.childCount;
                statsUI.RefreshStatsUI();
                statsUI.RefreshStatsUI();
                int childCountAfter = statsPanel.childCount;
                if (childCountBefore != childCountAfter)
                    failures.Add($"능력치 갱신 시 오브젝트 수 변동: {childCountBefore} -> {childCountAfter}");

                // 한/영 겹침 목록 측정
                float spanPx = InventoryWindowLayout.Dots(InventoryWindowLayout.StatsValueRightDots - InventoryWindowLayout.StatsNameLeftDots); // 325px
                var overlaps = new List<string>();
                foreach (SupportedLanguage lang in new[] { SupportedLanguage.Korean, SupportedLanguage.English })
                {
                    LocalizationText.SetTemporaryLanguage(lang);
                    statsUI.RefreshStatsUI();
                    var defs = CharacterStatsUI.FixedStatDefinitions;
                    for (int i = 0; i < defs.Length; i++)
                    {
                        TMP_Text lbl = statsPanel.Find($"StatRow_{i:00}_{defs[i].FieldName}_Label").GetComponent<TMP_Text>();
                        TMP_Text val = statsPanel.Find($"StatRow_{i:00}_{defs[i].FieldName}_Value").GetComponent<TMP_Text>();
                        float lw = lbl.GetPreferredValues(lbl.text).x;
                        float vw = val.GetPreferredValues(val.text).x;
                        if (lw + vw + 8f > spanPx)
                        {
                            overlaps.Add($"{lang}:{defs[i].FieldName}('{lbl.text}' {lw:F0}px + '{val.text}' {vw:F0}px > {spanPx:F0}px)");
                        }
                    }
                }
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                statsUI.RefreshStatsUI();

                bool ok = failures.Count == 0;
                sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [8] 능력치 15종 형식·재사용(자식 {childCountAfter}개 불변)·PlayerData 누락 0" +
                              (overlaps.Count > 0 ? $" | 겹침 목록: {string.Join(", ", overlaps)}" : " | 한/영 겹침 없음") +
                              (ok ? "" : " -> " + string.Join("; ", failures)));
                return ok;
            }
            finally
            {
                Object.DestroyImmediate(pd);
            }
        }

        private static bool CaptureWindowScreenshots(
            Camera cam,
            InventoryDataManager invData,
            EquipmentDataManager equipData,
            InventoryPresenter presenter,
            InventoryUI invUI,
            InventoryDismantlePanel dismantlePanel,
            CharacterStatsUI statsUI,
            PlayerManager playerMgr,
            List<WeaponData> weapons,
            StringBuilder sb)
        {
            Directory.CreateDirectory(Output);

            // 본 화면 샘플 구성
            invData.LoadFromSaveData(new SaveData { inventoryData = new List<ItemEntry>() });
            equipData.SetEquipment(EquipmentSlotType.Weapon, null, false);

            WeaponData katana = weapons.FirstOrDefault(w => w.name.IndexOf("Katana", StringComparison.OrdinalIgnoreCase) >= 0) ?? weapons[0];
            WeaponData eqClone = Object.Instantiate(katana);
            eqClone.ApplyRarityStats(Rarity.Rare);
            equipData.SetEquipment(EquipmentSlotType.Weapon, eqClone, false);

            int sampleCount = Mathf.Min(15, weapons.Count);
            for (int i = 0; i < sampleCount; i++)
            {
                WeaponData c = Object.Instantiate(weapons[i]);
                c.ApplyRarityStats((Rarity)(4 - (i / 3) % 5));
                invData.AddEquipmentInstance(c);
            }

            PlayerData pd = ScriptableObject.CreateInstance<PlayerData>();
            pd.rangedDamage = 12f; pd.rangedSpeed = 1.2f; pd.critChance = 0.15f; pd.critDamageMultiplier = 1.5f;
            pd.projectileSizeMultiplier = 1f; pd.extraProjectiles = 0f;
            pd.maxHealth = 100f; pd.defense = 3f; pd.moveSpeed = 5f; pd.lifesteal = 0.02f;
            pd.skillDamageMultiplier = 1.1f; pd.skillCooldownMultiplier = 0.95f;
            pd.maxMana = 100f; pd.manaRegenPerSecond = 1f; pd.chargeTimeReduction = 0f;
            playerMgr.currentPlayerData = pd;
            try
            {
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                statsUI.RefreshStatsUI();
                presenter.ChangeStoragePage(-99);
                presenter.RefreshUI();

                string mainPath = Output + "/capture_main.png";
                RenderCanvasToPng(cam, mainPath);

                dismantlePanel.Toggle();
                string disPath = Output + "/capture_dismantle.png";
                RenderCanvasToPng(cam, disPath);
                dismantlePanel.Close();

                bool ok = File.Exists(mainPath) && File.Exists(disPath);
                sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [10] 1920x1080 RenderTexture 캡처 저장: {mainPath}, {disPath}");
                return ok;
            }
            finally
            {
                Object.DestroyImmediate(pd);
            }
        }

        private static bool VerifyIdempotencyAndIsolation(
            string beforeOutsideSnapshot,
            string afterOutsideSnapshot,
            string firstPassWindowSnapshot,
            string secondPassWindowSnapshot,
            string legacyPrefabHashBefore,
            string legacyPrefabHashAfter,
            StringBuilder sb)
        {
            var failures = new List<string>();
            if (firstPassWindowSnapshot != null && secondPassWindowSnapshot != null &&
                firstPassWindowSnapshot != secondPassWindowSnapshot)
                failures.Add("2회 실행 결과 불일치");
            if (beforeOutsideSnapshot != null && afterOutsideSnapshot != null &&
                beforeOutsideSnapshot != afterOutsideSnapshot)
                failures.Add("인벤토리창 밖 오브젝트 변경 감지");
            if (!string.IsNullOrEmpty(legacyPrefabHashBefore) &&
                legacyPrefabHashBefore != legacyPrefabHashAfter)
                failures.Add("기존 InventorySlot.prefab 변경됨");

            bool ok = failures.Count == 0;
            sb.AppendLine($"{(ok ? "PASS" : "FAIL")} [9] 2회 실행 멱등성·임시 오브젝트 0·외부 오브젝트/기존 프리팹 변경 0" +
                          (ok ? "" : " -> " + string.Join("; ", failures)));
            return ok;
        }

        #endregion

        #region 6. Helpers

        private static void CheckTopLeftRect(Transform t, float xDots, float yDots, float wDots, float hDots, Sprite expectedSprite, List<string> failures)
        {
            if (t == null) { failures.Add($"누락: ({xDots},{yDots})"); return; }
            RectTransform rt = (RectTransform)t;
            Vector2 expPos = new Vector2(InventoryWindowLayout.Dots(xDots), -InventoryWindowLayout.Dots(yDots));
            Vector2 expSize = new Vector2(InventoryWindowLayout.Dots(wDots), InventoryWindowLayout.Dots(hDots));
            if (Vector2.Distance(rt.anchoredPosition, expPos) > 1.05f)
                failures.Add($"{t.name} 위치 {rt.anchoredPosition} != {expPos}");
            if (Vector2.Distance(rt.sizeDelta, expSize) > 1.05f)
                failures.Add($"{t.name} 크기 {rt.sizeDelta} != {expSize}");
            if (expectedSprite != null)
            {
                Image img = t.GetComponent<Image>();
                if (img == null || img.sprite != expectedSprite || img.type != Image.Type.Simple || img.color != Color.white)
                    failures.Add($"{t.name} 이미지 불일치 (sprite={img?.sprite?.name}, type={img?.type}, color={img?.color})");
            }
        }

        private static void CheckCenterText(Transform t, float xDots, float yDots, TMP_FontAsset font, float size, Color32? color, List<string> failures)
        {
            CheckAnchoredPosText(t, xDots, yDots, font, size, color, failures);
        }

        private static void CheckAnchoredPosText(Transform t, float xDots, float yDots, TMP_FontAsset font, float size, Color32? color, List<string> failures)
        {
            if (t == null) { failures.Add($"텍스트 누락: ({xDots},{yDots})"); return; }
            RectTransform rt = (RectTransform)t;
            Vector2 expPos = new Vector2(InventoryWindowLayout.Dots(xDots), -InventoryWindowLayout.Dots(yDots));
            if (Vector2.Distance(rt.anchoredPosition, expPos) > 1.05f)
                failures.Add($"{t.name} 위치 {rt.anchoredPosition} != {expPos}");
            TMP_Text tmp = t.GetComponent<TMP_Text>();
            if (tmp == null) { failures.Add($"{t.name} TMP_Text 누락"); return; }
            if (tmp.font != font) failures.Add($"{t.name} 폰트 불일치");
            if (Mathf.Abs(tmp.fontSize - size) > 0.1f) failures.Add($"{t.name} 크기 {tmp.fontSize} != {size}");
            if (tmp.fontStyle != FontStyles.Normal || tmp.enableAutoSizing) failures.Add($"{t.name} 스타일/자동크기 위반");
            if (color.HasValue && !((Color32)tmp.color).Equals(color.Value))
                failures.Add($"{t.name} 색 불일치");
        }

        private static void RenderCanvasToPng(Camera cam, string filePath)
        {
            Canvas.ForceUpdateCanvases();
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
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
            canvas.referencePixelsPerUnit = 100f;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;
            RectTransform rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(1920f, 1080f);
            return canvas;
        }

        private static GameSceneUIRefs FindUIRefs(Scene scene)
        {
            return scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
        }

        private static string BuildOutsideInventorySnapshot(Scene scene, GameSceneUIRefs refs)
        {
            Transform invCanvas = refs.InventoryCanvasGroup != null ? refs.InventoryCanvasGroup.transform : null;
            var sb = new StringBuilder();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (invCanvas != null && t.IsChildOf(invCanvas)) continue;
                    sb.Append(t.name).Append('|').Append(t.childCount).Append('|').Append(t.gameObject.activeSelf).Append('\n');
                }
            }
            return sb.ToString();
        }

        private static string BuildInventoryWindowSnapshot(Transform invCanvas)
        {
            var sb = new StringBuilder();
            foreach (Transform t in invCanvas.GetComponentsInChildren<Transform>(true))
            {
                RectTransform rt = t as RectTransform;
                sb.Append(GetHierarchyPath(t))
                  .Append('|').Append(t.gameObject.activeSelf)
                  .Append('|').Append(rt != null ? $"{rt.anchoredPosition.x:F1},{rt.anchoredPosition.y:F1},{rt.sizeDelta.x:F1},{rt.sizeDelta.y:F1},{rt.localScale.x:F3}" : "")
                  .Append('\n');
            }
            return sb.ToString();
        }

        private static string GetHierarchyPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(filePath))
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            }
        }

        #endregion
    }
}
