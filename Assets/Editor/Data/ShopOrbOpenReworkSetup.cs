using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Nytherion.Core.Enums;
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
    public static class ShopOrbOpenReworkSetup
    {
        private const string RevealDir = "Assets/Nytherion/Art/UI/Shop/Reveal";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";

        private static readonly (string fileName, int expectedFrames)[] NewSheets =
        {
            ("OpenCharge_Epic.png", 24),
            ("OpenCharge_Legendary.png", 30),
            ("OpenCore_Legendary.png", 14),
        };

        [MenuItem("Tools/Nytherion/Shop/9번 영웅·전설 구슬 열기 연출 증분 적용")]
        public static void ApplyIncremental()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var log = new List<string>();

            // 1. 시트 3장 임포트·슬라이스 (97x97, 한 줄 8칸, Point, 무압축, 피벗 중심, 빈 칸 미생성)
            var loadedSheets = new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (fileName, count) in NewSheets)
            {
                string path = $"{RevealDir}/{fileName}";
                Sprite[] frames = SliceGridNonEmpty(path, 97, 97, 8, count);
                if (frames.Length != count || frames.Any(f => f == null))
                {
                    throw new InvalidOperationException($"{fileName} 슬라이스 개수 불일치: {frames.Length}/{count}");
                }
                loadedSheets[fileName] = frames;
                log.Add($"PASS {fileName}: {frames.Length}f (97x97, 8/row, Point, 무압축, 중심 피벗)");
            }
            AssetDatabase.SaveAssets();

            // 2. GameScene의 기존 HighRevealOverlay 아래에 필요한 층/Image와 참조만 증분 추가 (중복 방지)
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded)
            {
                scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                GameSceneUIRefs refs = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
                if (refs == null || refs.ShopOrbPresentationView == null)
                {
                    throw new InvalidOperationException("GameScene에서 ShopOrbPresentationView를 찾을 수 없습니다.");
                }

                ShopOrbPresentationView view = refs.ShopOrbPresentationView;
                EnsureHighRevealOverlayLayers(view, loadedSheets);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                {
                    throw new InvalidOperationException("GameScene 저장 실패");
                }
                log.Add("PASS GameScene HighRevealOverlay 증분 갱신(Dimmer->ChargeLayer->CardLayer->BurstLayer->CoreLayer) 및 참조 연결 완료");
            }
            finally
            {
                if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            Debug.Log("[ShopOrbOpenReworkSetup] 9번 영웅·전설 구슬 열기 연출 증분 적용 완료");
        }

        [MenuItem("Tools/Nytherion/Shop/9번 영웅·전설 폭발 시트 배열만 재연결")]
        public static void RewireBurstArraysOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Sprite[] epicBurst = ShopOrbStage2Setup.LoadOrderedSprites($"{RevealDir}/ShopRevealEpic.png");
            Sprite[] legBurst = ShopOrbStage2Setup.LoadOrderedSprites($"{RevealDir}/ShopRevealLegendary.png");
            if (epicBurst.Length == 0 || legBurst.Length == 0)
            {
                throw new InvalidOperationException("ShopRevealEpic 또는 ShopRevealLegendary 스프라이트를 로드할 수 없습니다.");
            }

            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded)
            {
                scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                GameSceneUIRefs refs = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
                if (refs == null || refs.ShopOrbPresentationView == null)
                {
                    throw new InvalidOperationException("GameScene에서 ShopOrbPresentationView를 찾을 수 없습니다.");
                }

                ShopOrbPresentationView view = refs.ShopOrbPresentationView;
                var so = new SerializedObject(view);
                SetObjectArray(so.FindProperty("revealEpicFrames"), epicBurst);
                SetObjectArray(so.FindProperty("revealLegendaryFrames"), legBurst);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(view);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                {
                    throw new InvalidOperationException("GameScene 저장 실패");
                }

                Debug.Log("[ShopOrbOpenReworkSetup] revealEpicFrames / revealLegendaryFrames 정수 정렬 재연결 완료");
            }
            finally
            {
                if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void EnsureHighRevealOverlayLayers(ShopOrbPresentationView view, Dictionary<string, Sprite[]> sheets)
        {
            const float D = ShopOrbPresentationView.DotScale;
            const float R = ShopOrbPresentationView.RevealScale;

            var so = new SerializedObject(view);
            GameObject highRevealGo = so.FindProperty("highRevealRoot").objectReferenceValue as GameObject;
            if (highRevealGo == null) throw new InvalidOperationException("highRevealRoot가 비어 있습니다.");

            Transform root = highRevealGo.transform;
            Transform dimmerTf = root.Find("Dimmer");
            if (dimmerTf == null) throw new InvalidOperationException("HighRevealOverlay/Dimmer를 찾을 수 없습니다.");

            RectTransform chargeLayer = EnsureStretchLayer(root, "ChargeLayer");
            RectTransform cardLayer = EnsureStretchLayer(root, "CardLayer");
            RectTransform burstLayer = EnsureStretchLayer(root, "BurstLayer");
            RectTransform coreLayer = EnsureStretchLayer(root, "CoreLayer");

            // 층 순서 고정: Dimmer(0) -> ChargeLayer(1) -> CardLayer(2) -> BurstLayer(3) -> CoreLayer(4)
            dimmerTf.SetSiblingIndex(0);
            chargeLayer.SetSiblingIndex(1);
            cardLayer.SetSiblingIndex(2);
            burstLayer.SetSiblingIndex(3);
            coreLayer.SetSiblingIndex(4);

            SerializedProperty chargeProp = so.FindProperty("highRevealChargeImages");
            SerializedProperty orbProp = so.FindProperty("highRevealOrbImages");
            SerializedProperty fgProp = so.FindProperty("highRevealForegroundImages");

            var cardRoots = new RectTransform[ShopOrbPresentationView.SlotCount];
            var cardBgs = new Image[ShopOrbPresentationView.SlotCount];
            var cardIcons = new Image[ShopOrbPresentationView.SlotCount];
            var cores = new Image[ShopOrbPresentationView.SlotCount];

            for (int i = 0; i < ShopOrbPresentationView.SlotCount; i++)
            {
                int cx = ShopOrbPresentationView.SmallOrbCenterDotsX[i];
                int cy = ShopOrbPresentationView.SmallOrbCenterDotY;
                Vector2 center = new Vector2(cx * D + 4f, -(cy * D + 4f));

                // 기존 Charge_i, Orb_i를 ChargeLayer로 이동 (중복 생성 없음)
                Image chImg = i < chargeProp.arraySize ? chargeProp.GetArrayElementAtIndex(i).objectReferenceValue as Image : null;
                if (chImg != null)
                {
                    chImg.transform.SetParent(chargeLayer, false);
                    chImg.rectTransform.anchoredPosition = center;
                    chImg.enabled = false;
                }

                Image orbImg = i < orbProp.arraySize ? orbProp.GetArrayElementAtIndex(i).objectReferenceValue as Image : null;
                if (orbImg != null)
                {
                    orbImg.transform.SetParent(chargeLayer, false);
                    orbImg.enabled = false;
                }

                // 기존 Foreground_i를 BurstLayer로 이동
                Image fgImg = i < fgProp.arraySize ? fgProp.GetArrayElementAtIndex(i).objectReferenceValue as Image : null;
                if (fgImg != null)
                {
                    fgImg.transform.SetParent(burstLayer, false);
                    fgImg.rectTransform.anchoredPosition = center;
                    fgImg.enabled = false;
                }

                // RevealCard_i (CardLayer 아래, 중복 방지)
                Transform existingCard = cardLayer.Find($"RevealCard_{i}");
                RectTransform cardRoot;
                if (existingCard == null)
                {
                    var cardGo = new GameObject($"RevealCard_{i}", typeof(RectTransform));
                    cardGo.layer = 5;
                    cardRoot = cardGo.GetComponent<RectTransform>();
                    cardRoot.SetParent(cardLayer, false);
                }
                else
                {
                    cardRoot = existingCard as RectTransform;
                }
                ConfigureCenteredTopLeft(cardRoot, center, new Vector2(180f, 225f));

                Image cardBg = EnsureChildImage(cardRoot, "CardBg", stretch: true, size: Vector2.zero);
                cardBg.color = Color.white;
                cardBg.raycastTarget = false;

                Image cardIcon = EnsureChildImage(cardRoot, "CardIcon", stretch: false, size: new Vector2(96f, 96f));
                cardIcon.color = Color.white;
                cardIcon.preserveAspect = true;
                cardIcon.raycastTarget = false;

                cardRoot.gameObject.SetActive(false);
                cardRoots[i] = cardRoot;
                cardBgs[i] = cardBg;
                cardIcons[i] = cardIcon;

                // Core_i (CoreLayer 아래, 중복 방지)
                Transform existingCore = coreLayer.Find($"Core_{i}");
                Image coreImg;
                if (existingCore == null)
                {
                    var coreGo = new GameObject($"Core_{i}", typeof(RectTransform), typeof(Image));
                    coreGo.layer = 5;
                    RectTransform rt = coreGo.GetComponent<RectTransform>();
                    rt.SetParent(coreLayer, false);
                    coreImg = coreGo.GetComponent<Image>();
                }
                else
                {
                    coreImg = existingCore.GetComponent<Image>();
                }
                ConfigureCenteredTopLeft(coreImg.rectTransform, center, new Vector2(97f * R, 97f * R));
                coreImg.color = Color.white;
                coreImg.raycastTarget = false;
                coreImg.enabled = false;
                cores[i] = coreImg;
            }

            SetObjectArray(so.FindProperty("highRevealCardRoots"), cardRoots);
            SetObjectArray(so.FindProperty("highRevealCardBgImages"), cardBgs);
            SetObjectArray(so.FindProperty("highRevealCardIconImages"), cardIcons);
            SetObjectArray(so.FindProperty("highRevealCoreImages"), cores);
            SetObjectArray(so.FindProperty("revealEpicFrames"), ShopOrbStage2Setup.LoadOrderedSprites($"{RevealDir}/ShopRevealEpic.png"));
            SetObjectArray(so.FindProperty("revealLegendaryFrames"), ShopOrbStage2Setup.LoadOrderedSprites($"{RevealDir}/ShopRevealLegendary.png"));
            SetObjectArray(so.FindProperty("openChargeEpicFrames"), sheets["OpenCharge_Epic.png"]);
            SetObjectArray(so.FindProperty("openChargeLegendaryFrames"), sheets["OpenCharge_Legendary.png"]);
            SetObjectArray(so.FindProperty("openCoreLegendaryFrames"), sheets["OpenCore_Legendary.png"]);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(view);
        }

        private static Sprite[] SliceGridNonEmpty(string path, int cellW, int cellH, int colsPerRow, int expectedCount)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("TextureImporter 없음: " + path);

            byte[] bytes = File.ReadAllBytes(path);
            Texture2D rawTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(rawTex, bytes, false))
                    throw new InvalidOperationException("PNG 로드 실패: " + path);

                int cols = rawTex.width / cellW;
                int rows = rawTex.height / cellH;
                if (cols != colsPerRow)
                {
                    throw new InvalidOperationException($"{path} 가로 칸 수 불일치: {cols} != {colsPerRow}");
                }
                Color32[] pixels = rawTex.GetPixels32();
                string baseName = Path.GetFileNameWithoutExtension(path);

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
                ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                SpriteRect[] previous = provider.GetSpriteRects();

                var rects = new List<SpriteRect>();
                int idx = 0;
                for (int r = 0; r < rows && idx < expectedCount; r++)
                {
                    int unityY = rawTex.height - (r + 1) * cellH;
                    for (int c = 0; c < cols && idx < expectedCount; c++)
                    {
                        int unityX = c * cellW;
                        if (HasNonTransparent(pixels, rawTex.width, unityX, unityY, cellW, cellH))
                        {
                            string sliceName = $"{baseName}_{idx:D2}";
                            SpriteRect existing = previous.FirstOrDefault(v => v.name == sliceName);
                            rects.Add(new SpriteRect
                            {
                                name = sliceName,
                                rect = new Rect(unityX, unityY, cellW, cellH),
                                alignment = SpriteAlignment.Center,
                                pivot = new Vector2(0.5f, 0.5f),
                                spriteID = existing != null ? existing.spriteID : GUID.Generate()
                            });
                        }
                        idx++;
                    }
                }

                provider.SetSpriteRects(rects.ToArray());
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                    rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
                provider.Apply();
                importer.SaveAndReimport();

                return ShopOrbStage2Setup.LoadOrderedSprites(path);
            }
            finally
            {
                Object.DestroyImmediate(rawTex);
            }
        }

        private static bool HasNonTransparent(Color32[] pixels, int texWidth, int startX, int startY, int w, int h)
        {
            for (int y = startY; y < startY + h; y++)
            {
                int row = y * texWidth;
                for (int x = startX; x < startX + w; x++)
                {
                    if (pixels[row + x].a > 0) return true;
                }
            }
            return false;
        }

        private static RectTransform EnsureStretchLayer(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            RectTransform rt;
            if (existing == null)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.layer = 5;
                rt = go.GetComponent<RectTransform>();
                rt.SetParent(parent, false);
            }
            else
            {
                rt = existing as RectTransform;
            }
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
            return rt;
        }

        private static void ConfigureCenteredTopLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
        }

        private static Image EnsureChildImage(RectTransform parent, string name, bool stretch, Vector2 size)
        {
            Transform existing = parent.Find(name);
            Image img;
            if (existing == null)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.layer = 5;
                go.transform.SetParent(parent, false);
                img = go.GetComponent<Image>();
            }
            else
            {
                img = existing.GetComponent<Image>() ?? existing.gameObject.AddComponent<Image>();
            }
            RectTransform rt = img.rectTransform;
            if (stretch)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            else
            {
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = size;
            }
            rt.localScale = Vector3.one;
            return img;
        }

        private static void SetObjectArray<T>(SerializedProperty prop, T[] values) where T : Object
        {
            prop.arraySize = values != null ? values.Length : 0;
            if (values == null) return;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

    }
}
