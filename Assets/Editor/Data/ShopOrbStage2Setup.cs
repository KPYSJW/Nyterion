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
    [InitializeOnLoad]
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

        static ShopOrbStage2Setup()
        {
            EditorApplication.update += ProcessRequests;
        }

        private static void ProcessRequests()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(OutputDir + "/stage2-build.request"))
            {
                File.Delete(OutputDir + "/stage2-build.request");
                Directory.CreateDirectory(OutputDir);
                try
                {
                    ImportOrbArtAndBuildScene();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(OutputDir + "/stage2-build.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(OutputDir + "/stage2-verify.request"))
            {
                File.Delete(OutputDir + "/stage2-verify.request");
                Directory.CreateDirectory(OutputDir);
                try
                {
                    VerifyStage2AndCapture();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(OutputDir + "/stage2-verify.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }
        }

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

                File.WriteAllText(
                    OutputDir + "/stage2-build.txt",
                    $"PASS PNG {pngs.Length}종(시트 {slicedSheets}종) 임포트, OrbShopRoot 구성, 기존 상점 자식 {disabledLegacyCount}개 비활성화, GameScene 저장 완료",
                    Encoding.UTF8);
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

        [MenuItem("Tools/Nytherion/Shop/2단계 화면·연출 검증 및 비교 캡처")]
        public static void VerifyStage2AndCapture()
        {
            Directory.CreateDirectory(OutputDir);
            AssetDatabase.ImportAsset("Assets/Nytherion/Data/ScriptableObjects/Progression/MilestoneDatabase.asset",
                ImportAssetOptions.ForceUpdate);
            var report = new List<string>();

            Scene activeScene = SceneManager.GetActiveScene();
            int activeRootCountBefore = activeScene.IsValid() ? activeScene.rootCount : 0;

            GameSceneUIRefs sceneRefs = activeScene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
            Require(sceneRefs != null && sceneRefs.ShopOrbPresentationView != null,
                "GameScene에 ShopOrbPresentationView가 구성되지 않았습니다.");

            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
            Require(database != null, "ItemDatabaseSO 로드 실패");
            List<WeaponData> weapons = database.allItems.OfType<WeaponData>().Where(w => w.IsRuntimeAvailable).ToList();
            Require(weapons.Count >= 5, "사용 가능한 무기 데이터가 5개 미만입니다.");

            Scene preview = EditorSceneManager.NewPreviewScene();
            RenderTexture rt = null;
            Texture2D tex = null;
            var tempClones = new List<EquipmentData>();

            try
            {
                // Preview Camera + 1920x1080 ScreenSpaceCamera Canvas
                GameObject camGo = new GameObject("ShopOrbVerifyCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, preview);
                Camera cam = camGo.GetComponent<Camera>();
                cam.scene = preview;
                cam.enabled = false;
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.transform.position = new Vector3(0f, 0f, -10f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(24, 28, 36, 255);
                rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

                GameObject canvasGo = new GameObject("ShopOrbVerifyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                GameObject cloneGo = Object.Instantiate(sceneRefs.ShopOrbPresentationView.gameObject, canvasGo.transform);
                cloneGo.SetActive(true);
                ShopOrbPresentationView view = cloneGo.GetComponent<ShopOrbPresentationView>();
                typeof(ShopOrbPresentationView).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(view, null);

                // 시안 검증 대상 4종(대검·고드름·황혼·잔향) + 1종 찾기
                WeaponData FindWeapon(params string[] tokens)
                {
                    foreach (string tk in tokens)
                    {
                        WeaponData found = weapons.FirstOrDefault(w =>
                            (w.name != null && w.name.IndexOf(tk, StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (w.itemName_KR != null && w.itemName_KR.IndexOf(tk, StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (w.itemName_EN != null && w.itemName_EN.IndexOf(tk, StringComparison.OrdinalIgnoreCase) >= 0));
                        if (found != null) return found;
                    }
                    return weapons[0];
                }

                WeaponData wCrimson = FindWeapon("CrimsonLotus", "홍련");
                WeaponData wGreatSword = FindWeapon("GreatSword", "대검");
                WeaponData wIcicle = FindWeapon("Icicle", "고드름");
                WeaponData wSunfall = FindWeapon("Sunfall", "황혼");
                WeaponData wAfterglow = FindWeapon("Afterglow", "잔향");

                WeaponData[] showcaseWeapons = { wCrimson, wGreatSword, wIcicle, wSunfall, wAfterglow };

                // 테스트용 3세트 생성 (Blue<=Rare, Purple=Epic, Gold=Legendary)
                EquipmentData[] MakeBatch(Rarity[] rarities)
                {
                    var arr = new EquipmentData[5];
                    for (int i = 0; i < 5; i++)
                    {
                        WeaponData c = Object.Instantiate(showcaseWeapons[i % showcaseWeapons.Length]);
                        c.ApplyRarityStats(rarities[i]);
                        tempClones.Add(c);
                        arr[i] = c;
                    }
                    return arr;
                }

                EquipmentData[] lowBatch = MakeBatch(new[] { Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Uncommon, Rarity.Common });
                EquipmentData[] epicBatch = MakeBatch(new[] { Rarity.Common, Rarity.Epic, Rarity.Rare, Rarity.Uncommon, Rarity.Common });
                EquipmentData[] legBatch = MakeBatch(new[] { Rarity.Rare, Rarity.Legendary, Rarity.Uncommon, Rarity.Epic, Rarity.Common });

                // 1) 대기 / 골드 부족 / 빈칸 부족 캡처
                view.ResetToIdle();
                view.SetEconomySnapshot(1240, 3, 300, 1, true);
                view.EvaluateAtTimeForVerification(0.2f);
                CaptureToFile(cam, rt, tex, OutputDir + "/unity_idle.png");

                view.ResetToIdle();
                view.SetEconomySnapshot(120, 3, 300, 1, true);
                view.ShowFeedback(ShopOrbPresentationView.GetInsufficientGoldMessage());
                view.EvaluateAtTimeForVerification(0.2f);
                CaptureToFile(cam, rt, tex, OutputDir + "/unity_no_gold.png");

                view.ResetToIdle();
                view.SetEconomySnapshot(1240, 3, 300, 1, false);
                view.ShowFeedback(ShopOrbPresentationView.GetBagFullMessage());
                view.EvaluateAtTimeForVerification(0.2f);
                CaptureToFile(cam, rt, tex, OutputDir + "/unity_bag_full.png");

                // 2) 터지기 전 상태가 등급과 무관하게 완전히 같은지 검증 (t = 2.70s)
                var soView = new SerializedObject(view);
                Image bigOrbImg = (Image)soView.FindProperty("bigOrbImage").objectReferenceValue;
                Image gemImg = (Image)soView.FindProperty("shrineGemImage").objectReferenceValue;
                Image beamImg = (Image)soView.FindProperty("beamImage").objectReferenceValue;
                Image shockImg = (Image)soView.FindProperty("shockImage").objectReferenceValue;
                Image flecksImg = (Image)soView.FindProperty("flecksImage").objectReferenceValue;

                view.SetEconomySnapshot(940, 3, 350, 1, true);
                view.StartDrawPresentation(lowBatch, false);
                view.EvaluateAtTimeForVerification(2.70f);
                Sprite lowOrb270 = bigOrbImg.sprite;
                Sprite lowGem270 = gemImg.sprite;
                Require(!beamImg.enabled && !shockImg.enabled && !flecksImg.enabled, "터지기 전에 Beam/Shock/Flecks가 활성화됨");

                view.StartDrawPresentation(epicBatch, false);
                view.EvaluateAtTimeForVerification(2.70f);
                Require(bigOrbImg.sprite == lowOrb270 && gemImg.sprite == lowGem270 && !shockImg.enabled,
                    "터지기 전(2.70s) 영웅 상태가 일반과 다릅니다.");

                view.StartDrawPresentation(legBatch, false);
                view.EvaluateAtTimeForVerification(2.70f);
                Require(bigOrbImg.sprite == lowOrb270 && gemImg.sprite == lowGem270 && !shockImg.enabled,
                    "터지기 전(2.70s) 전설 상태가 일반과 다릅니다.");
                CaptureToFile(cam, rt, tex, OutputDir + "/unity_gather.png");
                report.Add("PASS 터지기 전 동일성: t=2.70s 파랑/보라/금 큰 구슬·보석·모으기 완전 일치, Beam/Shock/Flecks 비활성");

                // 3) 세 색(파랑/보라/금) 터지는 시점(u=2.9s) 및 프레임 순서 검증
                view.StartDrawPresentation(lowBatch, false);
                view.EvaluateAtTimeForVerification(3.00f);
                Require(beamImg.enabled && beamImg.sprite.name.StartsWith("Beam_Blue_") && !shockImg.enabled && !flecksImg.enabled,
                    "파랑 터짐 상태 불일치");

                view.StartDrawPresentation(epicBatch, false);
                view.EvaluateAtTimeForVerification(3.00f);
                Require(beamImg.enabled && beamImg.sprite.name.StartsWith("Beam_Purple_") &&
                        shockImg.enabled && shockImg.sprite.name.StartsWith("Shock_Epic_") &&
                        flecksImg.enabled && flecksImg.sprite.name.StartsWith("Flecks_Epic_"),
                    "보라 터짐 상태 불일치");

                view.StartDrawPresentation(legBatch, false);
                view.EvaluateAtTimeForVerification(3.00f);
                Require(beamImg.enabled && beamImg.sprite.name.StartsWith("Beam_Gold_") &&
                        shockImg.enabled && shockImg.sprite.name.StartsWith("Shock_Legendary_") &&
                        flecksImg.enabled && flecksImg.sprite.name.StartsWith("Flecks_Legendary_"),
                    "금 터짐 상태 불일치");
                CaptureToFile(cam, rt, tex, OutputDir + "/unity_legendary_burst.png");
                report.Add("PASS 세 색 터짐: t=3.00s Blue(Beam_Blue/Shock없음), Purple(Beam_Purple/Shock_Epic/Flecks_Epic), Gold(Beam_Gold/Shock_Legendary/Flecks_Legendary)");

                // 4) 구슬 5개 상태 캡처 & 건너뛰기 검증
                view.StartDrawPresentation(legBatch, false);
                view.EvaluateAtTimeForVerification(2.50f);
                Require(view.State == ShopOrbState.Drawing, "Drawing 상태 아님");
                view.HandleSkipClicked();
                Require(view.State == ShopOrbState.OrbsReady, "뽑기 연출 건너뛰기 실패");
                // 같은 프레임 건너뛰기 클릭이 구슬이나 전체 열기 버튼까지 누르지 않는지 검증
                view.HandleSlotPointerClick(0);
                view.HandleOpenAllClicked();
                Require(view.State == ShopOrbState.OrbsReady && !view.IsSlotOpened(0),
                    "건너뛰기 직후 같은 프레임 클릭 차단 실패");
                CaptureToFile(cam, rt, tex, OutputDir + "/unity_orbs5.png");

                // 다음 프레임 진행 후 하나씩 열기 + 전체 열기 + 열기 중 건너뛰기 + 모두 열림 캡처
                view.StepSimulation(0.05f);
                view.OpenSingleSlot(0);
                Require(view.State == ShopOrbState.Opening, "단일 열기 상태 전환 실패");
                view.StepSimulation(1.0f);
                Require(view.IsSlotOpened(0) && view.IsSlotCardVisible(0), "낮은 등급 단일 열기 완료 실패");

                view.HandleOpenAllClicked();
                Require(view.State == ShopOrbState.Opening, "전체 열기 상태 전환 실패");
                view.HandleSkipClicked();
                Require(view.State == ShopOrbState.AllOpened, "열기 중 건너뛰기 -> 모두 열림 전환 실패");
                for (int i = 0; i < 5; i++)
                {
                    Require(view.IsSlotOpened(i) && view.IsSlotCardVisible(i), $"슬롯 {i} 카드 미공개");
                }
                CaptureToFile(cam, rt, tex, OutputDir + "/unity_all_opened.png");
                report.Add("PASS 상태·건너뛰기·열기: Drawing->건너뛰기->OrbsReady, 단일 열기, 전체 열기->건너뛰기->AllOpened 확인");

                // 5-B) 열린 카드 FixedScaleItemIcon 검증 (대검/고드름/황혼/잔향 2배·중앙 정렬·<=140px·매 프레임 재계산 없음)
                SerializedProperty slotsProp = soView.FindProperty("slots");
                var iconSummary = new StringBuilder();
                for (int i = 0; i < 5; i++)
                {
                    Image cardIcon = (Image)slotsProp.GetArrayElementAtIndex(i).FindPropertyRelative("cardIconImage").objectReferenceValue;
                    FixedScaleItemIcon fixedIcon = cardIcon.GetComponent<FixedScaleItemIcon>();
                    Require(fixedIcon != null && fixedIcon.enabled, $"슬롯 {i} FixedScaleItemIcon 미적용");
                    Require(fixedIcon.LastVisibleSizePx.x <= ShopOrbPresentationView.CardIconMaxVisiblePx + 0.5f &&
                            fixedIcon.LastVisibleSizePx.y <= ShopOrbPresentationView.CardIconMaxVisiblePx + 0.5f,
                        $"슬롯 {i} 아이콘 크기 상한 초과: {fixedIcon.LastVisibleSizePx}");
                    Require(Mathf.Abs(fixedIcon.LastAppliedScale - 2f) < 0.01f,
                        $"슬롯 {i}({legBatch[i].itemName}) 배율 2배 불일치: {fixedIcon.LastAppliedScale}");
                    iconSummary.Append($"{legBatch[i].itemName}(scale={fixedIcon.LastAppliedScale:F1}, vis={fixedIcon.LastVisibleSizePx.x:F0}x{fixedIcon.LastVisibleSizePx.y:F0}) ");
                }
                int applyCountBeforeExtraFrames = view.CardIconApplyCount;
                for (int k = 0; k < 5; k++) view.StepSimulation(0.05f);
                Require(view.CardIconApplyCount == applyCountBeforeExtraFrames,
                    $"카드 아이콘이 매 프레임 불필요하게 재계산됨: {applyCountBeforeExtraFrames} -> {view.CardIconApplyCount}");
                report.Add("PASS 카드 아이콘 FixedScaleItemIcon: " + iconSummary.ToString().Trim() + ", 추가 프레임 재계산 0회");

                // 5-C) 마우스 아래 열린 카드 툴팁 자동 검증 (낮은 등급 단일 열기, 전설 열기, 전체 열기, 건너뛰기, 닫기)
                // (1) 낮은 등급 단일 열기
                view.StartDrawPresentation(legBatch, false);
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                view.HandleSlotPointerEnter(0); // Rare
                Require(view.TooltipShownSlotIndex == -1, "열기 전 구슬 호버에서 툴팁이 뜨면 안 됨");
                view.OpenSingleSlot(0);
                view.StepSimulation(0.15f);
                Require(view.TooltipShownSlotIndex == -1, "낮은 등급 카드 공개 전 툴팁이 뜨면 안 됨");
                int showCountBeforeLow = view.TooltipShowCount;
                view.StepSimulation(0.25f); // 0.40s >= LowCardShow(0.30s)
                Require(view.TooltipShownSlotIndex == 0 && view.ActiveTooltipEquipment == legBatch[0] &&
                        view.TooltipShowCount == showCountBeforeLow + 1,
                    $"낮은 등급 단일 열기 후 툴팁 미표시: idx={view.TooltipShownSlotIndex}");
                view.StepSimulation(0.2f);
                Require(view.TooltipShowCount == showCountBeforeLow + 1, "낮은 등급 툴팁이 매 프레임 중복 호출됨");
                view.HandleSlotPointerExit(0);
                Require(view.TooltipShownSlotIndex == -1, "포인터 이탈 후 툴팁 미숨김");

                // (2) 전설 단일 열기: 공개 덮개 동안 미표시 -> 덮개 종료 후(3.35s) 1회 표시
                view.HandleSlotPointerEnter(1); // Legendary
                view.OpenSingleSlot(1);
                view.StepSimulation(2.30f); // 2.35s 전: 카드·툴팁 모두 숨김
                Require(!view.IsSlotCardVisible(1) && view.TooltipShownSlotIndex == -1, "전설 2.35s 전 카드 또는 툴팁이 표시되었습니다.");
                view.StepSimulation(0.20f); // 2.50s: 카드 보이지만 HighReveal 덮개 활성 중
                Require(view.TooltipShownSlotIndex == -1, "전설 공개 덮개 활성 중 툴팁이 떴습니다.");
                int showCountBeforeLeg = view.TooltipShowCount;
                view.StepSimulation(0.95f); // 3.45s > Legendary CompleteTime(3.35s)
                Require(view.TooltipShownSlotIndex == 1 && view.ActiveTooltipEquipment == legBatch[1] &&
                        view.TooltipShowCount == showCountBeforeLeg + 1,
                    $"전설 덮개 종료 후 툴팁 미표시: idx={view.TooltipShownSlotIndex}");
                view.HandleSlotPointerExit(1);
                Require(view.TooltipShownSlotIndex == -1, "전설 포인터 이탈 후 툴팁 미숨김");

                // (3) 전체 열기: 포인터 아래 카드 하나만 뜸
                view.StartDrawPresentation(legBatch, false);
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                view.HandleSlotPointerEnter(2); // Uncommon
                view.HandleOpenAllClicked();
                view.StepSimulation(1.50f); // 고등급 덮개 진행 중 -> 숨김 유지
                Require(view.TooltipShownSlotIndex == -1, "전체 열기 중 고등급 덮개 활성 시 툴팁이 떴습니다.");
                view.StepSimulation(2.50f); // 4.00s > 전체 완료 -> 슬롯 2 하나만 표시
                Require(view.TooltipShownSlotIndex == 2 && view.ActiveTooltipEquipment == legBatch[2],
                    $"전체 열기 완료 후 포인터 아래 카드 툴팁 불일치: idx={view.TooltipShownSlotIndex}");

                // (4) 전설 열기 중 건너뛰기 -> 즉시 표시
                view.StartDrawPresentation(legBatch, false);
                Require(view.TooltipShownSlotIndex == -1, "다시 뽑기 시작 시 툴팁 미숨김");
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                view.HandleSlotPointerEnter(1); // Legendary
                view.OpenSingleSlot(1);
                view.StepSimulation(0.50f);
                Require(view.TooltipShownSlotIndex == -1, "건너뛰기 전 전설 공개 중 툴팁이 떴습니다.");
                view.HandleSkipClicked();
                Require(view.TooltipShownSlotIndex == 1 && view.ActiveTooltipEquipment == legBatch[1],
                    $"전설 공개 건너뛰기 후 툴팁 미표시: idx={view.TooltipShownSlotIndex}");

                // (5) 닫기(Cleanup) -> 숨김
                view.Cleanup();
                Require(view.TooltipShownSlotIndex == -1 && view.ActiveTooltipEquipment == null,
                    "닫기(Cleanup) 시 툴팁 미숨김");
                report.Add("PASS 호버 툴팁: 낮은 등급 단일 열기·전설 열기(덮개 종료 후)·전체 열기(포인터 카드 1개)·건너뛰기·이탈/다시뽑기/닫기 모두 통과");

                // 6) 여는 도중 닫고 다시 열기 -> 정리 및 대기 상태 복귀
                view.StartDrawPresentation(legBatch, false);
                view.HandleSkipClicked();
                view.OpenSingleSlot(1); // 전설 열기 도중
                view.StepSimulation(0.5f);
                view.Cleanup();
                view.ResetToIdle();
                Require(view.State == ShopOrbState.Idle &&
                        ((RectTransform)soView.FindProperty("shakeRoot").objectReferenceValue).anchoredPosition == Vector2.zero &&
                        !((GameObject)soView.FindProperty("highRevealRoot").objectReferenceValue).activeSelf,
                    "여는 도중 닫기/재오픈 정리 실패");
                report.Add("PASS 닫기·재오픈 정리: 전설 공개 도중 Cleanup/ResetToIdle 시 Idle 복귀, 흔들림·오버레이 정리 확인");

                // 7) 한국어 / 영어 문구 넘침 검증
                VerifyTextFitInLanguage(view, SupportedLanguage.Korean, legBatch);
                VerifyTextFitInLanguage(view, SupportedLanguage.English, legBatch);
                LocalizationText.NotifyLocaleChanged();
                report.Add("PASS 한국어/영어 문구 폭: 단추 5종 및 카드 이름 칸 넘침 없음");

                // 8) 활성 씬 격리 확인
                int activeRootCountAfter = activeScene.IsValid() ? activeScene.rootCount : 0;
                Require(activeRootCountBefore == activeRootCountAfter,
                    $"활성 씬 루트 수 변경됨: {activeRootCountBefore} -> {activeRootCountAfter}");
                report.Add($"PASS 활성 씬 격리: 루트 수 유지 ({activeRootCountBefore})");

                File.WriteAllLines(OutputDir + "/stage2-verify.txt", report, Encoding.UTF8);
                Debug.Log("[ShopOrbStage2Setup] 2단계 검증 PASS\n" + string.Join("\n", report));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (tex != null) Object.DestroyImmediate(tex);
                foreach (var c in tempClones) if (c != null) Object.DestroyImmediate(c);
            }
        }

        private static void VerifyTextFitInLanguage(ShopOrbPresentationView view, SupportedLanguage lang, EquipmentData[] batch)
        {
            LocalizationText.SetTemporaryLanguage(lang);
            view.RefreshLocalizedTexts();
            var so = new SerializedObject(view);
            CheckTextNotOverflowing((TextMeshProUGUI)so.FindProperty("goldDrawLabel").objectReferenceValue, 190f, lang + " goldDrawLabel");
            CheckTextNotOverflowing((TextMeshProUGUI)so.FindProperty("advancedDrawLabel").objectReferenceValue, 220f, lang + " advancedDrawLabel");
            CheckTextNotOverflowing((TextMeshProUGUI)so.FindProperty("openAllLabel").objectReferenceValue, 460f, lang + " openAllLabel");
            CheckTextNotOverflowing((TextMeshProUGUI)so.FindProperty("drawAgainGoldLabel").objectReferenceValue, 190f, lang + " drawAgainGoldLabel");
            CheckTextNotOverflowing((TextMeshProUGUI)so.FindProperty("drawAgainAdvancedLabel").objectReferenceValue, 220f, lang + " drawAgainAdvancedLabel");

            view.StartDrawPresentation(batch, false);
            view.HandleSkipClicked();
            view.StepSimulation(0.05f);
            view.HandleOpenAllClicked();
            view.HandleSkipClicked();
            SerializedProperty slotsProp = so.FindProperty("slots");
            for (int i = 0; i < 5; i++)
            {
                TextMeshProUGUI nameText = (TextMeshProUGUI)slotsProp.GetArrayElementAtIndex(i).FindPropertyRelative("nameText").objectReferenceValue;
                CheckTextNotOverflowing(nameText, 250f, $"{lang} slot[{i}].nameText ({nameText.text})");
            }
        }

        private static void CheckTextNotOverflowing(TextMeshProUGUI text, float maxWidth, string label)
        {
            Require(text != null && !string.IsNullOrEmpty(text.text), $"{label} 텍스트 비어있음");
            float pref = text.GetPreferredValues(text.text).x;
            Require(pref <= maxWidth + 2f, $"{label} 폭 초과: {pref:F1} > {maxWidth:F1} (fontSize={text.fontSize})");
        }

        private static void CaptureToFile(Camera cam, RenderTexture rt, Texture2D tex, string path)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prev;
            }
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
