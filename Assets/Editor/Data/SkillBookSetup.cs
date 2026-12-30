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
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Editor.Localization;
using Nytherion.UI.Components;
using Nytherion.UI.Skill;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>스킬창 보라색 책 디자인의 스프라이트 임포트·프리팹·GameScene 구성 및 자동 검증을 수행한다.</summary>
    [InitializeOnLoad]
    public static class SkillBookSetup
    {
        public const string Output = "output/skill-book";
        private const string SourceSpritesDir = "C:/Users/kyung/Desktop/ArtDrafts/SkillUI/Final/Sprites";
        private const string BookArtRoot = "Assets/Nytherion/Art/UI/Skills/Book/";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RegularFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string StorageSlotPrefabPath = "Assets/Prefabs/UI/Skills/SkillStorageSlot.prefab";
        private const string TooltipPrefabPath = "Assets/Prefabs/UI/Skills/SkillTooltip.prefab";
        private const string ControllerPrefabPath = "Assets/Prefabs/Infrastructure/Managers/SkillUIController.prefab";
        private static readonly string[] EquipSlotPrefabPaths =
        {
            "Assets/Prefabs/UI/Skills/SkillEquipSlot.prefab",
            "Assets/Prefabs/UI/Skills/SkillEquipSlot 1.prefab",
            "Assets/Prefabs/UI/Skills/SkillEquipSlot 2.prefab",
        };

        private static readonly string[] BookSpriteNames =
        {
            "Skill_Book.png",
            "Skill_Equip.png",
            "Skill_Equip_On.png",
            "Skill_Key.png",
            "Skill_Level.png",
            "Skill_Level_Empty.png",
            "Skill_PageNext.png",
            "Skill_PageNext_Hover.png",
            "Skill_PagePrev.png",
            "Skill_PagePrev_Hover.png",
            "Skill_Slot.png",
            "Skill_Slot_Empty.png",
            "Skill_Sort.png",
            "Skill_Sort_Hover.png",
            "Skill_Tooltip.png",
            "Skill_Tooltip_Divider.png",
            "Skill_Tooltip_Dots.png",
            "Skill_Tooltip_Icon.png",
            "Skill_Tooltip_Stats.png",
        };

        // 확정 디자인 좌표 (기준 해상도 1920x1080, SkillPanel 중심 기준, 위가 +)
        private static readonly Vector2 BookPanelSize = new Vector2(1470f, 1026f);
        private static readonly Vector2 EquipTitlePos = new Vector2(-342f, 370f);
        private static readonly Vector2 StorageTitlePos = new Vector2(342f, 370f);
        private static readonly Vector2 TitleSize = new Vector2(300f, 48f);
        private static readonly Vector2 EquipSlotSize = new Vector2(174f, 174f);
        private static readonly Vector2 EquipSlotQPos = new Vector2(-342f, 162f);
        private static readonly Vector2 EquipSlotEPos = new Vector2(-522f, -150f);
        private static readonly Vector2 EquipSlotRPos = new Vector2(-162f, -150f);
        private static readonly Vector2 KeyBadgeOffset = new Vector2(0f, -96f);
        private static readonly Vector2 KeyBadgeSize = new Vector2(78f, 78f);
        private static readonly Vector2 StorageGridPos = new Vector2(342f, 18f);
        private static readonly Vector2 StorageGridSize = new Vector2(534f, 534f);
        private static readonly Vector2 StorageDropAreaPos = new Vector2(342f, 30f);
        private static readonly Vector2 StorageDropAreaSize = new Vector2(594f, 786f);
        private static readonly Vector2 PrevButtonPos = new Vector2(210f, -306f);
        private static readonly Vector2 NextButtonPos = new Vector2(474f, -306f);
        private static readonly Vector2 PageTextPos = new Vector2(342f, -307f);
        private static readonly Vector2 PageTextSize = new Vector2(150f, 48f);
        private static readonly Vector2 SortButtonPos = new Vector2(570f, 372f);
        private static readonly Vector2 SmallButtonSize = new Vector2(78f, 78f);

        private static readonly Color32 KeyTextColor = new Color32(255, 240, 180, 255);   // #FFF0B4
        private static readonly Color32 PageTextColor = new Color32(255, 233, 168, 255);  // #FFE9A8
        private const float DisabledAlpha = 0.45f;

        // Galmuri11 SDF (pointSize=90, lineHeight=120) 기준: 24px에서 줄 간격 36px (+4px = 4/24*100 = 16.6667f)
        private const float DescriptionLineSpacing = 16.6667f;

        static SkillBookSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(Output + "/inspect.request"))
            {
                File.Delete(Output + "/inspect.request");
                try { InspectScene(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/inspect.txt", "FAIL " + ex);
                    Debug.LogException(ex);
                }
                return;
            }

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

        [MenuItem("Tools/Nytherion/Skills/보라색 책 스킬창 적용 및 검증")]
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

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Dictionary<string, Sprite> sprites = ConfigureAndLoadAllSprites();
            UpdateLocalizationTables();
            ConfigureSlotPrefabs(sprites);
            BuildSkillTooltipPrefabAndLinkController(sprites);

            string beforeOutsideSnapshot;
            Dictionary<int, string> beforeEquipKeyMap;
            string afterOutsideSnapshot;

            bool opened = !openScene.IsValid() || !openScene.isLoaded;
            Scene scene = opened ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive) : openScene;
            try
            {
                GameSceneUIRefs refs = FindSkillUIRefs(scene);
                beforeOutsideSnapshot = BuildOutsideSkillSnapshot(scene, refs);
                beforeEquipKeyMap = CaptureEquipKeyMap(refs);

                ConfigureGameSceneSkillUI(scene, refs, sprites, beforeEquipKeyMap);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장 실패");

                afterOutsideSnapshot = BuildOutsideSkillSnapshot(scene, refs);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            RunVerification(sprites, beforeOutsideSnapshot, afterOutsideSnapshot, beforeEquipKeyMap);
        }

        [MenuItem("Tools/Nytherion/Skills/보라색 책 스킬창 검증")]
        public static void VerifyOnly()
        {
            Directory.CreateDirectory(Output);
            Dictionary<string, Sprite> sprites = LoadAllSprites();
            RunVerification(sprites, null, null, null);
        }

        public static void BuildSkillTooltipPrefabAndLinkController()
        {
            Dictionary<string, Sprite> sprites = ConfigureAndLoadAllSprites();
            BuildSkillTooltipPrefabAndLinkController(sprites);
        }

        private static void InspectScene()
        {
            Directory.CreateDirectory(Output);
            var sb = new StringBuilder();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                sb.AppendLine($"Scene={scene.path}, isDirty={scene.isDirty}, openedByScript={opened}");
                GameSceneUIRefs refs = FindSkillUIRefs(scene);
                sb.AppendLine($"SkillMainPanel={GetHierarchyPath(refs.SkillMainPanel.transform)}");
                sb.AppendLine($"storageContent={GetHierarchyPath(refs.storageContent)}");
                sb.AppendLine($"storageDropArea={(refs.storageDropArea != null ? GetHierarchyPath(refs.storageDropArea.transform) : "null")}");
                sb.AppendLine($"SkillPreviousPageButton={(refs.SkillPreviousPageButton != null ? GetHierarchyPath(refs.SkillPreviousPageButton.transform) : "null")}");
                sb.AppendLine($"SkillNextPageButton={(refs.SkillNextPageButton != null ? GetHierarchyPath(refs.SkillNextPageButton.transform) : "null")}");
                sb.AppendLine($"SkillPageText={(refs.SkillPageText != null ? GetHierarchyPath(refs.SkillPageText.transform) : "null")}");
                sb.AppendLine($"SkillStorageSortButton={(refs.SkillStorageSortButton != null ? GetHierarchyPath(refs.SkillStorageSortButton.transform) : "null")}");
                sb.AppendLine($"SkillTooltip={(refs.SkillTooltip != null ? GetHierarchyPath(refs.SkillTooltip.transform) : "null")}");
                sb.AppendLine("EquipSlots:");
                for (int i = 0; i < refs.equipSlots.Length; i++)
                {
                    SkillSlotUI slot = refs.equipSlots[i];
                    TMP_Text label = slot != null ? slot.GetComponentInChildren<TMP_Text>(true) : null;
                    sb.AppendLine($"  [{i}] name={slot?.name}, slotIndex={slot?.slotIndex}, slotType={slot?.slotType}, key='{label?.text}', path={GetHierarchyPath(slot?.transform)}");
                }
                sb.AppendLine("SkillMainPanel Children:");
                DumpHierarchy(refs.SkillMainPanel.transform, sb, "  ");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            File.WriteAllText(Output + "/inspect.txt", sb.ToString());
        }

        private static Dictionary<string, Sprite> ConfigureAndLoadAllSprites()
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (string fileName in BookSpriteNames)
            {
                string assetPath = BookArtRoot + fileName;
                if (!File.Exists(assetPath))
                    throw new FileNotFoundException("스프라이트 파일 누락: " + assetPath);

                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null)
                    throw new InvalidOperationException("TextureImporter를 찾을 수 없음: " + assetPath);

                Vector4 border = GetExpectedBorder(fileName);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                bool needsReimport =
                    importer.textureType != TextureImporterType.Sprite ||
                    importer.spriteImportMode != SpriteImportMode.Single ||
                    !Mathf.Approximately(importer.spritePixelsPerUnit, 100f) ||
                    importer.filterMode != FilterMode.Point ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.mipmapEnabled ||
                    importer.wrapMode != TextureWrapMode.Clamp ||
                    !importer.alphaIsTransparency ||
                    importer.npotScale != TextureImporterNPOTScale.None ||
                    settings.spriteMeshType != SpriteMeshType.FullRect ||
                    importer.spriteBorder != border;

                if (needsReimport)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 100f;
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = false;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.alphaIsTransparency = true;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    importer.spriteBorder = border;
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                }

                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sprite == null)
                    throw new InvalidOperationException("Sprite 로드 실패: " + assetPath);
                dict[fileName] = sprite;
            }
            return dict;
        }

        private static Dictionary<string, Sprite> LoadAllSprites()
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (string fileName in BookSpriteNames)
            {
                string assetPath = BookArtRoot + fileName;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sprite != null) dict[fileName] = sprite;
            }
            return dict;
        }

        private static Vector4 GetExpectedBorder(string fileName)
        {
            if (string.Equals(fileName, "Skill_Tooltip.png", StringComparison.OrdinalIgnoreCase))
                return new Vector4(8f, 11f, 11f, 8f);
            if (string.Equals(fileName, "Skill_Tooltip_Stats.png", StringComparison.OrdinalIgnoreCase))
                return new Vector4(2f, 2f, 2f, 2f);
            return Vector4.zero;
        }

        private static void UpdateLocalizationTables()
        {
            SetLocalizationEntry(LocalizationTables.UI, "ui.skill.equipped", "장착", "Equipped");
            SetLocalizationEntry(LocalizationTables.UI, "ui.skill.storage", "보관함", "Storage");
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
                StringTableEntry entry = table.GetEntry(key) ?? table.AddEntry(key, value);
                entry.Value = value;
                EditorUtility.SetDirty(table);
                AssetDatabase.SaveAssetIfDirty(table);
            }

            if (collection.SharedData != null)
            {
                EditorUtility.SetDirty(collection.SharedData);
                AssetDatabase.SaveAssetIfDirty(collection.SharedData);
            }
        }

        private static void ConfigureSlotPrefabs(Dictionary<string, Sprite> sprites)
        {
            TMP_FontAsset boldFont = LoadRequiredAsset<TMP_FontAsset>(BoldFontPath);

            // 1. SkillStorageSlot.prefab
            if (File.Exists(StorageSlotPrefabPath))
            {
                GameObject root = PrefabUtility.LoadPrefabContents(StorageSlotPrefabPath);
                try
                {
                    ConfigureStorageSlotObject(root, sprites["Skill_Slot.png"], sprites["Skill_Slot_Empty.png"]);
                    PrefabUtility.SaveAsPrefabAsset(root, StorageSlotPrefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }

            // 2. SkillEquipSlot*.prefab
            foreach (string prefabPath in EquipSlotPrefabPaths)
            {
                if (!File.Exists(prefabPath)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    ConfigureEquipSlotObject(root, sprites["Skill_Equip_On.png"], sprites["Skill_Equip.png"],
                        sprites["Skill_Key.png"], boldFont, null);
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        private static void ConfigureStorageSlotObject(GameObject root, Sprite filledSprite, Sprite emptySprite)
        {
            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = Vector2.one * SkillUIController.StorageSlotSize;

            PixelPerfectSlotFrame frame = root.GetComponent<PixelPerfectSlotFrame>();
            if (frame != null) frame.enabled = false;

            Image bg = root.GetComponent<Image>();
            bg.sprite = emptySprite;
            bg.color = Color.white;
            bg.type = Image.Type.Simple;
            bg.preserveAspect = true;
            bg.raycastTarget = true;

            SkillSlotUI slot = root.GetComponent<SkillSlotUI>();
            var so = new SerializedObject(slot);
            so.FindProperty("filledSprite").objectReferenceValue = filledSprite;
            so.FindProperty("emptySprite").objectReferenceValue = emptySprite;

            Transform iconTransform = root.transform.Find("Icon");
            if (iconTransform != null)
            {
                Image icon = iconTransform.GetComponent<Image>();
                ConfigureSlotIcon(icon);
                so.FindProperty("skillIcon").objectReferenceValue = icon;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureEquipSlotObject(
            GameObject root,
            Sprite filledSprite,
            Sprite emptySprite,
            Sprite keySprite,
            TMP_FontAsset boldFont,
            string preserveKeyText)
        {
            RectTransform rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = EquipSlotSize;

            PixelPerfectSlotFrame frame = root.GetComponent<PixelPerfectSlotFrame>();
            if (frame != null) frame.enabled = false;

            Image bg = root.GetComponent<Image>();
            bg.sprite = emptySprite;
            bg.color = Color.white;
            bg.type = Image.Type.Simple;
            bg.preserveAspect = true;
            bg.raycastTarget = true;

            SkillSlotUI slot = root.GetComponent<SkillSlotUI>();
            var so = new SerializedObject(slot);
            so.FindProperty("filledSprite").objectReferenceValue = filledSprite;
            so.FindProperty("emptySprite").objectReferenceValue = emptySprite;

            Transform iconTransform = root.transform.Find("Icon");
            if (iconTransform != null)
            {
                Image icon = iconTransform.GetComponent<Image>();
                ConfigureSlotIcon(icon);
                so.FindProperty("skillIcon").objectReferenceValue = icon;
                iconTransform.SetSiblingIndex(0);
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // 단축키 배경 (Skill_Key, 78x78, (0, -96), 슬롯·아이콘보다 앞)
            Transform keyBadgeTransform = root.transform.Find("KeyBadge");
            GameObject keyBadgeGo;
            if (keyBadgeTransform == null)
            {
                keyBadgeGo = new GameObject("KeyBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                keyBadgeGo.layer = root.layer;
                keyBadgeGo.transform.SetParent(root.transform, false);
            }
            else
            {
                keyBadgeGo = keyBadgeTransform.gameObject;
            }

            RectTransform keyBadgeRect = keyBadgeGo.GetComponent<RectTransform>();
            keyBadgeRect.anchorMin = keyBadgeRect.anchorMax = keyBadgeRect.pivot = new Vector2(0.5f, 0.5f);
            keyBadgeRect.anchoredPosition = KeyBadgeOffset;
            keyBadgeRect.sizeDelta = KeyBadgeSize;
            keyBadgeRect.localScale = Vector3.one;

            Image keyBadgeImg = keyBadgeGo.GetComponent<Image>();
            keyBadgeImg.sprite = keySprite;
            keyBadgeImg.color = Color.white;
            keyBadgeImg.type = Image.Type.Simple;
            keyBadgeImg.preserveAspect = true;
            keyBadgeImg.raycastTarget = false;

            // 기존 단축키 글자 (Q / E / R) — KeyBadge 바로 앞(마지막 자식)에 배치
            TMP_Text keyLabel = root.GetComponentsInChildren<TMP_Text>(true)
                .FirstOrDefault(t => t.name == "Text (TMP)" || t.name == "KeyText")
                ?? root.GetComponentInChildren<TMP_Text>(true);

            if (keyLabel != null)
            {
                if (keyLabel.transform.parent != root.transform)
                    keyLabel.transform.SetParent(root.transform, false);

                string currentKey = !string.IsNullOrEmpty(preserveKeyText) ? preserveKeyText : keyLabel.text;
                RectTransform labelRect = keyLabel.rectTransform;
                labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = new Vector2(0.5f, 0.5f);
                labelRect.anchoredPosition = KeyBadgeOffset;
                labelRect.sizeDelta = KeyBadgeSize;
                labelRect.localScale = Vector3.one;

                keyLabel.font = boldFont;
                keyLabel.fontSize = 36f;
                keyLabel.fontStyle = FontStyles.Normal;
                keyLabel.color = KeyTextColor;
                keyLabel.alignment = TextAlignmentOptions.Center;
                keyLabel.enableWordWrapping = false;
                keyLabel.overflowMode = TextOverflowModes.Overflow;
                keyLabel.raycastTarget = false;
                keyLabel.text = currentKey;

                keyBadgeTransform = keyBadgeGo.transform;
                keyBadgeTransform.SetAsLastSibling();
                keyLabel.transform.SetAsLastSibling();
            }
            else
            {
                keyBadgeGo.transform.SetAsLastSibling();
            }
        }

        private static void ConfigureSlotIcon(Image icon)
        {
            if (icon == null) return;
            RectTransform rect = icon.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.one * 96f;
            rect.localScale = Vector3.one;
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.sprite = null;
            icon.enabled = false;
        }

        private static void BuildSkillTooltipPrefabAndLinkController(Dictionary<string, Sprite> sprites)
        {
            TMP_FontAsset boldFont = LoadRequiredAsset<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = LoadRequiredAsset<TMP_FontAsset>(RegularFontPath);

            var root = new GameObject("SkillTooltip", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasGroup), typeof(Image), typeof(SkillTooltip));
            root.layer = 5;
            try
            {
                RectTransform rootRect = (RectTransform)root.transform;
                rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
                rootRect.pivot = new Vector2(0f, 1f);
                rootRect.anchoredPosition = Vector2.zero;
                rootRect.sizeDelta = new Vector2(SkillTooltip.TooltipWidth, 432f);

                Canvas canvas = root.GetComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 920;

                CanvasGroup group = root.GetComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;

                Image bg = root.GetComponent<Image>();
                bg.sprite = sprites["Skill_Tooltip.png"];
                bg.color = Color.white;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 0.25f; // 1도트 = 4px (PPU 100 / 0.25 = 4x)
                bg.preserveAspect = false;
                bg.raycastTarget = false;

                // 아이콘 틀 (112x112 at (36, -36))
                Image iconFrame = CreateTopLeftImage("IconFrame", root.transform,
                    new Vector2(36f, -36f), new Vector2(112f, 112f), sprites["Skill_Tooltip_Icon.png"]);

                // 스킬 아이콘 (96x96 at (44, -44))
                Image skillIcon = CreateTopLeftImage("Icon", root.transform,
                    new Vector2(44f, -44f), new Vector2(96f, 96f), null);
                skillIcon.preserveAspect = true;

                // 이름 (36px Bold #231A3D, 왼쪽 정렬, (168, -44), 폭 400)
                TextMeshProUGUI nameText = CreateTopLeftText("Name", root.transform, boldFont,
                    SkillTooltip.NameFontSize, SkillTooltip.DarkTextColor,
                    new Vector2(SkillTooltip.NameX, SkillTooltip.NameY),
                    new Vector2(SkillTooltip.NameWidth, 48f), TextAlignmentOptions.TopLeft);
                nameText.enableWordWrapping = false;
                nameText.overflowMode = TextOverflowModes.Ellipsis;

                // 레벨 보석 10개 (28x28, 시작 (168, -108), 간격 36)
                var levelPanelGo = new GameObject("LevelIconPanel", typeof(RectTransform));
                levelPanelGo.layer = 5;
                levelPanelGo.transform.SetParent(root.transform, false);
                RectTransform levelPanelRect = (RectTransform)levelPanelGo.transform;
                levelPanelRect.anchorMin = levelPanelRect.anchorMax = levelPanelRect.pivot = new Vector2(0f, 1f);
                levelPanelRect.anchoredPosition = new Vector2(SkillTooltip.LevelStartX, SkillTooltip.LevelStartY);
                levelPanelRect.sizeDelta = new Vector2(SkillTooltip.LevelGemStep * (SkillState.MaxLevel - 1) + SkillTooltip.LevelGemSize, SkillTooltip.LevelGemSize);

                var levelImages = new Image[SkillState.MaxLevel];
                for (int i = 0; i < SkillState.MaxLevel; i++)
                {
                    Image gem = CreateTopLeftImage($"LevelIcon_{i + 1}", levelPanelRect,
                        new Vector2(i * SkillTooltip.LevelGemStep, 0f),
                        Vector2.one * SkillTooltip.LevelGemSize,
                        sprites["Skill_Level_Empty.png"]);
                    gem.preserveAspect = true;
                    levelImages[i] = gem;
                }

                // 구분선 (520x20 at (40, -160))
                Image divider = CreateTopLeftImage("Divider", root.transform,
                    new Vector2(SkillTooltip.DividerX, SkillTooltip.DividerY),
                    new Vector2(SkillTooltip.DividerWidth, SkillTooltip.DividerHeight),
                    sprites["Skill_Tooltip_Divider.png"]);

                // 수치 상자 (Sliced 528 x 4*(3+11n) at (36, -192))
                Image statsBox = CreateTopLeftImage("StatsBox", root.transform,
                    new Vector2(SkillTooltip.StatsBoxX, SkillTooltip.StatsBoxY),
                    new Vector2(SkillTooltip.StatsBoxWidth, 100f),
                    sprites["Skill_Tooltip_Stats.png"]);
                statsBox.type = Image.Type.Sliced;
                statsBox.pixelsPerUnitMultiplier = 0.25f;
                statsBox.preserveAspect = false;

                // 수치 줄 컨테이너 + 7개 미리 배치
                var rowsRootGo = new GameObject("StatRows", typeof(RectTransform));
                rowsRootGo.layer = 5;
                rowsRootGo.transform.SetParent(root.transform, false);
                RectTransform rowsRootRect = (RectTransform)rowsRootGo.transform;
                rowsRootRect.anchorMin = rowsRootRect.anchorMax = rowsRootRect.pivot = new Vector2(0f, 1f);
                rowsRootRect.anchoredPosition = Vector2.zero;
                rowsRootRect.sizeDelta = new Vector2(SkillTooltip.TooltipWidth, 0f);

                var rowViews = new List<SkillTooltip.StatRowView>(SkillTooltip.PrebuiltStatRowCount);
                for (int i = 0; i < SkillTooltip.PrebuiltStatRowCount; i++)
                {
                    var rowGo = new GameObject($"StatRow_{i + 1}", typeof(RectTransform));
                    rowGo.layer = 5;
                    rowGo.transform.SetParent(rowsRootRect, false);
                    RectTransform rowRect = (RectTransform)rowGo.transform;
                    rowRect.anchorMin = rowRect.anchorMax = rowRect.pivot = new Vector2(0f, 1f);
                    rowRect.anchoredPosition = Vector2.zero;
                    rowRect.sizeDelta = new Vector2(SkillTooltip.TooltipWidth, 0f);

                    Image dots = CreateTopLeftImage("Dots", rowRect,
                        new Vector2(SkillTooltip.DotsX, -SkillTooltip.UnitScale * (49f + 11f * i)),
                        new Vector2(SkillTooltip.DotsWidth, SkillTooltip.DotsHeight),
                        sprites["Skill_Tooltip_Dots.png"]);
                    dots.gameObject.SetActive(i >= 1);

                    float cy = -(SkillTooltip.UnitScale * (49f + 11f * i) + 24f);
                    TextMeshProUGUI label = CreateMidlineText("Label", rowRect, regularFont, 24f,
                        SkillTooltip.StatLabelColor, new Vector2(0f, 0.5f),
                        new Vector2(SkillTooltip.StatLabelX, cy), new Vector2(240f, 36f),
                        TextAlignmentOptions.MidlineLeft);

                    TextMeshProUGUI val = CreateMidlineText("Value", rowRect, boldFont, 24f,
                        SkillTooltip.StatValueColor, new Vector2(1f, 0.5f),
                        new Vector2(SkillTooltip.StatValueRightX, cy), new Vector2(240f, 36f),
                        TextAlignmentOptions.MidlineRight);

                    rowViews.Add(new SkillTooltip.StatRowView
                    {
                        root = rowGo,
                        dots = dots,
                        labelText = label,
                        valueText = val
                    });
                }

                // 레거시 호환 숨김 텍스트
                TextMeshProUGUI legacyStats = CreateTopLeftText("Stats", root.transform, regularFont, 24f,
                    SkillTooltip.StatLabelColor, new Vector2(56f, -204f), new Vector2(488f, 80f),
                    TextAlignmentOptions.TopLeft);
                legacyStats.gameObject.SetActive(false);

                // 설명 (24px Regular #231A3D, 줄 간격 36px, x=44, 폭 512)
                TextMeshProUGUI description = CreateTopLeftText("Description", root.transform, regularFont, 24f,
                    SkillTooltip.DarkTextColor, new Vector2(SkillTooltip.DescriptionX, -310f),
                    new Vector2(SkillTooltip.DescriptionWidth, 72f), TextAlignmentOptions.TopLeft);
                description.enableWordWrapping = true;
                description.overflowMode = TextOverflowModes.Overflow;
                description.lineSpacing = DescriptionLineSpacing;

                // SkillTooltip 직렬화 필드 연결
                SkillTooltip tooltip = root.GetComponent<SkillTooltip>();
                var so = new SerializedObject(tooltip);
                so.FindProperty("canvasGroup").objectReferenceValue = group;
                so.FindProperty("nameText").objectReferenceValue = nameText;
                so.FindProperty("skillIcon").objectReferenceValue = skillIcon;
                so.FindProperty("levelIconPanel").objectReferenceValue = levelPanelRect;
                so.FindProperty("levelIcon").objectReferenceValue = sprites["Skill_Level.png"];
                so.FindProperty("levelEmptyIcon").objectReferenceValue = sprites["Skill_Level_Empty.png"];
                so.FindProperty("statsText").objectReferenceValue = legacyStats;
                so.FindProperty("descriptionText").objectReferenceValue = description;
                so.FindProperty("iconFrameRect").objectReferenceValue = iconFrame.rectTransform;
                so.FindProperty("dividerRect").objectReferenceValue = divider.rectTransform;
                so.FindProperty("statsBoxRect").objectReferenceValue = statsBox.rectTransform;
                so.FindProperty("statsRowsRoot").objectReferenceValue = rowsRootRect;

                SerializedProperty rowsProp = so.FindProperty("statRows");
                rowsProp.arraySize = rowViews.Count;
                for (int i = 0; i < rowViews.Count; i++)
                {
                    SerializedProperty elem = rowsProp.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("root").objectReferenceValue = rowViews[i].root;
                    elem.FindPropertyRelative("dots").objectReferenceValue = rowViews[i].dots;
                    elem.FindPropertyRelative("labelText").objectReferenceValue = rowViews[i].labelText;
                    elem.FindPropertyRelative("valueText").objectReferenceValue = rowViews[i].valueText;
                }

                SerializedProperty gemsProp = so.FindProperty("prebuiltLevelIcons");
                gemsProp.arraySize = levelImages.Length;
                for (int i = 0; i < levelImages.Length; i++)
                {
                    gemsProp.GetArrayElementAtIndex(i).objectReferenceValue = levelImages[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, TooltipPrefabPath);
                if (File.Exists(ControllerPrefabPath))
                {
                    GameObject controller = PrefabUtility.LoadPrefabContents(ControllerPrefabPath);
                    try
                    {
                        var controllerSo = new SerializedObject(controller.GetComponent<SkillUIController>());
                        controllerSo.FindProperty("skillTooltipPrefab").objectReferenceValue = savedPrefab.GetComponent<SkillTooltip>();
                        controllerSo.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(controller, ControllerPrefabPath);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(controller); }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureGameSceneSkillUI(
            Scene scene,
            GameSceneUIRefs refs,
            Dictionary<string, Sprite> sprites,
            Dictionary<int, string> equipKeyMap)
        {
            TMP_FontAsset boldFont = LoadRequiredAsset<TMP_FontAsset>(BoldFontPath);
            Transform panelTransform = refs.SkillMainPanel.transform;
            RectTransform panelRect = (RectTransform)panelTransform;

            // 1. SkillPanel (1470x1026, 화면 중앙 (0,0), Skill_Book)
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = BookPanelSize;
            panelRect.localScale = Vector3.one;

            Image panelImage = panelTransform.GetComponent<Image>();
            if (panelImage == null) panelImage = panelTransform.gameObject.AddComponent<Image>();
            panelImage.sprite = sprites["Skill_Book.png"];
            panelImage.color = Color.white;
            panelImage.type = Image.Type.Simple;
            panelImage.preserveAspect = true;

            // 2. 보관함 격자 먼저 분리 (StorageDropArea 하위 Viewport에 있던 경우 보호)
            RectTransform contentRect = (RectTransform)refs.storageContent;
            contentRect.SetParent(panelTransform, false);

            // StorageDropArea (594x786, 중심 (342, 30), 칸·버튼 입력을 막지 않도록 가장 먼저 배치)
            RectTransform dropRect;
            if (refs.storageDropArea != null)
            {
                dropRect = (RectTransform)refs.storageDropArea.transform;
                dropRect.SetParent(panelTransform, false);
            }
            else
            {
                var dropGo = new GameObject("StorageDropArea", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(SkillStorageArea));
                dropGo.layer = panelTransform.gameObject.layer;
                dropGo.transform.SetParent(panelTransform, false);
                dropRect = (RectTransform)dropGo.transform;
                refs.storageDropArea = dropGo.GetComponent<SkillStorageArea>();
            }
            dropRect.name = "StorageDropArea";
            dropRect.anchorMin = dropRect.anchorMax = dropRect.pivot = new Vector2(0.5f, 0.5f);
            dropRect.anchoredPosition = StorageDropAreaPos;
            dropRect.sizeDelta = StorageDropAreaSize;
            dropRect.localScale = Vector3.one;
            dropRect.gameObject.SetActive(true);
            ScrollRect dropScroll = dropRect.GetComponent<ScrollRect>();
            if (dropScroll != null) dropScroll.enabled = false;
            for (int i = 0; i < dropRect.childCount; i++)
            {
                dropRect.GetChild(i).gameObject.SetActive(false);
            }
            Image dropImage = dropRect.GetComponent<Image>() ?? dropRect.gameObject.AddComponent<Image>();
            dropImage.sprite = null;
            dropImage.color = new Color(1f, 1f, 1f, 0f);
            dropImage.raycastTarget = true;

            // 3. 제목 "장착" / "보관함" (36px Bold 흰색, 가운데 정렬, 300x48, (-342,370) / (342,370))
            TMP_Text equipTitle = EnsureTitleText(panelTransform, "EquipTitle", boldFont, EquipTitlePos,
                "ui.skill.equipped", "장착", "Equipped");
            TMP_Text storageTitle = EnsureTitleText(panelTransform, "StorageTitle", boldFont, StorageTitlePos,
                "ui.skill.storage", "보관함", "Storage");

            // 4. 장착 칸 Q / E / R (기존 slotIndex↔키 대응 유지, 위치만 이동)
            for (int i = 0; i < refs.equipSlots.Length; i++)
            {
                SkillSlotUI slot = refs.equipSlots[i];
                if (slot == null) continue;
                string key = equipKeyMap.TryGetValue(i, out string k) ? k : "Q";
                Vector2 pos = GetEquipSlotPositionForKey(key, i);

                RectTransform slotRect = (RectTransform)slot.transform;
                slotRect.SetParent(panelTransform, false);
                slotRect.anchorMin = slotRect.anchorMax = slotRect.pivot = new Vector2(0.5f, 0.5f);
                slotRect.anchoredPosition = pos;
                slotRect.localScale = Vector3.one;
                slot.gameObject.SetActive(true);

                ConfigureEquipSlotObject(slot.gameObject, sprites["Skill_Equip_On.png"], sprites["Skill_Equip.png"],
                    sprites["Skill_Key.png"], boldFont, key);
                RecordAllPrefabModifications(slot.gameObject);
            }

            // 5. 보관함 격자 (4x4, cell 120, spacing 18, padding 0, 534x534 at (342, 18))
            contentRect.anchorMin = contentRect.anchorMax = contentRect.pivot = new Vector2(0.5f, 0.5f);
            contentRect.anchoredPosition = StorageGridPos;
            contentRect.sizeDelta = StorageGridSize;
            contentRect.localScale = Vector3.one;
            contentRect.gameObject.SetActive(true);

            ContentSizeFitter fitter = contentRect.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;

            GridLayoutGroup grid = contentRect.GetComponent<GridLayoutGroup>() ?? contentRect.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = Vector2.one * SkillUIController.StorageSlotSize;
            grid.spacing = Vector2.one * SkillUIController.StorageSlotSpacing;
            grid.padding = new RectOffset(0, 0, 0, 0);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = SkillUIController.StorageColumns;

            // 6. 이전 / 다음 / 쪽 번호 / 정렬 버튼
            ConfigureBookButton(refs.SkillPreviousPageButton, panelTransform, "PreviousPageButton",
                PrevButtonPos, SmallButtonSize, sprites["Skill_PagePrev.png"], sprites["Skill_PagePrev_Hover.png"], false);
            ConfigureBookButton(refs.SkillNextPageButton, panelTransform, "NextPageButton",
                NextButtonPos, SmallButtonSize, sprites["Skill_PageNext.png"], sprites["Skill_PageNext_Hover.png"], false);
            ConfigureBookButton(refs.SkillStorageSortButton, panelTransform, "SortButton",
                SortButtonPos, SmallButtonSize, sprites["Skill_Sort.png"], sprites["Skill_Sort_Hover.png"], false);

            if (refs.SkillPageText != null)
            {
                RectTransform pageRect = refs.SkillPageText.rectTransform;
                pageRect.SetParent(panelTransform, false);
                pageRect.name = "PageText";
                pageRect.anchorMin = pageRect.anchorMax = pageRect.pivot = new Vector2(0.5f, 0.5f);
                pageRect.anchoredPosition = PageTextPos;
                pageRect.sizeDelta = PageTextSize;
                pageRect.localScale = Vector3.one;
                refs.SkillPageText.font = boldFont;
                refs.SkillPageText.fontSize = 36f;
                refs.SkillPageText.fontStyle = FontStyles.Normal;
                refs.SkillPageText.color = PageTextColor;
                refs.SkillPageText.alignment = TextAlignmentOptions.Center;
                refs.SkillPageText.enableWordWrapping = false;
                refs.SkillPageText.overflowMode = TextOverflowModes.Overflow;
                refs.SkillPageText.raycastTarget = false;
                refs.SkillPageText.text = "1 / 1";
                refs.SkillPageText.gameObject.SetActive(true);
            }

            // 7. SkillPanel 안의 불필요한 구버전 컨테이너/장식 비활성화 (스킬창 밖은 절대 건드리지 않음)
            var keepSet = new HashSet<Transform>
            {
                dropRect,
                equipTitle.transform,
                storageTitle.transform,
                contentRect,
            };
            foreach (SkillSlotUI slot in refs.equipSlots)
            {
                if (slot != null) keepSet.Add(slot.transform);
            }
            if (refs.SkillPreviousPageButton != null) keepSet.Add(refs.SkillPreviousPageButton.transform);
            if (refs.SkillNextPageButton != null) keepSet.Add(refs.SkillNextPageButton.transform);
            if (refs.SkillPageText != null) keepSet.Add(refs.SkillPageText.transform);
            if (refs.SkillStorageSortButton != null) keepSet.Add(refs.SkillStorageSortButton.transform);

            for (int i = 0; i < panelTransform.childCount; i++)
            {
                Transform child = panelTransform.GetChild(i);
                if (!keepSet.Contains(child))
                {
                    child.gameObject.SetActive(false);
                }
            }

            // Sibling 순서 보장: StorageDropArea가 맨 뒤(인덱스 0)여서 칸·버튼 입력을 막지 않음
            dropRect.SetSiblingIndex(0);
            equipTitle.transform.SetAsLastSibling();
            storageTitle.transform.SetAsLastSibling();
            foreach (SkillSlotUI slot in refs.equipSlots)
            {
                if (slot != null) slot.transform.SetAsLastSibling();
            }
            contentRect.SetAsLastSibling();
            if (refs.SkillPreviousPageButton != null) refs.SkillPreviousPageButton.transform.SetAsLastSibling();
            if (refs.SkillNextPageButton != null) refs.SkillNextPageButton.transform.SetAsLastSibling();
            if (refs.SkillPageText != null) refs.SkillPageText.transform.SetAsLastSibling();
            if (refs.SkillStorageSortButton != null) refs.SkillStorageSortButton.transform.SetAsLastSibling();

            // 8. SkillTooltip 씬 인스턴스 동기화
            Canvas rootCanvas = panelTransform.GetComponentInParent<Canvas>().rootCanvas;
            GameObject tooltipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TooltipPrefabPath);
            if (tooltipPrefab != null && rootCanvas != null)
            {
                SkillTooltip existingTooltip = refs.SkillTooltip;
                if (existingTooltip != null)
                {
                    Object.DestroyImmediate(existingTooltip.gameObject);
                }
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(tooltipPrefab, rootCanvas.transform);
                instance.name = "SkillTooltip";
                instance.transform.SetAsLastSibling();
                Canvas ttCanvas = instance.GetComponent<Canvas>();
                ttCanvas.overrideSorting = true;
                ttCanvas.sortingLayerID = rootCanvas.sortingLayerID;
                ttCanvas.sortingOrder = 920;
                CanvasGroup ttGroup = instance.GetComponent<CanvasGroup>();
                ttGroup.alpha = 0f;
                ttGroup.interactable = false;
                ttGroup.blocksRaycasts = false;

                var refsSo = new SerializedObject(refs);
                refsSo.FindProperty("skillTooltip").objectReferenceValue = instance.GetComponent<SkillTooltip>();
                refsSo.ApplyModifiedPropertiesWithoutUndo();
                RecordAllPrefabModifications(instance);
            }

            EditorUtility.SetDirty(refs);
        }

        private static void RecordAllPrefabModifications(GameObject root)
        {
            if (root == null) return;
            foreach (Component comp in root.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) continue;
                PrefabUtility.RecordPrefabInstancePropertyModifications(comp);
                EditorUtility.SetDirty(comp);
            }
        }

        private static TMP_Text EnsureTitleText(
            Transform parent,
            string name,
            TMP_FontAsset boldFont,
            Vector2 pos,
            string locKey,
            string kr,
            string en)
        {
            Transform existing = parent.Find(name);
            GameObject go;
            if (existing != null && existing.GetComponent<TMP_Text>() != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                go.layer = parent.gameObject.layer;
                go.transform.SetParent(parent, false);
            }

            go.SetActive(true);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = TitleSize;
            rect.localScale = Vector3.one;

            TMP_Text text = go.GetComponent<TMP_Text>();
            text.font = boldFont;
            text.fontSize = 36f;
            text.fontStyle = FontStyles.Normal;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.text = kr;

            LocalizedTMPText localized = go.GetComponent<LocalizedTMPText>() ?? go.AddComponent<LocalizedTMPText>();
            localized.Configure(LocalizationTables.UI, locKey, kr, en);
            return text;
        }

        private static void ConfigureBookButton(
            Button button,
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            Sprite normalSprite,
            Sprite hoverSprite,
            bool initialInteractable)
        {
            if (button == null) throw new InvalidOperationException("필수 버튼 참조 누락: " + name);

            RectTransform rect = (RectTransform)button.transform;
            rect.SetParent(parent, false);
            rect.name = name;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            button.gameObject.SetActive(true);

            PixelPerfectButtonImage ppBtn = button.GetComponent<PixelPerfectButtonImage>();
            if (ppBtn != null) ppBtn.enabled = false;
            PixelPerfectSlotFrame ppFrame = button.GetComponent<PixelPerfectSlotFrame>();
            if (ppFrame != null) ppFrame.enabled = false;

            Image img = button.GetComponent<Image>() ?? button.gameObject.AddComponent<Image>();
            img.sprite = normalSprite;
            img.color = new Color(1f, 1f, 1f, initialInteractable ? 1f : DisabledAlpha);
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.raycastTarget = true;
            img.raycastPadding = Vector4.zero;

            button.targetGraphic = img;
            button.transition = Selectable.Transition.SpriteSwap;
            button.interactable = initialInteractable;
            SpriteState state = button.spriteState;
            state.highlightedSprite = hoverSprite;
            state.pressedSprite = hoverSprite;
            state.selectedSprite = normalSprite;
            state.disabledSprite = normalSprite;
            button.spriteState = state;

            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;

            // 기존 버튼 안의 글자(<, >, 정렬 등) 숨김
            for (int i = 0; i < button.transform.childCount; i++)
            {
                Transform child = button.transform.GetChild(i);
                if (child.GetComponent<TMP_Text>() != null || child.GetComponent<Text>() != null)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private static Vector2 GetEquipSlotPositionForKey(string key, int fallbackIndex)
        {
            string normalized = (key ?? string.Empty).Trim().ToUpperInvariant();
            if (normalized == "Q") return EquipSlotQPos;
            if (normalized == "E") return EquipSlotEPos;
            if (normalized == "R") return EquipSlotRPos;
            return fallbackIndex == 0 ? EquipSlotQPos : fallbackIndex == 1 ? EquipSlotEPos : EquipSlotRPos;
        }

        private static Dictionary<int, string> CaptureEquipKeyMap(GameSceneUIRefs refs)
        {
            var map = new Dictionary<int, string>();
            for (int i = 0; i < refs.equipSlots.Length; i++)
            {
                SkillSlotUI slot = refs.equipSlots[i];
                if (slot == null) continue;
                TMP_Text label = slot.GetComponentInChildren<TMP_Text>(true);
                string key = label != null ? label.text.Trim() : string.Empty;
                map[i] = key;
            }
            return map;
        }

        private static void RunVerification(
            Dictionary<string, Sprite> sprites,
            string beforeOutsideSnapshot,
            string afterOutsideSnapshot,
            Dictionary<int, string> beforeEquipKeyMap)
        {
            var lines = new List<string>();
            bool allPass = true;

            void Record(bool ok, string label, string detail)
            {
                if (!ok) allPass = false;
                lines.Add($"{(ok ? "PASS" : "FAIL")} [{label}] {detail}");
            }

            // 1. 그림 19개 해시 & 임포트 설정 일치
            bool spritesOk = true;
            var spriteIssues = new List<string>();
            foreach (string fileName in BookSpriteNames)
            {
                string srcPath = Path.Combine(SourceSpritesDir, fileName);
                string dstPath = BookArtRoot + fileName;
                if (!File.Exists(srcPath) || !File.Exists(dstPath))
                {
                    spritesOk = false;
                    spriteIssues.Add(fileName + " 누락");
                    continue;
                }
                if (ComputeSha256(srcPath) != ComputeSha256(dstPath))
                {
                    spritesOk = false;
                    spriteIssues.Add(fileName + " 해시 불일치");
                }
                var importer = AssetImporter.GetAtPath(dstPath) as TextureImporter;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                Vector4 expectedBorder = GetExpectedBorder(fileName);
                bool impOk = importer.textureType == TextureImporterType.Sprite &&
                             importer.spriteImportMode == SpriteImportMode.Single &&
                             Mathf.Approximately(importer.spritePixelsPerUnit, 100f) &&
                             importer.filterMode == FilterMode.Point &&
                             importer.textureCompression == TextureImporterCompression.Uncompressed &&
                             !importer.mipmapEnabled &&
                             importer.wrapMode == TextureWrapMode.Clamp &&
                             importer.alphaIsTransparency &&
                             settings.spriteMeshType == SpriteMeshType.FullRect &&
                             importer.spriteBorder == expectedBorder;
                if (!impOk)
                {
                    spritesOk = false;
                    spriteIssues.Add(fileName + " 임포트 설정 불일치");
                }
            }
            Record(spritesOk, "Sprites19", spritesOk
                ? "19개 PNG 해시 및 임포트 설정(Single, PPU 100, Point, Uncompressed, NoMip, FullRect, Clamp, Alpha, Border) 모두 일치"
                : string.Join("; ", spriteIssues));

            // 2. 디스크에 저장된 씬을 임시 사본으로 다시 읽어 크기·위치·그림·글꼴·자식 오버라이드 검증
            const string tempScenePath = "Assets/Scenes/__SkillBookVerifyTemp.unity";
            Scene openScene = SceneManager.GetSceneByPath(ScenePath);
            int beforeOpenRootCount = openScene.IsValid() && openScene.isLoaded ? CountRootObjects(openScene) : -1;
            Scene diskScene = default;
            try
            {
                File.Copy(ScenePath, tempScenePath, true);
                AssetDatabase.ImportAsset(tempScenePath, ImportAssetOptions.ForceSynchronousImport);
                diskScene = EditorSceneManager.OpenScene(tempScenePath, OpenSceneMode.Additive);

                GameSceneUIRefs diskRefs = FindSkillUIRefs(diskScene);
                VerifySceneLayout(diskRefs, sprites, beforeEquipKeyMap, Record);

                using (new EditorSceneCleanupScope())
                {
                    VerifyAllTooltips(Record);
                    VerifySkillSlotAndPaginationAndSave(diskRefs, sprites, Record);
                }
            }
            finally
            {
                if (diskScene.IsValid() && diskScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(diskScene, true);
                }
                AssetDatabase.DeleteAsset(tempScenePath);
                if (File.Exists(tempScenePath)) File.Delete(tempScenePath);
                if (File.Exists(tempScenePath + ".meta")) File.Delete(tempScenePath + ".meta");

                if (beforeOpenRootCount >= 0)
                {
                    int afterOpenRootCount = CountRootObjects(openScene);
                    bool noTempObjects = afterOpenRootCount == beforeOpenRootCount && !File.Exists(tempScenePath);
                    Record(noTempObjects, "NoTempObjects", $"검증 전후 열린 씬 루트 오브젝트 수={beforeOpenRootCount}->{afterOpenRootCount}, 임시씬 삭제={!File.Exists(tempScenePath)}");
                }
                else
                {
                    Record(!File.Exists(tempScenePath), "NoTempObjects", $"임시씬 삭제={!File.Exists(tempScenePath)}");
                }
            }

            // 7. 스킬창 밖 변경 0
            if (beforeOutsideSnapshot != null && afterOutsideSnapshot != null)
            {
                bool outsideUnchanged = string.Equals(beforeOutsideSnapshot, afterOutsideSnapshot, StringComparison.Ordinal);
                Record(outsideUnchanged, "OutsideSkillPanelUnchanged",
                    outsideUnchanged ? "스킬창 밖 오브젝트 변경 0" : "스킬창 밖 오브젝트 스냅샷 불일치");
            }
            else
            {
                Record(true, "OutsideSkillPanelUnchanged", "VerifyOnly 실행(씬 수정 없음)");
            }

            lines.Insert(0, allPass ? "RESULT: PASS" : "RESULT: FAIL");
            File.WriteAllLines(Output + "/verification.txt", lines);
        }

        private static void VerifySceneLayout(
            GameSceneUIRefs refs,
            Dictionary<string, Sprite> sprites,
            Dictionary<int, string> beforeEquipKeyMap,
            Action<bool, string, string> record)
        {
            var issues = new List<string>();
            void CheckRect(string name, RectTransform rect, Vector2 expectedPos, Vector2 expectedSize)
            {
                if (rect == null) { issues.Add($"{name} null"); return; }
                if (Vector2.Distance(rect.anchoredPosition, expectedPos) > 1.01f)
                    issues.Add($"{name} pos={rect.anchoredPosition} != {expectedPos}");
                if (Vector2.Distance(rect.sizeDelta, expectedSize) > 1.01f)
                    issues.Add($"{name} size={rect.sizeDelta} != {expectedSize}");
            }

            RectTransform panel = (RectTransform)refs.SkillMainPanel.transform;
            CheckRect("SkillPanel", panel, Vector2.zero, BookPanelSize);
            if (panel.GetComponent<Image>().sprite != sprites["Skill_Book.png"])
                issues.Add("SkillPanel sprite != Skill_Book");

            TMP_Text equipTitle = panel.Find("EquipTitle")?.GetComponent<TMP_Text>();
            TMP_Text storageTitle = panel.Find("StorageTitle")?.GetComponent<TMP_Text>();
            CheckRect("EquipTitle", equipTitle?.rectTransform, EquipTitlePos, TitleSize);
            CheckRect("StorageTitle", storageTitle?.rectTransform, StorageTitlePos, TitleSize);
            if (equipTitle == null || !Mathf.Approximately(equipTitle.fontSize, 36f) || equipTitle.GetComponent<LocalizedTMPText>() == null)
                issues.Add("EquipTitle 폰트/번역 누락");
            if (storageTitle == null || !Mathf.Approximately(storageTitle.fontSize, 36f) || storageTitle.GetComponent<LocalizedTMPText>() == null)
                issues.Add("StorageTitle 폰트/번역 누락");

            CheckRect("StorageDropArea", (RectTransform)refs.storageDropArea?.transform, StorageDropAreaPos, StorageDropAreaSize);
            if (refs.storageDropArea.transform.GetSiblingIndex() != 0)
                issues.Add("StorageDropArea siblingIndex != 0");

            CheckRect("StorageContent", (RectTransform)refs.storageContent, StorageGridPos, StorageGridSize);
            GridLayoutGroup grid = refs.storageContent.GetComponent<GridLayoutGroup>();
            if (grid == null || grid.cellSize != Vector2.one * 120f || grid.spacing != Vector2.one * 18f ||
                grid.padding.left != 0 || grid.padding.right != 0 || grid.padding.top != 0 || grid.padding.bottom != 0 ||
                grid.constraintCount != 4)
                issues.Add("StorageContent GridLayoutGroup 불일치");

            CheckRect("PrevButton", (RectTransform)refs.SkillPreviousPageButton.transform, PrevButtonPos, SmallButtonSize);
            CheckRect("NextButton", (RectTransform)refs.SkillNextPageButton.transform, NextButtonPos, SmallButtonSize);
            CheckRect("PageText", refs.SkillPageText.rectTransform, PageTextPos, PageTextSize);
            CheckRect("SortButton", (RectTransform)refs.SkillStorageSortButton.transform, SortButtonPos, SmallButtonSize);
            if (!Mathf.Approximately(refs.SkillPageText.fontSize, 36f))
                issues.Add("PageText fontSize != 36");

            // 장착칸 + 단축키/인덱스/자식 컴포넌트 검증 (디스크 재로드 기준)
            TMP_FontAsset boldFont = LoadRequiredAsset<TMP_FontAsset>(BoldFontPath);
            TMP_FontAsset regularFont = LoadRequiredAsset<TMP_FontAsset>(RegularFontPath);
            var keySummary = new List<string>();
            bool keyMapOk = true;
            for (int i = 0; i < refs.equipSlots.Length; i++)
            {
                SkillSlotUI slot = refs.equipSlots[i];
                TMP_Text keyText = slot.GetComponentInChildren<TMP_Text>(true);
                string key = keyText != null ? keyText.text.Trim() : "";
                Vector2 expectedPos = GetEquipSlotPositionForKey(key, i);
                CheckRect($"EquipSlot[{i}]({key})", (RectTransform)slot.transform, expectedPos, EquipSlotSize);

                Image slotImg = slot.GetComponent<Image>();
                if (slotImg == null || slotImg.sprite != sprites["Skill_Equip.png"] || slotImg.type != Image.Type.Simple)
                    issues.Add($"EquipSlot[{i}] 배경 Image 불일치");
                PixelPerfectSlotFrame slotFrame = slot.GetComponent<PixelPerfectSlotFrame>();
                if (slotFrame != null && slotFrame.enabled)
                    issues.Add($"EquipSlot[{i}] PixelPerfectSlotFrame 활성화됨");
                var slotSo = new SerializedObject(slot);
                if (slotSo.FindProperty("filledSprite").objectReferenceValue != sprites["Skill_Equip_On.png"] ||
                    slotSo.FindProperty("emptySprite").objectReferenceValue != sprites["Skill_Equip.png"])
                    issues.Add($"EquipSlot[{i}] filled/empty 스프라이트 참조 누락");

                Transform iconT = slot.transform.Find("Icon");
                CheckRect($"EquipIcon[{i}]({key})", iconT as RectTransform, Vector2.zero, Vector2.one * 96f);

                Transform badge = slot.transform.Find("KeyBadge");
                CheckRect($"KeyBadge[{i}]({key})", badge as RectTransform, KeyBadgeOffset, KeyBadgeSize);
                if (badge == null || badge.GetComponent<Image>().sprite != sprites["Skill_Key.png"])
                    issues.Add($"KeyBadge[{i}] 스프라이트 불일치");

                if (keyText == null)
                {
                    issues.Add($"KeyText[{i}] 누락");
                }
                else
                {
                    CheckRect($"KeyText[{i}]({key})", keyText.rectTransform, KeyBadgeOffset, KeyBadgeSize);
                    var keySo = new SerializedObject(keyText);
                    float fontSizeBase = keySo.FindProperty("m_fontSizeBase").floatValue;
                    if (!Mathf.Approximately(keyText.fontSize, 36f) || !Mathf.Approximately(fontSizeBase, 36f))
                        issues.Add($"KeyText[{i}] fontSize={keyText.fontSize}/base={fontSizeBase} != 36");
                    if (keyText.font != boldFont || keyText.fontStyle != FontStyles.Normal)
                        issues.Add($"KeyText[{i}] font/style 불일치");
                }
                if (beforeEquipKeyMap != null && beforeEquipKeyMap.TryGetValue(i, out string prevKey) && prevKey != key)
                    keyMapOk = false;
                keySummary.Add($"[{i}]slotIndex={slot.slotIndex}->'{key}'@{((RectTransform)slot.transform).anchoredPosition}");
            }

            // SkillTooltip 씬 인스턴스 검증 (디스크 재로드 기준)
            SkillTooltip sceneTooltip = refs.SkillTooltip;
            if (sceneTooltip == null)
            {
                issues.Add("GameScene SkillTooltip 인스턴스 누락");
            }
            else
            {
                Canvas ttCanvas = sceneTooltip.GetComponent<Canvas>();
                CanvasGroup ttGroup = sceneTooltip.GetComponent<CanvasGroup>();
                Image ttBg = sceneTooltip.GetComponent<Image>();
                if (ttCanvas == null || !ttCanvas.overrideSorting || ttCanvas.sortingOrder != 920)
                    issues.Add("SkillTooltip Canvas sorting 불일치");
                if (ttGroup == null || !Mathf.Approximately(ttGroup.alpha, 0f) || ttGroup.blocksRaycasts)
                    issues.Add("SkillTooltip CanvasGroup 불일치");
                if (ttBg == null || ttBg.sprite != sprites["Skill_Tooltip.png"] || ttBg.type != Image.Type.Sliced ||
                    !Mathf.Approximately(ttBg.pixelsPerUnitMultiplier, 0.25f))
                    issues.Add("SkillTooltip 배경 Sliced/4x 불일치");
                if (sceneTooltip.NameText == null || sceneTooltip.NameText.font != boldFont ||
                    !Mathf.Approximately(sceneTooltip.NameText.fontSize, 36f))
                    issues.Add("SkillTooltip NameText 불일치");
                if (sceneTooltip.DescriptionText == null || sceneTooltip.DescriptionText.font != regularFont ||
                    !Mathf.Approximately(sceneTooltip.DescriptionText.fontSize, 24f))
                    issues.Add("SkillTooltip DescriptionText 불일치");
                if (sceneTooltip.StatRows == null || sceneTooltip.StatRows.Count < SkillTooltip.PrebuiltStatRowCount)
                    issues.Add("SkillTooltip 미리 배치된 StatRows < 7");
            }

            // StorageSlot 프리팹 검증
            GameObject storagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StorageSlotPrefabPath);
            RectTransform spRect = storagePrefab.GetComponent<RectTransform>();
            if (Vector2.Distance(spRect.sizeDelta, Vector2.one * 120f) > 0.5f)
                issues.Add($"SkillStorageSlot size={spRect.sizeDelta} != (120,120)");

            record(issues.Count == 0, "LayoutAndPrefab", issues.Count == 0
                ? "디스크 재로드 씬 기준 SkillPanel·제목·장착칸(자식 포함)·단축키(36px)·보관함·버튼·쪽번호·StorageDropArea·SkillTooltip 모두 일치"
                : string.Join("; ", issues));
            record(keyMapOk, "EquipKeyMapping", string.Join(", ", keySummary));
        }

        private static void VerifyAllTooltips(Action<bool, string, string> record)
        {
            GameObject tooltipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TooltipPrefabPath);
            var canvasGo = new GameObject("TooltipVerifyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            GameObject instance = Object.Instantiate(tooltipPrefab, canvasGo.transform, false);
            SkillTooltip tooltip = instance.GetComponent<SkillTooltip>();

            SkillData[] allSkills = AssetDatabase.FindAssets("t:SkillData", new[] { "Assets/Nytherion/Data/ScriptableObjects/Skill" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(s => s != null)
                .OrderBy(s => s.skillID)
                .ToArray();

            var issues = new List<string>();
            float fireballHeight = -1f;
            float divineSwordHeight = -1f;
            float measuredLineStep = -1f;
            int checkedCount = 0;

            SupportedLanguage[] langs = { SupportedLanguage.Korean, SupportedLanguage.English };
            try
            {
                foreach (SupportedLanguage lang in langs)
                {
                    LocalizationText.SetTemporaryLanguage(lang);
                    foreach (SkillData skill in allSkills)
                    {
                        tooltip.Show(null, skill, 3);
                        Canvas.ForceUpdateCanvases();
                        checkedCount++;

                        float h = tooltip.CurrentHeight;
                        if (h > 1080f)
                            issues.Add($"{lang}/{skill.skillID} height={h} > 1080");

                        // 이름 폭/글꼴 검증 (36 또는 24만 허용)
                        float nameSize = tooltip.NameText.fontSize;
                        if (!Mathf.Approximately(nameSize, 36f) && !Mathf.Approximately(nameSize, 24f))
                            issues.Add($"{lang}/{skill.skillID} nameFontSize={nameSize}");

                        // 수치 줄 겹침/잘림 검사
                        foreach (SkillTooltip.StatRowView row in tooltip.StatRows)
                        {
                            if (row?.root == null || !row.root.activeSelf) continue;
                            if (row.labelText != null && row.valueText != null && row.valueText.gameObject.activeSelf)
                            {
                                bool sameY = Mathf.Abs(row.labelText.rectTransform.anchoredPosition.y -
                                                       row.valueText.rectTransform.anchoredPosition.y) < 1f;
                                if (sameY)
                                {
                                    float lw = row.labelText.GetPreferredValues(row.labelText.text).x;
                                    float vw = row.valueText.GetPreferredValues(row.valueText.text).x;
                                    if (lw + vw > SkillTooltip.StatSpanWidth + 0.5f)
                                        issues.Add($"{lang}/{skill.skillID} stat overlap: '{row.labelText.text}'({lw:F1}) + '{row.valueText.text}'({vw:F1})");
                                }
                            }
                        }

                        // 공식 검증 (한국어 기준 파이어볼 2줄, 신성검 7줄)
                        if (lang == SupportedLanguage.Korean)
                        {
                            int descLines = Mathf.Max(1, tooltip.DescriptionText.textInfo.lineCount);
                            if (measuredLineStep < 0f && descLines >= 2)
                            {
                                measuredLineStep = Mathf.Abs(
                                    tooltip.DescriptionText.textInfo.lineInfo[0].baseline -
                                    tooltip.DescriptionText.textInfo.lineInfo[1].baseline);
                                if (Mathf.Abs(measuredLineStep - SkillTooltip.DescriptionLineStep) > 1.5f)
                                    issues.Add($"설명 줄 간격 불일치: actual={measuredLineStep:F2}, expected=36");
                            }
                            if (skill.skillID == "skill_fire_bolt")
                            {
                                fireballHeight = h;
                                float expected = 4f * (65f + 3f + 11f * 2f + 9f * descLines);
                                if (Mathf.Abs(h - expected) > 1f)
                                    issues.Add($"파이어볼 높이 불일치: actual={h}, expected={expected} (descLines={descLines})");
                            }
                            else if (skill.skillID == "skill_holy_sword")
                            {
                                divineSwordHeight = h;
                                float expected = 4f * (65f + 3f + 11f * 7f + 9f * descLines);
                                if (Mathf.Abs(h - expected) > 1f)
                                    issues.Add($"신성검 높이 불일치: actual={h}, expected={expected} (descLines={descLines})");
                            }
                        }
                    }
                }
            }
            finally
            {
                LocalizationText.NotifyLocaleChanged();
                Object.DestroyImmediate(canvasGo);
            }

            record(issues.Count == 0, "AllTooltipsKR_EN", issues.Count == 0
                ? $"스킬 {allSkills.Length}종 x 2언어({checkedCount}건) 모두 1080px 이내·겹침 없음 (파이어볼={fireballHeight}px, 신성검={divineSwordHeight}px, 줄간격={measuredLineStep:F1}px)"
                : string.Join("; ", issues.Take(10)));
        }

        private static void VerifySkillSlotAndPaginationAndSave(
            GameSceneUIRefs refs,
            Dictionary<string, Sprite> sprites,
            Action<bool, string, string> record)
        {
            var root = new GameObject("SkillBookFunctionalVerify");
            root.SetActive(false);
            try
            {
                SkillUIController ui = Object.Instantiate(
                    AssetDatabase.LoadAssetAtPath<SkillUIController>(ControllerPrefabPath), root.transform);
                SkillDataManager manager = root.AddComponent<SkillDataManager>();
                manager.equippedSkills = new SkillData[3];
                manager.storageSkills = new SkillData[0];

                var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup));
                content.transform.SetParent(root.transform, false);

                SkillSlotUI[] testEquipSlots = new SkillSlotUI[3];
                for (int i = 0; i < 3; i++)
                {
                    GameObject eqGo = Object.Instantiate(refs.equipSlots[i].gameObject, root.transform);
                    testEquipSlots[i] = eqGo.GetComponent<SkillSlotUI>();
                }

                Button prev = Object.Instantiate(refs.SkillPreviousPageButton, root.transform);
                Button next = Object.Instantiate(refs.SkillNextPageButton, root.transform);
                TMP_Text pageLabel = Object.Instantiate(refs.SkillPageText, root.transform);
                Button sortBtn = Object.Instantiate(refs.SkillStorageSortButton, root.transform);

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                Type uiType = typeof(SkillUIController);
                uiType.GetField("storageContent", flags).SetValue(ui, content.transform);
                uiType.GetField("skillDataManager", flags).SetValue(ui, manager);
                uiType.GetField("equipSlots", flags).SetValue(ui, testEquipSlots);
                uiType.GetField("previousPageButton", flags).SetValue(ui, prev);
                uiType.GetField("nextPageButton", flags).SetValue(ui, next);
                uiType.GetField("pageText", flags).SetValue(ui, pageLabel);
                uiType.GetField("storageSortButton", flags).SetValue(ui, sortBtn);

                ui.Initialize();

                SkillData[] realSkills = AssetDatabase.FindAssets("t:SkillData", new[] { "Assets/Nytherion/Data/ScriptableObjects/Skill" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(data => data != null && data.IsRuntimeAvailable)
                    .Take(3)
                    .ToArray();

                // 빈칸 / 채워진 칸 스프라이트 전환 확인
                testEquipSlots[0].Setup(null, manager, null);
                Sprite eqEmpty = testEquipSlots[0].GetComponent<Image>().sprite;
                testEquipSlots[0].Setup(realSkills[0], manager, null);
                Sprite eqFilled = testEquipSlots[0].GetComponent<Image>().sprite;
                if (eqEmpty != sprites["Skill_Equip.png"] || eqFilled != sprites["Skill_Equip_On.png"])
                    throw new InvalidOperationException("장착 칸 빈칸/채워진 칸 스프라이트 전환 실패");

                // 장착·해제·교환 (SwapSkills)
                manager.equippedSkills = new SkillData[] { realSkills[0], null, null };
                manager.storageSkills = new SkillData[] { realSkills[1] };
                ui.SyncUIFromData();
                SkillSlotUI[] storageSlots = (SkillSlotUI[])uiType.GetField("storageSlots", flags).GetValue(ui);
                if (storageSlots[0].GetComponent<Image>().sprite != sprites["Skill_Slot.png"] ||
                    storageSlots[1].GetComponent<Image>().sprite != sprites["Skill_Slot_Empty.png"])
                    throw new InvalidOperationException("보관함 칸 빈칸/채워진 칸 스프라이트 전환 실패");

                MethodInfo swapMethod = uiType.GetMethod("SwapSkills", flags);
                swapMethod.Invoke(ui, new object[] { testEquipSlots[0], storageSlots[0] });
                if (manager.equippedSkills[0] != realSkills[1] || manager.storageSkills[0] != realSkills[0])
                    throw new InvalidOperationException("스킬 교환 실패");
                swapMethod.Invoke(ui, new object[] { testEquipSlots[0], storageSlots[1] });
                if (manager.equippedSkills[0] != null)
                    throw new InvalidOperationException("스킬 해제 실패");
                swapMethod.Invoke(ui, new object[] { storageSlots[0], testEquipSlots[0] });
                if (manager.equippedSkills[0] == null)
                    throw new InvalidOperationException("스킬 장착 실패");

                // 쪽 넘김 (0, 16, 17, 33개) + 항상 표시 + 비활성 알파 0.45
                int pageSize = SkillUIController.StorageSlotsPerPage;
                foreach (int count in new[] { 0, 16, 17, 33 })
                {
                    manager.storageSkills = Enumerable.Repeat(realSkills[0], count).ToArray();
                    ui.SyncUIFromData();
                    int pages = Mathf.Max(1, Mathf.CeilToInt(count / (float)pageSize));
                    ui.ChangeStoragePage(-100);
                    if (!prev.gameObject.activeSelf || !next.gameObject.activeSelf || !pageLabel.gameObject.activeSelf)
                        throw new InvalidOperationException($"1쪽에서도 버튼/쪽번호가 숨겨짐: count={count}");
                    if (pageLabel.text != $"1 / {pages}" || prev.interactable || next.interactable != (pages > 1))
                        throw new InvalidOperationException($"첫 페이지 상태 오류: count={count}, text='{pageLabel.text}'");
                    if (Mathf.Abs(prev.targetGraphic.color.a - DisabledAlpha) > 0.02f)
                        throw new InvalidOperationException($"비활성 이전 버튼 알파 오류: {prev.targetGraphic.color.a}");
                    if (pages > 1)
                    {
                        next.onClick.Invoke();
                        if (pageLabel.text != $"2 / {pages}")
                            throw new InvalidOperationException($"다음 페이지 전환 오류: count={count}");
                        prev.onClick.Invoke();
                        if (pageLabel.text != $"1 / {pages}")
                            throw new InvalidOperationException($"이전 페이지 전환 오류: count={count}");
                    }
                }

                // 정렬 + 저장 데이터 왕복
                var db = ScriptableObject.CreateInstance<SkillDatabaseSO>();
                db.allSkills = new List<SkillData>(realSkills);
                try
                {
                    manager.skillDatabase = db;
                    manager.skillStates.Clear();
                    manager.skillStates[realSkills[0].skillID] = new SkillState { level = 1, exp = 0 };
                    manager.skillStates[realSkills[1].skillID] = new SkillState { level = 5, exp = 2 };
                    manager.skillStates[realSkills[2].skillID] = new SkillState { level = 3, exp = 1 };
                    manager.equippedSkills = new SkillData[] { realSkills[0], null, null };
                    manager.storageSkills = new SkillData[] { realSkills[0], realSkills[2], realSkills[1] };
                    ui.SyncUIFromData();
                    sortBtn.onClick.Invoke();
                    if (manager.storageSkills[0] != realSkills[1] || manager.storageSkills[1] != realSkills[2] || manager.storageSkills[2] != realSkills[0])
                        throw new InvalidOperationException("레벨순 정렬 오류");

                    SaveData save = new SaveData();
                    manager.PopulateSaveData(save);
                    SaveData reloaded = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save));
                    manager.LoadFromSaveData(reloaded);
                    if (manager.equippedSkills[0] != realSkills[0] ||
                        manager.storageSkills[0] != realSkills[1] ||
                        manager.skillStates[realSkills[1].skillID].level != 5)
                        throw new InvalidOperationException("저장 데이터 왕복 복원 오류");
                }
                finally
                {
                    Object.DestroyImmediate(db);
                }

                record(true, "FunctionalBehavior",
                    "빈칸/채워진칸 전환, 장착·해제·교환, 쪽 넘김(0·16·17·33개, 항상 표시, 비활성 알파 0.45), 정렬, 저장 왕복 모두 통과");
            }
            catch (Exception ex)
            {
                record(false, "FunctionalBehavior", ex.Message);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static string BuildOutsideSkillSnapshot(Scene scene, GameSceneUIRefs refs)
        {
            Transform skillPanel = refs.SkillMainPanel.transform;
            Transform skillTooltip = refs.SkillTooltip != null ? refs.SkillTooltip.transform : null;
            var sb = new StringBuilder();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                AppendOutsideSnapshot(root.transform, skillPanel, skillTooltip, sb);
            }
            return sb.ToString();
        }

        private static void AppendOutsideSnapshot(Transform t, Transform skillPanel, Transform skillTooltip, StringBuilder sb)
        {
            if (t == skillPanel || t == skillTooltip) return;
            sb.Append(t.name).Append('|').Append(t.gameObject.activeSelf).Append('|').Append(t.localPosition).Append('\n');
            for (int i = 0; i < t.childCount; i++)
            {
                AppendOutsideSnapshot(t.GetChild(i), skillPanel, skillTooltip, sb);
            }
        }

        private static int CountRootObjects(Scene scene)
        {
            return scene.IsValid() && scene.isLoaded ? scene.rootCount : 0;
        }

        private static GameSceneUIRefs FindSkillUIRefs(Scene scene)
        {
            return scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                .Single(ui => ui.SkillMainPanel != null && ui.storageContent != null);
        }

        private static Image CreateTopLeftImage(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = 5;
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI CreateTopLeftText(
            string name, Transform parent, TMP_FontAsset font, float size, Color color,
            Vector2 pos, Vector2 rectSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = rectSize;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyles.Normal;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        private static TextMeshProUGUI CreateMidlineText(
            string name, Transform parent, TMP_FontAsset font, float size, Color color,
            Vector2 pivot, Vector2 pos, Vector2 rectSize, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = rectSize;
            TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyles.Normal;
            text.color = color;
            text.alignment = align;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static T LoadRequiredAsset<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("필수 에셋 누락: " + path);
            return asset;
        }

        private static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(filePath))
            {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            }
        }

        private static string GetHierarchyPath(Transform t)
        {
            if (t == null) return "null";
            var parts = new List<string>();
            while (t != null)
            {
                parts.Add(t.name);
                t = t.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static void DumpHierarchy(Transform t, StringBuilder sb, string indent)
        {
            sb.AppendLine($"{indent}{t.name} (active={t.gameObject.activeSelf})");
            for (int i = 0; i < t.childCount; i++)
                DumpHierarchy(t.GetChild(i), sb, indent + "  ");
        }
    }
}
