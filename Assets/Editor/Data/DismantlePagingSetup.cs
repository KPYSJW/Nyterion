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
    [InitializeOnLoad]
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

        static DismantlePagingSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            string requestPath = OutputDir + "/setup.request";
            if (!File.Exists(requestPath)) return;
            File.Delete(requestPath);
            try { Apply(); }
            catch (Exception error)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(OutputDir + "/result.txt", "FAIL " + error);
                Debug.LogException(error);
            }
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

            File.WriteAllLines(OutputDir + "/result.txt", report);
            Debug.Log("[DismantlePagingSetup] 적용 및 검증 완료");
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
                        // 멱등성 확보를 위해 2회 연속 적용해도 결과가 동일한지 확인한다.
                        ApplyInventoryPanel(refs.DismantlePanel, sprites);
                        ApplyInventoryPanel(refs.DismantlePanel, sprites);
                        VerifyInventoryPanelConfig(refs.DismantlePanel, sprites);
                        VerifyInventoryPagingRuntime(refs);
                        report.Add("PASS " + scenePath + " InventoryDismantlePanel: 배치·스프라이트·Inspector 참조·격리 페이지 런타임(0/25/26/60개, 휠, 추가 이동, 초기화 clamp, 전체 골드/분해) 검증");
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
                    ApplyRelicPanel(relicUI.DismantlePanel, sprites);
                    VerifyRelicPanelConfig(relicUI.DismantlePanel, sprites);
                    VerifyRelicPagingRuntime(relicUI);
                }
                report.Add("PASS " + scenePath + " RelicDismantlePanel: 배치·스프라이트·Inspector 참조·격리 페이지 런타임(0/15/16/35개, 중간 삽입 이동, 제거/초기화 clamp, 휠, 전체 골드/분해) 검증");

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

        private static void VerifyInventoryPanelConfig(InventoryDismantlePanel controller, ArtSprites sprites)
        {
            Transform panel = controller.transform;
            float ppu = GetSlicedPpuMultiplier(panel);
            VerifyCommonPanelConfig(controller, panel, sprites, ppu, 25,
                new Vector2(-242f, -91f), new Vector2(-18f, -91f), new Vector2(240f, -91f), new Vector2(200f, 44f),
                InventoryPageTextColor, Color.white);
        }

        private static void VerifyRelicPanelConfig(RelicDismantlePanel controller, ArtSprites sprites)
        {
            Transform panel = controller.transform;
            float ppu = GetSlicedPpuMultiplier(panel);
            VerifyCommonPanelConfig(controller, panel, sprites, ppu, 15,
                new Vector2(-207f, -91f), new Vector2(11f, -91f), new Vector2(216f, -91f), new Vector2(190f, 44f),
                RelicLightTextColor, RelicArrowColor);

            GridLayoutGroup grid = panel.Find("Scroll/Viewport/Content").GetComponent<GridLayoutGroup>();
            Require(grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount && grid.constraintCount == 5 &&
                grid.cellSize == Vector2.one * 104f && grid.spacing == Vector2.one * 8f &&
                grid.padding.top == 28 && grid.padding.bottom == 28 && grid.padding.left == grid.padding.right,
                panel.name + " 그리드 5열/패딩 검증 실패");
            Require(ColorClose(panel.Find("Header").GetComponent<TMP_Text>().color, RelicLightTextColor) &&
                ColorClose(panel.Find("ExpectedGold").GetComponent<TMP_Text>().color, RelicLightTextColor),
                panel.name + " Header/ExpectedGold 글자 색 검증 실패");
        }

        private static void VerifyCommonPanelConfig(MonoBehaviour controller, Transform panel, ArtSprites sprites,
            float expectedPpu, int expectedSlotsPerPage, Vector2 dropdownPos, Vector2 bulkPos,
            Vector2 pagesPos, Vector2 pagesSize, Color pageTextColor, Color arrowColor)
        {
            var serialized = new SerializedObject(controller);
            Button prev = serialized.FindProperty("previousPageButton").objectReferenceValue as Button;
            Button next = serialized.FindProperty("nextPageButton").objectReferenceValue as Button;
            TMP_Text pageText = serialized.FindProperty("pageText").objectReferenceValue as TMP_Text;
            int slotsPerPage = serialized.FindProperty("slotsPerPage").intValue;
            Require(prev != null && next != null && pageText != null && slotsPerPage == expectedSlotsPerPage,
                panel.name + " 페이지 직렬화 참조/칸 수 검증 실패");

            ScrollRect scroll = panel.Find("Scroll").GetComponent<ScrollRect>();
            RectTransform content = (RectTransform)panel.Find("Scroll/Viewport/Content");
            Require(!scroll.enabled && content.anchoredPosition == Vector2.zero &&
                content.GetComponent<ContentSizeFitter>() != null && content.GetComponent<GridLayoutGroup>() != null,
                panel.name + " ScrollRect 비활성화 및 Content 검증 실패");

            VerifyActionButton(panel.Find("DismantleButton").GetComponent<Button>(), sprites.confirmButton, sprites.hammerIcon, expectedPpu);
            VerifyActionButton(panel.Find("ResetButton").GetComponent<Button>(), sprites.resetButton, sprites.resetIcon, expectedPpu);
            Button bulk = panel.Find("BulkStageButton").GetComponent<Button>();
            VerifyActionButton(bulk, sprites.bulkButton, sprites.bulkIcon, expectedPpu);
            Require(Vector2.Distance(((RectTransform)bulk.transform).anchoredPosition, bulkPos) < 0.01f &&
                ((RectTransform)bulk.transform).sizeDelta == new Vector2(200f, 40f), panel.name + " BulkStageButton 배치 검증 실패");

            TMP_Dropdown dropdown = panel.Find("MaxRarityDropdown").GetComponent<TMP_Dropdown>();
            Image ddBg = dropdown.GetComponent<Image>();
            Image ddArrow = dropdown.transform.Find("Arrow").GetComponent<Image>();
            Transform arrowLabel = dropdown.transform.Find("ArrowLabel");
            Require(Vector2.Distance(((RectTransform)dropdown.transform).anchoredPosition, dropdownPos) < 0.01f &&
                ((RectTransform)dropdown.transform).sizeDelta == new Vector2(216f, 40f) &&
                ddBg.sprite == sprites.dropdownButton && ddBg.color == Color.white &&
                ddBg.type == Image.Type.Sliced && Mathf.Abs(ddBg.pixelsPerUnitMultiplier - expectedPpu) < 0.001f &&
                ddArrow.enabled && ddArrow.sprite == sprites.dropdownArrow &&
                ddArrow.rectTransform.sizeDelta == new Vector2(24f, 24f) &&
                Vector2.Distance(ddArrow.rectTransform.anchoredPosition, new Vector2(-24f, 0f)) < 0.01f &&
                (arrowLabel == null || !arrowLabel.gameObject.activeSelf) &&
                ColorClose(dropdown.captionText.color, DropdownCaptionColor) &&
                dropdown.captionText.rectTransform.offsetMin.x >= 16f,
                panel.name + " MaxRarityDropdown 설정 검증 실패");

            RectTransform pages = (RectTransform)panel.Find("DismantlePages");
            Image prevArrow = prev.transform.Find("Arrow").GetComponent<Image>();
            Image nextArrow = next.transform.Find("Arrow").GetComponent<Image>();
            Require(Vector2.Distance(pages.anchoredPosition, pagesPos) < 0.01f &&
                pages.sizeDelta == pagesSize &&
                ((RectTransform)prev.transform).sizeDelta == new Vector2(48f, 40f) &&
                ((RectTransform)next.transform).sizeDelta == new Vector2(48f, 40f) &&
                Vector2.Distance(((RectTransform)prev.transform).anchoredPosition, new Vector2(-66f, 0f)) < 0.01f &&
                Vector2.Distance(((RectTransform)next.transform).anchoredPosition, new Vector2(66f, 0f)) < 0.01f &&
                prevArrow.sprite == sprites.previousPageArrow && nextArrow.sprite == sprites.nextPageArrow &&
                prevArrow.rectTransform.sizeDelta == new Vector2(48f, 48f) &&
                nextArrow.rectTransform.sizeDelta == new Vector2(48f, 48f) &&
                prev.targetGraphic == prevArrow && next.targetGraphic == nextArrow &&
                ColorClose(prevArrow.color, arrowColor) && ColorClose(nextArrow.color, arrowColor) &&
                Mathf.Approximately(pageText.rectTransform.sizeDelta.x, 90f) &&
                Mathf.Approximately(pageText.fontSize, 24f) &&
                ColorClose(pageText.color, pageTextColor),
                panel.name + " DismantlePages 설정 검증 실패");
        }

        private static void VerifyActionButton(Button button, Sprite bgSprite, Sprite iconSprite, float expectedPpu)
        {
            Image bg = button.GetComponent<Image>();
            Image icon = button.transform.Find("Icon").GetComponent<Image>();
            TMP_Text label = button.transform.Find("Label").GetComponent<TMP_Text>();
            Require(bg.sprite == bgSprite && bg.color == Color.white && bg.type == Image.Type.Sliced &&
                Mathf.Abs(bg.pixelsPerUnitMultiplier - expectedPpu) < 0.001f &&
                icon.sprite == iconSprite && !icon.raycastTarget &&
                icon.rectTransform.sizeDelta == new Vector2(24f, 24f) &&
                icon.rectTransform.anchorMin == new Vector2(0f, 0.5f) &&
                Vector2.Distance(icon.rectTransform.anchoredPosition, new Vector2(28f, 0f)) < 0.01f &&
                Mathf.Approximately(label.rectTransform.offsetMin.x, 36f) &&
                Mathf.Approximately(label.rectTransform.offsetMax.x, -10f) &&
                label.alignment == TextAlignmentOptions.Center &&
                ColorClose(label.color, ButtonLabelColor) &&
                label.enableAutoSizing && Mathf.Approximately(label.fontSizeMin, 14f) && label.fontSizeMax >= 14f,
                button.name + " 버튼 스타일 검증 실패");
        }

        private static void VerifyInventoryPagingRuntime(GameSceneUIRefs source)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = Object.Instantiate(source.InventoryCanvasGroup.gameObject);
            SceneManager.MoveGameObjectToScene(root, preview);
            var assets = new List<WeaponData>();
            try
            {
                root.SetActive(true);
                InventoryDismantlePanel panel = root.GetComponentInChildren<InventoryDismantlePanel>(true);
                Require(panel != null, "복제 InventoryDismantlePanel 누락");
                InventoryDataManager inventory = root.AddComponent<InventoryDataManager>();
                CurrencyDataManager currency = root.AddComponent<CurrencyDataManager>();
                inventory.Initialize();
                currency.Initialize();
                inventory.EnsureSlotCapacity(75);

                WeaponData template = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponTemplatePath);
                Require(template != null, "무기 템플릿 누락");

                // 60개 장비 생성(슬롯 25에는 슬롯 0과 같은 ScriptableObject 참조를 넣어 slotIndex 비교를 검증한다)
                for (int i = 0; i < 60; i++)
                {
                    WeaponData item;
                    if (i == 25)
                    {
                        item = assets[0];
                    }
                    else
                    {
                        item = Object.Instantiate(template);
                        item.instanceId = Guid.NewGuid().ToString();
                        item.ApplyRarityStats((Rarity)(i % 5));
                        assets.Add(item);
                    }
                    Require(inventory.AddItemToSlot(item, 1, i), "임시 장비 배치 실패: " + i);
                }

                panel.Initialize(inventory, currency, null, null, null);
                panel.Initialize(inventory, currency, null, null, null); // 중복 리스너 방지 확인
                panel.Toggle();

                Button prev = GetField<Button>(panel, "previousPageButton");
                Button next = GetField<Button>(panel, "nextPageButton");
                TMP_Text pageText = GetField<TMP_Text>(panel, "pageText");
                Transform slotParent = GetField<Transform>(panel, "slotParent");
                Button dismantleBtn = GetField<Button>(panel, "dismantleButton");
                Button resetBtn = GetField<Button>(panel, "resetButton");
                Button bulkBtn = GetField<Button>(panel, "bulkStageButton");
                TMP_Dropdown dropdown = GetField<TMP_Dropdown>(panel, "maxRarityDropdown");
                TMP_Text expectedGoldText = GetField<TMP_Text>(panel, "expectedGoldText");

                // 0개
                Require(pageText.text == "1/1" && prev.gameObject.activeSelf && next.gameObject.activeSelf &&
                    pageText.gameObject.activeSelf && !prev.interactable && !next.interactable &&
                    slotParent.GetComponentsInChildren<DismantleSlotUI>(false).Length == 0,
                    "장비 분해 0개 상태 검증 실패");

                // 정확히 한 페이지(25개)
                for (int i = 0; i < 25; i++)
                    Require(inventory.StageForDismantle(i, inventory.GetSlot(i).item), "장비 25개 등록 실패");
                Require(pageText.text == "1/1" && !prev.interactable && !next.interactable &&
                    slotParent.GetComponentsInChildren<DismantleSlotUI>(false).Length == 25,
                    "장비 분해 정확히 1페이지(25개) 검증 실패");

                // 한 페이지 + 1(26개, 같은 ScriptableObject 참조라도 slotIndex로 감지해 2페이지로 이동)
                Require(inventory.StageForDismantle(25, inventory.GetSlot(25).item), "26번째 장비 등록 실패");
                Require(pageText.text == "2/2" && prev.interactable && !next.interactable &&
                    slotParent.GetComponentsInChildren<DismantleSlotUI>(false).Length == 1,
                    "장비 분해 1페이지+1 추가 시 2페이지 이동 실패");
                Require(expectedGoldText.text.Contains(inventory.GetDismantleGold(InventoryDataManager.EquipmentRefundRatio).ToString("N0")),
                    "장비 분해 2페이지 표시 중 전체 예상 골드 불일치");

                // 휠 위=이전, 휠 아래=다음 및 경계 클램프
                panel.OnScroll(new PointerEventData(null) { scrollDelta = new Vector2(0f, 1f) });
                Require(pageText.text == "1/2" && !prev.interactable && next.interactable &&
                    slotParent.GetComponentsInChildren<DismantleSlotUI>(false).Length == 25,
                    "장비 분해 휠 이전 페이지 이동 실패");
                panel.OnScroll(new PointerEventData(null) { scrollDelta = new Vector2(0f, 1f) });
                Require(pageText.text == "1/2", "장비 분해 첫 페이지 휠 경계 초과");
                panel.OnScroll(new PointerEventData(null) { scrollDelta = new Vector2(0f, -1f) });
                Require(pageText.text == "2/2", "장비 분해 휠 다음 페이지 이동 실패");

                // 초기화 후 1/1로 clamp
                resetBtn.onClick.Invoke();
                Require(pageText.text == "1/1" && !prev.interactable && !next.interactable &&
                    slotParent.GetComponentsInChildren<DismantleSlotUI>(false).Length == 0,
                    "장비 분해 초기화 후 1페이지 clamp 실패");

                // 3페이지 이상(60개): 먼저 25개 등록 후 일괄 등록 -> 새로 추가된 첫 아이템(25번)의 2페이지로 이동
                for (int i = 0; i < 25; i++)
                    Require(inventory.StageForDismantle(i, inventory.GetSlot(i).item), "선행 25개 등록 실패");
                dropdown.value = (int)Rarity.Legendary;
                bulkBtn.onClick.Invoke();
                Require(inventory.GetDismantleItems().Count == 60 && pageText.text == "2/3" &&
                    prev.interactable && next.interactable,
                    "장비 분해 일괄 등록 시 새로 추가된 첫 아이템 페이지(2/3) 이동 실패");

                // 1~3페이지 순회하며 모든 60개 대기 장비가 정확히 1회씩 표시되는지 검증
                prev.onClick.Invoke();
                Require(pageText.text == "1/3" && !prev.interactable && next.interactable, "장비 1/3 페이지 상태 오류");
                var expectedOrder = inventory.GetDismantleItems().Select(entry => entry.item).ToList();
                var seen = new List<ItemData>();
                int[] expectedCounts = { 25, 25, 10 };
                for (int page = 0; page < 3; page++)
                {
                    Require(pageText.text == $"{page + 1}/3", "장비 페이지 번호 불일치: " + pageText.text);
                    Require(prev.interactable == (page > 0) && next.interactable == (page < 2), "장비 화살표 활성 상태 오류");
                    DismantleSlotUI[] visible = slotParent.GetComponentsInChildren<DismantleSlotUI>(false);
                    Require(visible.Length == expectedCounts[page], $"장비 {page + 1}페이지 슬롯 수 불일치: {visible.Length}");
                    foreach (DismantleSlotUI slot in visible) seen.Add(slot.CurrentItem);
                    if (page < 2) next.onClick.Invoke();
                }
                Require(seen.Count == 60 && seen.SequenceEqual(expectedOrder), "장비 3페이지 순회 시 모든 아이템 1회 표시 검증 실패");

                // 3페이지(10개만 표시) 상태에서 전체 골드 확인 후 전체 분해
                long totalGold = inventory.GetDismantleGold(InventoryDataManager.EquipmentRefundRatio);
                Require(expectedGoldText.text.Contains(totalGold.ToString("N0")), "장비 3페이지에서 전체 예상 골드 불일치");
                int goldBefore = currency.GetGold();
                dismantleBtn.onClick.Invoke();
                Require(currency.GetGold() == goldBefore + totalGold && inventory.GetDismantleItems().Count == 0 &&
                    pageText.text == "1/1" && !prev.interactable && !next.interactable &&
                    slotParent.GetComponentsInChildren<DismantleSlotUI>(false).Length == 0,
                    "장비 3페이지에서 전체 분해/골드 지급/clamp 실패");

                // 닫았다가 다시 열면 1페이지로 시작해야 한다.
                panel.Close();
                for (int i = 0; i < 26; i++)
                {
                    WeaponData item = Object.Instantiate(template);
                    item.instanceId = Guid.NewGuid().ToString();
                    item.ApplyRarityStats(Rarity.Common);
                    assets.Add(item);
                    Require(inventory.AddItemToSlot(item, 1, i), "재오픈 검증 장비 배치 실패");
                    Require(inventory.StageForDismantle(i, item), "재오픈 검증 장비 선행 등록 실패");
                }
                panel.Toggle();
                Require(pageText.text == "1/2" && !prev.interactable && next.interactable, "장비 창 열기 시 1페이지 시작 실패");
                panel.Close();

                // 새 필드가 null이어도 예외가 없어야 한다.
                SetField(panel, "previousPageButton", null);
                SetField(panel, "nextPageButton", null);
                SetField(panel, "pageText", null);
                panel.Initialize(inventory, currency, null, null, null);
                panel.Toggle();
                panel.ChangePage(1);
                panel.Close();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                foreach (WeaponData asset in assets) Object.DestroyImmediate(asset);
            }
        }

        private static void VerifyRelicPagingRuntime(RelicGridUI source)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            RelicDismantleRewards rewards = AssetDatabase.LoadAssetAtPath<RelicDismantleRewards>(RewardsPath);
            RelicDatabaseSO db = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDbPath);
            Require(rewards != null && db != null, "유물 보상/DB 에셋 누락");

            var managerGo = new GameObject("페이지 검증 유물 매니저");
            var currencyGo = new GameObject("페이지 검증 통화");
            var depsGo = new GameObject("페이지 검증 의존성");
            SceneManager.MoveGameObjectToScene(managerGo, preview);
            SceneManager.MoveGameObjectToScene(currencyGo, preview);
            SceneManager.MoveGameObjectToScene(depsGo, preview);

            RelicManager manager = managerGo.AddComponent<RelicManager>();
            CurrencyDataManager currency = currencyGo.AddComponent<CurrencyDataManager>();
            var extraTemplates = new List<RelicData>();
            var createdSourceData = new List<RelicData>();
            GameObject clone = Object.Instantiate(source.rootCanvas.gameObject);
            clone.SetActive(false);
            SceneManager.MoveGameObjectToScene(clone, preview);

            try
            {
                typeof(RelicManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
                SetField(manager, "dismantleRewards", rewards);
                SetField(manager, "relicDatabaseSO", db);
                manager.Initialize();
                manager.AddAllRelicsToStorage();

                RelicData sample = db.allRelics.FirstOrDefault(r => r != null && r.IsRuntimeAvailable);
                Require(sample != null, "유물 샘플 데이터 누락");
                int extraIndex = 0;
                while (manager.GetStorageBlocks().Count() < 36)
                {
                    RelicData extra = Object.Instantiate(sample);
                    extra.relicName = "PagingVerifyRelic_" + extraIndex;
                    extra.rarity = (Rarity)(extraIndex % 5);
                    extraTemplates.Add(extra);
                    manager.AddNewRelicToStorage(extra);
                    extraIndex++;
                }
                createdSourceData.AddRange(manager.GetStorageBlocks().Select(b => b.SourceData).Distinct());

                currency.Initialize();
                RelicGridUI ui = clone.GetComponentInChildren<RelicGridUI>(true);
                RelicDismantlePanel panel = ui.DismantlePanel;
                Require(panel != null, "복제 RelicDismantlePanel 누락");

                var builder = new ContainerBuilder();
                builder.RegisterInstance(manager);
                builder.RegisterInstance(currency);
                builder.RegisterInstance(ui);
                builder.RegisterInstance(depsGo.AddComponent<InputManager>());
                builder.RegisterInstance(depsGo.AddComponent<AudioManager>());
                RelicTooltip tooltip = clone.GetComponentInChildren<RelicTooltip>(true);
                if (tooltip == null)
                {
                    var tooltipGo = new GameObject("검증 유물 툴팁");
                    tooltipGo.transform.SetParent(depsGo.transform);
                    tooltipGo.SetActive(false);
                    tooltip = tooltipGo.AddComponent<RelicTooltip>();
                    SetField(tooltip, "tooltipPanel", tooltipGo);
                }
                builder.RegisterInstance(tooltip);

                using (IObjectResolver resolver = builder.Build())
                {
                    resolver.Inject(ui);
                    var init = ui.Initialize();
                    while (init.MoveNext()) { }
                    init = ui.Initialize();
                    while (init.MoveNext()) { }

                    panel.Toggle();

                    Button prev = GetField<Button>(panel, "previousPageButton");
                    Button next = GetField<Button>(panel, "nextPageButton");
                    TMP_Text pageText = GetField<TMP_Text>(panel, "pageText");
                    Transform slotParent = GetField<Transform>(panel, "slotParent");
                    Button dismantleBtn = GetField<Button>(panel, "dismantleButton");
                    Button resetBtn = GetField<Button>(panel, "resetButton");
                    Button bulkBtn = GetField<Button>(panel, "bulkStageButton");
                    TMP_Dropdown dropdown = GetField<TMP_Dropdown>(panel, "maxRarityDropdown");
                    TMP_Text expectedGoldText = GetField<TMP_Text>(panel, "expectedGoldText");

                    List<RelicBlock> allBlocks = manager.GetStorageBlocks().ToList();
                    Require(allBlocks.Count >= 36, "유물 검증 블록 부족");

                    // 비활성 프리뷰 캔버스 안에서도 현재 페이지에 생성된 슬롯을 정확히 집계한다.
                    RelicBlockDraggable[] GetVisibleSlots() => slotParent
                        .GetComponentsInChildren<RelicBlockDraggable>(true)
                        .Where(s => s.gameObject.activeSelf && s.transform.parent != null && s.transform.parent.gameObject.activeSelf)
                        .ToArray();

                    // 0개
                    Require(pageText.text == "1/1" && prev.gameObject.activeSelf && next.gameObject.activeSelf &&
                        pageText.gameObject.activeSelf && !prev.interactable && !next.interactable &&
                        GetVisibleSlots().Length == 0,
                        "유물 분해 0개 상태 검증 실패");

                    // 정확히 한 페이지(보관함 인덱스 1..15 -> 15개)
                    for (int i = 1; i <= 15; i++) Require(panel.TryStage(allBlocks[i]), "유물 15개 등록 실패");
                    Require(pageText.text == "1/1" && !prev.interactable && !next.interactable &&
                        GetVisibleSlots().Length == 15,
                        "유물 분해 정확히 1페이지(15개) 검증 실패");

                    // 한 페이지 + 1(보관함 인덱스 16 추가 -> 2페이지 이동)
                    Require(panel.TryStage(allBlocks[16]), "유물 16번째 등록 실패");
                    Require(pageText.text == "2/2" && prev.interactable && !next.interactable &&
                        GetVisibleSlots().Length == 1 &&
                        GetVisibleSlots()[0].blockData == allBlocks[16],
                        "유물 분해 1페이지+1 추가 시 2페이지 이동 실패");

                    // 2페이지에서 보관함 맨 앞(인덱스 0) 유물 추가 -> 목록 중간/앞에 들어가므로 1페이지로 이동해야 한다.
                    Require(panel.TryStage(allBlocks[0]), "유물 앞쪽 삽입 등록 실패");
                    Require(pageText.text == "1/2" && !prev.interactable && next.interactable &&
                        GetVisibleSlots().Length == 15 &&
                        GetVisibleSlots()[0].blockData == allBlocks[0],
                        "유물 목록 앞쪽 삽입 시 해당 페이지(1/2) 이동 실패");

                    // 휠 아래=다음으로 2페이지 이동 후 2페이지의 유물 2개를 제거 -> 1/1로 clamp
                    panel.OnScroll(new PointerEventData(null) { scrollDelta = new Vector2(0f, -1f) });
                    Require(pageText.text == "2/2" && GetVisibleSlots().Length == 2,
                        "유물 휠 다음 페이지 이동 실패");
                    panel.ReturnItem(allBlocks[16]);
                    Require(pageText.text == "2/2" && GetVisibleSlots().Length == 1,
                        "유물 1개 제거 후 2페이지 유지 실패");
                    panel.ReturnItem(allBlocks[15]);
                    Require(pageText.text == "1/1" && !prev.interactable && !next.interactable &&
                        GetVisibleSlots().Length == 15,
                        "유물 제거 후 페이지 수 축소 시 1/1 clamp 실패");

                    // 초기화 후 1/1
                    panel.TryStage(allBlocks[15]);
                    Require(pageText.text == "2/2", "초기화 전 2페이지 이동 실패");
                    resetBtn.onClick.Invoke();
                    Require(pageText.text == "1/1" && !prev.interactable && !next.interactable &&
                        GetVisibleSlots().Length == 0,
                        "유물 초기화 후 1/1 clamp 실패");

                    // 창을 열 때는 1페이지로 시작해야 한다.
                    panel.Close();
                    for (int i = 0; i < 16; i++) Require(manager.StageForDismantle(allBlocks[i]), "유물 재오픈 선행 등록 실패");
                    panel.Toggle();
                    Require(pageText.text == "1/2" && !prev.interactable && next.interactable, "유물 창 열기 시 1페이지 시작 실패");
                    resetBtn.onClick.Invoke();

                    // 3페이지 이상: 앞 15개 등록 후 일괄 등록 -> 새로 추가된 첫 유물(인덱스 15)의 2페이지로 이동
                    for (int i = 0; i < 15; i++) Require(panel.TryStage(allBlocks[i]), "유물 선행 15개 등록 실패");
                    dropdown.value = (int)Rarity.Legendary;
                    bulkBtn.onClick.Invoke();
                    int totalStaged = manager.GetDismantleBlocks().Count;
                    int totalPages = Mathf.CeilToInt(totalStaged / 15f);
                    Require(totalStaged >= 36 && totalPages >= 3 && pageText.text == $"2/{totalPages}" &&
                        prev.interactable && next.interactable,
                        "유물 일괄 등록 시 새로 추가된 첫 항목 페이지(2페이지) 이동 실패");

                    // 1페이지부터 마지막 페이지까지 순회하며 모든 대기 유물이 정확히 1회씩 표시되는지 검증
                    prev.onClick.Invoke();
                    List<string> expectedIds = manager.GetDismantleBlocks().Select(b => b.BlockId).ToList();
                    var seenIds = new List<string>();
                    for (int page = 0; page < totalPages; page++)
                    {
                        Require(pageText.text == $"{page + 1}/{totalPages}", "유물 페이지 표시 불일치: " + pageText.text);
                        Require(prev.interactable == (page > 0) && next.interactable == (page + 1 < totalPages),
                            "유물 화살표 활성 상태 오류");
                        RelicBlockDraggable[] visible = GetVisibleSlots();
                        int expectedCount = Mathf.Min(15, totalStaged - page * 15);
                        Require(visible.Length == expectedCount, $"유물 {page + 1}페이지 슬롯 수 불일치: {visible.Length}");
                        foreach (RelicBlockDraggable slot in visible) seenIds.Add(slot.blockData.BlockId);
                        if (page + 1 < totalPages) next.onClick.Invoke();
                    }
                    Require(seenIds.Count == expectedIds.Count && seenIds.SequenceEqual(expectedIds),
                        "유물 전체 페이지 순회 시 모든 유물 1회 표시 검증 실패");

                    // 마지막 페이지 상태에서 전체 골드 및 전체 분해 검증
                    long totalGold = manager.GetDismantleGold();
                    Require(expectedGoldText.text.Contains(totalGold.ToString("N0")), "유물 마지막 페이지 전체 예상 골드 불일치");
                    int goldBefore = currency.GetGold();
                    dismantleBtn.onClick.Invoke();
                    Require(currency.GetGold() == goldBefore + totalGold && manager.GetDismantleBlocks().Count == 0 &&
                        pageText.text == "1/1" && !prev.interactable && !next.interactable &&
                        GetVisibleSlots().Length == 0,
                        "유물 마지막 페이지에서 전체 분해/골드 지급/clamp 실패");

                    // 새 필드가 null이어도 예외가 없어야 한다.
                    SetField(panel, "previousPageButton", null);
                    SetField(panel, "nextPageButton", null);
                    SetField(panel, "pageText", null);
                    panel.ChangePage(1);
                    typeof(RelicDismantlePanel).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(panel, null);
                    panel.Close();
                }
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                foreach (RelicData data in createdSourceData) if (data != null) Object.DestroyImmediate(data);
                foreach (RelicData extra in extraTemplates) if (extra != null) Object.DestroyImmediate(extra);
            }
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

        private static bool ColorClose(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f &&
                Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;
        }

        private static T GetField<T>(object target, string name) =>
            (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
