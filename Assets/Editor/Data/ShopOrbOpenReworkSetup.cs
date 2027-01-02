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
    [InitializeOnLoad]
    public static class ShopOrbOpenReworkSetup
    {
        private const string OutputDir = "output/shop-orb";
        private const string ApplyRequestPath = OutputDir + "/open-rework-apply.request";
        private const string RewireBurstsRequestPath = OutputDir + "/rewire-bursts.request";
        private const string VerifyRequestPath = OutputDir + "/open-rework-verify.request";
        private const string RevealDir = "Assets/Nytherion/Art/UI/Shop/Reveal";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";

        private static readonly (string fileName, int expectedFrames)[] NewSheets =
        {
            ("OpenCharge_Epic.png", 24),
            ("OpenCharge_Legendary.png", 30),
            ("OpenCore_Legendary.png", 14),
        };

        static ShopOrbOpenReworkSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    ApplyIncremental();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/open-rework-apply.txt", "FAIL\n" + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(RewireBurstsRequestPath))
            {
                File.Delete(RewireBurstsRequestPath);
                try
                {
                    RewireBurstArraysOnly();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/rewire-bursts.txt", "FAIL\n" + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    VerifyOpenRework();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/open-rework-verify.txt", "FAIL\n" + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/Shop/9번 영웅·전설 구슬 열기 연출 증분 적용")]
        public static void ApplyIncremental()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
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

            File.WriteAllLines(OutputDir + "/open-rework-apply.txt", log, Encoding.UTF8);
            Debug.Log("[ShopOrbOpenReworkSetup] 9번 영웅·전설 구슬 열기 연출 증분 적용 완료");
        }

        [MenuItem("Tools/Nytherion/Shop/9번 영웅·전설 폭발 시트 배열만 재연결")]
        public static void RewireBurstArraysOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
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

                File.WriteAllText(
                    OutputDir + "/rewire-bursts.txt",
                    $"PASS revealEpicFrames({epicBurst.Length}: {string.Join(",", epicBurst.Select(s => ShopOrbStage2Setup.ExtractTrailingIndex(s.name)))})\n" +
                    $"PASS revealLegendaryFrames({legBurst.Length}: {string.Join(",", legBurst.Select(s => ShopOrbStage2Setup.ExtractTrailingIndex(s.name)))})\n",
                    Encoding.UTF8);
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

        [MenuItem("Tools/Nytherion/Shop/9번 영웅·전설 구슬 열기 연출 검증")]
        public static void VerifyOpenRework()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            string capDir = OutputDir + "/rework_captures";
            Directory.CreateDirectory(capDir);

            var lines = new List<string>();
            bool allPassed = true;

            void Check(bool condition, string label, string detail = "")
            {
                if (!condition) allPassed = false;
                string suffix = string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail;
                lines.Add((condition ? "PASS " : "FAIL ") + label + suffix);
            }

            // 1. 시트 3장 검증
            foreach (var (fileName, count) in NewSheets)
            {
                string path = $"{RevealDir}/{fileName}";
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                Sprite[] sprites = ShopOrbStage2Setup.LoadOrderedSprites(path);
                bool ok = imp != null &&
                          imp.filterMode == FilterMode.Point &&
                          imp.textureCompression == TextureImporterCompression.Uncompressed &&
                          sprites.Length == count &&
                          sprites.All(s => Mathf.Approximately(s.rect.width, 97f) &&
                                           Mathf.Approximately(s.rect.height, 97f) &&
                                           Mathf.Abs(s.pivot.x / s.rect.width - 0.5f) <= 0.001f &&
                                           Mathf.Abs(s.pivot.y / s.rect.height - 0.5f) <= 0.001f);
                Check(ok, $"시트 검증 {fileName}", $"count={sprites.Length}/{count}, filter={imp?.filterMode}, comp={imp?.textureCompression}");
            }

            Scene activeScene = SceneManager.GetActiveScene();
            int activeRootsBefore = activeScene.IsValid() ? activeScene.rootCount : 0;
            GameSceneUIRefs sceneRefs = activeScene.GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                .FirstOrDefault();
            Check(sceneRefs != null && sceneRefs.ShopOrbPresentationView != null, "GameScene ShopOrbPresentationView 로드");
            if (sceneRefs == null || sceneRefs.ShopOrbPresentationView == null)
            {
                File.WriteAllLines(OutputDir + "/open-rework-verify.txt", lines, Encoding.UTF8);
                return;
            }

            ItemDatabaseSO db = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
            List<WeaponData> weapons = db.allItems.OfType<WeaponData>().Where(w => w.IsRuntimeAvailable).ToList();

            Scene preview = EditorSceneManager.NewPreviewScene();
            RenderTexture rt = null;
            Texture2D tex = null;
            var tempClones = new List<EquipmentData>();

            try
            {
                var camGo = new GameObject("ReworkCam", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, preview);
                var cam = camGo.GetComponent<Camera>();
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

                var canvasGo = new GameObject("ReworkCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;
                var scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                GameObject cloneGo = Object.Instantiate(sceneRefs.ShopOrbPresentationView.gameObject, canvasGo.transform);
                cloneGo.SetActive(true);
                ShopOrbPresentationView view = cloneGo.GetComponent<ShopOrbPresentationView>();
                typeof(ShopOrbPresentationView).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.Invoke(view, null);

                var so = new SerializedObject(view);
                GameObject highRoot = (GameObject)so.FindProperty("highRevealRoot").objectReferenceValue;
                Image highDimmer = (Image)so.FindProperty("highRevealDimmer").objectReferenceValue;
                Transform hTf = highRoot.transform;
                Check(hTf.Find("Dimmer").GetSiblingIndex() < hTf.Find("ChargeLayer").GetSiblingIndex() &&
                      hTf.Find("ChargeLayer").GetSiblingIndex() < hTf.Find("CardLayer").GetSiblingIndex() &&
                      hTf.Find("CardLayer").GetSiblingIndex() < hTf.Find("BurstLayer").GetSiblingIndex() &&
                      hTf.Find("BurstLayer").GetSiblingIndex() < hTf.Find("CoreLayer").GetSiblingIndex(),
                    "덮개 층 순서 (Dimmer < ChargeLayer < CardLayer < BurstLayer < CoreLayer)");

                // 모든 시트 배열의 정수 순서 검증 (문자열 정렬 뒤섞임 없음)
                string[] spriteArrayFields =
                {
                    "orbBlueFrames", "orbBlueHot1Frames", "orbBlueHot2Frames", "orbBlueHot3Frames",
                    "orbPurpleFrames", "orbPurpleHot1Frames", "orbPurpleHot2Frames", "orbPurpleHot3Frames",
                    "orbGoldFrames", "orbGoldHot1Frames", "orbGoldHot2Frames", "orbGoldHot3Frames",
                    "gatherFrames", "beamBlueFrames", "beamPurpleFrames", "beamGoldFrames",
                    "shockEpicFrames", "shockLegendaryFrames", "flecksEpicFrames", "flecksLegendaryFrames",
                    "fallBlueFrames", "fallPurpleFrames", "fallGoldFrames",
                    "ballClosedFrames", "ballCommonFrames", "ballUncommonFrames", "ballRareFrames",
                    "ballEpicFrames", "ballLegendaryFrames",
                    "popCommonFrames", "popUncommonFrames", "popRareFrames",
                    "revealChargeFrames", "revealEpicFrames", "revealCrackFrames", "revealLegendaryFrames",
                    "openChargeEpicFrames", "openChargeLegendaryFrames", "openCoreLegendaryFrames"
                };
                var outOfOrderArrays = new List<string>();
                foreach (string fieldName in spriteArrayFields)
                {
                    SerializedProperty arrProp = so.FindProperty(fieldName);
                    if (arrProp == null || !arrProp.isArray || arrProp.arraySize == 0) continue;
                    int prevIdx = int.MinValue;
                    for (int k = 0; k < arrProp.arraySize; k++)
                    {
                        Sprite sp = arrProp.GetArrayElementAtIndex(k).objectReferenceValue as Sprite;
                        if (sp == null) continue;
                        int num = ShopOrbStage2Setup.ExtractTrailingIndex(sp.name);
                        if (num < prevIdx)
                        {
                            outOfOrderArrays.Add($"{fieldName}[{k}]={sp.name}");
                            break;
                        }
                        prevIdx = num;
                    }
                }
                Check(outOfOrderArrays.Count == 0, "ShopOrbPresentationView 전체 시트 배열 정수 오름차순 검증",
                    outOfOrderArrays.Count == 0 ? $"검사 배열 {spriteArrayFields.Length}개 모두 정상" : string.Join(", ", outOfOrderArrays));

                Image GetArrImg(string propName, int idx) =>
                    (Image)so.FindProperty(propName).GetArrayElementAtIndex(idx).objectReferenceValue;
                RectTransform GetArrRect(string propName, int idx) =>
                    (RectTransform)so.FindProperty(propName).GetArrayElementAtIndex(idx).objectReferenceValue;
                TextMeshProUGUI GetSlotName(int idx) =>
                    (TextMeshProUGUI)so.FindProperty("slots").GetArrayElementAtIndex(idx).FindPropertyRelative("nameText").objectReferenceValue;
                RectTransform GetSlotCard(int idx) =>
                    (RectTransform)so.FindProperty("slots").GetArrayElementAtIndex(idx).FindPropertyRelative("cardRoot").objectReferenceValue;

                EquipmentData[] MakeBatch(Rarity[] rs)
                {
                    var arr = new EquipmentData[5];
                    for (int i = 0; i < 5; i++)
                    {
                        WeaponData c = Object.Instantiate(weapons[i % weapons.Count]);
                        c.ApplyRarityStats(rs[i]);
                        tempClones.Add(c);
                        arr[i] = c;
                    }
                    return arr;
                }

                // A. 영웅 타임라인 검증: 0 / 0.6 / 1.15 / 1.20 / 1.30 / 1.55 / 2.30 / 2.90
                EquipmentData[] epicBatch = MakeBatch(new[] { Rarity.Common, Rarity.Common, Rarity.Common, Rarity.Epic, Rarity.Common });
                (float t, int expectChargeIdx, int expectBurstIdx)[] epicSteps =
                {
                    (0.00f, 0, -1),
                    (0.60f, 12, -1),
                    (1.15f, 23, -1),
                    (1.20f, -1, 0),
                    (1.30f, -1, 2),
                    (1.55f, -1, 7),
                    (2.30f, -1, -1),
                    (2.90f, -1, -1),
                };
                bool epicOk = true;
                var epicDetail = new StringBuilder();

                foreach (var step in epicSteps)
                {
                    float et = step.t;
                    view.StartDrawPresentation(epicBatch, false);
                    view.HandleSkipClicked();
                    view.StepSimulation(0.05f);
                    view.HandleSlotPointerEnter(3);
                    view.OpenSingleSlot(3);
                    if (et > 0f) view.StepSimulation(et);

                    Image ch = GetArrImg("highRevealChargeImages", 3);
                    Image fg = GetArrImg("highRevealForegroundImages", 3);
                    RectTransform ovCard = GetArrRect("highRevealCardRoots", 3);
                    Image ovCardBg = GetArrImg("highRevealCardBgImages", 3);
                    TextMeshProUGUI nameTxt = GetSlotName(3);
                    bool tooltipOn = view.TooltipShownSlotIndex == 3;

                    bool expectCharge = step.expectChargeIdx >= 0;
                    bool expectBurst = step.expectBurstIdx >= 0;
                    bool expectCard = et >= 1.30f;
                    bool expectOverlayCard = et >= 1.30f && et < 2.90f;
                    bool expectName = et >= 2.30f;
                    bool expectTooltip = et >= 2.90f;

                    int actualChargeIdx = ch.enabled && ch.sprite != null ? ShopOrbStage2Setup.ExtractTrailingIndex(ch.sprite.name) : -1;
                    int actualBurstIdx = fg.enabled && fg.sprite != null ? ShopOrbStage2Setup.ExtractTrailingIndex(fg.sprite.name) : -1;

                    bool stepOk = (ch.enabled == expectCharge) &&
                                  (actualChargeIdx == step.expectChargeIdx) &&
                                  (fg.enabled == expectBurst) &&
                                  (actualBurstIdx == step.expectBurstIdx) &&
                                  (ovCard.gameObject.activeSelf == expectOverlayCard) &&
                                  (view.IsSlotCardVisible(3) == expectCard) &&
                                  (nameTxt.gameObject.activeSelf == expectName) &&
                                  (tooltipOn == expectTooltip);
                    if (et == 1.30f && (ovCardBg.material == ovCardBg.defaultMaterial || ovCardBg.material.shader.name != "Custom/SpriteFlash")) stepOk = false;
                    if (et == 1.55f && ovCardBg.material != ovCardBg.defaultMaterial) stepOk = false;
                    if (et == 2.90f && highRoot.activeSelf) stepOk = false;
                    if (!stepOk) epicOk = false;

                    epicDetail.Append($"[t={et:F2}:ch={actualChargeIdx}(exp {step.expectChargeIdx}),fg={actualBurstIdx}(exp {step.expectBurstIdx}),ovC={ovCard.gameObject.activeSelf},name={nameTxt.gameObject.activeSelf},tip={tooltipOn}] ");
                    if (et == 0.60f || et == 1.20f || et == 1.30f || et == 1.55f || et == 2.30f)
                    {
                        CaptureToFile(cam, rt, tex, $"{capDir}/epic_{Mathf.RoundToInt(et * 100):D3}.png");
                    }
                }
                Check(epicOk, "영웅 시간표(0/0.6/1.15/1.20/1.30/1.55/2.30/2.90s) 기대 장 번호·카드·물들임·이름·툴팁", epicDetail.ToString());

                // B. 전설 타임라인 검증: 0 / 1.0 / 1.45 / 1.50 / 1.65 / 2.30 / 2.35 / 2.60 / 3.35
                EquipmentData[] legBatch = MakeBatch(new[] { Rarity.Common, Rarity.Legendary, Rarity.Common, Rarity.Common, Rarity.Common });
                (float t, int expectChargeIdx, int expectBurstIdx, int expectCoreIdx)[] legSteps =
                {
                    (0.00f, 0, -1, -1),
                    (1.00f, 20, -1, -1),
                    (1.45f, 29, -1, -1),
                    (1.50f, -1, 0, -1),
                    (1.65f, -1, 3, 0),
                    (2.30f, -1, 16, 13),
                    (2.35f, -1, 17, -1),
                    (2.60f, -1, 22, -1),
                    (3.35f, -1, -1, -1),
                };
                bool legOk = true;
                var legDetail = new StringBuilder();

                foreach (var step in legSteps)
                {
                    float lt = step.t;
                    view.StartDrawPresentation(legBatch, false);
                    view.HandleSkipClicked();
                    view.StepSimulation(0.05f);
                    view.HandleSlotPointerEnter(1);
                    view.OpenSingleSlot(1);
                    if (lt > 0f) view.StepSimulation(lt);

                    Image ch = GetArrImg("highRevealChargeImages", 1);
                    Image fg = GetArrImg("highRevealForegroundImages", 1);
                    Image core = GetArrImg("highRevealCoreImages", 1);
                    RectTransform ovCard = GetArrRect("highRevealCardRoots", 1);
                    Image ovCardBg = GetArrImg("highRevealCardBgImages", 1);
                    RectTransform baseCard = GetSlotCard(1);
                    TextMeshProUGUI nameTxt = GetSlotName(1);
                    bool tooltipOn = view.TooltipShownSlotIndex == 1;

                    bool expectCharge = step.expectChargeIdx >= 0;
                    bool expectBurst = step.expectBurstIdx >= 0;
                    bool expectCore = step.expectCoreIdx >= 0;
                    bool expectCard = lt >= 2.35f;
                    bool expectOverlayCard = lt >= 2.35f && lt < 3.35f;
                    bool expectName = lt >= 2.55f;
                    bool expectTooltip = lt >= 3.35f;

                    int actualChargeIdx = ch.enabled && ch.sprite != null ? ShopOrbStage2Setup.ExtractTrailingIndex(ch.sprite.name) : -1;
                    int actualBurstIdx = fg.enabled && fg.sprite != null ? ShopOrbStage2Setup.ExtractTrailingIndex(fg.sprite.name) : -1;
                    int actualCoreIdx = core.enabled && core.sprite != null ? ShopOrbStage2Setup.ExtractTrailingIndex(core.sprite.name) : -1;

                    bool stepOk = (ch.enabled == expectCharge) &&
                                  (actualChargeIdx == step.expectChargeIdx) &&
                                  (fg.enabled == expectBurst) &&
                                  (actualBurstIdx == step.expectBurstIdx) &&
                                  (core.enabled == expectCore) &&
                                  (actualCoreIdx == step.expectCoreIdx) &&
                                  (!expectCore || actualCoreIdx == actualBurstIdx - 3) &&
                                  (ovCard.gameObject.activeSelf == expectOverlayCard) &&
                                  (baseCard.gameObject.activeSelf == expectCard) &&
                                  (view.IsSlotCardVisible(1) == expectCard) &&
                                  (nameTxt.gameObject.activeSelf == expectName) &&
                                  (tooltipOn == expectTooltip);
                    if (lt < 2.35f && (baseCard.gameObject.activeSelf || ovCard.gameObject.activeSelf || nameTxt.gameObject.activeSelf || tooltipOn))
                    {
                        stepOk = false;
                    }
                    if (lt == 2.35f && (ovCardBg.material == ovCardBg.defaultMaterial || ovCardBg.material.shader.name != "Custom/SpriteFlash")) stepOk = false;
                    if (lt == 2.60f && ovCardBg.material != ovCardBg.defaultMaterial) stepOk = false;
                    if (lt == 3.35f && highRoot.activeSelf) stepOk = false;
                    if (!stepOk) legOk = false;

                    legDetail.Append($"[t={lt:F2}:ch={actualChargeIdx}(exp {step.expectChargeIdx}),fg={actualBurstIdx}(exp {step.expectBurstIdx}),core={actualCoreIdx}(exp {step.expectCoreIdx}),ovC={ovCard.gameObject.activeSelf},name={nameTxt.gameObject.activeSelf},tip={tooltipOn}] ");
                    if (lt == 1.00f || lt == 1.50f || lt == 1.65f || lt == 2.30f || lt == 2.35f || lt == 2.60f)
                    {
                        CaptureToFile(cam, rt, tex, $"{capDir}/leg_{Mathf.RoundToInt(lt * 100):D3}.png");
                    }
                }
                Check(legOk, "전설 시간표(0/1.0/1.45/1.50/1.65/2.30/2.35/2.60/3.35s) 기대 장 번호 및 2.35s 전 정보 비노출", legDetail.ToString());

                // C. 영웅+전설 동시 공개 (전체 열기: 2.85 / 2.95 / 3.34s)
                EquipmentData[] bothBatch = MakeBatch(new[] { Rarity.Common, Rarity.Legendary, Rarity.Common, Rarity.Epic, Rarity.Common });
                view.StartDrawPresentation(bothBatch, false);
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                view.HandleSlotPointerEnter(3); // Epic hover
                view.HandleOpenAllClicked();
                // slot 1(Leg) and slot 3(Epic) both start at simTime + 0.13s
                view.StepSimulation(0.13f + 2.85f); // e = 2.85
                bool at285Ok = highRoot.activeSelf && GetArrRect("highRevealCardRoots", 3).gameObject.activeSelf &&
                               GetArrRect("highRevealCardRoots", 1).gameObject.activeSelf && view.TooltipShownSlotIndex == -1;
                view.StepSimulation(0.10f); // e = 2.95 (Epic finished at 2.90, Legendary still running until 3.35)
                bool at295Ok = highRoot.activeSelf && GetArrRect("highRevealCardRoots", 3).gameObject.activeSelf &&
                               GetArrRect("highRevealCardRoots", 1).gameObject.activeSelf && view.TooltipShownSlotIndex == -1 &&
                               highDimmer.color.a > 0.5f;
                view.StepSimulation(0.39f); // e = 3.34 (10ms before Legendary ends)
                bool at334Ok = highRoot.activeSelf && GetArrRect("highRevealCardRoots", 3).gameObject.activeSelf &&
                               view.TooltipShownSlotIndex == -1;
                view.StepSimulation(0.05f); // e = 3.39 (all done)
                bool afterBothOk = !highRoot.activeSelf && !GetArrRect("highRevealCardRoots", 3).gameObject.activeSelf &&
                                   view.TooltipShownSlotIndex == 3;
                Check(at285Ok && at295Ok && at334Ok && afterBothOk,
                    "영웅+전설 동시 공개(2.85/2.95/3.34s) 영웅 덮개 카드 유지·전설 기준 밝아짐·툴팁 차단",
                    $"2.85={at285Ok}, 2.95={at295Ok}, 3.34={at334Ok}, after={afterBothOk}");

                // D. 전설 2장 동시 공개
                EquipmentData[] twoLegBatch = MakeBatch(new[] { Rarity.Common, Rarity.Legendary, Rarity.Common, Rarity.Legendary, Rarity.Common });
                view.StartDrawPresentation(twoLegBatch, false);
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                view.HandleOpenAllClicked();
                view.StepSimulation(0.13f + 2.00f);
                bool twoLegMid = highRoot.activeSelf && GetArrImg("highRevealCoreImages", 1).enabled && GetArrImg("highRevealCoreImages", 3).enabled;
                view.StepSimulation(1.45f);
                bool twoLegDone = !highRoot.activeSelf && view.State == ShopOrbState.AllOpened;
                Check(twoLegMid && twoLegDone, "전설 2장 동시 공개 및 완료 정리", $"mid={twoLegMid}, done={twoLegDone}");

                // E. 건너뛰기 3시점: 폭발 전(0.60s) / 두 폭발 사이(1.90s) / 카드 공개 중(2.45s)
                bool skipAllOk = true;
                foreach (float st in new[] { 0.60f, 1.90f, 2.45f })
                {
                    view.StartDrawPresentation(legBatch, false);
                    view.HandleSkipClicked();
                    view.StepSimulation(0.05f);
                    view.OpenSingleSlot(1);
                    view.StepSimulation(st);
                    view.HandleSkipClicked();
                    Image bgImg = GetArrImg("highRevealCardBgImages", 1);
                    Image iconImg = GetArrImg("highRevealCardIconImages", 1);
                    bool clean = !highRoot.activeSelf &&
                                 !GetArrImg("highRevealChargeImages", 1).enabled &&
                                 !GetArrImg("highRevealForegroundImages", 1).enabled &&
                                 !GetArrImg("highRevealCoreImages", 1).enabled &&
                                 !GetArrRect("highRevealCardRoots", 1).gameObject.activeSelf &&
                                 bgImg.material == bgImg.defaultMaterial &&
                                 iconImg.material == iconImg.defaultMaterial &&
                                 view.IsSlotOpened(1) && view.IsSlotCardVisible(1);
                    if (!clean) skipAllOk = false;
                }
                Check(skipAllOk, "건너뛰기(폭발 전 0.60s / 두 폭발 사이 1.90s / 카드 공개 중 2.45s) 잔여물 완전 정리");

                // F. 공개 중 닫기와 재오픈
                view.StartDrawPresentation(legBatch, false);
                view.HandleSkipClicked();
                view.StepSimulation(0.05f);
                view.OpenSingleSlot(1);
                view.StepSimulation(2.40f);
                view.Cleanup();
                view.ResetToIdle();
                Image closeBgImg = GetArrImg("highRevealCardBgImages", 1);
                Image closeIconImg = GetArrImg("highRevealCardIconImages", 1);
                bool closeReopenOk = view.State == ShopOrbState.Idle &&
                                     !highRoot.activeSelf &&
                                     !GetArrRect("highRevealCardRoots", 1).gameObject.activeSelf &&
                                     closeBgImg.material == closeBgImg.defaultMaterial &&
                                     closeIconImg.material == closeIconImg.defaultMaterial &&
                                     !GetArrImg("highRevealCoreImages", 1).enabled;
                Check(closeReopenOk, "공개 중 닫기·재오픈 시 덮개 카드·재질·OpenCharge/OpenCore 정리");

                // G. 덮개 카드와 원래 카드 위치·크기 일치 확인
                RectTransform ov1 = GetArrRect("highRevealCardRoots", 1);
                RectTransform base1 = GetSlotCard(1);
                bool cardAlignOk = Vector2.Distance(ov1.anchoredPosition, base1.anchoredPosition) <= 0.01f &&
                                   Vector2.Distance(ov1.sizeDelta, base1.sizeDelta) <= 0.01f;
                Check(cardAlignOk, "덮개 카드와 원래 카드 위치·크기 일치(전환 튐 없음)",
                    $"ov={ov1.anchoredPosition}/{ov1.sizeDelta}, base={base1.anchoredPosition}/{base1.sizeDelta}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (tex != null) Object.DestroyImmediate(tex);
                foreach (var c in tempClones) if (c != null) Object.DestroyImmediate(c);
            }

            // H. 기존 2단계 화면·연출 검증 통과 확인
            ShopOrbStage2Setup.VerifyStage2AndCapture();
            string stage2Path = OutputDir + "/stage2-verify.txt";
            bool stage2Passed = File.Exists(stage2Path) && !File.ReadAllText(stage2Path).Contains("FAIL");
            Check(stage2Passed, "기존 2단계 화면·연출 검증(ShopOrbStage2Setup.VerifyStage2AndCapture) 통과");

            int activeRootsAfter = activeScene.IsValid() ? activeScene.rootCount : 0;
            Check(activeRootsBefore == activeRootsAfter, "활성 씬 잔류 물체 없음", $"{activeRootsBefore}->{activeRootsAfter}");

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/open-rework-verify.txt", lines, Encoding.UTF8);
            Debug.Log("[ShopOrbOpenReworkSetup] 9번 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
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
    }
}
