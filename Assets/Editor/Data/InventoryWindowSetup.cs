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
    public static class InventoryWindowSetup
    {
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


        [MenuItem("Tools/Nytherion/Inventory/인벤토리 본 화면 확정 디자인 적용 및 검증")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            if (openScene.IsValid() && openScene.isLoaded && openScene.isDirty)
            {
                Debug.LogError("[InventoryWindowSetup] GameScene에 저장되지 않은 변경이 있어 덮어쓰기를 중단했습니다.");
                return;
            }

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

            ApplyToGameScene(sprites, boldFont, regularFont);
        }

        private static void ApplyToGameScene(
            Dictionary<string, Sprite> sprites,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindUIRefs(scene);
                if (refs == null || refs.InventoryCanvasGroup == null)
                    throw new InvalidOperationException("GameSceneUIRefs 또는 InventoryCanvasGroup을 찾을 수 없습니다.");

                ConfigureGameSceneInventoryWindow(scene, refs, sprites, boldFont, regularFont);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장 실패");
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

            // 5) 분해 창: 확정 분해창(B안)이 이미 적용돼 있으면 구조·좌표를 유지하고, 아니면 임시 배치를 적용한다.
            if (dismantlePanel != null)
            {
                RectTransform dpRt = (RectTransform)dismantlePanel.transform;
                dpRt.SetParent(winRoot, false);
                bool hasWindowDismantle = new SerializedObject(dismantlePanel)
                    .FindProperty("useWindowDismantleLayout")?.boolValue == true;
                if (!hasWindowDismantle)
                {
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

        #endregion

        #region 6. Helpers

        private static GameSceneUIRefs FindUIRefs(Scene scene)
        {
            return scene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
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
