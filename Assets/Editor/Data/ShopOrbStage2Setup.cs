using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Inventory;
using Nytherion.UI.Shop;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ShopOrbStage2Setup
    {
        private const string OutputDir = "output/shop-orb";
        private const string ArtDir = "Assets/Nytherion/Art/UI/Shop/Orb";
        private const string RevealDir = "Assets/Nytherion/Art/UI/Shop/Reveal";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string BoldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
        private const string RegularFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11 SDF.asset";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";

        private static readonly Dictionary<string, (Vector2Int cell, int expectedFrames)> SheetSpecs =
            new Dictionary<string, (Vector2Int, int)>(StringComparer.OrdinalIgnoreCase)
            {
                ["Ball_Closed.png"] = (new Vector2Int(25, 25), 8),
                ["Ball_Common.png"] = (new Vector2Int(25, 25), 8),
                ["Ball_Uncommon.png"] = (new Vector2Int(25, 25), 8),
                ["Ball_Rare.png"] = (new Vector2Int(25, 25), 8),
                ["Ball_Epic.png"] = (new Vector2Int(25, 25), 8),
                ["Ball_Legendary.png"] = (new Vector2Int(25, 25), 8),
                ["Orb_Blue.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Blue_Hot1.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Blue_Hot2.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Blue_Hot3.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Purple.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Purple_Hot1.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Purple_Hot2.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Purple_Hot3.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Gold.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Gold_Hot1.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Gold_Hot2.png"] = (new Vector2Int(82, 112), 8),
                ["Orb_Gold_Hot3.png"] = (new Vector2Int(82, 112), 8),
                ["Pop_Common.png"] = (new Vector2Int(43, 43), 7),
                ["Pop_Uncommon.png"] = (new Vector2Int(43, 43), 7),
                ["Pop_Rare.png"] = (new Vector2Int(43, 43), 7),
                ["Fall_Blue.png"] = (new Vector2Int(75, 96), 15),
                ["Fall_Purple.png"] = (new Vector2Int(75, 96), 15),
                ["Fall_Gold.png"] = (new Vector2Int(75, 96), 15),
                ["Beam_Blue.png"] = (new Vector2Int(97, 72), 23),
                ["Beam_Purple.png"] = (new Vector2Int(97, 72), 23),
                ["Beam_Gold.png"] = (new Vector2Int(97, 72), 23),
                ["Gather.png"] = (new Vector2Int(240, 135), 31),
                ["Shock_Epic.png"] = (new Vector2Int(240, 135), 10),
                ["Shock_Legendary.png"] = (new Vector2Int(240, 135), 13),
                ["Flecks_Epic.png"] = (new Vector2Int(240, 135), 38),
                ["Flecks_Legendary.png"] = (new Vector2Int(240, 135), 38),
            };

        [MenuItem("Tools/Nytherion/Shop/2단계 별 구슬 상점 에셋 임포트 및 씬 구성")]
        public static void ImportOrbArtAndBuildScene()
        {
            Directory.CreateDirectory(OutputDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. 모든 Orb PNG 임포트 및 시트 슬라이싱 (Point, 무압축, 빈 칸 제외)
            string[] pngs = Directory.GetFiles(ArtDir, "*.png", SearchOption.TopDirectoryOnly)
                .Select(p => p.Replace('\\', '/'))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            Require(pngs.Length == 68, $"Orb PNG 개수 불일치: expected 68, found {pngs.Length}");

            int slicedSheets = 0;
            foreach (string pngPath in pngs)
            {
                string fileName = Path.GetFileName(pngPath);
                if (SheetSpecs.TryGetValue(fileName, out var spec))
                {
                    Sprite[] frames = ImportSpriteSheetNonEmpty(pngPath, spec.cell, spec.expectedFrames);
                    Require(frames.Length == spec.expectedFrames && frames.Any(f => f != null),
                        $"{fileName} 프레임 임포트 실패: length={frames.Length}");
                    slicedSheets++;
                }
                else
                {
                    Sprite single = ImportSingleSprite(pngPath);
                    Require(single != null, $"{fileName} 단일 스프라이트 임포트 실패");
                }
            }
            AssetDatabase.SaveAssets();

            // 2. GameScene에 OrbShopRoot 구성 및 기존 상점 오브젝트 비활성화(삭제 금지)
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded)
            {
                scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                if (!ShopOrbSetup.CheckDirtySceneAndClassify(scene, out string dirtyReport, out _))
                {
                    File.WriteAllText(OutputDir + "/stage2-build.txt", "BLOCKED_DIRTY_SCENE\n" + dirtyReport, Encoding.UTF8);
                    return;
                }

                GameSceneUIRefs refs = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
                Require(refs != null && refs.ShopCanvasGroup != null, "GameSceneUIRefs 또는 ShopCanvasGroup을 찾을 수 없습니다.");

                Transform shopParent = refs.ShopCanvasGroup.transform;

                // 기존 ShopPanel 직계 자식들은 지우지 않고 비활성화 (OrbShopRoot 제외)
                int disabledLegacyCount = 0;
                for (int i = 0; i < shopParent.childCount; i++)
                {
                    Transform child = shopParent.GetChild(i);
                    if (child.name == "OrbShopRoot") continue;
                    if (child.gameObject.activeSelf)
                    {
                        child.gameObject.SetActive(false);
                        disabledLegacyCount++;
                    }
                }

                // ShopCanvasGroup의 RectTransform이 전체 화면 1920x1080을 덮도록 확인
                RectTransform shopParentRect = shopParent as RectTransform;
                if (shopParentRect != null)
                {
                    shopParentRect.anchorMin = Vector2.zero;
                    shopParentRect.anchorMax = Vector2.one;
                    shopParentRect.offsetMin = Vector2.zero;
                    shopParentRect.offsetMax = Vector2.zero;
                }

                // 기존 ShopPanel Image(배경 판넬)가 있다면 비활성화
                Image legacyPanelBg = shopParent.GetComponent<Image>();
                if (legacyPanelBg != null) legacyPanelBg.enabled = false;

                // 기존 OrbShopRoot가 있으면 재생성
                Transform existingOrbRoot = shopParent.Find("OrbShopRoot");
                if (existingOrbRoot != null) Object.DestroyImmediate(existingOrbRoot.gameObject);

                TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
                TMP_FontAsset regularFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);
                Require(boldFont != null && regularFont != null, "Galmuri11 폰트 에셋 로드 실패");

                ShopOrbPresentationView view = BuildOrbShopHierarchy(shopParent, boldFont, regularFont);

                // GameSceneUIRefs에 연결
                var refsSo = new SerializedObject(refs);
                refsSo.FindProperty("shopOrbPresentationView").objectReferenceValue = view;
                refsSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(refs);

                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "GameScene 저장 실패");

                Debug.Log($"[ShopOrbStage2Setup] PNG {pngs.Length}종(시트 {slicedSheets}종) 임포트, OrbShopRoot 구성, 기존 상점 자식 {disabledLegacyCount}개 비활성화, GameScene 저장 완료");
            }
            finally
            {
                if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static Sprite ImportSingleSprite(string path)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer != null, "TextureImporter 없음: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportSpriteSheetNonEmpty(string path, Vector2Int cellSize, int expectedCount)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer != null, "TextureImporter 없음: " + path);

            byte[] bytes = File.ReadAllBytes(path);
            Texture2D rawTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Require(ImageConversion.LoadImage(rawTex, bytes, false), "PNG 로드 실패: " + path);
                int cols = rawTex.width / cellSize.x;
                int rows = rawTex.height / cellSize.y;
                Color32[] pixels = rawTex.GetPixels32();

                var spriteRects = new List<SpriteRect>();
                string baseName = Path.GetFileNameWithoutExtension(path);
                int frameIndex = 0;

                // 왼쪽->오른쪽, 위->아래 순서로 명세 프레임 수(expectedCount)까지만 검사하고 빈 칸은 스프라이트로 만들지 않는다.
                int cellIndex = 0;
                for (int r = 0; r < rows && cellIndex < expectedCount; r++)
                {
                    int unityY = rawTex.height - (r + 1) * cellSize.y;
                    for (int c = 0; c < cols && cellIndex < expectedCount; c++)
                    {
                        int unityX = c * cellSize.x;
                        if (HasAnyNonTransparentPixel(pixels, rawTex.width, unityX, unityY, cellSize.x, cellSize.y))
                        {
                            spriteRects.Add(new SpriteRect
                            {
                                name = $"{baseName}_{cellIndex:D2}",
                                rect = new Rect(unityX, unityY, cellSize.x, cellSize.y),
                                alignment = SpriteAlignment.Center,
                                pivot = new Vector2(0.5f, 0.5f),
                                spriteID = GUID.Generate()
                            });
                        }
                        cellIndex++;
                    }
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = 100f;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();

                var factory = new SpriteDataProviderFactories();
                factory.Init();
                ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
                dataProvider.InitSpriteEditorDataProvider();
                dataProvider.SetSpriteRects(spriteRects.ToArray());
                dataProvider.Apply();
                importer.SaveAndReimport();

                return LoadSheetWithFrameIndices(Path.GetFileName(path), expectedCount);
            }
            finally
            {
                Object.DestroyImmediate(rawTex);
            }
        }

        private static bool HasAnyNonTransparentPixel(Color32[] pixels, int texWidth, int startX, int startY, int w, int h)
        {
            for (int y = startY; y < startY + h; y++)
            {
                int rowOffset = y * texWidth;
                for (int x = startX; x < startX + w; x++)
                {
                    if (pixels[rowOffset + x].a > 0) return true;
                }
            }
            return false;
        }

        internal static int ExtractTrailingIndex(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return int.MaxValue;
            int underscore = spriteName.LastIndexOf('_');
            if (underscore >= 0 && int.TryParse(spriteName.Substring(underscore + 1), out int idx))
            {
                return idx;
            }
            return int.MaxValue;
        }

        internal static Sprite[] LoadOrderedSprites(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s => ExtractTrailingIndex(s.name))
                .ThenBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
        }

        private static Sprite LoadSingle(string fileName)
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}/{fileName}");
            Require(sp != null, "스프라이트 로드 실패: " + fileName);
            return sp;
        }

        private static Sprite[] LoadSheet(string fileName)
        {
            if (SheetSpecs.TryGetValue(fileName, out var spec))
            {
                return LoadSheetWithFrameIndices(fileName, spec.expectedFrames);
            }
            Sprite[] arr = LoadOrderedSprites($"{ArtDir}/{fileName}");
            Require(arr.Length > 0, "시트 로드 실패: " + fileName);
            return arr;
        }

        private static Sprite[] LoadSheetWithFrameIndices(string fileName, int expectedCount)
        {
            string path = $"{ArtDir}/{fileName}";
            string baseName = Path.GetFileNameWithoutExtension(fileName);
            Sprite[] loaded = LoadOrderedSprites(path);
            Require(loaded.Length > 0, "시트 로드 실패: " + fileName);

            Sprite[] result = new Sprite[expectedCount];
            foreach (Sprite sp in loaded)
            {
                int underscore = sp.name.LastIndexOf('_');
                if (underscore >= 0 && int.TryParse(sp.name.Substring(underscore + 1), out int idx) &&
                    idx >= 0 && idx < expectedCount)
                {
                    result[idx] = sp;
                }
            }
            return result;
        }

        private static ShopOrbPresentationView BuildOrbShopHierarchy(
            Transform parent,
            TMP_FontAsset boldFont,
            TMP_FontAsset regularFont)
        {
            const float D = ShopOrbPresentationView.DotScale;   // 8
            const float U = ShopOrbPresentationView.UiDotScale; // 5

            GameObject rootGo = new GameObject("OrbShopRoot", typeof(RectTransform), typeof(ShopOrbPresentationView));
            rootGo.layer = 5;
            RectTransform rootRect = rootGo.GetComponent<RectTransform>();
            rootRect.SetParent(parent, false);
            StretchFull(rootRect);

            ShopOrbPresentationView view = rootGo.GetComponent<ShopOrbPresentationView>();

            // 1. Backdrop (10,12,18,45)
            Image backdrop = CreateStretchImage("Backdrop", rootRect, new Color32(10, 12, 18, 45), true);

            // 2. ShakeRoot (1920x1080)
            RectTransform shakeRoot = CreateStretchRect("ShakeRoot", rootRect);

            // 3. Big Orb Layer Order: Shock -> ShrineBackRoot(Glow, Back, Orb) -> Beam -> ShrineFrontRoot(Front, Gem) -> Gather -> Flecks
            Image shockImg = CreateTopLeftImage("Shock", shakeRoot, Vector2.zero, new Vector2(240f * D, 135f * D), null, false);
            shockImg.enabled = false;

            RectTransform shrineBackRoot = CreateTopLeftRect("ShrineBackRoot", shakeRoot, new Vector2(80f * D, -7f * D), new Vector2(82f * D, 112f * D));
            Image shrineGlow = CreateTopLeftImage("ShrineGlow", shrineBackRoot, Vector2.zero, new Vector2(82f * D, 112f * D), LoadSingle("Shrine_Glow_Blue.png"), false);
            Image shrineBack = CreateTopLeftImage("ShrineBack", shrineBackRoot, Vector2.zero, new Vector2(82f * D, 112f * D), LoadSingle("Shrine_Back.png"), false);
            Image bigOrb = CreateTopLeftImage("BigOrb", shrineBackRoot, Vector2.zero, new Vector2(82f * D, 112f * D), LoadSheet("Orb_Blue.png")[0], false);

            Image beamImg = CreateTopLeftImage("Beam", shakeRoot, new Vector2(72f * D, 0f), new Vector2(97f * D, 72f * D), null, false);
            beamImg.enabled = false;

            RectTransform shrineFrontRoot = CreateTopLeftRect("ShrineFrontRoot", shakeRoot, new Vector2(80f * D, -7f * D), new Vector2(82f * D, 112f * D));
            Image shrineFront = CreateTopLeftImage("ShrineFront", shrineFrontRoot, Vector2.zero, new Vector2(82f * D, 112f * D), LoadSingle("Shrine_Front.png"), false);
            Image shrineGem = CreateTopLeftImage("ShrineGem", shrineFrontRoot, Vector2.zero, new Vector2(82f * D, 112f * D), LoadSingle("Shrine_Gem_Blue.png"), false);

            Image gatherImg = CreateTopLeftImage("Gather", shakeRoot, Vector2.zero, new Vector2(240f * D, 135f * D), null, false);
            gatherImg.enabled = false;

            Image flecksImg = CreateTopLeftImage("Flecks", shakeRoot, Vector2.zero, new Vector2(240f * D, 135f * D), null, false);
            flecksImg.enabled = false;

            // 4. Animation Dimmer (between big orb / world and small orbs? In preview.py dim is applied to I before C is composited, so let's put AnimDimmer right above Backdrop!)
            Image animDimmer = CreateStretchImage("AnimDimmer", rootRect, Color.clear, false);
            animDimmer.transform.SetSiblingIndex(1); // Backdrop 바로 위, ShakeRoot 아래

            // 5. Small Orbs (5)
            RectTransform smallOrbsRoot = CreateStretchRect("SmallOrbsRoot", shakeRoot);
            var slotRefs = new ShopOrbPresentationView.SmallOrbSlotRefs[ShopOrbPresentationView.SlotCount];
            for (int i = 0; i < ShopOrbPresentationView.SlotCount; i++)
            {
                int cx = ShopOrbPresentationView.SmallOrbCenterDotsX[i];
                int cy = ShopOrbPresentationView.SmallOrbCenterDotY;

                RectTransform slotRoot = CreateStretchRect($"SmallOrbSlot_{i}", smallOrbsRoot);
                Image floorImg = CreateTopLeftImage("Floor", slotRoot, new Vector2((cx - 13) * D, -78f * D), new Vector2(27f * D, 7f * D), LoadSingle("Floor_Blue.png"), false);
                Image fallImg = CreateTopLeftImage("Fall", slotRoot, new Vector2((cx - 37) * D, 0f), new Vector2(75f * D, 96f * D), null, false);
                fallImg.enabled = false;
                Image ballGlowImg = CreateTopLeftImage("BallGlow", slotRoot, new Vector2((cx - 24) * D, -37f * D), new Vector2(49f * D, 49f * D), null, false);
                ballGlowImg.enabled = false;
                Image ballImg = CreateTopLeftImage("Ball", slotRoot, new Vector2((cx - 12) * D, -49f * D), new Vector2(25f * D, 25f * D), LoadSheet("Ball_Closed.png")[0], false);

                // Card (36x45 * 5 = 180x225, centered at cx*8+4, -(cy*8+4))
                RectTransform cardRoot = CreateCenteredTopLeftRect("Card", slotRoot, new Vector2(cx * D + 4f, -(cy * D + 4f)), new Vector2(180f, 225f));
                Image cardBg = CreateStretchImage("CardBg", cardRoot, Color.white, false);
                cardBg.sprite = LoadSingle("Card_0.png");
                Image cardIcon = CreateCenteredRectImage("CardIcon", cardRoot, Vector2.zero, new Vector2(96f, 96f), null, false);
                cardIcon.preserveAspect = true;
                cardRoot.gameObject.SetActive(false);

                // Name text (centered at cx*8+4, -130*5)
                TextMeshProUGUI nameText = CreateCenteredTopLeftText("NameText", slotRoot, boldFont, 24f, Color.white,
                    new Vector2(cx * D + 4f, -130f * U), new Vector2(250f, 44f), string.Empty);
                nameText.gameObject.SetActive(false);

                // Pop (43x43 * 8 at (cx-21)*8, -40*8)
                Image popImg = CreateTopLeftImage("Pop", slotRoot, new Vector2((cx - 21) * D, -40f * D), new Vector2(43f * D, 43f * D), null, false);
                popImg.enabled = false;

                // Hitbox for hover & click on orb/card
                RectTransform hitbox = CreateCenteredTopLeftRect("Hitbox", slotRoot, new Vector2(cx * D + 4f, -(cy * D + 4f)), new Vector2(210f, 240f));
                Image hitImg = hitbox.gameObject.AddComponent<Image>();
                hitImg.color = Color.clear;
                hitImg.raycastTarget = true;
                ShopOrbSlotInteractable interactable = hitbox.gameObject.AddComponent<ShopOrbSlotInteractable>();
                interactable.Bind(view, i);

                slotRoot.gameObject.SetActive(false);
                slotRefs[i] = new ShopOrbPresentationView.SmallOrbSlotRefs
                {
                    root = slotRoot,
                    floorImage = floorImg,
                    fallImage = fallImg,
                    ballGlowImage = ballGlowImg,
                    ballImage = ballImg,
                    cardRoot = cardRoot,
                    cardBgImage = cardBg,
                    cardIconImage = cardIcon,
                    nameText = nameText,
                    popImage = popImg,
                    interactable = interactable
                };
            }

            // 6. Idle UI (1 dot = 5px)
            RectTransform idleUiRoot = CreateStretchRect("IdleUI", shakeRoot);

            // Owned Gold: crystal (18, 134), text (30, 138.5)
            CreateTopLeftImage("IdleGoldIcon", idleUiRoot, new Vector2(18f * U, -134f * U), new Vector2(9f * U, 9f * U), LoadSingle("crystal.png"), false);
            TextMeshProUGUI idleOwnedGoldText = CreateMidlineLeftText("IdleGoldText", idleUiRoot, boldFont, 32f, new Color32(255, 244, 224, 255),
                new Vector2(30f * U, -138.5f * U), new Vector2(260f, 44f), "0");

            // Owned Token: token (288, 134), text (300, 138.5)
            CreateTopLeftImage("IdleTokenIcon", idleUiRoot, new Vector2(288f * U, -134f * U), new Vector2(9f * U, 9f * U), LoadSingle("token.png"), false);
            TextMeshProUGUI idleOwnedTokenText = CreateMidlineLeftText("IdleTokenText", idleUiRoot, boldFont, 32f, new Color32(255, 244, 224, 255),
                new Vector2(300f * U, -138.5f * U), new Vector2(200f, 44f), "0");

            // Gold Draw Button: btn82 at (16, 150) size 82x15 * 5 = 410x75
            Button goldDrawBtn = CreateSpriteButton("GoldDrawButton", idleUiRoot, new Vector2(16f * U, -150f * U), new Vector2(82f * U, 15f * U),
                LoadSingle("btn82.png"), out Image goldDrawBtnImg);
            TextMeshProUGUI goldDrawLabel = CreateMidlineLeftText("Label", goldDrawBtn.transform, boldFont, 24f, new Color32(255, 244, 224, 255),
                new Vector2((25f - 16f) * U, -(157.5f - 150f) * U), new Vector2(190f, 44f), "뽑기");
            CreateTopLeftImage("CostIcon", goldDrawBtn.transform, new Vector2((64f - 16f) * U, -(153f - 150f) * U), new Vector2(9f * U, 9f * U), LoadSingle("crystal.png"), false);
            TextMeshProUGUI goldDrawCostText = CreateMidlineLeftText("CostText", goldDrawBtn.transform, boldFont, 24f, new Color32(255, 244, 224, 255),
                new Vector2((74f - 16f) * U, -(157.5f - 150f) * U), new Vector2(120f, 44f), "300");

            // Advanced Draw Button: btn82 at (286, 150)
            Button advDrawBtn = CreateSpriteButton("AdvancedDrawButton", idleUiRoot, new Vector2(286f * U, -150f * U), new Vector2(82f * U, 15f * U),
                LoadSingle("btn82.png"), out Image advDrawBtnImg);
            TextMeshProUGUI advDrawLabel = CreateMidlineLeftText("Label", advDrawBtn.transform, boldFont, 24f, new Color32(217, 166, 255, 255),
                new Vector2((294f - 286f) * U, -(157.5f - 150f) * U), new Vector2(220f, 44f), "고급 뽑기");
            CreateTopLeftImage("CostIcon", advDrawBtn.transform, new Vector2((340f - 286f) * U, -(153f - 150f) * U), new Vector2(9f * U, 9f * U), LoadSingle("token.png"), false);
            TextMeshProUGUI advDrawCostText = CreateMidlineLeftText("CostText", advDrawBtn.transform, boldFont, 24f, new Color32(255, 244, 224, 255),
                new Vector2((352f - 286f) * U, -(157.5f - 150f) * U), new Vector2(80f, 44f), "1");

            // Feedback message (192, 200) centered
            TextMeshProUGUI feedbackText = CreateCenteredTopLeftText("FeedbackText", shakeRoot, boldFont, 24f, new Color32(255, 138, 112, 255),
                new Vector2(192f * U, -200f * U), new Vector2(900f, 44f), string.Empty);
            feedbackText.gameObject.SetActive(false);

            // Flying Currency
            Image flyingCurrency = CreateTopLeftImage("FlyingCurrency", shakeRoot, Vector2.zero, new Vector2(9f * U, 9f * U), LoadSingle("crystal.png"), false);
            flyingCurrency.enabled = false;

            // 7. Result Bar UI
            RectTransform resultBarRoot = CreateStretchRect("ResultBarUI", shakeRoot);
            CreateTopLeftImage("ResultGoldIcon", resultBarRoot, new Vector2(60f * U, -183f * U), new Vector2(9f * U, 9f * U), LoadSingle("crystal.png"), false);
            TextMeshProUGUI resultOwnedGoldText = CreateMidlineLeftText("ResultGoldText", resultBarRoot, boldFont, 32f, new Color32(255, 244, 224, 255),
                new Vector2(71f * U, -187.5f * U), new Vector2(260f, 44f), "0");

            // Open All Button: btn100 at (142, 180)
            Button openAllBtn = CreateSpriteButton("OpenAllButton", resultBarRoot, new Vector2(142f * U, -180f * U), new Vector2(100f * U, 15f * U),
                LoadSingle("btn100.png"), out Image openAllBtnImg);
            TextMeshProUGUI openAllLabel = CreateCenteredRectText("Label", openAllBtn.transform, boldFont, 24f, new Color32(255, 244, 224, 255),
                Vector2.zero, new Vector2(460f, 44f), "전체 열기");

            // Draw Again Group
            RectTransform drawAgainGroup = CreateStretchRect("DrawAgainGroup", resultBarRoot);
            Button againGoldBtn = CreateSpriteButton("DrawAgainGoldButton", drawAgainGroup, new Vector2(142f * U, -180f * U), new Vector2(82f * U, 15f * U),
                LoadSingle("btn82.png"), out Image againGoldBtnImg);
            TextMeshProUGUI againGoldLabel = CreateMidlineLeftText("Label", againGoldBtn.transform, boldFont, 24f, new Color32(255, 244, 224, 255),
                new Vector2((151f - 142f) * U, -(187.5f - 180f) * U), new Vector2(190f, 44f), "다시 뽑기");
            CreateTopLeftImage("CostIcon", againGoldBtn.transform, new Vector2((190f - 142f) * U, -(183f - 180f) * U), new Vector2(9f * U, 9f * U), LoadSingle("crystal.png"), false);
            TextMeshProUGUI againGoldCostText = CreateMidlineLeftText("CostText", againGoldBtn.transform, boldFont, 24f, new Color32(255, 244, 224, 255),
                new Vector2((200f - 142f) * U, -(187.5f - 180f) * U), new Vector2(120f, 44f), "300");

            Button againAdvBtn = CreateSpriteButton("DrawAgainAdvancedButton", drawAgainGroup, new Vector2(232f * U, -180f * U), new Vector2(82f * U, 15f * U),
                LoadSingle("btn82.png"), out Image againAdvBtnImg);
            TextMeshProUGUI againAdvLabel = CreateMidlineLeftText("Label", againAdvBtn.transform, boldFont, 24f, new Color32(217, 166, 255, 255),
                new Vector2((240f - 232f) * U, -(187.5f - 180f) * U), new Vector2(220f, 44f), "고급 뽑기");
            CreateTopLeftImage("CostIcon", againAdvBtn.transform, new Vector2((286f - 232f) * U, -(183f - 180f) * U), new Vector2(9f * U, 9f * U), LoadSingle("token.png"), false);
            TextMeshProUGUI againAdvCostText = CreateMidlineLeftText("CostText", againAdvBtn.transform, boldFont, 24f, new Color32(255, 244, 224, 255),
                new Vector2((298f - 232f) * U, -(187.5f - 180f) * U), new Vector2(80f, 44f), "1");

            drawAgainGroup.gameObject.SetActive(false);
            resultBarRoot.gameObject.SetActive(false);

            // 8. Epic/Legendary Reveal Overlay (층별 그룹: Dimmer -> ChargeLayer -> CardLayer -> BurstLayer -> CoreLayer)
            RectTransform highRevealRoot = CreateStretchRect("HighRevealOverlay", shakeRoot);
            Image highRevealDimmer = CreateStretchImage("Dimmer", highRevealRoot, Color.clear, false);
            RectTransform chargeLayer = CreateStretchRect("ChargeLayer", highRevealRoot);
            RectTransform cardLayer = CreateStretchRect("CardLayer", highRevealRoot);
            RectTransform burstLayer = CreateStretchRect("BurstLayer", highRevealRoot);
            RectTransform coreLayer = CreateStretchRect("CoreLayer", highRevealRoot);

            var highChargeImgs = new Image[ShopOrbPresentationView.SlotCount];
            var highOrbImgs = new Image[ShopOrbPresentationView.SlotCount];
            var highCardRoots = new RectTransform[ShopOrbPresentationView.SlotCount];
            var highCardBgImgs = new Image[ShopOrbPresentationView.SlotCount];
            var highCardIconImgs = new Image[ShopOrbPresentationView.SlotCount];
            var highFgImgs = new Image[ShopOrbPresentationView.SlotCount];
            var highCoreImgs = new Image[ShopOrbPresentationView.SlotCount];

            for (int i = 0; i < ShopOrbPresentationView.SlotCount; i++)
            {
                int cx = ShopOrbPresentationView.SmallOrbCenterDotsX[i];
                int cy = ShopOrbPresentationView.SmallOrbCenterDotY;
                Vector2 center = new Vector2(cx * D + 4f, -(cy * D + 4f));

                highChargeImgs[i] = CreateCenteredTopLeftImage($"Charge_{i}", chargeLayer, center, new Vector2(97f * D, 97f * D), null, false);
                highChargeImgs[i].enabled = false;

                highOrbImgs[i] = CreateCenteredTopLeftImage($"Orb_{i}", chargeLayer, center, new Vector2(200f, 200f), null, false);
                highOrbImgs[i].enabled = false;

                RectTransform overlayCardRoot = CreateCenteredTopLeftRect($"RevealCard_{i}", cardLayer, center, new Vector2(180f, 225f));
                Image overlayCardBg = CreateStretchImage("CardBg", overlayCardRoot, Color.white, false);
                overlayCardBg.sprite = LoadSingle("Card_0.png");
                Image overlayCardIcon = CreateCenteredRectImage("CardIcon", overlayCardRoot, Vector2.zero, new Vector2(96f, 96f), null, false);
                overlayCardIcon.preserveAspect = true;
                overlayCardRoot.gameObject.SetActive(false);
                highCardRoots[i] = overlayCardRoot;
                highCardBgImgs[i] = overlayCardBg;
                highCardIconImgs[i] = overlayCardIcon;

                highFgImgs[i] = CreateCenteredTopLeftImage($"Foreground_{i}", burstLayer, center, new Vector2(720f, 720f), null, false);
                highFgImgs[i].enabled = false;

                highCoreImgs[i] = CreateCenteredTopLeftImage($"Core_{i}", coreLayer, center, new Vector2(97f * ShopOrbPresentationView.RevealScale, 97f * ShopOrbPresentationView.RevealScale), null, false);
                highCoreImgs[i].enabled = false;
            }
            highRevealRoot.gameObject.SetActive(false);

            // 9. White Flash Overlay
            Image whiteFlash = CreateStretchImage("WhiteFlash", rootRect, Color.clear, false);

            // 10. Skip Catcher (full screen below Close button, above everything else during animation)
            GameObject skipCatcherGo = new GameObject("SkipCatcher", typeof(RectTransform), typeof(Image), typeof(Button));
            skipCatcherGo.layer = 5;
            RectTransform skipRect = skipCatcherGo.GetComponent<RectTransform>();
            skipRect.SetParent(rootRect, false);
            StretchFull(skipRect);
            Image skipImg = skipCatcherGo.GetComponent<Image>();
            skipImg.color = Color.clear;
            skipImg.raycastTarget = true;
            Button skipBtn = skipCatcherGo.GetComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipCatcherGo.SetActive(false);

            // 11. Skip Hint Text (372, 208 right-aligned)
            TextMeshProUGUI skipHintText = CreateMidlineRightText("SkipHintText", rootRect, regularFont, 24f, new Color32(203, 191, 174, 255),
                new Vector2(372f * U, -208f * U), new Vector2(400f, 40f), "클릭하면 건너뛰기");
            skipHintText.gameObject.SetActive(false);

            // 12. Close Button: btn15 at (353, 12) size 15x15 * 5 = 75x75 (ALWAYS on top so player can close anytime!)
            Button closeBtn = CreateSpriteButton("CloseButton", rootRect, new Vector2(353f * U, -12f * U), new Vector2(15f * U, 15f * U),
                LoadSingle("btn15.png"), out _);

            // Serialize all fields onto ShopOrbPresentationView
            var so = new SerializedObject(view);
            so.FindProperty("shakeRoot").objectReferenceValue = shakeRoot;
            so.FindProperty("backdropImage").objectReferenceValue = backdrop;
            so.FindProperty("animDimmerImage").objectReferenceValue = animDimmer;
            so.FindProperty("whiteFlashImage").objectReferenceValue = whiteFlash;
            so.FindProperty("skipCatcherButton").objectReferenceValue = skipBtn;
            so.FindProperty("skipHintText").objectReferenceValue = skipHintText;

            so.FindProperty("shockImage").objectReferenceValue = shockImg;
            so.FindProperty("shrineBackRoot").objectReferenceValue = shrineBackRoot;
            so.FindProperty("shrineGlowImage").objectReferenceValue = shrineGlow;
            so.FindProperty("shrineBackImage").objectReferenceValue = shrineBack;
            so.FindProperty("bigOrbImage").objectReferenceValue = bigOrb;
            so.FindProperty("beamImage").objectReferenceValue = beamImg;
            so.FindProperty("shrineFrontRoot").objectReferenceValue = shrineFrontRoot;
            so.FindProperty("shrineFrontImage").objectReferenceValue = shrineFront;
            so.FindProperty("shrineGemImage").objectReferenceValue = shrineGem;
            so.FindProperty("gatherImage").objectReferenceValue = gatherImg;
            so.FindProperty("flecksImage").objectReferenceValue = flecksImg;

            SerializedProperty slotsProp = so.FindProperty("slots");
            slotsProp.arraySize = ShopOrbPresentationView.SlotCount;
            for (int i = 0; i < ShopOrbPresentationView.SlotCount; i++)
            {
                SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("root").objectReferenceValue = slotRefs[i].root;
                elem.FindPropertyRelative("floorImage").objectReferenceValue = slotRefs[i].floorImage;
                elem.FindPropertyRelative("fallImage").objectReferenceValue = slotRefs[i].fallImage;
                elem.FindPropertyRelative("ballGlowImage").objectReferenceValue = slotRefs[i].ballGlowImage;
                elem.FindPropertyRelative("ballImage").objectReferenceValue = slotRefs[i].ballImage;
                elem.FindPropertyRelative("cardRoot").objectReferenceValue = slotRefs[i].cardRoot;
                elem.FindPropertyRelative("cardBgImage").objectReferenceValue = slotRefs[i].cardBgImage;
                elem.FindPropertyRelative("cardIconImage").objectReferenceValue = slotRefs[i].cardIconImage;
                elem.FindPropertyRelative("nameText").objectReferenceValue = slotRefs[i].nameText;
                elem.FindPropertyRelative("popImage").objectReferenceValue = slotRefs[i].popImage;
                elem.FindPropertyRelative("interactable").objectReferenceValue = slotRefs[i].interactable;
            }

            so.FindProperty("highRevealRoot").objectReferenceValue = highRevealRoot.gameObject;
            so.FindProperty("highRevealDimmer").objectReferenceValue = highRevealDimmer;
            SetObjectArray(so.FindProperty("highRevealChargeImages"), highChargeImgs);
            SetObjectArray(so.FindProperty("highRevealOrbImages"), highOrbImgs);
            SetObjectArray(so.FindProperty("highRevealForegroundImages"), highFgImgs);
            SetObjectArray(so.FindProperty("highRevealCardRoots"), highCardRoots);
            SetObjectArray(so.FindProperty("highRevealCardBgImages"), highCardBgImgs);
            SetObjectArray(so.FindProperty("highRevealCardIconImages"), highCardIconImgs);
            SetObjectArray(so.FindProperty("highRevealCoreImages"), highCoreImgs);

            so.FindProperty("idleUiRoot").objectReferenceValue = idleUiRoot.gameObject;
            so.FindProperty("goldDrawButton").objectReferenceValue = goldDrawBtn;
            so.FindProperty("goldDrawButtonImage").objectReferenceValue = goldDrawBtnImg;
            so.FindProperty("goldDrawLabel").objectReferenceValue = goldDrawLabel;
            so.FindProperty("goldDrawCostText").objectReferenceValue = goldDrawCostText;
            so.FindProperty("advancedDrawButton").objectReferenceValue = advDrawBtn;
            so.FindProperty("advancedDrawButtonImage").objectReferenceValue = advDrawBtnImg;
            so.FindProperty("advancedDrawLabel").objectReferenceValue = advDrawLabel;
            so.FindProperty("advancedDrawCostText").objectReferenceValue = advDrawCostText;
            so.FindProperty("idleOwnedGoldText").objectReferenceValue = idleOwnedGoldText;
            so.FindProperty("idleOwnedTokenText").objectReferenceValue = idleOwnedTokenText;
            so.FindProperty("flyingCurrencyImage").objectReferenceValue = flyingCurrency;
            so.FindProperty("feedbackMessageText").objectReferenceValue = feedbackText;

            so.FindProperty("resultBarRoot").objectReferenceValue = resultBarRoot.gameObject;
            so.FindProperty("resultOwnedGoldText").objectReferenceValue = resultOwnedGoldText;
            so.FindProperty("openAllButton").objectReferenceValue = openAllBtn;
            so.FindProperty("openAllButtonImage").objectReferenceValue = openAllBtnImg;
            so.FindProperty("openAllLabel").objectReferenceValue = openAllLabel;
            so.FindProperty("drawAgainGroup").objectReferenceValue = drawAgainGroup.gameObject;
            so.FindProperty("drawAgainGoldButton").objectReferenceValue = againGoldBtn;
            so.FindProperty("drawAgainGoldButtonImage").objectReferenceValue = againGoldBtnImg;
            so.FindProperty("drawAgainGoldLabel").objectReferenceValue = againGoldLabel;
            so.FindProperty("drawAgainGoldCostText").objectReferenceValue = againGoldCostText;
            so.FindProperty("drawAgainAdvancedButton").objectReferenceValue = againAdvBtn;
            so.FindProperty("drawAgainAdvancedButtonImage").objectReferenceValue = againAdvBtnImg;
            so.FindProperty("drawAgainAdvancedLabel").objectReferenceValue = againAdvLabel;
            so.FindProperty("drawAgainAdvancedCostText").objectReferenceValue = againAdvCostText;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;

            // Assign all sprites
            so.FindProperty("shrineBackSprite").objectReferenceValue = LoadSingle("Shrine_Back.png");
            so.FindProperty("shrineFrontSprite").objectReferenceValue = LoadSingle("Shrine_Front.png");
            so.FindProperty("shrineGlowBlue").objectReferenceValue = LoadSingle("Shrine_Glow_Blue.png");
            so.FindProperty("shrineGlowPurple").objectReferenceValue = LoadSingle("Shrine_Glow_Purple.png");
            so.FindProperty("shrineGlowGold").objectReferenceValue = LoadSingle("Shrine_Glow_Gold.png");
            so.FindProperty("shrineGemBlue").objectReferenceValue = LoadSingle("Shrine_Gem_Blue.png");
            so.FindProperty("shrineGemPurple").objectReferenceValue = LoadSingle("Shrine_Gem_Purple.png");
            so.FindProperty("shrineGemGold").objectReferenceValue = LoadSingle("Shrine_Gem_Gold.png");
            so.FindProperty("shrineGemDim").objectReferenceValue = LoadSingle("Shrine_Gem_Dim.png");
            so.FindProperty("orbDimSprite").objectReferenceValue = LoadSingle("Orb_Dim.png");

            SetObjectArray(so.FindProperty("orbBlueFrames"), LoadSheet("Orb_Blue.png"));
            SetObjectArray(so.FindProperty("orbBlueHot1Frames"), LoadSheet("Orb_Blue_Hot1.png"));
            SetObjectArray(so.FindProperty("orbBlueHot2Frames"), LoadSheet("Orb_Blue_Hot2.png"));
            SetObjectArray(so.FindProperty("orbBlueHot3Frames"), LoadSheet("Orb_Blue_Hot3.png"));
            SetObjectArray(so.FindProperty("orbPurpleFrames"), LoadSheet("Orb_Purple.png"));
            SetObjectArray(so.FindProperty("orbPurpleHot1Frames"), LoadSheet("Orb_Purple_Hot1.png"));
            SetObjectArray(so.FindProperty("orbPurpleHot2Frames"), LoadSheet("Orb_Purple_Hot2.png"));
            SetObjectArray(so.FindProperty("orbPurpleHot3Frames"), LoadSheet("Orb_Purple_Hot3.png"));
            SetObjectArray(so.FindProperty("orbGoldFrames"), LoadSheet("Orb_Gold.png"));
            SetObjectArray(so.FindProperty("orbGoldHot1Frames"), LoadSheet("Orb_Gold_Hot1.png"));
            SetObjectArray(so.FindProperty("orbGoldHot2Frames"), LoadSheet("Orb_Gold_Hot2.png"));
            SetObjectArray(so.FindProperty("orbGoldHot3Frames"), LoadSheet("Orb_Gold_Hot3.png"));

            SetObjectArray(so.FindProperty("gatherFrames"), LoadSheet("Gather.png"));
            SetObjectArray(so.FindProperty("beamBlueFrames"), LoadSheet("Beam_Blue.png"));
            SetObjectArray(so.FindProperty("beamPurpleFrames"), LoadSheet("Beam_Purple.png"));
            SetObjectArray(so.FindProperty("beamGoldFrames"), LoadSheet("Beam_Gold.png"));
            SetObjectArray(so.FindProperty("shockEpicFrames"), LoadSheet("Shock_Epic.png"));
            SetObjectArray(so.FindProperty("shockLegendaryFrames"), LoadSheet("Shock_Legendary.png"));
            SetObjectArray(so.FindProperty("flecksEpicFrames"), LoadSheet("Flecks_Epic.png"));
            SetObjectArray(so.FindProperty("flecksLegendaryFrames"), LoadSheet("Flecks_Legendary.png"));
            SetObjectArray(so.FindProperty("fallBlueFrames"), LoadSheet("Fall_Blue.png"));
            SetObjectArray(so.FindProperty("fallPurpleFrames"), LoadSheet("Fall_Purple.png"));
            SetObjectArray(so.FindProperty("fallGoldFrames"), LoadSheet("Fall_Gold.png"));

            SetObjectArray(so.FindProperty("ballClosedFrames"), LoadSheet("Ball_Closed.png"));
            SetObjectArray(so.FindProperty("ballCommonFrames"), LoadSheet("Ball_Common.png"));
            SetObjectArray(so.FindProperty("ballUncommonFrames"), LoadSheet("Ball_Uncommon.png"));
            SetObjectArray(so.FindProperty("ballRareFrames"), LoadSheet("Ball_Rare.png"));
            SetObjectArray(so.FindProperty("ballEpicFrames"), LoadSheet("Ball_Epic.png"));
            SetObjectArray(so.FindProperty("ballLegendaryFrames"), LoadSheet("Ball_Legendary.png"));
            so.FindProperty("ballWhiteSprite").objectReferenceValue = LoadSingle("Ball_White.png");
            so.FindProperty("floorBlueSprite").objectReferenceValue = LoadSingle("Floor_Blue.png");
            SetObjectArray(so.FindProperty("floorRaritySprites"), new[]
            {
                LoadSingle("Floor_Common.png"), LoadSingle("Floor_Uncommon.png"), LoadSingle("Floor_Rare.png"),
                LoadSingle("Floor_Epic.png"), LoadSingle("Floor_Legendary.png")
            });
            SetObjectArray(so.FindProperty("ballGlowRaritySprites"), new[]
            {
                LoadSingle("BallGlow_Common.png"), LoadSingle("BallGlow_Uncommon.png"), LoadSingle("BallGlow_Rare.png"),
                LoadSingle("BallGlow_Epic.png"), LoadSingle("BallGlow_Legendary.png")
            });
            SetObjectArray(so.FindProperty("cardRaritySprites"), new[]
            {
                LoadSingle("Card_0.png"), LoadSingle("Card_1.png"), LoadSingle("Card_2.png"),
                LoadSingle("Card_3.png"), LoadSingle("Card_4.png")
            });
            SetObjectArray(so.FindProperty("popCommonFrames"), LoadSheet("Pop_Common.png"));
            SetObjectArray(so.FindProperty("popUncommonFrames"), LoadSheet("Pop_Uncommon.png"));
            SetObjectArray(so.FindProperty("popRareFrames"), LoadSheet("Pop_Rare.png"));

            // Existing ShopReveal* sheets + V17 OpenCharge/OpenCore sheets
            SetObjectArray(so.FindProperty("revealChargeFrames"), LoadOrderedSprites($"{RevealDir}/ShopRevealCharge.png"));
            SetObjectArray(so.FindProperty("revealEpicFrames"), LoadOrderedSprites($"{RevealDir}/ShopRevealEpic.png"));
            SetObjectArray(so.FindProperty("revealCrackFrames"), LoadOrderedSprites($"{RevealDir}/ShopRevealCrack.png"));
            SetObjectArray(so.FindProperty("revealLegendaryFrames"), LoadOrderedSprites($"{RevealDir}/ShopRevealLegendary.png"));
            SetObjectArray(so.FindProperty("openChargeEpicFrames"), LoadOrderedSprites($"{RevealDir}/OpenCharge_Epic.png"));
            SetObjectArray(so.FindProperty("openChargeLegendaryFrames"), LoadOrderedSprites($"{RevealDir}/OpenCharge_Legendary.png"));
            SetObjectArray(so.FindProperty("openCoreLegendaryFrames"), LoadOrderedSprites($"{RevealDir}/OpenCore_Legendary.png"));

            so.FindProperty("btn82Normal").objectReferenceValue = LoadSingle("btn82.png");
            so.FindProperty("btn82On").objectReferenceValue = LoadSingle("btn82_On.png");
            so.FindProperty("btn82Off").objectReferenceValue = LoadSingle("btn82_Off.png");
            so.FindProperty("btn100Normal").objectReferenceValue = LoadSingle("btn100.png");
            so.FindProperty("btn100On").objectReferenceValue = LoadSingle("btn100_On.png");
            so.FindProperty("btn100Off").objectReferenceValue = LoadSingle("btn100_Off.png");
            so.FindProperty("crystalSprite").objectReferenceValue = LoadSingle("crystal.png");
            so.FindProperty("tokenSprite").objectReferenceValue = LoadSingle("token.png");

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
            return view;
        }

        // --- UI Factory Helpers ---

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        private static RectTransform CreateStretchRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            StretchFull(rt);
            return rt;
        }

        private static Image CreateStretchImage(string name, Transform parent, Color color, bool raycast)
        {
            RectTransform rt = CreateStretchRect(name, parent);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static RectTransform CreateTopLeftRect(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static RectTransform CreateCenteredTopLeftRect(string name, Transform parent, Vector2 centerPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centerPos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static Image CreateTopLeftImage(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite, bool raycast)
        {
            RectTransform rt = CreateTopLeftRect(name, parent, pos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = raycast;
            return img;
        }

        private static Image CreateCenteredTopLeftImage(string name, Transform parent, Vector2 centerPos, Vector2 size, Sprite sprite, bool raycast)
        {
            RectTransform rt = CreateCenteredTopLeftRect(name, parent, centerPos, size);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = raycast;
            return img;
        }

        private static Image CreateCenteredRectImage(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            img.raycastTarget = raycast;
            return img;
        }

        private static Button CreateSpriteButton(string name, Transform parent, Vector2 pos, Vector2 size, Sprite sprite, out Image image)
        {
            image = CreateTopLeftImage(name, parent, pos, size, sprite, true);
            Button btn = image.gameObject.AddComponent<Button>();
            btn.targetGraphic = image;
            btn.transition = Selectable.Transition.None;
            return btn;
        }

        private static TextMeshProUGUI CreateMidlineLeftText(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box, string initial)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            rt.localScale = Vector3.one;
            TextMeshProUGUI txt = go.AddComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            txt.text = initial;
            return txt;
        }

        private static TextMeshProUGUI CreateMidlineRightText(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box, string initial)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            rt.localScale = Vector3.one;
            TextMeshProUGUI txt = go.AddComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = TextAlignmentOptions.MidlineRight;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            txt.text = initial;
            return txt;
        }

        private static TextMeshProUGUI CreateCenteredTopLeftText(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box, string initial)
        {
            RectTransform rt = CreateCenteredTopLeftRect(name, parent, pos, box);
            TextMeshProUGUI txt = rt.gameObject.AddComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = TextAlignmentOptions.Center;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            txt.text = initial;
            return txt;
        }

        private static TextMeshProUGUI CreateCenteredRectText(string name, Transform parent, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box, string initial)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            rt.localScale = Vector3.one;
            TextMeshProUGUI txt = go.AddComponent<TextMeshProUGUI>();
            txt.font = font;
            txt.fontSize = size;
            txt.color = color;
            txt.alignment = TextAlignmentOptions.Center;
            txt.enableWordWrapping = false;
            txt.raycastTarget = false;
            txt.text = initial;
            return txt;
        }

        private static void SetObjectArray<T>(SerializedProperty prop, T[] items) where T : Object
        {
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
