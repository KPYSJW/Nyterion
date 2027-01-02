using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Inventory;
using Nytherion.UI.Controllers;
using Nytherion.UI.Components;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class InventoryDismantleSetup
    {
        private const string Output = "output/inventory-dismantle";
        private const string SalvageSpritePath = "Assets/Nytherion/Art/UI/Inventory/InventorySalvageButton.png";
        private const string RoundedSpritePath = "Assets/Nytherion/Art/UI/Inventory/DismantleScrollRounded.png";

        [MenuItem("Tools/Nytherion/Inventory/분해·초기화 버튼 이미지 적용")]
        public static void ApplyButtonImages()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("플레이 모드를 종료한 뒤 적용하세요.");
            Directory.CreateDirectory(Output);
            const string path = "Assets/Scenes/GameScene.unity";
            const string spritePath = "Assets/Nytherion/Art/UI/Inventory/DismantleActionButton.png";
            AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceSynchronousImport);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            Require(sprite != null, "분해·초기화 버튼 이미지");
            Scene scene = SceneManager.GetSceneByPath(path);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<GameSceneUIRefs>(true)).First(item => item.DismantlePanel != null);
                if (refs.InventoryWindowController != null)
                {
                    Debug.LogWarning("[InventoryDismantleSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 덮어쓰기를 건너뜁니다.");
                    File.WriteAllText(Output + "/button-images-result.txt", "SKIP 확정 인벤토리 본 화면 디자인 사용 중");
                    return;
                }
                Require(EditorSceneManager.SaveScene(scene, Output + "/GameScene-before-button-images.unity", true),
                    "버튼 변경 전 씬 복사본 저장");
                foreach (string name in new[] { "DismantleButton", "ResetButton" })
                {
                    Image image = refs.DismantlePanel.transform.Find(name).GetComponent<Image>();
                    Require(image != null, name + " 이미지 참조");
                    Undo.RecordObject(image, "분해·초기화 버튼 이미지 적용");
                    image.sprite = sprite;
                    image.color = Color.white;
                    image.type = Image.Type.Sliced;
                    image.preserveAspect = false;
                    image.pixelsPerUnitMultiplier = 1f;
                    EditorUtility.SetDirty(image);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "버튼 이미지 변경 저장");
                Debug.Log("[InventoryDismantleSetup] 분해·초기화 버튼 이미지 적용 완료");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Nytherion/Inventory/분해 슬롯을 보관함 배치에 맞추기")]
        public static void ApplyStorageLayout()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("플레이 모드를 종료한 뒤 적용하세요.");
            Directory.CreateDirectory(Output);
            const string path = "Assets/Scenes/GameScene.unity";
            const string spritePath = "Assets/Nytherion/Art/UI/Inventory/DismantleStorageBackground.png";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<GameSceneUIRefs>(true)).First(item => item.DismantlePanel != null);
                if (refs.InventoryWindowController != null)
                {
                    Debug.LogWarning("[InventoryDismantleSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 덮어쓰기를 건너뜁니다.");
                    File.WriteAllText(Output + "/storage-layout-result.txt", "SKIP 확정 인벤토리 본 화면 디자인 사용 중");
                    return;
                }
                Transform panel = refs.DismantlePanel.transform;
                RectTransform header = (RectTransform)panel.Find("Header");
                RectTransform scroll = (RectTransform)panel.Find("Scroll");
                RectTransform viewport = (RectTransform)scroll.Find("Viewport");
                RectTransform content = (RectTransform)viewport.Find("Content");
                GridLayoutGroup grid = content.GetComponent<GridLayoutGroup>();
                RectTransform template = (RectTransform)panel.Find("DismantleSlotTemplate");
                Image background = scroll.GetComponent<Image>();
                Require(header != null && grid != null && template != null && background != null, "분해 창 참조");
                AssetDatabase.ImportAsset(spritePath, ImportAssetOptions.ForceSynchronousImport);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                Require(sprite != null, "분해 전용 배경 이미지");
                string before = $"제목 Y={header.anchoredPosition.y}, 슬롯={grid.cellSize}, " +
                    $"간격={grid.spacing}, 열={grid.constraintCount}, 배경={background.sprite?.name}";
                string backup = Output + "/GameScene-before-storage-layout.unity";
                Require(EditorSceneManager.SaveScene(scene, backup, true), "현재 열린 씬의 변경 전 복사본 저장");
                Undo.RecordObjects(new Object[] { header, viewport, content, grid, template, background }, "분해 보관함 배치 적용");
                header.anchoredPosition = new Vector2(header.anchoredPosition.x, -42f);
                viewport.anchorMin = viewport.anchorMax = new Vector2(0.5f, 1f);
                viewport.pivot = new Vector2(0.5f, 1f);
                viewport.sizeDelta = Vector2.one * 584f;
                viewport.anchoredPosition = new Vector2(0f, -58f);
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = Vector2.one;
                content.pivot = new Vector2(0.5f, 1f);
                content.anchoredPosition = Vector2.zero;
                content.sizeDelta = Vector2.zero;
                grid.padding = new RectOffset();
                grid.childAlignment = TextAnchor.UpperLeft;
                grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
                grid.startAxis = GridLayoutGroup.Axis.Horizontal;
                grid.cellSize = Vector2.one * 108.8f;
                grid.spacing = Vector2.one * 10f;
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = 5;
                template.sizeDelta = grid.cellSize;
                background.sprite = sprite;
                background.color = Color.white;
                background.type = Image.Type.Simple;
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "분해 창 배치 저장");
                Debug.Log("[InventoryDismantleSetup] 분해 창 보관함 배치 적용 완료 (변경 전: " + before + ")");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Nytherion/Inventory/분해 패널 설정 및 검증")]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            var report = new List<string>();
            foreach (string path in new[] { "Assets/Scenes/GameScene.unity" })
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool loaded = scene.IsValid() && scene.isLoaded;
                if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    GameSceneUIRefs refs = scene.GetRootGameObjects().SelectMany(root =>
                        root.GetComponentsInChildren<GameSceneUIRefs>(true)).First();
                    if (refs.InventoryWindowController != null)
                    {
                        Debug.LogWarning("[InventoryDismantleSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 덮어쓰기를 건너뜁니다.");
                        report.Add("SKIP " + path + " 확정 인벤토리 본 화면 디자인 사용 중");
                        continue;
                    }
                    Build(refs);
                    EditorSceneManager.MarkSceneDirty(scene);
                    Require(EditorSceneManager.SaveScene(scene), path + " 저장 실패");
                    report.Add(path + " 분해 패널/버튼 및 Inspector 참조 적용 완료");
                }
                finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
            }
        }

        [MenuItem("Tools/Nytherion/Inventory/정렬·분해 버튼 크기 맞추기")]
        public static void MatchButtonSizes()
        {
            const string output = "output/inventory-buttons";
            const string path = "Assets/Scenes/GameScene.unity";
            Directory.CreateDirectory(output);
            Scene scene = SceneManager.GetSceneByPath(path);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<GameSceneUIRefs>(true)).Single();
                if (refs.InventoryWindowController != null)
                {
                    Debug.LogWarning("[InventoryDismantleSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 덮어쓰기를 건너뜁니다.");
                    return;
                }
                Button sort = refs.InventorySortButton;
                Button dismantle = refs.InventoryDismantleButton;
                Require(sort != null && dismantle != null, "정렬·분해 버튼 Inspector 참조");
                RectTransform sortRect = (RectTransform)sort.transform;
                RectTransform dismantleRect = (RectTransform)dismantle.transform;
                Image sortImage = sort.GetComponent<Image>();
                Image dismantleImage = dismantle.GetComponent<Image>();
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SalvageSpritePath);
                Require(sortImage.sprite != null && sprite != null && sprite.rect.size == sortImage.sprite.rect.size,
                    "정렬·분해 스프라이트의 원본 크기 일치");
                Require(sortRect.parent == dismantleRect.parent, "버튼의 부모 배율 일치");
                // 열려 있는 씬의 미저장 변경도 복사본으로 보존한다.
                string backup = output + "/GameScene-before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity";
                Require(EditorSceneManager.SaveScene(scene, backup, true), "변경 전 씬 백업");
                File.WriteAllText(output + "/before.txt",
                    $"sort={sortRect.sizeDelta}, dismantle={dismantleRect.sizeDelta}, backup={backup}");
                Undo.RecordObjects(new Object[] { sortRect, dismantleRect, sortImage, dismantleImage, dismantle },
                    "정렬·분해 버튼 크기 맞추기");
                sortRect.sizeDelta = new Vector2(48f, 48f);
                dismantleRect.anchorMin = sortRect.anchorMin;
                dismantleRect.anchorMax = sortRect.anchorMax;
                dismantleRect.pivot = sortRect.pivot;
                dismantleRect.localScale = sortRect.localScale;
                dismantleRect.localRotation = sortRect.localRotation;
                dismantleRect.sizeDelta = sortRect.sizeDelta;
                dismantleImage.sprite = sprite;
                dismantleImage.overrideSprite = null;
                dismantleImage.color = Color.white;
                sortImage.type = dismantleImage.type = Image.Type.Simple;
                sortImage.preserveAspect = dismantleImage.preserveAspect = true;
                sortImage.useSpriteMesh = dismantleImage.useSpriteMesh = false;
                // 분해 아이콘의 1픽셀 선까지 보존하도록 두 원본의 24×24 픽셀 격자를 기준으로 맞춘다.
                foreach (Image image in new[] { sortImage, dismantleImage })
                {
                    PixelPerfectButtonImage effect = image.GetComponent<PixelPerfectButtonImage>();
                    if (effect != null)
                    {
                        Undo.RecordObject(effect, "버튼 원본 픽셀 보정 복원");
                    }
                    PixelPerfectButtonImage.Apply(image, 1);
                    image.raycastPadding = Vector4.zero;
                }
                dismantle.targetGraphic = dismantleImage;
                Transform label = dismantle.transform.Find("Label");
                if (label != null)
                {
                    Undo.RecordObject(label.gameObject, "분해 아이콘의 기존 글자 숨김");
                    label.gameObject.SetActive(false);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "버튼 설정 씬 저장");
                Require(sortRect.rect.size == dismantleRect.rect.size &&
                    sortImage.sprite.rect.size == dismantleImage.sprite.rect.size &&
                    sortImage.GetComponent<PixelPerfectButtonImage>().enabled &&
                    dismantleImage.GetComponent<PixelPerfectButtonImage>().enabled,
                    "버튼 영역·스프라이트·원본 픽셀 보정 일치");
                Debug.Log("[InventoryDismantleSetup] GameScene 정렬·분해 버튼 크기 맞추기 완료");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Nytherion/Inventory/분해 Scroll 둥근 배경 적용")]
        public static void ApplyRoundedBackground()
        {
            Directory.CreateDirectory(Output);
            Sprite sprite = GetRoundedSprite();
            var report = new List<string>();
            foreach (string path in new[] { "Assets/Scenes/GameScene.unity" })
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool loaded = scene.IsValid() && scene.isLoaded;
                if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    GameSceneUIRefs refs = scene.GetRootGameObjects().SelectMany(root =>
                        root.GetComponentsInChildren<GameSceneUIRefs>(true)).First(item => item.DismantlePanel != null);
                    if (refs.InventoryWindowController != null)
                    {
                        Debug.LogWarning("[InventoryDismantleSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 둥근 배경 덮어쓰기를 건너뜁니다.");
                        report.Add("SKIP " + path + " 확정 인벤토리 본 화면 디자인 사용 중");
                        continue;
                    }
                    Image image = refs.DismantlePanel.transform.Find("Scroll").GetComponent<Image>();
                    Require(image != null, path + " 분해 Scroll 배경");
                    // 기존 미저장 씬도 복사본을 남긴 뒤 배경 변경과 함께 보존한다.
                    if (scene.isDirty)
                        Require(EditorSceneManager.SaveScene(scene, Output + "/" + scene.name + "-before-rounded.unity", true),
                            path + " 기존 미저장 씬 백업");
                    Undo.RecordObject(image, "분해 Scroll 둥근 배경");
                    image.sprite = sprite;
                    image.type = Image.Type.Sliced;
                    image.fillCenter = true;
                    image.pixelsPerUnitMultiplier = 1f;
                    EditorSceneManager.MarkSceneDirty(scene);
                    Require(EditorSceneManager.SaveScene(scene), path + " 저장 실패");
                    Require(image.sprite == sprite && image.type == Image.Type.Sliced && sprite.border == Vector4.one * 16f,
                        path + " 둥근 배경 Inspector 설정");
                    report.Add(path + " 분해 Scroll 둥근 배경 적용 완료");
                }
                finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
            }
        }

        private static Sprite GetRoundedSprite()
        {
            if (!File.Exists(RoundedSpritePath))
            {
                const int size = 64;
                const float radius = 12f;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                try
                {
                    // 흰색 모양에 알파만 넣어 기존 Image.color로 색상을 지정한다.
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            Vector2 delta = new Vector2(Mathf.Abs(x + 0.5f - size * 0.5f),
                                Mathf.Abs(y + 0.5f - size * 0.5f)) - Vector2.one * (size * 0.5f - radius);
                            float distance = new Vector2(Mathf.Max(delta.x, 0f), Mathf.Max(delta.y, 0f)).magnitude +
                                Mathf.Min(Mathf.Max(delta.x, delta.y), 0f) - radius;
                            texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - distance)));
                        }
                    texture.Apply();
                    File.WriteAllBytes(RoundedSpritePath, texture.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(texture); }
            }
            AssetDatabase.ImportAsset(RoundedSpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(RoundedSpritePath) as TextureImporter;
            Require(importer != null, "분해 Scroll 둥근 배경 임포터");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.one * 16f;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedSpritePath);
            Require(sprite != null, "분해 Scroll 둥근 배경 스프라이트");
            return sprite;
        }

        private static void Build(GameSceneUIRefs refs)
        {
            RectTransform inventoryPanel = refs.InventoryCloseButton.transform.parent as RectTransform;
            Require(inventoryPanel != null && refs.InventorySlotPrefab != null, "인벤토리 패널/슬롯 프리팹");
            TMP_FontAsset font = refs.InventoryCanvasGroup.GetComponentsInChildren<TMP_Text>(true)
                .Select(text => text.font).FirstOrDefault(asset => asset != null);
            Require(font != null, "기존 UI 폰트");
            Transform existing = inventoryPanel.parent.Find("InventoryDismantlePanel");
            // 재실행 시 이미 연결한 보상 비율과 UI를 보존한다.
            if (existing != null) { UpdatePresentation(refs); BuildBulkSelection(refs.DismantlePanel); return; }
            RectTransform panel = Rect("InventoryDismantlePanel", inventoryPanel.parent);
            panel.anchorMin = inventoryPanel.anchorMin;
            panel.anchorMax = inventoryPanel.anchorMax;
            panel.pivot = inventoryPanel.pivot;
            panel.sizeDelta = inventoryPanel.sizeDelta;
            panel.anchoredPosition = new Vector2(-310f, 30f);
            Image background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.09f, 0.085f, 0.1f, 0.98f);
            InventoryDismantlePanel controller = panel.gameObject.AddComponent<InventoryDismantlePanel>();

            RectTransform header = Rect("Header", panel);
            Place(header, new Vector2(0.5f, 1f), new Vector2(0f, -35f), new Vector2(panel.sizeDelta.x - 32f, 44f));
            Text(header, "장비 분해", font, 26f, new Color(1f, 0.85f, 0.55f));

            RectTransform scrollRect = Rect("Scroll", panel);
            Stretch(scrollRect, new Vector2(18f, 132f), new Vector2(-18f, -72f));
            Image scrollImage = scrollRect.gameObject.AddComponent<Image>();
            scrollImage.color = new Color(0.035f, 0.03f, 0.045f, 0.85f);
            ScrollRect scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            RectTransform viewport = Rect("Viewport", scrollRect);
            Stretch(viewport, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = Color.clear;
            RectTransform content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            GridLayoutGroup grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(80f, 80f);
            grid.spacing = new Vector2(12f, 12f);
            grid.padding = new RectOffset(16, 16, 16, 16);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((panel.sizeDelta.x - 56f) / 92f));
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = viewport;
            RectTransform hint = Rect("EmptyHint", viewport);
            Stretch(hint, new Vector2(20f, 20f), new Vector2(-20f, -20f));
            Text(hint, "분해할 장비를 여기에 드래그하거나\n인벤토리에서 우클릭하세요.", font, 21f, new Color(0.7f, 0.68f, 0.64f));

            GameObject template = Object.Instantiate(refs.InventorySlotPrefab, panel);
            template.name = "DismantleSlotTemplate";
            InventorySlotUI oldSlot = template.GetComponent<InventorySlotUI>();
            DismantleSlotUI newSlot = template.AddComponent<DismantleSlotUI>();
            foreach (FieldInfo field in typeof(BaseSlotUI).GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (field.IsDefined(typeof(SerializeField), true)) field.SetValue(newSlot, field.GetValue(oldSlot));
            Object.DestroyImmediate(oldSlot);
            template.SetActive(false);
            RectTransform reward = Rect("ExpectedGold", panel);
            Place(reward, new Vector2(0.5f, 0f), new Vector2(0f, 101f), new Vector2(panel.sizeDelta.x - 32f, 38f));
            TMP_Text rewardText = Text(reward, "예상 획득 골드: 0 G", font, 22f, new Color(1f, 0.85f, 0.55f));
            Button confirm = Button("DismantleButton", panel, font, "분해", new Vector2(-96f, 47f), new Vector2(168f, 48f));
            Button reset = Button("ResetButton", panel, font, "초기화", new Vector2(96f, 47f), new Vector2(168f, 48f));
            Set(controller, "slotParent", content);
            Set(controller, "slotTemplate", newSlot);
            Set(controller, "dismantleButton", confirm);
            Set(controller, "resetButton", reset);
            Set(controller, "expectedGoldText", rewardText);
            Set(controller, "emptyHint", hint.gameObject);
            panel.gameObject.SetActive(false);

            Button toggle = Button("InventoryDismantleButton", inventoryPanel, font, "분해",
                new Vector2(-90f, -28f), new Vector2(70f, 32f));
            RectTransform toggleRect = toggle.transform as RectTransform;
            toggleRect.anchorMin = toggleRect.anchorMax = Vector2.one;
            toggleRect.anchoredPosition = new Vector2(-90f, -28f);
            Set(refs, "inventoryDismantleButton", toggle);
            Set(refs, "dismantlePanel", controller);
            UpdatePresentation(refs);
            BuildBulkSelection(controller);
        }

        [MenuItem("Tools/Nytherion/Inventory/분해 등급 선택·일괄 등록 설정")]
        public static void ApplyBulkSelection()
        {
            Directory.CreateDirectory(Output);
            const string path = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<GameSceneUIRefs>(true)).Single();
                if (refs.InventoryWindowController != null)
                {
                    Debug.LogWarning("[InventoryDismantleSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 덮어쓰기를 건너뜁니다.");
                    File.WriteAllText(Output + "/bulk-result.txt", "SKIP 확정 인벤토리 본 화면 디자인 사용 중");
                    return;
                }
                Require(refs.DismantlePanel != null, "기존 분해 패널 Inspector 참조");
                Require(EditorSceneManager.SaveScene(scene, Output + "/GameScene-before-bulk-" +
                    DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true), "미저장 변경 포함 씬 백업");
                BuildBulkSelection(refs.DismantlePanel);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "일괄 등록 UI 씬 저장");
                Debug.Log("[InventoryDismantleSetup] 분해 등급 선택·일괄 등록 설정 완료");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void BuildBulkSelection(InventoryDismantlePanel controller)
        {
            Transform panel = controller.transform;
            TMP_Text sourceLabel = panel.Find("ResetButton/Label").GetComponent<TMP_Text>();
            Color ink = panel.Find("Header").GetComponent<TMP_Text>().color;
            Transform existingDropdown = panel.Find("MaxRarityDropdown");
            TMP_Dropdown dropdown;
            if (existingDropdown != null) dropdown = existingDropdown.GetComponent<TMP_Dropdown>();
            else
            {
                // TMP 표준 템플릿을 사용해 키보드 선택, 목록 스크롤, 외부 클릭 닫기를 유지한다.
                GameObject dropdownObject = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
                dropdownObject.name = "MaxRarityDropdown";
                dropdownObject.transform.SetParent(panel, false);
                foreach (Transform child in dropdownObject.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = panel.gameObject.layer;
                dropdown = dropdownObject.GetComponent<TMP_Dropdown>();
                RectTransform rect = (RectTransform)dropdown.transform;
                Place(rect, new Vector2(0.5f, 1f), new Vector2(-94f, -91f), new Vector2(216f, 40f));
                dropdown.GetComponent<Image>().color = new Color(0.89f, 0.8f, 0.65f);
                dropdown.template.GetComponent<Image>().color = new Color(0.94f, 0.86f, 0.71f);
                dropdown.transform.Find("Arrow").GetComponent<Image>().enabled = false;
                RectTransform arrow = Rect("ArrowLabel", dropdown.transform);
                Place(arrow, new Vector2(1f, 0.5f), new Vector2(-17f, 0f), new Vector2(24f, 32f));
                Text(arrow, "▼", sourceLabel.font, 16f, ink);
                foreach (TMP_Text label in dropdown.GetComponentsInChildren<TMP_Text>(true))
                {
                    label.font = sourceLabel.font;
                    label.fontSize = 20f;
                    label.fontStyle = sourceLabel.fontStyle;
                    label.color = ink;
                    label.raycastTarget = false;
                }
                dropdown.captionText.alignment = TextAlignmentOptions.MidlineLeft;
                dropdown.itemText.alignment = TextAlignmentOptions.MidlineLeft;
                RectTransform item = (RectTransform)dropdown.itemText.transform.parent;
                item.sizeDelta = new Vector2(0f, 36f);
                ((RectTransform)item.parent).sizeDelta = new Vector2(0f, 44f);
                dropdown.template.sizeDelta = new Vector2(0f, 210f);
                dropdown.ClearOptions();
                dropdown.AddOptions(new List<string> { "일반 이하", "고급 이하", "희귀 이하", "영웅 이하", "전설 이하" });
                dropdown.SetValueWithoutNotify((int)Rarity.Common);
                dropdown.RefreshShownValue();
            }
            Transform existingButton = panel.Find("BulkStageButton");
            Button bulk;
            if (existingButton != null) bulk = existingButton.GetComponent<Button>();
            else
            {
                bulk = Object.Instantiate(panel.Find("ResetButton").GetComponent<Button>(), panel);
                bulk.name = "BulkStageButton";
                bulk.onClick = new Button.ButtonClickedEvent();
                Place((RectTransform)bulk.transform, new Vector2(0.5f, 1f), new Vector2(128f, -91f), new Vector2(200f, 40f));
                bulk.GetComponentInChildren<TMP_Text>(true).text = "일괄 등록";
            }
            // 제목 아래 한 줄을 확보하고 기존 골드/확정/초기화 영역은 유지한다.
            RectTransform scroll = (RectTransform)panel.Find("Scroll");
            scroll.offsetMax = new Vector2(scroll.offsetMax.x, -126f);
            Set(controller, "maxRarityDropdown", dropdown);
            Set(controller, "bulkStageButton", bulk);
            EditorUtility.SetDirty(controller);
        }

        private static void UpdatePresentation(GameSceneUIRefs refs)
        {
            Transform panel = refs.DismantlePanel.transform;
            panel.GetComponent<Image>().color = Color.clear;
            panel.Find("Scroll").GetComponent<Image>().color = new Color(0.3f, 0.2f, 0.12f, 0.12f);
            Image scrollImage = panel.Find("Scroll").GetComponent<Image>();
            scrollImage.sprite = GetRoundedSprite();
            scrollImage.type = Image.Type.Sliced;
            Color ink = new Color(0.36f, 0.23f, 0.17f);
            panel.Find("Header").GetComponent<TMP_Text>().color = ink;
            panel.Find("ExpectedGold").GetComponent<TMP_Text>().color = ink;
            panel.Find("Scroll/Viewport/EmptyHint").GetComponent<TMP_Text>().color = new Color(0.46f, 0.34f, 0.25f);
            foreach (string name in new[] { "DismantleButton", "ResetButton" })
                panel.Find(name).GetComponent<Image>().color = new Color(0.45f, 0.31f, 0.2f);
            Image toggleImage = refs.InventoryDismantleButton.GetComponent<Image>();
            toggleImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SalvageSpritePath);
            Require(toggleImage.sprite != null, "분해 버튼 스프라이트");
            toggleImage.color = Color.white;
            toggleImage.preserveAspect = true;
            toggleImage.transform.Find("Label")?.gameObject.SetActive(false);
            (refs.InventoryDismantleButton.transform as RectTransform).anchoredPosition = new Vector2(-126f, -28f);
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            return rect;
        }
        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = min; rect.offsetMax = max;
        }
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position; rect.sizeDelta = size;
        }
        private static TMP_Text Text(RectTransform rect, string value, TMP_FontAsset font, float size, Color color)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.text = value; text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center; text.color = color; text.raycastTarget = false;
            return text;
        }
        private static Button Button(string name, Transform parent, TMP_FontAsset font, string title, Vector2 position, Vector2 size)
        {
            RectTransform rect = Rect(name, parent);
            Place(rect, new Vector2(0.5f, 0f), position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.27f, 0.23f, 0.2f);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            RectTransform label = Rect("Label", rect);
            Stretch(label, Vector2.zero, Vector2.zero);
            Text(label, title, font, 21f, new Color(1f, 0.91f, 0.75f));
            return button;
        }
        private static void Set(object target, string field, object value) => target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

    }
}
