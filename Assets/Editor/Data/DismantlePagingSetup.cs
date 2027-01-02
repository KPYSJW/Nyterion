using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Relics;
using Nytherion.UI.Inventory;
using Nytherion.UI.RelicBoard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>장비·유물 분해 창의 페이지 전환 UI와 새 버튼 스프라이트를 씬에 적용하고 검증한다.</summary>
    public static class DismantlePagingSetup
    {
        private const string OutputDir = "output/dismantle-paging";
        private const string ArtDir = "Assets/Nytherion/Art/UI/Inventory/";
        private const string RewardsPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDismantleRewards.asset";
        private const string RelicDbPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string WeaponTemplatePath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/WhiteWing.asset";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string Test2ScenePath = "Assets/Scenes/test2.unity";

        private static readonly Color ButtonLabelColor = new Color(1f, 0.91f, 0.75f, 1f);
        private static readonly Color DropdownCaptionColor = new Color(0.36f, 0.23f, 0.17f, 1f);
        private static readonly Color InventoryPageTextColor = new Color(0.28f, 0.21f, 0.17f, 1f);
        private static readonly Color RelicLightTextColor = new Color(1f, 0.945f, 0.749f, 1f);
        private static readonly Color RelicArrowColor = new Color(1f, 0.8235f, 0.5059f, 1f);

        private struct ArtSprites
        {
            public Sprite confirmButton;
            public Sprite resetButton;
            public Sprite bulkButton;
            public Sprite dropdownButton;
            public Sprite hammerIcon;
            public Sprite resetIcon;
            public Sprite bulkIcon;
            public Sprite dropdownArrow;
            public Sprite previousPageArrow;
            public Sprite nextPageArrow;
        }

        [MenuItem("Tools/Nytherion/UI/분해 창 페이지화 및 버튼 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("플레이 모드를 종료한 뒤 실행하세요.");

            Directory.CreateDirectory(OutputDir);
            var report = new List<string>();

            ArtSprites sprites = ImportAndVerifySprites();
            report.Add("PASS 새 버튼·아이콘 8종 임포트 설정(Sprite Single, PPU 32, Point, Uncompressed, Mipmap off, AlphaIsTransparency, FullRect, 버튼 border 8)");

            ProcessScene(GameScenePath, sprites, expectInventory: true, report);
            ProcessScene(Test2ScenePath, sprites, expectInventory: false, report);

            Debug.Log("[DismantlePagingSetup] 적용 완료");
        }

        private static ArtSprites ImportAndVerifySprites()
        {
            var sprites = new ArtSprites
            {
                confirmButton = ConfigureSprite(ArtDir + "DismantleConfirmButton.png", true),
                resetButton = ConfigureSprite(ArtDir + "DismantleResetButton.png", true),
                bulkButton = ConfigureSprite(ArtDir + "DismantleBulkButton.png", true),
                dropdownButton = ConfigureSprite(ArtDir + "DismantleDropdownButton.png", true),
                hammerIcon = ConfigureSprite(ArtDir + "DismantleHammerIcon.png", false),
                resetIcon = ConfigureSprite(ArtDir + "DismantleResetIcon.png", false),
                bulkIcon = ConfigureSprite(ArtDir + "DismantleBulkIcon.png", false),
                dropdownArrow = ConfigureSprite(ArtDir + "DismantleDropdownArrow.png", false),
                previousPageArrow = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "PreviousPageArrow.png"),
                nextPageArrow = AssetDatabase.LoadAssetAtPath<Sprite>(ArtDir + "NextPageArrow.png")
            };
            Require(sprites.previousPageArrow != null && sprites.nextPageArrow != null, "기존 페이지 화살표 스프라이트 누락");
            return sprites;
        }

        private static Sprite ConfigureSprite(string path, bool isButtonBackground)
        {
            Require(File.Exists(path), "이미지 파일 누락: " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer != null, "TextureImporter 누락: " + path);

            Vector4 targetBorder = isButtonBackground ? Vector4.one * 8f : Vector4.zero;
            bool needReimport =
                importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, 32f) ||
                importer.filterMode != FilterMode.Point ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.mipmapEnabled ||
                !importer.alphaIsTransparency ||
                importer.spriteBorder != targetBorder;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect) needReimport = true;

            if (needReimport)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.ReadTextureSettings(settings);
                settings.spriteMode = (int)SpriteImportMode.Single;
                settings.spritePixelsPerUnit = 32f;
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteBorder = targetBorder;
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spritePivot = new Vector2(0.5f, 0.5f);
                settings.filterMode = FilterMode.Point;
                settings.mipmapEnabled = false;
                settings.alphaIsTransparency = true;
                importer.SetTextureSettings(settings);
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            // 임포트 결과 검증
            importer.ReadTextureSettings(settings);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Require(sprite != null, "스프라이트 로드 실패: " + path);
            Require(importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Single &&
                Mathf.Approximately(sprite.pixelsPerUnit, 32f) &&
                importer.filterMode == FilterMode.Point &&
                importer.textureCompression == TextureImporterCompression.Uncompressed &&
                !importer.mipmapEnabled &&
                importer.alphaIsTransparency &&
                settings.spriteMeshType == SpriteMeshType.FullRect &&
                sprite.border == targetBorder,
                "스프라이트 임포트 설정 검증 실패: " + path);
            return sprite;
        }

        private static void ProcessScene(string scenePath, ArtSprites sprites, bool expectInventory, List<string> report)
        {
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool alreadyLoaded = scene.IsValid() && scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

            try
            {
                // 이미 열려 있는 씬의 미저장 변경도 백업 복사본에 보존한다.
                string backupPath = OutputDir + "/" + scene.name + "-before.unity";
                if (!File.Exists(backupPath))
                    Require(EditorSceneManager.SaveScene(scene, backupPath, true), "씬 백업 실패: " + backupPath);

                if (expectInventory)
                {
                    GameSceneUIRefs refs = scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                        .FirstOrDefault(item => item.DismantlePanel != null);
                    Require(refs != null && refs.DismantlePanel != null, scenePath + " InventoryDismantlePanel 누락");

                    if (refs.InventoryWindowController != null)
                    {
                        report.Add("SKIP " + scenePath + " InventoryDismantlePanel: 확정 인벤토리 본 화면 디자인 사용 중");
                    }
                    else
                    {
                        ApplyInventoryPanel(refs.DismantlePanel, sprites);
                        report.Add(scenePath + " InventoryDismantlePanel 적용 완료");
                    }
                }

                RelicGridUI[] relicUIs = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<RelicGridUI>(true))
                    .Where(ui => ui.DismantlePanel != null)
                    .ToArray();
                Require(relicUIs.Length > 0, scenePath + " RelicDismantlePanel 누락");

                foreach (RelicGridUI relicUI in relicUIs)
                {
                    if (relicUI.IsWindowMode)
                    {
                        report.Add("SKIP " + scenePath + " RelicDismantlePanel: 확정 유물창 디자인 사용 중");
                        continue;
                    }
                    ApplyRelicPanel(relicUI.DismantlePanel, sprites);
                }
                report.Add(scenePath + " RelicDismantlePanel 적용 완료");

                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "씬 저장 실패: " + scenePath);
            }
            finally
            {
                if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void ApplyInventoryPanel(InventoryDismantlePanel controller, ArtSprites sprites)
        {
            Transform panel = controller.transform;
            float ppuMultiplier = GetSlicedPpuMultiplier(panel);
            TMP_FontAsset font = FindPanelFont(panel);
            Require(font != null, "장비 분해 패널 폰트 누락");

            Button dismantleButton = panel.Find("DismantleButton")?.GetComponent<Button>();
            Button resetButton = panel.Find("ResetButton")?.GetComponent<Button>();
            Button bulkButton = panel.Find("BulkStageButton")?.GetComponent<Button>();
            TMP_Dropdown dropdown = panel.Find("MaxRarityDropdown")?.GetComponent<TMP_Dropdown>();
            Require(dismantleButton != null && resetButton != null && bulkButton != null && dropdown != null,
                "장비 분해 패널 버튼·드롭다운 누락");

            // 하단 버튼 위치·크기는 유지하고 이미지만 교체한다.
            ConfigureActionButton(dismantleButton, sprites.confirmButton, sprites.hammerIcon, ppuMultiplier);
            ConfigureActionButton(resetButton, sprites.resetButton, sprites.resetIcon, ppuMultiplier);

            PlaceTopCenter((RectTransform)bulkButton.transform, new Vector2(-18f, -91f), new Vector2(200f, 40f));
            ConfigureActionButton(bulkButton, sprites.bulkButton, sprites.bulkIcon, ppuMultiplier);

            ConfigureDropdown(dropdown, sprites.dropdownButton, sprites.dropdownArrow, ppuMultiplier,
                new Vector2(-242f, -91f), new Vector2(216f, 40f));

            ConfigureScroll(panel);

            ConfigurePaginationRow(panel, font, new Vector2(240f, -91f), new Vector2(200f, 44f),
                InventoryPageTextColor, Color.white, sprites.previousPageArrow, sprites.nextPageArrow,
                out Button prevButton, out Button nextButton, out TMP_Text pageText);

            var serialized = new SerializedObject(controller);
            serialized.FindProperty("previousPageButton").objectReferenceValue = prevButton;
            serialized.FindProperty("nextPageButton").objectReferenceValue = nextButton;
            serialized.FindProperty("pageText").objectReferenceValue = pageText;
            serialized.FindProperty("slotsPerPage").intValue = 25;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);
        }

        private static void ApplyRelicPanel(RelicDismantlePanel controller, ArtSprites sprites)
        {
            Transform panel = controller.transform;
            float ppuMultiplier = GetSlicedPpuMultiplier(panel);
            TMP_FontAsset font = FindPanelFont(panel);
            Require(font != null, "유물 분해 패널 폰트 누락");

            Button dismantleButton = panel.Find("DismantleButton")?.GetComponent<Button>();
            Button resetButton = panel.Find("ResetButton")?.GetComponent<Button>();
            Button bulkButton = panel.Find("BulkStageButton")?.GetComponent<Button>();
            TMP_Dropdown dropdown = panel.Find("MaxRarityDropdown")?.GetComponent<TMP_Dropdown>();
            Require(dismantleButton != null && resetButton != null && bulkButton != null && dropdown != null,
                "유물 분해 패널 버튼·드롭다운 누락");

            ConfigureActionButton(dismantleButton, sprites.confirmButton, sprites.hammerIcon, ppuMultiplier);
            ConfigureActionButton(resetButton, sprites.resetButton, sprites.resetIcon, ppuMultiplier);

            PlaceTopCenter((RectTransform)bulkButton.transform, new Vector2(11f, -91f), new Vector2(200f, 40f));
            ConfigureActionButton(bulkButton, sprites.bulkButton, sprites.bulkIcon, ppuMultiplier);

            ConfigureDropdown(dropdown, sprites.dropdownButton, sprites.dropdownArrow, ppuMultiplier,
                new Vector2(-207f, -91f), new Vector2(216f, 40f));

            ConfigureScroll(panel);

            // 5x3 그리드(104, 간격 8 -> 552x328)가 Scroll 영역(630x384) 가운데 오도록 정렬한다.
            RectTransform scrollRect = panel.Find("Scroll") as RectTransform;
            RectTransform content = panel.Find("Scroll/Viewport/Content") as RectTransform;
            GridLayoutGroup grid = content != null ? content.GetComponent<GridLayoutGroup>() : null;
            Require(scrollRect != null && grid != null, "유물 분해 Scroll/Grid 누락");

            Canvas.ForceUpdateCanvases();
            float scrollWidth = scrollRect.rect.width;
            if (scrollWidth < 552f)
            {
                RectTransform panelRect = (RectTransform)panel;
                if (panelRect.anchorMin == panelRect.anchorMax && panelRect.sizeDelta.x > 0f)
                    scrollWidth = panelRect.sizeDelta.x + scrollRect.sizeDelta.x;
                else
                    scrollWidth = 630f;
            }
            int horizontalPadding = Mathf.Max(0, Mathf.RoundToInt((scrollWidth - 552f) * 0.5f));
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.cellSize = Vector2.one * 104f;
            grid.spacing = Vector2.one * 8f;
            grid.childAlignment = TextAnchor.UpperLeft;
            grid.padding = new RectOffset(horizontalPadding, horizontalPadding, 28, 28);
            EditorUtility.SetDirty(grid);

            TMP_Text header = panel.Find("Header")?.GetComponent<TMP_Text>();
            if (header != null) { header.color = RelicLightTextColor; EditorUtility.SetDirty(header); }
            TMP_Text expectedGold = panel.Find("ExpectedGold")?.GetComponent<TMP_Text>();
            if (expectedGold != null) { expectedGold.color = RelicLightTextColor; EditorUtility.SetDirty(expectedGold); }

            ConfigurePaginationRow(panel, font, new Vector2(216f, -91f), new Vector2(190f, 44f),
                RelicLightTextColor, RelicArrowColor, sprites.previousPageArrow, sprites.nextPageArrow,
                out Button prevButton, out Button nextButton, out TMP_Text pageText);

            var serialized = new SerializedObject(controller);
            serialized.FindProperty("previousPageButton").objectReferenceValue = prevButton;
            serialized.FindProperty("nextPageButton").objectReferenceValue = nextButton;
            serialized.FindProperty("pageText").objectReferenceValue = pageText;
            serialized.FindProperty("slotsPerPage").intValue = 15;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);
        }

        private static void ConfigureActionButton(Button button, Sprite bgSprite, Sprite iconSprite, float ppuMultiplier)
        {
            Image bg = button.GetComponent<Image>();
            Require(bg != null, button.name + " Image 누락");
            bg.sprite = bgSprite;
            bg.color = Color.white;
            bg.type = Image.Type.Sliced;
            bg.fillCenter = true;
            bg.preserveAspect = false;
            bg.pixelsPerUnitMultiplier = ppuMultiplier;
            button.targetGraphic = bg;
            EditorUtility.SetDirty(bg);
            EditorUtility.SetDirty(button);

            RectTransform iconRect = button.transform.Find("Icon") as RectTransform;
            if (iconRect == null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.layer = button.gameObject.layer;
                iconRect = (RectTransform)iconGo.transform;
                iconRect.SetParent(button.transform, false);
            }
            iconRect.gameObject.layer = button.gameObject.layer;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(28f, 0f);
            iconRect.sizeDelta = new Vector2(24f, 24f);
            iconRect.localScale = Vector3.one;
            iconRect.localRotation = Quaternion.identity;
            iconRect.gameObject.SetActive(true);

            Image iconImage = iconRect.GetComponent<Image>() ?? iconRect.gameObject.AddComponent<Image>();
            iconImage.sprite = iconSprite;
            iconImage.color = Color.white;
            iconImage.type = Image.Type.Simple;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            EditorUtility.SetDirty(iconRect);
            EditorUtility.SetDirty(iconImage);

            Transform labelTransform = button.transform.Find("Label");
            TMP_Text label = labelTransform != null
                ? labelTransform.GetComponent<TMP_Text>()
                : button.GetComponentInChildren<TMP_Text>(true);
            Require(label != null, button.name + " Label 누락");

            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.offsetMin = new Vector2(36f, 0f);
            labelRect.offsetMax = new Vector2(-10f, 0f);

            float maxSize = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
            maxSize = Mathf.Max(14f, maxSize);
            label.alignment = TextAlignmentOptions.Center;
            label.color = ButtonLabelColor;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = maxSize;
            label.fontSize = maxSize;
            label.enableWordWrapping = false;
            label.raycastTarget = false;
            EditorUtility.SetDirty(labelRect);
            EditorUtility.SetDirty(label);
        }

        private static void ConfigureDropdown(TMP_Dropdown dropdown, Sprite bgSprite, Sprite arrowSprite,
            float ppuMultiplier, Vector2 anchoredPos, Vector2 size)
        {
            PlaceTopCenter((RectTransform)dropdown.transform, anchoredPos, size);

            Image bg = dropdown.GetComponent<Image>();
            Require(bg != null, "MaxRarityDropdown Image 누락");
            bg.sprite = bgSprite;
            bg.color = Color.white;
            bg.type = Image.Type.Sliced;
            bg.fillCenter = true;
            bg.preserveAspect = false;
            bg.pixelsPerUnitMultiplier = ppuMultiplier;
            dropdown.targetGraphic = bg;
            EditorUtility.SetDirty(bg);
            EditorUtility.SetDirty(dropdown);

            RectTransform arrowRect = dropdown.transform.Find("Arrow") as RectTransform;
            Require(arrowRect != null, "MaxRarityDropdown/Arrow 누락");
            arrowRect.anchorMin = arrowRect.anchorMax = new Vector2(1f, 0.5f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(-24f, 0f);
            arrowRect.sizeDelta = new Vector2(24f, 24f);
            arrowRect.localScale = Vector3.one;
            arrowRect.localRotation = Quaternion.identity;
            arrowRect.gameObject.SetActive(true);

            Image arrowImage = arrowRect.GetComponent<Image>();
            Require(arrowImage != null, "MaxRarityDropdown/Arrow Image 누락");
            arrowImage.enabled = true;
            arrowImage.sprite = arrowSprite;
            arrowImage.color = Color.white;
            arrowImage.type = Image.Type.Simple;
            arrowImage.preserveAspect = true;
            arrowImage.raycastTarget = false;
            EditorUtility.SetDirty(arrowRect);
            EditorUtility.SetDirty(arrowImage);

            Transform arrowLabel = dropdown.transform.Find("ArrowLabel");
            if (arrowLabel != null)
            {
                arrowLabel.gameObject.SetActive(false);
                EditorUtility.SetDirty(arrowLabel.gameObject);
            }

            TMP_Text caption = dropdown.captionText;
            Require(caption != null, "MaxRarityDropdown captionText 누락");
            caption.color = DropdownCaptionColor;
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform captionRect = caption.rectTransform;
            captionRect.anchorMin = Vector2.zero;
            captionRect.anchorMax = Vector2.one;
            captionRect.pivot = new Vector2(0.5f, 0.5f);
            captionRect.offsetMin = new Vector2(16f, 0f);
            captionRect.offsetMax = new Vector2(-38f, 0f);
            float captionMax = caption.enableAutoSizing ? caption.fontSizeMax : caption.fontSize;
            captionMax = Mathf.Max(14f, captionMax);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 14f;
            caption.fontSizeMax = captionMax;
            caption.fontSize = captionMax;
            caption.enableWordWrapping = false;
            EditorUtility.SetDirty(captionRect);
            EditorUtility.SetDirty(caption);
        }

        private static void ConfigureScroll(Transform panel)
        {
            Transform scrollTransform = panel.Find("Scroll");
            Require(scrollTransform != null, panel.name + "/Scroll 누락");
            ScrollRect scroll = scrollTransform.GetComponent<ScrollRect>();
            Require(scroll != null, panel.name + " ScrollRect 누락");
            scroll.enabled = false;
            EditorUtility.SetDirty(scroll);

            RectTransform content = panel.Find("Scroll/Viewport/Content") as RectTransform;
            Require(content != null, panel.name + " Content 누락");
            content.anchoredPosition = Vector2.zero;
            EditorUtility.SetDirty(content);
        }

        private static void ConfigurePaginationRow(Transform panel, TMP_FontAsset font, Vector2 anchoredPos, Vector2 size,
            Color pageTextColor, Color arrowColor, Sprite prevArrow, Sprite nextArrow,
            out Button prevButton, out Button nextButton, out TMP_Text pageText)
        {
            RectTransform row = panel.Find("DismantlePages") as RectTransform;
            if (row == null)
            {
                var rowGo = new GameObject("DismantlePages", typeof(RectTransform));
                rowGo.layer = panel.gameObject.layer;
                row = (RectTransform)rowGo.transform;
                row.SetParent(panel, false);
            }
            row.gameObject.layer = panel.gameObject.layer;
            PlaceTopCenter(row, anchoredPos, size);
            row.localScale = Vector3.one;
            row.localRotation = Quaternion.identity;
            row.gameObject.SetActive(true);

            prevButton = EnsurePageButton(row, "PreviousPage", -66f, prevArrow, arrowColor);
            pageText = EnsurePageText(row, "PageText", font, pageTextColor, size.y);
            nextButton = EnsurePageButton(row, "NextPage", 66f, nextArrow, arrowColor);

            prevButton.transform.SetSiblingIndex(0);
            pageText.transform.SetSiblingIndex(1);
            nextButton.transform.SetSiblingIndex(2);
            EditorUtility.SetDirty(row);
        }

        private static Button EnsurePageButton(RectTransform parent, string name, float x, Sprite arrowSprite, Color arrowColor)
        {
            RectTransform buttonRect = parent.Find(name) as RectTransform;
            if (buttonRect == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                go.layer = parent.gameObject.layer;
                buttonRect = (RectTransform)go.transform;
                buttonRect.SetParent(parent, false);
            }
            buttonRect.gameObject.layer = parent.gameObject.layer;
            buttonRect.anchorMin = buttonRect.anchorMax = buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(x, 0f);
            buttonRect.sizeDelta = new Vector2(48f, 40f);
            buttonRect.localScale = Vector3.one;
            buttonRect.localRotation = Quaternion.identity;
            buttonRect.gameObject.SetActive(true);

            Image hitImage = buttonRect.GetComponent<Image>() ?? buttonRect.gameObject.AddComponent<Image>();
            hitImage.sprite = null;
            hitImage.color = Color.clear;
            hitImage.raycastTarget = true;

            RectTransform arrowRect = buttonRect.Find("Arrow") as RectTransform;
            if (arrowRect == null)
            {
                var arrowGo = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
                arrowGo.layer = parent.gameObject.layer;
                arrowRect = (RectTransform)arrowGo.transform;
                arrowRect.SetParent(buttonRect, false);
            }
            arrowRect.gameObject.layer = parent.gameObject.layer;
            arrowRect.anchorMin = arrowRect.anchorMax = arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.anchoredPosition = Vector2.zero;
            arrowRect.sizeDelta = new Vector2(48f, 48f);
            arrowRect.localScale = Vector3.one;
            arrowRect.localRotation = Quaternion.identity;
            arrowRect.gameObject.SetActive(true);

            Image arrowImage = arrowRect.GetComponent<Image>() ?? arrowRect.gameObject.AddComponent<Image>();
            arrowImage.sprite = arrowSprite;
            arrowImage.color = arrowColor;
            arrowImage.type = Image.Type.Simple;
            arrowImage.preserveAspect = true;
            arrowImage.raycastTarget = false;

            Button button = buttonRect.GetComponent<Button>() ?? buttonRect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.ColorTint;
            button.colors = ColorBlock.defaultColorBlock;
            button.targetGraphic = arrowImage;
            EditorUtility.SetDirty(hitImage);
            EditorUtility.SetDirty(arrowImage);
            EditorUtility.SetDirty(button);
            return button;
        }

        private static TMP_Text EnsurePageText(RectTransform parent, string name, TMP_FontAsset font, Color color, float height)
        {
            RectTransform textRect = parent.Find(name) as RectTransform;
            if (textRect == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
                go.layer = parent.gameObject.layer;
                textRect = (RectTransform)go.transform;
                textRect.SetParent(parent, false);
            }
            textRect.gameObject.layer = parent.gameObject.layer;
            textRect.anchorMin = textRect.anchorMax = textRect.pivot = new Vector2(0.5f, 0.5f);
            textRect.anchoredPosition = Vector2.zero;
            textRect.sizeDelta = new Vector2(90f, height);
            textRect.localScale = Vector3.one;
            textRect.localRotation = Quaternion.identity;
            textRect.gameObject.SetActive(true);

            TMP_Text label = textRect.GetComponent<TMP_Text>() ?? textRect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 24f;
            label.enableAutoSizing = false;
            label.enableWordWrapping = false;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            label.text = "1/1";
            EditorUtility.SetDirty(label);
            return label;
        }

        private static float GetSlicedPpuMultiplier(Transform target)
        {
            Canvas canvas = target.GetComponentInParent<Canvas>(true);
            Canvas rootCanvas = canvas != null ? canvas.rootCanvas : null;
            CanvasScaler scaler = target.GetComponentInParent<CanvasScaler>(true);
            if (scaler == null && rootCanvas != null) scaler = rootCanvas.GetComponent<CanvasScaler>();
            float referencePpu = scaler != null ? scaler.referencePixelsPerUnit
                : (rootCanvas != null ? rootCanvas.referencePixelsPerUnit : 100f);
            return 0.5f * referencePpu / 32f;
        }

        private static TMP_FontAsset FindPanelFont(Transform panel)
        {
            TMP_Text header = panel.Find("Header")?.GetComponent<TMP_Text>();
            if (header != null && header.font != null) return header.font;
            TMP_Text label = panel.Find("ResetButton/Label")?.GetComponent<TMP_Text>();
            if (label != null && label.font != null) return label.font;
            return panel.GetComponentsInChildren<TMP_Text>(true).Select(t => t.font).FirstOrDefault(f => f != null);
        }

        private static void PlaceTopCenter(RectTransform rect, Vector2 anchoredPos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;
            EditorUtility.SetDirty(rect);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
